# Architecture

One class library with all the logic, two thin apps, one test project. One type
per file; the file is named after the type; folders group by subject and match
the namespace.

    src/MercuryLaser/            the library (one package: Clipper2)
    src/MercuryLaser.Cli/        console app, builds as "mercury"
    src/LaserSend/               Windows Forms window
    src/MercuryLaser.Sim/        the simulated laser, without a window (docs/simulator.md)
    src/LaserSim/                its Windows Forms window
    tests/MercuryLaser.Tests/    xUnit tests
    tools/render_job.py          decode a job to a summary and a picture
    tools/make_icon.py           draws the LaserSend icon
    assets/                      the icon as one PNG per size (16 to 256)
    lightburn/Mercury.lbzip      the LightBurn device to import: a zip with a manifest and the device as JSON
    pattern.json                 settings, copied beside each program by the build
    .editorconfig                style rules
    Directory.Build.props        settings shared by every project

## Data flow

```
 .lbrn2 ─> LbrnReader ─> LbrnProject ─> LightBurnConverter ─┐
                                                            ├─> PenWork[] ─> JobBuilder ─> JobWriter ─> LaserJob ─> JobSender ─> print server ─> laser
 .oxps ──> XpsReader ──> XpsPage ─────> XpsConverter ───────┘
```

`DrawingConverter.ConvertFile(settings, path)` turns a file into a job. It
picks the left-hand side by file extension and returns a `LaserJob`: the bytes
and a text report.

Experiments (D62) skip the readers: each step makes its own `PenWork` for
`JobBuilder`, or, for forms `JobBuilder` cannot write, calls `JobWriter`
directly. Either way the result is a `LaserJob` that goes through
`JobLimitCheck` and then the same sender.

The Material test window (D72) makes `PenWork` for `JobBuilder` too, one job per 16 settings, and
uses the same limit check and sender.

Sending, from a click on Send in the window (D64):

```
 SendGate (may Send be used?) ─> SendApprover (re-read the drawing, ask, check it again) ─> SendRunner ─> JobSender
                                                                                              └─> SendLog, ActivityLog
```

`SendRunner` is the one way a job goes out: the main window, the Experiments window and
`mercury send` / `--send` all use it, so every send is in the same two logs. The command
line has no window to ask questions in, so it starts at `SendRunner`.

## The library, by folder

### `Workflow`: what the window decides, without the window

| Type | Role |
|---|---|
| `DrawingConverter` | `ConvertFile`: a drawing file to a job, by its extension. Takes the page to send for a LightBurn file; none means the page showing at the save |
| `PreparedJob` | A job with the settings it was made with |
| `SendGate` | Whether Send may be used: a good job, settings that can reach the laser, nothing blocking, nothing under way. `Busy` is from the click until the job has gone; nothing on screen may change then |
| `SendApprover`, `SendApproval` | From the click to the go-ahead: looks for a second LightBurn window, re-reads the drawing, asks the one question (`SendConcerns`), then checks both again, because the question can stay open for minutes. A drawing that changed meanwhile is not sent |
| `FollowPlan`, `FollowAction` | What the window does with one answer from LightBurn: open the file, show it again in new units, forget the permission, block sending |

### `Machine`: the laser and its job format

