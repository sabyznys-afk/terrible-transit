"""Review renders of the exported passengers (what ships, not the build scene).

blender --background --factory-startup --python-exit-code 1 --python render.py -- [SET ...]
SET: turn faces poses seats silhouettes game  (default: all).  Poses are make.py's keyframes put on the imported skeleton; Unity's
Humanoid retargeting is not run here.  Cameras are assumptions modelled on reference/*.cs, and backfaces are culled as in Unity.
What the game code still has to do for Gertrude is imitated here: corrective shapes switched by pose, hips lifted to
gertrude.SEAT_HIPS when seated, no shadows from faces and glasses.
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.dont_write_bytecode = True
sys.path[:0] = [str(HERE), str(HERE.parent / "benchmarks" / "common")]
import gertrude  # noqa: E402
import make  # noqa: E402
import toybox  # noqa: E402

PASSENGERS = ROOT / "Game/Assets/Art/WN/Passengers"
BUS = ROOT / "Game/Assets/Art/WN/CityBus14/TT_CityBus14.fbx"
OUT = ROOT / "Reports/asset_pipeline/passengers_g01/renders"
FACES = ("calm", "angry", "asleep", "delighted", "scared")
SHAPES = {"sit_idle": "pose_sit", "sleep": "pose_sleep", "angry_idle": "pose_angry", "react_complain": "pose_complain", "react_cheer": "pose_cheer"}
STOP = ROOT / "Game/Assets/Art/WN/Benchmarks/BM_BusStop/BM_BusStop.fbx"
measured = {}


def empty_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def palette(name):
    mat = bpy.data.materials.get("review_" + name)
    if mat:
        return mat
    mat = bpy.data.materials.new("review_" + name)
    mat.use_nodes = True
    mat.use_backface_culling = True
    nodes = mat.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    tex = nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = bpy.data.images.load(str(PASSENGERS / f"passenger_palette_{name}.png")), "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.8          # URP Lit, smoothness 0.2
    return mat


class Person:
    def __init__(self, name):
        before = set(bpy.data.objects)
        actions = set(bpy.data.actions)
        bpy.ops.import_scene.fbx(filepath=str(PASSENGERS / f"{name}.fbx"))
        new = [o for o in bpy.data.objects if o not in before]
        for action in set(bpy.data.actions) - actions:
            bpy.data.actions.remove(action)
        self.name = name
        self.arm = next(o for o in new if o.type == "ARMATURE")
        self.arm.animation_data_clear()
        self.parts = {o.name.split(".")[0]: o for o in new if o.type == "MESH"}
        self.h = make.ARCHETYPES[name]["h"]
        self.home = self.arm.matrix_world.copy()
        self.lift = 0.0
        self.shaped = True          # False: show what she looks like without the game code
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

    def pose(self, clip="idle", key=0):
        frame, arguments = make.clips(self.h)[clip][1][key]
        rotations, hips = make.pose(**arguments)
        world = self.home.to_quaternion()
        for bone in self.arm.pose.bones:
            rest = world @ bone.bone.matrix_local.to_quaternion()
            bone.rotation_mode = "QUATERNION"
            bone.rotation_quaternion = rest.inverted() @ rotations.get(bone.name, Quaternion()) @ rest
        root = self.arm.pose.bones["Hips"]
        rest = world @ root.bone.matrix_local.to_quaternion()
        scale = self.home.to_scale()[0]
        root.location = (rest.inverted() @ hips) / scale
        wanted = SHAPES.get(clip) if self.shaped else None
        for o in self.parts.values():
            if o.data.shape_keys:
                for block in o.data.shape_keys.key_blocks:
                    block.value = 1.0 if block.name == wanted else 0.0
        seated = wanted in ("pose_sit", "pose_sleep") and self.name == "gertrude"
        self.lift = gertrude.SEAT_HIPS - (0.445 * self.h + hips.z) if seated else 0.0
        self.arm.matrix_world = Matrix.Translation((0, 0, self.lift)) @ self.home
        return self

    def place(self, x=0.0, y=0.0, z=0.0, yaw=0.0):
        self.arm.matrix_world = Matrix.Translation((x, y, z + self.lift)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ self.home
        return self

    def evaluated(self):
        """World positions of the visible vertices, posed."""
        bpy.context.view_layer.update()
        depsgraph = bpy.context.evaluated_depsgraph_get()
        out = {}
        for name, o in self.parts.items():
            if o.hide_render:
                continue
            ev = o.evaluated_get(depsgraph)
            me = ev.to_mesh()
            out[name] = [ev.matrix_world @ v.co for v in me.vertices]
            ev.to_mesh_clear()
        return out


def studio():
    toybox.studio()
    scene = bpy.context.scene
    bpy.data.lights["sun"].angle = math.radians(12)      # soft shadows (style bible 6); the hard 2 degree sun streaks small faces
    if hasattr(scene, "eevee"):
        scene.eevee.taa_render_samples = 64
    fill = bpy.data.lights.new("fill", "SUN")            # warm bounce so shadowed faces never go near black (style bible 6)
    fill.energy, fill.color, fill.use_shadow = 0.9, (1.0, 0.90, 0.80), False
    lamp = bpy.data.objects.new("fill", fill)
    lamp.rotation_euler = (math.radians(75), 0, math.radians(-50))
    scene.collection.objects.link(lamp)


def shot(path, position, target, lens=60, size=(900, 1200), ortho=None, vfov=None):
    scene = bpy.context.scene
    data = bpy.data.cameras.new("cam")
    data.lens = lens
    if vfov:
        data.sensor_fit, data.angle_y = "VERTICAL", math.radians(vfov)
    if ortho:
        data.type, data.ortho_scale = "ORTHO", ortho
    cam = bpy.data.objects.new("cam", data)
    cam.location = Vector(position)
    cam.rotation_euler = (Vector(target) - Vector(position)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)


def far():
    """LOD1 against LOD2 at the size they have where the levels switch (about 30 m, 46 px in a 1000 px high view)."""
    empty_scene()
    g = Person("gertrude").pose("idle")
    studio()
    for level in (1, 2):
        for hair in "ab":
            g.dress(level=level, hair=hair)
            a = math.radians(25)
            shot(OUT / f"far_lod{level}_{hair}.png", (math.sin(a) * 30, -math.cos(a) * 30, 3.0), (0, 0, 0.8), size=(60, 60), ortho=2.1)


def turn():
    empty_scene()
    g = Person("gertrude").pose("idle")
    studio()
    target = (0, -0.06, 0.82)

    def around(yaw, stem, distance=4.6, height=1.15):
        a = math.radians(yaw)
        shot(OUT / f"{stem}.png", (math.sin(a) * distance, -math.cos(a) * distance, height), target, lens=85, size=(900, 1200))

    around(0, "gertrude_front")
    around(90, "gertrude_side")
    around(35, "gertrude_three_quarter")
    around(-35, "gertrude_three_quarter_right")
    around(180, "gertrude_back")
    g.dress(hair="b", colours="b")
    around(35, "gertrude_variant_b_three_quarter")
    around(0, "gertrude_variant_b_front")
    g.dress(colours="upset", face="angry")
    around(25, "gertrude_upset")
    for level in (1, 2):
        g.dress(level=level)
        around(35, f"gertrude_lod{level}")


def faces():
    empty_scene()
    g = Person("gertrude").pose("idle")
    studio()
    head = Vector((0, -0.11, 1.39))
    bpy.data.lights["sun"].angle = math.radians(30)      # close-ups only: soften the shadows of the glasses
    for face in FACES:
        g.dress(face=face)
        shot(OUT / f"face_{face}.png", head + Vector((0.33, -1.55, 0.05)), head, lens=110, size=(700, 760))
    g.dress(face="calm", hair="b", colours="b")
    shot(OUT / "face_calm_hat.png", head + Vector((0.33, -1.55, 0.12)), head + Vector((0, 0, 0.03)), lens=100, size=(700, 760))


def mesh_data(obj, keep=None):
    """World vertices and polygons of an object as it is posed now."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(depsgraph)
    me = ev.to_mesh()
    verts = [ev.matrix_world @ v.co for v in me.vertices]
    faces = [list(p.vertices) for p in me.polygons if keep is None or keep([verts[i] for i in p.vertices])]
    ev.to_mesh_clear()
    return verts, faces


