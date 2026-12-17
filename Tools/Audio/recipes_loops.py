"""Recipes for CANDIDATE loops (beds). Each returns LOOP_SECONDS + XFADE seconds; the maker cross-fades the tail into the head
so the seam is continuous. PROVISIONAL, never listened to."""
import math
from synth_core import SR, n, white, sweep, osc, mul, scale, add, at, lp, hp, bp, env_ad, env_adsr
from recipes_sfx import REGISTRY, m, tone, lp_var, am, chime, thump

LOOP_SECONDS = 4.0
XFADE = 0.25
TOTAL = LOOP_SECONDS + XFADE


def L(id_):
    def deco(fn):
        REGISTRY[id_] = ("loop", fn)
        return fn
    return deco


def _fold(x):
    """Wrap anything that rings past LOOP_SECONDS back onto the start, then repeat to TOTAL: a pattern loop with no hole at the join."""
    P = n(LOOP_SECONDS)
    y = [0.0] * P
    for i, v in enumerate(x):
        y[i % P] += v
    c = n(TOTAL)
    return [y[i % P] for i in range(c)]


def _wind(r, lo, hi, rate=0.35, depth=0.5):
    c = n(TOTAL)
    slow = [0.5 + 0.5 * math.sin(6.2831853 * rate * i / SR + 1.3) for i in range(c)]
    x = lp_var(white(r, c), [lo + (hi - lo) * s for s in slow])
    return [v * (1 - depth + depth * s) for v, s in zip(x, slow)]


def _pad(notes, kind="tri", cutoff=1200, swell=0.25):
    c = n(TOTAL)
    parts = []
    for k, f in enumerate(notes):
        det = 1.0 + 0.004 * (k - 1)
        parts.append(osc(kind, f * det, c))
        parts.append(osc(kind, f / det, c))
    x = lp(add(*parts), cutoff)
    return [v * (0.75 + 0.25 * math.sin(6.2831853 * swell * i / SR)) for i, v in enumerate(x)]


@L("loop.game.engine")
def _(r):
    c = n(TOTAL)
    rate = 24.0                                            # firing pulses per second at idle (PROVISIONAL)
    base = osc("saw", 48.0, c)
    puls = [0.55 + 0.45 * max(0.0, math.sin(6.2831853 * rate * i / SR)) ** 2 for i in range(c)]
    x = lp(mul(base, puls), 380)
    return add(x, scale(lp(white(r, c), 180), 0.5), scale(osc("sine", 24.0, c), 0.4))


@L("loop.game.ambience")
def _(r): return add(_wind(r, 300, 900, 0.25, 0.4), scale(_pad([m(33), m(40)], "sine", 400, 0.5), 0.6))


@L("loop.game.radio")
def _(r):
    c = n(TOTAL)
    melody = [67, 69, 72, 69, 67, 64, 67, 62]
    mel = _fold(add(*[at(tone(m(x), 0.5, "square", 0.7, a=0.01, cutoff=2200), k * 0.5) for k, x in enumerate(melody)]))
    hiss = scale(hp(white(r, c), 3000), 0.2)
    return bp(add(scale(mel, 0.8), hiss), 1800, 0.7)


@L("loop.game.karaoke")
def _(r):
    c = n(TOTAL)
    step = 0.25                                            # 8th notes at 120 bpm
    bass = [43, 43, 50, 50, 41, 41, 48, 48]
    parts = [at(tone(m(b), 0.5, "saw", 0.6, cutoff=500), k * 0.5) for k, b in enumerate(bass)]
    for k in range(16):
        if k % 4 == 0:
            parts.append(at(thump(70, 0.2, 0.06), k * step))
        if k % 4 == 2:
            parts.append(at(scale(hp(lp(white(r, n(0.12)), 9000), 3000), 0.5), k * step))
        elif k % 2 == 1:
            parts.append(at(scale(hp(lp(white(r, n(0.06)), 9000), 3000), 0.25), k * step))
    chords = [(60, 64, 67), (60, 65, 69), (55, 59, 62), (57, 60, 64)]
    for k, ch in enumerate(chords):
        for note in ch:
            parts.append(at(scale(tone(m(note), 0.9, "tri", 0.5, cutoff=1500), 0.3), k * 1.0))
    return _fold(add(*parts))


@L("loop.game.menu_bed")
def _(r): return add(_pad([m(48), m(55), m(60), m(64)], "tri", 900, 0.25), scale(_wind(r, 200, 500, 0.2, 0.3), 0.15))


@L("loop.sky.sunny")
def _(r): return add(_pad([m(60), m(67), m(76)], "sine", 2500, 0.25), scale(_wind(r, 800, 2500, 0.3, 0.4), 0.3))


@L("loop.sky.golden_hour")
def _(r): return add(_pad([m(57), m(64), m(69), m(72)], "tri", 1100, 0.2), scale(_wind(r, 300, 1000, 0.2, 0.3), 0.2))


@L("loop.sky.overcast")
def _(r): return add(_wind(r, 250, 1100, 0.2, 0.6), scale(_pad([m(41), m(48)], "sine", 300, 0.15), 0.5))


@L("loop.sky.rain")
def _(r):
    c = n(TOTAL)
    sheet = scale(hp(lp(white(r, c), 9000), 800), 1.0)
    drops = [0.0] * c
    for i in range(c):
        if r.random() < 70 / SR:
            drops[i] = r.uniform(0.4, 1.0)
    drops = bp(drops, r.uniform(2500, 3500), 3)
    return add(sheet, scale(drops, 1.5))


@L("loop.sky.fog")
def _(r): return add(_pad([m(36), m(43), m(46)], "saw", 250, 0.12), scale(_wind(r, 150, 400, 0.15, 0.5), 0.5))


@L("loop.sky.night")
def _(r):
    c = n(TOTAL)
    chirp = [0.0] * c
    for k in range(int(TOTAL * 7)):
        o = int((k / 7.0 + r.random() * 0.03) * SR)
        for j in range(min(int(0.04 * SR), c - o)):
            if o + j < c:
                chirp[o + j] += math.sin(6.2831853 * 4400 * j / SR) * math.sin(math.pi * j / (0.04 * SR))
    return add(scale(chirp, 0.25), _pad([m(33), m(40)], "sine", 300, 0.1), scale(_wind(r, 150, 500, 0.1, 0.3), 0.3))
