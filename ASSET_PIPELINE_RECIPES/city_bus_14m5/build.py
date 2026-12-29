"""Rebuild a bus (the 14.5 m city bus, the minibus, a coach or the party bus): layout JSON -> colliders (Sculta, Hullyeah) + model (Blender, make.py) -> FBX + manifest.

python ASSET_PIPELINE_RECIPES/city_bus_14m5/build.py [city|city_r2|minibus|regional|highway|party]

"city_r2" is the city bus with a second detail pass (model_r2.py); it writes CityBus14R2 and leaves CityBus14 alone.
"""
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(REPO / "Tools" / "AssetPipeline"))
import wn_env  # noqa: E402

if __name__ == "__main__":
    os.environ["TT_BUS"] = sys.argv[1] if len(sys.argv) > 1 else "city"      # before layout.py reads it; subprocesses inherit it
sys.path.insert(0, str(HERE))
from layout import V  # noqa: E402

OUT = REPO / "Game/Assets/Art/WN" / V["folder"]
REPORTS = REPO / "Reports/asset_pipeline" / V["reports"]
TMP = REPORTS / "work"          # intermediates stay inside the repository tree


def run(command):
    env = wn_env.env()
    env["TT_BUS"] = os.environ.get("TT_BUS", "city")
    env.update(TEMP=str(TMP), TMP=str(TMP))
    done = subprocess.run([str(c) for c in command], cwd=REPO, env=env, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if done.returncode:
        raise SystemExit(f"FAILED ({done.returncode}): {command}\n{done.stdout[-3000:]}\n{done.stderr[-3000:]}")
    return done


def main():
    for folder in (OUT, REPORTS, TMP):
        folder.mkdir(parents=True, exist_ok=True)
    run([sys.executable, HERE / "gen.py"])
    sculta, hullyeah = wn_env.binary("sculta"), wn_env.binary("hullyeah")
    run([sculta, "eval", "--scene", "--strict", "--out", TMP / "collision.glb", HERE / V["sculta"]])
    run([hullyeah, "eval", "-e", f'a = load("{(TMP / "collision.glb").as_posix()}") | weld(preserve_parts=true) | decompose(per_part=true, max_hulls=1, max_verts=32)\nassert watertight', "--glb", TMP / "ucx.glb"])

    blender = [wn_env.blender(), "--background", "--factory-startup", "--python-exit-code", "1", "--python"]
    run(blender + [HERE / "make.py", "--", TMP / "ucx.glb", OUT, REPORTS])
    fbx = OUT / (V["asset"] + ".fbx")
    run([sys.executable, REPO / "Tools" / "AssetPipeline" / "scrub_local_paths.py", fbx])      # before the checksums are written
    run(blender + [HERE.parent / "bus" / "combine.py", "--", "--verify", fbx, REPORTS / "fbx_verify.json"])

    if "baseline" in V:          # a variant: verify.py holds it to the FBX of the bus it stands in for, as that file is now
        (REPORTS / "baseline").mkdir(exist_ok=True)
        run(blender + [HERE.parent / "bus" / "combine.py", "--", "--verify", OUT.parent / V["baseline"], REPORTS / "baseline/fbx_verify.json"])

    nodes = json.loads((REPORTS / "fbx_verify.json").read_text(encoding="utf-8"))["nodes"]
    visible = [x for x in nodes if not x["name"].startswith("UCX_")]
    level = lambda x: 1 if x["name"].endswith("_LOD1") else 2 if x["name"].endswith("_LOD2") else 0
    totals = {f"LOD{i}": sum(x["tris"] for x in visible if level(x) == i) for i in range(3)}
    parts = [x for x in visible if level(x) == 0]
    low = [min(x["min"][i] for x in parts) for i in range(3)]
    high = [max(x["max"][i] for x in parts) for i in range(3)]
    files = [fbx, OUT / (V["asset"] + "_textures") / (V["asset"] + "_tt_palette.png")]
    damaged = {f"LOD{i}": sum(x["tris"] for x in visible if level(x) == i and x["name"].startswith("damage_")) for i in range(3)}
    manifest = {
        "asset": V["asset"], "stage": "benchmark candidate, not production: owner approval of the asset is pending",
        "file": fbx.name, "sha256": hashlib.sha256(fbx.read_bytes()).hexdigest(),
        "files": [{"file": f.relative_to(OUT).as_posix(), "bytes": f.stat().st_size, "sha256": hashlib.sha256(f.read_bytes()).hexdigest()} for f in files],
        "units": "metres", "layout": f"Game/Assets/Layout/{V['layout']} (positions are generated from it)",
        "bounds_m_zup": {"size": [round(b - a, 4) for a, b in zip(low, high)]},
        "triangles": totals, "parts": len(parts), "colliders": len([x for x in nodes if x["name"].startswith("UCX_")]),
        "materials": ["tt_palette", "tt_palette_glow", "tt_glass"],
        "number_plate": V["plate"],
        "damage_states": "hidden by default, shown by BusDamageView from the bus's health: damage_light, damage_heavy (+ damage_heavy_bumper_rear replaces bumper_rear), "
                         "damage_wrecked (+ damage_wrecked_bumper_front replaces bumper_front); each state adds to the one before. The counts in triangles include them.",
        "damage_triangles": damaged,
        "moving_parts": "door_*_leaf_a/b (hinge pivot), ramp_middle, roof_hatch_lid, wheel_*_tyre/rim (axle), control_<Station>, roof_bag_*, driver_seat",
        "provenance": "Generated from ASSET_PIPELINE_RECIPES/city_bus_14m5 (Blender; colliders by Sculta and Hullyeah). "
                      "Own stroke lettering. No external models, textures, engine fonts or AI generation.",
    }
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8", newline="\n")
    done = run([sys.executable, HERE / "verify.py"])
    print(done.stdout)
    print(json.dumps({k: manifest[k] for k in ("bounds_m_zup", "triangles", "parts", "colliders")}, indent=1))


if __name__ == "__main__":
    os.chdir(REPO)
    main()
