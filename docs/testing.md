# Testing: what is verified, how, and what comes next

Keep the status table current. When something is tried on the laser, change its
row and add the date.

## Status as of 2026-12-21

| Thing | Status | Evidence |
|---|---|---|
| Job format: header, coordinates, raster rows, cuts after raster, job end | Matches one real job | The capture decodes back to the exact drawing |
| Our writer's output is well formed | Checked on a desk | Every job we produce is decoded by `tools/render_job.py` with `bad 0` and the right picture |
| Our writer reproduces the real job | Yes, byte for byte, header through last cut | Unit test `CapturedJobTests` |
| Unit tests | 1547 pass on Chris's Windows PC, 2026-12-25, with the golden cases and D71. Before that, 1494 pass there, 2026-12-25, with D72 and D73. Before that, 1353 of 1354 pass on a Mac, 2026-12-22, with D69. The other, a slow-server timing test in `RawTcpClientTests`, sends too fast there to prove anything, with or without D69. Before that, 1328 pass on Chris's Windows PC, 2026-12-21, with D67. Before that, 1306 pass under real xUnit on a Mac, 2026-12-18, with pictures and 3D mode (D65) merged with the page choice, engrave order, inner cuts first, experiments, releases and the send and follow rules (D59 to D64). The tests as of commit 20ef4cc, before the send and follow rules, passed on Windows (GitHub Actions) in PR #11, 2026-12-18 | The first Windows run caught a Windows-only bug in the send log's file names, now fixed. Before 2026-12-08 they had only gone through a stand-in runner; see below |
| CI on Windows (format, strict build incl. LaserSend, tests, smoke decode) | Green on GitHub, PR #5, 2026-12-16 (run 49856124635) | `.github/workflows/ci.yml` |
| Regression battery (golden cases) | 46 drawings with their exact jobs, 2026-12-23: 40 make a job, 6 are refused. Every expected job decodes with `bad 0` in `tools/render_job.py` | Pins what the code does now, not that the laser cuts it right. `tests/MercuryLaser.Tests/Golden/Cases/README.md` |
| Follow LightBurn (local API client) | Seen working on Chris's PC with LightBurn 2.2.02: pairing, and loading the open file | Screenshot, 2026-12-03 |
| Machine setup check (LightBurn's device size against the settings) | Name and size read from Chris's real LightBurn 2.2.02. The first version got the units wrong and flagged a correct device; fixed, with that case as a test. The fixed version has run against a fake only | Screenshot, 2026-12-03 |
| LightBurn origin corner, read from each file (D55, 2026-12-08; made again as D51) | Front left and back left are read from real files' mirror flags, and a back-left file's decoded job matches the thumbnail LightBurn saved in it. Right-hand corners are inferred and get a note. **Not cut yet** | lightburn-file-format.md, "Coordinates" |
| The origin mark in the window (purple dot, X and Y arrows, the corner's name) | Seen running on Chris's PC, dark mode, 2026-12-25, with a front left file | The data behind it (`OriginMark`) is covered by tests |
| Bed size on the Settings page, in inches (D52) | The fields were seen on Chris's PC, dark mode, 2026-12-25, showing the default size. Changing the size there has **not been tried** | Reading inches, the limits, and what the bed drives are covered by tests |
| Check connection against a real print server | **Not tried.** Checked against a stand-in only, including "some other machine at that address" | It opens a job and cancels it; watch the laser the first time |
| Our writer's output arrives at the laser | Yes: the test pattern showed up on the laser's panel as a job, twice (2026-12-08) | Chris, on site. The second was renamed in the file to `LowerLeftTest` and placed at `originYmm` 383 |
| Our writer's output runs on the laser | Yes, once: the test pattern (`FrontLeftTest`, at `originYmm` 331) ran to the end on cardboard on 2026-12-08. Raster sweeps for the filled squares first, then the vector cuts | Chris, on site. The cut-out measured about 2 1/8 x 6 inches (54 x 152 mm) against 55 x 155 mm drawn. Cardboard burns back, so that shows the scale is right to a few millimetres, no better. It landed just under 1 inch (about 24 mm) up from the front edge and 1 1/16 inch (about 27 mm) from the left edge, against 20 and 30 mm aimed for: within about 4 mm. The laser was not focused for this run. The same job was then run on wood, in focus, the same day: about 24.4 mm up from the front edge and about 32 mm (1 1/4 inch) from the left edge. Both runs put it about 4 mm further from the front than aimed, which says the bed's front edge is about 410 mm from the laser's zero, not 406. The gantry had been moved to the front-left corner for autofocus before the wood run and the job still landed in the same place front to back, so positions are taken from home, not from where the head is |
| Laser applies different power per pen, on cuts | **Yes** (2026-12-19). Experiment 4 step 1 on clean cardboard went from faint to dark in drawing order, powers 10 to 70. The first run, right after experiment 20, came out in the wrong order | "Results" under Experiments |
| Laser applies different power per pen, inside engraving | **A hint, not a test.** On the unfocused cardboard run of 2026-12-08 only two filled squares showed: power 60 at speed 50 best, power 40 at speed 50 faintly. That is the order the settings predict. Repeated on wood, in focus, the same day: all the squares could be told apart, but they did not differ much (Chris) | Chris, on site. So pen changes inside engraving do something. How much, and whether in proportion, is what a wider grid is for: 15 fills from power 40 to 100 and speed 50 down to 10 (`FillGrid15`). That grid ran on wood the same day, a 16-pen job with every pen its own setting: "this all worked, looks great" (Chris). The slower, higher-power squares burned too much to be useful, so the useful engraving range on that wood is at or below about power 40 at speed 50. Which squares looked how was not written down |
| Cuts-only job (no engraving first) | **Runs.** Experiment 4 step 1, five outlines and no fill, ran to the end on cardboard twice (2026-12-19) | "Results" under Experiments |
| Gray rows, 3D mode (`JobWriter.EngraveGray`, `ESC %D;`) | **Works** (experiments 23, 26, 27 and 28, 2026-12-19 and 2026-12-21). A level is **likely** a power of its own, not a share of the pen's: the same levels burned about as dark at pen power 50 as at 100. Ordinary fills looked darker than levels of the same power from 20 up, but the grain ran the other way, so that is **open**. The form is the old driver's: our writer makes two captured 3D jobs byte for byte | `CapturedDepthJobTests`; job-format.md, section 6; "Results, 2026-12-21" under Experiments |
| Experiment 23, gray ramp (ten bands, levels 0 to 99 at power 50) | **Run once** on pine, 2026-12-19: band 1 blank, band 2 faint, 3 to 10 burned, nearly one color but deeper toward the end by feel. It ran after experiment 19 with no restart, so its settings may have been off | "Results" under Experiments |
| LightBurn's Kerf Offset (`kerf`, D69) | **Not cut, and no file with it seen.** Covered by tests that measure the decoded cuts | Save a 20 mm square with a 5 mm hole and kerf set in LightBurn, compare the job picture with LightBurn's Preview, then cut it and measure |
| Cuts inside an outline before it, from LightBurn's Optimization Settings (D61) | **Not run on the laser.** Decoded with `bad 0` on a made-up file (hole cut before its outline, the warning for another layer inside it). Reading `Optimize_ByLayer` as a place in a list is inferred, and LightBurn's Preview has not been compared on a nested file | Save a file in LightBurn with a part, a hole and a score line inside it, compare Preview's order with the job |
| Engraving front to back (`engraveOrder: frontToBack`, D60) | **Not run on the laser.** Decodes with `bad 0` and the same picture as back to front for the test pattern and two LightBurn files | Build `mercury make` and `mercury make --front-to-back`, cut both on scrap, and compare how clean they are and whether the rows line up |
| Stamp shoulder (experiment 25, step 2) | **Not run.** Rendered on a desk only | The row form is captured; the slope is ours and wider than the old driver's own (job-format.md, "Stamp shoulder"). Step 1, the same picture as plain fill, uses the form that has run |
| The window on the send and follow rules from the library (D64) | Compiled against the real Windows Forms libraries on a Mac (Release, `-warnaserror`), 2026-12-18. **Never seen running** | The rules themselves are covered by tests. 74 jobs (the test pattern in several forms, the sample drawings, all the experiments) came out with the same bytes before and after the change |
| Material test window (D72) | **Not run on the laser.** Opened on Chris's PC in dark and light mode, 2026-12-23, by a small test program. Every built-in preset decodes with `bad 0`. A test in two parts, sent to a stand-in on the same PC, arrived byte for byte. Its button in the main window was clicked and opened it, dark mode, 2026-12-25 | `MaterialTestBuilderTests`. Whether parts line up on one piece waits for experiment 27, steps 2 to 7 |
| Experiments window (D62) | **Used at dad's** in Laser Send 0.3.1, 2026-12-19: it sent experiments 4, 19, 20 and 23. The version with 26 to 28 opened on Chris's PC in dark mode, 2026-12-20, and dad ran 3, 19, 26, 27 and 28 with it on 2026-12-21 | See "First look at the Experiments window" below |
| Experiment jobs on the laser | **3 version 2, 4 (step 1), 19 (both versions), 20, 23, 26, 27 version 1 and 28 have run.** The rest, and 27 version 2's outlines, have not. Every step that sends builds at the defaults and decodes with `JobDecoder`. 27 version 2's seven jobs also decode with `bad 0` in `tools/render_job.py`, and its six outline jobs drawn over each other make one whole grid (2026-12-21) | `CatalogTests`, `GridExperimentsTests`; "Results" under Experiments |
| Air mask, `RS` other than 65535 | **Not run** | Mask from the driver's code (job-format.md section 12). Experiment 7. **Firmware 2.28 has it as the power ramp, not the air** (firmware/commands.md), so expect no change in the air |
| Row forms: one direction, row step, bottom up, shorter run-up | **Not run** | Decoded on a desk only. Bottom up is a guess. A shorter run-up can go under the driver's `LEN_MIN` of 3 mm. Experiments 13, 15, 16, 17 |
| Settings sent again partway through the line work | **Not safe.** Right with one square before the change (experiment 19 version 2, both steps, 2026-12-21). With 16 squares before each new set (27 version 1 step 2) the squares from the 7th of each set on seem to have burned with the next set's settings. Only experiment 19 still does it | "Results, 2026-12-21" under Experiments |
| Laser-off moves before new settings (`JobWriter.Idle`, experiment 29, D73) | **Not run on the laser.** In the simulator, whose read-ahead is fitted to 2026-12-21 and firmware 2.28, 0, 20 and 40 moves are too few and 60 or more are enough | Experiment 29 |
| Probe forms: relative start, HP-GL shapes | **Not run** | All guesses but the relative start's `PU;PR`. Decoded on a desk only. Experiments 18 and 22, only when Chris asks |
| A job whose settings are not in full sets of 16 is refused at Send (`SettingsBlockCheck`, D66) | Covered by tests, including the four captured jobs passing | `SettingsBlockCheckTests` |
| Power 0 | **Does not turn the laser off** (experiment 3 version 2, 2026-12-21): the outline at power 0 came out about as dark as the square before it. A LightBurn layer at power 0 is refused, and so is any job that works at power 0, at Send (`ZeroPowerCheck`, D67) | "Results, 2026-12-21" under Experiments; `ZeroPowerCheckTests` |
| Engraving that jumps sideways partway | **Seen once, cause not known** (experiment 28 step 2, 2026-12-21). The same step sent again ran clean | "Results, 2026-12-21" under Experiments |
| Speed / power units away from the defaults | **Not tested** | Only `VS500;FS50` seen |
| Speeds and sizes shown in LightBurn's units (`/api/units`, fallback `units.speed` / `units.distance`) | **Not tried on a real LightBurn** | Fake API only. Check each of the four speed units, inches and mm, an old pairing (401 on `/api/units`) and a new one (decisions D49) |
| LightBurn mm/s to the laser's percent (1067 mm/s = 100%) | **Not measured, and not cut.** Brought in on 2026-12-08 after that day's cuts, which were all in percent | Top speed is from the driver's INI and the Mercury manual (decisions D48). Nobody has timed the head |
| DPI other than 500 | **Not tested.** LightBurn files now choose it (D50); a file left on LightBurn's default interval runs at 250 | |
| LightBurn interval, PPI and frequency elements | **Not seen in a file from Chris's LightBurn** | Names and defaults from public samples; save a file with them set and check |
| LPR send | Works against the real TRENDnet box: two jobs of about 78,700 bytes sent from a Mac with `mercury send`, 2026-12-08. The box's status page counted both and showed protocol LPR | Queue name `PS-7270EE-P1`. Since then dad's Windows PC has sent dozens of jobs from the window, up to 1.5 MB. Eight sends of 0.8 to 1.6 MB broke partway on 2026-12-19: see "The 20 second send limit" |
| Raw TCP send | Checked against a stand-in server | Unknown whether the TRENDnet box listens on 9100 |
| Trying again when the print server does not answer (D57) | Checked against a stand-in that hangs up at each step, and with the waits replaced in tests. **Not seen against the real box**, whose dropout on 2026-12-08 is what it was built for | Tests in `JobSenderTests` and `LprClientTests` |
| The window on Windows, built on a Mac | It started on Chris's Windows PC on 2026-12-08 and showed a timeout for the default address 192.168.1.43. Nothing else about it is confirmed | Chris. The message then was the system's own text; since reworded |
| LightBurn reader: geometry | Checked on Chris's 2.2.02 file and 8 older sample files | Pictures look right; see lightburn-file-format.md |
| LightBurn reader: position and orientation on the table | **Assumed** | The corner comes from the file (D55); the table is taken as 597 x 410 mm. The width is from a ruler held by eye (D54). The depth is from two test-pattern cuts (D56). One LightBurn-format job has been cut: `TextTest`, 2026-12-08, the word TEST from Chris's sample drawing once filled (power 40, speed 50) and once outlined (power 25, speed 10), read as front left and aimed 30 mm from the left and 20 mm up from the front. It ran on wood and "worked" (Chris). The file was made by a script from those letters, not saved by LightBurn, and where it landed was not measured |
| A full-size LightBurn-format job under real speeds (D48) | Cut twice on 2026-12-08: a 238 x 238 mm plaque on 1/8 inch plywood, 168 KB, engraved lettering plus 5.7 m of scored lines with long curves. At power 40 / 533 mm/s (50%) engraved and power 25 / 107 mm/s (10%) scored it was "much too light". Run again at power 60 and 45, same speeds, it was "perfect" (Chris) | Chris, on site. The same percentages had marked a different piece of wood well earlier that day, so the plywood needs more. Whether the second run went over the first on the same board was not written down. The file was made by a script, not saved by LightBurn |
| LightBurn pictures engraved as dots (D65) | **The built-in test picture of experiment 28 has run as Stucki dots** (2026-12-21), through the same code. No picture from a LightBurn file is on record as dots. DEgg.lbrn2 in all six dot modes and two LightBurn 0.9.24 sample files (see-through icons, one mirrored) convert, decode with `bad 0`, and look right at full size, the right way up against LightBurn's thumbnail, 2026-12-17 | Tests in `LightBurnImageTests`, `ImageRasterizerTests`, `PngDecoderTests`. Open: where a picture sits on its transform (centre inferred), pictures in files saved for a corner other than front left, the Image Mode names other than `stucki` and `dithered`, and LightBurn's adjustment formulas |
| Grayscale pictures as depth (3D mode, D65) | **Works.** Dad engraved several Grayscale pictures (Chris, 2026-12-20). Photos of two, a sun stone and a dragon and phoenix, show soft shading and clean light areas. Files, wood and settings were not written down. The "not tried" note is gone from the app. Our writer makes the old driver's own 3D jobs from the same picture, byte for byte from the header to the end of the engraving, at power 50 and 100 | `CapturedDepthJobTests`, from three jobs dad printed to a file on 2026-12-18. In experiment 28 the lightest quarter or so of the strip left no mark (power 40, speed 50). Open: how deep a level burns, and the stored name `grayscale` |
| Runs of at most 128 in engraved rows | What the old driver does. Jobs that ran on 2026-12-08 were made with a limit of 255 | Same captures |
| Choosing a page of a multi-page file (D59) | Each page of Chris's three-page fixture converted alone with `convert --page N`, `bad 0`, 2026-12-16. Page 2 of the two-page file drawn by `render_job.py` matches the picture LightBurn saved in that file | Unit tests and a look. Not sent to the laser; the window's Page list compiled, **not seen running** |
| LightBurn 2.2 text objects | **Not tested** | No sample contains one. The lettering cut on 2026-12-08 was stored as outlines, not as a text object |
| Cuts with curves | Cut once: the outlined TEST of `TextTest`, 471 short segments, 2026-12-08 | Chris, on site. "Worked"; how smooth the curves are was not written down. **Longer pieces (D71) have not run on the laser** |
| XPS reader | Checked on a CorelDRAW Web printout and a LightBurn printout | Desktop CorelDRAW X8 output never seen |
| LaserSend window | Ran on Chris's PC in dark mode with margins, edged panels, bounded Send button, the machine check, the icon, the list's last column filling the width, and the first Settings page (screenshots, 2026-12-03 and 12-04). Not seen: light mode, the Send confirmation, 12 pt text, the growing picture, the rebuilt Settings page, "Not ready to send", the block on several LightBurn windows, and the guardrails of D46. The rebuilt Settings page, 12 pt text and the growing picture were seen on 2026-12-04 | Screenshots |
| Library and console on .NET 10 | Built and run on Linux with the .NET 10 SDK, zero warnings. Built and run on macOS (arm64) on 2026-12-08: `make`, `convert` and `send` | Not yet on Windows. The whole solution does not build off Windows, because of the window |
| Restructure changed no behavior | 24 jobs and 48 console outputs identical before and after | Byte comparison |
| Release workflows (D63) | Ran on GitHub on 2026-12-18: the merge of #10 published 0.1.0 with its installer. Not yet seen: a second release, with the small update file | Releases page. A trial update on a Mac was 151 KB |
| Installing from `Setup.exe` | Not tried | |
| Updating itself (D63) | Compiled, never seen running | See "First look at installing and updating" |
| The simulated laser (D68) | **Run on Chris's PC**, 2026-12-22, dark mode: took the test pattern and SimpleShaleTestFile over LPR from a script, ran both, and matched `render_job.py`. Not yet used from the Laser Send window. It is not evidence about the real laser | `tests/MercuryLaser.Tests/Sim`: the four captured jobs and the experiments (all but 18 and 22) read the same as in `JobDecoder`; Laser Send's own sender delivers to it |
| Version in the title, the log and `mercury --version` | The command has been run; the title and log line are compiled only | |

## How things were checked without the laser

**Decode and look.** The main method. `tools/render_job.py` is a separate
reader for the job format. It follows the head through the job, validates each
engraved row (declared length, run-length coding, terminator, and that the
following move matches the row width), and draws the result.

    python tools/render_job.py job.prn job.png

It was first proven on the real capture (it reproduces dad's drawing exactly),
then used on everything we generate.

**Regression by bytes.** After each change, `make` output was compared byte for
byte with the previous build, and so was an XPS conversion. Both stayed
identical through the LightBurn work. For the restructure this was widened to
48 runs: the test pattern and 23 drawings (Chris's file, 20 sample LightBurn
files, 2 XPS printouts), each under the default settings and under a second
settings file with a different DPI, origin corner, pens and placement. Jobs and
console output, including every error message, were identical.

**Stand-in servers.** A small local server that speaks enough LPD to accept a
job, or accepts raw TCP, confirms that the sender delivers the exact bytes and
reports refusals properly. It is now part of the tests (`FakePrintServer`). It
does not prove anything about the TRENDnet box.

**Building.** The work was done in a Linux sandbox with no package feed. Early
on only the .NET 8 SDK was available and builds used a temporary copy
retargeted to `net8.0`. From the restructure on, the .NET 10 SDK was used and
the library and console build as they are, with style checks on.

**The window.** Windows Forms cannot be compiled off Windows. `MainForm.cs` was
compiled against about 60 lines of hand-written stand-ins for the types it uses
(`Form`, `Button`, `TextBox`, and so on). That catches mistakes in our own code.
It does not prove the real API is used correctly, or that the layout looks right.

## Unit tests

`tests/MercuryLaser.Tests`, xUnit. Run with `dotnet test`.

How they work:

- `Support/JobDecoder` is a second, independent reader for the job format. It
  follows the head through a job and throws on anything malformed. Tests build
  a job, decode it, and assert on what the laser would do.
- `Fixtures/captured-job.bin` is the real job from the old driver. `CapturedJobTests`
  proves the decoder on it, then proves our writer against it.
- `Fixtures/Big_Laser_Test_File.lbrn2` is Chris's drawing from LightBurn 2.2.02.
- `Fixtures/Two_Page_Test_File.lbrn2` and `Three_Page_Test_File.lbrn2` are his
  later drawing with a second and then a third page. They are the only real
  samples of how LightBurn stores pages; choosing a page is tested on them.
- `Support/LbrnXml` and `Support/XpsFile` build small input files inside each
  test, so a test shows the exact XML it depends on.
- `Golden/Cases` is the regression battery: each folder holds a drawing, an
  optional `settings.json`, and the exact job it must become (`expected.prn`)
  with a readable decoding of it (`expected.txt`). `GoldenJobTests` fails on
  any change to the bytes or to a message the person reads. To accept an
  intended change, run with `MERCURY_UPDATE_GOLDEN=1` and review the diff.
  See the README in that folder.
- `Support/FakePrintServer` listens on this machine only and plays the print
  server. No test touches the network beyond 127.0.0.1, and none uses the real
  print server's address.
- `Support/FakeLightBurnApi` plugs into `HttpClient` in place of the network, so
  the LightBurn API tests open no connection at all. No test contacts a real
  LightBurn, so running the tests never makes LightBurn show a dialog.

What is covered, by folder: machine constants and the job writer (`Machine`),
points, transforms, bitmaps, polygon fill and path simplifying (`Geometry`),
settings (`Configuration`), the LightBurn reader and converter (`LightBurn`),
the LightBurn API client and follow logic (`LightBurn/Api`),
the XPS reader and converter (`Xps`), the shared job builder (`Conversion`),
LPR and raw sending (`Sending`), the test pattern (`Calibration`), the
experiments (`Experiments`: every step of every experiment builds, stays within
the limits, fits the table, uses at most 16 settings except where that is the
point, decodes, and keeps dad's text free of the banned words), and the
command line (`Cli`).

**How they were run, and the caveat.** NuGet was not reachable where the tests
were written, so xUnit could not be installed. They were compiled against a
small stand-in that provides `[Fact]`, `[Theory]`, `[InlineData]` and the
`Assert` methods used, and run by a small reflection runner. On 2026-12-08 the
real `dotnet test` ran on a Mac (the test project only, since Windows Forms
does not build there). The latest run, 2026-12-18, passed all 1207 cases on a
Mac. CI ran them on Windows up to 706 cases (2026-12-16); the tests added
since, for D59 to D61 and for the experiments, have not run on Windows yet.

Line coverage has not been measured. `dotnet test --collect:"XPlat Code Coverage"`
will produce it (coverlet is referenced).

## First build on Windows

Do this before the visit.

    dotnet build lightburn-mercury.slnx
    dotnet test
    dotnet run --project src/MercuryLaser.Cli -- make
    dotnet run --project src/MercuryLaser.Cli -- convert path\to\Big_Laser_Test_File.lbrn2
    dotnet run --project src/LaserSend

`dotnet test` is the first thing to look at. If a test fails on Windows that
passed here, the likely causes are a difference between real xUnit and the
stand-in (see "Unit tests" below), line endings in a report comparison, or
something that depends on the machine's language settings.

`LaserSend` may have compile errors: the restructured window has only been
compiled against stand-ins for Windows Forms.

Then check in the window: the report shows with proper line breaks, drag and
drop works, a bad file shows a message instead of crashing, and Send with the
placeholder queue name says to set `lprQueue`.

Also worth doing at a desk first: in LightBurn 2.2, type some text on a Fill
layer, save, convert. If the report says text was skipped for having no
outlines, dad's process needs a "convert text to path" step, or the reader
needs work.

## First try of Follow LightBurn

1. Open LightBurn 2.2 with a saved file.
2. `dotnet run --project src/MercuryLaser.Cli -- lightburn`. LightBurn should
   show a dialog asking to allow "Laser Send". Click Allow.
3. Read the output. It prints the `filename` exactly as LightBurn reports it and
   whether the file was found on disk.
4. If it says LightBurn is not answering: check the LightBurn version, and look
   in LightBurn's Settings > Extensions for anything that switches the API on.
5. Then in LaserSend: tick Follow LightBurn. The file should load. Save a change
   in LightBurn and the list should update within a couple of seconds. Make a
   change without saving and the yellow note should appear.

## First try of the machine check

1. `dotnet run --project src/MercuryLaser.Cli -- lightburn`. It prints
   `LightBurn's machine: "<name>", working size reported as <w> x <h>, distance
   units "<units>".` and a verdict. The numbers and the unit name are exactly
   what LightBurn sent. With the device set to 597 x 410 it should say it
   matches. The code that reads it is `LightBurnApiClient.ReadDevice`; the
   code that judges it is `MachineSetupCheck`.
2. In LightBurn, change the device's size (Edit > Device Settings) to something
   else. Within a couple of seconds LaserSend, with Follow LightBurn ticked,
   should show a red strip at the top naming both sizes. Click Send: it should
   ask "Send to the laser anyway?" with No as the default. Change the size
   back and the strip should go.
3. LightBurn 2.2.02 reports the size in millimetres even when set to inches
   (that is what tripped the first version). If a later version reports real
   inches, the check accepts that too, as long as it names its units
   "in", "inch" or "inches".
4. Save a file with the device set up and look at the first line of the
   `.lbrn2` in a text editor: `DeviceName` should be the device's name, not
   "No Machine". The old test file still carries "No Machine" and will show
   the note until it is saved again.

## First look at the guardrails (D46)

None of this has been seen running by its author.
- **Picture of the job.** Top of the right-hand card: a pale table with "Home
  corner" at the top left and "Front of the laser" underneath, the drawing in
  layer colors where it will be worked. It should match LightBurn's screen.
  A purple dot with X and Y arrows should sit on the corner LightBurn measures
  from, with "LightBurn's 0, 0: front left" beside it just outside the table
  (D55). Not seen running. Engraved areas are solid, cuts are
  lines. LightBurn's own picture sits below it.
- **Amber strip** when a layer is switched off or an Image layer exists. With
  two such things it should say "2 things to check" and list them in the
  details, each starting "Check:".
- **Unsaved changes.** Change the drawing in LightBurn without saving, click
  Send: one question, No as the default.
- **Double send.** Send twice in a row (to a wrong address is enough to see
  the log; a real send is needed for the question, since only successful
  sends count). The second time it should ask.
- **A drawing saved while the question is open (D64).** Not seen running. Leave a
  change unsaved, click Send, and with the question still open save in LightBurn, then
  click Yes. Nothing should be sent, and the status line should say so in amber.
- **Dropping a file on the window during a send.** Not seen running. The window should
  not take it until the job has gone.
- **Unticking Follow LightBurn while LightBurn asks for permission (D64).** Not seen
  running. The box should stay unticked after answering Yes in LightBurn.
- **Send log.** Settings > Sent jobs... opens a folder with `sends.jsonl` and a
  `jobs` folder holding a `.prn` and a `.txt` per send.
- **Retries (D57).** Not seen running. To see it: set a wrong address that
  nothing answers at, click Send. The status line should turn amber with "No
  answer from the print server at ... yet. Trying again in 3 seconds (try 2 of
  4)", count up to try 4, and end red with "Tried 4 times over ... seconds",
  within about a minute. `activity.log` in the Sent jobs folder should have a
  line for the start, each try and the end.
- **Newer LightBurn.** After LightBurn updates past 2.2.02, every file will
  carry the warning until `NewestCheckedVersion` is raised.

## First try of the block on several LightBurn windows

Not seen running by its author.
1. `mercury lightburn` prints `LightBurn windows open: N.` With one LightBurn
   open it must say 1. If it says 0, LightBurn runs under another program
   name on that PC and `LightBurnWindows.ProcessName` needs changing.
2. With Follow LightBurn ticked and a file loaded, open a second LightBurn
   (File > New Window). Within a couple of seconds: a red note, a red status
   line, and a gray Send button. Close the second window: the note goes and
   Send turns green again.
3. Pages (D59): open a drawing with two or three pages. A Page list appears
   in the bar, on the page LightBurn was showing when the file was saved.
   Pick another page: the job picture changes to that page alone and
   LightBurn's picture goes away (it only shows the saved page). Save the
   file in LightBurn from a third page: the list moves to that page. A file
   with one page shows no list. None of this has been seen in the window yet;
   on the command line `convert --page N` was checked on the fixtures.

## First look at the Settings page

Not seen running by its author. Click Settings in the bar and look for: the
three boxes filled with what is in use, the hints wrapping inside the page, Save
and Cancel at the bottom right, nothing cut off at the bottom when the result
strip shows. Save, close LaserSend, open it again: the values should still be
there.

The page was rebuilt on 2026-12-04 and that version has not been seen: boxes
with a thin edge that thickens in the highlight color while typing, no colored
underline, the page exactly as tall as its contents, a line above Save and
Cancel, both buttons at the right. If the buttons sit at the left or the page
comes up tiny, the automatic sizing is not doing what was assumed.

Bed size (D52, not seen yet): two boxes in inches, filled with 23.5 and 16.14
(597 x 410 mm) until something is saved. Type 20 1/2 and 12, Save, open
Settings again: they should come back as 20.5 and 12. The picture of a job should then be the
smaller bed, and a drawing past its front edge should be refused, naming the bed.
Typing 30 for the width should be refused with the laser's reach. Check the
words "inches wide by" and "inches deep" sit level with the numbers.

Find it for me, on site: it should fill in the queue name within a few seconds.
Compare it with the Port Name on the print server's System page. If it finds
nothing, save that System page from the browser (File > Save page) and keep it:
it shows where the name really is. At home, pointed at a PC or router, it
should say the name was not on the page, or that the page could not be opened.

Check connection, at home with no laser: an address with nothing at it should
say "Could not reach ..." within 8 seconds. The Windows PC at 192.168.1.43 on
Chris's network accepts any queue name (seen 2026-12-04, when the check wrongly
went green for an invented name); it should now give amber, "accepts any queue
name, even a made-up one".
On site, with the real queue name, it should go green and the laser should do
nothing. Then try a wrong queue name: it should go red and say the queue name
was not accepted. If a wrong name gives amber "accepts any queue name" instead,
the TRENDnet box does not check names; a correct name is then green only if
its own page shows the name (the message says which happened). Write down
which of the two the box does.

## First look at the reworked window

Not seen running by its author, so look for:
- Windows in dark mode: dark title bar, dark bar, dark list and details box,
  readable list header, readable text in the colored strips, the picture on a
  white card. Then the same in light mode.
- Nothing touches the window's edge. The list, details box and picture each
  have a thin edge. The Send button is inset on three sides.
- The strips at the top appear and disappear without leaving a gap.
- Switching Windows between light and dark while the window is open. If it
  does not follow until restarted, that is a limit of Windows Forms.

## First look at installing and updating (D63)

On a Windows PC that is not dad's, once there is a release:

1. Run `MercuryLaserSend-win-Setup.exe`. A shortcut appears, and the window's title
   shows the version. Note whether SmartScreen complains.
2. Change something on the Settings page. Merge any small code change. When its
   release is out, open Laser Send: a green line says the new version is ready. Close
   the window, wait a few seconds, open it: the title shows the new version and the
   setting is still there. Note whether SmartScreen complains this time.
3. Do it again with two Laser Send windows open. Closing one must not install
   anything or close the other; `activity.log` says why. Closing the second installs.
4. Open Laser Send with the network off. It must open as usual and show nothing about
   updates; `activity.log` has one line.
5. Close the window right after opening it, while the download is running. It must
   close at once, and the next time it looks again.
6. Run `LaserSend.exe` from a build folder. No green line, nothing in the log.
7. With an update ready, close the window and open it again at once. Either it opens, or
   it says it is installing a newer version. It must not open and then vanish.
8. Only when Chris has asked for a send: try to close the window while the job is being
   sent. It must stay open and say to wait.
9. On the Settings page, click Check for updates: with nothing newer, with a newer
   release out, with the network off, and right after opening. Each answer must fit
   beside the button, and Save and Cancel must still be on the screen (the page is one
   row taller; look on the smallest screen, with Windows' scaling as dad has it).
10. Uninstall it in Windows. `%LocalAppData%\LaserSend` must still be there.

## Experiments (D62)

Some of these have run on the laser: see "Results" below. On
2026-12-17 every step that sends was written with `mercury experiment <n>` and
decoded with `tools/render_job.py`: 53 jobs over the 25 experiments, all
`bad 0` (experiment 24 at full size too, 20.6 MB, 15,748 rows). Last run on
d908d53, after the PR #7 merge, together with the test pattern and
SimpleShaleTestFile: 55 files, all `bad 0`. That proves the
jobs are well formed by our own readers, nothing more.

### What each experiment answers

When an experiment has been run, update the status row named here and add the
date. "Only when Chris asks" experiments (9, 10, 18, 19, 21, 22 and 26 to 29) say so in the window.

| # | Dad's title | What it answers | Status row it updates |
|---|---|---|---|
| 1 | Find settings for a new material | Fill and outline settings for one material, from a grid of 15 | "Laser applies different power per pen" (both rows) |
| 2 | The faintest mark | The lowest power that marks cardboard and wood | "Speed / power units away from the defaults" |
| 3 | Retired 2026-12-21 | Power 0 does not turn the laser off, so it cannot show where work will land | |
| 4 | Does each outline get its own power? | Step 1: whether a job with only line work starts at all. Step 2: per-pen power on lines | "Cuts-only job", "Laser applies different power per pen, on cuts" |
| 5 | Measuring sheet: edges, distance, round and square | Where the table's corners really are, scale over 500 mm, round and square | "LightBurn reader: position and orientation on the table" (and D54, D56) |
| 6 | Does going over it again burn deeper? | Whether passes add up on fills | Open question 12 |
| 7 | Does the air turn on? | Whether `RS` switches the air, and per pen | "Air mask, `RS` other than 65535" |
| 8 | How fine can it engrave? | 250, 500 and 1000 DPI: finest gap, time | "DPI other than 500" |
| 9 | Cutting through | Which speed cuts 1/8 inch plywood at full power | "Speed / power units away from the defaults" |
| 10 | How wide is the cut? | The cut width, for fitting parts | None yet; feeds setup.md's layer template |
| 11 | Same spot twice | Whether the same job lands in the same place twice | "Our writer's output runs on the laser" (position) |
| 12 | Corners | Dark dots at corners from many tiny moves, with the panel's power ramp off and on | "Cuts with curves", open question 11 |
| 13 | Both ways or one way | Rows in one direction: sawtooth edges, time | "Row forms" |
| 14 | Filling with lines at an angle | Angled fill and cross-hatch as line work: evenness, time | None yet; decides whether LightBurn's Scan Angle is worth following |
| 15 | Less room before each row | Shorter run-up at full speed | "Row forms"; the run-up gap under "Known gaps in the code" |
| 16 | Rows spaced apart | Row step 2 and 4 at full detail along rows | "Row forms", "DPI other than 500" |
| 17 | Filling the other way | Bottom-up rows. Step 2's rows are the form `engraveOrder: frontToBack` (D60) sends inside a fill, so it also answers what D60 leaves open: whether the laser takes a backward row step, whether rows line up, and whether running with the airflow leaves less stain. D60's order of fills across layers is not tested here | "Row forms", "Engraving front to back" |
| 18 | Can a job start where the head is? | Relative start, or whether the laser homes first | "Probe forms" |
| 19 | Can a setting change partway through a job? (version 2) | All 16 settings sent again partway. Answered: yes after one square, but not safe in a bigger job (27 version 1) | "Settings sent again partway" |
| 20 | Retired 2026-12-20 | There is no usable 17th setting | |
| 21 | Does the laser keep jobs in its memory? | Jobs held without Start, how much of a long name the panel shows | "Our writer's output arrives at the laser" |
| 22 | Does the laser know shapes? | Each HP-GL shape command, one step each | "Probe forms" |
| 23 | Retired 2026-12-20 | 3D mode works: its own run and dad's Grayscale pictures. 26 asks the rest | |
| 24 | Retired 2026-12-21, never run | It swept a large area at power 0, which would have burned. A large job could be tried again with blank rows | "LPR send" |
| 25 | Stamp test | Step 1: the stamp as plain fill. Step 2: the sloped shoulder | "Stamp shoulder", "Gray rows, 3D mode" |
| 26 | Matching shades to ordinary squares | What power a 3D mode level gives, against ordinary fills on the same wood | "Gray rows, 3D mode" |
| 27 | Material test: every speed and power (version 2) | Step 1: 81 filled squares in 3D mode, the same job as version 1. Steps 2 to 7: 81 outlines on one piece, in six jobs of up to 16 settings. Step 8: slow lines down to speed 1 in one job, with speeds 10 and 90 at the front and at the back. Not run | "Gray rows, 3D mode", "Laser applies different power per pen, on cuts" |
| 28 | The same picture as shades and as dots | One built-in picture as Grayscale and as Stucki dots, on the same wood | "LightBurn pictures engraved as dots", "Grayscale pictures as depth" |
| 29 | How far ahead does the laser read? | How many laser-off moves are needed before new settings, so they do not reach lines still waiting. A number and two boxes in each row: alike means too few, different means enough. The 0 row must fail | "Settings sent again partway" |

### Results, 2026-12-19

At dad's, Laser Send 0.3.1, default numbers as far as is known. Measurements are from
phone photos, so they compare marks within one photo only. **Confirmed**, **likely**
(fits, not proven) and **open** mean what they say.

| Run, in order | What happened | Verdict |
|---|---|---|
| 20, cardboard | Both squares equally heavy (burn score 1.70 and 1.72), about 3 times the strongest outline in 4. No panel error reported | **Confirmed:** no usable 17th setting. **Likely:** the 17th pair (power 90) landed in place 1 |
| 4 step 1, cardboard, straight after 20 | Wrong order: outline 1 dark with heavy corners, 2 corner ticks only, 3 to 5 rising (0.59, 0.00, 0.46, 0.58, 0.62). The panel showed speed 10.0% | **Likely:** every pen one place late, so 2 to 5 got 10, 25, 40 and 55. **Confirmed:** speed 10 is the panel's 10.0% |
| 4 step 1 again, clean cardboard, after a restart (assumed) | Faint to dark in drawing order | **Confirmed:** each pen has its own power on lines, and a job with only lines runs, and a restart fixed the order (Chris, 2026-12-20) |
| 19 version 1 step 1, cardboard | First square faint, second dark | **Confirmed:** a setting sent partway applies from the next cut. **Likely:** the lone pair moved the places again |
| 19 version 1 step 2, no restart (assumed) | Reversed: first dark, second faint | **Likely** step 1's shift. **Open:** whether a full set works. Version 2 asks |
| 23, pine, no restart | See the status table. No alternating rows | **Confirmed:** 3D mode is accepted and levels change the burn. **Open:** what a level is worth |

Not an experiment: a dinosaur picture, settings and restart not recorded, came out well but
very dark, with two sets of evenly spaced ticks just outside its left edge. **Open.** Chris
thinks they were part of the job and will ask dad.

The dragon and phoenix photo was taken mid-run. The wood is clearly darker on one side of the
row being engraved, which looks like a second pass going over the first. **Likely:** a second
pass burns darker in 3D mode. Ask dad whether it was set to two passes (experiment 6).

**Power 0.** The dark line in both shifted jobs hinted that the laser ignores a power of 0 and
keeps the power that place had. Experiment 3 version 2 has since shown that power 0 burns (below).

If settings come out wrong: laser off for 30 seconds, on again, then 4 step 1 as a check.
Laser Send copies older than this change can still send 20 and 19 version 1. Do not run them.

### Results, 2026-12-21

At dad's, Laser Send 0.4.0 (his send log). Chris had told him to switch the laser off and on before every test, and
he says he did. From phone photos, so darkness is compared within one photo only.

| Run | What happened | Verdict |
|---|---|---|
| 19 version 2, both steps, cardboard | Faint then dark, both times | **Confirmed** for one square before the change. It could not show the trouble 27 did |
| 27 version 1 step 1, light plywood (probably 3 mm Baltic birch, his usual) | All 81 squares in order, labels readable. Power 10 barely marks at speed 60 and up. Speed 10 is very dark with heavy soot from about power 40 | **Works.** A fair engraving chart for that wood |
| 27 version 1 step 2, the same board | Power 10 and 20 dark in several rows, 30 faint, the whole speed 30 row too light | **Failed**, see below |
| 26, once | The board was turned between the steps, so the grain runs differently. Darkness at powers 10 to 50 was 17, 24, 27, 26, 33% for levels and 15, 31, 34, 40, 50% for ordinary fills. 27 was burned on the same board afterwards, so the later photo shows both | **Open:** whether an ordinary fill burns more than the same level, or it was the grain |
| 26 step 1 against 27 step 1, same board, grain and speed 20 | Levels for powers 10 to 50 gave 20, 27, 34, 33, 43% at pen power 50 and 17, 22, 32, 34, 37% at pen power 100 | **Likely:** a level is a power of its own |
| 28 step 1, shades, a knotty softwood | Good. The light end of the strip and the light side of the ball are bare. Lines 0.3 mm wide stay apart, 0.2 mm fill in | **Works** |
| 28 step 2, dots, same wood | 10.6 mm in from the back it jumped about 72 mm to the right and carried on. Dad did not touch it. Sent again it ran fine (no photo yet) | **Open**, see below |
| 3 version 2, steps 1 and 2, cardboard | The power 0 rectangle is about as dark as the power 40 square | **Confirmed:** power 0 does not turn the laser off. **Likely:** it keeps the power from before. The two sends were 81 seconds apart, so a restart in between is unlikely but not ruled out |

**27's outlines: new settings reach squares not drawn yet.** The settings went out 16 at a time.
In each set the first 6 squares fit their own settings, and from the 7th on they fit the next
set's. Line darkness measured in the photo fits a change after square 6 best, of all 17 places
it could be. **Likely:** the laser reads ahead and the new set overwrites the places waiting squares
will use. The slowest row burned dark where the next set had power 0, which fits experiment 3.
So settings are sent once per job (D67). A LightBurn job always did that.

**28's jump: a lost move back.** Each engraved row starts where the last one ended. The jump
measures 71.7 mm and the rows there are 71.5 mm wide (1408 px), so one missed `PR-1408,0;` would do
exactly this. Dad's Sent jobs folder has the copy that jumped and the one that did not: the same
bytes, right at that spot, both sent on the first try. **Confirmed:** it is not the job.
**Open:** whether it was lost between the PC and the laser or in the laser. Any engraving could do
it. Note the time, file and place if it happens again. Until then, stay near long jobs.

**Also in the send log:** experiments 1, 4 step 2, 14 (twice) and 25 step 1 were sent on 2026-12-19. What
came out was not written down: ask dad. "Sent" means the print server took it, not that it was run.

**Next:**

1. 27 version 2, steps 2 to 7, on 3 mm Baltic birch.
2. 26 on a clean piece, not turned between the steps.
3. 9, cutting through, with Chris there.

### Before the experiments are used (Chris)

- **Experiment 12:** the panel menu path for the power ramp, from the Mercury
  manual. It is a placeholder today (`CornersExperiment.PanelRampSteps`).
- **Experiments 9 and 10:** what dad should do if a flame keeps burning after
  Stop. A placeholder today (`CuttingThroughExperiment.FireResponse`); no fire
  procedure was invented. Until Chris writes it, both are "only when Chris
  asks" and start by saying so; when it is written, set `OnlyWhenChrisAsks`
  back to false on both and drop that first line. `CatalogTests` fails if any
  experiment dad may run alone still shows "(Chris will tell you"; experiment
  12's panel steps are the one exception, since Chris is on the phone for it.
- **Experiment 25, step 2:** still tells dad to wait for Chris (`ChrisAsksText.WaitForChris`).
  3D mode works; the slope is untried.
- **The grayscale proposals** from the picture session (a picture as dots, and
  additions to 8 and 13) wait for Chris's approval, which waits for the picture
  stage.
- `experiments.json`, if any numbers should differ from the defaults (setup.md).

### First look at the Experiments window

Seen on Chris's PC in dark mode on 2026-12-20 (experiment 28 step 1 only). Still to check, without sending anything:

- Experiments... sits after Settings and is gray while the main window sends.
  The window opens modal with focus on the dropdown.
- It opens smaller than the main window, which stays in view around it. Close
  experiments (top right) and Esc both close it, and neither does during a send.
- The dropdown, in dark and light mode: group headings bold and gray and not
  selectable, experiments indented, "(only when Chris asks)" on 9, 10, 18, 19, 21, 22 and 26 to 29, and "(version 2)" on 3 and 19.
- "EXPERIMENT n - STEP m OF k" big and readable. Numbered lines in the step
  text wrap with a hanging indent. Nothing cut off at 125% and 150% scaling.
- Tab order: dropdown, Close experiments, Back, Send, Next. After changing step or sending, Send
  is never the focused button, so Enter cannot send.
- With the placeholder queue name: Send gray, status "Not ready to send. ...
  Click Settings. Close this window first."
- A mistake in `experiments.json` (try a misspelled name): an amber strip at
  the top with the problem, or "N problems in experiments.json. The first:
  ..."; the other experiments still work.
- "You need:" ends with the size of the piece ("It must be at least 7 inches
  (178 mm) wide ..."). In experiment 25 it grows as longer text is typed.
- A step that sends nothing: the button reads "Nothing to send for this step"
  and the picture is hidden.
- A lowered limit (`"limits": { "maxSpeed": 40 }`): a step above it shows a
  refusal ending "Tell Chris." and Send stays gray.
- The "For Chris" line shows the numbers in use and marks overrides "(changed
  by Chris)".
- Experiment 21, steps 1 and 2: the step text says "Then click Send. Do not
  press Start on the laser this time." after the setup, and after sending the
  status says "Sent at ... Do not press Start this time." Neither says press
  Start.

Only when Chris sends for real (rule 1): while sending, Back, Send, Next and
the dropdown are off and closing the window is refused with "Wait until the
job has gone to the laser, then close this window."; experiment 11 step 2 asks
the repeat-send question with No as the default; the send log names the job
"Experiment n, step m".

Experiment 25, the stamp fields:

- Empty text is refused: "Type the text for the stamp."
- Long text is refused with its size rounded up: "The stamp would be W x H mm.
  Make the text shorter; the stamp may be up to 200 x 150 mm."
- The missing-font note ("That font is not on this PC, so the standard one is
  used.") is checked by reading only: the list offers installed fonts, so it
  cannot be brought up from the window.
- The mirror tick flips the picture.
- Angle and depth change the job's size and the report, not the picture (the
  table picture has no shades).
- Typing turns Send off at once with "Getting the stamp ready...", and Send
  comes back about half a second after typing stops.
- Capitals come out about 15 mm tall.
- `StampDrawing` disposes the `StringFormat` it gets from
  `StringFormat.GenericTypographic` on each drawing, and the font from
  `using Font font = SystemFonts.DefaultFont;` when it looks up the default
  font. Both getters are documented to return a new copy each time; check
  that changing the text and the font several times in a row keeps drawing,
  with no error.

### Known limits

- **Not in CI.** The Windows CI smoke step converts only the test pattern and
  SimpleShale. Adding the experiments needs a change to `.github`, which is
  Chris's.

- **The 20 second send limit.** Until 2026-12-22 it covered the whole job, and it
  broke eight of dad's sends on 2026-12-19 (D57). Now it covers each 16 KB piece.
  Tested on Windows against the stand-in server: the old code fails a slow server,
  the new code delivers every byte, and a server that stops is still given up on.
  **Not yet run against the real print server.** First check: a dad job over 1 MB
  sends and runs. If it still breaks, the detail in `activity.log` says how far it got.

## On-site test, in order

Bring: scrap 3 mm plywood or MDF, a camera, a USB stick, this repo built.

1. **Find the LPR queue name.** Done 2026-12-08: `PS-7270EE-P1`, read off the
   print server's status page (it was at `http://192.168.1.28` that day, not
   .43; see print-server.md). Otherwise: the port settings of the old printer
   on the 32-bit machine. Type it under Settings in LaserSend and click Check connection.
   The command line then uses it too (when run without `--config`).
2. **Send dad's captured job** (`send Big_Laser_Test_File.prn_`). This is a job
   the laser has already accepted from the old driver, so it tests only the
   network path. Press Start. Expect the same result as the old setup.
3. **Send the test pattern** (`make --send`). Look for:
   - six engraved squares that differ: darker left to right (power 20, 40, 60),
     top row (speed 50) darker than bottom row (speed 100)
   - six outlined squares that differ: deeper left to right (power 10, 20, 40),
     top row (speed 5) deeper than bottom (speed 15)
   - the outer rectangle cut through (power 100, speed 2)
   - position: top-left corner 30 mm right and 20 mm down from the home corner
   - size: 155 x 55 mm overall, 20 mm squares
   Photograph it next to a ruler.
4. **Send a LightBurn file** through LaserSend. Check it is the right way up,
   not mirrored, and where LightBurn's workspace says it should be.
5. **While there:** photograph every page of the old driver's settings, copy the
   VM image to USB, note the laser's firmware version from its panel.

## If something fails

| What happens | Most likely cause | Next step |
|---|---|---|
| "Could not reach 192.168.1.43 on port 515" | Wrong address, or the PC is on a different network | Ping it; check the print server's page |
| "The print server refused the job at open queue" | Wrong queue name | Fix `lprQueue` |
| Sends fine, nothing arrives at the laser | Print server mangles or holds the job | Try `"sendMethod": "raw"`. Failing that, add a Windows printer with the Generic / Text Only driver on a Standard TCP/IP port and send through it. |
| The captured job works, the test pattern does nothing or errors | Something in our writer the laser dislikes | Compare with the capture; see section 10 of job-format.md for our known differences. Try a pattern with fills only, then outlines only. |
| All six fills look the same | Laser ignores pen changes inside engraving | One engrave layer per job, or send one job per engrave layer |
| All six outlines look the same | Laser does not apply per-pen settings from the header as we think | Stop and rethink: check `VS`/`FS` against what the old driver sends when pens are set differently (capture a new job with distinct pen settings) |
| Fills and outlines both fine, but shifted left or right | X offset or run-up wrong | Measure the shift; check `Mercury.XOffset` |
| LightBurn job upside down or mirrored | The corner read from the file's mirror flags is wrong (`LightBurnConverter.OriginOf`), or the file was not saved after the device's origin changed | Save the file again in LightBurn and compare the purple origin mark with LightBurn's Device Settings. If they agree and the job is still wrong, the flag table in lightburn-file-format.md is wrong: write down the flags and what happened |
| Engraving has a ragged left or right edge | Run-up padding or our per-row trimming | Make rows fixed-width per band, like the capture |
| Curves are slow or rough | Too many tiny segments | Raise `JobBuilder.CurveToleranceMm` (D71) |

The single most useful extra capture, if the old setup still runs: a job printed
with three pens set to clearly different speed and power. That would settle the
units and show exactly what the driver sends for mixed pens.

## Open questions

1. Does the laser apply per-pen power on cuts? Inside engraving?
2. Are `VS` and `FS` really 0.1% and 1% units across the range?
3. Does the cuts-only start sequence work?
4. What does `RS` do? Firmware 2.28 says the power ramp in lines. What do explicit PPI values change?
5. Does the TRENDnet box accept LPR from a PC other than the one it was set up
   with? What is its queue name? Does it also listen on 9100?
6. Which corner does LightBurn measure from once a real 597 x 410 device is set
   up, and do the mirror flags change the saved coordinates?
7. Does LightBurn 2.2 save outlines with text?
8. Does LightBurn's API report the open file with its folder, or only its name?
   Does the API need switching on first? (`mercury lightburn` shows both.)
9. In each of LightBurn's speed units (and with inch distances but metric
   speeds), does `/api/units` name the right one? Does `/api/project`'s
   `units.speed` agree, or is it translated? Does the new pairing dialog list
   both `project` and `state`? (`mercury lightburn` prints the unit it used.)
10. What do the API values we do not use yet hold on a real LightBurn:
    `workpiece_size`, `workpiece_offset`, `machine_view`, `supports_z`, and what
    `shape_count` counts? `mercury lightburn` prints the raw answers; save its
    output with the device set up, once in mm and once in inches.
11. Are curves smooth enough as short straight cuts?
12. Do repeated passes on engraving behave?

13. From reading firmware 2.28 (2026-12-23), five tests that would tell how far it holds for dad's 1.42: they are
    in [firmware/quirks.md](firmware/quirks.md), "Open". None has run.

## Known gaps in the code

- The sample LightBurn files from other projects are not in the repo, so the
  tests cover the reader with small hand-written files plus Chris's one real
  file. More real files from LightBurn 2.2 would be worth adding as fixtures.
- Not covered by tests: the LaserSend window, and the connection timeout path.
- "Nothing to do" errors do not include the notes that explain why.
- The `mercury lightburn` command and the window's follow timer are not covered
  by tests. The logic they call is, including the machine check and its wording.
- The machine check cannot see LightBurn's origin corner (the API does not
  report it), and only runs while Follow LightBurn is ticked. A file opened by
  hand gets only the "no machine chosen" note. The origin comes from the saved
  file instead, so a change to the device's origin shows only after a save.
- Engraved rows extend past the artwork by the run-up padding on both sides.
  On the left the fixed X offset already allows for it. On the right nothing
  checks it, and it is unknown whether the laser needs room there at the far
  edge of the table.
