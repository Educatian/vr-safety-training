"""Music loops and interface sounds for Competent Person, synthesised from scratch (no samples, no third-party audio).

    python Tools/audio/music.py <out folder>      needs numpy and ffmpeg

Every loop is rendered on a circular buffer: tails that run past the end wrap to the start, so the loop has no seam.
The three beds share one tempo and length, so the game can crossfade between them at any moment.
"""
import subprocess, sys, tempfile, wave
from pathlib import Path
import numpy as np

SR = 32000
BPM, BARS = 76, 12
BEAT = 60 / BPM
N = int(round(BARS * 4 * BEAT * SR))
rng = np.random.default_rng(1926)
NOTE = {n: i for i, n in enumerate(["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"])}


def hz(name):
    return 440 * 2 ** ((NOTE[name[:-1]] + 12 * (int(name[-1]) + 1) - 69) / 12)


def env(n, a, r, hold=None):
    t = np.arange(n) / SR
    e = np.minimum(1, t / max(a, 1e-4))
    return e * (np.exp(-t / r) if hold is None else np.where(t < hold, 1, np.exp(-np.maximum(0, t - hold) / r)))


def lowpass(x, fc):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) / np.sqrt(1 + (f / fc) ** 4), len(x))


def add(buf, at, x, gain):
    idx = (int(at * SR) + np.arange(len(x))) % len(buf)
    np.add.at(buf, idx, x * gain)


def pad(f, sec):
    n = int(sec * SR); t = np.arange(n) / SR; x = np.zeros(n)
    for det in (-.0035, 0, .0041):
        for h, a in ((1, 1), (2, .32), (3, .16), (4, .06)):
            x += a * np.sin(2 * np.pi * f * h * (1 + det) * t + rng.uniform(0, 6.28))
    fade = np.minimum(1, np.minimum(t / 1.1, (sec - t) / 1.5)); return x * np.sin(np.clip(fade, 0, 1) * np.pi / 2) / 4


def pluck(f, sec=1.8, bright=1.0):
    n = int(sec * SR); t = np.arange(n) / SR
    x = sum(a * np.sin(2 * np.pi * f * h * t) * np.exp(-t * (2.2 + 2.4 * h)) for h, a in ((1, 1), (2, .45 * bright), (3, .22 * bright), (5, .07 * bright)))
    return x * np.minimum(1, t / .004)


def keys(f, sec=3.2):
    n = int(sec * SR); t = np.arange(n) / SR
    x = sum(a * np.sin(2 * np.pi * f * h * (1 + .0004 * h * h) * t) * np.exp(-t * (.9 + .7 * h)) for h, a in ((1, 1), (2, .5), (3, .26), (4, .13), (6, .05)))
    return x * np.minimum(1, t / .006)


def noise(sec, lo, hi):
    n = int(sec * SR); f = np.fft.rfftfreq(n, 1 / SR)
    s = np.fft.rfft(rng.standard_normal(n)); s[(f < lo) | (f > hi)] = 0
    x = np.fft.irfft(s, n); return x / np.max(np.abs(x))


def room(x, sec=1.7, wet=.28):
    """Convolution with decaying noise, circular so the loop stays seamless."""
    m = int(sec * SR); ir = rng.standard_normal(m) * np.exp(-np.arange(m) / SR * 5.2 / sec); ir = lowpass(np.pad(ir, (0, len(x) - m)), 3200)
    y = np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(ir), len(x)); return x + y / np.max(np.abs(y) + 1e-9) * np.max(np.abs(x)) * wet


def calm():
    b = np.zeros(N); bar = 4 * BEAT
    chords = [("D3", "A3", "E4", "F#4"), ("B2", "F#3", "D4", "A4"), ("G2", "D3", "B3", "F#4"), ("A2", "E3", "B3", "D4"), ("D3", "A3", "E4", "F#4"), ("G2", "D3", "A3", "B3")]
    tune = ["A4", None, "F#4", None, "E4", None, None, "D4", "B4", None, "A4", None, "F#4", None, None, None]
    for i, c in enumerate(chords):
        for k, note in enumerate(c): add(b, i * 2 * bar, pad(hz(note), 2 * bar + 1.4), .30 if k else .42)
        for s in range(16):
            if s % 4 in (0, 3) or s % 8 == 6: add(b, i * 2 * bar + s * BEAT / 2, pluck(hz(c[(s * 3 + i) % 4]) * 2, 1.6, .6), .10 if s % 4 else .14)
        if i % 2 == 0:
            for s, note in enumerate(tune):
                if note: add(b, i * 2 * bar + s * BEAT / 2 + .012 * rng.random(), keys(hz(note)), .20)
    return room(lowpass(b, 5200))


