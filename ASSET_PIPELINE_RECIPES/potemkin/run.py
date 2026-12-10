"""Potemkin3D in strict free local mode (procedural painter): blockout GLB -> painted GLB -> FBX + PBR maps.

python ASSET_PIPELINE_RECIPES/potemkin/run.py

Needs the upstream clone with node_modules and Playwright Chromium under the toolchain folder. Never configures a
cloud provider; refuses to run when a fal/OpenRouter key variable or an .env file could reach the dev server.
"""
import hashlib
import json
import os
import shutil
import struct
import subprocess
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "Tools" / "AssetPipeline"))
import wn_env  # noqa: E402

REPO = wn_env.REPO
POTEMKIN = wn_env.SRC / "potemkin3D"
REPORTS = REPO / "Reports" / "asset_pipeline" / "potemkin"
UNITY = REPO / "Game" / "Assets" / "Art" / "WN" / "Potemkin"
NAME = "TT_WN_Potemkin_StreetCorner"
KEY_VARS = ("FAL_KEY", "OPENROUTER_API_KEY", "OPENROUTER_API_KEY_FILE", "LOCAL_MODEL_URL")


def guard():
    """Fail closed: no paid credential may be visible (names only are reported, never values)."""
    found = [k for k in os.environ if k.upper() in KEY_VARS or k.upper().startswith(("FAL_", "OPENROUTER_"))]
    found += [p.name for p in POTEMKIN.glob(".env*") if p.name != ".env.example"]
    if found:
        raise SystemExit(f"refusing to run, remove first: {found}")
    workflow = json.loads((HERE / "workflow.json").read_text(encoding="utf-8"))
    assert workflow["allowPaid"] is False
    for step in workflow["steps"]:
        opts = step.get("options") or {}
        assert opts.get("provider", "local") == "local" and opts.get("providerFallback", "none") == "none", step
        assert opts.get("localBackend", "procedural") == "procedural" and not opts.get("localTail"), step
        if step["op"] == "run":
            assert opts["check"] is False and opts["checkPlanes"] is False and opts["nameParts"] is False, step
        if step["op"] == "pbr":
            assert opts["mode"] == "intrinsic", step
    return workflow


def node_env():
    # Windows: with default pool sizes Vite 8 / Rolldown stalled at 0% CPU on this machine; larger pools got it through.
    return {**wn_env.env(), "UV_THREADPOOL_SIZE": "64", "ROLLDOWN_WORKER_THREADS": "32",
            "ROLLDOWN_MAX_BLOCKING_THREADS": "64"}


def warm_vite():
    """The first dependency pre-bundle outlives the 30 s page timeout; do it once, up front (takes minutes)."""
    if not (POTEMKIN / "node_modules" / ".vite" / "deps").is_dir():
        subprocess.run(["node", "node_modules/vite/bin/vite.js", "optimize"], cwd=POTEMKIN, env=node_env(),
                       check=True, timeout=1500)


def cli(*args):
    done = subprocess.run(["node", "automation/cli.mjs", *args, "--json"], cwd=POTEMKIN, env=node_env(),
                          capture_output=True, text=True, encoding="utf-8")
    if not done.stdout.strip():
        raise SystemExit(f"cli {args[0]} gave no output: {done.stderr[-2000:]}")
    return json.loads(done.stdout.strip().splitlines()[-1]), done.returncode


def read_glb(path):
    data = path.read_bytes()
    length = struct.unpack_from("<I", data, 12)[0]
    doc = json.loads(data[20:20 + length])
    return doc, data[28 + length:]


def accessor(doc, blob, index):
    a = doc["accessors"][index]
    view = doc["bufferViews"][a["bufferView"]]
    fmt = {5121: "B", 5123: "H", 5125: "I", 5126: "f"}[a["componentType"]]
    width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    stride = view.get("byteStride") or struct.calcsize(fmt) * width
    start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
    return [struct.unpack_from(f"<{width}{fmt}", blob, start + i * stride) for i in range(a["count"])]


