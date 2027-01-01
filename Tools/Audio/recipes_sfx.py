"""Recipes for the H02 CANDIDATE sound effects. Every recipe is an original synthesis from synth_core primitives.
All shapes, pitches, durations and levels are PROVISIONAL and have not been listened to.

A recipe is  f(r) -> list of floats  where r is a random.Random seeded from the action id.
REGISTRY maps  action id -> (class, recipe, seconds-for-loops)  with class one of: sfx, ui, stinger, loop.
"""
import math
from synth_core import (SR, n, white, sweep, osc, env_ad, env_adsr, mul, scale, add, at, concat, lp, hp, bp, fade, make_loop)

REGISTRY = {}


def reg(id_, cls="sfx"):
    def deco(fn):
        REGISTRY[id_] = (cls, fn)
        return fn
    return deco


def m(note):  # MIDI note to Hz
    return 440.0 * 2 ** ((note - 69) / 12.0)


# ------------------------------------------------------------------ building blocks
def tone(f, dur, kind="sine", tau=0.1, a=0.003, f1=None, curve=1.0, cutoff=None):
    c = n(dur)
    fr = f if f1 is None else sweep(f, f1, c, curve)
    x = mul(osc(kind, fr, c), env_ad(c, a, tau))
    return lp(x, cutoff) if cutoff else x


def nz(r, dur, lo=None, hi=None, tau=0.1, a=0.002, q=None, f=None):
    c = n(dur)
    x = white(r, c)
    if f is not None:
        x = bp(x, f, q or 2.0)
    if lo:
        x = hp(x, lo)
    if hi:
        x = lp(x, hi)
    return mul(x, env_ad(c, a, tau))


def lp_var(x, fcs):
    """One-pole low-pass whose cut-off moves (list per sample)."""
    y = 0.0
    out = [0.0] * len(x)
    for i, v in enumerate(x):
        a = 1.0 - math.exp(-6.2831853 * fcs[i] / SR)
        y += a * (v - y)
        out[i] = y
    return out


def whoosh(r, dur, f0, f1, tau=None, peak=0.5):
    c = n(dur)
    x = lp_var(white(r, c), sweep(f0, f1, c))
    env = [(i / (c * peak)) if i < c * peak else max(0.0, (c - i) / (c * (1 - peak))) for i in range(c)]
    return mul(x, env)


def chime(freqs, dur, tau=0.25, partials=(1.0, 2.76, 5.4), gains=(1.0, 0.35, 0.12)):
    out = []
    for f in freqs:
        for p, g in zip(partials, gains):
            out.append(scale(tone(f * p, dur, "sine", tau / (1 + 0.5 * (p - 1))), g))
    return add(*out)


def seq(notes, step, kind="sine", tau=0.12, dur=None, cutoff=None, gate=1.0):
    """Notes (Hz) one after another every `step` seconds; 0 = rest."""
    d = dur or step * 1.6
    parts = [at(tone(f, d, kind, tau, cutoff=cutoff), i * step) for i, f in enumerate(notes) if f > 0]
    return add(*parts)


def thump(f=70, dur=0.25, tau=0.07):
    return tone(f * 2.2, dur, "sine", tau, f1=f, curve=0.3)


def pops(r, count, span, kind="thump", f=90, tau=0.05):
    out = []
    for i in range(count):
        o = r.random() * span
        g = 0.5 + r.random() * 0.5
        out.append(scale(at(thump(f * (0.8 + r.random() * 0.5), 0.2, tau), o), g))
    return add(*out)


def crackle(r, dur, rate=60, tau=0.004, lo=1500):
    c = n(dur)
    out = [0.0] * c
    for i in range(c):
        if r.random() < rate / SR:
            out[i] = (r.random() * 2 - 1)
    x = hp(lp(out, 9000), lo)
    return x if tau is None else lp(x, 7000)


def am(x, rate, depth=0.5):
    return [v * (1 - depth + depth * 0.5 * (1 + math.sin(6.2831853 * rate * i / SR))) for i, v in enumerate(x)]


def reverb_tail(x, delays=(0.031, 0.047, 0.071), g=0.25):
    out = list(x)
    for d in delays:
        o = int(d * SR)
        out = add(out, scale(at(x, d), g))
        g *= 0.8
    return out


