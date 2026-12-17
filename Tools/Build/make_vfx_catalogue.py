#!/usr/bin/env python3
"""G08 source of Documentation/VFX_CATALOGUE.json. Standard library only. Run: python Tools/Build/make_vfx_catalogue.py [--check]

The catalogue is DATA: one tell per game event (ids read from EventCatalog.cs, never typed here), the damage effects and the comic
effects. Every layer becomes one Unity ParticleSystem when Game/Assets/Editor/Vfx/VfxPrefabBuilder.cs runs. All numbers are PROVISIONAL
(nobody has seen these effects play) and everything is a CANDIDATE awaiting owner approval. --check exits 1 when the checked-in
JSON differs from what this script generates.
"""
import json, pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "Documentation" / "VFX_CATALOGUE.json"
LOG = ROOT / "Documentation" / "VFX_CANDIDATES_LOG.csv"
KIT = ROOT / "Game" / "Assets" / "Art" / "Toon"
EVENTS = ROOT / "Game" / "Assets" / "Scripts" / "Events" / "EventCatalog.cs"
ADD = re.compile(r'^\s*Add\(l,\s*"([a-z0-9_]+)"', re.M)

def c(hexs, a=1.0):
    h = hexs.lstrip("#")
    return [round(int(h[i:i + 2], 16) / 255.0, 3) for i in (0, 2, 4)] + [a]

INK = c("#1a1020")
NOINK = [0, 0, 0, 0]

def layer(name, shape, c0, c1=None, *, size=(0.4, 0.7), curve="pop", life=(0.8, 1.4), rate=6, burst=0, speed=(0.3, 0.8), gravity=0.0,
          emitter="circle", radius=0.5, angle=25, spin=0, noise=0.0, maxp=24, blend="alpha", ink=True, ink_width=0.05, soft=0.03,
          points=8, inner=0.25, thin=0.12, stretch=False, local=True, delay=0.0):
    return {"name": name, "shape": shape, "blend": blend, "colourStart": c0, "colourEnd": c1 or c0,
            "ink": INK if ink else NOINK, "inkWidth": ink_width if ink else 0.0, "softness": soft, "points": points, "inner": inner, "thin": thin,
            "sizeMin": size[0], "sizeMax": size[1], "sizeCurve": curve, "lifeMin": life[0], "lifeMax": life[1], "rate": rate, "burst": burst,
            "speedMin": speed[0], "speedMax": speed[1], "gravity": gravity, "emitter": emitter, "emitterRadius": radius, "emitterAngle": angle,
            "spin": spin, "noise": noise, "maxParticles": maxp, "stretch": stretch, "localSpace": local, "startDelay": delay}

# ---- archetype layers, reused by many tells
def puffs(col, size=(1.0, 1.8), rise=0.5, rate=4, a=0.55):
    c0 = c(col, a); c1 = c(col, 0.0)
    return layer("puffs", "disc", c0, c1, size=size, curve="grow", life=(1.6, 2.6), rate=rate, speed=(rise * 0.5, rise), gravity=-0.05, emitter="sphere",
                 radius=0.5, noise=0.4, maxp=20, ink=False, soft=0.35)
def bang(col, ink=True):      # the "!" that pops over the thing that is about to happen
    return layer("alert", "exclaim", c(col), c(col, 0.9), size=(0.6, 0.6), curve="pop", life=(0.9, 0.9), rate=1.1, speed=(0.2, 0.2), emitter="point",
                 radius=0.0, angle=0, maxp=3, ink=ink, ink_width=0.06, soft=0.02)
def pulse(col, size=(1.6, 1.6), rate=0.8):    # ring that swells out and fades: reads as "attention here"
    return layer("pulse", "ring", c(col, 0.9), c(col, 0.0), size=size, curve="grow", life=(1.2, 1.2), rate=rate, speed=(0, 0), emitter="point", radius=0.0,
                 angle=0, maxp=4, ink=False, thin=0.12, soft=0.08)
def glints(col, shape="spiked", rate=7, size=(0.15, 0.35), life=(0.5, 0.9)):
    return layer("glints", shape, c(col), c(col, 0.0), size=size, curve="pop", life=life, rate=rate, speed=(0.1, 0.5), emitter="box", radius=1.0, angle=0,
                 spin=90, maxp=24, blend="add", ink=False, points=4, inner=0.12, soft=0.1)
