#!/usr/bin/env python3
"""EX-A: engines, doors, road surfaces, rain, district ambience, passengers and stop announcements.

Original procedural synthesis only (noise, sines, filters, envelopes): no samples, no recorded or generated voices,
no downloads. The "announcements" and the passenger murmur are formant noise shaped like speech; they contain no words.
Loops are periodic by construction (noise is shaped in the frequency domain over exactly one loop, tones use whole
cycles, events wrap around), so there is no cross-fade and no seam. NOTHING HERE HAS BEEN LISTENED TO.

Usage: make_atmosphere.py              build the WAVs, the Unity .meta files and atmosphere_manifest.json (needs numpy)
       make_atmosphere.py --verify     re-measure the files on disk against the manifest (standard library only)
"""
import argparse, hashlib, json, math, pathlib, re, sys, uuid, wave, struct, zlib

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import loudness as ld  # noqa: E402

ROOT = HERE.parents[1]
RES = "Game/Assets/Audio/Resources"
OUT = RES + "/Atmosphere"
MANIFEST = "Tools/Audio/atmosphere_manifest.json"
LINES_CS = "Game/Assets/Scripts/CityGen/TransitLines.cs"
PEAK_CEILING_DB = -2.0
# Integrated loudness targets (BS.1770). "engine" sits above the project's loop target on purpose: it is the foreground
# sound and replaces a much hotter placeholder. "small" is for passengers' little noises.
TARGETS = {"engine": -20.0, "loop": -25.0, "sfx": -18.0, "announce": -20.0, "small": -26.0}
TOL = 2.0
SR = 22050          # set per sound by render()


def slug(name):
    return re.sub(r"[^a-z0-9]+", "_", name.lower()).strip("_")


def lines_and_stops():
    """[(line id, [stop names])] read from TransitLines.cs, so the announcements follow the file."""
    text = (ROOT / LINES_CS).read_text(encoding="utf-8-sig")
    parts = re.split(r'Id = "(\w+)", Number', text)[1:]
    return [(parts[i], re.findall(r'new TransitStop\("([^"]+)"', parts[i + 1])) for i in range(0, len(parts), 2)]


# ---------------------------------------------------------------- building blocks (numpy)
def _np():
    import numpy
    return numpy


def count(sec):
    return int(round(sec * SR))


def t_axis(sec):
    np = _np()
    return np.arange(count(sec)) / SR


def noise(r, sec, lo, hi, tilt=0.0):
    """Periodic band noise, RMS 1: white noise shaped over exactly `sec` in the frequency domain."""
    np = _np()
    c = count(sec)
    spec = np.fft.rfft(r.standard_normal(c))
    f = np.fft.rfftfreq(c, 1.0 / SR)
    g = 1.0 / (1.0 + (lo / np.maximum(f, 1e-3)) ** 4) / (1.0 + (f / hi) ** 4)
    g *= (np.maximum(f, 20.0) / 500.0) ** (-tilt)
    g[0] = 0.0
    x = np.fft.irfft(spec * g, c)
    return x / (np.sqrt(np.mean(x * x)) + 1e-12)


def whole(hz, sec):
    """The nearest frequency with a whole number of cycles in the loop."""
    return max(1, round(hz * sec)) / sec


def lfo(sec, cycles, phase=0.0, lo=0.0, hi=1.0):
    np = _np()
    return lo + (hi - lo) * (0.5 + 0.5 * np.sin(2 * np.pi * cycles * t_axis(sec) / sec + phase))


def place(buf, x, at_sec, gain=1.0):
    """Add an event into a loop, wrapping past the end back to the start."""
    np = _np()
    i = count(at_sec) % len(buf)
    np.add.at(buf, (i + np.arange(len(x))) % len(buf), x * gain)


def add(buf, x, at_sec, gain=1.0):
    """Add an event into a one-shot, cut off at the end of it."""
    i = count(at_sec)
    n = max(0, min(len(x), len(buf) - i))
    buf[i:i + n] += x[:n] * gain


def decay(sec, tau, attack=0.002):
    np = _np()
    t = t_axis(sec)
    return np.minimum(1.0, t / attack) * np.exp(-t / tau) * np.minimum(1.0, (sec - t) / 0.004)


def ping(hz, sec, tau, partials=((1, 1.0),), attack=0.003):
    np = _np()
    t = t_axis(sec)
    x = sum(a * np.sin(2 * np.pi * hz * m * t) for m, a in partials)
    return x * decay(sec, tau, attack)


