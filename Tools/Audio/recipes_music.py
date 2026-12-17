"""H03 CANDIDATE music: 5 themes x 4 aligned stem layers, original synthesis from synth_core primitives only.
No sample, no model, no third-party audio. NOTHING HERE HAS BEEN LISTENED TO. Notes, tempo feel, timbres and levels are PROVISIONAL.

Grid (must match Game/Assets/Audio/Scripts/MusicDirector.cs, make_music.py checks this against the C# source):
  110 BPM, 4 beats per bar, every stem is exactly BARS bars long, so all stems of all themes start on a bar line and the director's
  "wait for the bar boundary, then crossfade" lands on the same musical position in the incoming theme.
Seam: every note is wrapped around the loop end (notes that ring past the last sample continue at sample 0), nothing is cross-faded,
  so the loop seam is continuous by construction and the file length is the bar grid, not the bar grid plus a cross-fade.
Layers (same meaning as MusicDirector: gain switches on at ChaosThresholds[i]):
  0 base     pad + bass (the bed, always on)
  1 rhythm   drums + the bus's own indicator tick (the bus is part of the band)
  2 tension  the five-note "bus horn motif" + a restless plucked ostinato
  3 chaos    16th-note arpeggio, off-beat dissonant stabs, siren chirps, risers
"""
import math
from synth_core import SR, n, rng, white, sweep, osc, env_ad, env_adsr, mul, scale, add, lp, hp, bp

BPM = 110.0
BEATS_PER_BAR = 4
BARS = 8                                    # PROVISIONAL: 8 bars (17.45 s). 16 bars would double the size of the 20 files in Git LFS.
BEAT = SR * 60.0 / BPM                      # float samples per beat (24054.5...)
PERIOD = int(round(BEAT * BEATS_PER_BAR * BARS))   # loop length in samples; within 0.5 sample of the exact bar grid
LAYERS = ["base", "rhythm", "tension", "chaos"]

QUAL = {"maj": [0, 4, 7], "m": [0, 3, 7], "m7": [0, 3, 7, 10], "7": [0, 4, 7, 10], "maj7": [0, 4, 7, 11], "7sus": [0, 5, 7, 10]}


def m(note):
    return 440.0 * 2 ** ((note - 69) / 12.0)


class Stem:
    """One looping buffer. put() wraps what runs past the end onto the start."""
    def __init__(self):
        self.buf = [0.0] * PERIOD

    def put(self, sig, beat, gain=1.0):
        j = int(round(beat * BEAT)) % PERIOD
        b = self.buf
        for v in sig:
            b[j] += v * gain
            j += 1
            if j == PERIOD:
                j = 0


# ------------------------------------------------------------------ voices
def v_pad(f, beats, kind, cutoff):
    c = int(beats * BEAT)
    x = lp(add(osc(kind, f * 1.004, c), osc(kind, f / 1.004, c)), cutoff)
    return mul(x, env_adsr(c, 0.45, 0.3, 0.8, 0.5))


def v_bass(f, beats, kind, cutoff):
    c = int(beats * BEAT) + int(0.06 * SR)
    x = add(scale(lp(osc(kind, f, c), cutoff), 0.6), osc("sine", f, c))
    return mul(x, env_adsr(c, 0.008, 0.06, 0.75, 0.05))


def v_lead(kind, f, beats):
    c = int(beats * BEAT) + int(0.2 * SR)
    if kind == "marimba":
        x = add(osc("sine", f, c), scale(mul(osc("sine", f * 4.0, c), env_ad(c, 0.001, 0.03)), 0.5))
        return mul(x, env_ad(c, 0.002, 0.16))
    if kind == "bell":
        x = add(osc("sine", f, c), scale(osc("sine", f * 2.76, c), 0.4), scale(osc("sine", f * 5.4, c), 0.15))
        return mul(x, env_ad(c, 0.002, 0.45))
    if kind == "brass":
        x = lp(add(osc("saw", f * 1.003, c), osc("saw", f / 1.003, c)), 1900)
        return mul(x, env_adsr(c, 0.035, 0.08, 0.75, 0.1))
    if kind == "harp":
        x = add(osc("tri", f, c), scale(osc("sine", f * 2.0, c), 0.4))
        return mul(lp(x, 3200), env_ad(c, 0.002, 0.3))
    return mul(lp(osc("tri", f, c), 3000), env_ad(c, 0.002, 0.14))      # "pluck"