# ------------------------------------------------------------------ game sounds (the 18 one-shots that exist as placeholders)
@reg("sfx.game.door_open")
def _(r): return add(whoosh(r, 0.45, 300, 1800, peak=0.3), scale(tone(180, 0.4, "tri", 0.15, f1=260), 0.4), scale(at(thump(90, 0.12), 0.0), 0.5))
@reg("sfx.game.door_close")
def _(r): return add(whoosh(r, 0.35, 1600, 250, peak=0.2), scale(at(thump(75, 0.2, 0.05), 0.28), 0.9), scale(at(nz(r, 0.05, 800, 5000, 0.015), 0.28), 0.5))
@reg("sfx.game.fare")
def _(r): return add(chime([m(88)], 0.35, 0.09), scale(at(chime([m(95)], 0.5, 0.15), 0.07), 0.9))
@reg("sfx.game.angry")
def _(r): return add(tone(m(50), 0.5, "saw", 0.3, f1=m(46), cutoff=900), scale(tone(m(51), 0.5, "saw", 0.3, f1=m(47), cutoff=900), 0.8))
@reg("sfx.game.missed")
def _(r): return seq([m(72), m(67), m(60)], 0.14, "tri", 0.18)
@reg("sfx.game.fuse")
def _(r): return add(nz(r, 0.12, 2500, 9000, 0.02), scale(tone(m(96), 0.25, "square", 0.06, f1=m(70)), 0.35), scale(crackle(r, 0.5, 90), 0.8))
@reg("sfx.game.bump")
def _(r): return add(thump(60, 0.35, 0.09), scale(nz(r, 0.12, None, 1200, 0.03), 0.5))
@reg("sfx.game.stop_chime")
def _(r): return add(chime([m(79)], 0.6, 0.3), scale(at(chime([m(74)], 0.8, 0.4), 0.28), 1.0))
@reg("sfx.game.route_end")
def _(r): return add(*[at(chime([m(x)], 0.8, 0.35), i * 0.16) for i, x in enumerate((72, 76, 79, 84))])
@reg("sfx.game.stamp")
def _(r): return add(thump(95, 0.22, 0.04), scale(nz(r, 0.06, 600, 4000, 0.012), 0.8), scale(at(nz(r, 0.04, 1000, 6000, 0.01), 0.07), 0.4))
@reg("sfx.game.ui_click", "ui")
def _(r): return add(scale(tone(1800, 0.05, "sine", 0.008, f1=1200), 0.8), scale(nz(r, 0.02, 2000, None, 0.004), 0.3))
@reg("sfx.game.footstep")
def _(r): return add(thump(110, 0.12, 0.03), scale(nz(r, 0.08, 300, 2500, 0.02), 0.5))
@reg("sfx.game.brake_hiss")
def _(r): return whoosh(r, 0.8, 7000, 2500, peak=0.1)
@reg("sfx.game.warning")
def _(r): return add(*[at(tone(880, 0.12, "square", 0.1, cutoff=3000), i * 0.18) for i in range(3)])
@reg("sfx.game.thud")
def _(r): return add(thump(55, 0.3, 0.08), scale(nz(r, 0.1, None, 600, 0.03), 0.6))
@reg("sfx.game.road_warn")
def _(r): return add(*[at(seq([m(81), m(76)], 0.12, "tri", 0.1), i * 0.3) for i in range(2)])
@reg("sfx.game.road_hit")
def _(r): return add(thump(48, 0.5, 0.12), scale(nz(r, 0.2, 100, 3000, 0.06), 0.8), scale(tone(m(36), 0.4, "saw", 0.15, cutoff=500), 0.4))
@reg("sfx.game.bag_whoosh")
def _(r): return whoosh(r, 0.5, 600, 3500, peak=0.5)


# ------------------------------------------------------------------ event tells (one alert per event, station-coloured) and actives
EVENT_STATION = {
    "fog_bank": "D", "ice_patch": "D", "duck_crossing": "D", "roadworks": "D", "school_zone": "D", "cobblestones": "D", "marching_band": "D",
    "speed_camera": "D", "tight_connection": "D", "street_parade": "D",
    "fuse_pop": "M", "nail_strip": "M", "radiator_boil": "M", "dashboard_sparks": "M", "slow_puncture": "M", "engine_smoke": "M",
    "loose_suitcases": "R", "parcel_rush": "R", "gale_warning": "R",
    "fare_dodgers": "C", "coin_shortage": "C", "school_outing": "C", "football_fans": "S", "karaoke_hijack": "E", "crying_baby": "E",
    "singalong_demand": "E", "lost_tourists": "E", "rumour_panic": "E",
    "upside_down_map": "N", "closed_street": "N", "inspector_visit": "S", "seat_feud": "S",
    "sticky_door": "O", "stuffy_cabin": "O", "wasp_aboard": "O", "runaway_umbrella": "O",
}
_TELL = {  # station: (kind, root midi note, cutoff)
    "D": ("square", 69, 2600), "M": ("saw", 57, 1400), "R": ("tri", 64, None), "C": ("sine", 76, None),
    "E": ("sine", 72, None), "N": ("pulse", 67, 2200), "O": ("tri", 62, None), "S": ("square", 60, 1800),
}
_SCALE = (0, 2, 3, 5, 7, 8, 10, 12)


def _make_tell(ev, idx):
    st = EVENT_STATION[ev]
    kind, root, cut = _TELL[st]

    def f(r):
        # (idx % 8, idx % 5, idx % 3) is unique for every event, so no two tells are the same file
        a = root + _SCALE[idx % 8] + 12 * (idx % 3 - 1)
        b = a + (7, 5, 3, 4, 9)[idx % 5]
        gap = 0.13 + 0.015 * (idx % 4)
        body = add(at(tone(m(a), 0.16, kind, 0.14, cutoff=cut), 0.0), at(tone(m(b), 0.26, kind, 0.2, cutoff=cut), gap + 0.02))
        return scale(reverb_tail(body), 0.9)
    return f


for _i, (_ev, _st) in enumerate(sorted(EVENT_STATION.items())):
    REGISTRY["sfx.evt.%s.tell" % _ev] = ("sfx", _make_tell(_ev, _i))


