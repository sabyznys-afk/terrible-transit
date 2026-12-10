"""One batched build of the WN street kit: python ASSET_PIPELINE_RECIPES/street/build.py

Sculta (strict) -> GLB + SVG blueprint + lint; Hullyeah UCX hulls (from box proxies) for shelter/bench; Blender GLB -> FBX;
layout.json + manifest.json; Jolteon contact sheet and assembled street overview.
"""
import hashlib
import json
import re
import struct
import subprocess
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
sys.path.insert(0, str(REPO / "Tools" / "AssetPipeline"))
import wn_env  # noqa: E402

OUT = REPO / "Reports" / "asset_pipeline" / "street"
ART = REPO / "Game" / "Assets" / "Art" / "WN" / "Street"
GLB, SVG, REPORTS = OUT / "glb", OUT / "blueprints", OUT / "validation"
ENV = wn_env.env()
COMMON = (HERE / "common.sculta").read_text(encoding="utf-8")


def run(args, cwd=None, stdin=None, check=True):
    done = subprocess.run([str(a) for a in args], cwd=cwd, env=ENV, input=stdin,
                          capture_output=True, text=True, encoding="utf-8", errors="replace")
    if check and done.returncode:
        raise SystemExit(f"FAILED ({done.returncode}): {Path(str(args[0])).name}\n{done.stdout}\n{done.stderr}")
    return done


def glb_json(path):
    data = path.read_bytes()
    return json.loads(data[20:20 + struct.unpack("<I", data[12:16])[0]])


def build_modules():
    results = {}
    sculta = wn_env.binary("sculta")
    for source in sorted((HERE / "modules").glob("*.sculta")):
        name, code = source.stem, COMMON + source.read_text(encoding="utf-8")
        built = run([sculta, "eval", "--scene", "--strict", "--out", GLB / f"{name}.glb",
                     "--draw", SVG / f"{name}.svg", "-"], stdin=code)
        parts = re.findall(r"^- (\S+): .*?WT=(\S+) NM=(\d+) B=(\d+)", built.stdout, re.M)
        lint = run([sculta, "lint", "--json", "-"], stdin=code, check=False).stdout
        codes = {}
        for code_name in re.findall(r'"code"\s*:\s*"([A-Z_]+)"', lint):
            codes[code_name] = codes.get(code_name, 0) + 1
        (REPORTS / f"{name}.lint.json").write_text(lint, encoding="utf-8", newline="\n")
        results[name] = {"parts": len(parts), "watertight": all(p[1] == "ok" and p[2] == "0" and p[3] == "0" for p in parts),
                         "lint_codes": codes}
    return results


def to_fbx(source, name):
    report = REPORTS / f"{name}.fbx.json"
    run([wn_env.blender(), "--background", "--factory-startup", "--python",
         REPO / "Tools" / "AssetPipeline" / "glb_to_fbx.py", "--", source, ART / f"{name}.fbx", "--report", report])
    return json.loads(report.read_text(encoding="utf-8"))


def convert(results):
    for name, info in results.items():
        data = to_fbx(GLB / f"{name}.glb", name)
        info["tris"] = data["total_tris"]
        size = data["bounds_m_zup"]["size"]
        info["size_unity_m"] = [size[0], size[2], size[1]]


def build_colliders(results):
    """Box proxy (Sculta) -> one convex UCX hull per part (Hullyeah) -> <name>_col.fbx."""
    for source in sorted((HERE / "colliders").glob("*.sculta")):
        name, code = source.stem, source.read_text(encoding="utf-8")
        parts = len(re.findall(r"^\w+ = ", code, re.M))
        proxy, hulled = GLB / f"{name}_proxy.glb", GLB / f"{name}_col.glb"
        run([wn_env.binary("sculta"), "eval", "--scene", "--strict", "--out", proxy, "-"], stdin=code)
        run([wn_env.binary("hullyeah"), "eval", "-e",
             f'c = load("{proxy.name}") | decompose(max_hulls={parts}, per_part=true)', "--glb", hulled.name], cwd=GLB)
        data = to_fbx(hulled, f"{name}_col")
        hulls = [m for m in data["meshes"] if m["name"].startswith("UCX_")]
        results[name]["collider_file"] = f"{name}_col.fbx"
        results[name]["ucx_hulls"] = len(hulls)
        results[name]["collider_tris"] = sum(m["tris"] for m in hulls)


