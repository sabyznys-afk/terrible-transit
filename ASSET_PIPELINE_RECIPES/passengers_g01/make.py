"""Twelve G01 passenger archetypes: mesh, humanoid skeleton, blended toy-figure skinning, palettes and clips.

blender --background --factory-startup --python make.py -- OUT_DIR REPORT.json
Z up, facing -Y, metres.  Everything is made here; no external models, textures or motion data.
"""
import json
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Quaternion, Vector

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.append(str(HERE.parent / "benchmarks" / "common"))
sys.path.append(str(HERE.parent / "crew_g01"))
import cast  # noqa: E402
import crew_cast  # noqa: E402
import gertrude  # noqa: E402
import people  # noqa: E402
import surfaces  # noqa: E402

FINISHED = {"gertrude": gertrude}     # hand-modelled archetypes; all others come from people.py and cast.py
FPS, GRID, CELL = 30, 16, 16          # a 256 px atlas: 16 x 16 cells
SKIN = [(0.97, 0.78, 0.65), (0.84, 0.60, 0.43), (0.62, 0.42, 0.29), (0.45, 0.29, 0.21), (0.91, 0.69, 0.52)]
SKIN[0] = (0.96, 0.76, 0.62)
EYE, MOUTH, SHOE = (0.07, 0.06, 0.07), (0.36, 0.10, 0.11), (0.16, 0.13, 0.12)
REF = "carl"                          # the skeleton the shared clips are keyed on

# height, shoulder factor, belly, hip factor, forward stoop; colours: top, top (variant b), legs, hair, accent
ARCHETYPES = {
    "carl":     dict(h=1.76, w=1.00, belly=1.00, hips=1.00, stoop=0.00, skin=0, top=(0.13, 0.22, 0.45), alt=(0.30, 0.30, 0.34), legs=(0.70, 0.55, 0.36), hair=(0.26, 0.15, 0.09), accent=(0.55, 0.34, 0.18)),
    "gertrude": dict(h=1.55, w=0.95, belly=1.45, hips=1.20, stoop=0.09, skin=0, top=(0.47, 0.22, 0.44), alt=(0.80, 0.55, 0.09), legs=(0.88, 0.82, 0.68), hair=(0.80, 0.80, 0.83), accent=(0.35, 0.18, 0.12), finished=True),
    "zed":      dict(h=1.93, w=0.90, belly=0.80, hips=0.82, stoop=0.05, skin=4, top=(0.22, 0.23, 0.27), alt=(0.16, 0.30, 0.24), legs=(0.13, 0.14, 0.18), hair=(0.58, 0.86, 0.14), accent=(0.62, 0.90, 0.16)),
    "brad":     dict(h=1.83, w=1.36, belly=0.92, hips=0.92, stoop=0.00, skin=2, top=(0.96, 0.50, 0.10), alt=(0.12, 0.55, 0.60), legs=(0.20, 0.22, 0.30), hair=(0.11, 0.09, 0.08), accent=(0.95, 0.95, 0.92)),
    "stan":     dict(h=1.68, w=0.96, belly=1.20, hips=1.38, stoop=0.02, skin=0, top=(0.40, 0.46, 0.19), alt=(0.55, 0.30, 0.20), legs=(0.38, 0.25, 0.16), hair=(0.55, 0.52, 0.50), accent=(0.45, 0.22, 0.12)),
    "sally":    dict(h=1.68, w=0.98, belly=1.00, hips=1.05, stoop=0.07, skin=1, top=(0.48, 0.84, 0.70), alt=(0.62, 0.66, 0.90), legs=(0.36, 0.43, 0.54), hair=(0.20, 0.11, 0.08), accent=(0.95, 0.80, 0.45)),
    "chad":     dict(h=1.90, w=1.22, belly=0.90, hips=0.90, stoop=-0.03, skin=0, top=(0.45, 0.72, 0.95), alt=(0.95, 0.72, 0.68), legs=(0.84, 0.72, 0.50), hair=(0.95, 0.76, 0.30), accent=(0.35, 0.22, 0.12)),
    "karen":    dict(h=1.70, w=0.95, belly=0.95, hips=1.16, stoop=-0.02, skin=0, top=(0.86, 0.16, 0.54), alt=(0.30, 0.55, 0.30), legs=(0.94, 0.93, 0.90), hair=(0.90, 0.66, 0.30), accent=(0.45, 0.20, 0.40)),
    # appended after the first eight: their palette cells and geometry must not move
    "ron":      dict(h=1.74, w=1.25, belly=1.70, hips=1.35, stoop=0.00, skin=4, top=(0.20, 0.60, 0.33), alt=(0.16, 0.48, 0.42), legs=(0.30, 0.24, 0.40), hair=(0.34, 0.20, 0.11), accent=(0.83, 0.18, 0.17)),
    "tina":     dict(h=1.54, w=0.90, belly=0.95, hips=1.08, stoop=0.00, skin=1, top=(0.98, 0.42, 0.36), alt=(0.25, 0.72, 0.75), legs=(0.66, 0.58, 0.36), hair=(0.12, 0.08, 0.07), accent=(0.95, 0.52, 0.10)),
    "ian":      dict(h=1.40, w=0.84, belly=0.90, hips=0.95, stoop=0.04, skin=0, top=(0.08, 0.57, 0.56), alt=(0.55, 0.62, 0.20), legs=(0.32, 0.30, 0.28), hair=(0.62, 0.30, 0.10), accent=(0.95, 0.80, 0.25)),
    "sid":      dict(h=1.86, w=1.04, belly=0.90, hips=0.95, stoop=0.03, skin=3, top=(0.25, 0.24, 0.24), alt=(0.42, 0.33, 0.22), legs=(0.14, 0.13, 0.15), hair=(0.09, 0.08, 0.08), accent=(0.45, 0.27, 0.14)),
}
UPSET = (0.85, 0.10, 0.08)
SHADE = {"trim": 0.70, "hat": 0.82}

