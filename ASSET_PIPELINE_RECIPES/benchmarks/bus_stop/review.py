"""Review renders of the bus stop (nothing here is exported).  Called by make.py after the export.

The street is flat placeholder ground.  Buildings are the BM_ShopHouse benchmark (one bay, repeated), the bus is the
14.5 m city bus benchmark, the people are copies of G01 gertrude.  All are read from the staging mirror only.
"""
import math

import bpy
from mathutils import Matrix, Vector

import toybox as tb

WALL_NEAR, WALL_FAR = 4.3, -12.0                  # building wall planes on the two sides of the street


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return [o for o in bpy.data.objects if o not in before]


def link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj


def street(mats):
    """Pavement, kerb, road and centre line in the world palette."""
    model = tb.Model(0)

    def quad(points, colour):
        model.parts.append(([Vector(p) for p in points], [[0, 1, 2, 3]], colour, "toy", False,
                            tb.FAMILY_OF.get(colour, "matte")))

    def slab(x0, x1, y0, y1, z, colour):
        quad([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], colour)

    slab(-120, 130, -1.20, WALL_NEAR + 4, -0.002, "paving")
    slab(-120, 130, -1.36, -1.20, -0.003, "kerb")
    slab(-120, 130, -8.4, -1.36, -0.12, "asphalt")
    slab(-120, 130, WALL_FAR - 4, -8.4, -0.004, "paving")
    quad([(-120, -1.36, -0.12), (130, -1.36, -0.12), (130, -1.36, -0.003), (-120, -1.36, -0.003)], "kerb")
    for i in range(-40, 43):
        slab(i * 3.0, i * 3.0 + 1.6, -4.92, -4.80, -0.118, "off_white")
    return tb.mesh_object("review_street", model, mats)


