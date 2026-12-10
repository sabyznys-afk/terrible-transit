"""Write a "sha256" map of every FBX and PNG into Game/Assets/Art/WN/<Slice>/manifest.json.

python Tools/AssetPipeline/seal_manifest.py Passenger Rocks

Run after a recipe rebuilds assets; verify_toolchain.py then checks the files against the map.
"""
import hashlib
import json
import sys

import wn_env

for name in sys.argv[1:]:
    folder = wn_env.REPO / "Game" / "Assets" / "Art" / "WN" / name
    path = folder / "manifest.json"
    manifest = json.loads(path.read_text(encoding="utf-8"))
    manifest["sha256"] = {f.relative_to(folder).as_posix(): hashlib.sha256(f.read_bytes()).hexdigest()
                          for f in sorted(folder.rglob("*")) if f.suffix.lower() in (".fbx", ".png")}
    path.write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8", newline="\n")
    print(f"{name}: {len(manifest['sha256'])} checksums")