def burst(r, sec, lo, hi, tau, attack=0.001):
    return noise(r, sec, lo, hi) * decay(sec, tau, attack)


def glide(f0, f1, sec, shape=1.0):
    np = _np()
    f = f0 + (f1 - f0) * (t_axis(sec) / sec) ** shape
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


VOWELS = {"a": (750, 1150, 2600), "e": (480, 1850, 2500), "i": (300, 2250, 3000), "o": (480, 880, 2500), "u": (330, 800, 2300), "y": (320, 2100, 2900)}


def syllable(r, vowel, sec, f0, f1):
    """A voiced formant burst: a harmonic series weighted by three resonances. Sounds like speech, says nothing."""
    np = _np()
    t = t_axis(sec)
    f = np.linspace(f0, f1, len(t)) * (1 + 0.012 * np.sin(2 * np.pi * 5.5 * t))
    ph = 2 * np.pi * np.cumsum(f) / SR
    mean = (f0 + f1) / 2
    x = np.zeros(len(t))
    for h in range(1, int(min(3800, SR * 0.45) / mean) + 1):
        hz = h * mean
        a = sum(w / (1 + ((hz - fc) / bw) ** 2) for fc, bw, w in zip(VOWELS[vowel], (90, 130, 180), (1.0, 0.6, 0.3)))
        x += a / h ** 0.3 * np.sin(h * ph)
    env = np.minimum(1.0, t / 0.02) * np.minimum(1.0, (sec - t) / 0.05)
    return x * env / (np.max(np.abs(x)) + 1e-12)


# ---------------------------------------------------------------- engines
def engine(r, sec, f0, harmonics, lump, noise_hi, noise_gain, whine=0.0, rumble=0.0):
    np = _np()
    t = t_axis(sec)
    f0 = whole(f0, sec)
    x = np.zeros(len(t))
    for h, a in enumerate(harmonics, 1):
        x += a * np.sin(2 * np.pi * f0 * h * t + r.uniform(0, 6.28))
    x *= 1 + lump * np.sin(2 * np.pi * whole(f0 / 2, sec) * t) + 0.5 * lump * np.sin(2 * np.pi * whole(f0 / 4, sec) * t + 1.0)
    pulses = (0.5 + 0.5 * np.sin(2 * np.pi * f0 * t)) ** 3
    x += noise_gain * noise(r, sec, 150, noise_hi) * (0.3 + pulses)
    if whine:
        x += whine * np.sin(2 * np.pi * whole(1850, sec) * t) * (1 + 0.3 * np.sin(2 * np.pi * whole(3, sec) * t))
    if rumble:
        x += rumble * noise(r, sec, 25, 90)
    return x


ENGINES = {     # DepotCatalog bus id: firing frequency and character
    "city": dict(f0=47, harmonics=(1.0, .8, .45, .5, .25, .2, .12, .1), lump=.25, noise_hi=1400, noise_gain=.22),
    "mini": dict(f0=74, harmonics=(.8, .7, .6, .35, .3, .22, .18, .12, .08), lump=.12, noise_hi=2600, noise_gain=.14),
    "party": dict(f0=55, harmonics=(1.0, .5, .7, .3, .35, .15, .1), lump=.55, noise_hi=1100, noise_gain=.25, rumble=.15),
    "regional": dict(f0=40, harmonics=(1.0, .9, .5, .35, .25, .15, .1), lump=.15, noise_hi=900, noise_gain=.2, whine=.05),
    "highway": dict(f0=34, harmonics=(1.0, .7, .45, .25, .18, .1), lump=.08, noise_hi=700, noise_gain=.24, whine=.09, rumble=.2),
}


# ---------------------------------------------------------------- doors
def door_air(r, closing):
    np = _np()
    if not closing:
        x = np.zeros(count(0.8))
        hiss = noise(r, 0.62, 1500, 8000) * decay(0.62, 0.2, 0.02)
        x[:len(hiss)] += hiss * 0.5
        th = ping(85, 0.18, 0.04) + 0.3 * burst(r, 0.18, 200, 1800, 0.02)
        add(x, th, 0.55, 1.6)
        return x
    x = np.zeros(count(1.0))
    for at in (0.0, 0.2):
        b = ping(1760, 0.11, 0.2, ((1, 1.0), (2, 0.25))) * 0.6
        add(x, b, at)
    hiss = noise(r, 0.45, 900, 6000) * np.minimum(1, t_axis(0.45) / 0.08) * np.minimum(1, (0.45 - t_axis(0.45)) / 0.1)
    add(x, hiss, 0.38, 0.3)
    th = ping(70, 0.17, 0.05) + 0.5 * burst(r, 0.17, 300, 2500, 0.012)
    add(x, th, 0.83, 1.8)
    return x


