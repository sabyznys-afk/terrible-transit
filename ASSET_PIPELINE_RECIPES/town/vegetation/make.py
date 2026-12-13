"""Toybox Transit vegetation: clumped lumpy crowns, curved trunks, two or three greens.

Run (headless):
    blender --background --factory-startup --python-exit-code 1 --python make.py -- [--no-renders] [--only A,B]

One FBX per asset in Game/Assets/Art/WN/Town/<Name>/, at most 800 triangles and one material.  Everything random is
seeded, so a rebuild gives the same geometry.
"""
import math
import random
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "streets"))

import bmesh  # noqa: E402
from mathutils import Matrix, Vector, noise  # noqa: E402

from shapes import OVER, extrude, lathe, part, produce, rounded, sweep  # noqa: E402

RECIPE = "ASSET_PIPELINE_RECIPES/town/vegetation/make.py"
GOLDEN = 2.399963229728653


def icosphere(freq):
    """Geodesic sphere with each icosahedron face cut into freq x freq (20, 80, 180 triangles)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
    bm.verts.index_update()
    base = [v.co.copy() for v in bm.verts]
    triangles = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    verts, seen, faces = [], {}, []

    def index(p):
        p = p.normalized()
        key = tuple(round(c, 5) for c in p)
        if key not in seen:
            seen[key] = len(verts)
            verts.append(p)
        return seen[key]

    for a, b, c in triangles:
        va, vb, vc = base[a], base[b], base[c]
        rows = [[index(va + (vb - va) * ((i - j) / freq) + (vc - va) * (j / freq)) for j in range(i + 1)]
                for i in range(freq + 1)]
        for i in range(freq):
            for j in range(i + 1):
                faces.append([rows[i][j], rows[i + 1][j], rows[i + 1][j + 1]])
                if j < i:
                    faces.append([rows[i][j], rows[i + 1][j + 1], rows[i][j + 1]])
    return verts, faces


class Canopy:
    """Overlapping lumpy balls; faces buried inside a neighbour are dropped, so the budget goes to the outline."""

    def __init__(self, m, seed):
        self.m, self.seed, self.clumps = m, seed, []
        self.core = lambda p: False             # anything else that hides faces (the hedge's body)

    def add(self, centre, radius, colour, squash=0.86, subdiv=2, lump=0.075, stretch=(1.0, 1.0)):
        radii = Vector((radius * stretch[0], radius * stretch[1], radius * squash))
        self.clumps.append((Vector(centre), radii, colour, subdiv, lump))

    def emit(self, floor=-1e9):
        level = self.m.lod
        for index, (centre, radii, colour, subdiv, lump) in enumerate(self.clumps):
            verts, faces = icosphere(max(1, subdiv - level))
            spin = Matrix.Rotation(index * GOLDEN + self.seed, 3, "Z") @ Matrix.Rotation(index * 1.3, 3, "X")
            out = []
            for v in verts:
                d = spin @ v
                k = 1.0 + lump * 2.0 * noise.noise(d * 2.1 + Vector((index * 7.3 + self.seed, 0.4, 2.2)))
                p = centre + Vector((d.x * radii.x * k, d.y * radii.y * k, d.z * radii.z * k))
                p.z = max(p.z, floor)
                out.append(p)

            def buried(p):
                if self.core(p):
                    return True
                for other, (c, r, *_rest) in enumerate(self.clumps):
                    if other == index:
                        continue
                    if sum(((p[i] - c[i]) / r[i]) ** 2 for i in range(3)) < 0.72:
                        return True
                return False

            hidden = [buried(p) for p in out]
            keep = [f for f in faces if not all(hidden[i] for i in f) and not all(out[i].z <= floor + 1e-6 for i in f)]
            used = sorted({i for f in keep for i in f})
            remap = {old: new for new, old in enumerate(used)}
            part(self.m, [out[i] for i in used], [[remap[i] for i in f] for f in keep], colour, surface="vegetation",
                 thickness=2 * min(radii))


def scatter(canopy, centre, radii, count, size, colour, seed, z_from=-0.3):
    """Small tufts sitting on the surface of an ellipsoid: they break the silhouette."""
    rng = random.Random(seed)
    for k in range(count):
        z = z_from + (0.95 - z_from) * (k + 0.5) / count
        r = math.sqrt(max(0.0, 1 - z * z))
        a = k * GOLDEN + seed
        p = (centre[0] + radii[0] * r * math.cos(a), centre[1] + radii[1] * r * math.sin(a), centre[2] + radii[2] * z)
        canopy.add(p, size * rng.uniform(0.85, 1.15), colour, squash=0.8, subdiv=1, lump=0.0)


def trunk(m, points, radii, segments=8, colour="wood_dark"):
    if m.lod == 2:
        points, radii = [points[0], points[len(points) // 2], points[-1]], [radii[0], radii[len(radii) // 2], radii[-1]]
    sweep(m, points, radii, segments if m.lod == 0 else 5 if m.lod == 1 else 4, colour, caps=(False, False),
          surface="wood")


def tree_round(m):
    trunk(m, [(0, 0, 0), (0.02, 0, 0.20), (0.10, 0.02, 0.8), (0.11, 0.0, 1.5), (0.0, -0.02, 2.2), (-0.06, 0, 2.9)],
          [0.36, 0.25, 0.21, 0.18, 0.15, 0.11])
    if m.lod < 2:
        trunk(m, [(0.09, 0.0, 1.55), (0.40, 0.05, 2.05), (0.80, 0.05, 2.65)], [0.085, 0.065, 0.045], 6)
        trunk(m, [(0.05, 0.0, 1.95), (-0.35, -0.1, 2.35), (-0.75, -0.2, 2.8)], [0.075, 0.055, 0.04], 6)
    c = Canopy(m, 3)
    c.add((0.0, 0.05, 3.72), 1.30, "leaf", subdiv=3, lump=0.06)
    c.add((0.98, -0.18, 3.20), 0.84, "leaf_dark", subdiv=3 if m.lod == 0 else 2)
    c.add((-1.02, -0.22, 3.36), 0.88, "leaf_dark")
    c.add((0.10, 0.95, 3.34), 0.84, "leaf_dark")
    if m.lod < 2:
        c.add((0.56, -0.58, 4.28), 0.82, "leaf_light", subdiv=3 if m.lod == 0 else 2)
        c.add((-0.52, 0.20, 4.50), 0.80, "leaf_light")
    c.emit()


def tree_tall(m):
    trunk(m, [(0, 0, 0), (0, 0, 0.16), (-0.07, 0, 0.9), (-0.02, 0.02, 1.7), (0.05, 0, 2.6), (0.02, 0, 3.6)],
          [0.32, 0.22, 0.18, 0.15, 0.12, 0.09])
    c = Canopy(m, 11)
    c.add((0.05, 0.0, 2.90), 1.10, "forest", squash=1.06, subdiv=3, lump=0.06)
    c.add((-0.14, 0.10, 4.12), 1.04, "leaf_dark", squash=1.08, subdiv=3 if m.lod == 0 else 2)
    c.add((0.12, -0.06, 5.25), 0.90, "leaf_dark", squash=1.12, subdiv=3 if m.lod == 0 else 2)
    c.add((-0.02, 0.02, 6.25), 0.64, "leaf", squash=1.40)
    if m.lod < 2:
        c.add((0.60, -0.28, 3.55), 0.62, "leaf_dark")
        c.add((-0.62, -0.22, 4.70), 0.55, "leaf")
    c.emit()


def tree_small(m):
    """A young blossom tree in a ring of soil."""
    lathe(m, (0, 0, 0), [(0.56, 0.0), (0.54, 0.075), (0.47, 0.085), (0.45, 0.055)], 12, "stone", surface="concrete")
    lathe(m, (0, 0, 0), [(0.46, 0.05), (0.0, 0.085)], 12, "soil")
    trunk(m, [(0, 0, 0.04), (0.0, 0, 0.2), (-0.08, 0, 0.75), (-0.04, 0.0, 1.25), (0.06, 0, 1.75)],
          [0.17, 0.11, 0.09, 0.075, 0.055], 7)
    if m.lod < 2:
        trunk(m, [(-0.05, 0.0, 1.2), (-0.35, 0.02, 1.6), (-0.48, 0.02, 1.95)], [0.04, 0.03, 0.022], 5)
    c = Canopy(m, 7)
    c.add((0.06, 0.0, 2.25), 0.70, "leaf_light", subdiv=3, lump=0.06)
    c.add((-0.50, -0.05, 2.04), 0.46, "leaf")
    c.add((0.54, 0.12, 1.96), 0.44, "leaf")
    if m.lod < 2:
        c.add((0.05, 0.10, 2.80), 0.42, "leaf_light")
    if m.lod == 0:
        scatter(c, (0.05, 0.0, 2.28), (0.78, 0.73, 0.70), 9, 0.10, "icing_pink", 9, z_from=-0.35)
    elif m.lod == 1:
        scatter(c, (0.05, 0.0, 2.28), (0.78, 0.73, 0.70), 3, 0.14, "icing_pink", 9)
    c.emit()


def bush(m):
    c = Canopy(m, 5)
    c.add((0.0, 0.02, 0.44), 0.52, "leaf", subdiv=3, lump=0.06)
    c.add((-0.50, -0.05, 0.28), 0.38, "leaf_dark", subdiv=3 if m.lod == 0 else 2)
    c.add((0.48, 0.06, 0.31), 0.40, "leaf_dark", subdiv=3 if m.lod == 0 else 2)
    c.add((0.14, -0.38, 0.26), 0.32, "leaf_light")
    if m.lod < 2:
        c.add((-0.18, 0.33, 0.34), 0.35, "leaf_dark")
        c.add((-0.16, -0.10, 0.76), 0.30, "leaf_light")
    c.emit(floor=0.0)


def hedge(m):
    """2 m long and tiling along X: a clipped hedge of staggered leaf clumps around a dark core.

    Clumps that reach past x = -1 or +1 are cut flat there, so neighbouring sections meet without a gap.
    """
    core = [(-0.17, 0.0), (0.17, 0.0), (0.17, 0.60), (0.09, 0.74), (-0.09, 0.74), (-0.17, 0.60)]
    extrude(m, core, "X", -1.0, 1.0, "leaf_dark", c=0, surface="vegetation", caps=True)
    if m.lod == 2:
        return
    lumps = []                                       # (centre, radii, colour)
    for k in range(4):                               # lower row
        lumps.append((Vector((-0.75 + 0.50 * k, (0.012, -0.012)[k % 2], 0.20)),
                      Vector((0.33, 0.305, 0.27)), "leaf_dark"))
    for k in range(5):                               # middle row, half a step over
        lumps.append((Vector((-1.0 + 0.50 * k, (-0.012, 0.012)[k % 2], 0.46)),
                      Vector((0.33, 0.29, 0.27)), ("leaf", "leaf_dark", "leaf", "leaf", "leaf")[k]))
    for k in range(4):                               # crest
        lumps.append((Vector((-0.75 + 0.50 * k, (0.02, -0.025)[k % 2], 0.73 + (0.02, -0.01, 0.05, 0.0)[k])),
                      Vector((0.33, 0.265, 0.24)), ("leaf_light", "leaf", "leaf_light", "leaf")[k]))

    verts0, faces0 = icosphere(2 if m.lod == 0 else 1)

    def inside(p, skip):
        if abs(p.y) < 0.165 and p.z < 0.60:
            return True
        return any(other != skip and sum(((p[a] - c[a]) / r[a]) ** 2 for a in range(3)) < 0.72
                   for other, (c, r, _) in enumerate(lumps))

    for index, (centre, radii, colour) in enumerate(lumps):
        spin = Matrix.Rotation(index * GOLDEN, 3, "Z") @ Matrix.Rotation(index * 1.3, 3, "X")
        out = []
        for v in verts0:
            d = spin @ v
            # the end clumps of the upper row use one shape, so the two cut faces match where sections meet
            k = 1.0 if abs(centre.x) >= 1.0 else 1.0 + 0.14 * noise.noise(d * 2.1 + Vector((index * 7.3, 0.4, 2.2)))
            p = centre + Vector((d.x * radii.x * k, d.y * radii.y * k, d.z * radii.z * k))
            out.append(Vector((max(-1.0, min(1.0, p.x)), p.y, max(0.0, p.z))))
        hidden = [inside(p, index) for p in out]
        keep = [f for f in faces0 if not all(hidden[i] for i in f) and not all(out[i].z <= 1e-6 for i in f)]
        used = sorted({i for f in keep for i in f})
        remap = {old: new for new, old in enumerate(used)}
        part(m, [out[i] for i in used], [[remap[i] for i in f] for f in keep], colour, surface="vegetation",
             thickness=0.45)


def flower(m, x, y, z, colour, size=0.065, stem=True):
    """A plump toy bloom (a squashed, slightly knobbly ball) with a button centre, on an optional short stem."""
    m.smallest = min(m.smallest, 0.03)
    verts, faces = icosphere(1)
    spin = Matrix.Rotation((x * 13.7 + y * 7.1) % 6.28, 3, "Z")
    out = [spin @ v for v in verts]
    part(m, [Vector((x, y, z)) + Vector((v.x * size, v.y * size, v.z * size * 0.55)) for v in out], faces, colour)
    if m.lod == 0:
        lathe(m, (x, y, 0), [(size * 0.45, z + size * 0.44), (0.0, z + size * 0.78)], 5,
              "mustard" if colour not in ("mustard", "butter") else "wood")
        if stem:
            sweep(m, [(x, y, z - 0.14), (x, y, z - 0.01)], 0.016, 3, "leaf_dark", caps=(False, False))


def crown(x, y, mounds):
    """Height of the leaf mounds under (x, y), so that flowers sit on them."""
    top = 0.0
    for cx, cy, cz, r, squash in mounds:
        d = ((x - cx) ** 2 + (y - cy) ** 2) / (r * r)
        if d < 1.0:
            top = max(top, cz + r * squash * math.sqrt(1.0 - d))
    return top


def planter(m):
    body = [(-0.19, 0.04), (0.19, 0.04), (0.235, 0.40), (-0.235, 0.40)]
    extrude(m, body, "X", -0.62, 0.62, "terracotta", c=0.03, surface="matte")
    extrude(m, rounded(-0.265, 0.385, 0.265, 0.465, 0.03, steps=1), "X", -0.66, 0.66,
            "terracotta", c=0.025)
    for x in (-0.50, 0.50):
        extrude(m, rounded(x - 0.08, 0.0, x + 0.08, 0.06, 0.012, steps=1), "Y", -0.21, 0.21, "brick_dark", c=0.012,
                surface="matte")
    part(m, [(-0.61, -0.22, 0.468), (0.61, -0.22, 0.468), (0.61, 0.22, 0.468), (-0.61, 0.22, 0.468)], [(0, 1, 2, 3)],
         "soil")
    mounds = ((-0.36, 0.02, 0.54, 0.23, 0.85), (0.02, 0.05, 0.60, 0.27, 0.85), (0.38, 0.0, 0.55, 0.23, 0.85))
    c = Canopy(m, 17)
    for (x, y, z, r, squash), colour in zip(mounds, ("leaf_dark", "leaf", "leaf_dark")):
        c.add((x, y, z), r, colour, squash=squash, subdiv=2, lump=0.04)
    c.emit(floor=0.46)
    if m.lod == 2:
        return
    heads = [(-0.47, -0.10, "icing_pink"), (-0.29, -0.14, "butter"), (-0.09, -0.15, "paper"),
             (0.13, -0.16, "icing_pink"), (0.33, -0.13, "butter"), (0.49, -0.08, "paper"),
             (-0.38, 0.07, "plum"), (0.04, 0.03, "butter"), (0.38, 0.08, "plum"), (-0.15, 0.13, "icing_pink")]
    for x, y, colour in heads[:len(heads) if m.lod == 0 else 6]:
        flower(m, x, y, max(0.52, crown(x, y, mounds)) + 0.02, colour, size=0.064, stem=False)


def flower_bed(m):
    """2 x 0.8 m with a stone edge and three kinds of flowers."""
    for y in (-0.36, 0.36):
        extrude(m, rounded(y - 0.065, 0.0, y + 0.065, 0.19, 0.012, 0.05, 1), "X", -1.0, 1.0,
                "stone_dark", c=0.02, surface="concrete")
    for x in (-0.935, 0.935):
        extrude(m, rounded(x - 0.065, 0.0, x + 0.065, 0.185, 0.012, 0.05, 1), "Y", -0.30, 0.30,
                "stone_dark", c=0, surface="concrete")
    part(m, [(-0.88, -0.30, 0.13), (0.88, -0.30, 0.13), (0.88, 0.30, 0.13), (-0.88, 0.30, 0.13)], [(0, 1, 2, 3)],
         "soil")
    mounds = tuple((x, (0.04, -0.05)[k % 2], 0.17, 0.25, 0.66) for k, x in enumerate((-0.64, -0.22, 0.22, 0.64)))
    c = Canopy(m, 23)
    for k, (x, y, z, r, squash) in enumerate(mounds):
        c.add((x, y, z), r, ("leaf_dark", "leaf")[k % 2], squash=squash, subdiv=2 if m.lod == 0 else 1, lump=0.04)
    c.emit(floor=0.12)
    if m.lod == 2:
        for x, colour in ((-0.6, "icing_pink"), (0.0, "butter"), (0.6, "plum")):
            flower(m, x, 0.0, 0.34, colour, size=0.14)
        return
    rng = random.Random(23)
    colours = ("icing_pink", "butter", "plum", "paper")
    count = 11 if m.lod == 0 else 5
    for k in range(count):
        x = -0.76 + 1.52 * k / (count - 1)
        y = (-0.17, 0.02, 0.17)[k % 3] + rng.uniform(-0.03, 0.03)
        z = max(0.24, crown(x, y, mounds)) + 0.035
        flower(m, x, y, z, colours[(k // 2) % 4], size=0.068, stem=z > 0.30 or y < -0.1)


def around(width, height):
    d = max(width * 2.0, height * 2.8)
    mid = height * 0.48
    return [("close", (d * 0.45, -d * 0.89, mid + d * 0.22), (0, 0, mid), 50),
            ("game", (5.0, -15.0, 7.0), (0, 0, mid), 36),
            ("side", (-d * 0.95, -d * 0.25, mid + d * 0.12), (0, 0, mid), 50)]


# name, builder, colliders (trunks and solid bodies only), views
ASSETS = [
    ("Veg_TreeRound", tree_round, [((0.45, 0.45, 2.6), (0.05, 0, 1.3))], around(3.8, 5.3)),
    ("Veg_TreeTall", tree_tall, [((0.40, 0.40, 2.4), (0, 0, 1.2))], around(2.4, 7.2)),
    ("Veg_TreeSmall", tree_small, [((0.24, 0.24, 1.8), (0, 0, 0.9))], around(1.8, 3.2)),
    ("Veg_Bush", bush, [], around(1.6, 1.1)),
    ("Veg_Hedge", hedge, [((2.0, 0.6, 0.95), (0, 0, 0.475))], around(2.2, 1.1)),
    ("Veg_Planter", planter, [((1.32, 0.53, 0.47), (0, 0, 0.235))], around(1.4, 0.95)),
    ("Veg_FlowerBed", flower_bed, [((2.0, 0.85, 0.19), (0, 0, 0.095))], around(2.1, 0.6)),
]


def main():
    totals = {}
    for name, build, colliders, views in ASSETS:
        report = produce(name, build, "vegetation", views, colliders, (0.25, 0.09, 0.01), recipe=RECIPE)
        if report:
            totals[name] = report["triangles"]
    print("TT_TOTALS", totals)
    assert not OVER, OVER


if __name__ == "__main__":
    main()
