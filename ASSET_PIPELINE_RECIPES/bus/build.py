"""Reproduce the whole bus package: Sculta -> Hullyeah -> Jolteon (one Goal Planner request) -> FBX.

python ASSET_PIPELINE_RECIPES/bus/build.py
Needs the wrong-nebula release binaries (TT_TOOLCHAIN), Blender (BLENDER_EXE) and ffmpeg.
"""
import hashlib
import json
import re
import struct
import subprocess
import sys
import time
from collections import Counter
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
sys.path.insert(0, str(REPO / "Tools" / "AssetPipeline"))
import wn_env  # noqa: E402

REPORTS = REPO / "Reports" / "asset_pipeline" / "bus"
RUN = REPORTS / "planner"
OUT = REPO / "Game" / "Assets" / "Art" / "WN" / "Bus"
PROPS = ("seat", "driver_seat", "steering_wheel", "validator")


def text(name):
    return (HERE / name).read_text(encoding="utf-8")


def sha256(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def run(command, log=None):
    done = subprocess.run([str(c) for c in command], cwd=REPO, env=wn_env.env(), capture_output=True,
                          text=True, encoding="utf-8", errors="replace")
    if done.returncode and log is None:
        raise SystemExit(f"FAILED ({done.returncode}): {command}\n{done.stdout[-3000:]}\n{done.stderr[-3000:]}")
    return done


def request():
    """The one planner request: every product and its dependencies."""
    def sculpt(code, files, size=None):
        args = {"code": code, "scene": True, "strict": True, "out": list(files.values())}
        if size:
            args["size"] = size
        return {"engine": "sculta", "calls": [{"tool": "eval", "args": args}], "output": files}

    views = json.loads(text("views.json"))
    props = text("props.sculta")
    products = {
        "bus": sculpt(props + text("bus.sculta"),
                      {"glb": "bus.glb", "png": "bus_preview.png", "svg": "bus_blueprint.svg"}, 1400),
        "collision": sculpt(text("collision.sculta"), {"glb": "collision.glb"}),
        "lod": {"engine": "hullyeah", "output": "bus_lod.glb", "code":
                'a = load("${bus:glb}") | weld(preserve_parts=true) | lod(0.5, 0.25)\nassert watertight'},
        "ucx": {"engine": "hullyeah", "output": "ucx.glb", "code":
                'a = load("${collision}") | weld(preserve_parts=true) | decompose(per_part=true, max_hulls=1, max_verts=32)\n'
                'assert watertight'},
    }
    for kind, cameras in views.items():
        preset = text(f"{kind}.jolt").replace("${bus}", "${bus:glb}")
        for view, camera in cameras.items():
            lines = [f"cam = {camera}" if line.startswith("cam = ") else line for line in preset.splitlines()]
            products[f"{kind}_{view}"] = {"engine": "jolteon", "output": f"{kind}_{view}.png", "code": "\n".join(lines)}
    for prop in PROPS:
        products[f"model_{prop}"] = sculpt(props + text(f"prop_{prop}.sculta"), {"glb": f"prop_{prop}.glb"})
        products[f"prop_{prop}"] = {"engine": "jolteon", "output": f"prop_{prop}.png",
                                    "code": text("prop.jolt").replace("${prop}", "${model_%s}" % prop)}
    goals = [g for g in products if g != "collision" and not g.startswith("model_")]
    return {"goals": goals, "products": products}


def sheet(files, columns, target):
    """Tile equally sized PNGs into one contact sheet."""
    width, height = struct.unpack(">II", files[0].read_bytes()[16:24])
    layout = "|".join(f"{(i % columns) * width}_{(i // columns) * height}" for i in range(len(files)))
    command = ["ffmpeg", "-y", "-loglevel", "error"]
    for path in files:
        command += ["-i", path]
    run(command + ["-filter_complex", f"xstack=inputs={len(files)}:layout={layout}:fill=black", "-frames:v", "1", target])


def lod_renders(model):
    """Jolteon --strict renders of the final combined model at each LOD, far and close."""
    results, frames = {}, []
    cameras = {"far": "camera(fov=28, pos=(-12.5,-16.5,4.6), target=(0,-0.6,1.3))",
               "close": "camera(fov=35, pos=(-4.6,-6.9,1.5), target=(-1.0,-3.6,0.9))"}
    for name, camera in cameras.items():
        for lod in (0, 1, 2):
            lines = text("exterior.jolt").replace("${bus}", model.as_posix()).splitlines()
            lines = [f"cam = {camera}" if x.startswith("cam = ") else x for x in lines]
            lines = [x.replace("strict=true", f"lod={lod}, strict=true") for x in lines
                     if not x.startswith("ground_plane")]
            if name == "close":  # the body is cut by the frame on purpose; the front wheel is the subject
                at = next(i for i, x in enumerate(lines) if x.startswith("rig = "))
                lines[at:at] = [f"{body} | hero(false)" for body in ("body_lower", "body_upper")]
                lines[at:at] = ["wheel_fr_tyre | hero(true)"]
            script = wn_env.TOOLCHAIN / "tmp" / f"bus_lod_{name}{lod}.jolt"
            script.write_text("\n".join(lines) + "\n", encoding="utf-8")
            png = REPORTS / f"_{name}{lod}.png"
            done = run([wn_env.binary("jolteon"), "eval", script, "--out", png], log=True)
            first = done.stdout.splitlines()[0] if done.stdout else done.stderr[:300]
            results[f"{name}_LOD{lod}"] = "PASS" if "strict=PASS" in first else first
            if png.is_file():
                frames.append(png)
    if len(frames) == 6:
        sheet(frames, 3, REPORTS / "lod_compare.png")
    for png in frames:
        png.unlink()
    return results


def slim_svg(path):
    """Sculta writes one <line> per face edge; drop duplicates and pack each run into one <path>."""
    plain = r'<line x1="([\d.-]+)" y1="([\d.-]+)" x2="([\d.-]+)" y2="([\d.-]+)"/>'
    seen = set()

    def pack(run_match):
        segments = []
        for segment in re.findall(plain, run_match.group(0)):
            if segment not in seen:
                seen.add(segment)
                segments.append("M{} {}L{} {}".format(*segment))
        return f'<path fill="none" d="{"".join(segments)}"/>\n' if segments else ""

    path.write_text(re.sub(rf"(?:{plain}\s*)+", pack, path.read_text(encoding="utf-8")), encoding="utf-8")


def compare(source, conditioned):
    """Before/after numbers of the Hullyeah pass, read from the two GLB files."""
    def stats(path):
        doc = glb_json(path)

        def count(mesh):
            return sum(doc["accessors"][p["indices"]]["count"] // 3 for p in doc["meshes"][mesh]["primitives"])

        nodes = {n["name"]: n for n in doc["nodes"] if "mesh" in n}
        return {"tris": {k: count(v["mesh"]) for k, v in nodes.items()},
                "unique_meshes": len({v["mesh"] for v in nodes.values()}),
                "nodes_with_pivot_offset": sum("translation" in v for v in nodes.values()),
                "materials": sorted(m["name"] for m in doc["materials"])}

    before, after = stats(source), stats(conditioned)
    levels = {name: {k: v for k, v in after["tris"].items() if k.endswith(name) and not k.startswith("UCX_")}
              for name in ("_LOD1", "_LOD2")}
    lod0 = {k: after["tris"][k] for k in before["tris"] if k in after["tris"]}
    return {"part_names_kept": len(lod0), "part_names_before": len(before["tris"]),
            "materials_kept": sorted(set(before["materials"]) & set(after["materials"])) == before["materials"],
            "tris_before": sum(before["tris"].values()), "tris_after_weld_lod0": sum(lod0.values()),
            "tris_hullyeah_lod1": sum(levels["_LOD1"].values()), "tris_hullyeah_lod2": sum(levels["_LOD2"].values()),
            "unique_meshes": [before["unique_meshes"], len({k for k in lod0})],
            "nodes_with_pivot_offset": [before["nodes_with_pivot_offset"], after["nodes_with_pivot_offset"]],
            "per_part": {k: [before["tris"][k], lod0.get(k), levels["_LOD1"].get(k + "_LOD1"),
                             levels["_LOD2"].get(k + "_LOD2")] for k in before["tris"]}}


def glb_json(path):
    data = Path(path).read_bytes()
    return json.loads(data[20:20 + struct.unpack("<I", data[12:16])[0]])


def main():
    REPORTS.mkdir(parents=True, exist_ok=True)
    OUT.mkdir(parents=True, exist_ok=True)
    seconds = {}
    request_file = HERE / "request.json"
    request_file.write_text(json.dumps(request(), indent=1) + "\n", encoding="utf-8")

    (RUN / "error.json").unlink(missing_ok=True)
    start = time.perf_counter()
    done = run([sys.executable, REPO / "Tools" / "AssetPipeline" / "planner_run.py", request_file, "--out", RUN])
    seconds["planner_chain"] = round(time.perf_counter() - start, 2)
    print(done.stdout.strip())

    slim_svg(RUN / "bus_blueprint.svg")
    comparison = compare(RUN / "bus.glb", RUN / "bus_lod.glb")
    (REPORTS / "hullyeah_compare.json").write_text(json.dumps(comparison, indent=1) + "\n", encoding="utf-8")
    views = json.loads(text("views.json"))
    for kind, columns in (("exterior", 2), ("interior", 2)):
        sheet([RUN / f"{kind}_{view}.png" for view in views[kind]], columns, REPORTS / f"sheet_{kind}.png")
    sheet([RUN / f"prop_{p}.png" for p in PROPS], 4, REPORTS / "sheet_props.png")
    for png in RUN.glob("*.png"):
        if png.name != "bus_preview.png":
            png.unlink()  # kept in the contact sheets

    source = wn_env.TOOLCHAIN / "tmp" / "bus_all.sculta"
    source.write_text(text("props.sculta") + text("bus.sculta"), encoding="utf-8")
    lint = json.loads(run([wn_env.binary("sculta"), "lint", "--json", source], log=True).stdout)
    (REPORTS / "lint.json").write_text(json.dumps(lint, indent=1) + "\n", encoding="utf-8")

    start = time.perf_counter()
    combined = REPORTS / "bus_combined.glb"
    fbx = OUT / "TT_CityBus.fbx"
    blender = [wn_env.blender(), "--background", "--factory-startup", "--python-exit-code", "1", "--python"]
    run(blender + [HERE / "combine.py", "--", RUN / "bus.glb", RUN / "bus_lod.glb", RUN / "ucx.glb", combined])
    run(blender + [REPO / "Tools" / "AssetPipeline" / "glb_to_fbx.py", "--", combined, fbx,
                   "--report", REPORTS / "fbx_report.json"])
    run(blender + [HERE / "combine.py", "--", "--verify", fbx, REPORTS / "fbx_verify.json"])
    seconds["blender_steps"] = round(time.perf_counter() - start, 2)

    renders = lod_renders(combined)
    nodes = json.loads((REPORTS / "fbx_verify.json").read_text(encoding="utf-8"))["nodes"]
    lod_of = {n["name"]: 1 if n["name"].endswith("_LOD1") else 2 if n["name"].endswith("_LOD2") else 0
              for n in nodes if not n["name"].startswith("UCX_")}
    parts = [n for n in nodes if lod_of.get(n["name"]) == 0]
    totals = {f"LOD{i}": sum(n["tris"] for n in nodes if lod_of.get(n["name"]) == i) for i in range(3)}
    totals["UCX"] = sum(n["tris"] for n in nodes if n["name"].startswith("UCX_"))
    by_name = {n["name"]: n for n in nodes}
    source_json = glb_json(RUN / "bus.glb")
    materials = {}
    for m in source_json["materials"]:
        pbr = m.get("pbrMetallicRoughness", {})
        materials[m["name"]] = {"base_color_linear": [round(v, 4) for v in pbr.get("baseColorFactor", [1, 1, 1, 1])],
                                "metallic": pbr.get("metallicFactor", 1), "roughness": pbr.get("roughnessFactor", 1),
                                "emissive_linear": [round(v, 4) for v in m.get("emissiveFactor", [0, 0, 0])],
                                "transparent": m.get("alphaMode") == "BLEND"}
    low = [min(n["min"][i] for n in parts) for i in range(3)]
    high = [max(n["max"][i] for n in parts) for i in range(3)]
    manifest = {
        "asset": "TT_CityBus", "file": fbx.name, "bytes": fbx.stat().st_size, "sha256": sha256(fbx),
        "units": "metres", "authoring_axes": "Z up, front -Y (Unity +Z); doors on the kerb side, driver on the other",
        "bounds_m_zup": {"min": low, "max": high, "size": [round(b - a, 4) for a, b in zip(low, high)]},
        "triangles": totals,
        "lods": "<part> is LOD0; <part>_LOD1 and <part>_LOD2 are the lower levels (some reuse the LOD0 mesh).",
        "colliders": "UCX_* nodes are convex hulls for MeshCollider(convex); do not render them. "
                     "Unity does not create colliders from the prefix by itself.",
        "moving_parts": "door_*_leaf_a/b pivot on the hinge edge; wheel_*_tyre and wheel_*_rim pivot on the axle; "
                        "steering_wheel pivots on its hub (axis tilted 35 degrees about X).",
        "materials": materials,
        "parts": [{"name": n["name"], "tris": n["tris"],
                   "tris_lod1": by_name[n["name"] + "_LOD1"]["tris"], "tris_lod2": by_name[n["name"] + "_LOD2"]["tris"],
                   "size_m": n["size"], "origin_m": n["origin"], "materials": n["materials"]} for n in parts],
        "lod_nodes": sorted(k for k, v in lod_of.items() if v),
        "ucx_nodes": [{"name": n["name"], "tris": n["tris"], "size_m": n["size"], "parent": n["parent"]}
                      for n in nodes if n["name"].startswith("UCX_")],
        "provenance": "Generated from the hand-written sources in ASSET_PIPELINE_RECIPES/bus (no external models or textures).",
    }
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8")
    summary = {"seconds": seconds, "triangles": totals, "lod0_parts": len(parts),
               "lod_nodes": len(manifest["lod_nodes"]), "ucx": len(manifest["ucx_nodes"]),
               "bounds_m": manifest["bounds_m_zup"]["size"], "lod_strict_renders": renders,
               "lint": dict(Counter(f"{f['severity']}:{f['code']}" for f in lint["findings"])),
               "bytes": {p.name: p.stat().st_size for p in sorted([*RUN.glob("*.glb"), combined, fbx])}}
    summary["hullyeah"] = {k: v for k, v in comparison.items() if k != "per_part"}
    (REPORTS / "summary.json").write_text(json.dumps(summary, indent=1) + "\n", encoding="utf-8")
    for big in (combined, RUN / "bus_lod.glb"):
        big.unlink()  # regenerable; their content is in the FBX and hullyeah_compare.json
    print(json.dumps(summary, indent=1))


if __name__ == "__main__":
    main()
