"""Turn the 4K Tripo masters in src/ into app-sized PNGs and the multi-size app.ico.

Usage: python Assets/Icons/build_icons.py   (run from the repo root; needs Pillow + numpy)
The masters have a plain white background: the white that touches the image edge becomes
transparent, and the soft grey shadow under each icon becomes a translucent black shadow.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).parent
SRC = HERE / "src"
WORK = 1024          # process at 1K; 4K adds nothing at 64px
OUT = 64             # XAML icons render at 16-24 DIP, 64px covers 250% DPI
ICO_SIZES = [16, 20, 24, 32, 48, 64, 128, 256]


def cut_out(img: Image.Image) -> Image.Image:
    rgb = np.asarray(img.convert("RGB").resize((WORK, WORK), Image.LANCZOS)).astype(np.int16)
    luma = rgb.mean(axis=2)
    sat = rgb.max(axis=2) - rgb.min(axis=2)
    # Background, its grey shadow, and pale tinted floor reflections
    candidate = ((sat < 18) & (luma > 150)) | (luma > 215)

    # Keep only candidates connected to the border (white details inside the icon stay)
    mask = Image.fromarray(np.where(candidate, 255, 0).astype(np.uint8)).copy()  # fromarray shares a read-only buffer
    for x, y in [(0, 0), (WORK - 1, 0), (0, WORK - 1), (WORK - 1, WORK - 1),
                 (WORK // 2, 0), (WORK // 2, WORK - 1), (0, WORK // 2), (WORK - 1, WORK // 2)]:
        if mask.getpixel((x, y)) == 255:
            ImageDraw.floodfill(mask, (x, y), 128)
    bg = np.asarray(mask) == 128

    alpha = np.full(luma.shape, 255.0)
    # Shadow on white = black at partial opacity; pure white -> fully transparent
    # capped so a white tile's shadow becomes a soft shade, not a dark box
    alpha[bg] = np.clip((240 - luma[bg]) * 1.6, 0, 90)
    out = np.dstack([rgb, alpha]).astype(np.float64)
    out[bg, :3] = 0
    res = Image.fromarray(out.clip(0, 255).astype(np.uint8), "RGBA")

    box = res.getchannel("A").point(lambda a: 255 if a > 24 else 0).getbbox()
    res = res.crop(box)
    side = int(max(res.size) * 1.06)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.paste(res, ((side - res.width) // 2, (side - res.height) // 2))
    return square


def main() -> None:
    for path in sorted(SRC.glob("*.jpg")):
        icon = cut_out(Image.open(path))
        icon.resize((OUT, OUT), Image.LANCZOS).save(HERE / f"{path.stem}.png", optimize=True)
        if path.stem == "app":
            icon.resize((256, 256), Image.LANCZOS).save(
                HERE.parent.parent / "Icon" / "app.ico", sizes=[(s, s) for s in ICO_SIZES])
        print("ok", path.stem)


if __name__ == "__main__":
    main()
