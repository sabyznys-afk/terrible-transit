"""Eight G01 passenger archetypes: mesh, humanoid skeleton, rigid toy-figure skinning, palettes and clips.

blender --background --factory-startup --python make.py -- OUT_DIR REPORT.json
Z up, facing -Y, metres.  Everything is made here; no external models, textures or motion data.
"""
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import gertrude  # noqa: E402

FINISHED = {"gertrude": gertrude}     # builders for archetypes that carry finished=True
FPS, GRID, CELL = 30, 8, 32
SKIN = [(0.96, 0.76, 0.62), (0.80, 0.58, 0.42), (0.55, 0.37, 0.26)]
EYE, MOUTH, SHOE = (0.07, 0.06, 0.07), (0.45, 0.16, 0.16), (0.16, 0.13, 0.12)

# height, shoulder width, belly, hip width, forward stoop; colours: top, top (variant b), legs, hair, accent
ARCHETYPES = {
    "carl":     dict(h=1.76, w=1.00, belly=1.00, hips=1.00, stoop=0.00, skin=0, top=(0.13, 0.22, 0.45), alt=(0.30, 0.30, 0.34), legs=(0.70, 0.55, 0.36), hair=(0.22, 0.13, 0.08), accent=(0.55, 0.34, 0.18), style="short", prop="satchel"),
    "gertrude": dict(h=1.55, w=0.95, belly=1.45, hips=1.20, stoop=0.09, skin=0, top=(0.47, 0.22, 0.44), alt=(0.80, 0.55, 0.09), legs=(0.88, 0.82, 0.68), hair=(0.80, 0.80, 0.83), accent=(0.35, 0.18, 0.12), style="bun", prop="stick", finished=True),
    "zed":      dict(h=1.93, w=0.86, belly=0.80, hips=0.82, stoop=0.04, skin=1, top=(0.22, 0.23, 0.26), alt=(0.16, 0.30, 0.24), legs=(0.14, 0.14, 0.17), hair=(0.62, 0.90, 0.16), accent=(0.62, 0.90, 0.16), style="hood", prop="headphones"),
    "brad":     dict(h=1.83, w=1.42, belly=0.92, hips=0.92, stoop=0.00, skin=2, top=(0.96, 0.50, 0.10), alt=(0.12, 0.55, 0.60), legs=(0.20, 0.22, 0.28), hair=(0.10, 0.08, 0.07), accent=(0.94, 0.94, 0.92), style="cap", prop="sportsbag"),
    "stan":     dict(h=1.68, w=0.84, belly=1.20, hips=1.42, stoop=0.02, skin=0, top=(0.42, 0.47, 0.20), alt=(0.55, 0.30, 0.20), legs=(0.36, 0.24, 0.16), hair=(0.40, 0.38, 0.36), accent=(0.20, 0.16, 0.14), style="flatcap", prop="umbrella"),
    "sally":    dict(h=1.68, w=0.98, belly=1.00, hips=1.05, stoop=0.07, skin=1, top=(0.55, 0.85, 0.72), alt=(0.62, 0.66, 0.90), legs=(0.36, 0.42, 0.50), hair=(0.16, 0.10, 0.08), accent=(0.95, 0.80, 0.45), style="ponytail", prop="pillow"),
    "chad":     dict(h=1.90, w=1.24, belly=0.90, hips=0.90, stoop=-0.03, skin=0, top=(0.45, 0.72, 0.95), alt=(0.92, 0.92, 0.90), legs=(0.82, 0.70, 0.50), hair=(0.92, 0.75, 0.35), accent=(0.35, 0.22, 0.12), style="quiff", prop="coffee"),
    "karen":    dict(h=1.70, w=0.94, belly=0.95, hips=1.16, stoop=-0.02, skin=0, top=(0.86, 0.18, 0.55), alt=(0.30, 0.55, 0.30), legs=(0.93, 0.92, 0.90), hair=(0.85, 0.62, 0.30), accent=(0.45, 0.20, 0.40), style="bob", prop="handbag"),
}
UPSET = (0.85, 0.10, 0.08)

# ------------------------------------------------------------------ palette
CELLS = []          # (key, colour)