def confetti(cols, shape="square", rate=10, grav=0.6, size=(0.12, 0.22), up=(1.2, 2.4), life=(1.2, 1.8)):
    return [layer("confetti%d" % i, shape, c(k), c(k, 0.0), size=size, curve="flat", life=life, rate=rate / len(cols), speed=up, gravity=grav,
                  emitter="cone", radius=0.25, angle=35, spin=240, maxp=16, ink=True, ink_width=0.07, soft=0.02) for i, k in enumerate(cols)]
def drops(col, rate=6, grav=1.0, size=(0.18, 0.3), up=(0.6, 1.4)):
    return layer("drops", "drop", c(col), c(col, 0.0), size=size, curve="flat", life=(0.7, 1.1), rate=rate, speed=up, gravity=grav, emitter="cone", radius=0.2,
                 angle=40, maxp=20, ink=True, ink_width=0.07, soft=0.02)
def streaks(col, rate=14, speed=(6, 9), size=(0.9, 1.4), thin=0.07):
    return layer("streaks", "streak", c(col, 0.8), c(col, 0.0), size=size, curve="flat", life=(0.25, 0.4), rate=rate, speed=speed, emitter="box", radius=2.0,
                 angle=0, maxp=28, ink=False, thin=thin, soft=0.2, stretch=True)
def notes(cols, rate=4):
    return [layer("notes%d" % i, "note", c(k), c(k, 0.0), size=(0.35, 0.55), curve="pop", life=(1.3, 1.9), rate=rate / len(cols), speed=(0.6, 1.2), gravity=-0.1,
                  emitter="cone", radius=0.4, angle=30, spin=30, noise=0.25, maxp=12, ink=True, ink_width=0.07, soft=0.02) for i, k in enumerate(cols)]
def bolts(col, rate=3, size=(0.4, 0.7)):
    return layer("bolts", "bolt", c(col), c(col, 0.0), size=size, curve="pop", life=(0.5, 0.8), rate=rate, speed=(0.1, 0.4), emitter="sphere", radius=0.5, spin=0,
                 maxp=10, blend="alpha", ink=True, ink_width=0.07, soft=0.02)
def sparks(col, rate=10):
    return layer("sparks", "spiked", c(col), c("#ff7a1a", 0.0), size=(0.12, 0.26), curve="shrink", life=(0.4, 0.8), rate=rate, speed=(1.5, 3.5), gravity=0.8,
                 emitter="cone", radius=0.1, angle=45, spin=200, maxp=24, blend="add", ink=False, points=4, inner=0.1, soft=0.1)
def blocks(cols, rate=5):
    return confetti(cols, "square", rate, 0.8, (0.2, 0.34), (0.8, 1.8), (1.0, 1.5))
def coins(rate=6):
    return layer("coins", "disc", c("#ffcc22"), c("#ffcc22", 0.0), size=(0.2, 0.3), curve="flat", life=(0.8, 1.2), rate=rate, speed=(1.0, 2.2), gravity=1.2,
                 emitter="cone", radius=0.2, angle=35, maxp=16, ink=True, ink_width=0.12, soft=0.02)
def hearts(col="#ff5a8a", rate=3):
    return layer("hearts", "heart", c(col), c(col, 0.0), size=(0.3, 0.5), curve="pop", life=(1.2, 1.8), rate=rate, speed=(0.4, 0.9), gravity=-0.1, emitter="sphere",
                 radius=0.4, noise=0.2, maxp=10, ink=True, ink_width=0.07, soft=0.02)

# ---- one tell per event; the first layers are what the player should notice
def S(*xs):
    out = []
    for x in xs:
        out.extend(x if isinstance(x, list) else [x])
    return out

