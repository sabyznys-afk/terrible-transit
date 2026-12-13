"""Capture 1:1 native-pixel PNG crops (no resampling) for visual clarity before/after comparisons.

Usage:
    python Tools/AssetPipeline/capture_clarity_crops.py --phase before
    python Tools/AssetPipeline/capture_clarity_crops.py --phase after --compare
"""
import argparse
import json
from pathlib import Path
from PIL import Image, ImageDraw

REPO = Path(__file__).resolve().parents[2]
DOCS_IMG = REPO / "docs" / "img"
CLARITY = DOCS_IMG / "clarity"

# (source_rel_path, out_name, center_x_frac, center_y_frac, crop_w, crop_h)
TARGETS = [
    ("showcase/street_aerial.png", "street_aerial_crop.png", 0.56, 0.44, 480, 360),
    ("showcase/street_road_level.png", "street_road_level_crop.png", 0.55, 0.52, 480, 360),
    ("showcase/storefront_close.png", "storefront_close_crop.png", 0.54, 0.55, 480, 360),
    ("showcase/materials_close.png", "materials_close_crop.png", 0.48, 0.56, 480, 360),
    ("weather/rain_street.png", "rain_street_crop.png", 0.48, 0.58, 480, 360),
]


def crop_one(src: Path, dst: Path, cx_f: float, cy_f: float, cw: int, ch: int):
    with Image.open(src) as im:
        w, h = im.size
        cx, cy = int(round(w * cx_f)), int(round(h * cy_f))
        x0 = max(0, min(w - cw, cx - cw // 2))
        y0 = max(0, min(h - ch, cy - ch // 2))
        box = (x0, y0, x0 + cw, y0 + ch)
        cropped = im.crop(box)
        dst.parent.mkdir(parents=True, exist_ok=True)
        cropped.save(dst, format="PNG", compress_level=6)
        return {
            "source": src.relative_to(REPO).as_posix(),
            "source_size": [w, h],
            "source_bytes": src.stat().st_size,
            "crop_box": list(box),
            "crop_file": dst.relative_to(REPO).as_posix(),
            "crop_bytes": dst.stat().st_size,
        }


def make_compare(before_path: Path, after_path: Path, out_path: Path, label_l: str, label_r: str):
    with Image.open(before_path) as b, Image.open(after_path) as a:
        w, h = b.size
        gap = 8
        bar = 28
        canvas = Image.new("RGB", (w * 2 + gap, h + bar), (21, 34, 43))
        canvas.paste(b, (0, bar))
        canvas.paste(a, (w + gap, bar))
        draw = ImageDraw.Draw(canvas)
        draw.text((10, 8), label_l, fill=(245, 241, 230))
        draw.text((w + gap + 10, 8), label_r, fill=(245, 241, 230))
        out_path.parent.mkdir(parents=True, exist_ok=True)
        canvas.save(out_path, format="PNG", compress_level=6)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--phase", choices=("before", "after"), required=True)
    parser.add_argument("--compare", action="store_true")
    args = parser.parse_args()

    records = []
    out_dir = CLARITY / args.phase
    for rel, out_name, cx_f, cy_f, cw, ch in TARGETS:
        src = DOCS_IMG / rel
        if not src.is_file():
            raise SystemExit(f"missing source screenshot: {src}")
        records.append(crop_one(src, out_dir / out_name, cx_f, cy_f, cw, ch))
    (out_dir / "manifest.json").write_text(json.dumps(records, indent=2) + "\n", encoding="utf-8")

    if args.compare:
        before_dir = CLARITY / "before"
        for _, out_name, *_ in TARGETS:
            b = before_dir / out_name
            a = out_dir / out_name
            if b.is_file() and a.is_file():
                b_sz = json.loads((before_dir / "manifest.json").read_text(encoding="utf-8"))
                a_sz = records
                b_info = next(r for r in b_sz if r["crop_file"].endswith(out_name))
                a_info = next(r for r in a_sz if r["crop_file"].endswith(out_name))
                make_compare(
                    b, a, CLARITY / f"compare_{out_name}",
                    f"BEFORE ({b_info['source_size'][0]}x{b_info['source_size'][1]}, 1:1 crop)",
                    f"AFTER ({a_info['source_size'][0]}x{a_info['source_size'][1]}, 1:1 crop)",
                )
    print(f"wrote {len(records)} 1:1 crops to {out_dir}")


if __name__ == "__main__":
    main()
