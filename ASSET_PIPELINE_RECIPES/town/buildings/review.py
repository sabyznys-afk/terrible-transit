"""Review renders only (nothing is exported): the exported FBX files stood on one street, with every storefront prop at
the position given in props.PLACEMENTS.

    blender --background --factory-startup --python-exit-code 1 --python review.py -- [shot ...]
Outputs Reports/asset_pipeline/town/review/*.png.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import bmesh  # noqa: E402
import bpy  # noqa: E402
import kit as k  # noqa: E402
import props  # noqa: E402

tb, ROOT = k.tb, k.ROOT
OUT = k.REPORTS / "review"
SHOP = ROOT / "Game/Assets/Art/WN/Benchmarks/BM_ShopHouse"
# name -> (x, y, yaw degrees); two rows facing each other across a road
STREET = [("Town_HouseTall", -13.5, 0, 0), ("Town_Grocery", -9.0, 0, 0), ("BM_ShopHouse", -1.5, 0, 0),
          ("Town_Cafe", 6.0, 0, 0), ("Town_Corner", 12.0, 0, 0),
          ("Town_HouseWide", -9.0, -22, 180), ("Town_Commercial", 0.0, -22, 180), ("BM_ShopHouse_Flowers", 9.0, -22, 180),
          ("BM_ShopHouse_Books", 18.0, -22, 180)]
CACHE = {}


def path_of(name):
    return SHOP / f"{name}.fbx" if name.startswith("BM_ShopHouse") else k.ASSETS / name / f"{name}.fbx"


def load(name, mats, level=""):
    key = name + level
    if key not in CACHE:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=str(path_of(name)))
        made = [o for o in bpy.data.objects if o not in before]
        for o in made:
            base = o.name.split(".")[0]
            if o.type != "MESH" or base.startswith("UCX"):
                continue
            for slot in o.material_slots:
                slot.material = mats[slot.material.name.split(".")[0].removeprefix("tt_")]
            suffix = base[-5:] if base[-5:] in ("_LOD1", "_LOD2") else ""
            CACHE[name + suffix] = (o.data, o.matrix_world.copy())
        for o in made:
            bpy.data.objects.remove(o, do_unlink=True)
    return CACHE[key]


def place(name, x, y, z, yaw, mats, level=""):
    data, matrix = load(name, mats, level)
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    holder = bpy.data.objects.new(name + "_at", None)
    bpy.context.scene.collection.objects.link(holder)
    obj.matrix_world = matrix
    obj.parent = holder
    holder.location = (x, y, z)
    holder.rotation_euler = (0, 0, math.radians(yaw))
    return obj, holder


def slab(name, size, centre, colour):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (*colour, 1)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.translate(bm, vec=centre, verts=bm.verts)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, mesh))


def shoot(name, position, target, lens, size=(1600, 900)):
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not wanted or name in wanted:
        tb.render(OUT / f"{name}.png", position, target, lens, size=size)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = tb.materials(bpy.data.images.load(str(SHOP / "tt_toybox_palette.png")))
    tb.studio()
    ground = bpy.data.objects["ground"]
    ground.location.z = -0.15
    slab("pavement", (44, 5.4, 0.14), (1, -3.3, -0.07), (0.45, 0.43, 0.39))
    slab("pavement_far", (44, 5.4, 0.14), (1, -18.7, -0.07), (0.45, 0.43, 0.39))
    slab("road", (60, 10, 0.02), (1, -11.0, -0.13), (0.07, 0.075, 0.09))
    for i in range(-9, 10):
        slab("dash", (1.6, 0.14, 0.01), (i * 3.2, -11.0, -0.11), (0.8, 0.8, 0.74))
    for name, x, y, yaw in STREET:
        place(name, x, y, 0, yaw, mats)
        turn = math.radians(yaw)
        for prop, dx, dy, dz in props.PLACEMENTS.get(name, []):         # (the variants get no bakery stands)
            place(prop, x + dx * math.cos(turn) - dy * math.sin(turn), y + dx * math.sin(turn) + dy * math.cos(turn),
                  dz, yaw, mats)
    shoot("street_overview", (-26, -30, 17), (1, -4, 3), 40)
    shoot("street_front", (-1.0, -17.6, 5.0), (-1.0, 0, 4.6), 20, (1900, 900))
    shoot("ingame_bus_eye", (-19.0, -10.5, 4.2), (-4.0, -5.0, 2.6), 22)
    shoot("ingame_from_door", (1.5, -10.0, 2.3), (0.5, -2.9, 2.4), 20)
    shoot("pavement_walk", (-13.0, -5.2, 1.7), (-2.0, -3.4, 2.0), 24)
    shoot("front_grocery", (-9.4, -9.6, 2.0), (-9.0, -3.0, 2.2), 34)
    shoot("front_bakery", (-2.8, -10.4, 2.1), (-1.6, -3.0, 2.1), 34)
    shoot("front_cafe", (5.4, -10.6, 2.2), (6.0, -3.0, 2.1), 34)
    shoot("front_houses", (-6.0, -6.0, 3.0), (-6.0, -20.0, 4.2), 24)
    shoot("front_hotel", (4.0, -9.0, 2.6), (1.0, -19.0, 4.0), 30)
    shoot("corner", (24.0, -12.0, 5.0), (13.0, -1.0, 4.0), 36)
    shoot("yards", (19, 24, 12), (-2, 0, 3.5), 40)
    shoot("far_row", (26, 8, 9), (0, -21, 4), 34)
    # the lower levels: the near row again, at LOD1 (middle) and LOD2 (behind), seen from where they would switch
    for o in list(bpy.data.objects):
        if o.type == "MESH" and o.name != "ground":
            o.hide_render = True
    for level, depth in (("", 0.0), ("_LOD1", 14.0), ("_LOD2", 28.0)):
        for name, x, y, yaw in STREET[:5] + STREET[5:]:
            place(name, x + (0 if y == 0 else 36.0), depth, 0, 0, mats, level)
    ground.location.z = -0.001
    shoot("lods", (-24, -52, 24), (16, 12, 2), 42, (1900, 1000))


main()