def A(ev):
    def deco(fn):
        REGISTRY["sfx.evt.%s.active" % ev] = ("sfx", fn)
        return fn
    return deco


@A("fog_bank")
def _(r): return add(tone(m(41), 1.1, "saw", 0.7, a=0.25, cutoff=300), scale(tone(m(41) * 1.5, 1.1, "tri", 0.7, a=0.25, cutoff=500), 0.5))
@A("ice_patch")
def _(r): return add(scale(crackle(r, 0.8, 140, lo=3000), 1.0), scale(whoosh(r, 0.7, 9000, 4000, peak=0.2), 0.3))
@A("duck_crossing")
def _(r): return add(*[at(add(tone(520, 0.14, "saw", 0.07, f1=380, cutoff=1800), scale(tone(1040, 0.14, "saw", 0.07, f1=760, cutoff=2400), 0.3)), i * 0.22) for i in range(3)])
@A("roadworks")
def _(r): return add(*[at(add(nz(r, 0.06, 300, 3000, 0.02), thump(90, 0.08, 0.02)), i * 0.065) for i in range(14)])
@A("school_zone")
def _(r): return add(*[at(chime([m(84)], 0.3, 0.1), i * 0.17) for i in range(5)])
@A("cobblestones")
def _(r): return add(*[at(add(thump(r.uniform(70, 110), 0.1, 0.02), scale(nz(r, 0.05, 500, 3000, 0.01), 0.6)), i * 0.09 + r.random() * 0.03) for i in range(8)])
@A("marching_band")
def _(r): return add(*[at(add(scale(tone(m(60 + (0, 4, 7, 4)[i % 4]), 0.18, "saw", 0.12, cutoff=1600), 0.7), thump(110, 0.1, 0.03) if i % 2 == 0 else nz(r, 0.06, 1500, 6000, 0.015)), i * 0.22) for i in range(5)])
@A("speed_camera")
def _(r): return add(scale(nz(r, 0.03, 1500, None, 0.006), 1.0), scale(at(tone(m(100), 0.35, "sine", 0.1, f1=m(60)), 0.03), 0.6), scale(at(nz(r, 0.12, 2000, 9000, 0.04), 0.03), 0.4))
@A("tight_connection")
def _(r): return add(*[at(add(tone(1500, 0.03, "sine", 0.008), thump(120, 0.05, 0.015)), i * (0.22 - 0.012 * i)) for i in range(10)])
@A("street_parade")
def _(r): return add(*[at(add(scale(tone(m((48, 55, 48, 55)[i % 4] + (0 if i < 4 else 2)), 0.2, "saw", 0.12, cutoff=900), 0.8), nz(r, 0.05, 2000, 7000, 0.012) if i % 2 else thump(90, 0.1, 0.03)), i * 0.19) for i in range(6)])
@A("fuse_pop")
def _(r): return add(nz(r, 0.1, 2000, 9000, 0.02), scale(tone(m(96), 0.3, "square", 0.05, f1=m(55)), 0.4), scale(at(crackle(r, 0.4, 120), 0.05), 0.8))
@A("nail_strip")
def _(r): return add(thump(80, 0.1, 0.03), scale(at(whoosh(r, 0.9, 8000, 3000, peak=0.05), 0.04), 0.9))
@A("radiator_boil")
def _(r): return add(*[at(tone(r.uniform(180, 380), 0.12, "sine", 0.04, f1=r.uniform(380, 700)), r.random() * 0.8) for i in range(14)] + [scale(whoosh(r, 1.0, 4000, 5000, peak=0.5), 0.35)])
@A("dashboard_sparks")
def _(r): return add(crackle(r, 0.9, 110, lo=2500), scale(tone(m(90), 0.9, "sine", 0.5, cutoff=2000), 0.15))
@A("slow_puncture")
def _(r): return add(whoosh(r, 1.2, 6000, 1500, peak=0.05), scale(tone(m(60), 1.2, "sine", 0.0001) if False else nz(r, 1.2, 4000, 9000, 0.7), 0.4))
@A("engine_smoke")
def _(r): return add(tone(m(36), 1.0, "saw", 0.5, cutoff=250), scale(am(whoosh(r, 1.0, 1200, 400, peak=0.3), 9, 0.7), 0.6), scale(tone(m(40), 0.8, "saw", 0.4, f1=m(34), cutoff=300), 0.5))
@A("loose_suitcases")
def _(r): return add(*[at(add(thump(r.uniform(55, 80), 0.18, 0.05), scale(nz(r, 0.08, 150, 1500, 0.03), 0.6)), i * 0.19) for i in range(3)])
@A("parcel_rush")
def _(r): return add(*[at(add(thump(r.uniform(60, 100), 0.12, 0.03), scale(nz(r, 0.05, 300, 2500, 0.015), 0.5)), i * 0.07 + r.random() * 0.02) for i in range(10)])
@A("gale_warning")
def _(r): return add(am(whoosh(r, 1.3, 400, 2200, peak=0.5), 3.5, 0.6), scale(tone(m(70), 1.3, "sine", 0.8, a=0.4, f1=m(74), cutoff=900), 0.2))
@A("fare_dodgers")
def _(r): return add(*[at(add(nz(r, 0.03, 3500, 9000, 0.008), scale(chime([r.uniform(2400, 3400) / 3], 0.18, 0.05), 0.5)), i * 0.065 + r.random() * 0.02) for i in range(9)])
@A("coin_shortage")
def _(r): return add(*[at(chime([m(94 - 2 * i)], 0.3, 0.07), i * 0.15) for i in range(3)] + [scale(at(thump(120, 0.1, 0.02), 0.5), 0.5)])
def _voices(r, count, span, f0=180, vowel=(700, 1200)):
    out = []
    for i in range(count):
        d = r.uniform(0.15, 0.35)
        f = r.uniform(f0 * 0.8, f0 * 1.6)
        src = osc("saw", sweep(f, f * r.uniform(0.8, 1.3), n(d)), n(d))
        x = add(bp(src, vowel[0] * r.uniform(0.8, 1.2), 7), scale(bp(src, vowel[1] * r.uniform(0.8, 1.2), 7), 0.7))
        out.append(at(scale(mul(x, env_adsr(len(x), 0.02, 0.05, 0.7, 0.06)), 0.6), r.random() * span))
    return add(*out)