| Type | Role |
|---|---|
| `MercuryMachine` | Constants: 16 pens, 597 x 410 mm table (measured, D54 and D56; the biggest bed allowed), DPI choices, the X offset, the run-up padding formula (and a scaled form for experiment 15), the 3D mode level (`DepthByte`), and the stamp experiment's shoulder levels (`ShoulderTable`, `GrayLevel`, `GrayTop`, from the driver's code) |
| `PenSetting` | One pen's speed and power in job units (`VS`, `FS`). `FromPercent` converts from what people type. `Unused` is zero power. |
| `JobCommands` | Reads a finished job's plain commands, skipping names and row contents. For the checks below |
| `SettingsBlockCheck` | Refuses a job whose settings are not in full sets of 16 (D66). `JobSender` runs it on every send |
| `ZeroPowerCheck` | Refuses a job that works with a setting at power 0, because the laser burns there anyway (D67). `JobSender` runs it on every send |
| `RasterRowEncoder` | Packs one engraved row (length, run-length pairs, terminator) and mirrors a row for right-to-left travel |
| `JobWriter` | Writes one job: header, `EngraveBitmap` / `FillRect`, `CutPath`, `Finish`. Tracks the head and the current pen so every move is relative. Engraving must come before cuts. Sends each picture's rows in the job's `EngraveOrder`. `EngraveGray` sends 3D mode rows (Grayscale pictures and two experiments; never in one job with ordinary rows). Experiments only: `RedefinePens` (settings sent again partway), `Probe` (an HP-GL shape command) |
| `JobOptions` | How a job is written apart from the drawing: the air mask (`RS`), rows in one direction, row step, bottom up, run-up scale, relative start, extra header pens. Every default is the old driver's form, so a default job is unchanged byte for byte. `For(EngraveOrder)` and `With(EngraveOrder)` turn front to back (D60) into `BottomUp`; ordinary jobs set nothing else, only experiments do (job-format.md section 12) |
| `ShapeProbe` | The HP-GL shape command a probe sends: circle, arcs, rectangles, wedge, curves (experiment 22) |
| `EngraveOrder` | Back to front (the old driver's way) or front to back (with the airflow, D60) |

### `Geometry`: shapes and pixels

| Type | Role |
|---|---|
| `Point2` | A point with fractional coordinates (mm, 1/96 inch or pixels, depending on where it is) |
| `PixelPoint` | A whole-pixel position on the page |
| `Affine` | A 2D transform in the six-number form both file formats use |
| `Rgb` | A plain color: a shape's color in a printout, or a LightBurn layer's color |
| `Subpath` | One outline, flattened to straight segments, open or closed |
| `MonoBitmap` | A 1-bit picture in the laser's row layout. Finds its inked bands and copies rows out |
| `RowRange` | A run of whole rows of a bitmap |
| `GrayBitmap` | One level per pixel, for 3D mode rows (`JobWriter.EngraveGray`). Copies rows out like `MonoBitmap` |
| `Hatch` | Parallel lines at an angle clipped to a convex outline, zigzagging; angled fill and cross-hatch as line work (experiment 14) |
| `PolygonRasterizer` | Fills outlines into a `MonoBitmap`: scanline, pixel centers, even-odd or nonzero |
| `PathSimplifier` | Drops repeated points and merges collinear runs before cutting, and makes curves of fewer, longer pieces (D71) |
| `KerfOffset`, `KerfResult` | Moves closed outlines outward or inward by the kerf, holes the other way, and counts what it could not do (D69). The only user of Clipper2 |
| `CutNesting` | Which cut paths lie inside which closed outlines, and how deep: so holes are cut before the part around them |
| `BoundingBox` | The upright box around some points |
| `Length` | Millimetres per inch, and millimetres to pixels and back |

### `Imaging`: pictures

| Type | Role |
|---|---|
| `PngDecoder` | Reads the PNG LightBurn keeps in a picture into gray. No package: zlib from .NET, every PNG kind but interlaced. Color to gray by Rec. 601 luma, see-through counts as white |
| `GrayImage` | A picture as one byte of gray per pixel, 0 black |
| `ImageAdjustments` | LightBurn's Gamma, Brightness and Contrast on a picture, applied with the usual formulas (close, not exact); Enhance is only reported |
| `DitherMethod` | Threshold, Ordered (Bayer), Floyd-Steinberg, Jarvis, Stucki, Atkinson |
| `ImageRasterizer` | Draws a placed picture into a `MonoBitmap`: maps each job pixel back into the picture (several samples when the picture is finer), then dithers row by row (serpentine, three rows of error kept). `DrawDepth` fills a `GrayBitmap` instead, for Grayscale |

### `LightBurn`: reading `.lbrn2`

| Type | Role |
|---|---|
| `LbrnReader` | Opens the file, reads the layers, hands shapes to the walker |
| `LbrnShapeWalker` | Turns each shape into outlines on its layer. Holds the shared point and segment lists and the skip counts. Walks every page but keeps only the chosen page's shapes |
| `LbrnPageLayout` | Where each page is in the file (D59): names, the group holding each later page, the page showing at the save, and whether the layout is one seen in real files |
| `PageNotFoundException` | A page was asked for that the file does not have |
| `LbrnPathParser` | Parses a path's two text lists |
| `LbrnVertex`, `LbrnPrimitive` | A path point with its handles; a segment joining two points |
| `LbrnOutlines` | Builds outlines for rectangles, ellipses and curves |
| `LbrnImage` | One picture: its gray pixels, size, transform and adjustments, and how its pixels map onto the workspace |
| `LightBurnImageMode` | An Image layer's Image Mode (`ditherMode`) to a `DitherMethod`, Grayscale, or a note saying why the layer is skipped |
| `LbrnProject`, `LbrnLayer` | The result: layers with settings and outlines, the device name the file was saved for, the page names, which page was read and which was showing at the save, plus notes. The converter refuses only pages stored in a way not seen in a real file |
| `LayerKind` | What a layer does: Line, Fill, Offset Fill, Image, Tool, or unknown. `LbrnLayer.Kind` is the one place the file's words are understood |
| `LightBurnOrigin` | The corner LightBurn measures from. `LightBurnConverter.OriginOf` reads it from the file's mirror flags; it is not a setting |
| `LightBurnPalette` | The fixed color of each LightBurn layer, by layer number |
| `LightBurnConverter` | Layers to `PenWork`: mode, power, speed, passes, order, and the coordinate flip |
| `LightBurnResolution`, `ResolutionChoice` | The job DPI from the Fill layers' line interval and the Image layers' DPI, and warnings for a DPI the laser lacks, layers that disagree, PPI or frequency switched on (D50) |

Format details: [lightburn-file-format.md](lightburn-file-format.md).

### `LightBurn/Api`: asking LightBurn what is open, and checking its machine

| Type | Role |
|---|---|
| `LightBurnApiClient` | The HTTP calls we make: `Pair` (ask permission for `project` and `state`, get a secret), `GetOpenProject`, `GetUnits` (`/api/units`), and `GetRawAnswer` (any GET, printed in full by `mercury lightburn`) |
| `LightBurnApiToken` | The per-minute token computed from the secret |
| `OpenProjectInfo` | LightBurn's answer: file name, unsaved-changes flag, shape count, and the device |
| `LightBurnDeviceInfo` | The device's name, working-area size and distance units, exactly as LightBurn reported them |
| `LightBurnWindows` | Counts running copies of LightBurn. More than one means following has no single answer |
| `MachineSetupCheck` | Decides what the reported size means (millimetres) and compares it with the settings. Returns the problem in plain words, or null |
| `OpenFileLocator` | Turns the reported name into a path on disk |
| `LightBurnFollower` | One look at LightBurn, turned into a `FollowUpdate`: what happened, which file, what to tell the person, and any machine setup problem. Refuses (`SeveralWindows`) when more than one LightBurn window is open |
| `FollowState`, `FollowUpdate` | The outcome and its message |
| `LightBurnApiException`, `LightBurnApiProblem` | What went wrong, in four kinds: not running, not authorized, declined, unexpected |

### `Xps`: reading XPS printouts (parked route)

| Type | Role |
|---|---|
| `XpsReader` | Opens the zip, finds the first page |
| `XpsPageReader` | Walks the page: canvases, paths, brushes, resources, transforms |
| `XpsGeometryParser` | Parses path data (M, L, H, V, C, Q, S, Z) into outlines |
| `XpsPage`, `XpsShape` | The result: colored shapes, plus warnings |
| `XpsConverter` | Shapes to `PenWork` by nearest pen color |

### `Conversion`: the shared back end

| Type | Role |
|---|---|
| `PenWork` | Everything one pen has to do: fills, pictures and cuts in page pixels, with power, speed, passes. Two flags only experiments change: `AirWhileEngraving` (default on) and `KeepEveryPoint` (skip `PathSimplifier`) |
| `FillRegion` | Outlines filled together, with their fill rule |
| `PlacedImage` | A picture to engrave, as dots or depth: its adjusted gray pixels, the transform onto the page, and the dither |
| `JobBuilder` | Validates, checks the table bounds, engraves all fills and pictures (in pen order, or front first), cuts all paths (inner ones first, flagging outlines cut too early), writes the report, parks the head. Passes `JobOptions` through to the writer exactly as given; only when none are passed does the `engraveOrder` setting choose the row order and the order of fills. Its bed check and park (`Bed`, `CheckOnBed`, `ParkAtPageX`, internal) are shared, through `WriterJob`, with every experiment that writes with `JobWriter` directly, except 18, whose job starts wherever the head is, so it has no place on the table to check and no park |
| `CutPlanner` | Internal: the order of the cuts (D61), and a note for each outline cut before something inside it |
| `JobReport` | Internal: the text report, from the pen rows, the placement and the notes |
| `CutOrder` | How cuts are ordered: as listed, inner first in each layer (LightBurn's default), or inner first across layers |
| `CutItem` | One placed cut path with its pen and nesting depth |
| `EngraveArea` | One pen's bitmap placed on the page (with a level per pixel in 3D mode), or a band of it when engraving front to back |
| `BedInUse` | Internal: the bed the table check uses, in mm (the Settings bed, never bigger than the table) |
| `PenPalette` | A color per pen, filled into a picture whose shapes have none (the Experiments window's pictures) |
| `PenSummary` | One row of the pen list: settings, what it will do, and its color |
| `SpeedUnit` | One of LightBurn's four speed units: converts and writes a speed from mm/s for showing. Never changes the job |
| `DistanceUnit` | mm or inches: writes a length or size from mm for showing. Never changes the job |
| `DisplayUnits` | The speed and distance unit together, as LightBurn reports them; `Default` is mm/s and mm |
| `LaserJob` | The bytes and the text report, plus the same information in pieces for the window: pen rows, placement, notes, warnings, the picture of the job, the thumbnail LightBurn saved in the file (only with the page it shows), and the pages of a multi-page file |
| `DrawingPages` | A multi-page LightBurn file's page names, the page in the job and the page showing at the save |
| `JobPicture`, `PictureShape` | The placed shapes in millimetres on the laser's table, for drawing what the job will do |
| `WorkBox` | The box round a job's work, or round the whole test it is a part of (`LaserJob.WholeTest`). What is dragged on the table picture, kept on the table (`KeptOnTable`) |
| `OriginMark` | Where the drawing's 0, 0 sits on the table and which way x and y grow, so the picture can mark that corner |
| `TableFit` | Fits the table into a rectangle of screen pixels and maps points onto it |

### `Sending`

| Type | Role |
|---|---|
| `JobSender` | Chooses LPR or raw from the settings, and tries again when the print server does not answer, but only while none of the job has gone out. `WhyNotReady` says what is missing from the settings (address, queue name). `CheckConnection` tests the way to the print server without sending a job |
| `SendRunner`, `SendResult` | One send with its line in the send log and its lines in the diary. A failed send is a result, not an exception |
| `RetryPlan`, `SendProgress`, `SendOutcome` | How long to wait before each further try; what to tell the person while waiting; how many tries a send took |
| `SendFailedException` | A send that failed: the message for the person, whether anything had gone out, whether waiting may help, and the system's own wording for the log |
| `ActivityLog` | A plain text diary beside the send log: every send, every try, every connection check, with the technical cause of each failure |
| `ConnectionCheck`, `QueueAnswer` | The outcome of that check, and what the print server said about the queue |
| `SendLog`, `SendRecord` | The record of every send: one JSON line per attempt and the last 100 jobs kept as files. Also answers "was this same job just sent?" and, for experiments, "was this job ever sent?" (`LastSuccessful`) |
| `SendConcerns` | Turns a machine mismatch, unsaved changes and a just-sent job into one question to ask before sending. `SentAgain` is the repeat-send sentence on its own, for the Experiments window |
| `SendReadiness` | The "Not ready to send. ... Click Settings." status for settings that cannot send, shared by both windows |
| `SentStatus` | The "Sent at ... Press Start on the laser." status, or "do not press Start" for a job that should wait in the laser (experiment 21) |
| `LastSentJob` | The bytes of the last job a window sent, so a repeat can be asked about |
| `QueueNameFinder` | Reads the print server's web pages (front page, then its links and frames) looking for a queue name by its shape |
| `LprClient` | RFC 1179, job sent as a raw file. `AskAboutQueue` names the queue, reads the answer, and aborts |
| `RawTcpClient` | Connect, write, close |
| `JobBytes` | Writes the job in 16 KB pieces, 20 seconds allowed for each, reports the percentage as it goes, and says how far it got when it fails (D57) |
| `TcpConnection` | Connects with an 8 second limit. A failure names the address and says what it means in plain words; the system's error text goes to the log |

### `Release`: what this build is called and where updates come from (D63)

| Type | What it is for |
|---|---|
| `AppVersion` | The version a person sees, without the commit the build adds after a `+` |
| `InstallMarker` | Remembers that the updater is at work, so a window opened too soon steps aside instead of being closed by it |
| `ReleaseInfo` | The package ID and this repo's address, which installed copies depend on, so they never change. Also the program's name |
| `UpdateState`, `UpdateResult` | How a look for a newer version came out, and what to tell the person who asked |

### `Experiments`: the guided experiments (D62)

| Type | Role |
|---|---|
| `Experiment`, `ExperimentStep` | One experiment: number, group, dad's title, the "For Chris" text, whether it is only for when Chris asks, its parameters and its steps. A step has dad's text (material, setup, what to look for, what to do if something goes wrong), a build function or none, `StartAfterSending`, and `BuildJob`, which builds and turns an off-table refusal into words for experiments |
| `ExperimentGroup`, `ExperimentGroupText` | The five groups and their headings |
| `ExperimentCatalog` | `All`, every experiment in order, `Get(number)`, and the `Retired` numbers |
| `BlockFont` | The one built-in label font (5 x 7 dots) for experiment 27 |
| `TestPicture` | The built-in gray picture for experiment 28 (ball, white-to-black strip, fine lines) |
| `ExperimentParameter`, `ParameterUnit` | A named number or list with its default, range, count limits and unit |
| `ExperimentValues` | The numbers one experiment uses: defaults plus valid overrides. `Describe()` marks the changed ones |
| `ExperimentOverrides`, `ExperimentLimits` | Reads `experiments.json` (current folder, then beside the program): limits (power 100, speed 90 by default) and per-experiment numbers. Bad content becomes plain `Problems`, never an exception |
| `ExperimentContext` | What a step's build gets: the settings, the values, and the stamp picture for experiment 25 |
| `ExperimentLayout` | Where experiment work goes: 10 mm from the left, 10 mm up from the front of the bed in use, or where dad dragged it (`ExperimentContext.MoveMm`, D76) |
| `JobLimitCheck` | Reads a finished job's bytes and warns about every selected pen above the limits, including pairs sent partway. Fails closed. `SettingsBlockCheck` and `ZeroPowerCheck` are the other gates, at Send |
| `ExperimentSendCheck`, `SendDecision`, `SendDecisionKind` | Before sending: refuse over the limits, ask about a repeat, or send |
| `MaterialSize` | How big a piece of material a step needs, worked out from the job's picture: whole inches, measured from the front left corner of the table, with 15 mm to spare. Once the work was dragged, it also says where the shapes start. Experiments 5 and 18 give the size in their own words instead (`MaterialGivesSize`) |
| `DadText` | The banned words and the check that dad's text avoids them |
| `StepSheet`, `StepSection` | What the window shows for a step, in order: heading, sections, the send line (`SendLine`, or `SendOnlyLine` for experiment 21) and the "For Chris" line |
| `ExperimentMenu`, `ExperimentMenuEntry` | The dropdown's entries: group headings and experiments, and which are selectable |
| `FieldEditGate` | Keeps experiment 25's job in step with its typed fields: no send while a rebuild is due |
| `StampInput` | The stamp picture and its angle, depth and mirror choice, from the window |
| `StampArtwork` | Frames stamp text in an oval ring; the default block T for the command line and tests; `Inverted`, `Mirrored`, the size check |
| `StampShoulder` | Turns a standing picture into 3D mode levels with a sloped shoulder (our own slope, job-format.md section 12) |

`Experiments/Catalog` holds one static class per experiment (`MaterialSettingsExperiment` 1,
`FaintestMarkExperiment` 2, `OutlinePowerExperiment` 4,
`MeasuringSheetExperiment` 5, `PassesExperiment` 6, `AirExperiment` 7,
`ResolutionExperiment` 8, `CuttingThroughExperiment` 9, `CutWidthExperiment` 10,
`SameSpotTwiceExperiment` 11, `CornersExperiment` 12, `RowDirectionExperiment` 13,
`AngledFillExperiment` 14, `RunUpExperiment` 15, `RowSpacingExperiment` 16,
`BottomUpExperiment` 17, `RelativeStartExperiment` 18, `PenChangeExperiment` 19,
`MemoryExperiment` 21, `ShapesExperiment` 22,
`StampExperiment` 25,
`GrayMatchExperiment` 26, `MaterialGridExperiment` 27, `DotsOrShadesExperiment` 28, `ReadAheadExperiment` 29; 3, 20, 23 and 24 are retired), each with
an `Experiment` property, plus internal helpers: `ExperimentShapes` (fill squares and
outlined boxes), `FillSettingsText` and `ChrisAsksText` (shared lines of dad's text),
`WriterJob` (picture, report, bed check and park for jobs written with `JobWriter`
directly) and `ProbeShape` (one probe of experiment 22). `ChrisAsksText.WaitForChris`
is the first line of experiment 25's step 2.

### `MaterialTests` (D72)

| Type | Role |
|---|---|
| `MaterialTestSpec`, `MaterialTestAxis`, `MaterialTestLayer`, `MaterialTestParam`, `MaterialTestMode` | What is set in the window, in mm/s and mm: rows, columns, the material setting, text and border |
| `MaterialTestBuilder` | The spec to jobs: values, layout, text strokes, one pen per setting, 16 pens to a part |
| `ShadedSquares` | Filled squares in 3D mode: one setting for each speed, powers as levels, so a big grid is one job |
| `MaterialTest` | The finished parts, where the test lands, and its pictures (on the table and close up) with one part in black |
| `MaterialTestPreset`, `MaterialTestStore` | The presets that come with the program, the saved ones and the last test (`material-tests.json`) |

### `Calibration`

`TestPattern` builds the grid of squares (any powers and speeds, up to 16 pens with the cut
around them; 13 by default) as `PenWork` for `JobBuilder`, and its legend.

### `Configuration`

`LaserSettings` is everything in `pattern.json`. `PenSpec`, `GridSpec` and
`CutoutSpec` are its nested parts. `Load(path)` reads a file; with no path it
looks in the current folder, then beside the program, then uses defaults.
`Parse(json)` reads text. `Copy()` is a copy to change. `SendMethod` is `Lpr` or `Raw`;
`SendMethodConverter` reads it from the file and refuses anything else.

`AppPaths` says where the program keeps its things: the state file, the sent jobs and the
diary. Tests make one for a folder of their own.

`LocalState` is separate: things remembered per person on one computer
(LightBurn's permission secret, whether to follow LightBurn, the last folder,
where the laser is: address, queue name, send method, and the bed size in
inches, as set on the window's Settings page). It lives in the user's
application data folder as `LaserSend/state.json`. `ApplyTo(settings)` puts the
saved values over the ones from `pattern.json` (the bed becomes
`workspaceWidthMm` / `workspaceHeightMm`), and `SettingsInUse()` loads the settings file
and does that in one call. `Save()` writes to the file it was read from. `BedSize` reads inches as typed and
checks a bed against the head's travel. Both apps do that; the command line skips it
when `--config` names a file.

## The apps

- `MercuryLaser.Cli/Program`: `make`, `convert`, `send`, with `--config`, `-o`
  and `--send`, plus `lightburn`, which prints what LightBurn reports as open
  and whether its machine matches the settings (`DescribeMachine`), and
  `experiment list | <n> [<step>]` (`ExperimentCommand`), which prints the
  catalog or writes `E<n>S<m>.prn` files and never sends.
  Expected errors become `Error: ...` and exit code 1. `Run(args, paths)` is the whole
  command line with the folder for its logs and state as an argument, for tests.
- `LaserSend/MainForm`: a bar with Open, the Follow LightBurn tick box and the
  file name. Under it, inside a margin: a red strip when LightBurn's machine
  does not match, a note line about LightBurn, the pen list, the picture
  LightBurn saved in the file on the right, the details (placement and notes)
  under the list, a status line, and the big green Send button along the
  bottom. `Prepare()` converts and shows the job; `SendAsync()` gets the
  go-ahead from `SendApprover` and sends on a background thread. While following,
  a timer calls `LightBurnFollower.Check` every 2 seconds and does what
  `FollowPlan` says, unless a send is under way. `BlockSending`
  turns Send off while more than one LightBurn window is open. `ApplyColors()`
  sets the few colors that are ours and runs again when Windows changes its
  colors. An Experiments... button after Settings opens `ExperimentsForm`; it
  is off while the main window sends.
- `LaserSend/MaterialTestForm` (D72): opened by the Material test... button, modal. The boxes,
  the pictures, and Send for one part at a time. Any change turns Send off until the test is built again,
  and starts over at part 1. `NumberField` is a number box with its unit in it; `PresetNameForm`
  asks for a preset's name.
- `LaserSend/ExperimentsForm` (D62): opened by the Experiments... button after
  Settings, modal. The dropdown of experiments, the big "EXPERIMENT n - STEP m
  OF k" heading, the step's text and the "For Chris" line, the job on the
  table, Back / Send / Next, and a status line. Builds each step when it is
  shown, runs `JobLimitCheck` then and again at Send, and refuses on any
  warning. Settings are the main window's (`pattern.json` plus `LocalState`).
  Never seen running.
- `LaserSend/JobSendRunner`: runs `SendRunner` without holding up the window and shows
  how it goes in the status line, with a bar and a percentage. Shared by both windows.
- `LaserSend/SendQuestion`: the Yes / No question box, No the default, shared
  by both windows.
- `LaserSend/StampFields`, `LaserSend/StampDrawing`: experiment 25's boxes
  (text, font, angle, depth, mirror) and the drawing of the text with a
  Windows font into a black and white picture, framed by `StampArtwork`.
- `LaserSend/SettingsForm`: the Settings page. Address, queue name, LPR or raw,
  a Check connection button, the bed size in inches, Save and Cancel. Saves into `LocalState`. Sizes
  itself to its contents.
- `LaserSend/FieldBox`: a one-line box to type in, with an edge we draw
  ourselves (thicker and in the highlight color while typing).
- `LaserSend/JobPictureView`: draws the job on the laser's table (outline, home
  corner, engraved areas, cut lines in layer colors).
- `LaserSend/PenListView`: the pen list. One row per pen, with the LightBurn
  layer's own color in the first cell.
- `LaserSend/UpdateCheck`: gets a newer release when the window opens, or when
  Check for updates on the Settings page is clicked, and installs
  it after the window has closed, unless another copy is running (D63). The only
  class that uses Velopack.
- `LaserSend/MessageStrip`: a colored strip with one message and its own gap
  to the next thing. Used for the machine warning, the LightBurn note and the
  status line.
- `LaserSend/Theme`: every color and font the window uses. Mostly Windows'
  system colors; the strips and the Send button have a light and a dark
  version. `MessageKind` picks a strip's colors.
- `LaserSend/LaserSend.ico`: the icon, a laser head firing onto wood. It is the
  exe's icon (`ApplicationIcon`) and is also embedded so the window can show it
  in its title bar. Drawn by `tools/make_icon.py`; sizes of 32 pixels and under
  use a simpler version of the picture.
- `LaserSend/OneWindow`: lets one window be open at a time. A second Laser Send brings
  the first forward and ends (D46).
- `LaserSend/Program` turns on "follow Windows' light or dark setting", starts
  the window, and opens a file named on the command line.

## Units and coordinates

| Where | Unit | Origin |
|---|---|---|
| LightBurn file, `LbrnProject` | mm | The origin corner the file was saved for (its `MirrorX` / `MirrorY` flags; front left on dad's device: Y toward the back) |
| XPS file, `XpsPage` | 1/96 inch | top left of the printed page |
| `PenWork`, `JobBuilder` | page pixels, fractional (`Point2`) | top left of the table, Y down |
| `JobWriter` public methods | page pixels, whole (`PixelPoint`) | same |
| Inside the job | machine pixels = page pixels + `MercuryMachine.XOffset` in X | same |

Speed and power: settings use 0.1 to 100 and 0 to 100. The job uses
`VS` = speed x 10 and `FS` = power, held in `PenSetting`. LightBurn layers
give speed in mm/s; `LightBurnConverter` turns it into the percent with
`MercuryMachine.SpeedPercent` (1067 mm/s = 100%) and keeps the mm/s on the
`PenWork` and `PenSummary` so both can be shown.

## Settings reference (`pattern.json`)

| Key | Default | Used by | Meaning |
|---|---|---|---|
| `host` | `192.168.1.43` | send | Print server address |
| `sendMethod` | `lpr` | send | `lpr` or `raw` |
| `lprQueue` | `PS-XXXXXX-P1` | send (lpr) | Queue name on the print server. Sending is refused while it still contains `XXXXXX`. |
| `lprPort` | `515` | send (lpr) | TCP port. Only the tests change it. |
| `rawPort` | `9100` | send (raw) | TCP port |
| `dpi` | `500` | all | Job resolution: 1000, 600, 500, 300, 250 or 200. Only 500 has been seen in a real job. |
| `parkTopRight` | `true` | all | Park the head after the job |
| `workspaceWidthMm`, `workspaceHeightMm` | `597`, `410` | all | The bed, from the home corner. Must match the LightBurn device. The Settings page's bed size (inches) wins over these (D52) |
| `originXmm`, `originYmm` | `30`, `20` | make | Top-left corner of the test pattern |
| `cellMm`, `gapMm`, `marginMm` | `20`, `5`, `5` | make | Test pattern geometry |
| `fill`, `outline` | see file | make | `powers` (3 columns) and `speeds` (2 rows) for each block |
| `cutout` | power 100, speed 2 | make | The outer cut; `enabled` turns it off |
| `pens` | 4 pens | XPS | Color, power, speed, cut, engrave for each drawing color |
| `moveTopLeftToXmm`, `moveTopLeftToYmm` | unset | XPS | Put the drawing's top-left corner at a fixed spot |

`experiments.json` (optional, found the same way) holds the experiment limits
(`limits`: `maxPower` 100, `maxSpeed` 90) and per-experiment numbers keyed by
experiment number. `mercury experiment list` names every number. See setup.md.

## Error handling

- Expected problems throw with a message written for the person at the laser:
  what is wrong and, where possible, what to do.
- Skipped content is not an error. It becomes a `Note:` line in the report.
- The console prints `Error: <message>` and exits 1. The window shows "This file
  can't be sent:" plus the message and disables Send.

## Known rough edges

- `pattern.json` is a leftover name from the first step.
- When a file is refused as "nothing to do", the notes that explain why are lost.
- Each engrave pen rasterizes its own bounding box into memory. Fine for text
  and shapes; a full-table fill at 1000 DPI would be about 56 MB per pen.
- The picture in the window is LightBurn's thumbnail of the file as saved. It is
  not drawn from the job, so it also shows layers that are switched off or
  skipped. A picture decoded from the job itself would be the honest preview.
- The job name sent by the test pattern and the LPR control file still say
  "MercuryTest". Harmless, and changing it would change the bytes.