def transform(node, p):
    if "matrix" in node:
        m = node["matrix"]
        return tuple(m[r] * p[0] + m[4 + r] * p[1] + m[8 + r] * p[2] + m[12 + r] for r in range(3))
    x, y, z = (p[i] * node.get("scale", [1, 1, 1])[i] for i in range(3))
    qx, qy, qz, qw = node.get("rotation", [0, 0, 0, 1])
    tx, ty, tz = 2 * (qy * z - qz * y), 2 * (qz * x - qx * z), 2 * (qx * y - qy * x)
    rotated = (x + qw * tx + qy * tz - qz * ty, y + qw * ty + qz * tx - qx * tz, z + qw * tz + qx * ty - qy * tx)
    return tuple(rotated[i] + node.get("translation", [0, 0, 0])[i] for i in range(3))


def triangles(path):
    """World-space triangles as sorted corner tuples rounded to 0.1 mm."""
    doc, blob = read_glb(path)
    out = []

    def walk(index, chain):
        node = doc["nodes"][index]
        chain = [node] + chain
        if "mesh" in node:
            for prim in doc["meshes"][node["mesh"]]["primitives"]:
                points = accessor(doc, blob, prim["attributes"]["POSITION"])
                for n in chain:
                    points = [transform(n, p) for p in points]
                order = ([i[0] for i in accessor(doc, blob, prim["indices"])]
                         if "indices" in prim else range(len(points)))
                order = list(order)
                for i in range(0, len(order), 3):
                    out.append(tuple(sorted(tuple(round(c, 4) + 0.0 for c in points[j]) for j in order[i:i + 3])))
        for child in node.get("children", []):
            walk(child, chain)

    for root in doc["scenes"][doc.get("scene", 0)]["nodes"]:
        walk(root, [])
    return sorted(out)


def describe(tris):
    points = [p for t in tris for p in t]
    return {"triangles": len(tris), "min": [min(p[i] for p in points) for i in range(3)],
            "max": [max(p[i] for p in points) for i in range(3)]}


def extract_maps(glb, folder):
    doc, blob = read_glb(glb)
    material = doc["materials"][0]
    pbr = material["pbrMetallicRoughness"]
    wanted = {"base_color": pbr.get("baseColorTexture"), "normal": material.get("normalTexture"),
              "orm": pbr.get("metallicRoughnessTexture")}
    names, occlusion = {}, material.get("occlusionTexture")
    for kind, info in wanted.items():
        image = doc["images"][doc["textures"][info["index"]]["source"]]
        view = doc["bufferViews"][image["bufferView"]]
        start = view.get("byteOffset", 0)
        payload = blob[start:start + view["byteLength"]]
        assert payload[:8] == b"\x89PNG\r\n\x1a\n", kind
        names[kind] = f"{NAME}_{kind}.png"
        (folder / names[kind]).write_bytes(payload)
    size = {k: list(struct.unpack_from(">II", (folder / v).read_bytes(), 16)) for k, v in names.items()}
    return names, size, bool(occlusion) and occlusion["index"] == wanted["orm"]["index"]