@A("school_outing")
def _(r): return _voices(r, 8, 0.9, 330, (800, 1500))
@A("football_fans")
def _(r): return add(*[at(_voices(r, 1, 0.01, 130, (600, 1000)), i * 0.25) for i in range(4)] + [scale(whoosh(r, 1.1, 1500, 900, peak=0.5), 0.3)])
@A("karaoke_hijack")
def _(r): return add(tone(2300, 0.7, "sine", 0.6, a=0.1, f1=3100, curve=2.0), scale(at(tone(m(60), 0.6, "saw", 0.3, f1=m(58), cutoff=1500), 0.1), 0.6))
@A("crying_baby")
def _(r):
    parts = []
    for i in range(3):
        d = 0.38
        src = osc("saw", [f + 35 * math.sin(i2 * 0.0015) for i2, f in enumerate(sweep(520, 380, n(d)))], n(d))
        x = add(bp(src, 900, 6), scale(bp(src, 2600, 8), 0.5))
        parts.append(at(mul(x, env_adsr(len(x), 0.04, 0.06, 0.8, 0.12)), i * 0.5))
    return scale(add(*parts), 0.8)
@A("singalong_demand")
def _(r): return seq([m(67), m(67), m(72), m(69), m(67)], 0.17, "tri", 0.2)
@A("lost_tourists")
def _(r): return seq([m(72), m(70), m(73), m(0) if False else m(71)], 0.2, "sine", 0.15, cutoff=2400)
@A("rumour_panic")
def _(r): return add(*[at(_voices(r, 1, 0.01, 260, (900, 1700)), i * 0.11) for i in range(9)])
@A("upside_down_map")
def _(r): return add(whoosh(r, 0.3, 1000, 5000, peak=0.5), scale(at(tone(m(84), 0.5, "tri", 0.25, f1=m(60)), 0.2), 0.6))
@A("closed_street")
def _(r): return add(thump(70, 0.3, 0.06), scale(at(chime([m(60)], 0.5, 0.25, (1.0, 2.1, 3.9), (1, 0.6, 0.3)), 0.0), 0.6), scale(at(thump(90, 0.2, 0.05), 0.35), 0.8))
@A("inspector_visit")
def _(r): return add(*[at(add(tone(m(48), 0.22, "square", 0.1, cutoff=900), scale(tone(m(55), 0.22, "square", 0.1, cutoff=900), 0.5)), i * 0.3) for i in range(2)])
@A("seat_feud")
def _(r): return add(*[at(_voices(r, 1, 0.01, 120 if i % 2 == 0 else 200, (700, 1100)), i * 0.2) for i in range(5)])
@A("sticky_door")
def _(r): return add(tone(m(80), 0.7, "saw", 0.3, f1=m(88), curve=2, cutoff=2500), scale(am(nz(r, 0.7, 2000, 6000, 0.5), 22, 0.8), 0.3))
@A("stuffy_cabin")
def _(r): return add(whoosh(r, 1.1, 700, 1700, peak=0.35), scale(tone(m(48), 1.0, "tri", 0.6, a=0.3, cutoff=400), 0.3))
@A("wasp_aboard")
def _(r): return am(add(tone(230, 1.0, "saw", 0.8, a=0.1, f1=290, cutoff=2500), scale(tone(460, 1.0, "saw", 0.8, a=0.1, f1=580, cutoff=3500), 0.4)), 90, 0.5)
@A("runaway_umbrella")
def _(r): return add(whoosh(r, 0.25, 600, 4000, peak=0.2), scale(at(am(nz(r, 0.5, 300, 3000, 0.25), 18, 0.7), 0.15), 0.8), scale(at(thump(100, 0.1, 0.03), 0.6), 0.5))


@reg("sfx.evt.resolved", "stinger")
def _(r): return add(*[at(chime([m(x)], 0.7, 0.25), i * 0.09) for i, x in enumerate((72, 76, 79))])
@reg("sfx.evt.failed", "stinger")
def _(r): return add(*[at(tone(m(x), 0.5, "saw", 0.3, cutoff=1100), i * 0.17) for i, x in enumerate((60, 56, 51))])


