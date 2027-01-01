"""Review renders of the exported FBX (what Unity receives), with the lighting of the other benchmarks.

blender --background --factory-startup --python-exit-code 1 --python render.py -- MODEL.fbx PALETTE.png OUT_DIR
        [--game | --emit] [--softer] [--pathtrace] [--lod1 | --lod2] [view ...]

--game approximates the Unity test lighting (calibrated against reference/bus14_interior.png); otherwise the shared review studio.
--emit is --game plus the emission of tt_palette_glow that the CityBus14Builder patch switches on (emulated, not a Unity capture).
--pathtrace (not "--cycles", which Cycles reads itself) path-traces the studio review materials (on the graphics card where there is one); it says which device it used.
--softer (with --emit) tries the suggested test-scene light, ambient (0.52, 0.55, 0.62) and sun 0.8, so white keeps its shape.
The plates view set ("plate_<Station>") looks at each plate from that station's eye point, 75 degrees vertical.
Camera positions are in Unity bus-local axes, like the layout file.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent / "benchmarks" / "common"))

import bpy
from mathutils import Vector

import kit
import layout
import model_stations
import toybox
import verify

# What goes when the roof is hidden.  The front sign, the rear route box and the mirrors hang from the hidden upper body;
# the ladder is inside the cabin and stays, although its node name begins with "roof_".
ON_THE_ROOF = ("roof_", "ceiling_", "body_upper", "interior_lining", "destination_sign_front", "route_number_rear", "mirror_")
KEPT = ("roof_access_ladder",)
OPEN_TOP = ON_THE_ROOF
CUTAWAY = ON_THE_ROOF + ("body_window_band", "glass_")

# name: (camera, target, vertical field of view, hidden name prefixes, resolution)
VIEWS = {
    "exterior_front34": ((10.2, 3.7, 15.2), (0.0, 1.55, 1.2), 33, (), (1600, 900)),
    "exterior_rear34": ((9.6, 4.6, -15.4), (0.0, 1.55, -1.2), 33, (), (1600, 900)),
    "exterior_driver_side": ((-10.5, 2.6, 14.0), (0.0, 1.5, 1.5), 36, (), (1600, 900)),
    "front": ((0.6, 2.0, 13.4), (0.0, 1.6, 7.0), 30, (), (1200, 900)),
    "rear": ((-0.6, 2.2, -13.6), (0.0, 1.6, -7.0), 30, (), (1200, 900)),
    "cutaway": ((9.0, 10.0, 6.0), (0.0, 0.6, -0.6), 48, CUTAWAY, (1600, 900)),
    "interior_look_back": ((0.05, 1.9, 5.15), (0.0, 1.25, -2.0), 72, (), (1600, 900)),
    "interior_look_forward": ((0.05, 1.9, -6.0), (0.0, 1.35, 1.0), 72, (), (1600, 900)),
    # the game's own first-person camera of the seated driver: eye height from the layout, pitched 8 degrees down, 75 degrees high
    "game_fp": ((-0.68, 1.60, 5.91), (-0.68, 1.322, 7.89), 75, (), (1600, 900)),
    "game_fp_left": ((-0.68, 1.60, 5.91), (-2.45, 1.322, 6.81), 75, (), (1600, 900)),
    "cockpit": ((-0.22, 2.05, 5.05), (-0.62, 0.98, 6.75), 62, (), (1600, 900)),
    "driver_eye": ((-0.68, 1.62, 5.93), (-0.45, 0.95, 7.2), 75, (), (1600, 900)),
    # the demo's chase camera (BusComparisonPlayModeTests); which parts the demo hides is read off reference/demo.png
    "game_chase": ((0.0, 7.0, -15.0), (0.0, 1.5, 6.0), 60, OPEN_TOP, (1600, 1000)),
    "game_chase_full": ((0.0, 7.0, -15.0), (0.0, 1.5, 6.0), 60, (), (1600, 1000)),
    # the three cameras of ProductionBusPlayModeTests
    "test_exterior": ((13.0, 5.5, 15.0), (0.0, 1.6, 0.0), 38, (), (1600, 900)),
    "test_interior": ((0.05, 2.3, 5.1), (0.0, 1.0, -2.0), 75, (), (1600, 900)),
    "test_cutaway": ((9.0, 10.0, 6.0), (0.0, 0.6, -0.5), 50, CUTAWAY, (1600, 900)),
    "station_conductor_navigator": ((-0.35, 2.15, 2.55), (0.55, 1.05, 4.6), 60, (), (1400, 900)),
    "station_entertainer": ((0.55, 2.0, 1.55), (-0.95, 0.95, 2.9), 58, (), (1400, 900)),
    "station_door": ((-0.35, 2.0, -0.75), (0.95, 1.1, 0.6), 58, (), (1400, 900)),
    "station_roof": ((-0.45, 2.0, -2.0), (1.0, 1.45, -0.5), 58, (), (1400, 900)),
    "station_supervisor": ((0.5, 2.0, -0.55), (-0.95, 0.95, -1.75), 56, (), (1400, 900)),
    "station_mechanic": ((0.35, 1.85, -5.45), (-0.02, 1.15, -7.0), 62, (), (1400, 900)),
    "navigator_desk": ((-0.2, 1.95, 4.55), (-0.75, 1.15, 5.35), 52, (), (1400, 900)),
    "roof": ((6.0, 7.5, 5.0), (0.0, 2.9, -2.0), 45, (), (1600, 900)),
    "wheel": ((4.6, 1.1, 6.6), (1.2, 0.7, 4.4), 36, (), (1200, 900)),
    **{f"plate_{s['id']}": ((s["x"], s["y"] + s["eye"], s["z"]), None, 75, (), (800, 600)) for s in layout.D["stations"]},
    "hub": ((2.9, 0.75, 5.0), (1.2, 0.45, 4.4), 36, (), (900, 900)),
    "door_inside": ((-0.55, 2.1, 0.2), (1.15, 2.0, 1.5), 62, (), (1400, 900)),
    "seats_close": ((0.15, 1.75, -1.0), (-0.75, 0.8, -3.6), 52, (), (1400, 900)),
    "door_close": ((4.6, 1.8, 8.4), (1.2, 1.4, 6.0), 38, (), (1200, 900)),
    "windscreen": ((0.9, 1.9, 11.0), (0.0, 1.8, 7.2), 24, (), (1600, 1000)),
    "windscreen_corner": ((2.2, 2.5, 8.9), (0.95, 2.2, 7.15), 26, (), (1200, 900)),
    # review views (F12): the sides, the roof from two ends, the aisle, the cab, the ceiling
    "side": ((18.0, 2.0, 0.0), (0.0, 1.7, 0.0), 27, (), (1600, 800)),
    "side_left": ((-18.0, 2.0, 0.0), (0.0, 1.7, 0.0), 27, (), (1600, 800)),
    "roof_front": ((5.5, 8.0, 10.0), (0.0, 2.9, 0.8), 45, (), (1600, 900)),
    "roof_rear": ((-5.5, 8.0, -11.0), (0.0, 2.9, -2.0), 45, (), (1600, 900)),
    "aisle_back": ((0.0, 2.0, 3.4), (0.0, 1.35, -2.0), 68, (), (1600, 900)),
    "aisle_forward": ((0.0, 2.0, -3.9), (0.0, 1.45, 1.0), 68, (), (1600, 900)),
    "driver_dash": ((-0.68, 1.62, 5.90), (-0.50, 0.90, 6.85), 72, (), (1600, 900)),
    "ceiling_view": ((0.0, 1.75, 2.3), (0.0, 2.75, -0.6), 72, (), (1600, 900)),
    "front_door_inside": ((-0.35, 2.05, 4.7), (1.2, 1.45, 6.4), 66, (), (1400, 900)),
}


def linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def game_shader(mat, image, emit_glow=False, softer=False):
    """Approximates the Unity test lighting in gamma colour space: flat ambient (0.62, 0.64, 0.70), one sun of intensity
    1.1 at Euler (45, -40, 0), no shadows.  Lighting is applied to the sRGB values, then linearised for Blender's output."""
    tree = mat.node_tree
    tree.nodes.clear()
    new = tree.nodes.new
    out = new("ShaderNodeOutputMaterial")
    dot = new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    tree.links.new(new("ShaderNodeNewGeometry").outputs["Normal"], dot.inputs[0])
    dot.inputs[1].default_value = Vector(kit.to_blender((0.4545, 0.7071, -0.5417)))
    clamp = new("ShaderNodeClamp")
    tree.links.new(dot.outputs["Value"], clamp.inputs["Value"])
    sun = new("ShaderNodeVectorMath")
    sun.operation = "SCALE"
    sun.inputs[0].default_value = (0.8,) * 3 if softer else (1.1,) * 3
    tree.links.new(clamp.outputs["Result"], sun.inputs["Scale"])
    light = new("ShaderNodeVectorMath")
    light.inputs[1].default_value = (0.52, 0.55, 0.62) if softer else (0.62, 0.64, 0.70)
    tree.links.new(sun.outputs["Vector"], light.inputs[0])
    glass = mat.name.startswith("tt_glass")
    # no glow here: tt_palette_glow.mat has no _EMISSION keyword, and bus14_interior.png shows the lamps only lit by ambient
    colour = new("ShaderNodeVectorMath")
    colour.operation = "MULTIPLY"
    if emit_glow and "glow" in mat.name:            # URP adds _EmissionColor (0.6) x _EmissionMap to the lit colour
        plus = new("ShaderNodeVectorMath")
        plus.inputs[1].default_value = (0.6, 0.6, 0.6)
        tree.links.new(light.outputs["Vector"], plus.inputs[0])
        light = plus
    tree.links.new(light.outputs["Vector"], colour.inputs[1])
    if glass:
        colour.inputs[0].default_value = (0.55, 0.72, 0.80)
    else:
        tex = new("ShaderNodeTexImage")
        tex.image, tex.interpolation = image, "Closest"
        tree.links.new(tex.outputs["Color"], colour.inputs[0])
    emit = new("ShaderNodeEmission")
    curve = new("ShaderNodeGamma")
    curve.inputs["Gamma"].default_value = 2.2
    tree.links.new(colour.outputs["Vector"], curve.inputs["Color"])
    tree.links.new(curve.outputs["Color"], emit.inputs["Color"])
    if not glass:
        tree.links.new(emit.outputs["Emission"], out.inputs["Surface"])
        return
    mix = new("ShaderNodeMixShader")
    mix.inputs["Fac"].default_value = 0.22
    tree.links.new(new("ShaderNodeBsdfTransparent").outputs["BSDF"], mix.inputs[1])
    tree.links.new(emit.outputs["Emission"], mix.inputs[2])
    tree.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    mat.blend_method = "BLEND"