def door_slide(r, closing):
    np = _np()
    sec = 0.75
    t = t_axis(sec)
    motor = glide(230, 300, sec) if not closing else glide(300, 210, sec)
    env = np.minimum(1, t / 0.05) * np.minimum(1, (sec - t) / 0.12)
    x = (0.35 * motor + 0.2 * noise(r, sec, 400, 3000) * (0.7 + 0.3 * np.sin(2 * np.pi * 28 * t))) * env
    click = ping(900, 0.07, 0.01) + burst(r, 0.07, 800, 5000, 0.008)
    at = 0.66 if closing else 0.02
    add(x, click, at, 1.0 if closing else 0.6)
    return x


# ---------------------------------------------------------------- road, rain
def road_asphalt(r, sec):
    return noise(r, sec, 80, 900, 0.5) * lfo(sec, 7, 0.4, 0.85, 1.0) + 0.18 * noise(r, sec, 1200, 4000)


def road_cobble(r, sec):
    x = 0.35 * noise(r, sec, 100, 1200, 0.3)
    rate, k = 13.0, 0
    while k / rate < sec:
        hit = ping(r.uniform(90, 170), 0.09, 0.018) + 0.45 * burst(r, 0.09, 300, 2500, 0.012)
        place(x, hit, k / rate + r.uniform(-0.012, 0.012), r.uniform(0.7, 1.6))
        k += 1
    return x


def road_bridge(r, sec):
    np = _np()
    t = t_axis(sec)
    x = 0.6 * noise(r, sec, 60, 500, 0.5) + 0.25 * np.sin(2 * np.pi * whole(96, sec) * t) * lfo(sec, 2, 0, 0.5, 1) + 0.15 * noise(r, sec, 700, 1100)
    for base in (0.0, sec / 3, 2 * sec / 3):
        for off, g in ((0.0, 2.6), (0.13, 2.0)):     # front and rear axle over an expansion joint
            place(x, ping(62, 0.25, 0.06, ((1, 1.0), (2.76, 0.35))) + 0.3 * burst(r, 0.25, 200, 1500, 0.02), base + off, g)
    return x


def road_gravel(r, sec):
    x = 0.4 * noise(r, sec, 150, 1500, 0.3)
    for _ in range(int(sec * 140)):
        place(x, burst(r, 0.012, r.uniform(700, 2500), 8000, 0.003), r.uniform(0, sec), r.uniform(0.3, 1.8))
    return x


def road_wet(r, sec):
    return noise(r, sec, 1400, 7000) * lfo(sec, 5, 1.0, 0.8, 1.0) + 0.35 * noise(r, sec, 300, 1200) * lfo(sec, 9, 0.2, 0.6, 1.0)


def rain_roof(r, sec):
    x = 0.28 * noise(r, sec, 700, 7000, 0.3) * lfo(sec, 2, 0.7, 0.85, 1.0) + 0.12 * noise(r, sec, 90, 500)
    for _ in range(int(sec * 90)):
        hz = r.uniform(350, 1400)
        place(x, ping(hz, 0.03, 0.006) + 0.5 * burst(r, 0.03, 1000, 6000, 0.004), r.uniform(0, sec), r.uniform(0.15, 1.1) ** 2)
    return x


# ---------------------------------------------------------------- district ambience
def birds(r, buf, sec, how_many, gain, lo=2600, hi=5200):
    for _ in range(how_many):
        at, base = r.uniform(0, sec), r.uniform(lo, hi)
        for k in range(int(r.integers(2, 5))):
            f0, f1 = base * r.uniform(0.85, 1.15), base * r.uniform(0.9, 1.35)
            place(buf, glide(f0, f1, 0.07, r.uniform(0.5, 2.0)) * decay(0.07, 0.03, 0.012), at + k * 0.11, gain * r.uniform(0.6, 1.0))


