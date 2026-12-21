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

Between rows any relative move is travel with the laser off: PR0,1; (down a row),
PR0,<n>; (every n-th row), PR0,-1; (bottom up), and PR-<w>,<n>; (back to the left
and down in one move, for rows that all run left to right). Only the PR straight
after a row has to match the row.

The forms only the "only when Chris asks" experiments use are listed under
"experimental" in the summary, not counted as bad: HP-GL shape commands (CI, AA,
AR, EA, ER, EW, BZ, BR, drawn as a marker), VS/FS pairs sent after the header,
more than 16 pairs in the header, and a first move that is a PR from wherever the
head is. After a shape command the head's position is not known, so the next move
must be an absolute PA; a relative move or row before it is counted as bad.

Rows after ESC %D; (3D mode) are gray: one byte per pixel, a level, 0 for no burn.
Their length and the move after them count pixels, and a right-to-left row is the
bytes in reverse order. The form is the old driver's, from captured jobs, but has
run on the laser only once (2026-12-19), so gray rows are counted under "experimental" and drawn
in shades of gray, darker for a higher level. ESC %A; goes back to 1-bit rows.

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


PROBES = ("CI", "AA", "AR", "EA", "ER", "EW", "BZ", "BR")


def reverse_bits(b):
    return int("{:08b}".format(b)[::-1], 2)


def decode(tokens):
    """Follow the head. Returns (rows, cuts, pen_order, bad, end_position, experimental).

    rows: (x of leftmost pixel, y, row bytes left to right, pen, gray)
    cuts: (x1, y1, x2, y2, pen)
    experimental: {"probes": [(command, x, y, pen)], "notes": [text]}
    Coordinates are machine pixels (page x + the run-up offset, see docs/job-format.md).
    """
    x = y = 0
    pen = None
    rows, cuts, pen_order, bad = [], [], [], 0
    probes, notes, redefinitions = [], [], []              # redefinitions: [note index, pairs, x, y]
    header_pairs, header_done, moved, head_known, previous = 0, False, False, True, None
    gray, gray_rows = False, 0
    for i, t in enumerate(tokens):
        if t[0] == "ESC" and t[1] in ("%D;", "%A;"):
            gray = t[1] == "%D;"                            # 3D mode: one byte per pixel
        elif t[0] == "CMD":
            op, args = t[1], t[2]
            if op == "FS" and not header_done:
                header_pairs += 1
            elif op == "VS" and header_done and previous != "FS":
                redefinitions.append([len(notes), 0, x, y])
                notes.append("")                            # filled in below, once the pairs are counted
            elif op == "FS" and header_done and redefinitions:
                redefinitions[-1][1] += 1
            elif op == "RS":
                header_done = True
                if header_pairs != 16:
                    notes.append(f"{header_pairs} pen settings in the header, not 16")
            if op == "PA":
                x, y = map(int, args.split(","))
                moved, head_known = True, True
            elif op == "SP":
                pen = int(args)
                pen_order.append(pen)
            elif op in ("PR", "PU", "PD") and args:
                if not head_known:
                    bad += 1                                # nobody knows where this move starts
                if not moved:
                    notes.append(f"starts where the head is: first move {op}{args}, no PA")
                moved = True
                dx, dy = map(int, args.split(","))
                if op == "PD":
                    cuts.append((x, y, x + dx, y + dy, pen))
                x, y = x + dx, y + dy
            elif op in PROBES:
                probes.append((op + args, x, y, pen))
                notes.append(f"probe {op}{args} at ({x}, {y}) pen {pen}")
                head_known = False
            previous = op
        elif t[0] == "ROW":
            if not head_known:
                bad += 1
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
            width = length if gray else length * 8
            dx = int(move[2].split(",")[0])
            if abs(dx) != width:
                bad += 1
            if dx < 0 and gray:                             # right-to-left gray row: bytes reversed
                out = bytes(reversed(out))
            elif dx < 0:                                    # right-to-left row: un-mirror it
                out = bytes(reverse_bits(b) for b in reversed(out))
            x0 = x - width if dx < 0 else x
            rows.append((x0, y, bytes(out), pen, gray))
            gray_rows += gray
        elif t[0] == "BAD":
            bad += 1
    for n, pairs, rx, ry in redefinitions:
        notes[n] = f"pen settings sent again after the header: {pairs} pair{'s' if pairs != 1 else ''} at ({rx}, {ry})"
    if gray_rows:
        levels = sorted({b for r in rows if r[4] for b in r[2]} - {0})
        shown = ", ".join(map(str, levels[:12])) + (", ..." if len(levels) > 12 else "")
        notes.append(f"{gray_rows} gray rows (3D mode, ESC %D, one byte per pixel), levels {shown}")
    return rows, cuts, pen_order, bad, (x, y), {"probes": probes, "notes": notes}


