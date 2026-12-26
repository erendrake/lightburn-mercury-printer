# GCC LaserPro Mercury (Mercury-1) job format

Decoded from the 32-bit Windows driver v3.58 (`GL358_MER.dll`, built 2007-01-25)
and checked against one real job captured on 2026-12-02 (CorelDRAW X8, "Print to
file", 500 DPI, two hairline squares, two filled shapes, the word TEST).

Each item is marked:

- **[verified]** seen in the real capture, and decoding it reproduces the drawing exactly
- **[code]** read from the driver's machine code, not exercised by the capture
- **[inferred]** deduced, likely but not proven
- **[open]** not determined

None of the markers mean "tested on the laser with our output". That is tracked
separately: section 11 and [testing.md](testing.md). Our output first ran on the
laser on 2026-12-08.

`ESC` is byte 0x1B. All numbers are ASCII decimal. There are no line breaks in
the real stream; they are added here for reading.

## 1. Which protocol the Mercury uses

The driver has two output back ends, chosen by `MACH_TYPE` in the model INI. The
Mercury uses type 0: plain HP-GL-like text with PCL-style raster rows. [verified]

## 2. Job layout (one page)

```
<header>
<raster section>            if there is any engraving
ESC %E;                     ends the raster section
<vector section>            if there are any cuts
PU;
PR<x>,<y>;                  end-of-job move
PG;
```

[verified] The job ends at `PG;`. The driver code also holds a `PUSPPG;` string,
but it does not appear in real output. Nothing else is sent at document start or
end.

## 3. Header [verified]

```
ESC %N <document name>       no terminator; the next ESC ends it
ESC IN;
VS<speed>;FS<power>;         once per pen, pen 1 first, 16 times
RS<mask>;
PI<ppi>;
IP0,0,2032,2032;
SC0,<dpi>,0,<dpi>;
```

Real capture, defaults untouched:

```
ESC%NUntitled-1 ESC IN; VS500;FS50; (x16) RS65535;PIAuto;IP0,0,2032,2032;SC0,500,0,500;
```

- 16 pens. Pen N is selected with `SPN;`.
- `VS` = speed, `FS` = power. Driver UI speed 50.0 gives `VS500`, power 50 gives
  `FS50`, so speed is in 0.1% steps and power in whole percent. [verified for the
  default values only]
- **Always send pairs in full sets of 16.** On 2026-12-19 a job with 17 pairs, and later one
  with a single extra pair partway, were each followed by a job whose settings came out one
  place late. It looks as if the laser fills its 16 places in a ring and carries on from where
  it stopped, even in the next job, until it is switched off. [inferred from burns] That a pair
  sent partway applies from the next cut is [seen on the laser]. `SettingsBlockCheck` refuses
  any other job at Send.
- `FS0` does not turn the laser off: an outline sent at power 0 burned about as dark as the line
  before it. [seen on the laser, 2026-12-21] It looks as if the laser ignores the 0 and keeps that
  place's old power. [inferred] Firmware 2.28 does not: there it is about 0.5%
  ([firmware/power.md](firmware/power.md)). `ZeroPowerCheck` refuses a job that selects such a pen.
- `RS65535` with default settings. It is the sum of `2^(pen-1)` over the pens with
  "air while engraving" on [code, from the driver's header writer at 0x410c5f].
  **Firmware 2.28 reads it as the power ramp for lines, one bit a pen, and has no command for the air**
  ([firmware/commands.md](firmware/commands.md)). The user manual lists a power ramp per pen in the driver too. Dad's 1.42 is not checked.
  Ours writes it from `PenWork.AirWhileEngraving` (default all on). Whether the
  laser obeys it is open until experiment 7.
- `PIAuto;` when PPI is on Auto. `PI<number>;` for a PPI between 30 and 1500.
  [code for the numeric form]

## 4. Coordinates [verified]

- Unit: pixels at the job DPI. Origin is the top left of the page, X right, Y down.
- **Machine X = page X + 490 at 500 DPI.** The 490 is run-up (24 mm = 472 px) plus
  offset (1 mm = 19 px) minus 1. For other DPIs:
  `24*dpi*10/254 + dpi*1000/25400 - 1`, integer division. [verified at 500 DPI,
  code for the formula]
- Machine Y = page Y. The capture shows page positions one pixel less than the
  nominal value (0.5 inch = 249), which is just rounding upstream of the driver.
- After the first absolute `PA`, everything is relative.

## 5. Pens and colors

- The driver assigns each object to the pen whose RGB color is nearest to the
  color it is handed. White means no pen. [code]
- Default pen colors: 1 black, 2 red, 3 green, 4 yellow, 5 blue, 6 magenta,
  7 cyan, 8 light red (255,128,128), 9 light green, 10 light yellow, 11 light
  blue, 12 light magenta, 13 light cyan, 14 gray (128,128,128), 15 teal
  (0,128,128), 16 olive (128,128,0). [from the INI]
- Colors only matter to the old driver. In the job itself a pen is just a number.
- Finding from the capture: the red hairline square was cut with pen 14 (gray),
  not pen 2 (red). See [old-driver.md](old-driver.md).

## 6. Raster section [verified]

Start:

```
PA<X>,<Y>;                  X = page x of the row start + 489, Y = first row
SP<pen>;
PR1,0;
ESC *t<dpi>R;
ESC *U200R;ESC *U200V;ESC *M4300F;      (values for PPI Auto)
ESC *b1M;                   1 = compressed rows
ESC %A;                     enter raster mode
```

Then, for each row:

```
ESC *b<n>W <n bytes>
PR<dx>,0;                   dx = +row width in px for a left-to-right row, minus for right-to-left
PR0,1;                      down one row
```

Row payload (n bytes):

1. Two bytes, big-endian: the uncompressed row length in bytes.
2. Pairs of (count, value): `count` copies of byte `value`. Count is 1 to 128: the
   driver splits longer runs [verified in the three 3D and stamp captures; the
   first capture never has a run that long]. Our jobs before 2026-12-18 allowed 255.
3. A final `00 00`.

So `n` = 2 + 2 x pairs + 2.

Bitmap rules:

- 1 bit per pixel, 1 = burn, most significant bit is the leftmost pixel.
- Row length is a multiple of 8 bytes (64 px). Rows are padded with zero bytes on
  both sides of the content; in the capture the content starts 144 px in.
- Rows go back and forth. Each row starts from whichever of its ends is nearer
  the head, so they alternate except where the row width changes. A
  right-to-left row is the same pixels with the byte order reversed and the bits
  in each byte reversed, followed by a negative `PR`.
- Blank bands are skipped with one combined move, for example `PR120,501;` in
  place of `PR0,1;`, which also shifts X to the next band's row start.
- Rows go from the back of the table to the front: Y grows by one each row.
  That is all the old driver does. With `engraveOrder` set to `frontToBack`
  we send the rows bottom up instead, stepping `PR0,-1;` (and a negative Y
  across blank bands), so smoke blown to the back drifts over wood still to be
  engraved. [code, not run on the laser: a backward Y step inside raster mode
  has never been seen in a real job]
- A row is as wide as its own content plus padding. In the capture that gives
  five widths (576, 832, 1600, 1792 and 1856 px), one per band of the drawing.

Example, a 500 px wide solid bar, left to right then right to left:

```
ESC*b12W 00 68 | 12 00 | 3E FF | 01 F0 | 17 00 | 00 00      PR832,0;PR0,1;
ESC*b12W 00 68 | 17 00 | 01 0F | 3E FF | 12 00 | 00 00      PR-832,0;PR0,1;
```

(0x68 = 104 bytes = 832 px: 18 zero bytes, 62 x FF, one F0, 23 zero bytes.)

The raster section ends with `ESC %E;`.

### Run-up padding

The zero bytes on each side of a row give the head room to get up to speed. The
driver computes the amount from the pen's speed (`vs`, in 0.1% units) and the
INI's machine constants. All integer arithmetic:

```
v     = 1067 * vs / 1000                 SPEED_MAX scaled by the pen speed
d     = v * v * 10 / (3 * 19600)         ACC = 3
mm    = clamp((d + 5) / 10 + 2, 3, 24)   LEN_MIN .. LEN_MAX
px    = (mm * dpi * 1000 / 2540 + 5) / 10
bytes = (px + 7) >> 3
```

At speed 50.0 (`vs` 500) and 500 DPI this gives 18 bytes, matching the capture.
[verified at that one point, code for the formula]

Not covered by the capture: more than one raster pen in a job, uncompressed rows
(`ESC *b0M;`), `ESC %S;`. [code / open]

A pen change inside the raster section is a plain `SP<n>;` between rows. [code]

### 3D and stamp mode: `ESC %D;` [verified]

From three jobs dad printed to a file on 2026-12-18 (CorelDRAW, old driver, 500
DPI, speed 50) of a picture with known grays, `gray-ramp-3d.png`. They are test
fixtures: `ramp-3d-p50.bin`, `ramp-3d-p100.bin`, `ramp-stamp-p50.bin`. What the
driver sends is verified. **What the laser does with it has not been tried.**

Everything is as in an ordinary raster section, including `PIAuto`, the `ESC *U` /
`ESC *M` values and the row commands, except:

- `ESC %D;` in place of `ESC %A;`. One marker for the whole job.
- One byte per pixel. The row length and `PR` both count pixels. The length is
  still a multiple of 8. A right-to-left row has its bytes reversed, no bits.
- Run-up padding is `px` from the formula above, not rounded to bytes: 138 at
  speed 50 and 500 DPI.
- 3D mode byte, all integer, matching every pixel of both captures:

```
level = round((255 - gray) * 199 / 255)      white 0, black 199
byte  = level * FS / 100                     rounded down; FS = the pen's power
```

  So 0 is no burn, and the full 200 levels are used, not the 15 steps the code
  reading suggested. Power 50 gives black 99.
- The pen's `FS` is also in the header. Since the bytes are already scaled by it,
  they are probably absolute power (byte / 199). [inferred] If the laser scales
  by `FS` again, black at power 50 would burn like power 25.
- Stamp mode: the picture is cut at middle gray to burn or not, and each burned
  area gets a sloped edge inside its outline: bytes 19, 39, 59, 79 over the
  first four pixels, then 100 (at power 50). It did not swap burned and unburned.

`JobWriter.EngraveGray` with `ImageRasterizer.DrawDepth` makes both 3D captures
from the PNG, byte for byte from the header to `ESC %E;` (`CapturedDepthJobTests`).

## 7. Vector section

When a raster section came first [verified]:

```
ESC %E;
PR;PU<dx>,<dy>;             travel from where the raster ended
PD<dx>,<dy>; ...            cuts
SP<pen>;                    only when the pen changes
PR;PU<dx>,<dy>;             only when the next cut starts somewhere else
PD<dx>,<dy>; ...
```

No `SP` is sent if the pen is the one already selected for the raster. In firmware 2.28 `ESC %E` sets the speed to 50% until the
next `SP`, so those cuts would run at 50%. The capture cannot show it: all its pens are at 50%.
([firmware/quirks.md](firmware/quirks.md))

When there is no raster section [code, not in the capture]:

```
ESC *t<dpi>R;ESC *U200R;ESC *U200V;ESC *M4300F;ESC *b1M;
PU;PA<X>,<Y>;               X = page x + 490 (at 500 DPI), Y = page y
SP<pen>;ESC %E;SP<pen>;PR;
PD<dx>,<dy>; ...
```

## 8. End of job [verified]

```
PU;
PR<W - lastX>,<1 - lastY>;  Home mode: park at top right. W is the PAGE width in px, not the table width.
PG;
```

In the capture the page was 8.5 inches wide (4250 px) and the job ended with
`PR4001,-248;PG;`.

## 9. Real capture, vector part in full

```
ESC%E;PR;PU448,-2499;PD500,0;PD0,500;PD-500,0;PD0,-500;
SP14;PR;PU-1000,0;PD500,0;PD0,500;PD-500,0;PD0,-500;
PU;PR4001,-248;PG;
```

## 10. Our writer compared with the old driver

`JobWriter` (in `src/MercuryLaser/Machine`) follows the sections above.

**What matches.** A unit test rebuilds the captured drawing from its decoded
pixels and cut paths, with the capture's own pen settings and job name, and
compares our output with the real file. They are identical byte for byte from
the header through the last cut (`CapturedJobTests`). That covers, on this one
drawing:

- the header and pen table
- the raster start sequence
- row trimming: each row is sent from its first to its last non-blank byte plus
  run-up padding, which gives the capture's five different row widths
- row direction: each row starts from the end nearer the head. This is mostly
  alternating, but once in the capture, where a narrow band is followed by a
  wide one, two rows in a row run left to right. An earlier version of this
  document said the driver strictly alternates. It does not.
- the moves between rows and across blank bands
- run-length coding of every one of the 1000 rows
- leaving raster mode and the cut section, including the pen change

**What differs on purpose.**

| What | Old driver | Ours |
|---|---|---|
| Unused pens in the header | defaults, `VS500;FS50;` | `VS500;FS0;` (zero power, never selected) |
| End-of-job park | to the page's right edge, top (`PR4001,-248;` in the capture) | 10 mm right of the work, top, if `parkTopRight` is on |
| PPI | Auto or a number | always `PIAuto;` |
| `RS` | from checkboxes | from `PenWork.AirWhileEngraving`, default all on (`RS65535;`) |

**What the capture cannot tell us**, because it does not contain it:

| What | Ours | Basis |
|---|---|---|
| Several engrave pens | `SP<n>;` between rows, one pen's area after another | driver code. Ran on the laser 2026-12-08: 6 and then 15 engrave pens in one job, and the squares differed |
| Passes on engraving | the same area is sent again, row by row | our choice. Not run on the laser |
| Rows from the front edge back (`frontToBack`) | `PR0,-1;` between rows; areas of all pens sorted front edge first, each one finished before the next | our choice (D60). Not run on the laser |
| A cut-only job | section 7, second form. Note it selects the first pen twice. | driver code. Ran on the laser 2026-12-19 |
| Pen settings other than speed 50, power 50 | `VS` = speed x 10, `FS` = power | driver UI defaults only. Ran on the laser 2026-12-08 with speeds 1 to 100 and powers 10 to 100: harder settings burned harder. That the units are exactly 0.1% and 1% is not measured |

## 11. Still open

1. Answered 2026-12-08: our jobs run on the laser. The test pattern, a 16-pen
   grid of fills, and a job with filled and outlined lettering all ran to the
   end at 500 DPI, engraving first and cuts after.
2. Answered 2026-12-08, by eye: the laser applies a different power and speed
   after `SP<n>;`, in the raster section and in the vector section. Squares
   with different settings came out different, and the order was as expected.
3. `VS` / `FS` values other than the defaults: they work (item 2). Whether the
   units are exactly 0.1% and 1% has not been measured.
4. What `RS` does. The driver's code suggests the air, firmware 2.28 and the manual the power ramp in lines. Experiment 7 looks for the air only.
5. Answered 2026-12-19: the vector-only start sequence (section 7, second form) runs.
6. Explicit PPI values and what they do to the `ESC *U` / `ESC *M` numbers. What those two mean is in
   [firmware/power.md](firmware/power.md).
7. DPIs other than 500.
8. 3D mode on the laser: it is accepted (2026-12-19). The bytes are absolute in firmware 2.28, and look
   it on the wood (2026-12-21). Open: how deep a level burns.
9. Whether one job can switch between `ESC %A;` and `ESC %D;`. We never do.

## 12. Experimental forms

Row forms for the fill experiments, chosen with `JobOptions` (in
`src/MercuryLaser/Machine`). Each one defaults to the old driver's form, so a job
written with default options is the same, byte for byte, as before
(`CapturedJobTests`). They only change engraved areas, never cuts.

Markers used only in this table:

- **[verified form]** every command it writes is a form seen in the capture
- **[code-shaped]** built from forms in the capture, in an order the capture does not show
- **[code formula]** the driver's own formula with one factor added
- **[guess]** a natural form; how the driver does it is not traced
- **[not run]** no job using it has run on the laser

| Option | Default | What changes | Marker |
|---|---|---|---|
| `OneDirection` | off | Every row runs left to right. After a row's `PR<w>,0;` the head comes back and down in one move, laser off, `PR-<w>,<step>;` for rows of the same width (in general `PR<next row start - x>,<dy>;`). After an area's last row there is no return move: the head stays at that row's right end. | [code-shaped: the combined move `PR120,501;` is verified in the capture] [not run] |
| `RowStep` | 1 | 2 or 4 sends rows 0, step, 2 x step, ... of the picture, each at full detail along X, with `PR0,<step>;` between them. Anything else is refused. | [verified form: moves of more than one row are the capture's blank-band skip] [not run] |
| `BottomUp` | off | The same rows as top down (with the same `RowStep`), sent last to first, with `PR0,-<step>;` between them. The driver's INI lists `DIR_BU`, but how it writes it is not traced. If the laser refuses a negative row step the area may come out squashed. This is also the form `frontToBack` (D60) sends inside each fill, through `JobOptions.For(EngraveOrder)`; experiment 17 tries it. | [guess] [not run] |
| `AirMask` | 65535 | The `RS` value in the header, from each pen's `PenWork.AirWhileEngraving` (the sum of `2^(pen-1)` over pens with air on; unused pens keep their bit). Experiment 7 sends 0, 65535 and 65533. Only the header changes. | [code: the driver's header writer at `0x410c5f`] [not run: whether the laser obeys it is what experiment 7 asks] |
| `RunUpScale` | 1.0 | Padding bytes on each side of a row = `max(1, round(bytes x scale))`, with `bytes` from the run-up formula in section 6. Halves round to even (.NET `Math.Round`): 18 bytes at 0.25 gives 4. 0.25 to 1.0; anything else is refused. The row's burning pixels stay where they were; only the blank margin shrinks, and the X offset keeps the full 24 mm, so rows stay on the table. Below 1.0 the run-up can be shorter than the driver's `LEN_MIN` of 3 mm, which the driver never sends. | [code formula] [not run] |

Options combine. With `OneDirection` and `BottomUp` the return is `PR-<w>,-<step>;`.

Both decoders (`tests/MercuryLaser.Tests/Support/JobDecoder.cs` and
`tools/render_job.py`) read these forms without special cases: only the `PR`
straight after a row belongs to the row, and every other relative move is travel.

### Probe forms

Forms for the "only when Chris asks" experiments (18, 19 and 22): commands the old
driver never sends, or a start the bed check cannot protect. Like the row forms,
each is off unless asked for, so a default job is unchanged. Every coordinate is
in pixels at the job DPI, machine X as usual unless the job starts relative.

| Form | How it is asked for | What it writes | Marker |
|---|---|---|---|
| Relative start | `JobOptions.RelativeStart` | Line work only. The cut-only start of section 7 with `PU;PR<x>,<y>;` in place of `PU;PA<X>,<Y>;`, so `PU;PR<x>,<y>;SP<pen>;ESC %E;SP<pen>;PR;` after the usual `ESC *t...` setup. x, y are the page position measured from wherever the head is, with no machine X offset. No end-of-job park (`PU;PG;`), since where the top of the table is, relative to the head, is not known. Fill work, a park, and shape probes are refused. Whether the laser homes before the job, wiping out the start, is the main unknown. Only `PU;PR%d,%d;` itself is in the driver for this start, and "no machine X offset" is attested only for the raster form (`PR<x-1>,<y>`); the device setup and `SP;ESC %E;SP;PR;` around it, and its arguments carrying no offset, are inferred from the absolute cut-only form. | [code: the driver's start switch at `0x41109f` and the cut-only pair `PU;PA%d,%d;` / `PU;PR%d,%d;` at `0x4114bd` / `0x411473`; the surrounding bytes inferred] [not run] |
| ~~A 17th pen~~ | removed | Tried on 2026-12-19: a 17th pair in the header gives no 17th pen. It seems to overwrite pen 1 and move the next job's settings (section 3). | [run on the laser] |
| Settings sent again partway | `JobWriter.RedefinePens` | In the line part only: `PU;` then all 16 `VS;FS;` pairs, never fewer. The next cut or probe sends `SP<pen>;` again, even for the pen already selected. The driver only writes pairs in the header. Not `ESC IN;`, which starts a job. | [run on the laser: right with one square before the new set] [not safe: with 16 squares before it, squares 7 to 16 seem to take the new set's settings, as if the laser reads ahead; testing.md, 2026-12-21] |
| Laser-off moves before new settings | `JobWriter.Idle` | `PU20,0;` and `PU-20,0;` in turn, in the line part, so lines sent earlier are done before the new settings are read. Ordinary travel moves; whether they help is what experiment 29 asks | [inferred: queue sizes in firmware 2.28] [not run] |
| Shape probes | `JobWriter.Probe` | Travel there with the laser off (`PR;PU<dx>,<dy>;`), `SP<pen>;` if the pen changes, then one shape, size r: `PD;CI<r>;` (circle round the head), `PD;AA<X+r>,<Y>,90;` (quarter arc, absolute centre), `PD;AR<r>,0,90;` (the same arc, centre measured from the head), `EA<X+r>,<Y+r>;` and `ER<r>,<r>;` (square outlines, no `PD` first), `PD;EW<r>,0,90;` (quarter wedge), `PD;BZ<X>,<Y-k>,<X+r-k>,<Y-r>,<X+r>,<Y-r>;` and `PD;BR0,-k,r-k,-r,r,-r;` (a quarter circle as one cubic curve, k = round(0.5523 r)). Then `PU;PA<X>,<Y>;PR;`: where the laser leaves the head after a shape is not known (HP-GL's `CI` returns to the centre, the arcs do not), so the head goes back to the start with an absolute move and relative moves resume. That return is itself unseen: in the capture and in the driver's cut-only start, `PA` only comes before `ESC %E`. If the laser ignores it, everything after the probe, the park included, is offset by wherever the shape left the head. Each shape stays within r of the start on each axis if drawn as HP-GL defines (the square corners and arc ends are r x 1.41 away); an arc drawn wrong can reach 2r to the right. The Mercury's command table in the driver has none of these. | [guess] [not run] |

After a probe, both decoders need a `PA` before the next relative move or row
and treat anything else as malformed (`JobDecoder` throws, `tools/render_job.py`
counts it as bad). Otherwise these forms are not bad: `render_job.py` lists them
under "experimental" in its summary (each probe, header pairs other than 16,
pairs sent after the header, a first move that is a `PR`), and draws each probe
as a ringed cross where it was sent, since what the laser draws for it is
unknown. `JobDecoder` records them in `DecodedJob.Probes`,
`DecodedJob.Redefinitions` and `DecodedJob.StartsRelative`, and counts every
header pair in `DecodedJob.Pens`.

### Gray rows (3D mode)

Experiments 23 (a gray ramp, now retired), 25 (the stamp), 26 and 27 (step 1) send these with
`JobWriter.EngraveGray`, as Grayscale pictures do. The form is the old driver's, from
captured jobs: section 6, "3D and stamp mode". It ran once, on pine, on 2026-12-19 (experiment 23). What is
ours on top of it:

| Part | What we write | Marker |
|---|---|---|
| `JobOptions` with gray rows | `OneDirection`, `RowStep` and `BottomUp` apply the same way. `RunUpScale` scales the padding in pixels, never below 8 | [guess] [not run] |
| Row length | A row over 65,535 bytes is refused, the most the 2-byte length can say. What length the firmware accepts is unknown | [our choice] |
| Mixing | A job holds gray rows or black-and-white rows, not both. The first fill call fixes which, even when its picture is blank and sends no rows | [our choice] |

Both decoders treat rows after `ESC %D;` as gray (`DecodedRow.Gray` in
`JobDecoder`); `tools/render_job.py` lists them under "experimental" with the levels
it saw and draws them in shades of gray, darker for a higher level.

### Stamp shoulder (experiment 25, step 2)

Step 2 of the stamp test sends gray rows (above) made by `StampShoulder.Burn`
from the standing picture (text and oval ring). Step 1 sends the same picture,
inverted, as ordinary black and white rows, a form that has run.

| Part | What we write | Marker |
|---|---|---|
| Levels | Standing pixels 0. Each background pixel gets one of the driver's 16 steps by its distance to the nearest standing pixel (a 3-4 chamfer distance): rising evenly from 0 to 15 across the shoulder (step = round(15 x d / width), d in pixels), 15 beyond it. Bytes from `MercuryMachine.GrayLevel` at the pen's power | [our choice: the driver's own stamp mode slopes over 4 pixels, inside the burned edge (section 6)] [not run] |
| Shoulder width | depth / tan(angle), in pixels, rounded, at least 1. 45 degrees and 1 mm at 500 DPI is 20 px | [guess: the spec's formula, not the driver's] [not run] |
| Depth | Sets only the shoulder width, never the power. How deep the laser burns at a level is not known | [our choice] |
| Ring | Diagonal distances are about 6% short with the 3-4 chamfer, so the ring and shoulder are slightly thinner on diagonals | [our choice] |

The captured stamp job (section 6) shows `ESC %D;`, not `ESC %S;`, and a narrower slope
than this one.
