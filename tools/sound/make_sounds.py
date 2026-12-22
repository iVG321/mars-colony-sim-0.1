"""Makes every sound in game/sound from nothing: filtered noise, struck-metal modes and a few tuned tones. No recordings, so no
licences to track (see game/sound/SOURCES.md). Same seed, same sounds.

  pip install numpy; ffmpeg with libvorbis on PATH
  python tools/sound/make_sounds.py              all of them, then the measurements
  python tools/sound/make_sounds.py wind pump    only those whose name starts with a word
  python tools/sound/make_sounds.py --check      only measure what is in game/sound (exit code 1 on a clip, a click at a seam or a silent file)

The machines are tuned to one chord (D and A, a little F#), so a base that runs well hums in tune.
Every loop is made in a ring (noise by random phases, tones with whole cycles, hits that wrap round), so it has no seam.
"""
import os, subprocess, sys, wave, zlib
import numpy as np

SR = 44100
OUT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "sound"))
D1, A1, D2, A2, D3, A3, D4, FS4, A4, D5, FS5, A5, D6 = 36.71, 55.0, 73.42, 110.0, 146.83, 220.0, 293.66, 369.99, 440.0, 587.33, 739.99, 880.0, 1174.66
SOUNDS = {}
WAV = {"room": 2, "reactor": 2}      # pure tones show the tiny step Ogg leaves at a loop's ends: these stay WAV, at half the rate
rng = np.random.default_rng(1)


def sound(name, peak_db=-6.0, rms_db=None, loop=False):
    """peak_db: the loudest sample of a one-shot. rms_db: the mean level of a loop (its peak still stays under -3 dB)."""
    def deco(f):
        SOUNDS[name] = (f, peak_db, rms_db, loop)
        return f
    return deco


# ---- building blocks
def T(s): return np.arange(int(s * SR)) / SR
def db(x): return 10 ** (x / 20)


def ring_noise(n, shape):
    """Noise that joins its own start: random phases under shape(f), scaled to rms 1."""
    f = np.fft.rfftfreq(n, 1 / SR)
    spec = shape(np.maximum(f, 1e-3)) * np.exp(2j * np.pi * rng.random(len(f)))
    spec[0] = 0
    x = np.fft.irfft(spec, n)
    return x / (np.sqrt(np.mean(x * x)) + 1e-12)


def band(lo, hi, slope=0.0, edge=2):
    """A band from lo to hi with soft edges; slope in powers of f inside it (-0.5 pink, -1 brown)."""
    return lambda f: (f / lo) ** slope / np.sqrt(1 + (lo / f) ** (2 * edge)) / np.sqrt(1 + (f / hi) ** (2 * edge))


def peak(f0, q):
    return lambda f: 1 / np.sqrt(1 + (q * (f / f0 - f0 / f)) ** 2)


def ring_filter(x, shape):
    f = np.maximum(np.fft.rfftfreq(len(x), 1 / SR), 1e-3)
    return np.fft.irfft(np.fft.rfft(x) * shape(f), len(x))


def drift(n, rate, depth):
    """A slow wander round 1 that joins its own start (gusts, load changes). rate in Hz."""
    return np.exp(depth * ring_noise(n, lambda f: np.exp(-(f / rate) ** 2)))


def ring_tone(n, f0, amp=1.0, wobble=0.0, wobble_hz=0.3, ph=None):
    """A tone with a whole number of cycles in the ring."""
    k = max(1, round(f0 * n / SR))
    t = np.arange(n) / n
    ph = rng.random() * 2 * np.pi if ph is None else ph
    m = wobble * ring_noise(n, lambda f: np.exp(-(f / wobble_hz) ** 2)) if wobble else 0
    return amp * np.sin(2 * np.pi * k * t + ph + m)


def put(x, y, at_s):
    """Adds y into the ring x from at_s on, round the end."""
    i = (int(at_s * SR) + np.arange(len(y))) % len(x)
    np.add.at(x, i, y)


def noise(n, shape): return ring_noise(max(n, 64), shape)[:n]


def decay(n, s, attack=0.001):
    t = np.arange(n) / SR
    return np.exp(-t / s) * np.minimum(1, t / attack)