def cell(key, colour):
    for i, (k, _) in enumerate(CELLS):
        if k == key:
            return i
    CELLS.append((key, colour))
    return len(CELLS) - 1


def palettes():
    """Three textures with the same layout: A, B (other top colour) and upset (every top turns red)."""
    paths = []
    for name in ("a", "b", "upset"):
        image = bpy.data.images.new("passenger_palette_" + name, GRID * CELL, GRID * CELL, alpha=False)
        pixels = [0.5, 0.5, 0.5, 1.0] * (GRID * CELL) ** 2
        for index, (key, colour) in enumerate(CELLS):
            if key.startswith("top:"):
                _, owner, *shade = key.split(":")
                who = ARCHETYPES[owner]
                colour = who["top"] if name == "a" else who["alt"] if name == "b" else UPSET
                if shade:                                   # a darker trim of the same top
                    colour = tuple(c * FINISHED[owner].SHADE[shade[0]] for c in colour)
            for y in range((index // GRID) * CELL, (index // GRID + 1) * CELL):
                start = (y * GRID * CELL + (index % GRID) * CELL) * 4
                pixels[start:start + CELL * 4] = [*colour, 1.0] * CELL
        image.pixels = pixels
        path = OUT / f"passenger_palette_{name}.png"
        image.filepath_raw = str(path.resolve())
        image.file_format = "PNG"
        image.save()
        paths.append(path.name)
    return paths


# ------------------------------------------------------------------ geometry
class Body:
    """Collects shapes; every shape is tied rigidly to one bone and one palette cell."""

    def __init__(self, detail=1.0):
        self.parts = {}
        self.detail = detail          # 1 = LOD0; lower levels use coarser spheres and plain boxes

    def sphere(self, segs, rings):
        d = self.detail
        if d == 1.0:
            return segs, rings
        if d < 0.5:
            return (8, 5) if segs >= 16 else (5, 3)
        return max(6, round(segs * d)), max(4, round(rings * d))

    def add(self, group, bm, bone, colour_cell):
        verts, faces = self.parts.setdefault(group, ([], []))
        base = len(verts)
        bm.verts.ensure_lookup_table()
        bm.verts.index_update()
        for v in bm.verts:
            verts.append((v.co.copy(), bone))
        for f in bm.faces:
            faces.append(([base + v.index for v in f.verts], colour_cell))
        bm.free()

    def limb(self, group, bone, colour, a, b, ra, rb, segs=9):
        """A rounded tapered segment from a to b."""
        a, b = Vector(a), Vector(b)
        if group == "body":                      # G01: chunky trunk and limbs
            fat = 1.48 if bone in ("Hips", "Spine", "Chest") else 1.25 if bone == "Neck" else 1.42
            ra, rb = ra * fat, rb * fat
        axis = b - a
        bm = bmesh.new()
        u, v = self.sphere(segs, 7)
        bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=1.0)
        rotation = Vector((0, 0, 1)).rotation_difference(axis.normalized()).to_matrix()
        for v in bm.verts:
            top = v.co.z > 0.0
            r = rb if top else ra
            local = Vector((v.co.x * r, v.co.y * r, v.co.z * r + (axis.length if top else 0.0)))
            v.co = a + rotation @ local
        self.add(group, bm, bone, colour)

    def ball(self, group, bone, colour, centre, radii, segs=11, rings=7):
        bm = bmesh.new()
        u, w = self.sphere(segs, rings)
        bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=w, radius=1.0)
        for v in bm.verts:
            v.co = Vector(centre) + Vector((v.co.x * radii[0], v.co.y * radii[1], v.co.z * radii[2]))
        self.add(group, bm, bone, colour)

    def box(self, group, bone, colour, centre, size, bevel=0.012, rotation=None):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        if bevel and self.detail == 1.0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, 0.4 * min(size)), segments=1, affect="EDGES", profile=0.5)
        matrix = Matrix.Translation(Vector(centre)) @ (rotation.to_matrix().to_4x4() if rotation else Matrix())
        bmesh.ops.transform(bm, matrix=matrix, verts=bm.verts)
        self.add(group, bm, bone, colour)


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


