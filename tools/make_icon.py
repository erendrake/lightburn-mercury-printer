"""
Draws the Laser Send icon. Writes:

    src/LaserSend/LaserSend.ico          every size in one file, the one the program uses
    assets/laser-send-<size>.png         each size on its own, for anything else that needs it

    python tools/make_icon.py            # writes the .ico and the PNGs
    python tools/make_icon.py preview    # also writes icon-preview.png beside this script

Needs Pillow (pip install pillow). The outputs are checked in, so this only has to be
run when the drawing changes.

The picture: a laser head firing straight down onto a piece of wood, with a spark
where the beam lands and the line it has already cut trailing off to the left.
Sizes of 32 pixels and under use a simpler version of the same picture, because
the details turn to mush that small.
"""
import struct
import sys
from io import BytesIO
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
OVERSAMPLE = 8          # draw big, then shrink, so edges come out smooth

NIGHT_TOP = (30, 41, 59)
NIGHT_BOTTOM = (15, 23, 42)
STEEL_LIGHT = (226, 232, 240)
STEEL = (148, 163, 184)
STEEL_DARK = (71, 85, 105)
BEAM = (239, 68, 68)
BEAM_HOT = (255, 241, 230)
SPARK = (253, 224, 71)
EMBER = (249, 115, 22)
WOOD = (217, 164, 96)
WOOD_DARK = (171, 120, 62)
CHAR = (41, 24, 12)


def draw_icon(size: int) -> Image.Image:
    simple = size <= 32
    n = size * OVERSAMPLE if size < 256 else 1024
    u = n / 256.0                                   # one unit of the 256-unit design grid

    def box(x0, y0, x1, y1):
        return [round(x0 * u), round(y0 * u), round(x1 * u), round(y1 * u)]

    def points(*pairs):
        return [(round(x * u), round(y * u)) for x, y in pairs]

    # ---- background: a rounded square, darker toward the bottom ----
    gradient = Image.new("RGB", (1, 256))
    for y in range(256):
        t = y / 255.0
        gradient.putpixel((0, y), tuple(round(a + (b - a) * t) for a, b in zip(NIGHT_TOP, NIGHT_BOTTOM)))
    picture = gradient.resize((n, n), Image.BILINEAR).convert("RGBA")

    cx = 150                                        # the beam's x position
    wood_top = 196 if not simple else 190
    hit = (cx, wood_top)

    # ---- the wood, with the line already cut ----
    draw = ImageDraw.Draw(picture)
    draw.rectangle(box(0, wood_top, 256, 256), fill=WOOD)
    if not simple:
        for y in (212, 226, 241):                   # a little grain
            draw.line(points((0, y), (256, y + 3)), fill=WOOD_DARK, width=max(1, round(2 * u)))
    draw.rectangle(box(0, wood_top, 256, wood_top + (5 if not simple else 0)), fill=WOOD_DARK)
    cut_width = 12 if not simple else 20
    draw.line(points((26, wood_top + cut_width / 2 + 2), (cx, wood_top + cut_width / 2 + 2)), fill=CHAR,
              width=round(cut_width * u))

    # ---- glow: drawn on its own layer, blurred, then added on top ----
    glow = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    glow_draw = ImageDraw.Draw(glow)
    beam_top = 96 if not simple else 78
    beam_width = 10 if not simple else 22
    glow_draw.line(points((cx, beam_top), hit), fill=BEAM + (255,), width=round(beam_width * 2.6 * u))
    glow_draw.ellipse(box(cx - 46, wood_top - 46, cx + 46, wood_top + 46), fill=EMBER + (255,))
    glow_draw.line(points((cx - 70, wood_top + 8), (cx, wood_top + 8)), fill=EMBER + (200,), width=round(10 * u))
    glow = glow.filter(ImageFilter.GaussianBlur(radius=(14 if not simple else 10) * u))
    picture = ImageChops.screen(picture, Image.alpha_composite(Image.new("RGBA", (n, n), (0, 0, 0, 255)), glow))

    draw = ImageDraw.Draw(picture)

    # ---- the laser head ----
    if simple:
        draw.polygon(points((cx - 44, 22), (cx + 44, 22), (cx + 44, 56), (cx + 16, 84), (cx - 16, 84), (cx - 44, 56)),
                     fill=STEEL_LIGHT)
    else:
        draw.rounded_rectangle(box(cx - 40, 22, cx + 40, 74), radius=round(9 * u), fill=STEEL_LIGHT)
        draw.rectangle(box(cx - 40, 46, cx + 40, 54), fill=STEEL)                      # a band round the body
        draw.rounded_rectangle(box(cx + 16, 28, cx + 30, 40), radius=round(3 * u), fill=BEAM)   # a status light
        draw.polygon(points((cx - 30, 74), (cx + 30, 74), (cx + 12, 102), (cx - 12, 102)), fill=STEEL)   # the cone
        draw.polygon(points((cx - 12, 102), (cx + 12, 102), (cx + 7, 110), (cx - 7, 110)), fill=STEEL_DARK)
        # the arm it rides on, coming in from the left
        draw.rounded_rectangle(box(-10, 30, cx - 36, 48), radius=round(5 * u), fill=STEEL_DARK)

    # ---- the beam: red with a white-hot middle ----
    beam_start = 108 if not simple else 84
    draw.line(points((cx, beam_start), hit), fill=BEAM, width=round(beam_width * u))
    draw.line(points((cx, beam_start), hit), fill=BEAM_HOT, width=round(beam_width * 0.38 * u))

    # ---- the spark where it lands ----
    def star(center, long_ray, short_ray, rays, turn=0.0):
        import math
        result = []
        for i in range(rays * 2):
            radius = long_ray if i % 2 == 0 else short_ray
            angle = turn + math.pi * i / rays
            result.append((center[0] + radius * math.sin(angle), center[1] - radius * math.cos(angle)))
        return points(*result)

    if simple:
        draw.polygon(star(hit, 46, 17, 4), fill=SPARK)
        draw.ellipse(box(cx - 15, wood_top - 15, cx + 15, wood_top + 15), fill=(255, 255, 255))
    else:
        draw.polygon(star(hit, 44, 11, 4), fill=SPARK)
        draw.polygon(star(hit, 27, 9, 4, turn=0.785), fill=SPARK)
        draw.ellipse(box(cx - 13, wood_top - 13, cx + 13, wood_top + 13), fill=(255, 255, 255))
        for dx, dy, r in ((-58, -34, 4), (52, -44, 3.5), (66, -14, 3), (-40, -60, 3), (30, -70, 2.5)):
            draw.ellipse(box(cx + dx - r, wood_top + dy - r, cx + dx + r, wood_top + dy + r), fill=SPARK)

    # ---- cut the whole thing to a rounded square ----
    mask = Image.new("L", (n, n), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, n - 1, n - 1], radius=round(52 * u), fill=255)
    picture.putalpha(mask)
    return picture.resize((size, size), Image.LANCZOS)