def strike(freqs, decays, amps, dur, attack=0.0006):
    """Struck metal: a handful of modes, each ringing down on its own."""
    t = T(dur)
    x = np.zeros(len(t))
    for f, d, a in zip(freqs, decays, amps):
        x += a * np.exp(-t / d) * np.sin(2 * np.pi * f * (1 + 0.004 * np.exp(-t / 0.01)) * t + rng.random() * 6.28)
    return x * np.minimum(1, t / attack)


def plate(f0, dur, n=9, ring=0.12, dull=1.0):
    """A panel or a hatch hit: stretched, uneven modes over f0; the high ones die first."""
    fr = f0 * np.array([1, 1.59, 2.14, 2.65, 3.16, 3.89, 4.6, 5.7, 7.2, 8.9])[:n] * (1 + 0.03 * rng.standard_normal(n))
    return strike(fr, ring / (fr / f0) ** 0.8, (fr / f0) ** -dull * (0.6 + 0.8 * rng.random(n)), dur)


def fade(x, a=0.002, b=0.01):
    x = x.copy()
    na, nb = int(a * SR), int(b * SR)
    if na: x[:na] *= (np.linspace(0, 1, na) if x.ndim == 1 else np.linspace(0, 1, na)[:, None])
    if nb: x[-nb:] *= (np.linspace(1, 0, nb) ** 2 if x.ndim == 1 else (np.linspace(1, 0, nb) ** 2)[:, None])
    return x


def add(x, y, at_s, g=1.0):
    i = int(at_s * SR)
    m = min(len(y), len(x) - i)
    if m > 0: x[i:i + m] += g * y[:m]


def room(x, s=0.25, wet=0.2, lo=200, hi=3500, tail=None):
    """A small room round a one-shot: a short burst of decaying noise, two of them for the two ears."""
    tail = tail or s * 3
    n = int(tail * SR)
    dry = np.concatenate([x, np.zeros(n)])
    N = len(dry)
    out = []
    for _ in range(2):
        ir = noise(n, band(lo, hi, -0.3)) * np.exp(-np.arange(n) / SR / (s / 2.3))
        ir[:int(0.004 * SR)] = 0
        w = np.fft.irfft(np.fft.rfft(dry, 2 * N) * np.fft.rfft(ir, 2 * N), 2 * N)[:N]
        out.append(dry + wet * w / (np.max(np.abs(w)) + 1e-9) * np.max(np.abs(x)))
    return np.stack(out, 1)


def stereo(mid, l, r, width=0.6):
    return np.stack([mid + width * l, mid + width * r], 1)


# ---- the beds
@sound("wind", rms_db=-24, loop=True)
def _():
    n = 32 * SR
    def ear(seed_mix):
        x = 0.9 * ring_noise(n, band(55, 260, -0.9)) * drift(n, 0.12, 0.45)
        for f0, q in ((190, 7), (265, 9), (340, 11), (455, 12)):      # the wind finding edges to sing on
            x += 0.16 * ring_noise(n, peak(f0, q)) * drift(n, 0.09, 0.9) ** 1.3
        return x + 0.10 * ring_noise(n, band(500, 1800, -0.7)) * drift(n, 0.2, 0.7)
    return stereo(ear(0), ear(1), ear(2), 0.75)


@sound("storm", rms_db=-20, loop=True)
def _():
    n = 26 * SR
    gust = drift(n, 0.28, 0.42)
    def ear():
        x = 1.0 * ring_noise(n, band(40, 420, -0.6)) * drift(n, 0.35, 0.35)
        for f0, q in ((230, 6), (375, 8), (560, 9)):
            x += 0.28 * ring_noise(n, peak(f0, q)) * drift(n, 0.25, 0.8)
        # sand: thousands of grains against a hull, thick in the gusts
        g = np.zeros(n)
        k = rng.integers(0, n, 9000)
        g[k] = rng.standard_normal(9000) * (rng.random(9000) ** 3)
        sand = ring_filter(g, band(1500, 5200, 0))
        return x + 0.55 * sand / np.std(sand) * gust ** 1.5 * 0.5 + 0.3 * ring_noise(n, band(700, 3000, -0.6)) * gust
    return stereo(ear(), ear(), ear(), 0.8) * gust[:, None]


