"""Conform the raw Soundsnap downloads to HandFleet's clip rules and write them to Audio/Soundsnap.

Rules: mono, 32 kHz, PCM16, trimmed to the sound, faded in and out, peak 0.6 (the gun is lower and its variants are
matched in loudness). Needs only numpy, so Blender's Python can run it:

  "<Blender>/5.2/python/bin/python.exe" -I conform_handfleet_sfx.py <raw dir> <Assets/HandFleet/Audio/Soundsnap>

The raw dir is E:/Assets/SFX (the user's sound library; files are named <soundsnap id>-<name>.wav).
A source that is missing is skipped and reported; its cue keeps the older sound (FleetArtAssets.SoundFor).
RadioOpen, RadioClose, CardHover and LowShield are synthesised here as placeholders until recordings replace them.
"""
import json, os, struct, sys
import numpy as np

RATE = 32000
PEAK = .6
SRC, DEST = sys.argv[1], sys.argv[2]


def read_wav(path):
    with open(path, 'rb') as f: b = f.read()
    assert b[:4] == b'RIFF' and b[8:12] == b'WAVE', path
    pos = 12; fmt = data = None
    while pos + 8 <= len(b):
        cid = b[pos:pos + 4]; size = struct.unpack('<I', b[pos + 4:pos + 8])[0]; body = b[pos + 8:pos + 8 + size]
        if cid == b'fmt ': fmt = body
        elif cid == b'data': data = body
        pos += 8 + size + (size & 1)
    tag, ch, rate, _, align, bits = struct.unpack('<HHIIHH', fmt[:16])
    if tag == 0xFFFE: tag = struct.unpack('<H', fmt[24:26])[0]
    data = data[:len(data) // align * align]
    if tag == 3: x = np.frombuffer(data, dtype='<f4' if bits == 32 else '<f8').astype(np.float64)
    elif bits == 16: x = np.frombuffer(data, dtype='<i2').astype(np.float64) / 32768
    elif bits == 24:
        a = np.frombuffer(data, dtype=np.uint8).reshape(-1, 3).astype(np.int32)
        v = a[:, 0] | (a[:, 1] << 8) | (a[:, 2] << 16); v = np.where(v >= 1 << 23, v - (1 << 24), v)
        x = v.astype(np.float64) / (1 << 23)
    elif bits == 32: x = np.frombuffer(data, dtype='<i4').astype(np.float64) / (1 << 31)
    else: raise ValueError(f'{bits}-bit audio in {path}')
    return rate, x.reshape(-1, ch).mean(axis=1)


def write_wav(path, x):
    pcm = (np.clip(x, -1, 1) * 32767).astype('<i2').tobytes()
    with open(path, 'wb') as f:
        f.write(b'RIFF' + struct.pack('<I', 36 + len(pcm)) + b'WAVE' + b'fmt ' + struct.pack('<IHHIIHH', 16, 1, 1, RATE, RATE * 2, 2, 16))
        f.write(b'data' + struct.pack('<I', len(pcm)) + pcm)


def shape(x, rate, low=None, high=None, order=4):
    """Zero-phase Butterworth-shaped high-pass (low) and low-pass (high), done on the spectrum."""
    n = len(x); pad = int(rate * .05)
    spec = np.fft.rfft(np.concatenate([x, np.zeros(pad)])); f = np.fft.rfftfreq(n + pad, 1 / rate)
    if high: spec *= 1 / np.sqrt(1 + (f / high) ** (2 * order))
    if low: spec *= 1 / np.sqrt(1 + (low / np.maximum(f, 1e-6)) ** (2 * order))
    return np.fft.irfft(spec, n + pad)[:n]


def resample(x, rate):
    if rate == RATE: return x
    n = len(x); m = int(round(n * RATE / rate)); spec = np.fft.rfft(x)
    out = np.zeros(m // 2 + 1, dtype=complex); k = min(len(spec), len(out)); out[:k] = spec[:k]
    return np.fft.irfft(out, m) * (m / n)


def envelope(x, rate, ms=4):
    n = max(1, int(rate * ms / 1000)); return np.convolve(np.abs(x), np.ones(n) / n, 'same')


def onset(x, rate, rel=.08):
    env = envelope(x, rate); hits = np.nonzero(env > env.max() * rel)[0]
    return max(0, int(hits[0]) - int(.003 * rate)) if len(hits) else 0


def fade(x, fade_in=.002, fade_out=.03):
    x = x.copy(); fi = max(2, int(fade_in * RATE)); fo = max(2, min(len(x) - 1, int(fade_out * RATE)))
    x[:fi] *= .5 - .5 * np.cos(np.linspace(0, np.pi, fi)); x[-fo:] *= .5 + .5 * np.cos(np.linspace(0, np.pi, fo))
    x[0] = x[-1] = 0; return x


def one_shot(nid, max_seconds, low=40, high=None, fade_out=None, decay=None, peak=PEAK):
    """The sound from its first onset, at most max_seconds long, its quiet tail trimmed off."""
    rate, x = raw(nid)
    x = shape(x, rate, low, high)
    x = x[onset(x, rate):]; x = resample(x[:int(max_seconds * rate) + rate // 10], rate)[:int(max_seconds * RATE)]
    env = envelope(x, RATE, 6); loud = np.nonzero(env > env.max() * .004)[0]
    if len(loud): x = x[:min(len(x), int(loud[-1]) + int(.01 * RATE))]
    # decay: seconds for the sound to fall 20 dB, on top of its own shape (shortens long tails for fast repeats).
    if decay: x = x * 10 ** (-(np.arange(len(x)) / RATE) / decay)
    x = fade(x, fade_out=fade_out if fade_out else min(.12, .3 * len(x) / RATE))
    return x * (peak / (np.max(np.abs(x)) or 1))


def loop(nid, seconds, cross=.3, low=60, high=9000):
    """The steadiest stretch of a long recording, its end cross-faded into its start so it repeats without a seam."""
    rate, x = raw(nid); x = shape(x, rate, low, high)
    win = int(rate * .1); rms = np.sqrt(np.convolve(x * x, np.ones(win) / win, 'same'))
    span = int((seconds + cross) * rate); best = None
    for s in range(int(len(x) * .25), len(x) - span - win, int(rate * .1)):
        part = rms[s:s + span]; score = part.std() / (part.mean() + 1e-9)
        if part.mean() > rms.mean() * .8 and (best is None or score < best[0]): best = (score, s)
    s = best[1] if best else len(x) // 3
    seg = resample(x[s:s + span], rate); n = int(seconds * RATE); c = int(cross * RATE)
    body = seg[:n].copy(); tail = seg[n:n + c]; k = np.linspace(0, 1, len(tail))
    # equal-power cross-fade: the stretch after the loop end is laid over the loop start
    body[:len(tail)] = body[:len(tail)] * np.sin(k * np.pi / 2) + tail * np.cos(k * np.pi / 2)
    return body * (PEAK / (np.max(np.abs(body)) or 1))


def match_loudness(clips, peak):
    """Scales a set of variants to one RMS, then the loudest peak of the set to peak."""
    rms = [np.sqrt(np.mean(c * c)) for c in clips]; target = min(rms)
    clips = [c * (target / r) for c, r in zip(clips, rms)]
    top = max(np.max(np.abs(c)) for c in clips)
    return [c * (peak / top) for c in clips]


def tone(freq, seconds, freq_end=None, level=1.0):
    t = np.arange(int(seconds * RATE)) / RATE
    f = np.linspace(freq, freq_end if freq_end else freq, len(t))
    return fade(np.sin(2 * np.pi * np.cumsum(f) / RATE) * level, .004, min(.02, seconds * .4))


def hiss(seconds, level, seed):
    x = np.random.default_rng(seed).standard_normal(int(seconds * RATE))
    return fade(shape(x, RATE, 900, 3800, 2) * level, .003, seconds * .6)


def gap(seconds): return np.zeros(int(seconds * RATE))


FILES = {}
def raw(nid):
    if not FILES:
        for name in os.listdir(SRC):
            head = name.split('-')[0].split('.')[0]
            if name.lower().endswith('.wav') and head.isdigit(): FILES[int(head)] = name
    return read_wav(os.path.join(SRC, FILES[nid]))


manifest, skipped = [], []
def emit(name, make, sources, note):
    try:
        clip = make()
    except KeyError as missing:
        skipped.append(f'{name} (Soundsnap {missing.args[0]} not downloaded)'); return
    clips = clip if isinstance(clip, list) else [clip]
    for i, c in enumerate(clips):
        file = f'{name}_{i + 1}.wav' if isinstance(clip, list) else f'{name}.wav'
        write_wav(os.path.join(DEST, file), c)
        src = sources[i] if isinstance(clip, list) else sources[0] if sources else None
        manifest.append({'clip': file, 'seconds': round(len(c) / RATE, 3), 'peak': round(float(np.max(np.abs(c))), 3),
                         'source': f'Soundsnap {src}: {FILES[src]}' if src else 'synthesised placeholder',
                         'page': f'https://www.soundsnap.com/node/{src}' if src else None, 'processing': note})
        print(f'{file:22s} {len(c) / RATE:5.2f}s  {manifest[-1]["source"][:70]}')


os.makedirs(DEST, exist_ok=True)
# The gun: four shots from one pack, cut short, the fizz above 4.5 kHz taken off, matched in loudness. It can sound
# 11 times a second, so each report is brief, soft-edged and quiet.
GUN = [339762, 339773, 339774, 339775]
emit('Gun', lambda: match_loudness([one_shot(n, .17, low=140, high=4500, decay=.11, fade_out=.05) for n in GUN], .42), GUN,
     'first 0.17 s, 140 Hz - 4.5 kHz, 20 dB decay per 0.11 s, variants RMS-matched, peak 0.42')
emit('BeamLoop', lambda: loop(317115, 2.4), [317115], 'steadiest 2.4 s, 60 Hz - 9 kHz, 0.3 s equal-power loop cross-fade')
emit('Missile', lambda: [one_shot(n, .9, high=9000) for n in (1212243, 1212244)], [1212243, 1212244], 'first 0.9 s')
emit('Nova', lambda: one_shot(1152999, 2.4), [1152999], 'first 2.4 s')
emit('Roll', lambda: one_shot(1212012, .7), [1212012], 'first 0.7 s')
emit('Warp', lambda: one_shot(444345, 1.4), [444345], 'first 1.4 s')
emit('SquadDown', lambda: one_shot(492445, .7, high=9000), [492445], 'first 0.7 s, low-pass 9 kHz')
emit('Points', lambda: match_loudness([one_shot(n, .3, high=8000) for n in (497569, 497570)], .5), [497569, 497570], 'first 0.3 s, low-pass 8 kHz')
emit('Deflect', lambda: [one_shot(n, .45, low=200, high=9000) for n in (299241, 299243)], [299241, 299243], 'first 0.45 s, 200 Hz - 9 kHz')
emit('PartDamaged', lambda: [one_shot(n, .6, high=9000) for n in (306154, 338239)], [306154, 338239], 'first 0.6 s, low-pass 9 kHz')
emit('PartDown', lambda: one_shot(480997, 1.3), [480997], 'first 1.3 s')
# Sounds still to be downloaded (the cue keeps its older sound until then).
emit('PartDownHeavy', lambda: one_shot(528519, 1.4), [528519], 'first 1.4 s')
emit('BossPhase', lambda: one_shot(1160832, 2.2), [1160832], 'first 2.2 s')
emit('SectorWarp', lambda: one_shot(188256, 4.0, fade_out=.6), [188256], 'first 4 s')
emit('WarpArrive', lambda: one_shot(307522, 1.8), [307522], 'first 1.8 s')
emit('DockOpen', lambda: one_shot(528495, 2.2, fade_out=.3), [528495], 'first 2.2 s')
emit('DockClose', lambda: one_shot(1237182, 1.2), [1237182], 'first 1.2 s')
emit('DockLock', lambda: one_shot(249526, .5), [249526], 'first 0.5 s')
emit('DockPick', lambda: one_shot(420758, 1.4), [420758], 'first 1.4 s')
emit('DockConfirm', lambda: one_shot(456422, .8), [456422], 'first 0.8 s')
# Boss weapons (2026-12-07): the weapon pods' warning and sweeping laser, and the turrets' shots.
def build_up(nid, seconds, low=60, high=12000):
    """The last `seconds` of a charging sound up to its loudest moment, faded in, so it peaks as the weapon fires."""
    rate, x = raw(nid)
    x = resample(shape(x, rate, low, high), rate); env = envelope(x, RATE, 20)
    top = int(np.argmax(env)); start = max(0, top - int(seconds * RATE))
    x = x[start:top + int(.08 * RATE)]
    x = fade(x, fade_in=min(.25, .3 * len(x) / RATE), fade_out=.05)
    return x * (PEAK / (np.max(np.abs(x)) or 1))
emit('BossCharge', lambda: build_up(385644, 1.0), [385644], 'the 1 s before its loudest point, faded in')
emit('BossBeam', lambda: one_shot(1145774, 1.7, fade_out=.3), [1145774], 'first 1.7 s')
emit('BossTurret', lambda: one_shot(512833, .4, low=80, decay=.3), [512833], 'first 0.4 s, fast decay for bursts')
RECORDED_UI = {'CardHover': (481035, .2), 'RadioOpen': (535301, .3), 'RadioClose': (535308, .5), 'LowShield': (480982, 1.6)}
for name, (nid, seconds) in RECORDED_UI.items(): emit(name, lambda: one_shot(nid, seconds), [nid], f'first {seconds} s')
# Placeholders for the four interface sounds, used only while their recordings are missing.
made = {m['clip'] for m in manifest}
SYNTH = {
    'RadioOpen': lambda: np.concatenate([hiss(.03, .25, 1), tone(1250, .055, level=.5), gap(.03), tone(1650, .07, level=.5)]),
    'RadioClose': lambda: np.concatenate([tone(1250, .06, 1000, level=.5), gap(.02), hiss(.07, .3, 2)]),
    'CardHover': lambda: tone(880, .045, 990, level=.4),
    'LowShield': lambda: np.concatenate([tone(660, .11, level=.55), gap(.07), tone(660, .11, level=.55), gap(.07), tone(520, .2, level=.55)]),
}
for name, make in SYNTH.items():
    if name + '.wav' not in made:
        emit(name, make, [], 'numpy sine and filtered noise')
        skipped[:] = [s for s in skipped if not s.startswith(name + ' ')] + [f'{name} is a synthesised placeholder']
with open(os.path.join(DEST, 'SourceManifest.json'), 'w') as f:
    json.dump({'license': 'Soundsnap Pro+ licence (the project owner\'s account). Raw files: E:/Assets/SFX.',
               'rules': f'mono, {RATE} Hz, PCM16', 'clips': manifest, 'missing': skipped}, f, indent=2)
print('\nNot made:' if skipped else '\nAll made.'); [print('  ' + s) for s in skipped]
