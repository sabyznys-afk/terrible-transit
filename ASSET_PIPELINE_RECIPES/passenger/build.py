"""Rebuild the passenger: Sculta mesh -> BoneDry rig/skin/clips -> hierarchy fix -> FBX -> verify -> previews.

python ASSET_PIPELINE_RECIPES/passenger/build.py
Needs the wrong-nebula toolchain (see Tools/AssetPipeline/wn_env.py), Blender 5.3 and ffmpeg.
"""
import json
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
sys.path.insert(0, str(REPO / "Tools" / "AssetPipeline"))
import wn_env  # noqa: E402

REPORTS = REPO / "Reports" / "asset_pipeline" / "passenger"
FINAL = REPO / "Game" / "Assets" / "Art" / "WN" / "Passenger"
GROUPS = {"back": ["backpack"], "face": ["head", "hair", "eyes"], "upper": ["jacket", "hands"], "lower": ["trousers", "shoes"]}
timings = {}


def run(step, args, cwd=REPORTS):
    start = time.perf_counter()
    result = subprocess.run([str(a) for a in args], cwd=cwd, env=wn_env.env(), capture_output=True,
                            text=True, encoding="utf-8", errors="replace")
    timings[step] = round(time.perf_counter() - start, 2)
    if result.returncode:
        sys.exit(f"{step} failed ({result.returncode}):\n{result.stdout[-4000:]}\n{result.stderr[-4000:]}")
    return result.stdout


def blender(step, script, *args):
    return run(step, [wn_env.blender(), "--background", "--factory-startup", "--python-exit-code", "1",
                      "--python", script, "--", *args])


REPORTS.mkdir(parents=True, exist_ok=True)
FINAL.mkdir(parents=True, exist_ok=True)
for name in ("passenger.sculta", "passenger.bd", "preview.jolt"):
    shutil.copyfile(HERE / name, REPORTS / name)

# 1. Sculta: whole body (lint + preview) and one GLB per skin binding group
sculta = wn_env.binary("sculta")
lint = run("sculta_body", [sculta, "eval", "--scene", "--critique", "--render", "sculta_body.png", "--size", "800", "passenger.sculta"])
(REPORTS / "sculta_lint.txt").write_text("\n".join(l for l in lint.splitlines() if not l.startswith(("OK [", "diff:"))) + "\n", encoding="utf-8")
source = (HERE / "passenger.sculta").read_text(encoding="utf-8")
parts = [p for group in GROUPS.values() for p in group]
for group, keep in GROUPS.items():
    script = REPORTS / f"_{group}.sculta"
    script.write_text(source + "".join(f'del("{p}")\n' for p in parts if p not in keep), encoding="utf-8")
    run(f"sculta_{group}", [sculta, "eval", "--scene", "--out", f"group_{group}.glb", script.name])
    script.unlink()

# 2. BoneDry: strict lint (exit 2 on any finding), Unity export with both clips, contact sheet
bonedry = wn_env.binary("bonedry")
summary = json.loads(run("bonedry", [bonedry, "eval", "--strict", "--deny-warnings", "--json", "--out", "passenger.unity.glb",
                                     "--out", "bonedry_walk_sheet.png", "passenger.bd"]))
script = (HERE / "passenger.bd").read_text(encoding="utf-8")
for clip in ("idle", "walk"):  # pack_clips applies one lint config, so lint each clip on its own as well
    (REPORTS / "_lint.bd").write_text(script + "linted = " + clip + chr(10), encoding="utf-8")
    run(f"bonedry_lint_{clip}", [bonedry, "eval", "--strict", "--deny-warnings", "_lint.bd"])
(REPORTS / "_lint.bd").unlink()
(REPORTS / "bonedry_eval.json").write_text(json.dumps(summary, indent=1) + "\n", encoding="utf-8")

# 3. hierarchy fix, FBX, independent verification
run("fix_hierarchy", [sys.executable, HERE / "fix_hierarchy.py", "passenger.unity.glb", "passenger_hier.glb", "hierarchy_report.json"])
blender("fbx", HERE / "convert_fbx.py", REPORTS / "passenger_hier.glb", FINAL / "passenger.fbx",
        "--report", REPORTS / "fbx_convert_report.json", "--anim")
with tempfile.TemporaryDirectory() as frames:
    blender("verify", HERE / "verify_fbx.py", FINAL / "passenger.fbx", REPORTS / "fbx_verify.json", frames)
    for clip in ("walk", "idle"):
        inputs = []
        for view in ("side", "front"):
            inputs += ["-framerate", "1", "-i", Path(frames) / f"{clip}_{view}_%d.png"]
        run(f"sheet_{clip}", ["ffmpeg", "-y", "-loglevel", "error", *inputs, "-filter_complex",
                              "[0:v]tile=8x1[a];[1:v]tile=8x1[b];[a][b]vstack", "-frames:v", "1", f"{clip}_sheet.png"])

# 4. Jolteon preview preset
run("jolteon", [wn_env.binary("jolteon"), "eval", "preview.jolt", "--out", "preview_jolteon.png"])
for name in ("passenger.sculta", "passenger.bd", "preview.jolt", *(f"group_{g}.glb" for g in GROUPS)):
    (REPORTS / name).unlink()

# 5. manifest with the values Unity validation should see
verify = json.loads((REPORTS / "fbx_verify.json").read_text(encoding="utf-8"))
avatar = json.loads((REPORTS / "passenger.unity_avatar.json").read_text(encoding="utf-8"))
mapping = dict(avatar["human_body_bones"], LeftHand="hand_L", RightHand="hand_R")  # BoneDry's map has no hands
body = verify["skin"][0]
clips = {kind: next(c for c in verify["clips"] if kind in c["action"]) for kind in ("idle", "walk")}
manifest = {
    "asset": "passenger", "file": "passenger.fbx",
    "provenance": "Original model, rig and clips generated from ASSET_PIPELINE_RECIPES/passenger with Sculta and BoneDry; no third-party model, texture or motion data.",
    "expected": {
        "evidence": "measured in Blender by re-importing the FBX; not yet checked in Unity",
        "skinned_mesh": body["mesh"], "triangles": body["tris"], "material_slots": body["materials"],
        "bone_count": verify["bone_count"], "root_bone": "pelvis",
        "height_m": round(verify["rest_bounds_m"]["max"][2] - verify["rest_bounds_m"]["min"][2], 3),
        "faces_unity_axis": "+Z",
        "clips": {kind: {"name_contains": kind, "fbx_take": c["action"].split("|", 1)[1], "length_s": c["length_s"], "fps": c["fps"], "loop": True,
                         "root_motion": "in place"} for kind, c in clips.items()},
        "walk_nominal_speed_mps": avatar["root_motion"]["declared_speed_mps"],
        "walk_moving_bone": {"name": "foot_L", "min_travel_m": round(clips["walk"]["bone_travel_m"]["foot_L"] * 0.9, 2),
                             "measured_travel_m": clips["walk"]["bone_travel_m"]["foot_L"]},
    },
    "humanoid_mapping": mapping,
    "humanoid_note": "All 15 bones Unity requires for a Humanoid avatar are listed; no neck, shoulders, toes or fingers. Rest pose is an A-pose. Generic rig import also works.",
}
(FINAL / "manifest.json").write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8")
(REPORTS / "timings_s.json").write_text(json.dumps(timings, indent=1) + "\n", encoding="utf-8")
print(json.dumps({"checks": verify["checks"], "timings_s": timings}, indent=1))