@sound("room", rms_db=-27, loop=True)
def _():
    n = 20 * SR
    def ear():
        x = 0.50 * ring_noise(n, band(90, 420, -0.8)) + 0.05 * ring_noise(n, band(1200, 5000, -0.6))     # air in the ducts
        for f, a in ((D2, 0.55), (A2, 0.30), (D3, 0.22), (A3, 0.06), (D4, 0.05)):
            x += ring_tone(n, f + rng.choice([-0.1, 0.05, 0.15]), a) * drift(n, 0.15, 0.18)
        return x
    return stereo(0.7 * ear(), ear(), ear(), 0.6)


# ---- the machines (mono: the game places them)
@sound("fan", rms_db=-23, loop=True)
def _():
    n = 9 * SR
    x = ring_noise(n, band(120, 900, -0.6)) + 0.35 * ring_noise(n, peak(D4, 30)) + 0.25 * ring_noise(n, peak(2 * D4, 40))
    return x * drift(n, 0.5, 0.06) + ring_tone(n, D3, 0.25, 0.3) + ring_tone(n, D4, 0.12, 0.6)


@sound("pump", rms_db=-24, loop=True)
def _():
    n, x = 10 * SR, None
    x = 0.35 * ring_tone(n, A2, 0.6, 0.2) + 0.12 * ring_tone(n, A3, 0.5, 0.4) + 0.12 * ring_noise(n, band(150, 600, -0.6))
    for i in range(12):
        at = i * 10 / 12 + rng.normal(0, 0.012)
        m = int(0.5 * SR); t = np.arange(m) / SR
        thump = np.sin(2 * np.pi * (58 * t + 14 * 0.03 * (1 - np.exp(-t / 0.03)))) * decay(m, 0.075, 0.012)
        slosh = noise(m, band(260, 850, -0.4)) * np.sin(np.pi * np.minimum(1, t / 0.42)) ** 2 * (0.8 + 0.4 * rng.random())
        put(x, 1.5 * thump, at); put(x, 0.45 * slosh, at + 0.12)
    return x


@sound("compressor", rms_db=-23, loop=True)
def _():
    n = 10 * SR
    x = 0.5 * ring_tone(n, A1, 0.7, 0.1) + 0.3 * ring_tone(n, A2, 0.7, 0.15) + 0.15 * ring_noise(n, band(200, 1200, -0.5))
    for i in range(26):
        m = int(0.3 * SR)
        put(x, (0.95 if i % 2 else 0.75) * noise(m, band(70, 480, -0.4)) * decay(m, 0.06, 0.01), i * 10 / 26 + rng.normal(0, 0.004))
        put(x, 0.10 * plate(610, 0.15, 6, 0.03), i * 10 / 26 + 0.045 + rng.normal(0, 0.004))
    m = int(0.9 * SR)
    put(x, 0.32 * noise(m, band(1200, 4500, -0.2)) * decay(m, 0.2, 0.01), 6.3)      # the relief valve, once a round
    return x


@sound("reactor", rms_db=-22, loop=True)
def _():
    n = 14 * SR
    x = 0.15 * ring_noise(n, band(50, 300, -0.8))
    for k, a in ((1, 0.25), (2, 0.8), (3, 0.5), (4, 0.5), (6, 0.34), (8, 0.2), (12, 0.07)):      # Stirling engines: pistons, not a transformer
        x += (ring_tone(n, D1 * k, a) + ring_tone(n, D1 * k + 0.22 * np.sqrt(k), 0.5 * a)) * drift(n, 0.2, 0.08)
    return x


@sound("furnace", rms_db=-22, loop=True)
def _():
    n = 12 * SR
    x = (ring_noise(n, band(45, 380, -0.7)) + 0.12 * ring_noise(n, band(500, 2500, -0.6))) * drift(n, 7, 0.16) * drift(n, 0.4, 0.15)
    for _ in range(34):
        m = int(0.05 * SR)
        put(x, rng.random() ** 2 * 1.3 * noise(m, band(700, 3500, -0.3)) * decay(m, 0.008, 0.0008), rng.random() * 12)
    return x + ring_tone(n, D2, 0.3, 0.2)


