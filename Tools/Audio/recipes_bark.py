"""H04: stylised gibberish barks for the 16 passenger archetypes, formant style, 3 variants each. All original synthesis
(a pitch-moving saw/pulse source through three band-pass formants). Parameters per archetype are PROVISIONAL invented
characterisations from the archetype notes in PASSENGER_PRODUCTION_PLAN.md and have not been listened to; whether they
read as that archetype is a human judgement that nobody has made.

The archetype keys are the ids in ArchetypeBehaviours.cs (checked by audio_coverage.py against the catalogue)."""
import math
from synth_core import SR, n, white, sweep, osc, mul, scale, add, at, lp, hp, bp, env_adsr

VOWELS = {  # F1, F2, F3 in Hz for an adult-ish tract (textbook ballpark)
    "a": (800, 1200, 2500), "e": (500, 1800, 2500), "i": (300, 2300, 3000), "o": (500, 900, 2500), "u": (350, 700, 2400), "ae": (700, 1650, 2500),
}

# name: (f0 Hz, formant scale, syllables (min,max), syllable seconds, vowels, contour, roughness 0-1, breath 0-1, vibrato Hz/depth, source, consonant Hz)
ARCH = {
    "carl":           (112, 1.00, (2, 3), 0.17, "ao",   "flat",    0.10, 0.05, (0, 0.0),    "saw",   2600),
    "gertrude":       (205, 1.05, (2, 3), 0.28, "uoa",  "waver",   0.05, 0.12, (5.5, 0.05), "saw",   1800),
    "zed":            (90,  0.92, (2, 2), 0.22, "ou",   "fall",    0.15, 0.10, (0, 0.0),    "saw",   1500),
    "brad":           (125, 1.02, (2, 3), 0.15, "aae",  "shout",   0.45, 0.10, (0, 0.0),    "pulse", 3200),
    "stan":           (132, 0.98, (4, 4), 0.11, "eia",  "stair",   0.08, 0.05, (0, 0.0),    "pulse", 3800),
    "sally":          (170, 1.04, (2, 3), 0.32, "aou",  "fall",    0.05, 0.30, (0, 0.0),    "saw",   1400),
    "chad":           (106, 1.00, (2, 3), 0.22, "ae o", "arch",    0.12, 0.05, (0, 0.0),    "saw",   2200),
    "karen":          (235, 1.08, (3, 4), 0.14, "ie",   "rise",    0.12, 0.08, (0, 0.0),    "pulse", 4200),
    "ron_and_rhonda": (110, 1.00, (3, 4), 0.16, "aeo",  "pair",    0.08, 0.06, (0, 0.0),    "saw",   2400),
    "tina":           (192, 1.06, (4, 5), 0.13, "eao",  "rise",    0.06, 0.08, (0, 0.0),    "saw",   3000),
    "ian":            (310, 1.22, (3, 4), 0.11, "ia",   "rise",    0.04, 0.05, (0, 0.0),    "saw",   3400),
    "sid":            (85,  0.94, (2, 3), 0.20, "uo",   "flat",    0.30, 0.45, (0, 0.0),    "saw",   5000),
    "rita":           (162, 1.03, (2, 3), 0.22, "oa",   "arch",    0.05, 0.06, (0, 0.0),    "saw",   2000),
    "pete":           (142, 1.00, (2, 3), 0.26, "ou",   "fall",    0.05, 0.25, (0, 0.0),    "saw",   4800),
    "frank":          (96,  0.95, (2, 3), 0.18, "oa",   "grunt",   0.55, 0.12, (0, 0.0),    "pulse", 1200),
    "cathy":          (245, 1.10, (4, 6), 0.10, "ai",   "wobble",  0.05, 0.06, (7.0, 0.04), "saw",   3600),
}
VARIANTS = 3
SECONDS_MAX = 1.4


