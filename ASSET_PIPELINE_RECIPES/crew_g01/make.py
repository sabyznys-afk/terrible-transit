"""The eight G01 crew members: the passengers' skeleton, object names, blend shapes and clips; own palettes.

blender --background --factory-startup --python-exit-code 1 --python make.py -- OUT_DIR REPORT.json
Run through build.py, which also writes the manifest.  The clips are passenger_anims.fbx of the passengers recipe.
"""
import importlib.util
import json
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
PASSENGERS = HERE.parent / "passengers_g01"
sys.path[:0] = [str(PASSENGERS), str(HERE)]
spec = importlib.util.spec_from_file_location("passengers_make", PASSENGERS / "make.py")
pm = importlib.util.module_from_spec(spec)
spec.loader.exec_module(pm)
import crew_cast  # noqa: E402


def main():
    out = Path(sys.argv[sys.argv.index("--") + 1])
    report_path = Path(sys.argv[sys.argv.index("--") + 2])
    out.mkdir(parents=True, exist_ok=True)
    pm.clear_cells()
    report = {"characters": {}}
    for name, a in crew_cast.CREW.items():          # one shared palette: cells are registered as the figures are built
        pm.cell(f"skin{a['skin']}", pm.SKIN[a["skin"]])
    for name, a in crew_cast.CREW.items():
        entry = pm.character(name, a, out)
        entry.update(role=a["role"], role_name=crew_cast.ROLES[a["role"]][0], role_colour=crew_cast.ROLES[a["role"]][1])
        report["characters"][name] = entry
    pm.fresh()
    report["palettes"] = pm.palettes(out, "crew_palette_")
    report["palette_cells"] = len(pm.CELLS)
    report_path.write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")


main()