@sound("drill", rms_db=-22, loop=True)
def _():
    n = 11 * SR
    grind = np.zeros(n)
    for _ in range(560):      # teeth catching on stones
        m = int(0.12 * SR)
        put(grind, (0.3 + rng.random() ** 2) * (noise(m, band(90, 900, -0.4)) + 0.25 * plate(210, 0.12, 6, 0.03)) * decay(m, 0.022, 0.002), rng.random() * 11)
    load = drift(n, 0.35, 0.22)
    return 0.8 * grind * load + (0.4 * ring_tone(n, A1, 0.8, 0.8, 0.6) + 0.25 * ring_tone(n, A2, 0.8, 1.2, 0.6) + 0.10 * ring_tone(n, A3, 0.8, 2.0, 0.6)) / load


@sound("rotor", rms_db=-24, loop=True)
def _():
    n = 12 * SR
    t = np.arange(n) / n
    sweep = 0.5 + 0.5 * np.sin(2 * np.pi * 15 * t)      # three blades, five turns
    return ring_noise(n, band(70, 320, -0.6)) * (0.25 + sweep ** 3) + 0.35 * ring_noise(n, band(320, 1100, -0.6)) * np.roll(sweep, SR // 20) ** 4 + ring_tone(n, D3, 0.10, 0.3)


@sound("grow", rms_db=-27, loop=True)
def _():
    n = 14 * SR
    x = 0.5 * ring_noise(n, band(100, 500, -0.8)) + ring_tone(n, D3, 0.12) + ring_tone(n, A3, 0.06)
    for _ in range(150):      # nutrient water running back to the tank: a bubble is a short rising note
        m = int(0.09 * SR); t = np.arange(m) / SR
        f = rng.uniform(420, 1500)
        put(x, rng.random() ** 2 * 0.75 * np.sin(2 * np.pi * (f * t + f * 1.6 * t * t)) * decay(m, 0.014 * 900 / f + 0.006, 0.002), rng.random() * 14)
    return x


@sound("workshop", rms_db=-25, loop=True)
def _():
    n = 16 * SR
    on = np.clip(ring_filter((np.arange(n) / n < 0.45).astype(float), lambda f: np.exp(-(f / 1.2) ** 2)), 0, 1)      # the lathe runs, then somebody measures
    x = 0.25 * ring_noise(n, band(120, 500, -0.7))
    x += on * (0.45 * ring_tone(n, A3, 0.6, 0.8) + 0.22 * ring_tone(n, 2 * A3, 0.5, 1.2) + 0.22 * ring_noise(n, band(900, 3200, -0.3)) * drift(n, 5, 0.25))
    at = 8.2
    for k in (3, 2, 4):
        for _ in range(k):
            put(x, (1.0 + 0.5 * rng.random()) * plate(rng.uniform(395, 430), 0.4, 9, 0.09), at); at += rng.uniform(0.30, 0.42)
        at += rng.uniform(0.9, 1.4)
    return x


@sound("tools", rms_db=-25, loop=True)
def _():
    n = 15 * SR
    x = 0.02 * ring_noise(n, band(100, 500, -0.6))
    def ratchet(at, k):
        for i in range(k): put(x, (0.5 + 0.3 * rng.random()) * plate(1050, 0.08, 6, 0.014), at + i * 0.052)
    def driver(at, s):
        m = int(s * SR); t = np.arange(m) / SR
        f = 185 * (1 - np.exp(-t / 0.09)) + 40
        e = np.minimum(1, t / 0.03) * np.minimum(1, (s - t) / 0.06)
        put(x, 0.5 * e * (np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.5 * np.sin(4 * np.pi * np.cumsum(f) / SR) + 0.35 * noise(m, band(500, 2400, -0.4))), at)
    ratchet(0.4, 7); ratchet(1.05, 6); driver(2.6, 0.8); driver(3.9, 0.55)
    for a in (6.0, 6.55, 7.05): put(x, 1.3 * plate(265, 0.5, 9, 0.08), a)
    ratchet(9.0, 8); driver(10.4, 1.0); put(x, 1.1 * plate(330, 0.5, 9, 0.07), 12.6); ratchet(13.3, 5)
    return x


@sound("rover", rms_db=-23, loop=True)
def _():
    n = 9 * SR
    x = 0.42 * ring_tone(n, A3, 0.7, 2.2, 0.5) + 0.22 * ring_tone(n, 2 * A3, 0.6, 4.4, 0.5) + 0.10 * ring_tone(n, 3 * A3, 0.5, 6, 0.5)
    lugs = 0.65 + 0.35 * np.sin(2 * np.pi * 99 * np.arange(n) / n)
    grit = np.zeros(n)
    k = rng.integers(0, n, 7000); grit[k] = rng.standard_normal(7000) * rng.random(7000) ** 2
    grit = ring_filter(grit, band(180, 1500, -0.3)); grit /= np.std(grit)
    return x + 0.55 * grit * lugs * drift(n, 1.2, 0.25) + 0.45 * ring_noise(n, band(40, 160, -0.5))


@sound("leak", rms_db=-22, loop=True)
def _():
    n = 7 * SR
    return (ring_noise(n, band(900, 6500, -0.1)) + 0.7 * ring_noise(n, peak(1750, 9)) + 0.4 * ring_noise(n, peak(2900, 14))) * drift(n, 6, 0.12)


# ---- things that happen
def lock(out):
    dur = 3.0
    x = np.zeros(int(dur * SR)); t = T(dur)
    add(x, plate(150, 0.7, 10, 0.12), 0.0, 1.0); add(x, plate(420, 0.4, 9, 0.05), 0.06, 0.45)      # the latch goes over
    n = len(x)
    if out:      # air pumped back: the hiss dulls and dies as the pressure goes
        e = np.clip((t - 0.25) / 0.12, 0, 1) * np.exp(-np.maximum(0, t - 0.4) / 0.62)
        bright, dull = noise(n, band(900, 5000, -0.3)), noise(n, band(150, 700, -0.5))
        k = np.exp(-np.maximum(0, t - 0.3) / 0.35)
        x += 0.38 * e * (k * bright + (1 - k) * 1.3 * dull)
        add(x, plate(118, 0.6, 7, 0.10, 1.6), 2.25, 0.55)      # the outer hatch, with no air left to carry the top of it
    else:        # air let in: it rises, brightens and stops short
        e = np.clip((t - 0.25) / 1.3, 0, 1) ** 1.6 * (1 / (1 + np.exp((t - 1.95) / 0.035)))
        k = np.clip((t - 0.3) / 1.2, 0, 1)
        x += 0.42 * e * (k * noise(n, band(900, 5000, -0.3)) + (1 - k) * 1.3 * noise(n, band(150, 700, -0.5)))
        add(x, plate(165, 0.8, 10, 0.15), 2.1, 0.8)
    return room(fade(x, 0, 0.1), 0.35, 0.22)


for _i in (1, 2):
    sound(f"lock_out_{_i}", -7)(lambda: lock(True))
    sound(f"lock_in_{_i}", -7)(lambda: lock(False))


def boot(deck):
    n = int(0.26 * SR)
    x = np.zeros(n)
    def step(at, g):
        m = int(0.16 * SR); t = np.arange(m) / SR
        if deck:
            y = 0.8 * np.sin(2 * np.pi * rng.uniform(88, 104) * t) * decay(m, 0.022, 0.003) + 0.22 * plate(rng.uniform(270, 320), 0.16, 6, 0.025, 1.3) + 0.12 * noise(m, band(300, 1800, -0.5)) * decay(m, 0.012, 0.002)
        else:      # soft ground gives: a crunch of grains under a dull weight
            y = 0.5 * np.sin(2 * np.pi * rng.uniform(60, 74) * t) * decay(m, 0.03, 0.006)
            g2 = np.zeros(m); k = rng.integers(0, m, 170); g2[k] = rng.standard_normal(170) * np.exp(-k / SR / 0.032)
            c = np.convolve(g2, noise(256, band(350, 2600, -0.3)) * np.hanning(256), "same")
            y = y + 0.5 * c / np.max(np.abs(c))
        add(x, y, at, g)
    step(0.0, 1.0); step(0.075 + 0.02 * rng.random(), 0.45)      # heel, then toe
    return fade(x, 0.001, 0.04)


for _i in range(1, 6):
    sound(f"boot_dust_{_i}", -10)(lambda: boot(False))
    sound(f"boot_deck_{_i}", -10)(lambda: boot(True))


def spin(down):
    dur = 2.6 if down else 1.9
    t = T(dur); u = t / dur
    f = D4 * (np.exp(-2.6 * u) if down else 0.12 + 0.88 * (1 - np.exp(-3.2 * u)))
    ph = 2 * np.pi * np.cumsum(f) / SR
    e = (1 - u) ** 1.4 if down else np.sin(np.pi * np.minimum(1, u * 1.02)) ** 0.8 * (1 - 0.3 * u)
    x = e * (0.55 * np.sin(ph) + 0.3 * np.sin(2 * ph + 1) + 0.12 * np.sin(3 * ph)) + 0.35 * e * noise(len(t), band(120, 700, -0.6))
    k = plate(240, 0.4, 8, 0.05)
    add(x, k, 0.0, 0.5)      # the contactor
    return room(fade(x, 0.001, 0.15), 0.2, 0.12)


sound("spin_down", -9)(lambda: spin(True))
sound("spin_up", -10)(lambda: spin(False))


@sound("built", -8)
def _():
    x = np.zeros(int(1.3 * SR))
    add(x, plate(130, 0.9, 10, 0.16), 0, 1.0); add(x, plate(131, 0.9, 10, 0.14), 0.23, 0.8)
    for i, f in enumerate((D4, A4)): add(x, bell(f, 0.9, 0.5, 0.3), 0.42 + 0.13 * i, 0.38)
    return room(x, 0.4, 0.2)


@sound("broke", -6)
def _():
    x = np.zeros(int(1.6 * SR))
    add(x, plate(205, 0.9, 10, 0.2, 0.7), 0, 1.0); add(x, plate(515, 0.5, 9, 0.09, 0.6), 0.11, 0.5); add(x, plate(390, 0.5, 9, 0.08, 0.6), 0.29, 0.35)
    n = int(1.1 * SR); t = np.arange(n) / SR
    f = 150 * np.exp(-t / 0.55) + 18
    add(x, np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR)) * 0.14 * np.exp(-t / 0.4) + 0.2 * noise(n, band(90, 600, -0.5)) * np.exp(-t / 0.35), 0.04, fade(np.ones(n), 0, 0.5))
    return room(x, 0.35, 0.18)


