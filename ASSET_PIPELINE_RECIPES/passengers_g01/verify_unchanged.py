"""Compare the exported passenger FBX files of two builds: triangles, vertex bounds and a hash of geometry, UVs and weights.

blender --background --factory-startup --python-exit-code 1 --python verify_unchanged.py -- BEFORE_DIR AFTER_DIR REPORT.json [CHANGED_NAME ...]
Exit code 1 if anything other than the CHANGED_NAMEs differs.  FBX bytes are not compared (they carry time stamps), and neither is element order: Blender's sphere operator does not
create faces in the same order on every run.
"""
import hashlib
import json
import sys
from pathlib import Path

import bpy
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
BEFORE, AFTER, REPORT, CHANGED = Path(args[0]).resolve(), Path(args[1]).resolve(), Path(args[2]).resolve(), set(args[3:])
NAMES = ["carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron", "tina", "ian", "sid", "passenger_anims"]


def stats(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path))
    out = {}
    for o in sorted(bpy.context.scene.objects, key=lambda o: o.name):
        if o.type == "ARMATURE":
            bones = sorted((b.name, b.parent.name if b.parent else "", tuple(round(c, 4) for c in o.matrix_world @ b.head_local)) for b in o.data.bones)
            out["armature"] = {"bones": len(bones), "hash": hashlib.sha256(repr(bones).encode()).hexdigest()[:16]}
        if o.type != "MESH":
            continue
        me = o.data
        me.calc_loop_triangles()
        points = [o.matrix_world @ v.co for v in me.vertices]
        groups = [g.name for g in o.vertex_groups]
        # Order-independent: Blender does not create sphere faces in the same order on every run.
        uv = me.uv_layers[0].data
        key = [tuple(round(c, 4) for c in p) for p in points]
        content = (
            sorted(key),
            sorted((tuple(sorted(key[i] for i in f.vertices)), tuple(sorted({(int(uv[l].uv.x * 8), int(uv[l].uv.y * 8)) for l in f.loop_indices}))) for f in me.polygons),
            sorted((key[v.index], tuple(sorted((groups[g.group], round(g.weight, 3)) for g in v.groups))) for v in me.vertices),
        )
        out[o.name] = {
            "triangles": len(me.loop_triangles), "vertices": len(points),
            "min": [round(min(p[i] for p in points), 4) for i in range(3)],
            "max": [round(max(p[i] for p in points), 4) for i in range(3)],
            "hash": {key: hashlib.sha256(repr(part).encode()).hexdigest()[:12] for key, part in zip(("points", "faces_and_palette_cells", "weights"), content)},
        }
        if me.shape_keys:          # corrective shapes of finished characters
            out[o.name]["shapes"] = {k.name: hashlib.sha256(repr(sorted(tuple(round(c, 4) for c in o.matrix_world @ d.co) for d in k.data)).encode()).hexdigest()[:12]
                                     for k in me.shape_keys.key_blocks}
    if bpy.data.actions:
        out["actions"] = sorted(a.name.split("|")[-1] for a in bpy.data.actions)
    return out


def cell_pixels(path):
    image = bpy.data.images.load(str(path))
    size = image.size[0]
    px = list(image.pixels)
    cell = size // 8
    return [hashlib.sha256(repr([round(v, 3) for y in range((i // 8) * cell, (i // 8 + 1) * cell)
                                 for v in px[(y * size + (i % 8) * cell) * 4:(y * size + (i % 8 + 1) * cell) * 4]]).encode()).hexdigest()[:8] for i in range(64)]


NAMES = [n for n in NAMES if (BEFORE / f"{n}.fbx").is_file()]          # a figure added since BEFORE has nothing to compare with
result, failed = {}, []
for name in NAMES:
    before, after = stats(BEFORE / f"{name}.fbx"), stats(AFTER / f"{name}.fbx")
    same = before == after
    result[name] = {"identical": same, "before": before, "after": after}
    if not same and name not in CHANGED:
        failed.append(name)
for p in ("a", "b", "upset"):
    before, after = cell_pixels(BEFORE / f"passenger_palette_{p}.png"), cell_pixels(AFTER / f"passenger_palette_{p}.png")
    result[f"palette_{p}_changed_cells"] = [i for i in range(64) if before[i] != after[i]]
REPORT.write_text(json.dumps({"failed": failed, "allowed_to_change": sorted(CHANGED), "files": result}, indent=1) + "\n", encoding="utf-8")
for name in NAMES:
    r = result[name]
    print("VERIFY", name, "identical" if r["identical"] else "CHANGED",
          {k: (v["triangles"], r["before"].get(k, {}).get("triangles")) for k, v in r["after"].items() if isinstance(v, dict) and "triangles" in v} if not r["identical"] else "")
for p in ("a", "b", "upset"):
    print("VERIFY palette", p, "changed cells", result[f"palette_{p}_changed_cells"])
if failed:
    raise SystemExit("VERIFY FAIL: unexpected changes in " + ", ".join(failed))
print("VERIFY PASS")
