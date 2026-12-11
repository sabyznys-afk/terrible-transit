"""Rebuild the 14.5 m city bus: layout JSON -> Sculta -> Hullyeah -> Blender -> FBX + manifest.

python ASSET_PIPELINE_RECIPES/city_bus_14m5/build.py
"""
import hashlib
import json
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
sys.path.insert(0, str(REPO / "Tools" / "AssetPipeline"))
import wn_env  # noqa: E402

OUT = REPO / "Game/Assets/Art/WN/CityBus14"
REPORTS = REPO / "Reports/asset_pipeline/city_bus_14m5"
TMP = wn_env.TOOLCHAIN / "tmp" / "city_bus_14m5"


def run(command):
    done = subprocess.run([str(c) for c in command], cwd=REPO, env=wn_env.env(), capture_output=True, text=True, encoding="utf-8", errors="replace")
    if done.returncode:
        raise SystemExit(f"FAILED ({done.returncode}): {command}\n{done.stdout[-2000:]}\n{done.stderr[-3000:]}")
    return done


def main():
    for folder in (OUT, REPORTS, TMP):
        folder.mkdir(parents=True, exist_ok=True)
    run([sys.executable, HERE / "gen.py"])
    sculta, hullyeah = wn_env.binary("sculta"), wn_env.binary("hullyeah")
    run([sculta, "eval", "--scene", "--strict", "--out", TMP / "bus.glb", HERE / "city_bus.sculta"])
    run([sculta, "eval", "--scene", "--strict", "--out", TMP / "collision.glb", HERE / "collision.sculta"])
    run([hullyeah, "eval", "-e", f'a = load("{(TMP / "bus.glb").as_posix()}") | weld(preserve_parts=true) | lod(0.45, 0.2)\nassert watertight', "--glb", TMP / "lod.glb"])
    run([hullyeah, "eval", "-e", f'a = load("{(TMP / "collision.glb").as_posix()}") | weld(preserve_parts=true) | decompose(per_part=true, max_hulls=1, max_verts=32)\nassert watertight', "--glb", TMP / "ucx.glb"])

    blender = [wn_env.blender(), "--background", "--factory-startup", "--python-exit-code", "1", "--python"]
    combine = HERE.parent / "bus" / "combine.py"
    run(blender + [combine, "--", TMP / "bus.glb", TMP / "lod.glb", TMP / "ucx.glb", TMP / "combined.glb"])
    run(blender + [HERE / "palette.py", "--", TMP / "combined.glb", TMP / "palette.glb", TMP / "tt_palette.png", REPORTS / "palette.json"])
    fbx = OUT / "TT_CityBus14.fbx"
    run(blender + [REPO / "Tools/AssetPipeline/glb_to_fbx.py", "--", TMP / "palette.glb", fbx, "--report", REPORTS / "fbx_report.json"])
    run(blender + [combine, "--", "--verify", fbx, REPORTS / "fbx_verify.json"])

    nodes = json.loads((REPORTS / "fbx_verify.json").read_text(encoding="utf-8"))["nodes"]
    visible = [x for x in nodes if not x["name"].startswith("UCX_")]
    level = lambda x: 1 if x["name"].endswith("_LOD1") else 2 if x["name"].endswith("_LOD2") else 0
    totals = {f"LOD{i}": sum(x["tris"] for x in visible if level(x) == i) for i in range(3)}
    parts = [x for x in visible if level(x) == 0]
    low = [min(x["min"][i] for x in parts) for i in range(3)]
    high = [max(x["max"][i] for x in parts) for i in range(3)]
    files = [fbx, OUT / "TT_CityBus14_textures" / "TT_CityBus14_tt_palette.png"]
    manifest = {
        "asset": "TT_CityBus14", "stage": "candidate, not production: owner approval of the asset is pending",
        "file": fbx.name, "sha256": hashlib.sha256(fbx.read_bytes()).hexdigest(),
        "files": [{"file": f.relative_to(OUT).as_posix(), "bytes": f.stat().st_size, "sha256": hashlib.sha256(f.read_bytes()).hexdigest()} for f in files],
        "units": "metres", "layout": "Game/Assets/Layout/city_bus_layout.json (positions are generated from it)",
        "bounds_m_zup": {"size": [round(b - a, 4) for a, b in zip(low, high)]},
        "triangles": totals, "parts": len(parts), "colliders": len([x for x in nodes if x["name"].startswith("UCX_")]),
        "materials": ["tt_palette", "tt_palette_glow", "tt_glass"],
        "moving_parts": "door_*_leaf_a/b (hinge pivot), ramp_middle, roof_hatch_lid, wheel_*_tyre/rim (axle), control_<Station>, roof_bag_*, driver_seat",
        "provenance": "Generated from ASSET_PIPELINE_RECIPES/city_bus_14m5 (with the seat prototypes and sign lettering of ../bus). No external models, textures or engine fonts.",
    }
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8")
    print(json.dumps({k: manifest[k] for k in ("bounds_m_zup", "triangles", "parts", "colliders")}, indent=1))


if __name__ == "__main__":
    main()