@sound("puncture", -4)
def _():
    x = np.zeros(int(2.4 * SR)); n = len(x); t = T(2.4)
    m = int(0.03 * SR)
    add(x, noise(m, band(200, 9000, -0.2)) * decay(m, 0.005, 0.0004), 0, 0.5)
    add(x, plate(95, 1.0, 10, 0.22, 0.8), 0.002, 0.9)
    x += 0.35 * noise(n, band(900, 6500, -0.1)) * np.clip((t - 0.03) / 0.03, 0, 1) * np.exp(-t / 0.75)
    return room(fade(x, 0, 0.2), 0.4, 0.2)


@sound("landing", -5)
def _():
    t = T(7.0); n = len(t)
    e = np.minimum(1, (t / 2.6)) ** 1.8 * (1 / (1 + np.exp((t - 4.0) / 0.10)))
    x = e * (noise(n, band(35, 320, -0.7)) * (1 + 0.25 * noise(n, band(9, 22))) + 0.18 * noise(n, band(400, 1800, -0.6)))
    add(x, plate(62, 1.4, 8, 0.25, 1.4), 4.12, 1.6)                      # down on its legs
    d = np.clip((t - 3.4) / 0.5, 0, 1) * np.exp(-np.maximum(0, t - 4.0) / 0.9)
    x += 0.22 * d * noise(n, band(700, 3200, -0.5))                       # the dust it threw comes back down
    return room(fade(x, 0.02, 0.6), 0.6, 0.12, 80, 1200)


