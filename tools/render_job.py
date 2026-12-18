#!/usr/bin/env python3
"""Decode a Mercury job file and draw what the laser would do.

    python tools/render_job.py job.prn             print a summary and the command list
    python tools/render_job.py job.prn out.png     also save a picture (needs Pillow)
    python tools/render_job.py job.prn out.png 1   the picture at full size (default shrinks by 4),
                                                   to see engraved pictures' dots

This is the check used throughout the project: build a job, decode it back with
this independent reader, and look at the picture. It also validates every
engraved row (length, run-length coding, terminator, matching head move).
"bad 0" in the summary means every row checked out.

Format notes: docs/job-format.md
"""
import re
import sys
from collections import defaultdict


def tokenize(data):
    """Split a job into ('NAME', text), ('ESC', text), ('CMD', op, args), ('ROW', bytes), ('BAD', bytes)."""
    tokens, i = [], 0
    while i < len(data):
        if data[i] == 0x1B:
            m = re.match(rb"\x1b\*b(\d+)W", data[i:i + 16])
            if m:                                           # engraved row: ESC*b<n>W + n bytes
                n, start = int(m.group(1)), i + len(m.group(0))
                tokens.append(("ROW", data[start:start + n]))
                i = start + n
                continue
            m = re.match(rb"\x1b%N([^\x1b]*)", data[i:i + 300])
            if m:                                           # job name, ended by the next ESC
                tokens.append(("NAME", m.group(1).decode("latin1")))
                i += len(m.group(0))
                continue
            m = re.match(rb"\x1b([*%&!]?[^;\x1b]{0,20};)", data[i:i + 40])
            if m:
                tokens.append(("ESC", m.group(1).decode("latin1")))
                i += len(m.group(0))
                continue
            tokens.append(("BAD", data[i:i + 10]))
            i += 1
            continue
        m = re.match(rb"([A-Z]{2})([-0-9,A-Za-z]*);", data[i:i + 60])
        if m:
            tokens.append(("CMD", m.group(1).decode(), m.group(2).decode()))
            i += len(m.group(0))
            continue
        tokens.append(("BAD", data[i:i + 1]))
        i += 1
    return tokens


def reverse_bits(b):
    return int("{:08b}".format(b)[::-1], 2)


def decode(tokens):
    """Follow the head. Returns (rows, cuts, pen_order, bad, end_position).

    rows: (x of leftmost pixel, y, row bytes left to right, pen, depth)
          depth is True in 3D mode (ESC %D;): one byte per pixel, 0 to 199
    cuts: (x1, y1, x2, y2, pen)
    Coordinates are machine pixels (page x + the run-up offset, see docs/job-format.md).
    """
    x = y = 0
    pen = None
    depth = False
    rows, cuts, pen_order, bad = [], [], [], 0
    for i, t in enumerate(tokens):
        if t[0] == "ESC" and t[1] in ("%A;", "%D;", "%E;"):
            depth = t[1] == "%D;"
        elif t[0] == "CMD":
            op, args = t[1], t[2]
            if op == "PA":
                x, y = map(int, args.split(","))
            elif op == "SP":
                pen = int(args)
                pen_order.append(pen)
            elif op in ("PR", "PU", "PD") and args:
                dx, dy = map(int, args.split(","))
                if op == "PD":
                    cuts.append((x, y, x + dx, y + dy, pen))
                x, y = x + dx, y + dy
        elif t[0] == "ROW":
            payload = t[1]
            length = (payload[0] << 8) | payload[1]
            body, out, j, terminated = payload[2:], bytearray(), 0, False
            while j + 1 < len(body):
                count, value = body[j], body[j + 1]
                j += 2
                if count == 0:
                    terminated = True
                    break
                out += bytes([value]) * count
            if len(out) != length or not terminated or j != len(body) or length % 8:
                bad += 1
            move = tokens[i + 1] if i + 1 < len(tokens) else None
            if not move or move[0] != "CMD" or move[1] != "PR" or not move[2]:
                bad += 1
                continue
            dx = int(move[2].split(",")[0])
            width = length if depth else length * 8
            if abs(dx) != width:
                bad += 1
            if dx < 0:                                      # right-to-left row: un-mirror it
                out = bytes(b if depth else reverse_bits(b) for b in reversed(out))
                x0 = x - width
            else:
                x0 = x
            rows.append((x0, y, bytes(out), pen, depth))
        elif t[0] == "BAD":
            bad += 1
    return rows, cuts, pen_order, bad, (x, y)