# ------------------------------------------------------------------ road events: warn (rising two-tone), hit (impact), avoid (relief)
_ROAD = {"pothole": (60, "thump"), "low_bridge": (72, "clang"), "rush_hour": (65, "horns"), "blown_fuse": (84, "zap"), "flat_tyre": (55, "flap")}


def _road(kind, ph):
    root, style = _ROAD[kind]

    def f(r):
        if ph == "warn":
            return seq([m(root + 12), m(root + 17), m(root + 12), m(root + 17)], 0.11, "tri", 0.09, cutoff=3000)
        if ph == "avoid":
            return add(chime([m(root + 19)], 0.4, 0.12), scale(whoosh(r, 0.35, 3000, 800, peak=0.4), 0.3))
        if style == "thump":
            return add(thump(45, 0.45, 0.1), scale(nz(r, 0.15, 100, 1500, 0.05), 0.7))
        if style == "clang":
            return add(chime([m(root - 12)], 0.8, 0.35, (1, 2.4, 4.1), (1, 0.7, 0.4)), thump(70, 0.15, 0.04))
        if style == "horns":
            return add(tone(m(58), 0.6, "saw", 0.4, cutoff=1500), tone(m(62), 0.6, "saw", 0.4, cutoff=1500), scale(at(tone(m(57), 0.4, "saw", 0.3, cutoff=1500), 0.25), 0.7))
        if style == "zap":
            return add(nz(r, 0.1, 2000, 9000, 0.02), scale(tone(m(100), 0.4, "square", 0.08, f1=m(50)), 0.4), scale(crackle(r, 0.5, 100), 0.7))
        return add(thump(65, 0.12, 0.03), scale(am(nz(r, 0.7, 200, 2500, 0.35), 11, 0.8), 0.7))
    return f


for _k in _ROAD:
    for _p in ("warn", "hit", "avoid"):
        REGISTRY["sfx.road.%s.%s" % (_k, _p)] = ("sfx", _road(_k, _p))


# ------------------------------------------------------------------ bus systems failing
@reg("sfx.bus.fail.engine")
def _(r): return add(tone(m(40), 1.0, "saw", 0.4, f1=m(28), cutoff=500), scale(am(nz(r, 1.0, 100, 1500, 0.4), 14, 0.9), 0.5))
@reg("sfx.bus.fail.tyres")
def _(r): return add(thump(60, 0.15, 0.04), scale(am(nz(r, 0.8, 200, 3000, 0.4), 9, 0.9), 0.6))
@reg("sfx.bus.fail.brakes")
def _(r): return add(tone(m(88), 0.8, "saw", 0.5, f1=m(82), cutoff=3500), scale(whoosh(r, 0.8, 6000, 3000, peak=0.1), 0.4))
@reg("sfx.bus.fail.door")
def _(r): return add(thump(70, 0.2, 0.05), scale(at(tone(m(60), 0.5, "saw", 0.2, f1=m(52), cutoff=1200), 0.1), 0.6), scale(at(nz(r, 0.12, 400, 4000, 0.04), 0.3), 0.5))
@reg("sfx.bus.fail.lights")
def _(r): return add(*[at(add(nz(r, 0.03, 2000, 8000, 0.01), scale(tone(m(90), 0.1, "sine", 0.03), 0.4)), t) for t in (0.0, 0.12, 0.2, 0.42)])


# ------------------------------------------------------------------ stations
def _S(id_, cls="sfx"):
    return reg("sfx.station." + id_, cls)