def _contour(kind, t, k, K, r):
    """Pitch multiplier at normalised time t in the syllable k of K."""
    if kind == "flat":
        return 1.0 - 0.04 * t
    if kind == "waver":
        return 1.0 + 0.08 * math.sin(6.28 * (t + k * 0.3))
    if kind == "fall":
        return 1.15 - 0.3 * (k + t) / K
    if kind == "shout":
        return 1.25 - 0.35 * t
    if kind == "stair":
        return 0.9 + 0.1 * k + 0.05 * t
    if kind == "arch":
        return 0.9 + 0.3 * math.sin(math.pi * (k + t) / K)
    if kind == "rise":
        return 0.85 + 0.45 * (k + t) / K
    if kind == "pair":
        return 1.0 if k % 2 == 0 else 1.9
    if kind == "grunt":
        return 1.0 - 0.35 * t
    if kind == "wobble":
        return 1.0 + 0.2 * math.sin(6.28 * 2 * (k + t) / K)
    return 1.0


def _syllable(r, p, k, K, vowel, f0):
    f0v, fs, _, dur, _, contour, rough, breath, (vr, vd), src, cons = p
    d = dur * r.uniform(0.85, 1.2)
    c = n(d)
    freqs = []
    wob = 0.0
    for i in range(c):
        t = i / c
        wob += (r.random() - 0.5) * 0.002 * (1 + 6 * rough)            # slow random pitch drift plus jitter
        wob *= 0.999
        v = 1.0 + (vd * math.sin(6.2831853 * vr * i / SR) if vr else 0.0)
        freqs.append(f0 * _contour(contour, t, k, K, r) * (1 + wob) * v)
    s = osc(src, freqs, c)
    if rough > 0.3:  # growl: amplitude flutter on the source
        s = [x * (0.6 + 0.4 * math.sin(6.2831853 * 38 * i / SR)) for i, x in enumerate(s)]
    f1, f2, f3 = (f * fs for f in VOWELS[vowel])
    body = add(bp(s, f1, 7.0), scale(bp(s, f2, 9.0), 0.75), scale(bp(s, f3, 12.0), 0.35))
    if breath > 0:
        nz = white(r, c)
        body = add(body, scale(add(bp(nz, f1, 4), bp(nz, f2, 4)), breath * 1.2))
    env = env_adsr(c, 0.012, 0.04, 0.75, 0.05)
    out = mul(body, env)
    # consonant: a short filtered noise burst in front of the vowel
    cb = n(r.uniform(0.018, 0.04))
    burst = bp(white(r, cb), cons * r.uniform(0.85, 1.15), 2.5)
    burst = [x * math.exp(-5.0 * i / cb) for i, x in enumerate(burst)]
    return add(scale(burst, 0.9), at(out, cb / SR * 0.6))


def bark(arch, variant):
    """Deterministic: the same (archetype, variant) always gives the same samples."""
    import random
    p = ARCH[arch]
    r = random.Random("bark/%s/%d" % (arch, variant))
    lo, hi = p[2]
    K = r.randint(lo, hi)
    vowels = p[4].replace(" ", "")
    # variants differ in syllable count tendency, vowel order, pitch centre and speed
    f0 = p[0] * (1.0 + (variant - 2) * 0.06 + r.uniform(-0.02, 0.02))
    syls = []
    for k in range(K):
        v = vowels[r.randrange(len(vowels))] if p[4].strip() != "ae o" else r.choice(["ae", "o", "ae"])
        pitch = f0 * (2.0 if (p[5] == "pair" and k % 2) else 1.0)
        syls.append(_syllable(r, p, k, K, v, pitch if p[5] != "pair" else f0))
    out = []
    gap = [0.0] * n(r.uniform(0.02, 0.05) * (1.5 if arch in ("sally", "gertrude") else 1.0))
    for i, s in enumerate(syls):
        out.extend(s)
        if i + 1 < len(syls):
            out.extend(gap)
    cap = n(SECONDS_MAX)
    return out[:cap]
