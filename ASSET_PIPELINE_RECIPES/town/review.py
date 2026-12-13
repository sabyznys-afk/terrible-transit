"""Contact sheets of the town traffic and props (review only, nothing exported).

    blender --background --factory-startup --python-exit-code 1 --python review.py -- OUT_DIR [sheet ...]
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE / "props"))
sys.path.insert(0, str(HERE))

import bpy  # noqa: E402

import shapes as S  # noqa: E402
import toybox as tb  # noqa: E402


def load(name):
    import importlib.util
    spec = importlib.util.spec_from_file_location("tt_town_" + name, HERE / name / "make.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def scene(out, items, lod=0):
    """items: [(design, x, y, yaw)].  Fresh scene with the studio light."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = tb.materials(tb.save_atlas(out / "_palette.png"))
    for i, (design, x, y, yaw) in enumerate(items):
        build = S.centred(design)[0]
        model = tb.Model(lod)
        build(model)
        obj = tb.mesh_object(f"o{i}", model, mats)
        obj.location, obj.rotation_euler = (x, y, 0), (0, 0, math.radians(yaw))
    tb.studio()


def orbit(path, target, azimuth, elevation, distance, lens, size=(1600, 900)):
    a, e = math.radians(azimuth), math.radians(elevation)
    pos = (target[0] + distance * math.sin(a) * math.cos(e), target[1] - distance * math.cos(a) * math.cos(e),
           target[2] + distance * math.sin(e))
    tb.render(path, pos, target, lens, size)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out = Path(args[0])
    out.mkdir(parents=True, exist_ok=True)
    wanted = args[1:]

    def want(n):
        return not wanted or n in wanted

    if any(want(n) for n in ("traffic", "traffic_close", "traffic_far", "traffic_lod")):
        traffic = load("traffic")
        designs = [d for d, _ in traffic.ASSETS.values()]
        line = [(d, (i - 2) * 2.9, 0, -38) for i, d in enumerate(designs)]
        if want("traffic"):
            scene(out, line)
            orbit(out / "traffic.png", (0, 0, 0.8), 0, 17, 21, 50, (2000, 700))
            scene(out, [(d, x, y, 142) for d, x, y, _ in line])
            orbit(out / "traffic_rear.png", (0, 0, 0.8), 0, 20, 21, 50, (2000, 700))
        if want("traffic_far"):                        # about what the driver sees: 20 m, eye height of the bus
            scene(out, [(d, (i - 2) * 3.4, (i % 2) * 2.5, 30) for i, d in enumerate(designs)])
            orbit(out / "traffic_far.png", (0, 0, 0.8), 0, 6, 27, 45, (1600, 500))
        if want("traffic_close"):
            for name, (d, _) in traffic.ASSETS.items():
                scene(out, [(d, 0, 0, 0)])
                orbit(out / f"close_{name}_a.png", (0, 0, 0.9), -40, 16, 7.6, 50, (1100, 750))
                orbit(out / f"close_{name}_b.png", (0, 0, 0.9), 118, 22, 7.6, 50, (1100, 750))
        if want("traffic_lod"):
            for lod in (1, 2):
                scene(out, line, lod)
                orbit(out / f"traffic_lod{lod}.png", (0, 0, 0.8), 0, 17, 21, 50, (2000, 700))
    if any(want(n) for n in ("props", "props_close", "props_far", "props_lod")):
        props = load("props")
        names = list(props.ASSETS)
        line = [(props.ASSETS[n][0], (i % 7 - 3) * 1.3, (i // 7) * -1.8, 22) for i, n in enumerate(names)]
        if want("props"):
            scene(out, line)
            orbit(out / "props.png", (0, -0.9, 0.5), 0, 27, 14, 50, (2200, 1000))
        if want("props_far"):
            scene(out, line)
            orbit(out / "props_far.png", (0, -0.9, 0.45), 0, 35, 20, 45, (1600, 800))
        if want("props_close"):
            for n in names:
                scene(out, [(props.ASSETS[n][0], 0, 0, 0)])
                _, _, seen = S.centred(props.ASSETS[n][0])
                size = max(seen["size"])
                orbit(out / f"close_{n}.png", (0, 0, seen["size"].z * 0.46), -32, 24, size * 2.3 + 0.3, 55, (600, 600))
        if want("props_lod"):
            scene(out, line, 1)
            orbit(out / "props_lod1.png", (0, -0.9, 0.5), 0, 27, 14, 50, (2200, 1000))
    (out / "_palette.png").unlink(missing_ok=True)


main()
