"""Blender step: assemble the Unity-bound scene from the Sculta and Hullyeah outputs.

blender --background --factory-startup --python combine.py -- BUS.glb LOD.glb UCX.glb OUT.glb
blender --background --factory-startup --python combine.py -- --verify IN.fbx REPORT.json

LOD0 is the untouched Sculta mesh (keeps pivots and seat instancing; Hullyeah bakes both away).
LOD1/LOD2 come from Hullyeah only for the parts in DECIMATE; every other part reuses its LOD0 mesh,
because decimating panels, glass, doors, plates and text damaged their look or silhouette.
UCX_ hulls are Hullyeah hulls of the explicit proxies in collision.sculta.
"""
import json
import math
import re
import sys
from pathlib import Path

import bpy
from mathutils import Vector

DECIMATE = re.compile(r"^(wheel_(fl|fr|rl|rr)_(tyre|rim)|seat_|driver_seat|steering_wheel|ticket_validator_|"
                      r"headlight_|tail_light_|mirror_|wheel_arch_trims|grab_)")
# At LOD2 the poles collapse to slivers and the wheels and arch trims turn visibly polygonal, so LOD2 reuses LOD1.
LOD1_ONLY = re.compile(r"^(grab_|wheel_(fl|fr|rl|rr)_tyre|wheel_arch_trims)")


def tris(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(Path(path).resolve()))
    return [o for o in bpy.data.objects if o not in before]


def drop(objects):
    for obj in objects:
        bpy.data.objects.remove(obj, do_unlink=True)


def localise(obj, origin):
    """Move a baked world-space mesh into the frame of `origin`, so its pivot matches LOD0."""
    obj.data.transform(origin.matrix_world.inverted() @ obj.matrix_world)
    obj.matrix_world = origin.matrix_world.copy()


def reshade(mesh):
    attr = mesh.attributes.get("custom_normal")
    if attr:
        mesh.attributes.remove(attr)
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(35))


def combine(bus_path, lod_path, ucx_path, out_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = {o.name: o for o in load(bus_path) if o.type == "MESH"}
    bpy.context.view_layer.update()
    seats = sorted(n for n in parts if n.startswith("seat_"))
    shared = parts[seats[0]].data
    for name in seats[1:]:
        if len(parts[name].data.vertices) != len(shared.vertices):
            raise RuntimeError(f"{name} differs from the seat prototype")
        parts[name].data = shared
    shared.name = "passenger_seat"

    raw = load(lod_path)
    lods = {o.name: o for o in raw if re.search(r"_LOD[12]$", o.name)}
    drop([o for o in raw if o.name not in lods])
    bpy.context.view_layer.update()
    for obj in lods.values():
        for slot in obj.material_slots:
            original = bpy.data.materials.get(re.sub(r"\.\d{3}$", "", slot.material.name))
            slot.material = original

    seat_lod = {}
    for name, part in parts.items():
        previous = part.data
        for level in (1, 2):
            lod = lods[f"{name}_LOD{level}"]
            use_hullyeah = DECIMATE.match(name) and not (level == 2 and LOD1_ONLY.match(name))
            if name.startswith("seat_") and level in seat_lod:
                lod.data = seat_lod[level]
                lod.matrix_world = part.matrix_world.copy()
            elif use_hullyeah and tris(lod) < tris(part):
                localise(lod, part)
                reshade(lod.data)
                lod.data.name = f"{part.data.name}_LOD{level}"
                if name.startswith("seat_"):
                    seat_lod[level] = lod.data
            else:
                lod.data = previous
                lod.matrix_world = part.matrix_world.copy()
            previous = lod.data

    hulls = load(ucx_path)
    keep = [o for o in hulls if o.name.startswith("UCX_")]
    drop([o for o in hulls if o not in keep])
    bpy.context.view_layer.update()
    for obj in keep:
        obj.name = obj.name.replace("UCX_col_", "UCX_")
        obj.data.materials.clear()
        owner = re.match(r"UCX_(door_\w+_leaf_[ab]|wheel_\w\w_tyre)_\d+$", obj.name)
        if owner:  # colliders of moving parts follow them
            parent = parts[owner.group(1)]
            localise(obj, parent)
            obj.parent = parent
            obj.matrix_parent_inverse = parent.matrix_world.inverted()
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.export_scene.gltf(filepath=str(Path(out_path).resolve()), export_format="GLB", export_extras=False)


def verify(fbx_path, report_path):
    """Re-import the FBX and record what actually survived."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(Path(fbx_path).resolve()))
    bpy.context.view_layer.update()
    nodes = []
    for obj in sorted(bpy.context.scene.objects, key=lambda o: o.name):
        if obj.type != "MESH":
            continue
        corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
        low = [min(c[i] for c in corners) for i in range(3)]
        high = [max(c[i] for c in corners) for i in range(3)]
        nodes.append({"name": obj.name, "tris": tris(obj), "mesh": obj.data.name,
                      "parent": obj.parent.name if obj.parent else None,
                      "origin": [round(v, 4) for v in obj.matrix_world.translation],
                      "size": [round(b - a, 4) for a, b in zip(low, high)],
                      "min": [round(v, 4) for v in low], "max": [round(v, 4) for v in high],
                      "materials": [m.name for m in obj.data.materials if m]})
    Path(report_path).write_text(json.dumps({"nodes": nodes}, indent=1) + "\n", encoding="utf-8")


args = sys.argv[sys.argv.index("--") + 1:]
if args[0] == "--verify":
    verify(*args[1:])
else:
    combine(*args)