def passes(r, buf, sec, how_many, gain):
    """Cars going by somewhere off: slow noise swells."""
    np = _np()
    for _ in range(how_many):
        d = r.uniform(1.8, 3.0)
        place(buf, noise(r, d, 120, r.uniform(700, 1300), 0.4) * np.sin(np.pi * t_axis(d) / d) ** 3, r.uniform(0, sec), gain)


def babble(r, buf, sec, voices, gain):
    for _ in range(voices):
        at, f = r.uniform(0, sec), r.uniform(100, 230)
        end = at + r.uniform(1.0, 2.5)
        while at < end:
            d = r.uniform(0.09, 0.22)
            v = "aeiou"[int(r.integers(0, 5))]
            place(buf, syllable(r, v, d, f * r.uniform(0.9, 1.15), f * r.uniform(0.85, 1.1)), at, gain * r.uniform(0.5, 1.0))
            at += d + r.uniform(0.01, 0.08)


BELL = ((1, 1.0), (2.0, 0.5), (2.4, 0.35), (3.0, 0.2), (4.2, 0.12))


def amb_oldtown(r, sec):
    x = 0.05 * noise(r, sec, 120, 1200, 0.5) * lfo(sec, 1, 0, 0.6, 1)
    for at in (0.4, 2.2):
        place(x, ping(392, 3.0, 0.9, BELL, 0.008), at, 0.12)
    for k in range(26):                                   # heels on stone, two walkers
        place(x, burst(r, 0.03, 900, 3500, 0.006), 0.23 * k + r.uniform(-0.02, 0.02), r.uniform(0.06, 0.16))
    for at in (3.6, 3.95, 4.3):                           # a pigeon
        place(x, glide(520, 420, 0.22) * decay(0.22, 0.12, 0.05) * lfo(0.22, 6, 0, 0.3, 1), at, 0.14)
    birds(r, x, sec, 2, 0.04)
    return x


def amb_shopping(r, sec):
    x = 0.12 * noise(r, sec, 90, 1500, 0.6) * lfo(sec, 2, 0.3, 0.7, 1)
    babble(r, x, sec, 14, 0.07)
    passes(r, x, sec, 2, 0.07)
    place(x, ping(2093, 0.6, 0.18, BELL), 1.7, 0.07)       # a shop door bell
    place(x, ping(2637, 0.4, 0.1, BELL), 1.85, 0.05)
    for k in range(5):                                      # a bicycle bell
        place(x, ping(3100, 0.12, 0.04), 4.4 + 0.045 * k, 0.05)
    return x


def amb_business(r, sec):
    x = 0.16 * noise(r, sec, 45, 600, 0.7) + 0.09 * noise(r, sec, 400, 900) * lfo(sec, 1, 2.0, 0.1, 1) ** 2
    passes(r, x, sec, 4, 0.14)
    for at, hz in ((2.9, 415), (3.05, 392)):               # a horn far off
        place(x, ping(hz, 0.13, 1.0, ((1, 1.0), (1.26, 0.8), (2, 0.2)), 0.02), at, 0.05)
    return x


def amb_terraces(r, sec):
    x = 0.07 * noise(r, sec, 100, 1000, 0.6) * lfo(sec, 1, 1.0, 0.6, 1)
    birds(r, x, sec, 5, 0.09)
    passes(r, x, sec, 1, 0.06)
    for k in range(3):                                      # someone beating a rug
        place(x, burst(r, 0.12, 150, 1100, 0.025), 3.9 + 0.42 * k, 0.16)
    return x


def amb_station(r, sec):
    x = 0.13 * noise(r, sec, 50, 800, 0.6) * lfo(sec, 1, 0, 0.7, 1)
    babble(r, x, sec, 6, 0.045)
    for k in range(6):                                      # wheels over rail joints, a way off
        for off in (0.0, 0.14, 0.42, 0.56):
            place(x, ping(180, 0.08, 0.015) + burst(r, 0.08, 600, 2200, 0.012), 0.95 * k + off, 0.09)
    place(x, ping(659, 0.7, 0.3, BELL), 1.2, 0.05)
    place(x, ping(523, 0.9, 0.35, BELL), 1.6, 0.05)
    return x


