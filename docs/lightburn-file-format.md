# LightBurn project files (`.lbrn2`)

LightBurn does not document this format. Everything here was worked out from
real files: sample projects from an open-source repository (LightBurn 0.9 to
1.4) and one file of Chris's from LightBurn 2.2.02. The reader is in
`src/MercuryLaser/LightBurn`: `LbrnReader` (the file and its layers),
`LbrnShapeWalker` (shapes), `LbrnPathParser` (the two text lists), and
`LbrnOutlines` (rectangles, ellipses, curves).

Anything the reader does not recognise is skipped and reported in the job
report. It never guesses.

## Shape of the file

XML. One root element, then settings, layers, and shapes as siblings.

```xml
<LightBurnProject AppVersion="2.2.02" DeviceName="No Machine" FormatVersion="1"
                  MirrorX="False" MirrorY="False" ...>
    <Thumbnail Source="...base64 PNG..."/>
    <VariableText>...</VariableText>
    <UIPrefs>...</UIPrefs>
    <CutSetting type="Cut">
        <index Value="0"/>
        <name Value="C00"/>
        <maxPower Value="20"/>
        ...
    </CutSetting>
    <Shape Type="Path" CutIndex="0" VertID="3" PrimID="1">
        <XForm>1 0 0 1 95.145264 -103.09549</XForm>
        <VertList>V63.616417 266.70264c0x1c1x1V89.074623 266.70264c0x1c1x1...</VertList>
        <PrimList>LineClosed</PrimList>
    </Shape>
</LightBurnProject>
```

- `FormatVersion="1"` is `.lbrn2`. `FormatVersion="0"` is the older `.lbrn`,
  which spells geometry out differently. The reader rejects it with a message to
  re-save as `.lbrn2`.
- `CurrentPage` and `Page0Name` belong to LightBurn 2.2's pages: one file can
  hold several pages, shown as tabs. How they are stored, from Chris's two-page
  and three-page files (2026-12-04, both kept as fixtures):
  - The first page's name is the root attribute `Page0Name`, and its shapes
    are the ordinary top-level `Shape` elements. There is no `Page1Name`.
  - Every further page is a top-level
    `<Shape Type="Group" SubType="Page" Name="Page 2">` with an identity
    `XForm` and that page's shapes in its `Children`, in page order.
  - `CurrentPage` counts from 0 and is the page that was showing at the save
    (`1` in the two-page file saved on page 2, `2` in the three-page file).
  - The `Thumbnail` shows only the current page.
  - Copies on another page share point lists by `VertID` / `PrimID` like any
    other copy.
  - In the two-page file, every path on page 2 is a copy that spells out no
    points of its own: its `VertID` / `PrimID` name lists spelled out on page 1.
  Our reader reads one page (decisions D59): the one asked for, or else
  `CurrentPage`. It walks every page, so shared lists are known wherever they
  are spelled out, and keeps only that page's shapes. The page count is
  `Page0Name` plus the page groups. Two nets sit under that: `Page1Name`,
  `Page2Name`, ... count if they ever appear, and a `CurrentPage` past the
  pages found counts as more pages. Either, or a page group with no
  `Page0Name` or not at the top level, means a layout not seen in a real
  file: which shapes are on which page is not known, and such a file is
  refused (D40, D47).