def load(fbx, palette, game=False, emit_glow=False, softer=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(Path(fbx).resolve()))
    image = bpy.data.images.load(str(Path(palette).resolve()))
    if game:
        image.colorspace_settings.name = "Non-Color"
    for mat in bpy.data.materials:
        mat.use_nodes = True
        mat.use_backface_culling = True        # as Unity draws it, so a wrongly wound face shows as a hole
        if game:
            game_shader(mat, image, emit_glow, softer)
            continue
        tree = mat.node_tree
        tree.nodes.clear()
        out = tree.nodes.new("ShaderNodeOutputMaterial")
        bsdf = tree.nodes.new("ShaderNodeBsdfPrincipled")
        tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        if mat.name.startswith("tt_glass"):
            bsdf.inputs["Base Color"].default_value = (0.26, 0.45, 0.55, 1.0)
            bsdf.inputs["Alpha"].default_value = 0.22
            bsdf.inputs["Roughness"].default_value = 0.08
            mat.blend_method = "BLEND"
            continue
        tex = tree.nodes.new("ShaderNodeTexImage")
        tex.image, tex.interpolation = image, "Closest"
        tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.75
        bsdf.inputs["Specular IOR Level"].default_value = 0.3
        if "glow" in mat.name:
            tree.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 0.6
    for obj in bpy.context.scene.objects:
        if obj.name.startswith("UCX_") or obj.name.endswith("_LOD1") or obj.name.endswith("_LOD2"):
            obj.hide_render = True