def on_pixels(x0, data, depth):
    if depth:
        return [x0 + i for i, b in enumerate(data) if b]
    return [x0 + bi * 8 + k for bi, b in enumerate(data) if b for k in range(8) if b & (0x80 >> k)]


def summarize(tokens, rows, cuts, pen_order, bad, end):
    print(f"rows {len(rows)}  bad {bad}  cut segments {len(cuts)}  end position {end}")
    print("pen order:", pen_order)
    extent = defaultdict(lambda: [10**9, 10**9, -1, -1])
    for x0, y, data, pen, depth in rows:
        on = on_pixels(x0, data, depth)
        if not on:
            continue
        e = extent[pen]
        e[0], e[1], e[2], e[3] = min(e[0], on[0]), min(e[1], y), max(e[2], on[-1]), max(e[3], y)
    for pen in sorted(extent, key=lambda p: p or 0):
        e = extent[pen]
        print(f"  engrave pen {pen}: x {e[0]}..{e[2]}  y {e[1]}..{e[3]}  ({e[2] - e[0] + 1} x {e[3] - e[1] + 1} px)")
    by_pen = defaultdict(list)
    for c in cuts:
        by_pen[c[4]].append(c)
    for pen in sorted(by_pen, key=lambda p: p or 0):
        xs = [v for c in by_pen[pen] for v in (c[0], c[2])]
        ys = [v for c in by_pen[pen] for v in (c[1], c[3])]
        print(f"  cut pen {pen}: {len(by_pen[pen])} segments, x {min(xs)}..{max(xs)}  y {min(ys)}..{max(ys)}")


def list_commands(tokens):
    """Print the command stream with engraved rows collapsed."""
    pending = 0
    for t in tokens:
        if t[0] == "ROW":
            pending += 1
            continue
        if t[0] == "CMD" and t[1] == "PR" and pending:
            continue
        if pending:
            print(f"   [{pending} engraved rows and their moves]")
            pending = 0
        print("  ", t[1] + t[2] + ";" if t[0] == "CMD" else t)


def render(rows, cuts, path, shrink=4):
    from PIL import Image, ImageDraw

    lit = [(x0, y, data if depth else None, on_pixels(x0, data, depth)) for x0, y, data, _, depth in rows]
    xs = [v for c in cuts for v in (c[0], c[2])] + [p for _, _, _, on in lit for p in (on[:1] + on[-1:])]
    ys = [v for c in cuts for v in (c[1], c[3])] + [y for _, y, _, on in lit if on]
    if not xs:
        print("nothing to draw")
        return
    left, top = max(0, min(xs) - 100), max(0, min(ys) - 100)
    width, height = max(xs) - left + 100, max(ys) - top + 100
    image = Image.new("L", (width, height), 255)
    pixels = image.load()
    for x0, y, levels, on in lit:
        for x in on:                                        # 3D mode: the deeper, the darker
            pixels[x - left, y - top] = 60 if levels is None else 250 - levels[x - x0] * 250 // 199
    draw = ImageDraw.Draw(image)
    for x1, y1, x2, y2, _ in cuts:
        draw.line((x1 - left, y1 - top, x2 - left, y2 - top), fill=0, width=5)
    image.resize((max(1, width // shrink), max(1, height // shrink))).save(path)
    print("wrote", path)


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    with open(sys.argv[1], "rb") as f:
        tokens = tokenize(f.read())
    rows, cuts, pen_order, bad, end = decode(tokens)
    summarize(tokens, rows, cuts, pen_order, bad, end)
    if len(sys.argv) > 2:
        render(rows, cuts, sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 4)
    else:
        list_commands(tokens)


if __name__ == "__main__":
    main()