# ------------------------------------------------------------------ palette
CELLS = []          # (key, colour)
FAMILIES = []       # surface family of each cell (surfaces.py)
GERTRUDE_FAMILY = {"g:white": "matte", "g:lid": "skin", "g:brow": "hair", "g:lip": "matte", "g:tongue": "matte", "g:cheek": "skin",
                   "g:brass": "metal", "g:gem": "plastic", "g:leather": "plastic", "g:wood": "wood", "g:hairshade": "hair", "g:sweat": "plastic",
                   "accent:gertrude": "plastic", "shoe": "rubber", "eye": "matte", "mouth": "matte"}


def family_of(key):
    if key in GERTRUDE_FAMILY:
        return GERTRUDE_FAMILY[key]
    if key.startswith("skin"):
        return "skin"
    if key.startswith("hair"):
        return "hair"
    return "fabric"


def cell(key, colour, family=None):
    for i, (k, _) in enumerate(CELLS):
        if k == key:
            return i
    assert len(CELLS) < GRID * GRID, "the palette is full"
    CELLS.append((key, colour))
    FAMILIES.append(family or family_of(key))
    return len(CELLS) - 1


def clear_cells():
    CELLS.clear()
    FAMILIES.clear()


def palettes(out, prefix="passenger_palette_"):
    """Three textures with the same layout: A, B (other top colour) and upset (every top turns red)."""
    paths = []
    for name in ("a", "b", "upset"):
        image = bpy.data.images.new(prefix + name, GRID * CELL, GRID * CELL, alpha=False)
        pixels = [0.5, 0.5, 0.5, 1.0] * (GRID * CELL) ** 2
        for index, (key, colour) in enumerate(CELLS):
            if key.startswith("top:") and key.split(":")[1] in ARCHETYPES:
                _, owner, *shade = key.split(":")
                who = ARCHETYPES[owner]
                colour = who["top"] if name == "a" else who["alt"] if name == "b" else UPSET
                if shade:                                   # a darker trim of the same top
                    colour = tuple(c * SHADE[shade[0]] for c in colour)
            for y in range((index // GRID) * CELL, (index // GRID + 1) * CELL):
                start = (y * GRID * CELL + (index % GRID) * CELL) * 4
                pixels[start:start + CELL * 4] = [*colour, 1.0] * CELL
        image.pixels = pixels
        path = out / f"{prefix}{name}.png"
        image.filepath_raw = str(path.resolve())
        image.file_format = "PNG"
        image.save()
        paths.append(path.name)
    return paths


# ------------------------------------------------------------------ geometry
class Body:
    """What a builder writes: per group, vertices with their bone weights and faces with their palette cells."""

    def __init__(self):
        self.parts = {}
        self.shapes = {}          # group -> shape name -> {vertex index: bind-space position}


def joints(a):
    """Rest positions in a T-pose.  The head is one fifth of the height."""
    h, w, s = a["h"], a["w"], a["stoop"]
    hip_w, sh_w = 0.064 * h * a["hips"], 0.122 * h * w
    j = {"Hips": (0, 0, 0.445 * h), "Spine": (0, 0, 0.51 * h), "Chest": (0, -s * 0.4, 0.615 * h), "Neck": (0, -s, 0.755 * h),
         "Head": (0, -s * 1.15, 0.795 * h), "HeadTop": (0, -s * 1.15, h)}
    for side, k in (("L", 1), ("R", -1)):
        j[f"Shoulder{side}"] = (k * 0.03 * h, -s * 0.8, 0.725 * h)
        j[f"UpperArm{side}"] = (k * sh_w, -s * 0.8, 0.725 * h)
        j[f"LowerArm{side}"] = (k * (sh_w + 0.150 * h), -s * 0.8, 0.725 * h)
        j[f"Hand{side}"] = (k * (sh_w + 0.285 * h), -s * 0.8, 0.725 * h)
        j[f"HandEnd{side}"] = (k * (sh_w + 0.350 * h), -s * 0.8, 0.725 * h)
        j[f"UpperLeg{side}"] = (k * hip_w, 0, 0.435 * h)
        j[f"LowerLeg{side}"] = (k * hip_w, 0, 0.240 * h)
        j[f"Foot{side}"] = (k * hip_w, 0, 0.055 * h)
        j[f"Toe{side}"] = (k * hip_w, -0.085 * h, 0.020 * h)
    return {k: Vector(v) for k, v in j.items()}


BONES = [("Hips", None, "Spine"), ("Spine", "Hips", "Chest"), ("Chest", "Spine", "Neck"), ("Neck", "Chest", "Head"), ("Head", "Neck", "HeadTop")]
for _s in "LR":
    BONES += [(f"Shoulder{_s}", "Chest", f"UpperArm{_s}"), (f"UpperArm{_s}", f"Shoulder{_s}", f"LowerArm{_s}"), (f"LowerArm{_s}", f"UpperArm{_s}", f"Hand{_s}"),
              (f"Hand{_s}", f"LowerArm{_s}", f"HandEnd{_s}"), (f"UpperLeg{_s}", "Hips", f"LowerLeg{_s}"), (f"LowerLeg{_s}", f"UpperLeg{_s}", f"Foot{_s}"),
              (f"Foot{_s}", f"LowerLeg{_s}", f"Toe{_s}")]


def shared_cells(name, a):
    top, legs, hair = cell(f"top:{name}", a["top"]), cell(f"legs:{name}", a["legs"]), cell(f"hair:{name}", a["hair"])
    accent, skin = cell(f"accent:{name}", a["accent"]), cell(f"skin{a['skin']}", SKIN[a["skin"]])
    return top, legs, hair, accent, skin, cell("shoe", SHOE), cell("eye", EYE), cell("mouth", MOUTH)


def mix(a, b, t):
    return tuple(min(1.0, x + (y - x) * t) for x, y in zip(a, b))


def scale(a, k):
    return tuple(min(1.0, x * k) for x in a)


def plain(rgb, family):
    """A cell shared by everybody who asks for this colour as this surface."""
    return cell(f"{family}:{rgb[0]:.3f},{rgb[1]:.3f},{rgb[2]:.3f}", rgb, family)


def colours(name, a, spec, shared_top=True):
    """Palette cells of a parametric figure, by the names people.py and the casts ask for."""
    skin, hair = SKIN[a["skin"]], a["hair"]
    dark_hair = sum(hair) < 0.55
    c = {
        "skin": cell(f"skin{a['skin']}", skin), "nose": plain(mix(skin, (0.93, 0.42, 0.36), 0.16), "skin"),
        "lid": plain(mix(scale(skin, 0.92), (0.80, 0.35, 0.35), 0.12), "skin"), "cheek": plain(mix(skin, (0.95, 0.40, 0.38), 0.32), "skin"),
        "freckle": plain(scale(skin, 0.72), "skin"), "white": plain((0.97, 0.96, 0.92), "matte"), "pupil": cell("eye", EYE),
        "mouth": cell("mouth", MOUTH), "lip": plain((0.74, 0.26, 0.28) if a["skin"] in (0, 1, 4) else (0.56, 0.20, 0.20), "matte"),
        "tongue": plain((0.92, 0.45, 0.45), "matte"), "sweat": plain((0.55, 0.80, 0.98), "plastic"),
        "hair": cell(f"hair:{name}", hair), "hairshade": plain(mix(hair, (1.0, 0.86, 0.68), 0.18) if dark_hair else scale(hair, 0.76), "hair"),
        "brow": plain(scale(hair, 1.0 if dark_hair else 0.62), "hair"), "facehair": plain(hair, "hair"),
        "hairtie": plain(a["accent"], "fabric"), "accent": plain(a["accent"], "fabric"),
        "legs": plain(a["legs"], "fabric"), "legtrim": plain(scale(a["legs"], 0.76), "fabric"),
        "shoe": plain(SHOE, "plastic"), "sole": plain((0.09, 0.08, 0.08), "rubber"), "brass": plain((0.96, 0.72, 0.22), "metal"),
        "frame": plain((0.20, 0.13, 0.10), "plastic"), "lens": plain((0.30, 0.60, 0.75), "plastic"),
    }
    if shared_top:          # follows palette b and turns red when upset
        c["top"] = cell(f"top:{name}", a["top"])
        c["trim"] = cell(f"top:{name}:trim", scale(a["top"], SHADE["trim"]))
    else:
        c["top"] = plain(a["top"], "fabric")
        c["trim"] = plain(scale(a["top"], 0.72), "fabric")
    c["cuff"] = c["trim"]
    for key, (rgb, family) in spec.get("colours", {}).items():
        c[key] = plain(rgb, family)
    return c


def register_cells():
    """Every passenger's cells in a fixed order, so that UVs do not depend on who is built first."""
    for name, a in ARCHETYPES.items():
        shared_cells(name, a)
        if a.get("finished"):
            FINISHED[name].cells(cell, name, a)
        else:
            colours(name, a, cast.CAST[name])


def figure(name, a, detail=1.0):
    j = joints(a)
    level = 0 if detail == 1.0 else 1 if detail > 0.5 else 2
    body = Body()
    shared_cells(name, a)
    if a.get("finished"):
        FINISHED[name].build(body, j, FINISHED[name].cells(cell, name, a), level, BONES, pose, clips(a["h"]))
    else:
        spec = dict(a.get("spec") or cast.CAST[name], h=a["h"], stoop=a["stoop"])
        people.build(body, j, spec, colours(name, a, spec, shared_top=not a.get("crew")), level, BONES, pose, clips(a["h"]))
    return j, body


def armature(name, j):
    data = bpy.data.armatures.new(name)
    arm = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for bone, parent, tail in BONES:
        e = data.edit_bones.new(bone)
        e.head, e.tail = j[bone], j[tail]
        if parent:
            e.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def meshes(body, arm, material, suffix=""):
    made = []
    shapes = getattr(body, "shapes", {})          # corrective shapes of finished characters
    for group, (verts, faces) in body.parts.items():
        if suffix and group.startswith("face_") and suffix != "":
            continue                      # LOD1 keeps the full faces, LOD2 has none
        keys, group = shapes.get(group, {}), group + suffix
        mesh = bpy.data.meshes.new(group)
        mesh.from_pydata([v for v, _ in verts], [], [f for f, _ in faces])
        mesh.update()
        mesh.materials.append(material)
        uv = mesh.uv_layers.new(name="UVMap").data
        for polygon, (_, index) in zip(mesh.polygons, faces):
            u, v = (index % GRID + 0.5) / GRID, (index // GRID + 0.5) / GRID
            for k, loop in enumerate(polygon.loop_indices):
                angle = 2 * math.pi * k / len(polygon.loop_indices)
                uv[loop].uv = (u + 0.2 / GRID * math.cos(angle), v + 0.2 / GRID * math.sin(angle))
        surfaces.set_family(mesh, [FAMILIES[index] for _, index in faces])
        mesh.shade_smooth()
        mesh.set_sharp_from_angle(angle=math.radians(62))      # ring steps at shoulders and hips stay round
        obj = bpy.data.objects.new(group, mesh)
        bpy.context.scene.collection.objects.link(obj)
        by_bone, blended = {}, []
        for i, (_, bone) in enumerate(verts):
            if isinstance(bone, dict):
                blended.append((i, bone))
            else:
                by_bone.setdefault(bone, []).append(i)
        for bone, indices in by_bone.items():
            obj.vertex_groups.new(name=bone).add(indices, 1.0, "REPLACE")
        for i, weights in blended:
            for bone, w in weights.items():
                (obj.vertex_groups.get(bone) or obj.vertex_groups.new(name=bone)).add([i], w, "REPLACE")
        if any(keys.values()):
            obj.shape_key_add(name="Basis", from_mix=False)
            for key_name, moved in keys.items():
                if moved:
                    key = obj.shape_key_add(name=key_name, from_mix=False)
                    key.value = 0.0          # Blender 5 adds keys at 1.0, and FBX stores that as the weight Unity imports
                    for i, co in moved.items():
                        key.data[i].co = co
        obj.modifiers.new("arm", "ARMATURE").object = arm
        obj.parent = arm
        made.append(obj)
    return made


# ------------------------------------------------------------------ animation
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def rx(deg):
    return Quaternion(X, math.radians(deg))


def ry(deg):
    return Quaternion(Y, math.radians(deg))


def rz(deg):
    return Quaternion(Z, math.radians(deg))


def pose(arms_l=(0, 0, 8), arms_r=(0, 0, 8), legs_l=(0, 0), legs_r=(0, 0), spine=0, lean=0, head=0, turn=0, hips=(0, 0, 0), tip=0, side=0):
    """arms: (swing forward, raise sideways from hanging, elbow bend); legs: (thigh forward, knee bend); angles in degrees."""
    out = {"Spine": rx(spine * 0.5) @ ry(side * 0.5), "Chest": rx(spine * 0.5) @ ry(side * 0.5) @ rz(lean), "Neck": rx(head * 0.4) @ rz(turn * 0.4),
           "Head": rx(head * 0.6) @ rz(turn * 0.6), "Hips": rx(tip)}
    for s, k, (swing, lift, elbow) in (("L", 1, arms_l), ("R", -1, arms_r)):
        out[f"UpperArm{s}"] = rx(-swing) @ ry(k * (80 - lift))
        out[f"LowerArm{s}"] = rz(-k * elbow)
    for s, (thigh, knee) in (("L", legs_l), ("R", legs_r)):
        out[f"UpperLeg{s}"] = rx(-thigh)
        out[f"LowerLeg{s}"] = rx(knee)
        out[f"Foot{s}"] = rx(thigh - knee)       # keeps the sole level
    return out, Vector(hips)


def clips(h):
    sit_drop = 0.54 - 0.445 * h          # hip joint to the seat cushion
    seated = dict(legs_l=(88, 90), legs_r=(88, 90), arms_l=(25, 0, 50), arms_r=(25, 0, 50), hips=(0, 0.02, sit_drop))
    stand = {}
    walk = []
    for i, phase in enumerate(range(0, 9)):
        t = phase / 8 * 2 * math.pi
        swing = 30 * math.sin(t)
        walk.append((i * 4, dict(legs_l=(swing, max(0, 45 * math.cos(t))), legs_r=(-swing, max(0, -45 * math.cos(t))),
                                 arms_l=(-swing * 0.8, 0, 20), arms_r=(swing * 0.8, 0, 20), hips=(0, 0, 0.025 * abs(math.cos(t)) - 0.02), spine=4)))
    return {
        "idle": (True, [(0, dict(arms_l=(1, 1, 12), arms_r=(0, 1, 14))),
                        (26, dict(spine=3, head=-2, arms_l=(3, 3, 14), arms_r=(2, 3, 16))),                      # a breath in
                        (52, dict(spine=1, side=2.5, turn=16, head=1, arms_l=(0, 1, 16), arms_r=(3, 2, 11), legs_r=(4, 9))),          # weight on the left, a look aside
                        (84, dict(spine=3, side=2.5, turn=12, arms_l=(1, 2, 14), arms_r=(4, 3, 13), legs_r=(4, 9))),
                        (112, dict(spine=0, arms_l=(0, 1, 12), arms_r=(0, 1, 14))),
                        (138, dict(spine=2, side=-2.0, turn=-19, head=3, arms_l=(4, 3, 18), arms_r=(0, 1, 12), legs_l=(3, 7))),       # and on the right
                        (162, dict(spine=3, side=-1.5, turn=-6, head=-1, arms_l=(2, 2, 14), arms_r=(1, 1, 13), legs_l=(3, 6))),
                        (180, dict(arms_l=(1, 1, 12), arms_r=(0, 1, 14)))]),
        "idle_hold_rail": (True, [(0, dict(arms_r=(150, 10, 25), legs_l=(4, 6), legs_r=(-4, 6), hips=(0, 0, -0.012))),
                                  (30, dict(arms_r=(152, 10, 28), legs_l=(5, 9), legs_r=(-3, 4), side=3, hips=(0, 0, -0.016))),
                                  (60, dict(arms_r=(150, 10, 25), legs_l=(4, 6), legs_r=(-4, 6), hips=(0, 0, -0.012)))]),
        "walk": (True, walk),
        "board_step": (False, [(0, stand), (10, dict(legs_l=(55, 75), arms_r=(40, 0, 30), spine=10)), (20, dict(legs_l=(20, 25), legs_r=(-15, 30), spine=8, hips=(0, -0.05, 0.03))), (30, stand)]),
        "exit_step": (False, [(0, stand), (10, dict(legs_l=(30, 10), legs_r=(-5, 40), spine=6, hips=(0, -0.03, -0.05))), (22, dict(legs_l=(8, 22), legs_r=(8, 22), spine=10, hips=(0, 0, -0.06))), (30, stand)]),
        "sit_down": (False, [(0, stand), (12, dict(legs_l=(55, 65), legs_r=(55, 65), spine=28, arms_l=(30, 5, 30), arms_r=(30, 5, 30), hips=(0, 0.05, sit_drop * 0.55))), (24, seated)]),
        "sit_idle": (True, [(0, seated), (45, dict(seated, spine=3, head=3)), (90, seated)]),
        "stand_up": (False, [(0, seated), (12, dict(legs_l=(60, 70), legs_r=(60, 70), spine=32, arms_l=(35, 5, 20), arms_r=(35, 5, 20), hips=(0, 0.03, sit_drop * 0.6))), (24, stand)]),
        "sleep": (True, [(0, dict(seated, head=32, spine=8, side=5)), (60, dict(seated, head=38, spine=11, side=6)), (120, dict(seated, head=32, spine=8, side=5))]),
        "react_lurch": (False, [(0, stand), (6, dict(spine=-22, head=-10, arms_l=(25, 55, 20), arms_r=(25, 55, 20), legs_l=(18, 20), legs_r=(-14, 8), hips=(0, 0.05, -0.04))),
                                (16, dict(spine=12, arms_l=(10, 35, 15), arms_r=(10, 35, 15), hips=(0, -0.02, -0.01))), (28, stand)]),
        "react_complain": (False, [(0, stand), (10, dict(arms_r=(95, 15, 40), arms_l=(10, 25, 80), spine=12, head=8)), (18, dict(arms_r=(115, 15, 80), arms_l=(10, 25, 80), spine=14, head=4, turn=-12)),
                                   (26, dict(arms_r=(95, 15, 40), arms_l=(10, 25, 80), spine=12, head=8, turn=12)), (34, dict(arms_r=(115, 15, 80), arms_l=(10, 25, 80), spine=14, head=4)), (48, stand)]),
        "react_cheer": (False, [(0, stand), (8, dict(arms_l=(20, 150, 20), arms_r=(20, 150, 20), head=-12, hips=(0, 0, 0.0))), (16, dict(arms_l=(20, 130, 50), arms_r=(20, 130, 50), head=-8, legs_l=(10, 22), legs_r=(10, 22), hips=(0, 0, -0.04))),
                                (24, dict(arms_l=(20, 155, 15), arms_r=(20, 155, 15), head=-14)), (36, stand)]),
        "angry_idle": (True, [(0, dict(arms_l=(-8, 32, 95), arms_r=(-8, 32, 95), spine=8, head=10)), (15, dict(arms_l=(-8, 32, 95), arms_r=(-8, 32, 95), spine=10, head=10, turn=-14)),
                              (45, dict(arms_l=(-8, 32, 95), arms_r=(-8, 32, 95), spine=10, head=10, turn=14)), (60, dict(arms_l=(-8, 32, 95), arms_r=(-8, 32, 95), spine=8, head=10))]),
        "fall": (False, [(0, stand), (6, dict(tip=-20, arms_l=(40, 70, 30), arms_r=(40, 70, 30), legs_l=(20, 15), legs_r=(5, 10), hips=(0, 0.08, -0.08))),
                         (16, dict(tip=-80, head=8, arms_l=(70, 80, 40), arms_r=(70, 80, 40), legs_l=(60, 55), legs_r=(35, 40), hips=(0, 0.35, -(0.445 * h - 0.22)))),
                         (24, dict(tip=-86, head=36, spine=8, arms_l=(10, 70, 10), arms_r=(10, 70, 10), legs_l=(20, 20), legs_r=(5, 10), hips=(0, 0.42, -(0.445 * h - 0.14))))]),
        "get_up": (False, [(0, dict(tip=-86, head=36, spine=8, arms_l=(10, 70, 10), arms_r=(10, 70, 10), legs_l=(20, 20), legs_r=(5, 10), hips=(0, 0.42, -(0.445 * h - 0.14)))),
                           (14, dict(tip=-25, spine=35, arms_l=(40, 20, 30), arms_r=(40, 20, 30), legs_l=(85, 110), legs_r=(70, 100), hips=(0, 0.2, -(0.445 * h - 0.30)))),
                           (28, dict(spine=30, legs_l=(65, 95), legs_r=(-10, 95), arms_l=(30, 10, 30), arms_r=(30, 10, 30), hips=(0, 0.05, -0.18))), (40, stand)]),
    }


# ------------------------------------------------------------------ feet on the floor
DEFAULTS = dict(arms_l=(0, 0, 8), arms_r=(0, 0, 8), legs_l=(0, 0), legs_r=(0, 0), spine=0, lean=0, head=0, turn=0, hips=(0, 0, 0), tip=0, side=0)
SEATED = ("sit_idle", "sleep")                       # the seat decides the height, not the floor
HALF_SEATED = ("sit_down", "stand_up")               # may be lifted off the floor, never pushed into it


def walk_keys():
    out = []
    for frame in range(33):
        t = frame / 32 * 2 * math.pi
        swing = 30 * math.sin(t)
        out.append((frame, dict(legs_l=(swing, max(0, 45 * math.cos(t))), legs_r=(-swing, max(0, -45 * math.cos(t))),
                                arms_l=(-swing * 0.8, 0, 20), arms_r=(swing * 0.8, 0, 20), spine=4)))
    return out


def every_frame(keys):
    """Keyframes to one set of arguments per frame, eased in and out between the keys."""
    full = [(f, {**DEFAULTS, **a}) for f, a in keys]
    out = []
    for (f0, a), (f1, b) in zip(full, full[1:]):
        for frame in range(f0, f1):
            t = (frame - f0) / (f1 - f0)
            t = t * t * (3 - 2 * t)
            out.append((frame, {k: tuple(x + (y - x) * t for x, y in zip(a[k], b[k])) if isinstance(a[k], tuple) else a[k] + (b[k] - a[k]) * t for k in a}))
    out.append(full[-1])
    return out


class Sole:
    """The skinned vertices of one figure, to find its lowest point in any pose."""

    def __init__(self, name, a):
        clear_cells()          # colours do not matter here, and sixteen figures would not fit one atlas
        j, body = figure(name, a)
        self.j, self.k = j, a["h"] / ARCHETYPES[REF]["h"]
        names = [b for b, _, _ in BONES]
        verts = [v for group, (vs, _) in body.parts.items() if group in ("body", "hair_a", "hair_b") for v in vs]
        worn = len(verts)          # after these: the bags on the hips, which only matter when somebody lies on them
        verts += [v for v in body.parts.get("prop", ([], []))[0] if v[1] == "Hips"]
        self.co = np.array([(*co, 1.0) for co, _ in verts])
        self.w = np.zeros((len(verts), len(names)))
        for i, (_, bone) in enumerate(verts):
            for b, w in (bone.items() if isinstance(bone, dict) else ((bone, 1.0),)):
                self.w[i, names.index(b)] = w
        self.names, self.worn = names, worn

    def lowest(self, arguments, bags=False):
        hips = tuple(v * self.k for v in arguments["hips"])
        posed = gertrude.Pose(self.j, BONES, pose, dict(arguments, hips=hips))
        rows = np.array([list(posed.m[b][2]) for b in self.names])
        return float((self.w * (self.co @ rows.T)).sum(axis=1)[:None if bags else self.worn].min())


def everybody():
    return {**ARCHETYPES, **crew_cast.CREW}


def grounded_clips():
    """The shared clips, keyed on every frame with the hips put where the lowest of all the figures just touches the floor."""
    soles = [Sole(name, a) for name, a in everybody().items()]
    source = clips(ARCHETYPES[REF]["h"])
    out = {}
    for name, (loop, keys) in source.items():
        if name in SEATED:
            out[name] = (loop, keys)
            continue
        frames = walk_keys() if name == "walk" else keys
        frames = every_frame(frames)
        grounded = []
        for frame, arguments in frames:
            need = max(-s.lowest(arguments, name in ("fall", "get_up")) / s.k for s in soles) + 0.002
            if name in HALF_SEATED:
                need = max(0.0, need)
            x, y, z = arguments["hips"]
            grounded.append((frame, dict(arguments, hips=(x, y, z + need))))
        out[name] = (loop, grounded)
    return out


def animate(arm, keyed):
    rest = {b.name: b.matrix_local.to_quaternion() for b in arm.data.bones}
    arm.animation_data_create()
    lengths = {}
    for name, (loop, keys) in keyed.items():
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        arm.animation_data.action = action
        previous = {}
        for frame, arguments in keys:
            rotations, hips = pose(**arguments)
            for bone in arm.pose.bones:
                bone.rotation_mode = "QUATERNION"
                q = rotations.get(bone.name, Quaternion())
                local = rest[bone.name].inverted() @ q @ rest[bone.name]
                if bone.name in previous:
                    local.make_compatible(previous[bone.name])
                previous[bone.name] = local
                bone.rotation_quaternion = local
                bone.keyframe_insert("rotation_quaternion", frame=frame + 1)
            root = arm.pose.bones["Hips"]
            root.location = rest["Hips"].inverted() @ hips
            root.keyframe_insert("location", frame=frame + 1)
        lengths[name] = {"frames": keys[-1][0] + 1, "seconds": round(keys[-1][0] / FPS, 3), "loop": loop}
    return lengths


def export(path, objects, anim):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=str(path.resolve()), use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False, bake_anim=anim, bake_anim_use_all_actions=anim,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, mesh_smooth_type="FACE", path_mode="STRIP")


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    return bpy.data.materials.new("tt_passenger")


def gate_files(folder):
    """One GLB per level of detail of each finished character, textured with palette A, for the asset gate."""
    for name, a in ARCHETYPES.items():
        if not a.get("finished"):
            continue
        for level, detail in enumerate((1.0, 0.65, 0.35)):
            for variant in ("a", "b"):
                material = fresh()
                material.use_nodes = True
                nodes = material.node_tree.nodes
                bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
                tex = nodes.new("ShaderNodeTexImage")
                tex.image, tex.interpolation = bpy.data.images.load(str((OUT / "passenger_palette_a.png").resolve())), "Closest"
                material.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
                bsdf.inputs["Roughness"].default_value = 0.8
                material.use_backface_culling = True
                suffix = f"_LOD{level}" if level else ""
                j, body = figure(name, a, detail)
                if level < 2:           # faces are shared with level 0; take the heaviest one
                    full = figure(name, a)[1].parts
                    face = max((k for k in full if k.startswith("face_")), key=lambda k: sum(len(f) - 2 for f, _ in full[k][1]))
                body.parts = {k: v for k, v in body.parts.items() if k in ("body", "glasses", "prop", "hair_" + variant)}
                arm = armature("Armature", j)
                made = meshes(body, arm, material, suffix)
                if level < 2:
                    only = Body()
                    only.parts = {face: full[face]}
                    made += meshes(only, arm, material)
                bpy.ops.object.select_all(action="DESELECT")
                for o in [arm] + made:
                    o.select_set(True)
                bpy.ops.export_scene.gltf(filepath=str((folder / f"{name}_LOD{level}_{variant}.glb").resolve()), export_format="GLB",
                                          use_selection=True, export_animations=False)


def character(name, a, out):
    """Build one figure with its three levels, export its FBX and return its report entry."""
    material = fresh()
    j, body = figure(name, a)
    arm = armature("Armature", j)
    made = meshes(body, arm, material)
    for level, detail in ((1, 0.65), (2, 0.35)):
        made += meshes(figure(name, a, detail)[1], arm, material, f"_LOD{level}")
    export(out / f"{name}.fbx", [arm] + made, False)
    tris = {}
    for o in made:
        o.data.calc_loop_triangles()
        tris[o.name] = len(o.data.loop_triangles)
    shown = lambda s, h="a": tris["body" + s] + tris.get(f"hair_{h}{s}", 0) + tris.get("prop" + s, 0) + tris.get("glasses" + s, 0)
    face = max([v for k, v in tris.items() if k.startswith("face_")])
    levels = [max(shown("", h) for h in "ab") + face, max(shown("_LOD1", h) for h in "ab") + face, max(shown("_LOD2", h) for h in "ab")]
    top = max((o.matrix_world @ v.co).z for o in made if o.name == "body" for v in o.data.vertices)
    return {"height_m": a["h"], "body_top_m": round(top, 3), "head_fraction": round((j["HeadTop"].z - j["Head"].z) / a["h"], 3),
            "triangles": tris, "triangles_shown": levels[0], "triangles_lod": levels,
            "shapes": sorted({k for keys in body.shapes.values() for k in keys})}


def main():
    global OUT, REPORT
    OUT = Path(sys.argv[sys.argv.index("--") + 1])
    REPORT = Path(sys.argv[sys.argv.index("--") + 2])
    OUT.mkdir(parents=True, exist_ok=True)
    keyed = grounded_clips()           # builds every figure once; the palette is filled again below
    clear_cells()
    register_cells()
    report = {"characters": {}}
    for name, a in ARCHETYPES.items():
        report["characters"][name] = character(name, a, OUT)
    # one animation file on an average skeleton; Unity's Humanoid retargets it to the other bodies
    material = fresh()
    j, body = figure(REF, ARCHETYPES[REF])
    arm = armature("Armature", j)
    made = meshes(body, arm, material)
    for o in made:          # no blend shapes in the animation file: baked weight curves would fight PassengerFigure's
        if o.data.shape_keys:
            o.shape_key_clear()
    report["clips"] = animate(arm, keyed)
    # the file's default pose must be the T-pose: Unity builds the humanoid avatar from it
    arm.animation_data.action = None
    for bone in arm.pose.bones:
        bone.rotation_quaternion = (1, 0, 0, 0)
        bone.location = (0, 0, 0)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    export(OUT / "passenger_anims.fbx", [arm] + made, True)
    fresh()
    report["palettes"] = palettes(OUT)
    report["palette_cells"] = len(CELLS)
    REPORT.write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    gate_files(REPORT.parent)


if __name__ == "__main__":
    main()
