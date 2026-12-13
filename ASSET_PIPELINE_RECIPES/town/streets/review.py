"""Contact renders of the street kit and vegetation together, from the exported FBX files.  Nothing is exported.

Run after streets/make.py and vegetation/make.py:
    blender --background --factory-startup --python-exit-code 1 --python review.py

Images go to Reports/asset_pipeline/town/work/.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

from shapes import OUT, REPORT, ROOT, tb  # noqa: E402

WORK = REPORT / "work"
LIBRARY = {}


def load(path, name, mats):
    """LOD0 mesh object of an exported FBX, with the kit's review materials; kept aside as a template."""
    if name not in LIBRARY:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=str(path))
        new = [o for o in bpy.data.objects if o not in before]
        found = []
        for o in new:
            if o.type != "MESH" or o.name.startswith("UCX") or "_LOD1" in o.name or "_LOD2" in o.name:
                continue
            for slot in o.material_slots:
                slot.material = mats[slot.material.name.split(".")[0].removeprefix("tt_")]
            found.append((o.data, o.matrix_world.copy()))
        for o in new:
            bpy.data.objects.remove(o, do_unlink=True)
        LIBRARY[name] = found
    return LIBRARY[name]


def place(mats, name, x, y, z=0.0, yaw=0.0, folder=None):
    path = (folder or OUT / name) / f"{name}.fbx"
    for mesh, matrix in load(path, name, mats):
        o = bpy.data.objects.new(name, mesh)
        o.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ matrix
        bpy.context.scene.collection.objects.link(o)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    WORK.mkdir(parents=True, exist_ok=True)
    atlas = bpy.data.images.load(str(OUT / "Street_Road/tt_toybox_palette.png"))
    mats = tb.materials(atlas)
    tb.studio()
    walk = 0.20
    for i in range(-3, 9):
        y = i * 6.0
        place(mats, "Street_Crossing" if i == 1 else "Street_Road", 0, y)
        place(mats, "Street_Sidewalk", -5.0, y)                 # kerb on +X, towards the road
        place(mats, "Street_Sidewalk", 5.0, y, yaw=180)
    for y in (-9, 15, 33):
        place(mats, "Street_Manhole", -1.4, y, 0.082)
    for y in (-3, 21):
        place(mats, "Street_Drain", 3.27, y, 0.052)
    right, left = 4.2, -4.2                                     # just behind the kerbs
    for y in (-8, 10, 28):
        place(mats, "Street_Lamp", right, y, walk, -90)
        place(mats, "Street_Lamp", left, y + 9, walk, 90)
    place(mats, "Street_TrafficLight", right, 3.0, walk)
    place(mats, "Street_TrafficLight", left, 9.4, walk, 180)
    place(mats, "Street_Sign_Stop", right, 1.6, walk)
    place(mats, "Street_Sign_Direction", -5.2, 2.6, walk)
    for y in (-6.6, -5.4, -4.2, 4.2, 5.4):
        place(mats, "Street_Bollard", left + 0.25, y, walk)
    for y in (13.5, 16.5, 19.5):
        place(mats, "Street_Fence", 6.3, y, walk, 90)
    place(mats, "Street_Bench", -5.6, -2.0, walk, 90)
    place(mats, "Street_Bin", -5.6, -0.4, walk, 90)
    place(mats, "Street_Mailbox", 5.6, -2.6, walk, -90)
    place(mats, "Street_UtilityBox", 6.0, -0.8, walk, -90)
    for x in (0.9, 2.6):
        place(mats, "Street_Barrier", -x, 23.0, 0.08)
    for y in (-10, -4, 8, 20, 32):
        place(mats, "Veg_TreeRound", -6.0 if y != -4 else 5.9, y + 1.0, walk, y * 17)
    for y in (13, 17, 21, 25):
        place(mats, "Veg_TreeTall", 8.2, y, walk, y * 31)
    for y in (-7.5, 6.4, 12.0):
        place(mats, "Veg_TreeSmall", 5.4, y, walk, y * 23)
    for k in range(6):
        place(mats, "Veg_Hedge", -6.9, -9.0 + 2.0 * k, walk, 90)
    for y in (3.6, 10.8, 14.6):
        place(mats, "Veg_Bush", -6.2, y, walk, y * 41)
    for y in (-1.8, 1.4):
        place(mats, "Veg_Planter", 6.1, y + 4.0, walk, -90)
    for y in (-5.5, 16.5):
        place(mats, "Veg_FlowerBed", -5.9 if y > 0 else 5.6, y, walk, 90)
    stop = ROOT / "Game/Assets/Art/WN/Benchmarks/BM_BusStop"
    place(mats, "BM_BusStop", 4.9, -13.0, walk, -90, folder=stop)

    wide = (1920, 1080)
    fov60 = 36 / (2 * math.tan(math.radians(30)) * 16 / 9)
    for stem, position, target, lens in (
            ("street_chase", (1.75, -20.0, 6.9), (1.75, -2.0, 0.0), fov60),
            ("street_pavement", (3.0, -13.5, 2.3), (-4.0, 0.0, 1.4), 30),
            ("street_right", (-2.0, -9.0, 3.0), (5.5, 2.0, 1.2), 32),
            ("street_left", (2.0, -9.5, 2.6), (-6.0, -1.0, 1.0), 32),
            ("street_above", (-14.0, -16.0, 14.0), (0.0, 6.0, 0.0), 35)):
        tb.render(WORK / f"{stem}.png", position, target, lens, wide)


main()