def register_cells():
    """Every archetype's cells in the original order first, then the extra cells of finished ones, so nobody's UVs move."""
    for name, a in ARCHETYPES.items():
        shared_cells(name, a)
    for name, a in ARCHETYPES.items():
        if a.get("finished"):
            FINISHED[name].cells(cell, name, a)


def figure(name, a, detail=1.0):
    j, h = joints(a), a["h"]
    b = Body(detail)
    top, legs, hair, accent, skin, shoe, eye, mouth = shared_cells(name, a)
    if a.get("finished"):
        level = 0 if detail == 1.0 else 1 if detail > 0.5 else 2
        FINISHED[name].build(b, j, FINISHED[name].cells(cell, name, a), level, BONES, pose, clips(h))
        return j, b
    u = h / 1.75
    # torso and legs
    b.limb("body", "Hips", legs, j["Hips"] + Vector((0, 0, -0.02)), j["Spine"], 0.105 * u * a["hips"], 0.11 * u * a["belly"], 14)
    b.limb("body", "Spine", top, j["Spine"], j["Chest"], 0.115 * u * a["belly"], 0.115 * u * max(a["belly"], a["w"] * 0.95), 14)
    b.limb("body", "Chest", top, j["Chest"], j["Neck"] + Vector((0, 0, -0.07 * u)), 0.12 * u * max(a["belly"] * 0.92, a["w"]), 0.10 * u * a["w"], 14)
    b.limb("body", "Neck", skin, j["Neck"] + Vector((0, 0, -0.02)), j["Head"] + Vector((0, 0, 0.02)), 0.045 * u, 0.045 * u)
    for s in "LR":
        b.limb("body", f"Shoulder{s}", top, j[f"Shoulder{s}"], j[f"UpperArm{s}"], 0.062 * u, 0.060 * u * a["w"])
        b.limb("body", f"UpperArm{s}", top, j[f"UpperArm{s}"], j[f"LowerArm{s}"], 0.058 * u * a["w"] ** 0.5, 0.047 * u)
        b.limb("body", f"LowerArm{s}", top, j[f"LowerArm{s}"], j[f"Hand{s}"], 0.048 * u, 0.038 * u)
        hand = j[f"Hand{s}"].lerp(j[f"HandEnd{s}"], 0.55)
        b.ball("body", f"Hand{s}", skin, hand, (0.074 * u, 0.060 * u, 0.066 * u))
        b.limb("body", f"UpperLeg{s}", legs, j[f"UpperLeg{s}"], j[f"LowerLeg{s}"], 0.085 * u * a["hips"] ** 0.5, 0.062 * u)
        b.limb("body", f"LowerLeg{s}", legs, j[f"LowerLeg{s}"], j[f"Foot{s}"] + Vector((0, 0, 0.03)), 0.062 * u, 0.050 * u)
        foot = j[f"Foot{s}"]
        b.ball("body", f"Foot{s}", shoe, (foot.x, foot.y - 0.045 * u, 0.062 * u), (0.092 * u, 0.150 * u, 0.062 * u))
    # head and the three faces
    rz = 0.5 * (j["HeadTop"].z - j["Head"].z)
    c = Vector((0, j["Head"].y, j["Head"].z + rz))
    rx, ry = rz * 0.90, rz * 0.88
    b.ball("body", "Head", skin, c, (rx, ry, rz), 16, 11)
    b.ball("body", "Head", skin, c + Vector((0, -ry * 0.98, -rz * 0.08)), (0.030 * u, 0.034 * u, 0.030 * u), 8, 6)
    front = c.y - ry * 0.93
    for s, k in (("L", 1), ("R", -1)):
        ex = k * rx * 0.38
        b.ball("face_calm", "Head", eye, (ex, front, c.z + rz * 0.10), (0.024 * u, 0.012 * u, 0.034 * u), 8, 6)
        b.box("face_calm", "Head", hair, (ex, front - 0.006, c.z + rz * 0.34), (0.075 * u, 0.018 * u, 0.018 * u), 0.006)
        b.ball("face_angry", "Head", eye, (ex, front, c.z + rz * 0.06), (0.026 * u, 0.012 * u, 0.026 * u), 8, 6)
        b.box("face_angry", "Head", hair, (ex, front - 0.008, c.z + rz * 0.27), (0.092 * u, 0.020 * u, 0.026 * u), 0.006, Quaternion((0, 1, 0), math.radians(k * 24)))
        b.box("face_asleep", "Head", eye, (ex, front - 0.004, c.z + rz * 0.07), (0.058 * u, 0.012 * u, 0.012 * u), 0.004)
        b.box("face_asleep", "Head", hair, (ex, front - 0.006, c.z + rz * 0.30), (0.072 * u, 0.016 * u, 0.016 * u), 0.005)
    b.box("face_calm", "Head", mouth, (0, front + 0.006, c.z - rz * 0.40), (0.085 * u, 0.016 * u, 0.020 * u), 0.008)
    b.ball("face_angry", "Head", mouth, (0, front + 0.012, c.z - rz * 0.43), (0.045 * u, 0.018 * u, 0.034 * u), 10, 6)
    b.ball("face_asleep", "Head", mouth, (0, front + 0.012, c.z - rz * 0.42), (0.022 * u, 0.012 * u, 0.022 * u), 8, 6)

    # hair or hat, in two variations
    def cap_of_hair(group, lift=0.10, scale=1.06):
        b.ball(group, "Head", hair, c + Vector((0, 0.03, rz * lift)), (rx * scale, ry * scale, rz * 0.96), 16, 10)

    style = a["style"]
    if style in ("short", "quiff"):
        b.ball("hair_a", "Head", hair, c + Vector((0, 0.028, rz * 0.40)), (rx * 1.04, ry * 1.04, rz * 0.68), 16, 10)
        if style == "quiff":
            b.ball("hair_a", "Head", hair, c + Vector((0, -ry * 0.55, rz * 0.92)), (rx * 0.55, ry * 0.5, rz * 0.34))
        b.ball("hair_b", "Head", hair, c + Vector((0, 0.034, rz * 0.44)), (rx * 1.08, ry * 1.06, rz * 0.66), 16, 10)
        b.box("hair_b", "Head", accent, c + Vector((0, front - c.y - 0.012, rz * 0.12)), (rx * 1.5, 0.016, 0.050), 0.012)      # glasses
    elif style == "bun":
        cap_of_hair("hair_a", 0.30, 1.03)
        b.ball("hair_a", "Head", hair, c + Vector((0, ry * 0.65, rz * 0.85)), (0.075, 0.075, 0.07))
        cap_of_hair("hair_b", 0.30, 1.03)
        b.ball("hair_b", "Head", accent, c + Vector((0, 0.02, rz * 0.78)), (rx * 1.15, ry * 1.15, rz * 0.32))                  # hat
    elif style == "hood":
        b.ball("hair_a", "Head", top, c + Vector((0, 0.07, 0.03)), (rx * 1.20, ry * 1.08, rz * 1.12), 14, 9)
        b.ball("hair_a", "Head", hair, c + Vector((0, -ry * 0.55, rz * 0.74)), (rx * 0.6, ry * 0.35, rz * 0.22))
        b.ball("hair_b", "Head", hair, c + Vector((0, 0.03, rz * 0.48)), (rx * 1.05, ry * 1.05, rz * 0.70), 16, 10)
        b.ball("hair_b", "Chest", top, j["Neck"] + Vector((0, 0.11, -0.05)), (0.15, 0.08, 0.10))
    elif style in ("cap", "flatcap"):
        high = 0.62 if style == "cap" else 0.70
        b.ball("hair_a", "Head", accent, c + Vector((0, 0.01, rz * high)), (rx * 1.06, ry * 1.06, rz * (0.55 if style == "cap" else 0.38)), 16, 8)
        b.box("hair_a", "Head", accent, c + Vector((0, -ry * 1.12, rz * 0.62)), (rx * 1.1, ry * 0.55, 0.028), 0.012)
        b.ball("hair_b", "Head", hair, c + Vector((0, 0.03, rz * 0.45)), (rx * 1.04, ry * 1.04, rz * 0.62), 16, 10)
        b.box("hair_b", "Head", accent, c + Vector((0, front - c.y + 0.004, rz * 0.62)), (rx * 1.7, 0.03, 0.045), 0.012)        # headband
    elif style == "ponytail":
        cap_of_hair("hair_a", 0.28, 1.05)
        b.limb("hair_a", "Head", hair, c + Vector((0, ry, rz * 0.45)), c + Vector((0, ry * 1.45, -rz * 0.55)), 0.075, 0.035)
        cap_of_hair("hair_b", 0.28, 1.05)
        b.ball("hair_b", "Head", hair, c + Vector((0, ry * 0.5, rz * 0.9)), (0.09, 0.09, 0.08))
    elif style == "bob":
        b.ball("hair_a", "Head", hair, c + Vector((0, 0.05, 0.02)), (rx * 1.22, ry * 1.02, rz * 1.04), 16, 10)
        b.ball("hair_a", "Head", hair, c + Vector((0, -ry * 0.45, rz * 0.80)), (rx * 0.95, ry * 0.55, rz * 0.30))
        cap_of_hair("hair_b", 0.30, 1.07)
        b.ball("hair_b", "Head", accent, c + Vector((rx * 0.55, -ry * 0.3, rz * 0.85)), (0.06, 0.06, 0.04))
    # the signature prop
    prop = a["prop"]
    hr, hl = j["HandR"].lerp(j["HandEndR"], 0.55), j["HandL"].lerp(j["HandEndL"], 0.55)
    belt = 0.182 * u * max(a["belly"], a["hips"])
    if prop == "satchel":
        b.box("prop", "Hips", accent, j["Hips"] + Vector((belt + 0.07, 0, 0.02)), (0.11, 0.28, 0.24), 0.035)
        b.limb("prop", "Chest", accent, j["Hips"] + Vector((belt + 0.04, -0.02, 0.12)), j["Neck"] + Vector((-0.07, -0.10, -0.06)), 0.022, 0.022, 8)
    elif prop == "stick":
        b.limb("prop", "HandR", accent, hr, hr + Vector((-(hr.z - 0.05), 0, 0)), 0.026, 0.022, 8)
        b.ball("prop", "HandR", accent, hr, (0.05, 0.05, 0.05), 8, 6)
    elif prop == "headphones":
        for k in (1, -1):
            b.ball("prop", "Head", accent, c + Vector((k * rx * 1.16, 0.02, 0)), (0.040, 0.075, 0.085), 10, 8)
        b.limb("prop", "Head", eye, c + Vector((-rx * 1.1, 0.02, rz * 0.7)), c + Vector((rx * 1.1, 0.02, rz * 0.7)), 0.022, 0.022, 8)
    elif prop == "sportsbag":
        b.limb("prop", "Chest", accent, j["Chest"] + Vector((-0.17, 0.31, -0.14)), j["Chest"] + Vector((0.17, 0.31, 0.06)), 0.11, 0.11)
    elif prop == "umbrella":
        b.limb("prop", "HandL", accent, hl, hl + Vector((hl.z * 0.55, 0, 0)), 0.045, 0.018, 8)
        b.ball("prop", "HandL", accent, hl + Vector((-0.04, 0, 0)), (0.035, 0.035, 0.035), 8, 6)
    elif prop == "pillow":
        for k in (1, -1):
            b.ball("prop", "Chest", accent, j["Neck"] + Vector((k * 0.09, 0.015, -0.005)), (0.080, 0.095, 0.055), 10, 8)
        b.ball("prop", "Chest", accent, j["Neck"] + Vector((0, 0.09, 0.0)), (0.11, 0.065, 0.06), 10, 8)
    elif prop == "coffee":
        b.limb("prop", "HandR", accent, hr + Vector((0, -0.07, -0.05)), hr + Vector((0, -0.07, 0.07)), 0.040, 0.050, 10)
    elif prop == "handbag":
        b.box("prop", "Hips", accent, j["Hips"] + Vector((-(belt + 0.09), 0, 0.03)), (0.16, 0.34, 0.28), 0.06)
        b.limb("prop", "Chest", accent, j["Hips"] + Vector((-(belt + 0.07), 0, 0.17)), j["Neck"] + Vector((-0.12, 0, -0.07)), 0.022, 0.022, 8)
    return j, b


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
        mesh.shade_smooth()
        mesh.set_sharp_from_angle(angle=math.radians(50))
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
        "idle": (True, [(0, dict(spine=0)), (45, dict(spine=3, head=-2, arms_l=(2, 2, 10), arms_r=(2, 2, 10))), (90, dict(spine=0))]),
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
                         (16, dict(tip=-80, arms_l=(70, 80, 40), arms_r=(70, 80, 40), legs_l=(60, 55), legs_r=(35, 40), hips=(0, 0.35, -(0.445 * h - 0.22)))),
                         (24, dict(tip=-88, arms_l=(10, 70, 10), arms_r=(10, 70, 10), legs_l=(20, 20), legs_r=(5, 10), hips=(0, 0.42, -(0.445 * h - 0.14))))]),
        "get_up": (False, [(0, dict(tip=-88, arms_l=(10, 70, 10), arms_r=(10, 70, 10), legs_l=(20, 20), legs_r=(5, 10), hips=(0, 0.42, -(0.445 * h - 0.14)))),
                           (14, dict(tip=-25, spine=35, arms_l=(40, 20, 30), arms_r=(40, 20, 30), legs_l=(85, 110), legs_r=(70, 100), hips=(0, 0.2, -(0.445 * h - 0.30)))),
                           (28, dict(spine=30, legs_l=(65, 95), legs_r=(-10, 95), arms_l=(30, 10, 30), arms_r=(30, 10, 30), hips=(0, 0.05, -0.18))), (40, stand)]),
    }