def v_kick():
    c = n(0.32)
    x = mul(osc("sine", sweep(135.0, 46.0, c, 0.35), c), env_ad(c, 0.001, 0.09))
    return x


def v_snare(r):
    c = n(0.26)
    return add(mul(bp(white(r, c), 1900, 0.8), env_ad(c, 0.001, 0.07)), scale(mul(osc("sine", 190.0, c), env_ad(c, 0.001, 0.05)), 0.6))


def v_hat(r, tau=0.015):
    c = n(0.07)
    return mul(hp(white(r, c), 6000), env_ad(c, 0.001, tau))


def v_brush(r):
    c = n(0.2)
    return mul(hp(lp(white(r, c), 9000), 2500), env_ad(c, 0.03, 0.07))


def v_tom(f0):
    c = n(0.3)
    return mul(osc("sine", sweep(f0, f0 * 0.6, c, 0.5), c), env_ad(c, 0.002, 0.11))


def v_tick(r, f):
    c = n(0.05)
    return mul(bp(white(r, c), f, 10.0), env_ad(c, 0.0005, 0.008))


def v_clank(f):
    c = n(0.25)
    x = add(osc("sine", f, c), scale(osc("sine", f * 1.5, c), 0.6), scale(osc("sine", f * 2.43, c), 0.4))
    return mul(x, env_ad(c, 0.0005, 0.07))


# ------------------------------------------------------------------ theme specs (PROVISIONAL, invented here)
# chords: 8 entries, one per bar, (semitones above root, quality). motif: indices into the chord tones stacked over two octaves.
THEMES = {
    "garage": dict(
        music_theme="Garage", region="garage", routes=[], key="C major (bright workshop)", feel="bouncy 110 BPM, marimba and clanks",
        root=48, chords=[(0, "maj7"), (9, "m7"), (5, "maj7"), (7, "7"), (0, "maj7"), (9, "m7"), (5, "maj7"), (7, "7sus")],
        pad=("tri", 1500, 0.5), bass=("tri", 600, [(0, 0, 0.5), (1.5, 7, 0.5), (2, 0, 0.5), (3, 7, 1.0)]),
        drums="bounce", tick="clank", lead="marimba", motif=[0, 1, 2, 4, 3], arp="square", pad_open=False),
    "city": dict(
        music_theme="RegionUrban", region="city", routes=["Stage1/RouteA_DowntownLoop"], key="D dorian (funky downtown)", feel="tight funk groove, plucked lead",
        root=50, chords=[(0, "m7"), (0, "m7"), (5, "7"), (5, "7"), (10, "maj7"), (10, "maj7"), (7, "m7"), (7, "7sus")],
        pad=("saw", 900, 0.45), bass=("saw", 500, [(0, 0, 0.5), (0.75, 0, 0.25), (1.5, 7, 0.5), (2.5, 0, 0.5), (3.25, 7, 0.75)]),
        drums="funk", tick="tick", lead="pluck", motif=[0, 1, 2, 4, 2], arp="square", pad_open=False),
    "coast": dict(
        music_theme="RegionHighway", region="coast", routes=["Stage2/RouteC_Harbour", "Stage4/RouteF_Intercity"], key="E mixolydian (open harbour)", feel="rolling, sailing, bell lead",
        root=52, chords=[(0, "maj"), (10, "maj"), (5, "maj"), (0, "maj"), (0, "maj"), (10, "maj"), (5, "maj"), (7, "maj")],
        pad=("tri", 1400, 0.5), bass=("sine", 700, [(0, 0, 0.5), (1, 0, 0.5), (2, 7, 0.5), (3, 0, 1.0)]),
        drums="sail", tick="tick", lead="bell", motif=[0, 2, 3, 2, 4], arp="square", pad_open=False),
    "highland": dict(
        music_theme="RegionHills", region="highland", routes=["Stage1/RouteB_HillRoad", "Stage2/RouteD_Ridge"], key="G aeolian (high ridge)", feel="sparse half-time, drone and harp",
        root=55, chords=[(0, "m"), (8, "maj"), (3, "maj"), (10, "maj"), (0, "m"), (8, "maj"), (5, "m"), (7, "m")],
        pad=("sine", 1800, 0.6), bass=("sine", 500, [(0, 0, 3.5), (2.5, 7, 1.5)]),
        drums="halftime", tick="tick", lead="harp", motif=[0, 2, 1, 3, 2], arp="square", pad_open=True),
    "results": dict(
        music_theme="Results", region="results", routes=[], key="F major (fanfare)", feel="steady march, brass lead, resolves into the loop",
        root=53, chords=[(0, "maj"), (7, "maj"), (9, "m"), (5, "maj"), (0, "maj"), (7, "maj"), (5, "maj"), (7, "7")],
        pad=("saw", 1100, 0.45), bass=("saw", 450, [(0, 0, 0.75), (1, 0, 0.25), (2, 7, 0.75), (3, 0, 1.0)]),
        drums="march", tick="tick", lead="brass", motif=[0, 2, 3, 4, 3], arp="square", pad_open=False),
}
ORDER = ["garage", "city", "coast", "highland", "results"]