def path_trace(scene):
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA", "HIP", "ONEAPI", "METAL"):
        try:
            prefs.compute_device_type = kind
        except TypeError:
            continue
        prefs.refresh_devices()
        if any(d.type == kind for d in prefs.devices):
            break
    for device in prefs.devices:
        device.use = device.type != "CPU"
    cards = [d.name for d in prefs.devices if d.use]
    scene.cycles.device = "GPU" if cards else "CPU"
    scene.cycles.samples = 128
    scene.cycles.use_denoising = True
    print("cycles device:", scene.cycles.device, cards)


def main(fbx, palette, out_dir, *names):
    emit_glow = "--emit" in names
    softer = "--softer" in names
    game = emit_glow or "--game" in names
    cycles = "--pathtrace" in names
    if cycles and game:
        raise SystemExit("--pathtrace renders the studio materials: leave out --game and --emit")
    names = [n for n in names if n not in ("--game", "--emit", "--softer", "--pathtrace")]
    load(fbx, palette, game, emit_glow, softer)
    toybox.studio()
    scene = bpy.context.scene
    scene.eevee.taa_render_samples = 12 if game else 32      # the game shaders are flat: samples only smooth edges
    if cycles:
        path_trace(scene)
    out = Path(out_dir).resolve()
    out.mkdir(parents=True, exist_ok=True)
    if game:
        sky = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
        sky.inputs["Color"].default_value = (*(linear(c) for c in (0.62, 0.76, 0.90)), 1.0)
        sky.inputs["Strength"].default_value = 1.0
        scene.objects["ground"].hide_render = True
    level = 0
    if names and names[0].startswith("--lod"):
        level, names = int(names[0][5:]), names[1:]
    for name in names or VIEWS:
        position, target, fov, hidden, size = VIEWS[name]
        for obj in scene.objects:
            if obj.type != "MESH" or obj.name == "ground":
                continue
            base = obj.name.rsplit("_LOD", 1)[0]
            mine = 1 if obj.name.endswith("_LOD1") else 2 if obj.name.endswith("_LOD2") else 0
            gone = base.startswith(hidden) and not (hidden and base in KEPT)
            gone = gone or (level == 2 and base.startswith(verify.INTERIOR))
            gone = gone or base.startswith("damage_")      # the game shows these only when the bus is hurt
            obj.hide_render = obj.name.startswith("UCX_") or mine != level or gone
        if target is None:                       # a plate proof: from the eye, turned to the plate and a little toward the control
            station = name[len("plate_"):]
            centre, _ = model_stations.plate_pose(station)
            control = Vector(model_stations.c(station))
            eye = Vector(position)
            aim = (centre - eye).normalized() * 0.75 + (control - eye).normalized() * 0.25
            if station in ("Driver", "Navigator"):
                aim = (centre - eye).normalized() * 0.85 + Vector((0, -0.05, 1.0)).normalized() * 0.15
            target = tuple(eye + aim)
        data = bpy.data.cameras.new(name)
        data.sensor_fit = "VERTICAL"
        data.angle_y = math.radians(fov)
        data.clip_start = 0.05
        cam = bpy.data.objects.new(name, data)
        cam.location = Vector(kit.to_blender(position))
        cam.rotation_euler = (Vector(kit.to_blender(target)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(cam)
        scene.camera = cam
        sun = scene.objects["sun"]
        turn = 35.0
        if name.startswith(("exterior", "front", "rear", "game", "roof", "wheel", "cutaway")):
            turn = math.degrees(math.atan2(cam.location.x, -cam.location.y)) - 25.0     # the sun behind the viewer
        sun.rotation_euler = (math.radians(46), 0, math.radians(turn))
        scene.render.resolution_x, scene.render.resolution_y = size
        scene.render.filepath = str(out / f"{'cycles_' if cycles else 'suggested_light_' if softer else 'game_emit_' if emit_glow else 'game_light_' if game else ''}{name}{'' if level == 0 else f'_lod{level}'}.png")
        bpy.ops.render.render(write_still=True)


main(*sys.argv[sys.argv.index("--") + 1:])
