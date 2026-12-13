"""Puts the eight station-eye renders of render.py (plate_<Station>) on one labelled sheet.  Needs Pillow.

python sheet.py RENDER_DIR [prefix]      (prefix: game_emit_ by default)
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

STATIONS = ("Driver", "Navigator", "Conductor", "DoorOperator", "Mechanic", "RoofOperator", "Entertainer", "Supervisor")  # 1 .. 8


def main(folder, prefix="game_emit_"):
    folder = Path(folder)
    w, h, bar = 800, 600, 34
    sheet = Image.new("RGB", (w * 4, (h + bar) * 2), (21, 34, 43))
    draw = ImageDraw.Draw(sheet)
    for i, name in enumerate(STATIONS):
        x, y = w * (i % 4), (h + bar) * (i // 4)
        sheet.paste(Image.open(folder / f"{prefix}plate_{name}.png").convert("RGB"), (x, y + bar))
        draw.text((x + 12, y + 8), f"{i + 1}  {name}: from the station eye point", fill=(245, 241, 230), font_size=20)
    sheet.save(folder / f"{prefix}plates_from_station_eyes.png")


if __name__ == "__main__":
    main(*sys.argv[1:])