def amb_estate(r, sec):
    x = 0.14 * noise(r, sec, 1500, 6000, 0.5) * lfo(sec, 2, 0.5, 0.15, 1) ** 2 + 0.07 * noise(r, sec, 80, 600, 0.6)
    birds(r, x, sec, 3, 0.06, 1800, 3200)
    at, gap, g = 2.4, 0.5, 0.22                             # a ball bouncing to rest
    while gap > 0.08:
        place(x, ping(150, 0.09, 0.025) + 0.3 * burst(r, 0.09, 300, 1500, 0.01), at, g)
        at, gap, g = at + gap, gap * 0.75, g * 0.82
    return x


def amb_suburb(r, sec):
    np = _np()
    t = t_axis(sec)
    x = 0.05 * noise(r, sec, 1200, 5000, 0.5) * lfo(sec, 1, 0.5, 0.2, 1) + 0.04 * noise(r, sec, 80, 500, 0.6)
    mower = sum(np.sin(2 * np.pi * whole(95 * h, sec) * t) / h for h in range(1, 7))
    x += 0.022 * mower * lfo(sec, 1, -1.5, 0.2, 1)
    birds(r, x, sec, 11, 0.1)
    return x


def amb_industrial(r, sec):
    np = _np()
    t = t_axis(sec)
    x = 0.09 * sum(np.sin(2 * np.pi * whole(hz, sec) * t) * a for hz, a in ((50, 1.0), (100, 0.7), (150, 0.3), (300, 0.12)))
    x = x + 0.11 * noise(r, sec, 60, 700, 0.6)
    for k in range(4):                                      # a press, steadily
        place(x, ping(230, 0.5, 0.11, ((1, 1.0), (2.32, 0.6), (3.91, 0.4))) + 0.4 * burst(r, 0.5, 500, 4000, 0.02), 0.6 + 1.5 * k, 0.2)
    place(x, noise(r, 1.1, 2000, 7000) * np.sin(np.pi * t_axis(1.1) / 1.1) ** 2, 2.6, 0.09)
    return x


def amb_village(r, sec):
    np = _np()
    x = 0.05 * noise(r, sec, 150, 1500, 0.6) * lfo(sec, 1, 0, 0.4, 1)
    for k in range(int(sec / 0.6)):                        # crickets
        for i in range(4):
            place(x, ping(4300, 0.022, 0.02), 0.6 * k + i * 0.032, 0.05)
    birds(r, x, sec, 6, 0.09)
    d = 1.1                                                 # a cow with opinions
    moo = syllable(r, "u", d, 105, 88) * np.sin(np.pi * t_axis(d) / d) ** 0.6
    place(x, moo, 3.3, 0.17)
    return x


DISTRICTS = {"oldtown": amb_oldtown, "shopping": amb_shopping, "business": amb_business, "terraces": amb_terraces,
             "station": amb_station, "estate": amb_estate, "suburb": amb_suburb, "industrial": amb_industrial, "village": amb_village}


# ---------------------------------------------------------------- passengers
def pax_murmur(r, sec):
    x = 0.02 * noise(r, sec, 150, 900, 0.5)
    babble(r, x, sec, 16, 0.09)
    for _ in range(14):
        place(x, burst(r, 0.14, 900, 4000, 0.05, 0.04), r.uniform(0, sec), r.uniform(0.02, 0.07))
    return x


def pax_cough(r):
    np = _np()
    x = np.zeros(count(0.55))
    for at, g in ((0.0, 1.0), (0.24, 0.7)):
        c = burst(r, 0.2, 250, 2200, 0.045, 0.006) + 0.5 * syllable(r, "o", 0.2, 190, 120) * decay(0.2, 0.06)
        add(x, c, at, g)
    return x


def pax_rustle(r):
    np = _np()
    x = np.zeros(count(0.7))
    for _ in range(24):
        c = burst(r, 0.05, 1500, 7000, 0.012, 0.004)
        i = int(r.integers(0, len(x) - len(c)))
        x[i:i + len(c)] += c * r.uniform(0.2, 1.0)
    return x


def pax_phone(r):
    np = _np()
    x = np.zeros(count(0.6))
    for at, hz in ((0.0, 1568), (0.11, 2349), (0.22, 2093)):
        p = ping(hz, 0.3, 0.07, ((1, 1.0), (3, 0.15)))
        add(x, p, at)
    return x


def pax_hum(r):
    np = _np()
    x = np.zeros(count(0.75))
    a, b = syllable(r, "u", 0.25, 160, 165), syllable(r, "u", 0.42, 190, 135)
    add(x, a, 0.0, 0.8)
    add(x, b, 0.3)
    return x