TELLS = {
    "fog_bank": ("bus_front", S(puffs("#cfd6e0", (1.6, 2.6), 0.3, 5), streaks("#e8edf5", 6, (2, 3)))),
    "ice_patch": ("wheel", S(glints("#bfeaff", "spiked", 9), pulse("#8fd8ff"), bang("#8fd8ff"))),
    "duck_crossing": ("bus_front", S(bang("#ffd84a"), pulse("#ffd84a", (1.2, 1.2)), drops("#ffd84a", 3, 0.6))),
    "roadworks": ("bus_front", S(bang("#ff8a1a"), blocks(["#ff8a1a", "#f4f4f4"], 5))),
    "school_zone": ("bus_front", S(pulse("#ffe14a", (2.0, 2.0), 1.0), bang("#ffe14a"), notes(["#ffe14a"], 2))),
    "cobblestones": ("wheel", S(blocks(["#9a9aa6", "#6f6f7d"], 8), streaks("#b8b8c4", 6, (1, 2)))),
    "marching_band": ("bus_front", S(notes(["#ffcc33", "#e8553d", "#ffffff"], 6), pulse("#ffcc33", (1.4, 1.4), 1.5))),
    "speed_camera": ("bus_front", S(layer("flash", "spiked", c("#ffffff"), c("#ffffff", 0.0), size=(1.6, 1.6), curve="pop", life=(0.35, 0.35), rate=0.9, speed=(0, 0),
                                     emitter="point", radius=0, angle=0, maxp=3, blend="add", ink=False, points=10, inner=0.2, soft=0.15), pulse("#ffffff"), bang("#ff3b30"))),
    "tight_connection": ("bus_rear", S(streaks("#ffffff", 16, (8, 12)), pulse("#ff5a3c", (1.8, 1.8), 1.4), bang("#ff5a3c"))),
    "fuse_pop": ("dashboard", S(bolts("#ffe14a", 3), sparks("#ffe14a", 12), bang("#ff3b30"))),
    "nail_strip": ("wheel", S(layer("nails", "spiked", c("#c8c8d0"), c("#c8c8d0", 0.0), size=(0.18, 0.3), curve="flat", life=(0.8, 1.1), rate=8, speed=(0.6, 1.4), gravity=0.7,
                                  emitter="cone", radius=0.2, angle=40, spin=120, maxp=16, ink=True, points=3, inner=0.1), bang("#ff3b30"))),
    "radiator_boil": ("engine", S(puffs("#ffffff", (0.8, 1.4), 1.1, 7, 0.7), drops("#8fd8ff", 5, 0.8), pulse("#ff6a3c", (1.4, 1.4)))),
    "dashboard_sparks": ("dashboard", S(sparks("#ffb02e", 16), bolts("#ffe14a", 2, (0.3, 0.5)), bang("#ff6a3c"))),
    "slow_puncture": ("wheel", S(puffs("#b8b8c4", (0.4, 0.8), 0.6, 6, 0.5), streaks("#d8d8e0", 8, (3, 4), (0.6, 0.9)), bang("#ffb02e"))),
    "engine_smoke": ("engine", S(puffs("#3a3a42", (1.2, 2.2), 0.9, 6, 0.75), bang("#ff6a3c"))),
    "loose_suitcases": ("bus_roof", S(blocks(["#a56a3c", "#6a4a2c"], 4), bang("#ffd84a"), streaks("#ffffff", 4, (2, 3)))),
    "parcel_rush": ("bus_roof", S(blocks(["#d8b070", "#f0d8a0"], 7), pulse("#d8b070", (1.6, 1.6)))),
    "gale_warning": ("bus_roof", S(streaks("#ffffff", 20, (9, 13), (1.2, 2.0)), confetti(["#6fbf4a", "#a8d84a"], "disc", 6, 0.1, (0.1, 0.2), (2, 4)), bang("#8fd8ff"))),
    "fare_dodgers": ("cabin", S(coins(5), bang("#ff5a3c"), pulse("#ffcc22", (1.2, 1.2)))),
    "coin_shortage": ("cabin", S(coins(9), drops("#8fd8ff", 2, 0.8))),
    "school_outing": ("station", S(confetti(["#ff5a8a", "#4ab0ff", "#ffd84a", "#6fcf4a"], "disc", 10, 0.5), bang("#ffd84a"))),
    "football_fans": ("station", S(confetti(["#e8353d", "#ffffff"], "square", 14, 0.7), notes(["#e8353d"], 2), bolts("#ffe14a", 1.5, (0.3, 0.5)))),
    "karaoke_hijack": ("cabin", S(notes(["#ff5a8a", "#b46aff", "#4ab0ff"], 9), pulse("#ff5a8a", (1.8, 1.8), 1.2))),
    "crying_baby": ("cabin", S(drops("#6ec0ff", 8, 1.0, (0.2, 0.34)), pulse("#6ec0ff", (1.3, 1.3), 1.1), bang("#6ec0ff"))),
    "singalong_demand": ("cabin", S(notes(["#ffcc33", "#ff5a8a"], 6), pulse("#ffcc33", (1.6, 1.6)), bang("#ffcc33"))),
    "lost_tourists": ("station", S(drops("#ffd84a", 4, 0.7), pulse("#9a7aff", (1.8, 1.8)), bang("#9a7aff"))),
    "rumour_panic": ("cabin", S(bolts("#ff3b30", 4), drops("#8fd8ff", 6, 0.9), bang("#ff3b30"))),
    "upside_down_map": ("station", S(blocks(["#ffd84a", "#fff2c0"], 6), pulse("#4ab0ff", (1.5, 1.5)), bang("#4ab0ff"))),
    "closed_street": ("bus_front", S(blocks(["#e8353d", "#ffffff"], 6), bang("#e8353d"), pulse("#e8353d", (1.8, 1.8)))),
    "inspector_visit": ("station", S(pulse("#4a7aff", (2.0, 2.0), 1.0), bang("#4a7aff"), glints("#ffd84a", "spiked", 5))),
    "seat_feud": ("cabin", S(bolts("#ff3b30", 5), layer("pow", "spiked", c("#ffd84a"), c("#ffd84a", 0.0), size=(0.9, 1.1), curve="pop", life=(0.4, 0.4), rate=1.6, speed=(0, 0),
                                                   emitter="point", radius=0, angle=0, maxp=3, ink=True, ink_width=0.06, points=9, inner=0.28, soft=0.02))),
    "sticky_door": ("door", S(drops("#8bd84a", 5, 0.3, (0.2, 0.34), (0.2, 0.6)), pulse("#8bd84a", (1.2, 1.2)), bang("#8bd84a"))),
    "stuffy_cabin": ("cabin", S(puffs("#c8e8a8", (1.0, 1.8), 0.25, 4, 0.4), drops("#8fd8ff", 4, 0.8))),
    "wasp_aboard": ("cabin", S(layer("wasp", "disc", c("#ffd020"), c("#ffd020", 0.0), size=(0.12, 0.2), curve="flat", life=(0.8, 1.2), rate=10, speed=(0.8, 1.8), emitter="sphere",
                                    radius=0.8, noise=1.6, maxp=14, ink=True, ink_width=0.2, soft=0.02, local=True), bang("#ff3b30"))),
    "runaway_umbrella": ("door", S(drops("#6ec0ff", 8, 0.9), streaks("#b8d8ff", 8, (3, 5)), pulse("#a05aff", (1.3, 1.3)))),
    "street_parade": ("bus_front", S(notes(["#ff5a8a", "#ffd84a"], 5), confetti(["#ff5a8a", "#4ab0ff", "#ffd84a", "#6fcf4a"], "square", 14, 0.6), pulse("#ffd84a", (2.0, 2.0), 1.0))),
}

