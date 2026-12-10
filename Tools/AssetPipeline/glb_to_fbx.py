"""Convert a GLB to a Unity-ready FBX with Blender, and write a JSON validation report.

blender --background --factory-startup --python Tools/AssetPipeline/glb_to_fbx.py -- IN.glb OUT.fbx [--report R.json] [--anim]

Unity imports FBX natively, so the game needs no glTF package. Blender -Y (model front) becomes Unity +Z.
Embedded textures are written next to the FBX in <name>_textures/.
"""
import argparse
import json
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("target", type=Path)
    parser.add_argument("--report", type=Path)
    parser.add_argument("--anim", action="store_true", help="export armature animation clips")
    args = parser.parse_args(argv)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(args.source.resolve()))
    # For skinned files the glTF importer adds an "Icosphere" bone-shape helper; it must not reach the FBX.
    shapes = {bone.custom_shape for o in bpy.context.scene.objects if o.type == "ARMATURE"
              for bone in o.pose.bones if bone.custom_shape}
    for o in bpy.context.scene.objects:
        if o.type == "ARMATURE":
            for bone in o.pose.bones:
                bone.custom_shape = None
    for shape in shapes:
        bpy.data.objects.remove(shape, do_unlink=True)
    args.target.parent.mkdir(parents=True, exist_ok=True)

    textures = []
    for image in bpy.data.images:
        if image.size[0] == 0 or image.name in ("Render Result", "Viewer Node"):
            continue
        folder = args.target.parent / f"{args.target.stem}_textures"
        folder.mkdir(exist_ok=True)
        stem = "".join(c if c.isalnum() or c in "-_" else "_" for c in Path(image.name).stem)
        out = folder / f"{args.target.stem}_{stem}.png"
        image.filepath_raw = str(out.resolve())
        image.file_format = "PNG"
        image.save()
        textures.append(out.name)

    meshes, low, high = [], Vector((1e18,) * 3), Vector((-1e18,) * 3)
    for obj in bpy.context.scene.objects:
        if obj.type != "MESH":
            continue
        obj.data.calc_loop_triangles()
        meshes.append({"name": obj.name, "tris": len(obj.data.loop_triangles), "verts": len(obj.data.vertices),
                       "materials": [m.name for m in obj.data.materials if m], "uv": bool(obj.data.uv_layers)})
        if obj.name.startswith("UCX_") or ("_LOD" in obj.name and not obj.name.endswith("_LOD0")):
            continue
        for corner in obj.bound_box:
            point = obj.matrix_world @ Vector(corner)
            low = Vector(map(min, low, point))
            high = Vector(map(max, high, point))

    bpy.ops.export_scene.fbx(
        filepath=str(args.target.resolve()), use_selection=False, object_types={"ARMATURE", "MESH", "EMPTY"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
        add_leaf_bones=False, bake_anim=args.anim, bake_anim_use_all_actions=args.anim,
        bake_anim_use_nla_strips=False, mesh_smooth_type="FACE", path_mode="STRIP",
    )
    report = {
        "source": args.source.name, "target": args.target.name, "blender": bpy.app.version_string,
        "meshes": sorted(meshes, key=lambda m: m["name"]), "total_tris": sum(m["tris"] for m in meshes),
        "bounds_m_zup": {"min": [round(v, 4) for v in low], "max": [round(v, 4) for v in high],
                         "size": [round(v, 4) for v in high - low]} if meshes else None,
        "armatures": [{"name": o.name, "bones": len(o.data.bones)} for o in bpy.context.scene.objects if o.type == "ARMATURE"],
        "actions": [{"name": a.name, "frames": [round(f, 2) for f in a.frame_range]} for a in bpy.data.actions],
        "textures": sorted(textures),
    }
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    print("WN_REPORT " + json.dumps({k: report[k] for k in ("total_tris", "actions", "textures")}))


main()