@_S("driver.shift_up")
def _(r): return add(thump(120, 0.1, 0.02), scale(nz(r, 0.05, 800, 5000, 0.01), 0.6))
@_S("driver.shift_down")
def _(r): return add(thump(95, 0.1, 0.02), scale(nz(r, 0.05, 500, 4000, 0.01), 0.6), scale(at(thump(80, 0.08, 0.02), 0.07), 0.5))
@_S("driver.speed_near")
def _(r): return seq([m(84), m(84)], 0.12, "sine", 0.06)
@_S("driver.speed_over")
def _(r): return seq([m(88), m(83), m(88), m(83)], 0.1, "square", 0.07, cutoff=3500)
@_S("navigator.callout")
def _(r): return add(*[at(chime([m(x)], 0.3, 0.1), i * 0.1) for i, x in enumerate((79, 84))])
@_S("navigator.detour_choose")
def _(r): return add(scale(nz(r, 0.12, 1500, 6000, 0.03), 0.6), scale(at(chime([m(86)], 0.3, 0.1), 0.06), 0.8))
@_S("conductor.ticket_serve")
def _(r): return add(whoosh(r, 0.1, 3000, 6000, peak=0.3), scale(at(nz(r, 0.12, 1000, 7000, 0.03), 0.12), 0.7), scale(at(chime([m(91)], 0.2, 0.06), 0.2), 0.5))
@_S("conductor.dispute_open")
def _(r): return seq([m(64), m(62), m(64)], 0.1, "square", 0.08, cutoff=1500)
@_S("conductor.dispute_resolve")
def _(r): return add(chime([m(79)], 0.3, 0.1), scale(at(chime([m(84)], 0.4, 0.15), 0.1), 0.9))
@_S("conductor.dispute_escalate")
def _(r): return add(tone(m(52), 0.5, "saw", 0.3, f1=m(46), cutoff=1000), scale(_voices(r, 3, 0.3, 140, (700, 1100)), 0.5))
@_S("door.jammed")
def _(r): return add(thump(80, 0.1, 0.03), scale(at(tone(m(70), 0.35, "saw", 0.12, f1=m(64), cutoff=1500), 0.05), 0.6), scale(at(thump(70, 0.1, 0.03), 0.4), 0.7))
@_S("door.ramp_out")
def _(r): return add(whoosh(r, 0.5, 400, 1200, peak=0.6), scale(am(tone(m(52), 0.5, "saw", 0.3, cutoff=800), 30, 0.6), 0.4), scale(at(thump(75, 0.12, 0.03), 0.5), 0.8))
@_S("door.ramp_in")
def _(r): return add(whoosh(r, 0.5, 1200, 400, peak=0.4), scale(am(tone(m(56), 0.5, "saw", 0.3, f1=m(50), cutoff=800), 30, 0.6), 0.4), scale(at(thump(85, 0.1, 0.03), 0.48), 0.7))
@_S("door.safety_close")
def _(r): return add(tone(m(84), 0.12, "square", 0.05, cutoff=3000), scale(at(whoosh(r, 0.25, 1500, 300, peak=0.1), 0.1), 0.8), scale(at(thump(75, 0.2, 0.05), 0.3), 0.9))
@_S("mechanic.cool")
def _(r): return add(whoosh(r, 0.8, 6000, 9000, peak=0.1), scale(tone(m(60), 0.7, "sine", 0.5, f1=m(72), cutoff=1200), 0.2))
@_S("mechanic.refuel")
def _(r): return add(*[at(add(tone(300 + 40 * i, 0.12, "sine", 0.05, f1=500 + 60 * i), scale(nz(r, 0.1, 500, 3000, 0.05), 0.3)), i * 0.12) for i in range(5)])
@_S("mechanic.replace_tyre")
def _(r): return add(*[at(add(nz(r, 0.05, 800, 5000, 0.015), thump(110, 0.06, 0.02)), i * 0.09) for i in range(4)] + [scale(at(thump(60, 0.3, 0.08), 0.45), 0.9)])
@_S("mechanic.replace_fuse")
def _(r): return add(thump(130, 0.06, 0.015), scale(at(chime([m(96)], 0.2, 0.05), 0.04), 0.6), scale(at(nz(r, 0.03, 3000, None, 0.01), 0.02), 0.5))
@_S("mechanic.fault_fuse")
def _(r): return REGISTRY["sfx.evt.fuse_pop.active"][1](r)
@_S("mechanic.fault_tyre")
def _(r): return add(thump(70, 0.15, 0.04), scale(whoosh(r, 0.7, 7000, 2000, peak=0.05), 0.8))
@_S("mechanic.fault_overheat")
def _(r): return add(tone(m(94), 0.9, "sine", 0.6, a=0.05, f1=m(98)), scale(whoosh(r, 0.9, 3000, 5500, peak=0.4), 0.4))
@_S("roof.load")
def _(r): return add(thump(70, 0.2, 0.06), scale(nz(r, 0.1, 150, 1500, 0.04), 0.6))
@_S("roof.strap")
def _(r): return add(*[at(add(nz(r, 0.03, 1500, 6000, 0.008), thump(120, 0.04, 0.01)), i * 0.06) for i in range(3)] + [scale(at(nz(r, 0.2, 2000, 7000, 0.08), 0.2), 0.4)])
@_S("roof.unload")
def _(r): return add(thump(85, 0.15, 0.04), scale(at(thump(65, 0.2, 0.05), 0.1), 0.8), scale(nz(r, 0.1, 150, 1500, 0.04), 0.4))
@_S("roof.item_lost")
def _(r): return add(whoosh(r, 0.6, 2500, 500, peak=0.2), scale(at(thump(50, 0.4, 0.1), 0.5), 1.0), scale(at(nz(r, 0.1, 100, 2000, 0.04), 0.5), 0.5))
@_S("entertainer.mode_off")
def _(r): return add(tone(m(72), 0.25, "sine", 0.1, f1=m(55)), scale(nz(r, 0.04, 2000, None, 0.01), 0.3))
@_S("entertainer.mode_radio")
def _(r): return add(scale(crackle(r, 0.35, 220, lo=800), 1.0), scale(at(seq([m(76), m(79)], 0.09, "square", 0.06, cutoff=2500), 0.1), 0.5))
@_S("entertainer.mode_karaoke")
def _(r): return add(scale(nz(r, 0.05, 2000, None, 0.012), 0.5), seq([m(67), m(72), m(76)], 0.1, "tri", 0.15), scale(at(tone(2400, 0.2, "sine", 0.12, f1=2500), 0.0), 0.15))
@_S("entertainer.mode_pa")
def _(r): return add(chime([m(79)], 0.5, 0.2), scale(at(chime([m(74)], 0.6, 0.25), 0.28), 0.9), scale(at(chime([m(67)], 0.8, 0.3), 0.56), 0.9))
@_S("supervisor.stamp_uphold")
def _(r): return add(REGISTRY["sfx.game.stamp"][1](r), scale(at(chime([m(88)], 0.25, 0.08), 0.1), 0.5))
@_S("supervisor.stamp_overrule")
def _(r): return add(REGISTRY["sfx.game.stamp"][1](r), scale(at(tone(m(50), 0.2, "square", 0.08, cutoff=900), 0.1), 0.6))
@_S("supervisor.stamps_out")
def _(r): return seq([m(55), m(55)], 0.09, "square", 0.05, cutoff=1000)
@_S("supervisor.rest_call")
def _(r): return add(chime([m(72)], 0.7, 0.3), scale(at(chime([m(67)], 0.9, 0.4), 0.2), 0.9))
@_S("crew.interact", "ui")
def _(r): return add(tone(m(84), 0.07, "sine", 0.025), scale(thump(130, 0.05, 0.015), 0.5))
@_S("crew.take_station")
def _(r): return add(thump(90, 0.12, 0.03), scale(at(chime([m(79)], 0.3, 0.1), 0.05), 0.8))
@_S("crew.grab")
def _(r): return add(scale(nz(r, 0.08, 600, 4000, 0.025), 0.7), scale(at(thump(120, 0.05, 0.015), 0.04), 0.7))
@_S("crew.drop")
def _(r): return add(thump(80, 0.15, 0.04), scale(nz(r, 0.06, 300, 2500, 0.02), 0.5))
@_S("crew.throw")
def _(r): return add(whoosh(r, 0.35, 500, 3000, peak=0.5), scale(at(thump(100, 0.05, 0.015), 0.0), 0.5))
@_S("crew.denied", "ui")
def _(r): return seq([m(58), m(53)], 0.08, "square", 0.06, cutoff=1200)


