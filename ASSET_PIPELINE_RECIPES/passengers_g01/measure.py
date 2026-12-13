"""Measure floor contact of the exported clips on the exported bodies (what ships, not the build scene).

blender --background --factory-startup --python-exit-code 1 --python measure.py -- OUT.json ANIMS.fbx REF_HEIGHT DIR:name:height ...

Every frame of every clip is put on every body: bone rotations as keyed, the hips offset scaled by height / REF_HEIGHT.
That scaling is a MODEL of Unity's Humanoid retargeting (Unity is not run here).  "lowest" is the lowest vertex of the
shown meshes (body, hair_a, prop, glasses) above the floor plane z = 0, in metres; negative is through the floor.
A corrective shape is held at full weight through its whole clip (the game fades it in) and the game's seated hip height
is not applied, so the seated clips and the first and last frames of the shaped clips are not floor measurements.
"""
import json
import sys
from pathlib import Path

import bpy
import numpy as np

sys.dont_write_bytecode = True
args = sys.argv[sys.argv.index("--") + 1:]
OUT, ANIMS, REF = Path(args[0]), Path(args[1]), float(args[2])
PEOPLE = [a.rsplit(":", 2) for a in args[3:]]
SHAPES = {"sit_idle": "pose_sit", "sleep": "pose_sleep", "angry_idle": "pose_angry", "react_complain": "pose_complain",
          "react_cheer": "pose_cheer"}


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(Path(path).resolve()))
    return [o for o in bpy.data.objects if o not in before]


def base(name):
    return name.split(".")[0]


bpy.ops.wm.read_factory_settings(use_empty=True)
anim_objects = load(ANIMS)
source = next(o for o in anim_objects if o.type == "ARMATURE")
for o in anim_objects:
    if o.type == "MESH":
        bpy.data.objects.remove(o, do_unlink=True)
actions = {a.name.split("|")[-1]: a for a in bpy.data.actions}

# sample every clip once: {clip: [ {bone: matrix_basis} per frame ]}
scene = bpy.context.scene
poses = {}
for clip, action in sorted(actions.items()):
    source.animation_data.action = action
    if action.slots:
        source.animation_data.action_slot = next(s for s in action.slots if s.target_id_type == "OBJECT")
    first, last = (int(round(v)) for v in action.frame_range)
    frames = []
    for frame in range(first, last + 1):
        scene.frame_set(frame)
        frames.append({b.name: b.matrix_basis.copy() for b in source.pose.bones})
    poses[clip] = frames

result = {}
for folder, name, height in PEOPLE:
    made = load(Path(folder) / f"{name}.fbx")
    arm = next(o for o in made if o.type == "ARMATURE")
    arm.animation_data_clear()
    meshes = [o for o in made if o.type == "MESH" and base(o.name) in ("body", "hair_a", "prop", "glasses")]
    for o in made:
        if o.type == "MESH" and o not in meshes:
            bpy.data.objects.remove(o, do_unlink=True)
    scale = float(height) / REF
    clips = {}
    for clip, frames in poses.items():
        lows = []
        for o in meshes:
            if o.data.shape_keys:
                for block in o.data.shape_keys.key_blocks:
                    block.value = 1.0 if block.name == SHAPES.get(clip) else 0.0
        for frame in frames:
            for bone in arm.pose.bones:
                m = frame[bone.name].copy()
                m.translation *= scale
                bone.matrix_basis = m
            bpy.context.view_layer.update()
            depsgraph = bpy.context.evaluated_depsgraph_get()
            low = {}
            for o in meshes:
                ev = o.evaluated_get(depsgraph)
                mesh = ev.to_mesh()
                co = np.empty(len(mesh.vertices) * 3, dtype=np.float64)
                mesh.vertices.foreach_get("co", co)
                co = co.reshape(-1, 3)
                matrix = np.array(ev.matrix_world)
                low[base(o.name)] = float((co @ matrix[2, :3]).min() + matrix[2, 3])
                ev.to_mesh_clear()
            lows.append(low)
        everything = [min(v.values()) for v in lows]
        entry = {"lowest_min": round(min(everything), 4), "lowest_max": round(max(everything), 4), "lowest_last_frame": round(everything[-1], 4),
                 "body_min": round(min(v["body"] for v in lows), 4), "body_max": round(max(v["body"] for v in lows), 4)}
        if any("prop" in v for v in lows):
            entry["prop_min"] = round(min(v["prop"] for v in lows if "prop" in v), 4)
        clips[clip] = entry
    result[name] = clips
    for o in list(made):
        try:
            bpy.data.objects.remove(o, do_unlink=True)
        except ReferenceError:
            pass

OUT.write_text(json.dumps(result, indent=1) + "\n", encoding="utf-8")
for name, clips in result.items():
    print("FLOOR", name, "walk", clips["walk"]["body_min"], clips["walk"]["body_max"], "fall", clips["fall"]["lowest_min"],
          "get_up", clips["get_up"]["lowest_min"])
