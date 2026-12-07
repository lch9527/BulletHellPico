"""HandFleet voice-over from ElevenLabs (2026-12-07).

Reads the lines from Runtime/FleetVoiceLines.cs (the source of truth), asks ElevenLabs text-to-speech for each one,
adds the voice's radio treatment and writes Resources/HandFleetVoice/<id>.wav, which the game plays by id.

The API key is never typed here or printed: it is read from the ELEVENLABS_API_KEY environment variable, or from the
same variable in the Windows user environment (HKCU\\Environment), so a key set after this app started still works.

  python elevenlabs_voice.py voices                         list the voices on the account
  python elevenlabs_voice.py audition <voice_id> <out_dir>  two HAVEN and two WARDEN lines in that voice
  python elevenlabs_voice.py generate --haven <id> --warden <id> [--only id,id] [--out dir] [--force]

Raw downloads are kept in E:/Assets/Voice/HandFleet/raw so a line can be re-treated without paying for it again.
Run from Assets/HandFleet with a python that has numpy (Blender's: "<Blender>/5.2/python/bin/python.exe" -I).
"""
import json, os, re, sys, wave, urllib.request, urllib.error
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..'))  # Assets/HandFleet
LINES_CS = os.path.join(ROOT, 'Runtime', 'FleetVoiceLines.cs')
OUT = os.path.join(ROOT, 'Resources', 'HandFleetVoice')
RAW = 'E:/Assets/Voice/HandFleet/raw'
API = 'https://api.elevenlabs.io/v1'
SR = 24000  # pcm_24000 is offered on every plan; radio voices lose nothing above 12 kHz
MODEL = 'eleven_multilingual_v2'

# Per voice: how steady and how close to the original voice. WARDEN is held flat; HAVEN gets room to act.
SETTINGS = {
    'Haven': {'stability': .45, 'similarity_boost': .8, 'style': .25, 'use_speaker_boost': True},
    'Warden': {'stability': .8, 'similarity_boost': .85, 'style': 0, 'use_speaker_boost': True},
}


def key():
    k = os.environ.get('ELEVENLABS_API_KEY')
    if not k and os.name == 'nt':
        import winreg
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, 'Environment') as h: k = winreg.QueryValueEx(h, 'ELEVENLABS_API_KEY')[0]
        except OSError: pass
    if not k: sys.exit('ELEVENLABS_API_KEY is not set (environment or Windows user environment).')
    return k.strip()


def call(path, body=None, accept='application/json'):
    req = urllib.request.Request(API + path, data=None if body is None else json.dumps(body).encode(),
                                 headers={'xi-api-key': key(), 'Content-Type': 'application/json', 'Accept': accept})
    try:
        with urllib.request.urlopen(req, timeout=120) as r: return r.read()
    except urllib.error.HTTPError as e:
        sys.exit(f'ElevenLabs {e.code} on {path.split("?")[0]}: {e.read()[:400].decode(errors="replace")}')


def lines():
    text = open(LINES_CS, encoding='utf-8').read()
    out = []
    for m in re.finditer(r'new\("([a-z0-9_]+)",FleetSpeaker\.(\w+),"((?:[^"\\]|\\.)*)","((?:[^"\\]|\\.)*)"', text):
        out.append({'id': m[1], 'speaker': m[2], 'text': m[3].replace('\\n', ' ').replace('\\"', '"'), 'direction': m[4]})
    return out


def speak(voice, speaker, text, prev=None, nxt=None):
    body = {'text': text, 'model_id': MODEL, 'voice_settings': SETTINGS[speaker]}
    raw = call(f'/text-to-speech/{voice}?output_format=pcm_{SR}', body, accept='audio/pcm')
    return np.frombuffer(raw, dtype='<i2').astype(np.float64) / 32768


def band(a, lo, hi):
    f = np.fft.rfft(a); fr = np.fft.rfftfreq(len(a), 1 / SR)
    g = np.clip((fr - lo * .7) / (lo * .3), 0, 1) * np.clip((hi * 1.3 - fr) / (hi * .3), 0, 1)
    return np.fft.irfft(f * g, len(a))


