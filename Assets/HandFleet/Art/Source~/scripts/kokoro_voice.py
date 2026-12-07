"""HandFleet voice-over made on this PC with Kokoro-82M (Apache-2.0), 2026-12-07.

Kokoro runs locally through kokoro-onnx; it is installed in E:/Unity/Tools/kokoro (.venv and model/). The lines come
from Runtime/FleetVoiceLines.cs, the radio treatment and levelling from elevenlabs_voice.py (same folder), and the
game plays Resources/HandFleetVoice/<id>.wav by line id.

  E:/Unity/Tools/kokoro/.venv/Scripts/python.exe -I kokoro_voice.py audition <out_dir>
  E:/Unity/Tools/kokoro/.venv/Scripts/python.exe -I kokoro_voice.py generate [--only id,id] [--out dir]
"""
import os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import elevenlabs_voice as ev  # lines(), treat(), write(): no network unless its own commands are run

TOOLS = 'E:/Unity/Tools/kokoro/model'
SR = 24000

# The cast. A voice is one Kokoro voice or a blend {name: weight}. speed < 1 is slower; drop lowers the WARDEN's pitch
# (and its pace with it) by that many semitones after synthesis.
CAST = {
    'Haven': {'voice': 'af_heart', 'speed': 1.0, 'drop': 0},
    'Warden': {'voice': {'bm_george': .6, 'am_onyx': .4}, 'speed': .85, 'drop': 3},
}

# Candidates for the audition.
HAVEN_TRY = ['af_heart', 'af_bella', 'af_nicole', 'bf_emma', 'am_michael', 'bm_fable']
WARDEN_TRY = ['bm_george', 'am_onyx', 'am_fenrir', 'bm_lewis']

_k = None


def engine():
    global _k
    if _k is None:
        from kokoro_onnx import Kokoro
        _k = Kokoro(os.path.join(TOOLS, 'kokoro-v1.0.onnx'), os.path.join(TOOLS, 'voices-v1.0.bin'))
    return _k


def style(voice):
    if isinstance(voice, str): return voice
    k = engine(); total = sum(voice.values())
    return sum(k.get_voice_style(n) * (w / total) for n, w in voice.items())


def say(text, voice, speed=1.0, drop=0):
    a, sr = engine().create(text, voice=style(voice), speed=speed, lang='en-gb' if isinstance(voice, str) and voice.startswith('b') else 'en-us')
    a = np.asarray(a, dtype=np.float64)
    if sr != SR: a = np.interp(np.linspace(0, len(a) - 1, int(len(a) * SR / sr)), np.arange(len(a)), a)
    if drop:  # play slower: lower and heavier, the way a big machine would talk
        f = 2 ** (drop / 12); a = np.interp(np.linspace(0, len(a) - 1, int(len(a) * f)), np.arange(len(a)), a)
    return a


def main():
    if len(sys.argv) < 2: sys.exit(__doc__)
    cmd = sys.argv[1]
    lines = {l['id']: l for l in ev.lines()}
    if cmd == 'audition':
        out = sys.argv[2]
        for v in HAVEN_TRY:
            for lid in ('haven_launch', 'haven_dock1'):
                ev.write(os.path.join(out, f'haven_{v}_{lid}.wav'), ev.treat(say(lines[lid]['text'], v), 'Haven'))
            print('haven', v)
        for v in WARDEN_TRY:
            for lid in ('warden_contact',):
                ev.write(os.path.join(out, f'warden_{v}_{lid}.wav'), ev.treat(say(lines[lid]['text'], v, .85, 3), 'Warden'))
            print('warden', v)
        return
    if cmd == 'generate':
        args = sys.argv[2:]
        opt = lambda n: args[args.index(n) + 1] if n in args else None
        only = set(opt('--only').split(',')) if opt('--only') else None
        out = opt('--out') or ev.OUT
        for lid, l in lines.items():
            if only and lid not in only: continue
            c = CAST[l['speaker']]
            v = ev.treat(say(l['text'], c['voice'], c['speed'], c['drop']), l['speaker'])
            ev.write(os.path.join(out, lid + '.wav'), v)
            print(f'{lid:24} {len(v) / SR:5.2f} s')
        return
    sys.exit(__doc__)


if __name__ == '__main__':
    main()