def make_layout():
    placements = []

    def put(asset, x, z, yaw=0, y=0.0):
        item = {"asset": f"{asset}.fbx", "position": {"x": round(x, 3), "y": y, "z": round(z, 3)}, "yaw": yaw}
        if (HERE / "colliders" / f"{asset}.sculta").is_file():
            item["collider"] = f"{asset}_col.fbx"
        placements.append(item)

    for i in range(10):
        z = 3 + 6 * i
        put("road_crossing" if i == 7 else "road_segment", 0, z)
        for side, yaw in ((1, 0), (-1, 180)):
            put("pavement_kerb", 5.0 * side, z, yaw)
            put("verge_strip", 8.0 * side, z, yaw)
    widths = {"townhouse": 8, "shop": 10, "block": 12}
    rows = {1: ("townhouse", "shop", "block", "townhouse", "shop", "block"),
            -1: ("block", "townhouse", "shop", "block", "townhouse", "shop")}
    for side, row in rows.items():
        z = 0
        for kind in row:
            put(f"building_{kind}", 9.5 * side, z + widths[kind] / 2, 270 if side > 0 else 90, 0.15)
            z += widths[kind]
    top = 0.15
    put("bus_shelter", 5.6, 27, 270, top)
    put("bench", 5.8, 26.7, 270, top)
    put("bus_stop_sign", 3.95, 30.2, 180, top)
    put("bench", -6.0, 14, 90, top)
    put("litter_bin", 5.9, 31.8, 0, top)
    put("litter_bin", -5.9, 40, 0, top)
    put("road_sign", 3.95, 9, 180, top)
    put("road_sign", -3.95, 53, 0, top)
    for z in (14, 38, 57):
        put("street_lamp", 3.95, z, 270, top)
    for z in (4, 27, 50):
        put("street_lamp", -3.95, z, 90, top)
    for z in (4, 11, 19, 37, 52):
        put("tree", 5.75, z, 0, top)
    for z in (8, 21, 33, 49, 57):
        put("tree", -5.75, z, 0, top)
    for x in (-3.85, 3.85):
        for z in (42.4, 43.4, 46.6, 47.6):
            put("bollard", x, z, 0, top)
    return {
        "units": "m",
        "coordinates": "Unity: x right, y up, z forward. yaw = degrees about +Y. Street runs z 0..60, centred on x=0.",
        "instantiate": "Create a parent at position with Quaternion.Euler(0,yaw,0); add the FBX prefab as child and keep "
                       "the child's imported local rotation/scale. For items with 'collider': instantiate it the same way, add a convex MeshCollider to each UCX_* child and "
                       "disable all its renderers.",
        "assumption": "Right-hand traffic: the +x lane drives towards +z; the bus stop is on the +x pavement.",
        "placements": placements,
        "rockZones": [{"name": "right", "xMin": 6.6, "xMax": 9.5, "zMin": 0, "zMax": 60, "y": 0.15},
                      {"name": "left", "xMin": -9.5, "xMax": -6.6, "zMin": 0, "zMax": 60, "y": 0.15}],
        "rockZoneNote": "Awnings/canopies/roof eaves overhang up to 1.0 m into the zones above y=2.7.",
    }


def to_jolt(path, x, y, z, yaw, alias):
    """Unity placement -> Jolteon (Z-up, front -Y): (x,y,z) -> (-x,-z,y), yaw -> -yaw. rot is about the origin."""
    rot = f" | rot(0,0,{-yaw})" if yaw else ""
    return f'{alias} = import("{path}", as="{alias}"){rot} | move({-x:.3f},{-z:.3f},{y:.3f})'


def render(name, lines):
    script = OUT / f"{name}.jolt"
    script.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")
    done = run([wn_env.binary("jolteon"), "eval", script.name, "--no-strict", "--out", f"{name}.png"], cwd=OUT, check=False)
    if done.returncode and not (OUT / f"{name}.png").is_file():
        raise SystemExit(done.stdout + done.stderr)
    (REPORTS / f"{name}.jolteon.txt").write_text(done.stdout, encoding="utf-8", newline="\n")
    return {"exit": done.returncode, "summary": done.stdout.splitlines()[:3]}