def treat(v, speaker):
    loud = np.nonzero(np.abs(v) > .01)[0]
    if len(loud): v = v[max(0, loud[0] - int(SR * .03)):loud[-1] + int(SR * .08)]
    if speaker == 'Haven':
        # Light radio: a wide phone band blended with the clean voice, a touch of drive. The game adds the beeps.
        x = band(v, 250, 4500); x = np.tanh(x / max(1e-6, np.abs(x).max()) * 1.6)
        v = .7 * x / max(1e-6, np.abs(x).max()) + .3 * v / max(1e-6, np.abs(v).max())
    else:
        # The Warden: a metallic comb and a short cold echo; pitch is left to the chosen voice.
        x = band(v, 60, 6000); d = int(SR * .009); c = x.copy(); c[d:] += .45 * x[:-d]
        t = np.concatenate([c, np.zeros(int(SR * .6))]); e = int(SR * .17)
        t[e:] += .3 * t[:-e].copy(); t[2 * e:] += .12 * np.concatenate([c, np.zeros(int(SR * .6))])[:-2 * e]
        v = t
    # Level by RMS of the voiced part to about -18 dBFS, peaks held under -1 dBFS.
    voiced = v[np.abs(v) > .02 * np.abs(v).max()]
    v = v * (10 ** (-18 / 20) / max(1e-6, np.sqrt(np.mean(voiced ** 2))))
    peak = np.abs(v).max()
    if peak > .89: v = np.tanh(v / peak * 1.2) / np.tanh(1.2) * .89
    f = int(SR * .01); v[:f] *= np.linspace(0, 1, f); v[-f:] *= np.linspace(1, 0, f)
    return v


def write(path, a):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(a, -1, 1) * 32767).astype('<i2').tobytes())


def read(path):
    with wave.open(path) as w: return np.frombuffer(w.readframes(w.getnframes()), dtype='<i2').astype(np.float64) / 32768


def main():
    if len(sys.argv) < 2: sys.exit(__doc__)
    cmd = sys.argv[1]
    if cmd == 'voices':
        data = json.loads(call('/voices'))
        for v in data.get('voices', []):
            labels = v.get('labels') or {}
            print(f"{v['voice_id']}  {v['name'][:28]:28}  {v.get('category','')[:10]:10}  " +
                  ', '.join(f'{k}={labels[k]}' for k in ('gender', 'age', 'accent', 'description', 'use_case') if labels.get(k)))
        return
    if cmd == 'audition':
        voice, out = sys.argv[2], sys.argv[3]
        picks = {'haven_launch', 'haven_dock1', 'warden_contact', 'warden_core30'}
        for l in lines():
            if l['id'] not in picks: continue
            for speaker in ('Haven', 'Warden'):
                if l['speaker'] != speaker: continue
                v = speak(voice, speaker, l['text'])
                write(os.path.join(out, f"{voice[:6]}_{l['id']}.wav"), treat(v, speaker))
                print(l['id'], round(len(v) / SR, 2), 's')
        return
    if cmd == 'generate':
        args = sys.argv[2:]
        def opt(name):
            return args[args.index(name) + 1] if name in args else None
        voices = {'Haven': opt('--haven'), 'Warden': opt('--warden')}
        only = set(opt('--only').split(',')) if opt('--only') else None
        out = opt('--out') or OUT; force = '--force' in args
        total = 0
        for l in lines():
            if only and l['id'] not in only: continue
            voice = voices.get(l['speaker'])
            if not voice: sys.exit(f"no voice given for {l['speaker']}")
            raw = os.path.join(RAW, f"{l['id']}_{voice[:8]}.wav")
            if force or not os.path.exists(raw):
                write(raw, speak(voice, l['speaker'], l['text'])); total += len(l['text'])
            v = treat(read(raw), l['speaker'])
            write(os.path.join(out, l['id'] + '.wav'), v)
            print(f"{l['id']:24} {len(v) / SR:5.2f} s")
        print(f'{total} characters sent to ElevenLabs')
        return
    sys.exit(__doc__)


if __name__ == '__main__':
    main()
