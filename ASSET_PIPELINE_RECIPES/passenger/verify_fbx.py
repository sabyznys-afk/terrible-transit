"""Re-import the passenger FBX in an empty Blender, measure skinning and motion, render walk/idle frames.

blender --background --factory-startup --python verify_fbx.py -- IN.fbx OUT.json FRAMES_DIR
Exits 1 if any check fails.
"""
import json
import sys
from pathlib import Path

import bpy
from mathutils import Vector

fbx, out, frames_dir = (Path(p).resolve() for p in sys.argv[sys.argv.index("--") + 1:][:3])
WALK_BONES = ["pelvis", "thigh_L", "shin_L", "foot_L", "foot_R", "hand_L", "hand_R", "head"]


def rounded(vector, digits=4):
    return [round(float(c), digits) for c in vector]


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(fbx))
scene = bpy.context.scene
armatures = [o for o in scene.objects if o.type == "ARMATURE"]
meshes = [o for o in scene.objects if o.type == "MESH"]
assert len(armatures) == 1 and meshes, "expected one armature and at least one mesh"
rig = armatures[0]


def evaluated_vertices():
    graph = bpy.context.evaluated_depsgraph_get()
    points = []
    for obj in meshes:
        evaluated = obj.evaluated_get(graph)
        mesh = evaluated.to_mesh()
        points += [evaluated.matrix_world @ v.co for v in mesh.vertices]
        evaluated.to_mesh_clear()
    return points


def bone_head(name):
    return rig.matrix_world @ rig.pose.bones[name].head


def use_action(action):
    rig.animation_data_create()
    rig.animation_data.action = action
    if action is not None and getattr(rig.animation_data, "action_suitable_slots", None):
        rig.animation_data.action_slot = rig.animation_data.action_suitable_slots[0]


skin = []
for obj in meshes:
    bone_groups = {g.index for g in obj.vertex_groups if g.name in rig.data.bones}
    sums = [sum(g.weight for g in v.groups if g.group in bone_groups) for v in obj.data.vertices]
    obj.data.calc_loop_triangles()
    skin.append({"mesh": obj.name, "verts": len(sums), "tris": len(obj.data.loop_triangles),
                 "unweighted_verts": sum(s < 1e-4 for s in sums), "min_weight_sum": round(min(sums), 4),
                 "armature_modifier": any(m.type == "ARMATURE" and m.object == rig for m in obj.modifiers),
                 "materials": [m.name for m in obj.data.materials]})

# rest pose: size and facing
actions = list(bpy.data.actions)
use_action(None)
rig.data.pose_position = "REST"
bpy.context.view_layer.update()
rest = evaluated_vertices()
low = [min(p[i] for p in rest) for i in range(3)]
high = [max(p[i] for p in rest) for i in range(3)]
toe = rig.matrix_world @ rig.data.bones["foot_L"].tail_local
ankle = rig.matrix_world @ rig.data.bones["foot_L"].head_local
rig.data.pose_position = "POSE"

# vertices that share a rest position (hard-edge splits) must stay together when posed
rig.data.pose_position = "REST"
bpy.context.view_layer.update()
twins = {}
for index, point in enumerate(evaluated_vertices()):
    twins.setdefault(tuple(round(c, 5) for c in point), []).append(index)
twins = [group for group in twins.values() if len(group) > 1]
rig.data.pose_position = "POSE"