PAX = {"cough": pax_cough, "rustle": pax_rustle, "phone": pax_phone, "hum": pax_hum}


# ---------------------------------------------------------------- announcements
CHIMES = {   # (start seconds, hz, ring) per line: each line has its own tune so it can be told apart
    "x1": ((0.0, 784, .16), (0.12, 988, .16), (0.24, 1319, .35)),
    "s24": ((0.0, 587, .3), (0.3, 880, .45)),
    "n7": ((0.0, 494, .4), (0.42, 370, .55)),
    "generic": ((0.0, 880, .25), (0.22, 698, .4)),
}


def chime(r, notes):
    np = _np()
    total = max(at + ring * 2.2 for at, _, ring in notes)
    x = np.zeros(count(total))
    for at, hz, ring in notes:
        p = ping(hz, total - at, ring, ((1, 1.0), (2, 0.3), (3, 0.08)), 0.006)
        add(x, p, at)
    return x


def vowels_of(name):
    """The vowel groups of a stop name give the phrase its length and colour."""
    found = [g[0] for g in re.findall(r"[aeiouy]+", name.lower())]
    return found[:9] or ["a", "o"]


def announce(r, name):
    np = _np()
    parts, at = [], 0.06
    words = name.split()
    total_syl = sum(len(vowels_of(w)) for w in words)
    k = 0
    for w in words:
        for v in vowels_of(w):
            d = 0.15 if k < total_syl - 1 else 0.3
            fall = 1.0 - 0.25 * k / max(1, total_syl)
            f = 150 * fall * r.uniform(0.95, 1.08)
            parts.append((at, syllable(r, v, d, f, f * (0.92 if k < total_syl - 1 else 0.72))))
            parts.append((max(0.0, at - 0.025), 0.25 * burst(r, 0.035, 1500, 3800, 0.012)))     # a consonant of sorts
            at += d + 0.02
            k += 1
        at += 0.09
    x = np.zeros(count(at + 0.2))
    for start, p in parts:
        add(x, p, start)
    # the public address system: narrow band, a little overdriven, one reflection off the windows
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1.0 / SR)
    spec *= 1.0 / (1.0 + (420 / np.maximum(f, 1e-3)) ** 6) / (1.0 + (f / 2900) ** 8)
    x = np.fft.irfft(spec, len(x))
    x = np.tanh(2.2 * x / (np.max(np.abs(x)) + 1e-12))
    d = count(0.07)
    x[d:] += 0.22 * x[:-d].copy()
    x += 0.012 * noise(r, len(x) / SR, 500, 3000)[:len(x)]
    fade = np.minimum(1, np.arange(len(x)) / count(0.01)) * np.minimum(1, (len(x) - np.arange(len(x))) / count(0.03))
    return x * fade


# ---------------------------------------------------------------- the set
def catalogue():
    """name -> (class, rate, loop, function of rng)"""
    out = {}
    for bus, kw in ENGINES.items():
        out["engine_" + bus] = ("engine", 22050, True, lambda r, kw=kw: engine(r, 2.0, **kw))
    for closing, word in ((False, "open"), (True, "close")):
        out[f"door_{word}_air"] = ("sfx", 22050, False, lambda r, c=closing: door_air(r, c))
        out[f"door_{word}_slide"] = ("sfx", 22050, False, lambda r, c=closing: door_slide(r, c))
    for name, fn in (("asphalt", road_asphalt), ("cobble", road_cobble), ("bridge", road_bridge), ("gravel", road_gravel), ("wet", road_wet)):
        out["road_" + name] = ("loop", 22050, True, lambda r, fn=fn: fn(r, 3.0))
    out["rain_roof"] = ("loop", 22050, True, lambda r: rain_roof(r, 5.0))
    for name, fn in DISTRICTS.items():
        out["amb_" + name] = ("loop", 16000, True, lambda r, fn=fn: fn(r, 6.0))
    out["pax_murmur"] = ("loop", 16000, True, lambda r: pax_murmur(r, 6.0))
    for name, fn in PAX.items():
        out["pax_" + name] = ("small", 16000, False, fn)
    for name, notes in CHIMES.items():
        out["chime_" + name] = ("sfx", 22050, False, lambda r, n=notes: chime(r, n))
    for _, stops in lines_and_stops():
        for s in stops:
            out["stop_" + slug(s)] = ("announce", 16000, False, lambda r, s=s: announce(r, s))
    out["stop_generic_a"] = ("announce", 16000, False, lambda r: announce(r, "nesta pora"))
    out["stop_generic_b"] = ("announce", 16000, False, lambda r: announce(r, "onward we go"))
    return out


