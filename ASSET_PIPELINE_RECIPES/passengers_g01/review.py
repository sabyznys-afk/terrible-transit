"""Review renders of the exported characters (FBX files and palettes as Unity gets them).

blender --background --factory-startup --python-exit-code 1 --python review.py -- KIND FBX_DIR ANIMS.fbx OUT_DIR [SET ...]
KIND: passengers | crew.   SET: front quarter back side faces sit sleep walk fall far close   (default: all)
Poses come from the exported clips; corrective shapes are switched as PassengerFigure does and seated hips are put at
0.575 m as it does.  Unity's Humanoid retargeting is not run here (hips offsets are scaled by body height, a model).
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "benchmarks" / "common"))
import toybox  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]
KIND, FOLDER, ANIMS, OUT = args[0], Path(args[1]).resolve(), Path(args[2]).resolve(), Path(args[3]).resolve()
SETS = args[4:] or ["front", "quarter", "back", "side", "faces", "sit", "sleep", "walk", "fall", "close", "far"]
NAMES = {"passengers": ["carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron", "tina", "ian", "sid"],
         "crew": ["crew_driver", "crew_navigator", "crew_conductor", "crew_door", "crew_mechanic", "crew_roof",
                  "crew_entertainer", "crew_supervisor"]}[KIND]
PREFIX = "passenger_palette_" if KIND == "passengers" else "crew_palette_"
SHAPES = {"sit_idle": "pose_sit", "sleep": "pose_sleep", "angry_idle": "pose_angry", "react_complain": "pose_complain",
          "react_cheer": "pose_cheer"}
FACES = ("calm", "angry", "asleep", "delighted", "scared")
REF = 1.76
OUT.mkdir(parents=True, exist_ok=True)


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return [o for o in bpy.data.objects if o not in before]


def base(name):
    return name.split(".")[0]


bpy.ops.wm.read_factory_settings(use_empty=True)
stuff = load(ANIMS)
source = next(o for o in stuff if o.type == "ARMATURE")
for o in stuff:
    if o.type == "MESH":
        bpy.data.objects.remove(o, do_unlink=True)
ACTIONS = {a.name.split("|")[-1]: a for a in bpy.data.actions}


def sample(clip, at):
    """Bone matrices of the clip at fraction `at` of its length."""
    action = ACTIONS[clip]
    source.animation_data.action = action
    if action.slots:
        source.animation_data.action_slot = next(s for s in action.slots if s.target_id_type == "OBJECT")
    first, last = action.frame_range
    bpy.context.scene.frame_set(int(round(first + (last - first) * at)))
    return {b.name: b.matrix_basis.copy() for b in source.pose.bones}


materials = {}


def palette(name):
    if name not in materials:
        mat = bpy.data.materials.new("review_" + name)
        mat.use_nodes = True
        mat.use_backface_culling = True
        nodes = mat.node_tree.nodes
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        tex = nodes.new("ShaderNodeTexImage")
        tex.image, tex.interpolation = bpy.data.images.load(str(FOLDER / f"{PREFIX}{name}.png")), "Closest"
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.8
        materials[name] = mat
    return materials[name]


class Person:
    def __init__(self, name):
        made = load(FOLDER / f"{name}.fbx")
        self.name = name
        self.arm = next(o for o in made if o.type == "ARMATURE")
        self.arm.animation_data_clear()
        self.parts = {base(o.name): o for o in made if o.type == "MESH"}
        self.home = self.arm.matrix_world.copy()
        top = max((o.matrix_world @ Vector(c)).z for o in [self.parts["body"]] for c in o.bound_box)
        self.h = top
        self.lift = 0.0
        self.pose("idle", 0.0)
        self.dress()

    def dress(self, face="calm", hair="a", colours=None, level=0):
        mat = palette(colours or ("upset" if face == "angry" else "a"))
        suffix = f"_LOD{level}" if level else ""
        wanted = {"body" + suffix, "prop" + suffix, "glasses" + suffix, f"hair_{hair}{suffix}"}
        if level < 2 and face:
            wanted.add("face_" + face if "face_" + face in self.parts else "face_calm")
        for name, o in self.parts.items():
            o.hide_render = name not in wanted
            o.visible_shadow = not name.startswith(("face_", "glasses"))
            o.data.materials.clear()
            o.data.materials.append(mat)
        return self

    def pose(self, clip="idle", at=0.0):
        frame = sample(clip, at)
        scale = self.h / REF
        for bone in self.arm.pose.bones:
            m = frame[bone.name].copy()
            m.translation *= scale
            bone.matrix_basis = m
        shaped = False
        for o in self.parts.values():
            if o.data.shape_keys:
                for block in o.data.shape_keys.key_blocks:
                    block.value = 1.0 if block.name == SHAPES.get(clip) else 0.0
                    shaped = shaped or block.name == "pose_sit"
        self.lift = 0.0
        if shaped and clip in ("sit_idle", "sleep"):
            self.arm.matrix_world = self.home
            bpy.context.view_layer.update()
            hips = self.arm.matrix_world @ self.arm.pose.bones["Hips"].head
            self.lift = 0.575 - hips.z
        self.arm.matrix_world = Matrix.Translation((0, 0, self.lift)) @ self.home
        return self

    def place(self, x=0.0, y=0.0, z=0.0, yaw=0.0):
        self.arm.matrix_world = Matrix.Translation((x, y, z + self.lift)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ self.home
        return self


people = [Person(n) for n in NAMES]
toybox.studio()
scene = bpy.context.scene
bpy.data.lights["sun"].angle = math.radians(14)
fill = bpy.data.lights.new("fill", "SUN")
fill.energy, fill.color, fill.use_shadow = 0.9, (1.0, 0.90, 0.80), False
lamp = bpy.data.objects.new("fill", fill)
lamp.rotation_euler = (math.radians(75), 0, math.radians(-50))
scene.collection.objects.link(lamp)
ground = bpy.data.objects["ground"]
ground.data.materials[0].node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.45, 0.44, 0.41, 1)


def seat_prop(x, y):
    """A plain bus seat at the figure's place: cushion top 0.45 m, backrest behind (a review stand-in)."""
    made = []
    for size, centre in (((0.44, 0.42, 0.08), (x, y + 0.06, 0.41)), ((0.44, 0.08, 0.55), (x, y + 0.30, 0.74))):
        mesh = bpy.data.meshes.new("seat")
        sx, sy, sz = (s / 2 for s in size)
        verts = [(centre[0] + i * sx, centre[1] + j * sy, centre[2] + k * sz) for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)]
        faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        mesh.from_pydata(verts, [], faces)
        mat = bpy.data.materials.new("seatmat")
        mat.use_nodes = True
        mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.02, 0.17, 0.20, 1)
        mesh.materials.append(mat)
        o = bpy.data.objects.new("seat", mesh)
        scene.collection.objects.link(o)
        made.append(o)
    return made