# ------------------------------------------------------------------ passengers
@reg("sfx.passenger.board")
def _(r): return add(thump(100, 0.1, 0.025), scale(at(thump(115, 0.1, 0.025), 0.1), 0.8), scale(nz(r, 0.2, 300, 2500, 0.06), 0.3))
@reg("sfx.passenger.sit")
def _(r): return add(thump(70, 0.18, 0.05), scale(whoosh(r, 0.2, 1500, 400, peak=0.3), 0.4))
@reg("sfx.passenger.stand")
def _(r): return add(whoosh(r, 0.25, 400, 1400, peak=0.6), scale(at(thump(90, 0.07, 0.02), 0.22), 0.5))
@reg("sfx.passenger.agitated")
def _(r): return add(*[at(_voices(r, 1, 0.01, 200, (600, 1000)), i * 0.12) for i in range(3)])
@reg("sfx.passenger.alight")
def _(r): return add(thump(95, 0.1, 0.03), scale(at(thump(105, 0.1, 0.03), 0.12), 0.8), scale(at(whoosh(r, 0.2, 800, 2500, peak=0.4), 0.18), 0.3))
@reg("sfx.passenger.complain")
def _(r): return add(*[at(_voices(r, 1, 0.01, 250, (800, 1400)), i * 0.19) for i in range(3)])
@reg("sfx.passenger.block_door")
def _(r): return add(thump(60, 0.2, 0.06), scale(_voices(r, 2, 0.2, 130, (600, 900)), 0.6))
@reg("sfx.passenger.leave_early")
def _(r): return add(*[at(thump(100, 0.08, 0.02), i * 0.17) for i in range(4)] + [scale(at(whoosh(r, 0.3, 1500, 400, peak=0.2), 0.7), 0.4)])
@reg("sfx.passenger.call_supervisor")
def _(r): return add(*[at(add(tone(1000, 0.1, "sine", 0.04), scale(tone(1400, 0.1, "sine", 0.04), 0.6)), i * 0.14) for i in range(3)])
@reg("sfx.passenger.knocked")
def _(r): return add(thump(75, 0.2, 0.05), scale(at(tone(m(70), 0.3, "sine", 0.1, f1=m(55)), 0.04), 0.5), scale(_voices(r, 1, 0.01, 280, (800, 1400)), 0.5))


# ------------------------------------------------------------------ levels, results, recovery
@reg("sfx.level.start", "stinger")
def _(r): return add(*[at(tone(m(x), 0.3, "tri", 0.2, cutoff=2500), i * 0.12) for i, x in enumerate((60, 64, 67, 72))])
@reg("sfx.level.pass", "stinger")
def _(r): return add(*[at(chime([m(x)], 1.0, 0.4), i * 0.12) for i, x in enumerate((72, 76, 79, 84, 88))])
def _stars(k):
    return lambda r: add(*[at(add(chime([m(84 + 4 * i)], 0.5, 0.2), scale(nz(r, 0.05, 4000, None, 0.015), 0.3)), i * 0.22) for i in range(k)])
for _k in (1, 2, 3):
    REGISTRY["sfx.level.stars_%d" % _k] = ("stinger", _stars(_k))
@reg("sfx.level.promoted", "stinger")
def _(r): return add(*[at(add(tone(m(x), 0.6, "saw", 0.4, cutoff=2000), scale(tone(m(x + 12), 0.6, "saw", 0.4, cutoff=2500), 0.4)), i * 0.18) for i, x in enumerate((60, 64, 67, 72))])
def _fail(r, notes, kind="saw", tau=0.35, step=0.2):
    return add(*[at(tone(m(x), 0.7, kind, tau, cutoff=1200), i * step) for i, x in enumerate(notes)])