def bitmap_entry(image: Image.Image) -> bytes:
    """One icon image as an uncompressed 32-bit bitmap, the form every Windows API accepts."""
    width, height = image.size
    pixels = image.tobytes("raw", "BGRA")
    rows = [pixels[y * width * 4:(y + 1) * width * 4] for y in range(height)]
    color = b"".join(reversed(rows))                # bitmaps are stored bottom row first
    mask_row_bytes = ((width + 31) // 32) * 4
    alpha = image.getchannel("A")
    mask = bytearray()
    for y in reversed(range(height)):
        row = bytearray(mask_row_bytes)
        for x in range(width):
            if alpha.getpixel((x, y)) == 0:
                row[x // 8] |= 0x80 >> (x % 8)
        mask += row
    header = struct.pack("<IiiHHIIiiII", 40, width, height * 2, 1, 32, 0, len(color) + len(mask), 0, 0, 0, 0)
    return header + color + bytes(mask)


def png_entry(image: Image.Image) -> bytes:
    buffer = BytesIO()
    image.save(buffer, "PNG", optimize=True)
    return buffer.getvalue()


def write_ico(path: Path, images: list[Image.Image]) -> None:
    entries = [png_entry(i) if i.width >= 256 else bitmap_entry(i) for i in images]
    offset = 6 + 16 * len(images)
    out = struct.pack("<HHH", 0, 1, len(images))
    for image, data in zip(images, entries):
        side = 0 if image.width >= 256 else image.width          # 0 means 256
        out += struct.pack("<BBBBHHII", side, side, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
    path.write_bytes(out + b"".join(entries))


def main() -> None:
    here = Path(__file__).resolve().parent
    images = [draw_icon(size) for size in SIZES]
    target = here.parent / "src" / "LaserSend" / "LaserSend.ico"
    write_ico(target, images)
    print(f"Wrote {target} ({target.stat().st_size:,} bytes, sizes {SIZES}).")

    assets = here.parent / "assets"
    assets.mkdir(exist_ok=True)
    for size, image in zip(SIZES, images):
        image.save(assets / f"laser-send-{size}.png", "PNG", optimize=True)
    print(f"Wrote {len(images)} PNG files to {assets}.")

    if "preview" in sys.argv[1:]:
        sheet = Image.new("RGBA", (256 + 24 + 128 + 24 + 256, 256 + 40 + 256), (255, 255, 255, 255))
        sheet.paste(images[-1], (0, 0), images[-1])
        x = 280
        for image in images[:-1][::-1]:
            sheet.paste(image, (x, 0), image)
            x += image.width + 12
            if x > sheet.width - 20:
                break
        dark = Image.new("RGBA", (sheet.width, 256), (32, 32, 32, 255))
        dark.paste(images[-1], (0, 0), images[-1])
        x = 280
        for size in (16, 24, 32, 48):                # small sizes, shown 4x so they can be judged
            small = images[SIZES.index(size)]
            big = small.resize((size * 4, size * 4), Image.NEAREST)
            dark.paste(big, (x, 256 - big.height), big)
            x += big.width + 12
        sheet.paste(dark, (0, 296))
        sheet.save(here / "icon-preview.png")
        print(f"Wrote {here / 'icon-preview.png'}.")


if __name__ == "__main__":
    main()
