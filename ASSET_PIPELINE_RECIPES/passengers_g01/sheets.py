"""Contact sheets of render.py's pictures, and the 100 px silhouettes enlarged for viewing.  Needs Pillow.

python ASSET_PIPELINE_RECIPES/passengers_g01/sheets.py
"""
from pathlib import Path

from PIL import Image, ImageDraw

RENDERS = Path(__file__).resolve().parents[2] / "Reports/asset_pipeline/passengers_g01/renders"
SHEETS = {
    "sheet_turnaround": (3, 0.67, "gertrude_front gertrude_side gertrude_three_quarter gertrude_three_quarter_right gertrude_back gertrude_variant_b_three_quarter"),
    "sheet_faces": (3, 1.0, "face_calm face_angry face_asleep face_delighted face_scared face_calm_hat"),
    "sheet_poses": (4, 0.6, "pose_walk pose_walk_back pose_sit pose_sleep pose_rail pose_angry pose_complain pose_cheer pose_fall pose_fallen pose_fallen_from_feet pose_get_up"),
    "sheet_seats": (4, 0.55, "seat_bus_sit_idle_side seat_bus_sit_idle_front34 seat_bus_sleep_side seat_bus_sleep_front34 "
                             "seat_bench_sit_idle_side seat_bench_sit_idle_front34 seat_bench_sleep_side seat_bench_sleep_front34"),
    "sheet_lod": (4, 0.5, "gertrude_three_quarter gertrude_lod1 gertrude_lod2 gertrude_upset"),
}

for sheet, (columns, scale, names) in SHEETS.items():
    names = names.split()
    pictures = [Image.open(RENDERS / f"{n}.png").convert("RGB") for n in names]
    w, h = int(pictures[0].width * scale), int(pictures[0].height * scale)
    out = Image.new("RGB", (w * columns, h * ((len(names) + columns - 1) // columns)), "white")
    for i, (name, picture) in enumerate(zip(names, pictures)):
        x, y = (i % columns) * w, (i // columns) * h
        out.paste(picture.resize((w, h), Image.LANCZOS), (x, y))
        ImageDraw.Draw(out).text((x + 8, y + 8), name, fill="black")
    out.save(RENDERS / f"{sheet}.png")
# the two far levels at their switching size, enlarged without smoothing
tiles = [Image.open(RENDERS / f"far_lod{level}_{hair}.png").convert("RGB").resize((360, 360), Image.NEAREST) for hair in "ab" for level in (1, 2)]
strip = Image.new("RGB", (1440, 360), "white")
for i, tile in enumerate(tiles):
    strip.paste(tile, (i * 360, 0))
    ImageDraw.Draw(strip).text((i * 360 + 8, 8), ("LOD1_a", "LOD2_a", "LOD1_b", "LOD2_b")[i], fill="black")
strip.save(RENDERS / "sheet_far_lod.png")
for view in ("front", "three_quarter", "side"):
    small = Image.open(RENDERS / f"silhouettes_{view}_100px.png")
    small.resize((small.width * 4, small.height * 4), Image.NEAREST).save(RENDERS / f"silhouettes_{view}_100px_x4.png")
