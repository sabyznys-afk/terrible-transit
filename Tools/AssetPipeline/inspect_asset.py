"""Blender side of validate_assets.py: list what is really in an exported asset, and write its LOD0 as GLB.

blender --background --factory-startup --disable-autoexec --python inspect_asset.py -- INPUT REPORT.json [--glb OUT.glb --lod0 NAMES]

INPUT is .fbx, .glb or .blend.  NAMES is a comma separated list of the objects that make up the visible LOD0;
without it every object that is not a collider (UCX_*) and not a lower level (*_LODn, n > 0) counts.
"""
import json
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
source, report = argv[0], argv[1]
options = dict(zip(argv[2::2], argv[3::2]))


def load(path):
    if path.lower().endswith(".blend"):
        bpy.ops.wm.open_mainfile(filepath=path, use_scripts=False)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path)
    else:
        bpy.ops.import_scene.gltf(filepath=path)


def lower_level(name):
    head, _, tail = name.rpartition("_LOD")
    return bool(head) and tail.isdigit() and int(tail) > 0


load(source)
graph = bpy.context.evaluated_depsgraph_get()
objects = []
for obj in bpy.context.scene.objects:
    if obj.type != "MESH":
        continue
    evaluated = obj.evaluated_get(graph)
    mesh = evaluated.to_mesh()
    mesh.calc_loop_triangles()
    points = [obj.matrix_world @ v.co for v in mesh.vertices]
    low = [min(p[i] for p in points) for i in range(3)] if points else [0, 0, 0]
    high = [max(p[i] for p in points) for i in range(3)] if points else [0, 0, 0]
    used = {p.material_index for p in mesh.polygons}
    objects.append({
        "name": obj.name,
        "triangles": len(mesh.loop_triangles),
        "materials": sorted({s.material.name for i, s in enumerate(obj.material_slots) if s.material and i in used}),
        "uv": bool(mesh.uv_layers),
        "min": [round(v, 4) for v in low],
        "max": [round(v, 4) for v in high],
        "scale": [round(v, 5) for v in obj.matrix_world.to_scale()],
        "modifiers": [m.type for m in obj.modifiers if m.type != "ARMATURE"],
        "collider": obj.name.startswith("UCX_"),
    })
    evaluated.to_mesh_clear()

wanted = options.get("--lod0")
visible = [o for o in objects if not o["collider"] and not lower_level(o["name"])]
if wanted:
    names = set(wanted.split(","))
    visible = [o for o in objects if o["name"] in names]
    missing = sorted(names - {o["name"] for o in visible})
else:
    missing = []

result = {
    "input": source.replace("\\", "/").rsplit("/", 1)[-1],
    "blender": bpy.app.version_string,
    "objects": objects,
    "lod0_objects": [o["name"] for o in visible],
    "lod0_missing": missing,
    "lod0_triangles": sum(o["triangles"] for o in visible),
    "lod0_materials": sorted({m for o in visible for m in o["materials"]}),
    "lod0_min": [min((o["min"][i] for o in visible), default=0) for i in range(3)],
    "lod0_max": [max((o["max"][i] for o in visible), default=0) for i in range(3)],
    "armatures": [{"name": o.name, "bones": len(o.data.bones)} for o in bpy.context.scene.objects if o.type == "ARMATURE"],
}
with open(report, "w", encoding="utf-8") as handle:
    json.dump(result, handle, indent=1)

if "--glb" in options:
    bpy.ops.object.select_all(action="DESELECT")
    keep = set(result["lod0_objects"])
    for obj in bpy.context.scene.objects:
        if obj.name in keep or obj.type == "ARMATURE":
            obj.hide_set(False)
            obj.select_set(True)
    bpy.ops.export_scene.gltf(filepath=options["--glb"], export_format="GLB", use_selection=True, export_apply=True)
print("INSPECT OK", result["lod0_triangles"], "triangles")