def damage_and_comic():
    one = dict(rate=0, speed=(0, 0), emitter="point", radius=0, angle=0, maxp=3)
    pow_ = lambda col, word_pts=9: layer("burst", "spiked", c(col), c(col, 0.0), size=(1.2, 1.4), curve="pop", life=(0.45, 0.45), burst=1, points=word_pts, inner=0.28,
                                         ink=True, ink_width=0.06, soft=0.02, **one)
    dmg = [
        ("vfx.dmg.hit_small", "damage", "bus_front", False, 0.6, "vfx.word.bonk", S(pow_("#ffd84a", 8), sparks("#ffe14a", 0))),
        ("vfx.dmg.hit_big", "damage", "bus_front", False, 0.9, "vfx.word.pow", S(pow_("#ff8a1a", 11), layer("debris", "square", c("#8a8a96"), c("#8a8a96", 0.0), size=(0.15, 0.3), curve="flat", life=(0.8, 1.2), burst=10, speed=(2, 5), gravity=1.2, emitter="sphere", radius=0.2, spin=300, maxp=12, ink=True, ink_width=0.08, soft=0.02))),
        ("vfx.dmg.fuse_blow", "damage", "dashboard", False, 0.8, "vfx.word.zap", S(layer("zap", "bolt", c("#ffe14a"), c("#ffe14a", 0.0), size=(0.9, 1.2), curve="pop", life=(0.5, 0.5), burst=2, speed=(0, 0.3), emitter="sphere", radius=0.3, maxp=4, ink=True, ink_width=0.07, soft=0.02), sparks("#ffb02e", 0))),
        ("vfx.dmg.tyre_burst", "damage", "wheel", False, 0.9, "vfx.word.pow", S(pow_("#e8e8f0", 9), puffs("#d8d8e0", (0.8, 1.6), 1.5, 0, 0.6))),
        ("vfx.dmg.steam_vent", "damage", "engine", False, 1.2, "vfx.word.hiss", S(puffs("#ffffff", (0.8, 1.6), 1.6, 0, 0.8), streaks("#ffffff", 0, (3, 5)))),
        ("vfx.dmg.luggage_thump", "damage", "bus_roof", False, 0.6, "vfx.word.bonk", S(pow_("#c8a070", 7), layer("dust", "disc", c("#cfc4b0", 0.6), c("#cfc4b0", 0.0), size=(0.6, 1.0), curve="grow", life=(0.7, 1.0), burst=5, speed=(0.5, 1.2), emitter="sphere", radius=0.3, maxp=8, ink=False, soft=0.35))),
        ("vfx.dmg.door_slam", "damage", "door", False, 0.5, "vfx.word.crack", S(pow_("#ffffff", 10), pulse("#ffffff", (1.4, 1.4), 0))),
        ("vfx.dmg.mood_down", "damage", "cabin", False, 1.0, None, S(bolts("#ff3b30", 0, (0.4, 0.6)), drops("#8fd8ff", 0))),
        ("vfx.dmg.mood_up", "damage", "cabin", False, 1.2, None, S(hearts("#ff5a8a", 0), glints("#ffe14a", "spiked", 0))),
        ("vfx.dmg.fixed", "damage", "station", False, 1.0, None, S(glints("#ffffff", "spiked", 0), pulse("#6fcf4a", (1.6, 1.6), 0), confetti(["#6fcf4a", "#ffe14a"], "spiked", 0))),
    ]
    comic = [
        ("vfx.comic.pow", "comic", "world", "vfx.word.pow", pow_("#ffd84a", 9)),
        ("vfx.comic.bonk", "comic", "world", "vfx.word.bonk", pow_("#ffa94a", 7)),
        ("vfx.comic.zap", "comic", "world", "vfx.word.zap", layer("zap", "bolt", c("#ffe14a"), c("#ffe14a", 0.0), size=(1.0, 1.0), curve="pop", life=(0.5, 0.5), burst=1, ink=True, ink_width=0.07, soft=0.02, **one)),
        ("vfx.comic.splat", "comic", "world", "vfx.word.splat", layer("splat", "spiked", c("#8bd84a"), c("#8bd84a", 0.0), size=(1.3, 1.3), curve="pop", life=(0.8, 0.8), burst=1, points=12, inner=0.34, ink=True, ink_width=0.06, soft=0.02, **one)),
        ("vfx.comic.poof", "comic", "world", "vfx.word.poof", puffs("#f2f2f8", (0.8, 1.4), 0.8, 0, 0.9)),
        ("vfx.comic.stars_dizzy", "comic", "above_head", None, layer("stars", "spiked", c("#ffd84a"), c("#ffd84a", 0.0), size=(0.2, 0.2), curve="flat", life=(1.2, 1.2), rate=4, speed=(0.05, 0.05), emitter="circle", radius=0.35, spin=160, maxp=6, points=5, inner=0.2, ink=True, ink_width=0.07, soft=0.02)),
        ("vfx.comic.sweat", "comic", "above_head", None, drops("#8fd8ff", 3, 0.6)),
        ("vfx.comic.hearts", "comic", "above_head", None, hearts("#ff5a8a", 3)),
        ("vfx.comic.exclaim", "comic", "above_head", None, bang("#ffd84a")),
        ("vfx.comic.anger", "comic", "above_head", None, bolts("#ff3b30", 2, (0.3, 0.45))),
        ("vfx.comic.notes", "comic", "above_head", None, notes(["#ffcc33", "#ff5a8a"], 4)),
        ("vfx.comic.speedlines", "comic", "bus_rear", None, streaks("#ffffff", 18, (8, 12))),
        ("vfx.comic.sparkle", "comic", "world", None, glints("#ffffff", "spiked", 8)),
    ]
    return dmg, comic