def animate(arm, h):
    rest = {b.name: b.matrix_local.to_quaternion() for b in arm.data.bones}
    arm.animation_data_create()
    lengths = {}
    for name, (loop, keys) in clips(h).items():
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


def main():
    global OUT, REPORT
    OUT = Path(sys.argv[sys.argv.index("--") + 1])
    REPORT = Path(sys.argv[sys.argv.index("--") + 2])
    OUT.mkdir(parents=True, exist_ok=True)
    register_cells()
    report = {"characters": {}}
    for name, a in ARCHETYPES.items():
        material = fresh()
        j, body = figure(name, a)
        arm = armature("Armature", j)
        made = meshes(body, arm, material)
        for level, detail in ((1, 0.65), (2, 0.35)):
            made += meshes(figure(name, a, detail)[1], arm, material, f"_LOD{level}")
        export(OUT / f"{name}.fbx", [arm] + made, False)
        tris = {}
        for o in made:
            o.data.calc_loop_triangles()
            tris[o.name] = len(o.data.loop_triangles)
        shown = lambda s: tris["body" + s] + max(tris.get("hair_a" + s, 0), tris.get("hair_b" + s, 0)) + tris.get("prop" + s, 0) + tris.get("glasses" + s, 0)
        face = max(v for k, v in tris.items() if k.startswith("face_"))
        worst = shown("") + face
        levels = [worst, shown("_LOD1") + face, shown("_LOD2")]
        top = max((o.matrix_world @ v.co).z for o in made if o.name == "body" for v in o.data.vertices)
        report["characters"][name] = {"height_m": a["h"], "body_top_m": round(top, 3), "head_fraction": round((j["HeadTop"].z - j["Head"].z) / a["h"], 3),
                                      "triangles": tris, "triangles_shown": worst, "triangles_lod": levels}
    # one animation file on an average skeleton; Unity's Humanoid retargets it to the eight bodies
    material = fresh()
    j, body = figure("carl", ARCHETYPES["carl"])
    arm = armature("Armature", j)
    made = meshes(body, arm, material)
    report["clips"] = animate(arm, ARCHETYPES["carl"]["h"])
    # the file's default pose must be the T-pose: Unity builds the humanoid avatar from it
    arm.animation_data.action = None
    for bone in arm.pose.bones:
        bone.rotation_quaternion = (1, 0, 0, 0)
        bone.location = (0, 0, 0)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    export(OUT / "passenger_anims.fbx", [arm] + made, True)
    fresh()
    for name, a in ARCHETYPES.items():
        figure(name, a)          # fills the palette cells in a stable order
    report["palettes"] = palettes()
    report["palette_cells"] = len(CELLS)
    REPORT.write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    gate_files(REPORT.parent)


if __name__ == "__main__":
    main()
