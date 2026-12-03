# Architecture

Small on purpose: four source files of real code and one window.

## Data flow

```
 .lbrn2 file ──> LbrnReader ──> LbrnProject ──┐
                 (Lbrn.cs)      layers, each   │
                                with outlines  ├─> Converter.Build ──> JobWriter ──> byte[] job ──> Sender ──> print server ──> laser
 .oxps file ───> XpsReader ───> XpsPage ──────┘    (Converter.cs)     (Program.cs)                (Program.cs)
                 (Xps.cs)       colored shapes     pens, raster,
                                                   ordering, report
```

Entry points:

- `MercuryTest` console (`Program.Main` in `Program.cs`): `make`, `convert`, `send`.
- `LaserSend` window (`LaserSend/MainForm.cs`): calls `Converter.ConvertFile`
  and `Sender.Send`. Nothing else.

## Files

### `MercuryTest/Program.cs`

| Type | Role |
|---|---|
| `Settings`, `PenSpec`, `GridSpec`, `CutoutSpec` | Everything in `pattern.json`. `Settings.Load(path)` reads JSON with comments and trailing commas. With no path it looks in the current folder, then beside the program, then falls back to defaults. |
| `Mercury` | Machine facts: 16 pens, 635 x 458 mm table, DPI choices, `XOffset(dpi)`, `RasterPadBytes(vs, dpi)`. Constants come from the driver's INI. |
| `JobWriter` | Writes one job. Constructor writes the header (pen table). `EngraveBitmap` / `FillRect` add engraved rows, `CutPath` adds cuts, `Finish` ends the job and returns the bytes. Engraving must come before cuts; it throws otherwise. Tracks head position and current pen so every move is relative, as the format needs. |
| `TestPattern` | The 13-pen test job and its legend. |
| `Sender` | `SendLpr` (RFC 1179 on port 515, raw "l" file) and `SendRaw` (plain TCP). 8 s connect timeout, 20 s read/write. |
| `Program` | Command line. Turns expected exceptions into `Error: ...` and exit code 1. |

### `MercuryTest/Lbrn.cs`

`LbrnReader.Read(path)` returns an `LbrnProject`: layers (`LbrnLayer`), each with
its settings and the outlines (`Subpath`) of every shape on it, already
transformed to workspace millimetres and with curves flattened. Notes about
skipped items go in `LbrnProject.Notes`. Format details:
[lightburn-file-format.md](lightburn-file-format.md).

### `MercuryTest/Xps.cs`

`XpsReader.Read(path)` opens the XPS zip, reads the first page, and returns
colored `Shape`s (fill color, stroke color, sub-paths). Also home to the small
shared geometry types: `Rgb`, `Affine`, `Subpath`. `GeometryParser` handles the
XPS path mini-language (M, L, H, V, C, Q, S, Z; arcs are not supported).

### `MercuryTest/Converter.cs`

- `ConvertFile(settings, path)`: picks the reader by extension.
- `Convert(settings, LbrnProject, name)`: LightBurn front end. One `PenWork` per
  layer. Flips coordinates from LightBurn's origin corner to page pixels.
- `Convert(settings, XpsPage)`: XPS front end. Nearest-color pen from
  `settings.Pens`; stroke = cut, fill = engrave.
- `Build(...)`: the shared back end.
  1. Refuses empty jobs, more than 16 pens, out-of-range power or speed.
  2. Finds the drawing's bounds; refuses anything off the table.
  3. For each pen with fills: rasterizes all its fills into one 1-bit bitmap
     (`FillPolygon`, scanline, pixel centers, even-odd or nonzero) and hands it to
     `JobWriter.EngraveBitmap`, once per pass.
  4. For each pen with cuts: rounds to pixels, merges collinear runs (`Tidy`),
     and hands each path to `JobWriter.CutPath`, once per pass.
  5. Builds the text report (pen table, size, position, notes).
  6. Ends the job, parking the head if `parkTopRight` is on.