def build():
    ids = ADD.findall(EVENTS.read_text(encoding="utf-8"))
    if not ids:
        raise SystemExit("no events found in EventCatalog.cs")
    missing = [i for i in ids if i not in TELLS]
    extra = [t for t in TELLS if t not in ids]
    if missing or extra:
        raise SystemExit("tell table out of step with EventCatalog.cs: missing %s, unknown %s" % (missing, extra))
    effects = []
    for eid in ids:
        anchor, layers = TELLS[eid]
        effects.append({"id": "vfx.evt.%s.tell" % eid, "category": "event_tell", "event": eid, "anchor": anchor, "loop": True, "duration": 5.0, "wordKey": "", "layers": layers})
    dmg, comic = damage_and_comic()
    for id_, cat, anchor, loop, dur, word, layers in dmg:
        effects.append({"id": id_, "category": cat, "event": "", "anchor": anchor, "loop": loop, "duration": dur, "wordKey": word or "", "layers": layers})
    for id_, cat, anchor, word, layers in comic:
        looping = cat == "comic" and (anchor in ("above_head", "bus_rear") or id_.endswith("sparkle"))
        effects.append({"id": id_, "category": cat, "event": "", "anchor": anchor, "loop": looping, "duration": 1.2 if not looping else 3.0, "wordKey": word or "", "layers": layers if isinstance(layers, list) else [layers]})
    for e in effects:
        for l in e["layers"]:   # a one-shot layer with no rate is a burst
            if l["rate"] <= 0 and l["burst"] <= 0:
                l["burst"] = 1 if l["shape"] in ("ring", "exclaim") else max(2, l["maxParticles"] // 3)
        e["prefab"] = "Assets/Art/Vfx/Prefabs/" + e["id"].replace(".", "_") + ".prefab"
    return {
        "schema": 1,
        "status": "CANDIDATE awaiting owner approval; every number PROVISIONAL, nobody has seen these effects play",
        "generator": "Tools/Build/make_vfx_catalogue.py (edit that, then regenerate; do not hand-edit this file)",
        "licence": "original procedural data and code by project tools, no third-party material; licence to be set by owner (CC0 proposed)",
        "shaderName": "TerribleTransit/ComicFx",
        "budget": {"maxParticlesPerEffect": 120, "maxLayersPerEffect": 8, "maxSizeMetres": 3.0, "maxTellSeconds": 8.0},
        "anchors": ["bus_front", "bus_rear", "bus_roof", "wheel", "engine", "dashboard", "cabin", "door", "station", "above_head", "world"],
        "effects": effects,
    }

def log_rows(cat):
    """Provenance rows (same columns as Documentation/AUDIO_CANDIDATES_LOG.csv): the kit's source files with sha256, and one row per effect."""
    import csv, hashlib, io
    lic = "original code and data by project tools, no third-party material; licence to be set by owner (CC0 proposed)"
    out = io.StringIO(); w = csv.writer(out, lineterminator="\n")
    w.writerow(["file", "id", "class", "origin", "generator", "seed", "licence", "status", "sha256", "viewing"])
    files = sorted(list((KIT / "Shaders").glob("*.shader")) + list((KIT / "Shaders").glob("*.hlsl")) + list((KIT / "Lighting").glob("*.json")))
    for f in files:
        rel = f.relative_to(ROOT).as_posix()
        w.writerow([rel, f.stem, "shader" if f.suffix in (".shader", ".hlsl") else "lighting", "hand-written HLSL/data", "none (source file)", "", lic,
                    "written by an AI agent, awaiting owner approval", hashlib.sha256(f.read_bytes()).hexdigest(), "not seen in Unity"])
    for e in cat["effects"]:
        w.writerow([e["prefab"].replace("Assets/", "Game/Assets/", 1), e["id"], e["category"], "procedural ParticleSystem prefab", "Game/Assets/Editor/Vfx/VfxPrefabBuilder.cs",
                    "catalogue layer index", lic, "recipe only; prefab generated by the editor, awaiting owner approval", "", "not seen in Unity"])
    return out.getvalue()


if __name__ == "__main__":
    cat = build()
    text = json.dumps(cat, indent=1, ensure_ascii=False) + "\n"
    rows = log_rows(cat)
    if "--check" in sys.argv:
        ok = OUT.exists() and OUT.read_text(encoding="utf-8") == text and LOG.exists() and LOG.read_text(encoding="utf-8") == rows
        print("VFX_CATALOGUE.json and VFX_CANDIDATES_LOG.csv", "up to date" if ok else "STALE: run make_vfx_catalogue.py")
        sys.exit(0 if ok else 1)
    OUT.write_text(text, encoding="utf-8", newline="\n")
    LOG.write_text(rows, encoding="utf-8", newline="\n")
    print("wrote", OUT, len(cat["effects"]), "effects, and", LOG)