clips = []
for action in actions:
    use_action(action)
    start, end = (int(round(f)) for f in action.frame_range)
    series, verts = {n: [] for n in WALK_BONES}, []
    for frame in range(start, end + 1):
        scene.frame_set(frame)
        for name in WALK_BONES:
            series[name].append(bone_head(name))
        verts.append(evaluated_vertices())
    count = end - start
    samples = [start, start + count // 4, start + count // 2]
    clips.append({
        "action": action.name, "frame_range": [start, end], "fps": scene.render.fps / scene.render.fps_base,
        "length_s": round(count / (scene.render.fps / scene.render.fps_base), 4),
        "samples": [{"frame": f, "foot_L": rounded(series["foot_L"][f - start]), "hand_R": rounded(series["hand_R"][f - start]),
                     "pelvis": rounded(series["pelvis"][f - start]),
                     "max_vertex_move_from_first_m": round(max((a - b).length for a, b in zip(verts[f - start], verts[0])), 4),
                     "verts_moved_over_1mm": sum((a - b).length > 0.001 for a, b in zip(verts[f - start], verts[0]))}
                    for f in samples],
        "bone_travel_m": {n: round(max((p - q).length for p in s for q in s), 4) for n, s in series.items()},
        "max_vertex_move_m": round(max((a - b).length for pose in verts for a, b in zip(pose, verts[0])), 4),
        "loop_seam_max_vertex_gap_m": round(max((a - b).length for a, b in zip(verts[-1], verts[0])), 5),
        "max_crack_m": round(max(((pose[i] - pose[g[0]]).length for pose in verts for g in twins for i in g[1:]), default=0.0), 5),
        "ground_z_range_m": rounded([min(min(p.z for p in pose) for pose in verts), max(min(p.z for p in pose) for pose in verts)]),
    })

by_kind = {k: [c for c in clips if k in c["action"].lower()] for k in ("idle", "walk")}
checks = {
    "all_vertices_weighted": all(s["unweighted_verts"] == 0 and s["armature_modifier"] for s in skin),
    "one_idle_and_one_walk": all(len(v) == 1 for v in by_kind.values()),
    "walk_feet_move_over_0.2m": all(c["bone_travel_m"]["foot_L"] > 0.2 and c["max_vertex_move_m"] > 0.2 for c in by_kind["walk"]),
    "idle_moves": all(0.003 < c["max_vertex_move_m"] < 0.15 for c in by_kind["idle"]),
    "loops_close_within_5mm": all(c["loop_seam_max_vertex_gap_m"] < 0.005 for c in clips),
    "no_cracks_over_1mm": all(c["max_crack_m"] < 0.001 for c in clips),
    "height_1.65_to_1.80m": 1.65 < high[2] - low[2] < 1.80,
    "feet_at_z0": abs(low[2]) < 0.005,
    "faces_minus_y": toe.y < ankle.y - 0.05,
}
report = {"fbx": fbx.name, "blender": bpy.app.version_string, "armature": rig.name, "armature_scale": rounded(rig.scale),
          "bone_count": len(rig.data.bones), "bones": {b.name: (b.parent.name if b.parent else None) for b in rig.data.bones},
          "skin": skin, "rest_bounds_m": {"min": rounded(low), "max": rounded(high)}, "clips": clips, "checks": checks}
out.write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
print("WN_CHECKS " + json.dumps(checks))

# frames for the contact sheets
frames_dir.mkdir(parents=True, exist_ok=True)
for material in bpy.data.materials:
    node = next((n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if material.node_tree else None
    if node:
        material.diffuse_color = node.inputs["Base Color"].default_value
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "MATERIAL"
scene.render.resolution_x, scene.render.resolution_y = 300, 480
scene.render.film_transparent = False
scene.world = bpy.data.worlds.new("bg")
scene.world.color = (0.6, 0.65, 0.7)
camera = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
camera.data.type = "ORTHO"
camera.data.ortho_scale = 1.95
scene.collection.objects.link(camera)
scene.camera = camera
bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, -0.002))
floor = bpy.data.materials.new("floor")
floor.diffuse_color = (0.25, 0.27, 0.3, 1)
bpy.context.object.data.materials.append(floor)
target = Vector((0, 0, 0.88))
views = {"side": Vector((6, 0, 0.5)), "front": Vector((1.8, -6, 0.8))}
for kind, found in by_kind.items():
    if not found:
        continue
    action = bpy.data.actions[found[0]["action"]]
    use_action(action)
    start, end = found[0]["frame_range"]
    for view, offset in views.items():
        camera.location = target + offset
        camera.rotation_euler = (-offset).to_track_quat("-Z", "Y").to_euler()
        for i in range(8):
            scene.frame_set(start + round(i * (end - start) / 8))
            scene.render.filepath = str(frames_dir / f"{kind}_{view}_{i}.png")
            bpy.ops.render.render(write_still=True)

sys.exit(0 if all(checks.values()) else 1)