_FAIL = {"bus_destroyed": ((50, 46, 40, 34), 0.18), "too_many_angry": ((58, 55, 52), 0.2), "too_many_missed_stops": ((62, 58, 55, 50), 0.2),
         "broken_down_too_long": ((53, 53, 48), 0.3), "time_up": ((67, 62, 55), 0.25), "abandoned": ((55, 50), 0.35)}
for _k, (_notes, _st) in _FAIL.items():
    REGISTRY["sfx.level.fail." + _k] = ("stinger", (lambda nn, ss: (lambda r: _fail(r, nn, step=ss)))(_notes, _st))
@reg("sfx.recovery.walk_of_shame", "stinger")
def _(r): return add(*[at(tone(m(x), 0.25, "tri", 0.15, cutoff=1500), i * 0.3) for i, x in enumerate((55, 53, 51, 48))])
@reg("sfx.recovery.rest_stop", "stinger")
def _(r): return add(chime([m(67)], 1.0, 0.5), scale(at(chime([m(72)], 1.2, 0.6), 0.3), 0.8))
@reg("sfx.recovery.tow_and_fine", "stinger")
def _(r): return add(*[at(thump(80, 0.1, 0.02), i * 0.2) for i in range(3)] + [scale(at(tone(m(48), 0.8, "saw", 0.4, f1=m(52), cutoff=800), 0.1), 0.6), scale(at(chime([m(96)], 0.3, 0.1), 0.8), 0.8)])
@reg("sfx.recovery.tow_to_depot", "stinger")
def _(r): return add(*[at(thump(70, 0.12, 0.03), i * 0.17) for i in range(4)] + [scale(at(tone(m(45), 1.0, "saw", 0.5, cutoff=600), 0.0), 0.7)])
@reg("sfx.recovery.night_quiet", "stinger")
def _(r): return add(chime([m(60)], 1.4, 0.7), scale(at(chime([m(55)], 1.6, 0.8), 0.35), 0.8))


# ------------------------------------------------------------------ UI
@reg("sfx.ui.nav.up", "ui")
def _(r): return tone(m(88), 0.06, "sine", 0.02)
@reg("sfx.ui.nav.down", "ui")
def _(r): return tone(m(84), 0.06, "sine", 0.02)
@reg("sfx.ui.nav.left", "ui")
def _(r): return tone(m(81), 0.06, "tri", 0.02)
@reg("sfx.ui.nav.right", "ui")
def _(r): return tone(m(86), 0.06, "tri", 0.02)
@reg("sfx.ui.nav.confirm", "ui")
def _(r): return add(tone(m(79), 0.07, "sine", 0.03), at(tone(m(86), 0.12, "sine", 0.05), 0.05))
@reg("sfx.ui.nav.back", "ui")
def _(r): return add(tone(m(86), 0.07, "sine", 0.03), at(tone(m(79), 0.12, "sine", 0.05), 0.05))
@reg("sfx.ui.menu.denied", "ui")
def _(r): return seq([m(58), m(55)], 0.08, "square", 0.05, cutoff=1200)
@reg("sfx.ui.setting.toggle_on", "ui")
def _(r): return add(tone(m(79), 0.05, "sine", 0.02), at(tone(m(91), 0.08, "sine", 0.03), 0.04))
@reg("sfx.ui.setting.toggle_off", "ui")
def _(r): return add(tone(m(91), 0.05, "sine", 0.02), at(tone(m(79), 0.08, "sine", 0.03), 0.04))
@reg("sfx.ui.setting.volume_step", "ui")
def _(r): return add(tone(m(84), 0.05, "tri", 0.02), scale(nz(r, 0.02, 2500, None, 0.005), 0.2))
_SCREENS = ["title", "garage", "lobby", "route_select", "results", "settings", "settings_audio", "settings_controls", "settings_accessibility",
            "quit", "connection_error", "host_lost", "reconnecting", "in_shift", "join", "levels", "tutorial", "cosmetics", "day", "new_game_confirm", "upgrades",
            "company", "fleet", "facilities"]      # new pages go at the end: the place in the list sets the pitch
def _screen(i, name):
    def f(r):
        if name == "connection_error":
            return seq([m(60), m(55)], 0.14, "tri", 0.15, cutoff=1500)
        if name == "host_lost":
            return seq([m(62), m(57), m(50)], 0.14, "tri", 0.15, cutoff=1500)
        if name == "reconnecting":
            return seq([m(72), m(74), m(72)], 0.12, "sine", 0.1)
        if name == "quit":
            return seq([m(79), m(74), m(67)], 0.1, "sine", 0.12)
        if name == "title":
            return add(*[at(chime([m(x)], 0.9, 0.4), k * 0.12) for k, x in enumerate((60, 67, 72))])
        return add(scale(whoosh(r, 0.18, 800, 2400, peak=0.5), 0.5), at(tone(m(72 + (i % 7) * 2), 0.14, "sine", 0.07), 0.04))
    return f
for _i, _s in enumerate(_SCREENS):
    REGISTRY["sfx.ui.screen." + _s] = ("ui", _screen(_i, _s))