@sound("drop", -7)
def _():
    x = np.zeros(int(1.6 * SR)); n = len(x)
    add(x, plate(74, 1.0, 9, 0.16, 1.3), 0.05, 1.2); add(x, plate(82, 0.8, 8, 0.1, 1.3), 0.33, 0.45)
    x += 0.2 * noise(n, band(500, 2600, -0.5)) * decay(n, 0.33, 0.02)
    return room(x, 0.4, 0.12, 80, 1200)


# ---- HALE-9's signals: soft struck tones, one family
def bell(f, dur, ring, bite=0.6):
    t = T(dur)
    m = bite * np.exp(-t / (0.18 * ring + 0.03))
    x = np.sin(2 * np.pi * f * t + m * 1.6 * np.sin(2 * np.pi * 2 * f * t) + 0.5 * m * np.sin(2 * np.pi * 3.01 * f * t)) + 0.25 * np.exp(-t / (ring * 0.4)) * np.sin(2 * np.pi * 2.003 * f * t)
    return fade(x * np.exp(-t / ring) * np.minimum(1, t / 0.004), 0, min(0.05, dur / 4))


def tune(notes, dur, wet=0.22, size=0.5):
    x = np.zeros(int(dur * SR))
    for at, f, ring, bite, g in notes: add(x, bell(f, min(dur - at, ring * 5), ring, bite), at, g)
    return room(x, size, wet, 300, 4000)