def shot(stem, position, target, lens, size):
    data = bpy.data.cameras.new("cam")
    data.lens = lens
    cam = bpy.data.objects.new("cam", data)
    cam.location = Vector(position)
    cam.rotation_euler = (Vector(target) - Vector(position)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = str(OUT / f"{stem}.png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)


def lineup(stem, clip="idle", at=0.0, yaw=0.0, face="calm", hair="a", level=0, seats=False, colours=None, rows=2):
    """Two rows of four, each person turned `yaw` degrees."""
    extra = []
    for i, p in enumerate(people):
        x, z = (i % 4 - 1.5) * 1.15, (0 if rows == 1 else (1 - i // 4) * 2.25)
        p.pose(clip, at).dress(face=face, hair=hair, level=level, colours=colours)
        p.place(x, 0, z, yaw)
        if seats:
            for o in seat_prop(x, 0):
                o.location.z = z
                extra.append(o)
    # the upper row stands on a thin floor of its own
    mesh = bpy.data.meshes.new("shelf")
    mesh.from_pydata([(-2.4, -0.35, 2.245), (2.4, -0.35, 2.245), (2.4, 0.45, 2.245), (-2.4, 0.45, 2.245)], [], [(0, 1, 2, 3)])
    mesh.materials.append(ground.data.materials[0])
    shelf = bpy.data.objects.new("shelf", mesh)
    scene.collection.objects.link(shelf)
    extra.append(shelf)
    shot(stem, (0, -13.0, 3.3), (0, 0, 2.05), 95, (1600, 1500))
    for o in extra:
        bpy.data.objects.remove(o, do_unlink=True)


def alone(index):
    for i, p in enumerate(people):
        for o in p.parts.values():
            o.hide_render = True
        if i != index:
            p.arm.matrix_world = Matrix.Translation((0, 50 + i, 0)) @ p.home
    return people[index]


def faces():
    for face in FACES:
        for i, p in enumerate(people):
            x, row = (i % 4 - 1.5) * 0.62, i // 4
            p.pose("idle", 0.0).dress(face=face)
            head = p.arm.matrix_world @ p.arm.pose.bones["Head"].head
            # the lower row stands in front, so its heads cover the upper row's legs and not the other way round
            p.place(x - head.x, -head.y - 0.9 * row, (1.62 if row == 0 else 0.90) - head.z, 0)
            for o in p.parts.values():
                if base(o.name) == "prop":
                    o.hide_render = True
        shot(f"faces_{face}", (0.0, -9.0, 1.38), (0, 0, 1.38), 130, (1600, 1000))


for name in SETS:
    if name == "front":
        lineup("front", yaw=0)
    elif name == "quarter":
        lineup("quarter", yaw=-35)
    elif name == "back":
        lineup("back", yaw=180)
    elif name == "side":
        lineup("side", yaw=-90)
    elif name == "sit":
        lineup("sit_quarter", clip="sit_idle", yaw=-40, seats=True)
        lineup("sit_side", clip="sit_idle", yaw=-90, seats=True)
    elif name == "sleep":
        lineup("sleep_quarter", clip="sleep", at=0.5, yaw=-40, seats=True, face="asleep")
    elif name == "walk":
        lineup("walk_side", clip="walk", at=0.25, yaw=-90, hair="b")
    elif name == "fall":
        lineup("fall", clip="fall", at=1.0, yaw=-70, face="scared")
        lineup("poses_complain", clip="react_complain", at=0.2, yaw=-25, face="angry")
        lineup("poses_cheer", clip="react_cheer", at=0.22, yaw=-25, face="delighted")
    elif name == "far":
        lineup("lod1", yaw=-35, level=1)
        lineup("lod2", yaw=-35, level=2)
        lineup("variant_b", yaw=-35, hair="b", colours="b")
    elif name == "faces":
        faces()
    elif name == "close":
        for i, p in enumerate(people):
            alone(i)
            p.pose("idle", 0.0).dress()
            p.place(0, 0, 0, 0)
            for yaw in (35, 180):
                p.place(0, 0, 0, -yaw)
                shot(f"close_{p.name}_{yaw}", (0, -4.4, 1.35), (0, 0, p.h * 0.52), 85, (700, 1000))