def buildings(root, mats):
    """BM_ShopHouse instances along both sides: (near side list, far side list)."""
    path = root / "Game/Assets/Art/WN/Benchmarks/BM_ShopHouse/BM_ShopHouse.fbx"
    if not path.exists():
        print("TT_REVIEW no BM_ShopHouse, renders have no buildings")
        return [], []
    objects = import_fbx(path)
    bpy.context.view_layer.update()
    source = next(o for o in objects if o.type == "MESH" and not o.name.startswith("UCX") and "_LOD" not in o.name)
    building_glass = mats["glass"].copy()
    next(n for n in building_glass.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Alpha"].default_value = 0.38
    for slot in source.material_slots:
        base = slot.material.name.split(".")[0]
        slot.material = building_glass if base == "tt_glass" else mats[base.removeprefix("tt_")]
    matrix = source.matrix_world.copy()
    front = min((matrix @ Vector(c)).y for c in source.bound_box)
    print("TT_REVIEW building front y", round(front, 3))
    near, far = [], []
    for i in range(-12, 14):
        x = 1.2 + 9.0 * i
        for group, y, yaw in ((near, WALL_NEAR + 2.9, 0.0), (far, WALL_FAR - 2.9, math.pi)):
            copy = link(source.copy())
            copy.parent = None
            copy.matrix_world = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(yaw, 4, "Z") @ matrix
            group.append(copy)
    for o in objects:
        bpy.data.objects.remove(o, do_unlink=True)
    return near, far


def holder(name, objects, location, yaw):
    top = link(bpy.data.objects.new(name, None))
    for o in objects:
        if o.parent is None:
            o.parent = top
    top.location = location
    top.rotation_euler = (0, 0, math.radians(yaw))
    return top


def gertrudes(root, places):
    """One copy of G01 gertrude per (clip, location, yaw); yaw 0 faces the road."""
    folder = root / "Game/Assets/Art/WN/Passengers"
    if not (folder / "gertrude.fbx").exists():
        print("TT_REVIEW no passenger files, renders have no people")
        return []
    anims = import_fbx(folder / "passenger_anims.fbx")
    actions = {a.name.split("|")[-1]: a for a in bpy.data.actions}
    for o in anims:
        bpy.data.objects.remove(o, do_unlink=True)
    skin = bpy.data.materials.new("review_passenger")
    skin.use_nodes = True
    tex = skin.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = bpy.data.images.load(str(folder / "passenger_palette_a.png")), "Closest"
    bsdf = next(n for n in skin.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    skin.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.75
    made = []
    for index, (clip, location, yaw) in enumerate(places):
        keep = []
        for o in import_fbx(folder / "gertrude.fbx"):
            base = o.name.split(".")[0]
            if o.type == "MESH" and base not in ("body", "face_calm", "glasses", "hair_a", "prop"):
                bpy.data.objects.remove(o, do_unlink=True)
                continue
            if o.type == "MESH":
                for i in range(len(o.data.materials)):
                    o.data.materials[i] = skin
                if o.data.shape_keys:            # the FBX importer switches every pose shape on at once
                    for key in o.data.shape_keys.key_blocks[1:]:
                        key.value = 1.0 if clip.startswith("sit") and key.name == "pose_sit" else 0.0
            keep.append(o)
        rig = next(o for o in keep if o.type == "ARMATURE")
        action = actions.get(clip)
        if action:
            rig.animation_data_create()
            rig.animation_data.action = action
            if action.slots:
                rig.animation_data.action_slot = action.slots[0]
        made += keep + [holder(f"review_gertrude_{index}", keep, location, yaw)]
    bpy.context.scene.frame_set(1)
    return made


def docked_bus(root):
    """(holder, objects, nose x, tail x, mid y, kerb side y) of the 14.5 m bus turned to drive towards -X, or None."""
    folder = root / "Game/Assets/Art/WN/CityBus14"
    if not (folder / "TT_CityBus14.fbx").exists():
        print("TT_REVIEW no bus, renders have none")
        return None
    objects = []
    for o in import_fbx(folder / "TT_CityBus14.fbx"):
        if o.name.startswith("UCX_") or "_LOD1" in o.name or "_LOD2" in o.name:
            bpy.data.objects.remove(o, do_unlink=True)
        else:
            objects.append(o)
    palette = bpy.data.images.load(str(folder / "TT_CityBus14_textures/TT_CityBus14_tt_palette.png"))
    for mat in {m for o in objects if o.type == "MESH" for m in o.data.materials if m}:
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        if "glass" in mat.name:                                       # as the bus recipe sets its own glass
            bsdf.inputs["Base Color"].default_value = (0.26, 0.45, 0.55, 1.0)
            bsdf.inputs["Alpha"].default_value = 0.28
            bsdf.inputs["Roughness"].default_value = 0.1
            if hasattr(mat, "blend_method"):
                mat.blend_method = "BLEND"
            mat.use_backface_culling = True
            continue
        tex = nodes.new("ShaderNodeTexImage")
        tex.image, tex.interpolation = palette, "Closest"
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.75
        if "glow" in mat.name:
            mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.0
    top = holder("review_bus", objects, (0, 0, 0), -90)
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ Vector(c) for o in objects if o.type == "MESH" for c in o.bound_box]
    xs, ys = [c.x for c in corners], [c.y for c in corners]
    return top, objects + [top], min(xs), max(xs), (min(ys) + max(ys)) / 2, max(ys)


def renders(made, root, report, props, samples=32, only=()):
    """only: file-name prefixes to render; empty renders everything."""
    tb.studio()
    bpy.context.scene.eevee.taa_render_samples = samples
    bpy.data.objects.remove(bpy.data.objects["ground"], do_unlink=True)
    mats = {k: bpy.data.materials[f"tt_{k}"] for k in ("toy", "glass", "glow")}
    mats["glass"].use_backface_culling = True     # as URP's default transparent material: one layer per pane
    street(mats)
    near, far = buildings(root, mats)
    people = gertrudes(root, [("sit_idle", (1.35, 0.70, 0.0), 0), ("idle", (0.20, 0.55, 0.0), 20),
                              ("idle", (-2.35, -0.55, 0.0), -70)])
    bus = docked_bus(root)

    def shot(stem, position, target, lens, size=(1600, 1000), near_on=True, far_on=True, people_on=True, bus_x=None):
        if only and not stem.startswith(only):
            return
        for o in near:
            o.hide_render = not near_on
        for o in far:
            o.hide_render = not far_on
        for o in people:
            o.hide_render = not people_on
        if bus:
            top, objects, nose, _, _, side = bus
            for o in objects:
                o.hide_render = bus_x is None
            if bus_x is not None:                                      # bus_x = where the nose stops
                top.location = (bus_x - nose, -1.50 - side, -0.12)
        tb.render(report / f"{stem}.png", position, target, lens, size)

    wide = (1920, 1080)
    fov60 = 36 / (2 * math.tan(math.radians(30)) * 16 / 9)             # the game's 60 degree vertical field of view

    def chase(stem, nose_x):
        """DemoGame.PlaceCamera: 15 m behind and 7 m above the bus centre, looking 3 m ahead of it."""
        if not bus:
            return
        _, _, nose, tail, mid, side = bus
        centre = nose_x + (tail - nose) / 2
        cy = -1.50 - (side - mid)
        shot(stem, (centre + 15.0, cy, 6.88), (centre - 3.0, cy, -0.12), fov60, wide, bus_x=nose_x)

    shot("view_01_hero", (7.4, -9.6, 3.6), (-0.3, 0.2, 2.3), 40, far_on=False)
    shot("view_02_front", (0.05, -17.0, 2.6), (0.05, 0.0, 2.55), 62, near_on=False, far_on=False)
    shot("view_03_approach_close", (8.6, -6.0, 2.5), (-0.5, 0.0, 2.3), 34)
    shot("view_04_bench_close", (-0.9, -3.3, 1.75), (1.55, 0.55, 1.15), 34)
    shot("view_05_sign_board_close", (1.4, -6.2, 2.0), (-2.5, 0.0, 2.75), 34)
    shot("view_06_behind_glass", (5.4, 4.0, 1.9), (1.1, 0.2, 1.25), 40, near_on=False)
    shot("view_17_roof_corner_above", (5.3, -2.7, 3.35), (3.0, -0.1, 2.3), 55, (1200, 800))
    shot("view_18_roof_corner_eye", (5.0, -2.5, 1.6), (2.9, -0.2, 2.3), 45, (1200, 800))
    # as the player meets it
    chase("view_07_game_chase_docked", -3.4)
    chase("view_08_game_chase_approach_18m", 14.0)
    shot("view_09_80m_game_fov", (80.0, -3.0, 6.9), (62.0, -3.0, 2.0), fov60, wide)
    shot("view_10_80m_zoom_35mm", (80.0, -3.4, 1.58), (0.0, -1.8, 2.3), 35, wide)
    shot("view_11_driver_12m", (12.5, -3.2, 2.05), (-1.0, -0.6, 2.3), 24, wide)
    shot("view_12_pavement_with_bus", (-9.0, 2.2, 2.6), (0.0, -0.9, 2.0), 28, wide, bus_x=-3.4)
    shot("view_14_pavement_back", (-5.4, 3.0, 1.75), (-1.2, 0.0, 1.7), 26)
    shot("view_15_family_lineup", (-7.5, -23.0, 6.0), (5.6, 0.5, 3.4), 33, wide, far_on=False, bus_x=6.0)
    # LOD check: each level alone from the same place
    lod0 = [made[prop, 0] for prop in props]
    for level in (1, 2):
        lower = [made[prop, level] for prop in props]
        for o in lod0:
            o.hide_render = True
        for o in lower:
            o.hide_render = False
        shot(f"view_13_lod{level}", (7.4, -9.6, 3.6), (-0.3, 0.2, 2.3), 40, (1000, 640), far_on=False, people_on=False)
        for o in lower:
            o.hide_render = True
        for o in lod0:
            o.hide_render = False
    # the props pulled apart, to show that each stands on its own
    offsets = {"Shelter": (1.0, 0, 0), "Sign": (-2.2, 0, 0), "Bench": (5.4, -0.3, 0), "Bin": (-0.9, -0.5, 0),
               "Board": (-1.2, 0, 0)}
    home = {prop: made[prop, 0].location.copy() for prop in props}
    for prop in props:
        made[prop, 0].location = home[prop] + Vector(offsets.get(prop, (0, 0, 0)))
    shot("view_16_props_apart", (7.0, -16.0, 6.5), (1.1, 0.0, 1.9), 37, near_on=False, far_on=False, people_on=False)
    for prop in props:
        made[prop, 0].location = home[prop]