def render(name, cls, sr, loop, fn):
    global SR
    np = _np()
    SR = sr
    x = np.asarray(fn(np.random.default_rng(zlib.crc32(("tt-exa/" + name).encode()))), dtype=float)
    x = x - np.mean(x)
    if not loop:
        edge = count(0.004)
        x[:edge] *= np.linspace(0, 1, edge)
        x[-edge:] *= np.linspace(1, 0, edge)
    x = x / (np.max(np.abs(x)) + 1e-12) * 0.5
    ceil = 10 ** (PEAK_CEILING_DB / 20)
    gain = 1.0
    for _ in range(14):
        y = x * gain
        over = np.abs(y) > 0.6 * ceil
        y = np.where(over, np.sign(y) * (0.6 * ceil + 0.4 * ceil * np.tanh((np.abs(y) - 0.6 * ceil) / (0.4 * ceil))), y)
        now = ld.integrated_lufs(y.tolist(), sr)
        if abs(now - TARGETS[cls]) <= 0.4:
            break
        gain *= 10 ** ((TARGETS[cls] - now) / 20)
    tp = ld.true_peak_dbtp(y.tolist())
    if tp > ld.TRUE_PEAK_MAX_DBTP - 0.1:
        y = y * 10 ** ((ld.TRUE_PEAK_MAX_DBTP - 0.1 - tp) / 20)
    return np.clip(np.round(y * 32767), -32767, 32767).astype("<i2")


# ---------------------------------------------------------------- measuring (standard library only)
def db(v):
    return 20 * math.log10(v) if v > 0 else -120.0