def on_pixels(x0, data, gray=False):
    if gray:
        return [x0 + k for k, b in enumerate(data) if b]
    return [x0 + bi * 8 + k for bi, b in enumerate(data) if b for k in range(8) if b & (0x80 >> k)]


def shade(level):
    """A gray row's level as a picture value: 0 (no burn) is white, 199 (the most the
    driver sends, power 100) is as dark as a 1-bit row."""
    return 255 - min(level, 199) * 195 // 199


def summarize(tokens, rows, cuts, pen_order, bad, end, experimental):
    print(f"rows {len(rows)}  bad {bad}  cut segments {len(cuts)}  end position {end}")
    print("pen order:", pen_order)
    extent = defaultdict(lambda: [10**9, 10**9, -1, -1])
    for x0, y, data, pen, gray in rows:
        on = on_pixels(x0, data, gray)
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
    if experimental["notes"]:
        print("experimental (forms the old driver never sends, or barely tried on the laser):")
        for note in experimental["notes"]:
            print("  " + note)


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


def render(rows, cuts, probes, path, shrink=4):
    """Rows in gray, cuts in black. Gray (3D mode) rows in a shade for each level. A probe
    is a ringed cross where it was sent: what the laser draws for it, if anything, is not known."""
    from PIL import Image, ImageDraw

    lit = [(x0, y, data, on_pixels(x0, data, gray), gray) for x0, y, data, _, gray in rows]
    mark = 60
    xs = [v for c in cuts for v in (c[0], c[2])] + [p for _, _, _, on, _ in lit for p in (on[:1] + on[-1:])]
    ys = [v for c in cuts for v in (c[1], c[3])] + [y for _, y, _, on, _ in lit if on]
    xs += [v for p in probes for v in (p[1] - mark, p[1] + mark)]
    ys += [v for p in probes for v in (p[2] - mark, p[2] + mark)]
    if not xs:
        print("nothing to draw")
        return
    left, top = max(0, min(xs) - 100), max(0, min(ys) - 100)
    width, height = max(xs) - left + 100, max(ys) - top + 100
    image = Image.new("L", (width, height), 255)
    pixels = image.load()
    for x0, y, data, on, gray in lit:
        for x in on:
            pixels[x - left, y - top] = shade(data[x - x0]) if gray else 60
    draw = ImageDraw.Draw(image)
    for x1, y1, x2, y2, _ in cuts:
        draw.line((x1 - left, y1 - top, x2 - left, y2 - top), fill=0, width=5)
    for _, px, py, _ in probes:
        cx, cy = px - left, py - top
        draw.ellipse((cx - mark, cy - mark, cx + mark, cy + mark), outline=120, width=5)
        draw.line((cx - mark, cy - mark, cx + mark, cy + mark), fill=120, width=5)
        draw.line((cx - mark, cy + mark, cx + mark, cy - mark), fill=120, width=5)
    image.resize((max(1, width // shrink), max(1, height // shrink))).save(path)
    print("wrote", path)


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    with open(sys.argv[1], "rb") as f:
        tokens = tokenize(f.read())
    rows, cuts, pen_order, bad, end, experimental = decode(tokens)
    summarize(tokens, rows, cuts, pen_order, bad, end, experimental)
    if len(sys.argv) > 2:
        render(rows, cuts, experimental["probes"], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 4)
    else:
        list_commands(tokens)


if __name__ == "__main__":
    main()
