# LightBurn project files (`.lbrn2`)

LightBurn does not document this format. Everything here was worked out from
real files: sample projects from an open-source repository (LightBurn 0.9 to
1.4) and one file of Chris's from LightBurn 2.2.02. The reader is
`MercuryTest/Lbrn.cs`.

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
- `DeviceName` is the LightBurn device the file was saved with. Not used.
- `MirrorX` / `MirrorY` describe the device origin at save time. Read, and a
  note is added if either is true, but they are not applied. See "Coordinates".
- `Thumbnail`, `VariableText`, `UIPrefs` (LightBurn's optimization settings) are
  ignored. We do our own ordering.

## Layers: `<CutSetting>`

One per layer in use. Child elements hold values in a `Value` attribute.

| Item | Meaning | Used as |
|---|---|---|
| `type` attribute | `Cut` (Line), `Scan` (Fill), `Offset` (Offset Fill), `Image`, `Tool` | cut / engrave / engrave / skipped / ignored |
| `index` | layer number; shapes point at it with `CutIndex` | lookup key |
| `name` | `C00`, `C02`, or whatever the user typed | pen name in the report |
| `maxPower` | Max Power, percent | pen power |
| `speed` | Speed as stored, mm/s | pen speed **as a percent**, clamped to 0.1 .. 100 |
| `numPasses` | Passes | repeat count |
| `priority` | position in LightBurn's layer list | order of pens |
| `doOutput` | the Output switch, `0` = off | layer skipped with a note |
| `SubLayer` children | extra sub-layers | ignored with a note; only the main settings are used |

Not used: `minPower`, line interval, scan angle, overscan, kerf, tabs, air
assist, and everything else. See [decisions.md](decisions.md) D6 to D12 for why.

Image layers keep their settings in a separate element (`<CutSetting_Img>`). It
is not read. Images themselves are skipped at the shape level, so nothing is
lost that we support.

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

Attributes `W`, `H`, `Cr` (corner radius). **Centered on its local origin**, so
its corners are at plus and minus half the width and height. Rounded corners are
drawn as quarter circles.

### `Ellipse`

Attributes `Rx`, `Ry`. Centered on its local origin.

### `Path`

Two lists:

- `<VertList>`: points. Each starts with `V`, then `x y`, then optional curve
  handles: `c0x<n>c0y<n>` is the handle leaving the point, `c1x<n>c1y<n>` the
  handle arriving at it. A bare `c0x1` or `c1x1` (no `y` part) means "no handle
  on this side".
- `<PrimList>`: how the points are joined.
  - `L<a> <b>`: straight line from point a to point b.
  - `B<a> <b>`: cubic Bezier from a to b, using a's leaving handle and b's
    arriving handle. A missing handle falls back to the point itself.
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
(The first version of the reader got this wrong.)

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

An image. Skipped with a note.

### Anything else

Skipped and counted in a note ("Skipped 2 shape(s) of unknown type ...").

## Coordinates

- Millimetres, exactly as LightBurn shows them.
- Measured from the device's origin corner. With a bottom-left origin, Y goes
  up. The laser's job format is top-left origin, Y down.
- `Converter` flips according to the `lightBurnOrigin` setting and the workspace
  size from `pattern.json` (defaults: `bottomLeft`, 635 x 458 mm):

```
page_x = (origin on the right  ? width  - x : x) * dpi / 25.4
page_y = (origin on the bottom ? height - y : y) * dpi / 25.4
```

- This is an assumption, not a verified fact. The sample files were saved with
  no real device ("No Machine"). The first job on the laser will show whether
  the default is right. If it is mirrored, change `lightBurnOrigin`.
- Whether the saved coordinates change when `MirrorX` / `MirrorY` are set is
  unknown. That is why the reader only warns.

## From shapes to laser work

Done in `Converter.Convert(Settings, LbrnProject, name)`:

1. Layers are ordered by `priority`, then `index`. Layers with no shapes and
   `Tool` layers are dropped. Output-off and `Image` layers are dropped with a
   note.
2. Each remaining layer becomes a pen: power = `maxPower` clamped to 0 .. 100,
   speed = `speed` clamped to 0.1 .. 100, passes = `numPasses`.
3. `Cut` layer: every sub-path is a cut.
4. `Scan` / `Offset` layer: all closed sub-paths together are one even-odd fill.
   Open sub-paths are skipped with a note.
5. Curves were already flattened by the reader at 0.15 mm steps.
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

## LightBurn's local API (not used yet)

LightBurn 2.2 added a local HTTP API as a Labs feature. Read from LightBurn's
documentation on 2026-12-02; not tried.

- Listens on the local machine, port 19520. A client pairs first with
  `POST /api/connect`.
- `GET /api/project` reports the open file's name, whether it is modified, and a
  shape count.
- `GET /api/cuts` reports each layer's speed, min and max power, passes, mode.
- It does not return geometry, so it cannot replace reading the file.

Planned use: find the file that is open, and warn when it has unsaved changes.