def read(path):
    with wave.open(str(path), "rb") as w:
        assert w.getsampwidth() == 2 and w.getnchannels() == 1
        sr, raw = w.getframerate(), w.readframes(w.getnframes())
    return [s / 32768.0 for s in struct.unpack("<%dh" % (len(raw) // 2), raw)], sr


def measure(x, sr, loop):
    pk = max(abs(v) for v in x)
    quiet = 10 ** (-60 / 20)
    lead = next((i for i, v in enumerate(x) if abs(v) > quiet), len(x))
    trail = next((i for i, v in enumerate(reversed(x)) if abs(v) > quiet), len(x))
    # longest stretch of 50 ms windows under -60 dBFS
    win, run, longest = sr // 20, 0, 0
    for i in range(0, len(x) - win + 1, win):
        run = run + 1 if max(abs(v) for v in x[i:i + win]) <= quiet else 0
        longest = max(longest, run)
    m = {"seconds": round(len(x) / sr, 3), "sample_rate": sr, "peak_dbfs": round(db(pk), 2),
         "true_peak_dbtp": round(ld.true_peak_dbtp(x), 2), "lufs": round(ld.integrated_lufs(x, sr), 2),
         "rms_dbfs": round(db(math.sqrt(sum(v * v for v in x) / len(x))), 2), "dc": round(sum(x) / len(x), 5),
         "lead_silence_s": round(lead / sr, 3), "tail_silence_s": round(trail / sr, 3), "longest_silence_s": round(longest * win / sr, 2)}
    if loop:
        diffs = sorted(abs(x[i + 1] - x[i]) for i in range(len(x) - 1))
        m["seam_step"] = round(abs(x[0] - x[-1]), 5)
        m["max_step"] = round(diffs[-1], 5)
        m["p995_step"] = round(diffs[int(0.995 * (len(diffs) - 1))], 5)
        e = sr // 20
        r = lambda s: db(math.sqrt(sum(v * v for v in s) / len(s)))
        m["seam_level_jump_db"] = round(r(x[:e]) - r(x[-e:]), 2)
    return m


def problems(name, cls, loop, m):
    bad = []
    if m["true_peak_dbtp"] > ld.TRUE_PEAK_MAX_DBTP:
        bad.append("true peak")
    if not abs(m["lufs"] - TARGETS[cls]) <= TOL:
        bad.append(f"loudness {m['lufs']} (target {TARGETS[cls]})")
    if abs(m["dc"]) > 0.01:
        bad.append("dc offset")
    if loop and m["seam_step"] > max(m["p995_step"] * 1.5, 0.02):
        bad.append("click at the seam")
    if loop and m["longest_silence_s"] > 0.2:
        bad.append("hole in a loop")
    if not loop and m["lead_silence_s"] > 0.1:
        bad.append("late start")
    return [f"{name}: {b}" for b in bad]


# ---------------------------------------------------------------- files
def guid(rel):
    return uuid.uuid5(uuid.NAMESPACE_URL, "terribletransit/ex-a/" + rel).hex


def audio_meta(rel):
    return (f"fileFormatVersion: 2\nguid: {guid(rel)}\nAudioImporter:\n  externalObjects: {{}}\n  serializedVersion: 7\n  defaultSettings:\n"
            "    serializedVersion: 2\n    loadType: 0\n    sampleRateSetting: 0\n    sampleRateOverride: 44100\n    compressionFormat: 1\n"
            "    quality: 0.6\n    conversionMode: 0\n    preloadAudioData: 1\n  platformSettingsOverride: {}\n  forceToMono: 0\n  normalize: 0\n"
            "  loadInBackground: 0\n  ambisonic: 0\n  3D: 0\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")


def folder_meta(rel):
    return (f"fileFormatVersion: 2\nguid: {guid(rel)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n"
            "  assetBundleName: \n  assetBundleVariant: \n")


def put_text(path, text):
    path.write_bytes(text.encode("utf-8"))


def build():
    out = ROOT / OUT
    out.mkdir(parents=True, exist_ok=True)
    for rel in (RES, OUT):
        put_text(ROOT / (rel + ".meta"), folder_meta(rel))
    files, bad = {}, []
    for name, (cls, sr, loop, fn) in catalogue().items():
        rel = f"{OUT}/{name}.wav"
        data = render(name, cls, sr, loop, fn)
        with wave.open(str(ROOT / rel), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(sr)
            w.writeframes(data.tobytes())
        put_text(ROOT / (rel + ".meta"), audio_meta(rel))
        x, got = read(ROOT / rel)
        m = measure(x, got, loop)
        bad += problems(name, cls, loop, m)
        files[name] = {"class": cls, "loop": loop, "bytes": (ROOT / rel).stat().st_size,
                       "sha256": hashlib.sha256((ROOT / rel).read_bytes()).hexdigest(), **m}
        print(f"{name:28s} {m['seconds']:6.2f}s {m['lufs']:7.2f} LUFS {m['true_peak_dbtp']:6.2f} dBTP" + (f" seam {m['seam_step']:.4f}/{m['p995_step']:.4f}" if loop else ""))
    doc = {"status": "procedural, never listened to, awaiting owner approval", "generator": "Tools/Audio/make_atmosphere.py",
           "licence": "original synthesis by project tools, no third-party material; licence to be set by owner", "files": files}
    put_text(ROOT / MANIFEST, json.dumps(doc, indent=1) + "\n")
    print(f"{len(files)} files, {sum(f['bytes'] for f in files.values())} bytes")
    return bad


def verify():
    doc = json.loads((ROOT / MANIFEST).read_text(encoding="utf-8"))
    bad, pointers = [], 0
    for name, f in doc["files"].items():
        p = ROOT / OUT / (name + ".wav")
        if not p.exists():
            bad.append(name + ": missing")
            continue
        raw = p.read_bytes()
        if raw.startswith(b"version https://git-lfs"):
            pointers += 1
            if f["sha256"].encode() not in raw:
                bad.append(name + ": LFS pointer differs from the manifest")
            continue
        if hashlib.sha256(raw).hexdigest() != f["sha256"]:
            bad.append(name + ": content differs from the manifest")
        x, sr = read(p)
        bad += problems(name, f["class"], f["loop"], measure(x, sr, f["loop"]))
    extra = {p.stem for p in (ROOT / OUT).glob("*.wav")} - set(doc["files"])
    bad += [e + ": not in the manifest" for e in sorted(extra)]
    print(f"{len(doc['files'])} listed, {pointers} LFS pointers not measured")
    return bad


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--verify", action="store_true")
    bad = verify() if ap.parse_args().verify else build()
    for b in bad:
        print("FAIL " + b)
    print("OK" if not bad else f"{len(bad)} problem(s)")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