- `DeviceName` is the LightBurn device the file was saved with. "No Machine"
  means LightBurn had no device set up (seen in Chris's first file). The
  converter adds a note for that, because the drawing's place on the table
  may then be wrong. Other names are not judged. Not yet seen: a file saved
  after a device was set up. Older files in the sample set have no such attribute.
- `MirrorX` / `MirrorY` describe the device origin at save time, and decide
  which corner the drawing is measured from (D51, D55). See "Coordinates".
- `Thumbnail` holds a small picture of the drawing as LightBurn drew it when the
  file was saved: a PNG (256 x 256 in Chris's file), base64-coded in the
  `Source` attribute. LaserSend shows it. It includes every layer, whether or
  not that layer is sent to the laser.
- `VariableText` is ignored.
- `UIPrefs` holds LightBurn's Optimization Settings as `<Optimize_Name Value="..."/>`.
  We read two (D61). `Optimize_InnerToOuter` is 1 for "Cut inner shapes first".
  `Optimize_ByLayer` is the place of "Order by Layer" in the list of orderings,
  -1 when it is off. That reading is inferred: every sample has `ByLayer 0`,
  `ByPriority 1`, `ByGroup -1`, which matches LightBurn's documented default of
  by layer, then by priority. A file without them gets LightBurn's defaults
  (both on). The rest (travel, direction, groups, shape priority) are ignored.

## Layers: `<CutSetting>`

One per layer in use. Child elements hold values in a `Value` attribute.

| Item | Meaning | Used as |
|---|---|---|
| `type` attribute | `Cut` (Line), `Scan` (Fill), `Offset` (Offset Fill), `Image`, `Tool` | cut / engrave / engrave / engrave as dots or depth (D65) / ignored |
| `index` | layer number; shapes point at it with `CutIndex` | lookup key |
| `name` | `C00`, `C02`, or whatever the user typed | pen name in the report |
| `maxPower` | Max Power, percent | pen power |
| `speed` | Speed, always mm/s whatever units LightBurn shows | pen speed: percent of the laser's 1067 mm/s, clamped to 0.1 .. 100 (decisions D48) |
| `numPasses` | Passes | repeat count |
| `priority` | position in LightBurn's layer list | order of pens |
| `doOutput` | the Output switch, `0` = off | layer skipped with a note |
| `SubLayer` children | extra sub-layers | ignored with a note; only the main settings are used |
| `interval` | Line Interval, mm. Left out when it is the default 0.1 mm (254 DPI) | Fill / Offset Fill layers: job DPI = 25.4 / interval, see D50 |
| `kerf` | Kerf Offset, mm. How far the cut moves off the drawn line: outward when positive, inward when negative. Element name from Chris; not yet seen in a file | Line layers: closed outlines are moved, holes the other way (D69). Flagged on other layers |
| `enablePPI`, `PPI` | PPI switch (`1` = on, default off) and pulses per inch (default 200) | flagged when on; the job always runs on PPI Auto |
| `overrideFrequency`, `frequency` | frequency switch (default off) and Hz (default 20000) | flagged when on |

LightBurn writes a setting only when it differs from the default (Chris's
2.2.02 files have no `interval` on their Fill layer). Older files write every
setting on every layer. The names and defaults for `interval`, `PPI` and
`frequency` come from public sample files and LightBurn's posted settings
struct; none of Chris's files has them set yet. Image layers have their own
`dpi` (below). LightBurn 0.9.24 writes `dpi` on every layer, so it is only
read on Image layers.

Not used: `minPower` (except on a Grayscale layer), scan angle, overscan, tabs, air assist, and
everything else. See [decisions.md](decisions.md) D6 to D12, D48 and D50 for why.

**Layer colors.** A layer's color is not stored in the file. LightBurn's palette
is fixed, so the layer number decides it: 00 black, 01 blue, 02 red, 03 green
(`#00E000`, not pure green) and so on. `LightBurnPalette` holds the table.
Layers 00, 02 and 03 were checked against LightBurn's own output; the rest are
from memory of the palette LightBurn publishes and are unverified. LightBurn's
API can report the real colors (`GET /api/layers`) if this ever needs checking.

### Image layers: `<CutSetting_Img>`

Image layers keep their settings in their own element, `<CutSetting_Img
type="Image">`, with the same kind of children as `<CutSetting>`. It is read
the same way, plus:

| Item | Meaning | Used as |
|---|---|---|
| `ditherMode` | the Image Mode | how the picture becomes dots (table below) |
| `dpi` | the layer's DPI. Left out at the default (DEgg.lbrn2, 2.2.02, has none); 0.9.24 files write 254 | job DPI with the Fill layers (D50) |
| `minPower` | Min Power | Grayscale: the power for white |

`ditherMode` values. **[verified]** marks names seen in a real file; the rest
are LightBurn's menu names in lower case, by the pattern of those two, and a
name that does not match is skipped with a note naming it.

| Stored | LightBurn shows | Engraved as |
|---|---|---|
| `stucki` [verified, 2.2.02] | Stucki | Stucki error diffusion |
| `dithered` [verified, 0.9.24] | Dither | Floyd-Steinberg (inferred: LightBurn does not say which) |
| `jarvis` | Jarvis | Jarvis, Judice and Ninke |
| `atkinson` | Atkinson | Atkinson |
| `ordered` | Ordered | 8 x 8 Bayer |
| `threshold` | Threshold | burn below middle gray |
| `grayscale` | Grayscale | depth: darker burns deeper, 3D mode (job-format.md, section 6) |
| left out | (LightBurn's default, not known) | Jarvis, with a note |
| anything else (Newsprint, Halftone, Sketch, ...) | | skipped with a note |

A shape whose `CutIndex` has no `<CutSetting>` in the file is skipped with a
note. LightBurn itself always writes the layer, so this only happens with
hand-made files.

## Shapes: `<Shape>`

Common attributes: `Type`, `CutIndex` (the layer). Common child: `<XForm>`.

### Transform

`<XForm>a b c d e f</XForm>` is a 2-D affine matrix:

```
x' = a*x + c*y + e
y' = b*x + d*y + f
```

A shape's points are in its own local coordinates; the transform places it.
Inside a group, the child's transform is applied first, then the group's.

### `Rect`

Attributes `W`, `H`, `Cr` (corner radius; negative scoops the corners out, with the
circle on the corner itself, checked 2026-12-26). **Centered on its local origin**, so
its corners are at plus and minus half the width and height. Rounded corners are
drawn as quarter circles.

### `Ellipse`

Attributes `Rx`, `Ry`. Centered on its local origin.

### `Polygon`

Attributes `N` (sides), `Rx`, `Ry`. Centered on its local origin. A pentagon has its first
corner at the low-Y end (checked 2026-12-26). **Other numbers of sides have not been compared**,
so they get a note.

### `Path`

Two lists:

- `<VertList>`: points. Each starts with `V`, then `x y`, then optional curve
  handles: `c0x<n>c0y<n>` is the handle leaving the point, `c1x<n>c1y<n>` the
  handle arriving at it. **LightBurn leaves out every number that is 0**: `c1x55` is
  (55, 0), `c1y40` is (0, 40), and a handle at (0, 0) is not written at all. Corners
  carry `c0x1c1x1`, which straight lines ignore. Checked 2026-12-26 with drawings
  saved by LightBurn 2.2.02 (golden cases `bezier-path`, `curve-forms`, `odd-curve-forms`).
- `<PrimList>`: how the points are joined.
  - `L<a> <b>`: straight line from point a to point b.
  - `B<a> <b>`: cubic Bezier from a to b, using a's leaving handle and b's
    arriving handle. A curve from a point to itself is kept in the file but not
    drawn by LightBurn, so we skip it with a note.
  - `LineClosed`: shorthand for a closed polygon through all points in order.
  - `LineOpen`: shorthand for an open polyline through all points in order.

A new sub-path starts whenever a primitive does not begin where the last one
ended. A sub-path is closed when it returns to its starting point.

**Shared lists.** Identical lists are stored once. Each `Path` has `VertID` and
`PrimID` attributes; only the first shape with a given ID carries the list, and
later shapes with the same ID have no `<VertList>` or `<PrimList>` element. The
two are independent: in Chris's file four different rectangles share
`PrimID="1"`, which is just `LineClosed`, each with its own point list. So a
shared `LineClosed` has to be expanded against each shape's own point count.
(The first version of the reader got this wrong. There is a test for it.)

### `Group`

`<Children>` holds nested `<Shape>` elements. The group's transform applies on
top of each child's.

### `Text`

Has the text and font as attributes (`Str`, `Font`, `H`, ...). In files from
LightBurn 1.3 and 1.4 it also has a `<BackupPath>` child: the letter outlines as
a `Path`, with its own `<XForm>` that already includes the text's placement. The
reader uses the backup path with the backup path's transform (composed with any
parent group), and does not apply the text object's own transform on top.

**Text does not always carry outlines.** In the two sample files from LightBurn
0.9.24 no text object had a backup path. Those are skipped with a message
telling the user to convert the text to a path (Edit > Convert to Path in
LightBurn). We do not render fonts ourselves.

Text typed in LightBurn 2.2 is untested. Chris's 2.2 file contains no `Text`
shapes: its word TEST arrived as plain paths. Check this early; see
[testing.md](testing.md).

### `Bitmap`

A picture. From DEgg.lbrn2 (2.2.02) and two 0.9.24 sample files:

```xml
<Shape Type="Bitmap" CutIndex="0" W="44.856491" H="29.76886" Gamma="1" Contrast="0"
       Brightness="0" EnhanceAmount="0" EnhanceRadius="0" EnhanceDenoise="0"
       File="" SourceHash="0" Data="(base64 PNG)">
    <XForm>0.99998903 0 0 1.0000046 35.565079 23.245018</XForm>
</Shape>
```

- `Data` is the picture as a base64 PNG. Seen: 8-bit gray (DEgg, 883 x 586) and
  8-bit RGBA with see-through background (0.9.24 icons, 96 x 96). `File` is
  where it came from and is not needed. A picture with no `Data` is skipped
  with a note. `PngDecoder` reads every PNG kind except interlaced; see-through
  counts as white.
- `W`, `H`: size in mm before the transform. The `XForm` can mirror (a 0.9.24
  file has -0.265781 for x).
- **Placement [inferred]:** centred on its own origin, like `Rect` and
  `Ellipse`. No file has shown it either way: LightBurn's thumbnail is cropped
  to the drawing, and the SVGs exported from it carry no position.
- **Which way up [verified, one file]:** the first stored row of the PNG is at
  the low-Y edge. DEgg's stored PNG is upside down compared with LightBurn's own
  thumbnail of the file, and with the origin at front left Y grows toward the
  back. Files saved for another corner have not been seen with a picture, so
  those get a warning.
- `Gamma`, `Brightness`, `Contrast`: applied with the usual formulas
  (`ImageAdjustments`), with a note that the match is not exact. `Enhance*`
  (sharpening) is not done, with a note. A negative-image switch has not been
  seen in any file yet.

### Anything else

Skipped and counted in a note ("Skipped 2 shape(s) of unknown type ...").

## Coordinates

- Millimetres, exactly as LightBurn shows them.
- Measured from the device's origin corner. With a bottom-left origin, Y goes
  up. The laser's job format is top-left origin, Y down.
- `LightBurnConverter.ToPagePixels` flips according to the corner the file was
  saved for (`LightBurnConverter.OriginOf`, from `MirrorX` / `MirrorY`) and the
  bed size (`pattern.json`, or the Settings page; default 597 x 410 mm):

```
page_x = (origin on the right  ? width  - x : x) * dpi / 25.4
page_y = (origin on the bottom ? height - y : y) * dpi / 25.4
```

- This is an assumption, not a verified fact. The sample files were saved with
  no real device ("No Machine"). The first job on the laser will show whether
  the default is right. (Written when the corner was a setting. Since D51 and
  D55 it is read from the file.)
- Whether the saved coordinates change when `MirrorX` / `MirrorY` are set is
  not settled. That is why the reader only warns.
- One observation, 2026-12-03, from a screenshot (the file itself was not read):
  after Chris set up a device in LightBurn and saved the same test drawing
  again, the file gained a mirror flag (the note appeared), the drawing's
  size and corner as we read them were the same as before (84.3 x 127.2 mm at
  107.8, 294.4), and the thumbnail LightBurn saved showed the drawing mirrored
  left to right (TEST reads backwards). That fits: the saved numbers stay put,
  the flags say which corner they are measured from, and LightBurn's screen
  follows the flags.
- Chris then said what he had done: set the origin to back left, and rotated
  the drawing 180 degrees. That accounts for the picture exactly. Moving the
  origin from front left to back left flips an existing drawing top to bottom;
  a half turn on top of that leaves a left-to-right mirror. (The half turn was
  about the drawing's own middle, which is why its size and corner read the
  same.) So: the saved numbers are distances from the device's origin corner,
  and LightBurn does not rewrite them when the origin changes.
- Consequence: with the device at back left, the right setting is
  `lightBurnOrigin: topLeft`, which is also the laser's own home corner, so
  LightBurn's numbers and the laser's agree with no flip at all.
- Done on 2026-12-04 (decisions D41): `topLeft` is the default, and the reader
  warns only when the file's flags disagree with the setting. Neither flag set
  is taken as "saved for front left"; any flag set as "some other corner".
  Seen since (D47's files): back left saves `MirrorY="True"`, `MirrorX="False"`.
- Changed on 2026-12-08 (decisions D53): dad wants the origin at the front
  left, so `bottomLeft` is the default again. Y is then measured up from the
  front edge and turned over across the table's depth (410 mm since D56). The warning works the
  same way round: a file with a mirror flag is now the one that gets it.
  Still not cut, so the position on the table is still an assumption.
- Changed again the same day (decisions D55): the corner is no longer a
  setting at all. It is read from the flags of each file:

  | `MirrorX` | `MirrorY` | Corner | Evidence |
  |---|---|---|---|
  | False | False | front left | Real files (saved with "No Machine"); the device exported for dad (`lightburn/Mercury.lbzip`) |
  | False | True | back left | Real files (Chris's device, 2026-12-04) |
  | True | False | front right | Inferred from the pattern. Never seen. The job gets a note |
  | True | True | back right | Inferred from the pattern. Never seen. The job gets a note |

  Checked on 2026-12-08 against `lightburnTestFiles/SimpleShaleTestFile.lbrn2`
  (back left, one page): the decoded job has the same layout as the thumbnail
  LightBurn saved in the file, including TEST reading backwards, which is how
  that drawing looked on LightBurn's screen. So for the two corners seen, the
  job matches LightBurn's screen.
- Made again on 2026-12-15 (decisions D51), on a build that did not have the
  change above yet, after dad's front-left file went to the wrong place.

## From shapes to laser work

Done in `LightBurnConverter.Convert(settings, project, name)`:

1. Layers are ordered by `priority`, then `index`. Layers with no shapes and
   `Tool` layers are dropped. Output-off layers, and Image layers whose Image
   Mode cannot be engraved, are dropped with a note.
2. Each remaining layer becomes a pen: power = `maxPower` clamped to 0 .. 100,
   speed = `speed` / 1067 x 100 clamped to 0.1 .. 100 (with a note when it
   had to be clamped), passes = `numPasses`.
3. `Cut` layer: every sub-path is a cut.
4. `Scan` / `Offset` layer: all closed sub-paths together are one even-odd fill.
   Open sub-paths are skipped with a note.
5. `Image` layer: each picture is placed with its transform, resampled to the
   job DPI (averaged when the picture is finer than the job), and dithered into
   dots by its layer's Image Mode. The dots go out as ordinary engraving, at the
   layer's Max Power, like a Fill (D65).
5. Curves were already flattened by the reader at 0.15 mm steps. `JobBuilder` then drops points of cut lines that
   matter less than 0.03 mm (D71).
6. The shared back end engraves all fills (in pen order), then makes all cuts
   (in pen order). See [architecture.md](architecture.md).

## What has been checked

"Converted" means: turned into a job, the job decoded with
`tools/render_job.py`, every engraved row valid (`bad 0`), and the picture
looked at.

Chris's own file:

| File | LightBurn | Contains | Result |
|---|---|---|---|
| `Big_Laser_Test_File.lbrn2` | 2.2.02 | 8 paths with shared lists, curves in the letter S, 2 Line layers, 1 Fill layer | converted; picture matches the drawing |

All 20 sample files from the `tscircuit/lbrnts` repository on GitHub (its test
assets; not in this repo), run on 2026-12-03:

| Result | Count | Files and why |
|---|---|---|
| Converted | 8 | `black_acrilic_sample_burn` (1.4.03: rects, rounded rect, text with outlines, 5 Line + 6 Fill layers, 11 pens), `face_avant_lightburn` (1.3.01: groups, ellipses, rects, paths, text), `LockingJig_Fence` and `LockingJig_Teeth` (1.4.05), `Grid` (0.9.24: ellipses, paths; 50 text objects skipped, no outlines), `iso_keyboard` (0.9.24: 24 images and 26 texts skipped, one layer with output off), `switch_plate` (0.9.24: rounded rects), `path-fill-test` (fill only) |
| Refused: off the table | 5 | Drawn for other machines. With our bottom-left assumption they land partly outside 635 x 458 mm. Correct behavior for us, and a reminder that the origin assumption matters. |
| Refused: nothing to do | 7 | Two contain only images; one has its only layer's output off; one is only a Tool layer; three are hand-made test fixtures with no layers at all. |

Nothing crashed and nothing produced an invalid job. Known weak spot found by
this run: when a file is refused as "nothing to do", the notes that explain why
(output off, images skipped) are not shown with the error.

## LightBurn's local API

LightBurn 2.2 added a local HTTP API as a Labs feature. Used by "Follow
LightBurn" (see [decisions.md](decisions.md) D22). The code is in
`src/MercuryLaser/LightBurn/Api`. Details below are from LightBurn's published
documentation (github.com/LightBurnSoftware/LightBurn-REST, as of 2026-11-11).
Following a file and reading the device have been seen working against a real
LightBurn (below).

- **Where:** `http://localhost:19520`, served while LightBurn is open. The port
  is fixed. Loopback only unless "Allow API Access From Network" is switched on
  in LightBurn's settings (Settings > Extensions). We never need that.
- **Pairing:** `POST /api/connect` with
  `{ "application_name": "...", "capabilities": ["project"] }`. LightBurn shows a
  consent dialog for 30 seconds. Approval returns `{ "status": "ok", "secret": "..." }`;
  refusal or timeout is `403`. Each pairing gives a new secret.
- **Every other call** carries `Authorization: Bearer <token>`, where
  `token = hex(HMAC-SHA256(secret, floor(unix_time / 60)))`. LightBurn accepts
  the current and previous minute.
- **`GET /api/project`** returns `filename`, `modified`, `shape_count`, and (with
  a project loaded) `units` (`distance`, `speed`), `workspace` (`machine_size`,
  `workpiece_size`, `workpiece_offset`, each an `x`/`y` pair, and `machine_view`)
  and `device` (`name`, `supports_z`). The current specification says
  `workspace` is "always in mm" and that `units.distance` is a translated UI
  label. **Observed on LightBurn 2.2.02: `machine_size` is in millimetres even
  when `units.distance` names inches**, which agrees. We use `filename`,
  `modified`, `shape_count`, `device.name`, and `workspace.machine_size` read as
  millimetres, for the machine setup check (decisions D37). `units.speed` is a
  fallback for the speed unit (below); the spec gives it no fixed list.
- **`GET /api/units`** (capability `state`) returns
  `{ "units": "mm/min", "distance_units": "mm" }`. `units` is the speed unit,
  one of `mm/s`, `mm/min`, `in/s`, `in/min`; `distance_units` is `mm` or `in`.
  Used to show speeds and sizes the way LightBurn shows them (decisions D49).
- **Capabilities are fixed per pairing.** To get more, an application pairs
  again and the person sees a new dialog. We ask for `project` and `state`.
- **Nothing in the API mentions windows, instances, documents or pages.** The
  port is fixed, so with two LightBurn windows open only one can be answering,
  and the API does not say which. That is why following stops when more than
  one LightBurn is running (decisions D40).
- **Nothing in 2.2.x reports the device's origin corner.** `/api/status` adds
  only `connected`, `device_name`, `supports_z` and `supports_overrides`. The
  spec after 2.2 adds `GET /api/shapes`, whose `axes`, `page` and `page_count`
  would give the origin corner and the current page; not in 2.2.02 as far as
  the changelog shows.
- **Failures:** every authorization problem is a bare `401`, on purpose, whatever
  the cause. The remedy is always to pair again. Connection refused means
  LightBurn is not running.
- **Several copies of LightBurn:** the copy most recently brought to the front
  serves the port, and a secret belongs to the copy it was paired with.
- **Not stable:** the API has no versioning yet and may change between releases.
- It does not return geometry, so it cannot replace reading the file.

Not documented, so not known: whether `filename` includes the folder, what the
unit name for inches is, what `workspace` and `device` hold when no device is
set up, and whether the API has to be switched on somewhere first.
`mercury lightburn` prints exactly what LightBurn reports for the file name and
the machine, and then LightBurn's raw answers to `/api/project`, `/api/units`,
`/api/status` and `/api/layers`.

Seen working on Chris's PC on 2026-12-03 (LightBurn 2.2.02): pairing,
following a saved file (found on disk), and the device's name and size.