sound("alarm", -5)(lambda: tune([(a + b, f, 0.16, 1.3, 1.0) for a in (0, 0.78) for b, f in ((0, A4), (0.17, D5), (0.34, A4))], 1.9, 0.14, 0.3))
sound("warning", -8)(lambda: tune([(0, D5, 0.32, 0.6, 1.0), (0.24, A4, 0.45, 0.6, 0.9)], 1.7))
sound("goal", -8)(lambda: tune([(0, D4, 0.6, 0.4, 0.8), (0.14, A4, 0.6, 0.4, 0.8), (0.28, D5, 0.7, 0.4, 0.8), (0.42, FS5, 1.1, 0.35, 0.75)], 3.0, 0.3, 0.8))
sound("birth", -9)(lambda: tune([(0, FS5, 0.6, 0.25, 0.6), (0.3, A5, 0.6, 0.25, 0.6), (0.6, D6, 0.9, 0.2, 0.5), (1.2, A5, 1.2, 0.2, 0.5)], 3.6, 0.35, 0.9))
sound("death", -7)(lambda: tune([(0, D3, 1.6, 0.8, 1.0), (0.02, A2, 1.9, 0.4, 0.8), (1.5, D3 * 0.8909, 2.2, 0.6, 0.8)], 6.0, 0.35, 1.4))
sound("clear", -10)(lambda: tune([(0, A4, 0.5, 0.35, 0.7), (0.2, D5, 0.9, 0.3, 0.8)], 2.2, 0.28, 0.7))


# ---- the console: real keys on a metal desk
def key(f, body, dur=0.09):
    n = int(dur * SR)
    x = 0.5 * noise(n, band(1200, 6000, -0.3)) * decay(n, 0.0028, 0.0003)
    x += 0.45 * strike([f, f * 1.7, f * 2.9], [0.011, 0.007, 0.004], [1, 0.6, 0.35], dur, 0.0003) + 0.9 * body * strike([172, 246], [0.014, 0.010], [1, 0.5], dur, 0.001)
    return x


def click():
    x = np.zeros(int(0.14 * SR)); f = rng.uniform(1500, 1750)
    add(x, key(f, 1.0), 0); add(x, key(f * 1.25, 0.3, 0.06), 0.052 + 0.01 * rng.random(), 0.28)      # down, and up again
    return fade(x, 0.0003, 0.02)


for _i in range(1, 5): sound(f"click_{_i}", -11)(click)


@sound("place", -8)
def _():
    x = np.zeros(int(0.5 * SR)); n = len(x)
    add(x, plate(112, 0.45, 8, 0.07, 1.3), 0, 1.0); add(x, key(900, 1.0), 0.0, 0.5)
    x += 0.16 * noise(n, band(400, 2400, -0.5)) * decay(n, 0.06, 0.004)
    return fade(x, 0.0005, 0.08)


@sound("refuse", -11)
def _():
    x = np.zeros(int(0.4 * SR))
    for at, f in ((0, 196.0), (0.13, 174.6)): add(x, bell(f, 0.2, 0.05, 1.0), at, 1.0); add(x, key(700, 1.0), at, 0.35)
    return fade(x, 0.0005, 0.05)