def contact_sheet():
    # (module, x to the viewer's right, distance back) in Jolteon coordinates.
    cells = [("building_townhouse", -14, 12), ("building_shop", -3, 12), ("building_block", 10, 12),
             ("road_segment", -15, 0), ("road_crossing", -7, 0), ("pavement_kerb", -1, 0), ("verge_strip", 3, 0),
             ("bus_shelter", 8, 1), ("tree", 14, 1),
             ("bench", -13, -7), ("bus_stop_sign", -9.5, -7), ("road_sign", -6.5, -7), ("street_lamp", -3, -7),
             ("litter_bin", 0.5, -7), ("bollard", 3, -7)]
    lines = [f'm{i} = import("glb/{n}.glb", as="m{i}") | move({x},{y},0.2)' for i, (n, x, y) in enumerate(cells)]
    lines += ['ground = box(200,200,0.1, z0=-0.12) | mat("ground", base=(0.55,0.56,0.58), rough=0.9)',
              'rig = env("arch_overcast") + sun_light("sun", az=-35, el=48, power=2.5)',
              'cam = camera(fov=34, pos=(-1,-42,28), target=(-1,2,2.5))',
              'render(engine="pt", res=(1280,720), spp=16, tone="agx", strict=false)']
    return render("contact_sheet", lines)


def overview(layout):
    lines = [to_jolt("glb/" + p["asset"].replace(".fbx", ".glb"), p["position"]["x"], p["position"]["y"],
                     p["position"]["z"], p["yaw"], f"p{i}") for i, p in enumerate(layout["placements"])]
    lines += ['ground = box(300,300,0.1, z0=-0.32) | mat("ground", base=(0.30,0.31,0.30), rough=0.95)',
              'rig = env("clear_day_sky", sun_el=44, sun_az=-60) + sun_light("sun", az=-60, el=46, power=4.0, temp=5200)']
    cams = {"street_overview": ((-3.0, 13.0, -13.0), (1.0, 1.5, 28.0), 48),
            "street_bus_stop": ((-3.0, 2.6, 17.0), (5.2, 1.5, 29.0), 55)}
    out = {}
    for name, (eye, target, fov) in cams.items():
        pos = (-eye[0], -eye[2], eye[1])
        aim = (-target[0], -target[2], target[1])
        out[name] = render(name, lines + [f"cam = camera(fov={fov}, pos={pos}, target={aim})",
                                          'render(engine="fast", res=(1280,720), tone="agx", strict=false)'])
    return out


def main():
    start = time.time()
    for folder in (GLB, SVG, REPORTS, ART):
        folder.mkdir(parents=True, exist_ok=True)
    results = build_modules()
    sculta_seconds = time.time() - start
    convert(results)
    build_colliders(results)
    layout = make_layout()
    (ART / "layout.json").write_text(json.dumps(layout, indent=1) + "\n", encoding="utf-8", newline="\n")
    materials = {}
    for name, color, rest in re.findall(r'mat\("(tt_\w+)", color=\(([^)]*)\)(.*)\)$', COMMON, re.M):
        entry = {"name": name, "srgb": [float(v) for v in color.split(",")], "metallic": 0.0, "roughness": 0.5, "alpha": 1.0}
        for key in ("metallic", "roughness", "alpha"):
            found = re.search(key + r"=([\d.]+)", rest)
            if found:
                entry[key] = float(found.group(1))
        glow = re.search(r"emissive=\(([^)]*)\)", rest)
        if glow:
            entry["emissive_srgb"] = [float(v) for v in glow.group(1).split(",")]
        materials[name] = entry
    manifest = {
        "slice": "street", "generator": "ASSET_PIPELINE_RECIPES/street/build.py",
        "provenance": "Procedural geometry authored as Sculta-Pipe scripts in this repo; no external models or textures.",
        "assets": [{"file": f"{n}.fbx", "sha256": hashlib.sha256((ART / f"{n}.fbx").read_bytes()).hexdigest(),
                    "bytes": (ART / f"{n}.fbx").stat().st_size, "tris": r["tris"], "collider_file": r.get("collider_file"), "collider_tris": r.get("collider_tris", 0),
                    "size_unity_xyz_m": r["size_unity_m"], "ucx_hulls": r.get("ucx_hulls", 0)} for n, r in results.items()],
        "materials": list(materials.values()), "layout": "layout.json",
    }
    (ART / "manifest.json").write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8", newline="\n")
    renders = {"contact_sheet": contact_sheet(), **overview(layout)}
    tris = sum(results[p["asset"][:-4]]["tris"] for p in layout["placements"])
    summary = {"modules": results, "renders": renders, "placements": len(layout["placements"]),
               "assembled_tris": tris, "seconds_sculta": round(sculta_seconds, 2), "seconds_total": round(time.time() - start, 2)}
    (REPORTS / "build_summary.json").write_text(json.dumps(summary, indent=1) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps(summary, indent=1))


if __name__ == "__main__":
    main()