def main():
    workflow = guard()
    run_id = "tt_wn_potemkin_" + time.strftime("%Y%m%d_%H%M%S")
    next(s for s in workflow["steps"] if s["op"] == "run")["saveAs"] = run_id
    REPORTS.mkdir(parents=True, exist_ok=True)
    blockout = REPORTS / "street_corner_blockout.glb"
    subprocess.run([wn_env.binary("sculta"), "eval", "--scene", "--out", str(blockout),
                    str(HERE / "street_corner.sculta")], check=True, env=wn_env.env(), capture_output=True)
    sample = POTEMKIN / "samples" / "tt_wn_potemkin"
    sample.mkdir(exist_ok=True)
    shutil.copyfile(blockout, sample / "street_corner.glb")
    resolved = REPORTS / "workflow_resolved.json"
    resolved.write_text(json.dumps(workflow, indent=1) + "\n", encoding="utf-8")

    warm_vite()
    doctor, _ = cli("doctor")
    (REPORTS / "doctor.json").write_text(json.dumps(doctor, indent=1) + "\n", encoding="utf-8")
    check, code = cli("workflow-check", "--input", "@" + str(resolved))
    (REPORTS / "workflow_check.json").write_text(json.dumps(check, indent=1) + "\n", encoding="utf-8")
    if code or check["data"]["paidOperations"] != []:
        raise SystemExit(f"workflow-check failed or found paid steps: {check}")

    output = wn_env.TOOLCHAIN / "tmp" / run_id / "out"
    started = time.time()
    done = subprocess.run(["node", str(HERE / "drive.mjs"), str(POTEMKIN), str(resolved), str(output)],
                          env=node_env(), capture_output=True, text=True, encoding="utf-8")
    seconds = round(time.time() - started, 1)
    shutil.copyfile(output / "events.ndjson", REPORTS / "job_events.ndjson")
    if done.returncode:
        raise SystemExit(f"workflow failed after {seconds} s: {done.stderr[-1500:]}")
    shutil.copyfile(output / "results.json", REPORTS / "results.json")

    for pattern in ("before_*.png", "after_*.png"):
        for png in output.glob(pattern):
            shutil.copyfile(png, REPORTS / png.name)
    painted = REPORTS / "street_corner_potemkin.glb"
    shutil.copyfile(output / painted.name, painted)

    UNITY.mkdir(parents=True, exist_ok=True)
    maps, sizes, ao_in_orm = extract_maps(painted, UNITY)
    work = wn_env.TOOLCHAIN / "tmp" / run_id
    fbx_report = REPORTS / "fbx_report.json"
    subprocess.run([wn_env.blender(), "--background", "--factory-startup", "--python",
                    str(REPO / "Tools" / "AssetPipeline" / "glb_to_fbx.py"), "--", str(painted),
                    str(work / f"{NAME}.fbx"), "--report", str(fbx_report)],
                   check=True, env=wn_env.env(), capture_output=True)
    shutil.copyfile(work / f"{NAME}.fbx", UNITY / f"{NAME}.fbx")
    fbx = json.loads(fbx_report.read_text(encoding="utf-8"))

    before, after = triangles(blockout), triangles(painted)
    fidelity = {"space": "glTF Y-up metres, corners rounded to 0.1 mm", "before": describe(before),
                "after": describe(after), "identical_triangle_positions": before == after,
                "fbx_triangles": fbx["total_tris"], "fbx_bounds_m_zup": fbx["bounds_m_zup"]}
    (REPORTS / "validation.json").write_text(json.dumps({
        "run_id": run_id, "job_seconds_wall": seconds, "geometry": fidelity, "texture_sizes": sizes,
        "ao_packed_in_orm_red": ao_in_orm, "paid_operations": check["data"]["paidOperations"],
    }, indent=1) + "\n", encoding="utf-8")

    files = [f"{NAME}.fbx", *maps.values()]
    (UNITY / "manifest.json").write_text(json.dumps({
        "asset": NAME, "status": "pipeline test asset; placeholder-quality texture, not for shipping art",
        "tool": "Potemkin3D 0.2.0, localBackend=procedural (no AI model); geometry from Sculta 0.4.6",
        "mesh": f"{NAME}.fbx", "base_color": maps["base_color"], "normal": maps["normal"], "orm": maps["orm"],
        "color_space": {"base_color": "sRGB", "normal": "linear, OpenGL +Y", "orm": "linear"},
        "orm_channels": {"r": "ambient occlusion" if ao_in_orm else "unused", "g": "roughness", "b": "metalness"},
        "source": "ASSET_PIPELINE_RECIPES/potemkin/street_corner.sculta",
        "sha256": {f: hashlib.sha256((UNITY / f).read_bytes()).hexdigest() for f in files},
    }, indent=1) + "\n", encoding="utf-8")
    print(json.dumps({"run_id": run_id, "seconds": seconds, "geometry": fidelity}))


if __name__ == "__main__":
    main()