def tension():
    b = np.zeros(N); bar = 4 * BEAT
    roots = ["D2", "D2", "A#1", "A#1", "G1", "A1"] ; top = [("D3", "F3", "A3"), ("D3", "F3", "A#3"), ("D3", "F3", "A#3"), ("D3", "G3", "A#3"), ("D3", "G3", "A#3"), ("C#3", "E3", "A3")]
    for i, r in enumerate(roots):
        for note in top[i]: add(b, i * 2 * bar, pad(hz(note), 2 * bar + 1.2), .24)
        for s in range(32):
            accent = s % 8 in (0, 3, 6)
            n = int(.34 * SR); t = np.arange(n) / SR; f = hz(r) * (2 if s % 8 == 6 else 1)
            x = np.tanh(2.2 * (np.sin(2 * np.pi * f * t) + .5 * np.sin(4 * np.pi * f * t))) * np.exp(-t * 11) * np.minimum(1, t / .004)
            add(b, i * 2 * bar + s * BEAT / 4 * 1.0, x, .34 if accent else .13)
        for beat in range(8):
            n = int(.3 * SR); t = np.arange(n) / SR
            if beat % 2 == 0: add(b, (i * 8 + beat) * BEAT, np.sin(2 * np.pi * (48 * t + 9 * (1 - np.exp(-t * 26)))) * np.exp(-t * 13), .55)
            add(b, (i * 8 + beat + .5) * BEAT, noise(.09, 5200, 11000) * np.exp(-np.arange(int(.09 * SR)) / SR * 60), .07)
    return room(lowpass(b, 6000), 1.1, .18)


def debrief():
    b = np.zeros(N); bar = 4 * BEAT
    chords = [("G2", "D3", "B3", "D4", "A4"), ("D3", "A3", "D4", "F#4", "A4"), ("E2", "B2", "G3", "D4", "B4"), ("C3", "G3", "E4", "G4", "D5"), ("G2", "D3", "B3", "D4", "G4"), ("D3", "A3", "D4", "F#4", "E4")]
    for i, c in enumerate(chords):
        for k, note in enumerate(c):
            add(b, i * 2 * bar, pad(hz(note), 2 * bar + 1.6), .22)
            add(b, i * 2 * bar + k * .035, keys(hz(note), 4.2), .24)
        for s, k in enumerate((2, 3, 4, 3, 2, 4, 3, 1)): add(b, i * 2 * bar + (s + .0) * BEAT, keys(hz(c[k]), 2.4), .13)
        add(b, i * 2 * bar + 4 * BEAT, keys(hz(c[-1]) * (1.5 if i % 2 else 1.0), 3.4), .15)
    return room(lowpass(b, 5600), 2.2, .34)


def tones(seq, sec, r=.16, bright=.5):
    n = int(sec * SR); b = np.zeros(n)
    for at, f, g in seq:
        m = n - int(at * SR); t = np.arange(m) / SR
        b[int(at * SR):] += g * (np.sin(2 * np.pi * f * t) + bright * np.sin(4 * np.pi * f * t) * np.exp(-t * 20)) * env(m, .003, r)
    return b


def thud(sec, f0, f1, k, grit, lo=180, hi=2600):
    n = int(sec * SR); t = np.arange(n) / SR
    f = f1 + (f0 - f1) * np.exp(-t * 34)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * k) + grit * noise(sec, lo, hi) * np.exp(-t * k * 2.1)


def step(i):
    n = int(.22 * SR); t = np.arange(n) / SR; x = np.zeros(n)
    for _ in range(26):                                             # grains of gravel under a boot
        at = int(min(.15, rng.exponential(.035)) * SR); g = noise(.012, 900 + 500 * rng.random(), 5200)
        m = min(len(g), n - at); x[at:at + m] += g[:m] * np.linspace(1, 0, len(g))[:m] * rng.uniform(.2, .8)
    return x * .5 + thud(.22, 120 + 12 * i, 62, 32, .12)


def write(out, name, x, peak=.7, q=5, loop=False):
    x = x - np.mean(x)
    if not loop:
        k = int(.004 * SR); x = x.copy(); x[:k] *= np.linspace(0, 1, k); x[-k * 4:] *= np.linspace(1, 0, k * 4)
    x = x / np.max(np.abs(x)) * peak
    with tempfile.TemporaryDirectory() as d:
        p = Path(d) / "a.wav"
        with wave.open(str(p), "wb") as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype("<i2").tobytes())
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(p), "-c:a", "libvorbis", "-q:a", str(q), str(Path(out) / (name + ".ogg"))], check=True)
    seam = abs(x[0] - x[-1]) if loop else 0
    print(f"{name:16s} {len(x)/SR:6.2f} s  rms {np.sqrt(np.mean(x**2)):.3f}  peak {np.max(np.abs(x)):.2f}  seam {seam:.4f}  {(Path(out)/(name+'.ogg')).stat().st_size/1024:.0f} KB")


if __name__ == "__main__":
    out = sys.argv[1]
    for name, f in (("music_calm", calm), ("music_tension", tension), ("music_debrief", debrief)): write(out, name, f(), .62, 4, True)
    write(out, "ui_hover", tones([(0, 1180, 1)], .07, .016, .2), .35)
    write(out, "correct", tones([(0, 659.3, .8), (.085, 987.8, 1)], .62), .6)
    write(out, "incorrect", tones([(0, 233.1, 1), (.12, 185.0, 1)], .5, .13, .7), .55)
    write(out, "pickup", thud(.2, 420, 210, 26, .5, 900, 6000), .55)
    write(out, "install", np.concatenate([thud(.13, 190, 90, 26, .8, 400, 5200), thud(.55, 210, 74, 11, .55, 300, 4200)]) , .72)
    for i in range(4): write(out, f"gravel_{i}", step(i), .55)
