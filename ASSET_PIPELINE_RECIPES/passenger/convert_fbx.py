"""Run the shared glb_to_fbx.py, drop Blender's glTF bone-shape helper mesh, and export again.

blender --background --factory-startup --python convert_fbx.py -- IN.glb OUT.fbx --report R.json --anim

Blender 5.3's glTF importer adds an "Icosphere" mesh as the bone display shape, and the shared script
exports every mesh in the scene. Export options below are the same as in glb_to_fbx.py.
"""
import runpy
import sys
from pathlib import Path

import bpy

runpy.run_path(str(Path(__file__).resolve().parents[2] / "Tools" / "AssetPipeline" / "glb_to_fbx.py"))

target = Path(sys.argv[sys.argv.index("--") + 2]).resolve()
shapes = {b.custom_shape for o in bpy.data.objects if o.type == "ARMATURE" for b in o.pose.bones if b.custom_shape}
for obj in shapes:
    bpy.data.objects.remove(obj, do_unlink=True)
bpy.ops.export_scene.fbx(
    filepath=str(target), use_selection=False, object_types={"ARMATURE", "MESH", "EMPTY"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
    add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
    bake_anim_use_nla_strips=False, mesh_smooth_type="FACE", path_mode="STRIP",
)
print(f"WN_CLEANED removed {len(shapes)} helper mesh(es)")
