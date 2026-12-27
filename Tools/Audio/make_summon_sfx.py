"""Synthesise the summon cue sounds (placeholders until real recordings):
WarHorn (Leviathan), WhaleMoan (Moby Dick), EldritchHorn (kraken), GhostWhispers (ghost ship).
Writes 16-bit mono WAVs to Assets/Naval/Resources/Audio/Sfx/<Kind>/. Needs only numpy.
Usage: python make_summon_sfx.py <project root>"""
import sys, os, wave
import numpy as np

R = 44100
rng = np.random.default_rng(7)

def env(n, a, r):
    e = np.ones(n)
    ai, ri = int(a * R), int(r * R)
    e[:ai] = np.linspace(0, 1, ai) ** 1.5
    e[-ri:] *= np.linspace(1, 0, ri) ** 2
    return e

def lowpass(x, cutoff):
    # one-pole low-pass, cutoff may be an array (Hz)
    c = np.broadcast_to(np.asarray(cutoff, float), x.shape)
    a = np.exp(-2 * np.pi * c / R)
    y = np.empty_like(x); s = 0.0
    for i in range(len(x)):
        s = (1 - a[i]) * x[i] + a[i] * s
        y[i] = s
    return y

def saw(phase):
    return 2 * (phase % 1.0) - 1

def brass(f, dur, bright, vib=4.5, vibd=0.006, detune=(0.0,), growl=0.0):
    n = int(dur * R); t = np.arange(n) / R
    out = np.zeros(n)
    for d in detune:
        ff = f(t) * (1 + d) * (1 + vibd * np.sin(2 * np.pi * vib * t))
        ph = np.cumsum(ff) / R
        out += saw(ph)
    out /= len(detune)
    if growl:
        out *= 1 + growl * np.sin(2 * np.pi * 31 * t)
    return lowpass(out, bright(t)), t

def reverb(x, wet=0.35, taps=((0.031, .5), (0.047, .4), (0.071, .33), (0.113, .25), (0.167, .18), (0.233, .12))):
    y = x.copy()
    for d, g in taps:
        k = int(d * R)
        y[k:] += x[:-k] * g * wet * 2
    tail = np.zeros(int(1.2 * R)); y = np.concatenate([y, tail])
    for d, g in taps:
        k = int(d * R * 3)
        y[k:] += y[:-k] * g * wet * 0.5
    return y

def norm(x, peak=0.89):
    return x / (np.max(np.abs(x)) + 1e-9) * peak

def write(root, kind, name, x):
    d = os.path.join(root, "Assets", "Naval", "Resources", "Audio", "Sfx", kind)
    os.makedirs(d, exist_ok=True)
    p = os.path.join(d, name + ".wav")
    with wave.open(p, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print(p, f"{len(x)/R:.1f}s")

def war_horn(seed):
    # A long, rising-then-held horn blast (conch / war horn): low saw, opening filter, slight pitch scoop.
    dur = 3.2
    base = 98 * (1 + 0.03 * seed)
    f = lambda t: base * (0.94 + 0.06 * np.minimum(1, t / 0.35)) * (1 - 0.03 * np.clip((t - 2.6) / 0.6, 0, 1))
    bright = lambda t: 300 + 1400 * np.minimum(1, t / 0.5) * (1 - 0.4 * np.clip((t - 2.4) / 0.8, 0, 1))
    x, t = brass(f, dur, bright, detune=(0, 0.004, -0.003))
    x += 0.25 * brass(lambda t: f(t) * 2, dur, bright, detune=(0.002,))[0]
    breath = lowpass(rng.standard_normal(len(t)), 2500) * 0.06
    x = (x + breath) * env(len(t), 0.25, 0.7)
    return norm(reverb(x, 0.45))

def whale_moan(seed):
    # A deep, slow, gliding moan with a wobble: two partials sweeping down then up.
    dur = 3.6
    n = int(dur * R); t = np.arange(n) / R
    f0 = 70 + 8 * seed
    glide = f0 * (1.6 - 0.7 * np.sin(np.pi * t / dur) + 0.15 * np.sin(2 * np.pi * 0.7 * t))
    ph = np.cumsum(glide) / R
    x = np.sin(2 * np.pi * ph) + 0.45 * np.sin(4 * np.pi * ph + 0.3) + 0.2 * np.sin(6 * np.pi * ph)
    x *= 1 + 0.35 * np.sin(2 * np.pi * 5.5 * t)
    x += lowpass(rng.standard_normal(n), 400) * 0.08
    x = lowpass(x, 1200) * env(n, 0.6, 1.4)
    return norm(reverb(x, 0.6))

def eldritch_horn(seed):
    # A colossal, dissonant fog-horn: low detuned saws a tritone apart, growling, falling at the end.
    dur = 4.0
    base = 46 + 3 * seed
    f = lambda t: base * (1 - 0.08 * np.clip((t - 2.8) / 1.2, 0, 1))
    bright = lambda t: 180 + 700 * np.minimum(1, t / 1.0)
    a, t = brass(f, dur, bright, vib=1.3, vibd=0.012, detune=(0, 0.011, -0.009), growl=0.35)
    b, _ = brass(lambda t: f(t) * 1.414, dur, bright, vib=1.1, vibd=0.015, detune=(0.006, -0.012), growl=0.25)
    c, _ = brass(lambda t: f(t) * 0.5, dur, lambda t: 140 + 0 * t, detune=(0,))
    x = (a + 0.6 * b + 0.8 * c) * env(len(t), 0.9, 1.2)
    return norm(reverb(x, 0.7))

def ghost_whispers(seed):
    # Many breathy, formant-filtered noise "words" overlapping, panned in time, with a cold airy bed.
    dur = 3.4
    n = int(dur * R); t = np.arange(n) / R
    x = lowpass(rng.standard_normal(n), 900) * 0.15 * env(n, 0.8, 1.0)
    for i in range(14):
        st = rng.uniform(0, dur - 0.7); ln = rng.uniform(0.25, 0.65)
        s0, s1 = int(st * R), int((st + ln) * R)
        m = s1 - s0
        noise = rng.standard_normal(m)
        # sweeping "vowel" formant: band = low-pass(high) - low-pass(low)
        fc = rng.uniform(900, 2600) * (1 + 0.4 * np.sin(np.linspace(0, rng.uniform(2, 6), m)))
        band = lowpass(noise, fc * 1.3) - lowpass(noise, fc * 0.7)
        syll = np.abs(np.sin(np.linspace(0, np.pi * rng.integers(2, 5), m))) ** 1.5
        x[s0:s1] += band * syll * np.hanning(m) * rng.uniform(0.6, 1.2)
    return norm(reverb(x, 0.65), 0.8)

if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    for i in range(2):
        write(root, "WarHorn", f"warhorn_{i}", war_horn(i))
        write(root, "WhaleMoan", f"whalemoan_{i}", whale_moan(i))
        write(root, "EldritchHorn", f"eldritchhorn_{i}", eldritch_horn(i))
        write(root, "GhostWhispers", f"ghostwhispers_{i}", ghost_whispers(i))