# drum patterns per bar: beat positions of each voice
DRUMS = {
    "bounce":   dict(kick=[0, 2.5], snare=[1, 3], hat=[0.5, 1.5, 2.5, 3.5], snare_gain=0.5),
    "funk":     dict(kick=[0, 1.5, 2.5], snare=[1, 3], hat=[i * 0.25 for i in range(16)], snare_gain=0.8),
    "sail":     dict(kick=[0, 2], snare=[1, 3], hat=[0.5, 1.5, 2.5, 3.5], brush=[0, 1, 2, 3], snare_gain=0.4),
    "halftime": dict(kick=[0, 2.5], snare=[2], hat=[1, 3], tom=[3.5], snare_gain=0.7),
    "march":    dict(kick=[0, 1, 2, 3], snare=[1, 3], hat=[0.5, 1.5, 2.5, 3.5], snare_gain=0.8),
}


def chord_tones(root_midi, q, open_=False):
    base = [root_midi + i for i in QUAL[q]]
    return [base[0], base[2], base[0] + 12] if open_ else base


def ext_tones(root_midi, q):
    t = [root_midi + i for i in QUAL[q]]
    return t + [x + 12 for x in t]


def _bar_chords(spec):
    return [(spec["root"] + o, q) for o, q in spec["chords"]]


def stem_base(spec, r):
    s = Stem()
    kind, cutoff, g = spec["pad"]
    bkind, bcut, pat = spec["bass"]
    for b, (cr, q) in enumerate(_bar_chords(spec)):
        tones = chord_tones(cr + 12, q, spec["pad_open"])
        for t in tones:
            s.put(v_pad(m(t), 5.0, kind, cutoff), b * 4 - 0.5, g / len(tones))      # starts half a beat early: chords overlap, no hole at the bar line or the seam
        for beat, iv, dur in pat:
            s.put(v_bass(m(cr - 12 + iv), dur, bkind, bcut), b * 4 + beat, 0.8)
    return s.buf