Returns `(byte[] Job, string Report)`.

### `LaserSend/MainForm.cs`

One form: Open button, Send button, file name, read-only report box, status
line. Drag and drop of a file works too. A file name on the command line is
opened at start (so "Open with" works). `Prepare()` converts and shows the
report; `SendAsync()` calls `Prepare()` again and then sends on a background
thread. Errors are shown in the report box or the status line, never as a crash
dialog.

`LaserSend.csproj` compiles `..\MercuryTest\*.cs` and copies `pattern.json`
beside the program. `StartupObject` picks the window's `Main` over the console's.

### `tools/render_job.py`

An independent decoder for the job format, in Python. Prints a summary and the
command stream, validates every engraved row, and can draw a picture (needs
Pillow). It shares no code with the C# writer, which is the point.

## Units and coordinates

| Where | Unit | Origin |
|---|---|---|
| LightBurn file, `LbrnProject` | mm | LightBurn's origin corner (assumed bottom left, Y up) |
| XPS file, `XpsPage` | 1/96 inch | top left of the printed page |
| `PenWork`, `Converter.Build` | page pixels (floating point) | top left of the table, Y down |
| `JobWriter` public methods | page pixels (integers) | same |
| Inside the job | machine pixels = page pixels + `XOffset` in X | same |

Speed and power: `PenWork` and settings use 0.1 .. 100 and 0 .. 100. The job
uses `VS` = speed x 10 (1 .. 1000) and `FS` = power rounded (0 .. 100).

## Settings reference (`pattern.json`)

| Key | Default | Used by | Meaning |
|---|---|---|---|
| `host` | `192.168.1.43` | send | Print server address |
| `sendMethod` | `lpr` | send | `lpr` or `raw` |
| `lprQueue` | `PS-XXXXXX-P1` | send (lpr) | Queue name on the print server. Sending is refused while it still contains `XXXXXX`. |
| `rawPort` | `9100` | send (raw) | TCP port |
| `dpi` | `500` | all | Job resolution: 1000, 600, 500, 300, 250 or 200. Only 500 has been seen in a real job. |
| `parkTopRight` | `true` | all | Park the head after the job |
| `workspaceWidthMm`, `workspaceHeightMm` | `635`, `458` | LightBurn | Must match the LightBurn device |
| `lightBurnOrigin` | `bottomLeft` | LightBurn | Corner LightBurn measures from: `bottomLeft`, `topLeft`, `bottomRight`, `topRight` |
| `originXmm`, `originYmm` | `30`, `20` | make | Top-left corner of the test pattern |
| `cellMm`, `gapMm`, `marginMm` | `20`, `5`, `5` | make | Test pattern geometry |
| `fill`, `outline` | see file | make | `powers` (3 columns) and `speeds` (2 rows) for each block |
| `cutout` | power 100, speed 2 | make | The outer cut; `enabled` turns it off |
| `pens` | 4 pens | XPS | Color, power, speed, cut, engrave for each drawing color |
| `moveTopLeftToXmm`, `moveTopLeftToYmm` | unset | XPS | Put the drawing's top-left corner at a fixed spot |

## Error handling

- Expected problems throw with a message written for the person at the laser:
  what is wrong and, where possible, what to do.
- Skipped content is not an error. It becomes a `Note:` line in the report.
- The console prints `Error: <message>` and exits 1. The window shows "This file
  can't be sent:" plus the message and disables Send.

## Known rough edges

- No unit tests. Checks are by decode-and-look (see [testing.md](testing.md)).
- `pattern.json` and the `MercuryTest` name are leftovers from the first step.
- When a file is refused as "nothing to do", the notes that explain why are lost.
- Each engrave pen rasterizes its own bounding box into memory. Fine for
  text and shapes; a full-table fill at 1000 DPI would be about 56 MB per pen.
- `FillPolygon` and the reader are straightforward, not fast. Not a problem at
  this size.
- The window has no preview picture and no memory of the last folder.