def lever(up):
    x = np.zeros(int(0.6 * SR))
    add(x, key(780, 1.5), 0, 1.0); add(x, plate(300, 0.25, 7, 0.03), 0.045, 0.35)
    for at, f in ((0.05, A3 if up else D4), (0.13, D4 if up else A3)): add(x, bell(f, 0.4, 0.13, 0.25), at, 0.3)
    return fade(x, 0.0005, 0.08)


sound("pause", -11)(lambda: lever(False))
sound("run", -11)(lambda: lever(True))


# ---- writing and measuring
def path_of(name): return os.path.join(OUT, name + (".wav" if name in WAV else ".ogg"))


def write(name):
    global rng
    f, peak_db, rms_db, loop = SOUNDS[name]
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    x = f()
    x = x - np.mean(x, 0)
    if rms_db is not None:
        x *= db(rms_db) / np.sqrt(np.mean(x * x))
        top = np.max(np.abs(x))
        if top > db(-3.5):      # a loop with a few hard hits: round them off, never clip them
            lim = db(-3.5); knee = lim * 0.6
            a = np.abs(x); x = np.where(a > knee, np.sign(x) * (knee + (lim - knee) * np.tanh((a - knee) / (lim - knee))), x)
    else:
        x *= db(peak_db) / np.max(np.abs(x))
        if not loop: x = fade(x, 0, 0.01)
    raw = (np.clip(x, -1, 1) * 32767).astype("<i2").tobytes()
    ch = 1 if x.ndim == 1 else 2
    if name in WAV:
        k = WAV[name]; n = len(x) // k
        lo = np.fft.irfft(np.fft.rfft(x, axis=0)[:n // 2 + 1], n, axis=0) / k      # the ring at the lower rate: still a ring
        with wave.open(path_of(name), "wb") as w:
            w.setnchannels(ch); w.setsampwidth(2); w.setframerate(SR // k)
            w.writeframes((np.clip(lo, -1, 1) * 32767).astype("<i2").tobytes())
        return
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", str(ch), "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact",
                    "-c:a", "libvorbis", "-q:a", "5", path_of(name)], input=raw, check=True)


def read(path):
    ch = int(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=channels", "-of", "csv=p=0", path], capture_output=True, text=True, check=True).stdout.strip())
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", path, "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4").reshape(-1, ch)


def check():
    bad = 0
    print(f"{'sound':14}{'s':>6}{'ch':>3}{'peak dB':>9}{'rms dB':>8}{'centre Hz':>10}{'seam dB':>9}   seam: the step from a loop's end to its start")
    for name in sorted(SOUNDS):
        x = read(path_of(name)).astype(float)
        loop, rate = SOUNDS[name][3], SR // WAV.get(name, 1)
        top, rms = 20 * np.log10(np.max(np.abs(x)) + 1e-9), 10 * np.log10(np.mean(x * x) + 1e-12)
        p = np.abs(np.fft.rfft(x.mean(1))) ** 2
        f = np.fft.rfftfreq(len(x), 1 / rate)
        # a click shows in the slope of the slope, which music and noise keep small
        d = np.abs(np.diff(np.concatenate([x, x[:400]]), 2, axis=0)).max(1)
        step = d[len(x) - 3:len(x) + 1].max()
        seam = 20 * np.log10(step + 1e-9)      # a step this small, or no bigger than the sound's own, cannot be heard as a click
        wrong = top > -1.5 or rms < -60 or (loop and seam > -56 and step > np.quantile(d[:len(x) - 3], 0.999))
        bad += wrong
        print(f"{name:14}{len(x) / rate:6.2f}{x.shape[1]:3}{top:9.1f}{rms:8.1f}{np.sum(p * f) / np.sum(p):10.0f}{f'{seam:9.1f}' if loop else '        -'}{'   BAD' if wrong else ''}")
    size = sum(os.path.getsize(path_of(n)) for n in SOUNDS)
    print(f"{len(SOUNDS)} files, {size / 1e6:.2f} MB, {bad} bad")
    return bad


if __name__ == "__main__":
    words = [a for a in sys.argv[1:] if not a.startswith("-")]
    if "--check" not in sys.argv:
        os.makedirs(OUT, exist_ok=True)
        for s in SOUNDS:
            if not words or any(s.startswith(w) for w in words): write(s)
    sys.exit(1 if check() else 0)