def stem_rhythm(spec, r):
    s = Stem()
    d = DRUMS[spec["drums"]]
    kick, snare = v_kick(), v_snare(r)
    hats = [v_hat(r), v_hat(r, 0.02)]
    brush = v_brush(r) if "brush" in d else None
    tom = v_tom(150.0) if "tom" in d else None
    tick, tock = (v_clank(1250.0), v_clank(1870.0)) if spec["tick"] == "clank" else (v_tick(r, 1900.0), v_tick(r, 1400.0))
    for b in range(BARS):
        o = b * 4
        for beat in d["kick"]:
            s.put(kick, o + beat, 0.9)
        for beat in d["snare"]:
            s.put(snare, o + beat, d["snare_gain"])
        if b % 4 == 3:                                   # small fill at the end of every 4 bars
            s.put(snare, o + 3.5, d["snare_gain"] * 0.45)
            s.put(snare, o + 3.75, d["snare_gain"] * 0.6)
        for k, beat in enumerate(d["hat"]):
            s.put(hats[k % 2], o + beat, 0.22 if (beat * 4) % 2 else 0.32)
        if brush is not None:
            for beat in d["brush"]:
                s.put(brush, o + beat, 0.35)
        if tom is not None:
            for beat in d["tom"]:
                s.put(tom, o + beat, 0.6)
        for beat in range(4):                            # the bus indicator: tick, tock, tick, tock
            s.put(tick if beat % 2 == 0 else tock, o + beat, 0.5)
    return s.buf


def stem_tension(spec, r):
    s = Stem()
    rhythm = [0, 1, 1.5, 2.5, 3]
    durs = [1, 0.5, 1, 0.5, 1]
    for b, (cr, q) in enumerate(_bar_chords(spec)):
        ext = ext_tones(cr + 12, q)
        o = b * 4
        if b % 2 == 0:                                   # the five-note bus horn motif
            for k, idx in enumerate(spec["motif"]):
                s.put(v_lead(spec["lead"], m(ext[idx] + 12), durs[k]), o + rhythm[k], 0.8)
        else:                                            # answer: one held chord tone
            s.put(v_lead(spec["lead"], m(ext[2] + 12), 3.0), o, 0.7)
        pat = [0, 2, 1, 2, 3, 2, 1, 2]                   # restless plucked 8ths: this is what makes the layer feel tense
        for k in range(8):
            s.put(v_lead("pluck", m(ext[pat[k] % len(ext)] + 12), 0.5), o + k * 0.5, 0.32)
    return s.buf


def stem_chaos(spec, r):
    s = Stem()
    up = [0, 1, 2, 3, 4, 3, 2, 1]
    for b, (cr, q) in enumerate(_bar_chords(spec)):
        ext = ext_tones(cr + 12, q)
        o = b * 4
        for k in range(16):                              # 16th-note arpeggio
            f = m(ext[up[k % 8] % len(ext)] + 12)
            c = int(0.25 * BEAT) + int(0.03 * SR)
            x = mul(lp(osc("square", f, c), 3000), env_ad(c, 0.001, 0.05))
            s.put(x, o + k * 0.25, 0.3)
        for beat in (1.5, 3.5):                          # off-beat stabs with a tritone in them
            notes = [cr, cr + QUAL[q][1], cr + QUAL[q][2], cr + 6]
            c = int(0.5 * BEAT)
            st = lp(add(*[osc("saw", m(t + 12), c) for t in notes]), 2200)
            s.put(mul(st, env_ad(c, 0.002, 0.1)), o + beat, 0.22)
        if b % 2 == 1:                                   # bus-alarm chirp: two rising sweeps
            c = int(0.5 * BEAT)
            for k in range(2):
                sw = mul(osc("sine", sweep(700.0, 1100.0, c), c), env_adsr(c, 0.02, 0.05, 0.8, 0.05))
                s.put(sw, o + 2 + k * 0.5, 0.18)
    for end in (16, 32):                                 # riser into the end of every 4 bars
        c = int(2 * BEAT)
        ris = hp(white(r, c), 2500)
        ris = [v * ((i / c) ** 2) for i, v in enumerate(ris)]
        s.put(ris, end - 2, 0.35)
    return s.buf


STEM_FUNCS = [stem_base, stem_rhythm, stem_tension, stem_chaos]


def render_theme(name):
    """Returns the 4 raw (unmastered) stems of one theme, each PERIOD samples long. Deterministic."""
    spec = THEMES[name]
    return [fn(spec, rng(f"tt-h03/{name}/{LAYERS[i]}")) for i, fn in enumerate(STEM_FUNCS)]
