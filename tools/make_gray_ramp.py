#!/usr/bin/env python3
"""Draw the gray ramp for capturing the old driver's 3D mode (needs Pillow).

    python tools/make_gray_ramp.py out.png

Print it to a file from the old 32-bit VM with the driver in 3D mode, then decode
the file: see docs/handoff-bitmap-engraving.md, section 4. Every gray here is known,
so each byte the driver writes can be matched to the gray it came from.

Layout, 80 x 18 mm at 500 DPI (the picture carries its DPI, so it prints at size):
- top band, 10 mm tall: 16 flat steps of 5 mm, white on the left to black on the
  right, grays 255, 238, ..., 17, 0 (steps of 17)
- 3 mm white gap
- bottom band, 5 mm tall: a smooth ramp, white to black, one gray per column
- a 2 x 2 mm black square in the gap's left end, touching neither band, so a
  mirrored or upside-down result shows
"""
import sys

from PIL import Image

DPI = 500
MM = DPI / 25.4


def px(mm):
    return round(mm * MM)


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    width, height = px(80), px(18)
    image = Image.new("L", (width, height), 255)
    pixels = image.load()

    steps_bottom, ramp_top = px(10), px(13)
    for x in range(width):
        step = min(15, x * 16 // width)
        smooth = round(255 * (1 - x / (width - 1)))
        for y in range(height):
            if y < steps_bottom:
                pixels[x, y] = 255 - 17 * step
            elif y >= ramp_top:
                pixels[x, y] = smooth

    # Orientation mark: below the white step, left end, clear of both bands.
    for y in range(steps_bottom + px(0.5), steps_bottom + px(2.5)):
        for x in range(px(1), px(3)):
            pixels[x, y] = 0

    image.save(sys.argv[1], dpi=(DPI, DPI))
    print(f"wrote {sys.argv[1]}: {width} x {height} px, {DPI} DPI, 80 x 18 mm")


if __name__ == "__main__":
    main()