def bus_seat():
    """The real passenger seat of the bus (seat 9, at the right-hand wall), its neighbour, the wall and the floor."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(BUS))
    new = [o for o in bpy.data.objects if o not in before]
    keep = {"seat_p_9": None, "seat_p_10": None, "interior_lining": None, "glass_side_left": None, "floor": None}
    found = {o.name.split(".")[0]: o for o in new if o.name.split(".")[0] in keep}
    for o in new:
        if o not in found.values():
            bpy.data.objects.remove(o, do_unlink=True)
    return found


def bus_materials(objects):
    image = bpy.data.images.load(str(BUS.parent / "TT_CityBus14_textures/TT_CityBus14_tt_palette.png"))
    made = {}
    for o in objects:
        for slot in o.material_slots:
            key = slot.material.name if slot.material else "tt_palette"
            if key not in made:
                mat = bpy.data.materials.new("bus_" + key)
                mat.use_nodes = True
                nodes = mat.node_tree.nodes
                bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
                tex = nodes.new("ShaderNodeTexImage")
                tex.image, tex.interpolation = image, "Closest"
                mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
                bsdf.inputs["Roughness"].default_value = 0.7
                if "glass" in key:
                    bsdf.inputs["Alpha"].default_value = 0.3
                    mat.surface_render_method = "BLENDED"
                made[key] = mat
            slot.material = made[key]


SEAT_AT = Vector((0.96, 2.8, 0.38))       # the anchor of seat 9, as the bus model places it
BENCH_AT = Vector((1.70, 0.71, 0.0))      # where the review puts her on the stop bench (the game has no bench anchor yet)


def bench():
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(STOP))
    new = [o for o in bpy.data.objects if o not in before]
    found = next(o for o in new if o.name.split(".")[0] == "BM_BusStop_Bench")
    for o in new:
        if o is not found:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()
    return found


def in_bench(points):
    return all(0.55 < p.x < 2.9 and 0.40 < p.y < 0.98 and p.z < 1.0 for p in points) and max(p.z for p in points) > 0.02


def touching(person, targets):
    """Per visible part of the person: pairs of crossing triangles with each target."""
    bpy.context.view_layer.update()
    trees = {name: BVHTree.FromPolygons(*data) for name, data in targets.items()}
    out = {}
    for name, o in person.parts.items():
        if o.hide_render:
            continue
        tree = BVHTree.FromPolygons(*mesh_data(o))
        for target, other in trees.items():
            count = len(tree.overlap(other))
            if count:
                out[f"{name} x {target}"] = count
    return out


def seats():
    empty_scene()
    g = Person("gertrude")
    studio()
    found = bus_seat()
    stop = bench()
    bpy.context.view_layer.update()
    bus_materials(found.values())
    mat = bpy.data.materials.new("stop")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    tex = nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = bpy.data.images.load(str(STOP.parent / "tt_toybox_palette.png")), "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], next(n for n in nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"])
    for slot in stop.material_slots:
        slot.material = mat
    targets = {"bus": {"seat": mesh_data(found["seat_p_9"]), "floor": mesh_data(found["floor"])},
               "bench": {"bench": mesh_data(stop, in_bench)}}
    beside = {"neighbour_seat": mesh_data(found["seat_p_10"]), "wall_lining": mesh_data(found["interior_lining"]), "window_glass": mesh_data(found["glass_side_left"])}
    result = {}
    for where, at in (("bus", SEAT_AT), ("bench", BENCH_AT)):
        for clip in ("sit_idle", "sleep"):
            for key in range(len(make.clips(g.h)[clip][1])):
                for level, hair in ((0, "a"), (0, "b"), (1, "a"), (2, "a")):
                    g.dress(face="asleep" if clip == "sleep" else "calm", hair=hair, level=level).pose(clip, key).place(*at)
                    name = f"{where} {clip} key{key} LOD{level}_{hair}"
                    result[name] = {"crossing": touching(g, targets[where])}
                    if level == 0:
                        points = [p for part in g.evaluated().values() for p in part]
                        lowest = [p - at for p in points]
                        over = [p.z for p in lowest if abs(p.x) < 0.19 and -0.18 < p.y < 0.13 and p.z > 0.2]
                        result[name]["lowest_over_the_seat_m_above_floor"] = round(min(over), 3) if over else None
                        if where == "bus":
                            result[name]["beside"] = touching(g, beside)
                            result[name]["furthest_to_the_wall_m_from_anchor"] = round(max(p.x for p in lowest), 3)
    g.shaped = False              # for comparison: the same pose without the corrective shape and the lift
    g.dress().pose("sit_idle", 0).place(*SEAT_AT)
    result["without_game_code bus sit_idle"] = {"crossing": touching(g, targets["bus"])}
    g.shaped = True
    measured["seat_intersections"] = result

    def views(stem, at, shown, hidden):
        for o in hidden:
            o.hide_render = True
        for o in shown:
            o.hide_render = False
        eye = at + Vector((0, -0.12, 0.74))
        for view, yaw, height in (("side", 90, 0.20), ("front34", 35, 0.55)):
            a = math.radians(yaw)
            shot(OUT / f"{stem}_{view}.png", eye + Vector((math.sin(a) * 4.2, -math.cos(a) * 4.2, height)), eye, lens=95, size=(900, 1000))

    # pictures: the wall side of the bus is left out so that the camera can see her
    bus_shown = [found["seat_p_9"], found["floor"]]
    everything = list(found.values()) + [stop]
    for clip, key, face in (("sit_idle", 0, "calm"), ("sleep", 1, "asleep")):
        g.dress(face=face).pose(clip, key).place(*SEAT_AT)
        views(f"seat_bus_{clip}", SEAT_AT, bus_shown, [o for o in everything if o not in bus_shown])
        g.dress(face=face).pose(clip, key).place(*BENCH_AT)
        views(f"seat_bench_{clip}", BENCH_AT, [stop], list(found.values()))


def poses():
    empty_scene()
    g = Person("gertrude")
    studio()
    found = bus_seat()
    bus_materials(found.values())
    for name, o in found.items():
        o.location -= SEAT_AT                   # the seat stands at the origin, as she does
        o.hide_render = name != "seat_p_9"
    for stem, clip, key, face, lurk in (("pose_walk", "walk", 2, "calm", False), ("pose_walk_back", "walk", 6, "calm", False), ("pose_sit", "sit_idle", 0, "calm", True),
                                       ("pose_sleep", "sleep", 1, "asleep", True), ("pose_fall", "fall", 2, "scared", False), ("pose_fallen", "fall", 3, "scared", False),
                                       ("pose_complain", "react_complain", 1, "angry", False), ("pose_cheer", "react_cheer", 1, "delighted", False),
                                       ("pose_rail", "idle_hold_rail", 0, "calm", False), ("pose_get_up", "get_up", 1, "scared", False),
                                       ("pose_angry", "angry_idle", 0, "angry", False)):
        g.dress(face=face, colours="a").pose(clip, key)
        found["seat_p_9"].hide_render = not lurk
        points = g.evaluated()
        measured.setdefault("lowest_point_m", {})[stem] = {k: round(min(p.z for p in v), 3) for k, v in points.items()}
        a = math.radians(55)
        shot(OUT / f"{stem}.png", (math.sin(a) * 4.6, -math.cos(a) * 4.6, 1.5), (0, 0.05, 0.75), lens=70, size=(900, 900))
    # looking up into the skirt of the fallen figure, from the side of her feet
    found["seat_p_9"].hide_render = True
    g.dress(face="scared").pose("fall", 3)
    shot(OUT / "pose_fallen_from_feet.png", (0.9, -3.0, 1.0), (0, 0.15, 0.25), lens=80, size=(900, 900))
    # feet and stick against the floor in every key of the looping standing clips
    feet, stick = {}, {}
    g.dress()
    for clip in ("idle", "walk", "idle_hold_rail", "angry_idle"):
        for key in range(len(make.clips(g.h)[clip][1])):
            g.pose(clip, key)
            seen = g.evaluated()
            feet.setdefault(clip, []).append(round(min(p.z for p in seen["body"]), 3))
            stick.setdefault(clip, []).append(round(min(p.z for p in seen["prop"]), 3))
    measured["lowest_body_point_per_key_m"] = feet
    measured["lowest_stick_point_per_key_m"] = stick


def silhouettes():
    empty_scene()
    people = []
    x = 0.0
    for name in make.ARCHETYPES:
        p = Person(name).pose("idle")
        p.dress()
        people.append(p)
    black = bpy.data.materials.new("black")
    black.use_nodes = True
    nodes = black.node_tree.nodes
    emission = nodes.new("ShaderNodeEmission")
    emission.inputs["Color"].default_value = (0, 0, 0, 1)
    out = next(n for n in nodes if n.type == "OUTPUT_MATERIAL")
    black.node_tree.links.new(emission.outputs["Emission"], out.inputs["Surface"])
    for p in people:
        for o in p.parts.values():
            o.data.materials[0] = black
    scene = bpy.context.scene
    for wanted in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            scene.render.engine = wanted
            break
        except TypeError:
            continue
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("white")
    world.use_nodes = True
    background = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs["Color"].default_value = (1, 1, 1, 1)
    background.inputs["Strength"].default_value = 1.2
    scene.world = world
    per_metre = 100 / 1.93                      # the tallest archetype (zed) is 100 px
    step = 1.15
    width = step * len(people)
    size = (round(width * per_metre), 120)
    for stem, yaw in (("silhouettes_front_100px", 0), ("silhouettes_three_quarter_100px", 35), ("silhouettes_side_100px", 90)):
        for i, p in enumerate(people):
            p.place(x=-width / 2 + step * (i + 0.5), yaw=-yaw)
        shot(OUT / f"{stem}.png", (0, -20, 1.07), (0, 0, 1.07), size=size, ortho=width)


def game():
    empty_scene()
    bpy.ops.import_scene.fbx(filepath=str(BUS))
    hidden = ("body_upper", "body_window_band", "interior_lining", "glass_", "roof", "ceiling_lights", "destination_sign", "mirror_")
    bus_mats = {}
    image = bpy.data.images.load(str(BUS.parent / "TT_CityBus14_textures/TT_CityBus14_tt_palette.png"))
    for o in list(bpy.context.scene.objects):
        if o.type != "MESH" or o.name.startswith("UCX") or "_LOD" in o.name or o.name.startswith(hidden):
            o.hide_render = True
            continue
        for slot in o.material_slots:
            key = slot.material.name if slot.material else "tt_palette"
            if key not in bus_mats:
                mat = bpy.data.materials.new("bus_" + key)
                mat.use_nodes = True
                nodes = mat.node_tree.nodes
                bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
                tex = nodes.new("ShaderNodeTexImage")
                tex.image, tex.interpolation = image, "Closest"
                mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
                bsdf.inputs["Roughness"].default_value = 0.7
                if "glass" in key:
                    bsdf.inputs["Alpha"].default_value = 0.3
                    mat.surface_render_method = "BLENDED"
                bus_mats[key] = mat
            slot.material = bus_mats[key]
    floor = 0.38
    g = Person("gertrude")
    others = [Person("carl").pose("idle_hold_rail").place(-0.30, -0.9, floor), Person("karen").pose("angry_idle").place(-0.15, -2.4, floor, yaw=200),
              Person("stan").pose("sit_idle").place(-0.955, 4.34, floor), Person("sally").pose("sleep").place(0.96, 4.34, floor),
              Person("zed").pose("idle").place(-0.25, 5.6, floor, yaw=15), Person("brad").pose("walk", 2).place(-0.2, -4.2, floor, yaw=180)]
    for p in others:
        p.dress()
    seated = Person("gertrude").pose("sit_idle").place(*SEAT_AT)
    seated.dress(hair="b", colours="b")
    studio()
    ground = next(o for o in bpy.data.objects if o.name.startswith("ground"))
    ground.location.z = -0.02
    matte = next(n for n in ground.data.materials[0].node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    matte.inputs["Base Color"].default_value = (0.09, 0.10, 0.11, 1)          # asphalt
    matte.inputs["Roughness"].default_value = 1.0
    matte.inputs["Specular IOR Level"].default_value = 0.0
    # the demo's chase camera (BusComparisonPlayModeTests: (0, 7, -15) looking at (0, 1.5, 6), 60 degrees); she has turned to the back
    g.pose("idle").place(-0.22, 3.0, floor, yaw=165).dress()
    shot(OUT / "game_chase_camera.png", (0, 15, 7), (0, -6, 1.5), size=(1600, 1000), vfov=60)
    crop_of_chase(g)
    # a crew member standing a few steps away in the aisle
    g.place(-0.22, 2.0, floor, yaw=12)
    shot(OUT / "game_crew_eye_3m.png", (-0.05, -0.55, 1.98), (-0.05, 2.0, 1.05), size=(1600, 900), vfov=55)
    g.pose("angry_idle").dress(face="angry")
    for p in (others[0], others[1], others[5]):
        for o in p.parts.values():
            o.hide_render = True
    shot(OUT / "game_crew_eye_5m_upset.png", (-0.20, -3.0, 1.98), (-0.20, 2.0, 1.0), size=(1600, 900), vfov=45)


def crop_of_chase(person):
    """The part of the chase view around her, enlarged without smoothing: these are the pixels a player gets."""
    from bpy_extras.object_utils import world_to_camera_view
    scene = bpy.context.scene
    data = bpy.data.cameras.new("probe")
    data.sensor_fit, data.angle_y = "VERTICAL", math.radians(60)
    cam = bpy.data.objects.new("probe", data)
    cam.location = Vector((0, 15, 7))
    cam.rotation_euler = (Vector((0, -6, 1.5)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam)
    scene.render.resolution_x, scene.render.resolution_y = 1600, 1000
    points = [p for part in person.evaluated().values() for p in part]
    seen = [world_to_camera_view(scene, cam, p) for p in points]
    xs, ys = [p.x * 1600 for p in seen], [p.y * 1000 for p in seen]          # y counted from the bottom, like image pixels
    measured["chase_view_height_px_at_1600x1000"] = round(max(ys) - min(ys))
    bpy.data.objects.remove(cam, do_unlink=True)
    image = bpy.data.images.load(str(OUT / "game_chase_camera.png"), check_existing=False)
    w, h, zoom = 200, 160, 5
    x0, y0 = int((min(xs) + max(xs)) / 2 - w / 2), int((min(ys) + max(ys)) / 2 - h / 2)
    source = list(image.pixels)
    big = []
    for y in range(h):
        row = []
        for x in range(w):
            i = ((y0 + y) * 1600 + x0 + x) * 4
            row += source[i:i + 4] * zoom
        big += row * zoom
    out = bpy.data.images.new("crop", w * zoom, h * zoom, alpha=True)
    out.pixels = big
    out.filepath_raw = str(OUT / "game_chase_camera_crop.png")
    out.file_format = "PNG"
    out.save()


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    wanted = (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) or ["turn", "faces", "poses", "seats", "far", "silhouettes", "game"]
    for name in wanted:
        {"turn": turn, "faces": faces, "poses": poses, "seats": seats, "far": far, "silhouettes": silhouettes, "game": game}[name]()
    if measured:
        path = OUT / "pose_measurements.json"
        before = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
        path.write_text(json.dumps({**before, **measured}, indent=1) + "\n", encoding="utf-8")


main()
