# CLAUDE.md

Guidance for Claude when working in this repo.

## What this is

A small C# / .NET 10 app that lets a stock GCC LaserPro Mercury (Mercury-1) laser
engraver be run from 64-bit Windows. The laser's only driver is 32-bit. We do not
port or replace the driver. We read a saved LightBurn project (`.lbrn2`), build the
laser's job format ourselves, and send the bytes to the laser's network print
server. The person then presses Start on the laser.

Read `docs/README.md` first. It indexes the notes on history, decisions, the job
format, the LightBurn file format, architecture, and testing.

## Who it is for

- Chris: owner of the repo, senior C# / .NET engineer. Wants concise, direct
  writing and honest tradeoffs. No em-dashes in prose, comments, or messages.
- Chris's dad: the end user. Sharp, but loses the thread when a process has many
  steps. Everything he touches must be few steps, with plain-language messages
  that say what happened and what to do next. Unsupported features may simply not
  work, as long as the message is clear.

## Hard rules

1. **Never send anything to the laser unless Chris asks for it in the current
   session.** That means `--send`, the `send` command, and the Send button. A sent
   job sits on a real machine that burns things. Converting and writing `.prn`
   files is always safe. Tests only ever talk to 127.0.0.1, and never to
   LightBurn's port (19520): a test that did would pop a dialog in a running
   LightBurn. Tests also pass `LightBurnFollower` a fixed window count, so
   they do not depend on whether LightBurn happens to be running.
2. **The old 32-bit PC / VM is never exposed to the internet.** No remote access
   tools, port forwards, or cloud sync involving it. Remote access goes to the
   64-bit PC only.
3. **The laser stays stock.** No controller swap, no firmware changes.
4. **Do not present unverified behavior as verified.** Some of this
   has run on the real laser and much has not. See `docs/testing.md` and
   keep its status table current when something gets tested.
5. Do not commit or push unless asked. **Merging to `main` is releasing** (D63): dad's
   Laser Send installs it by itself. Never merge unless asked.

## Backlog

`docs/backlog.md` is the one list of open threads. Read it when asked what is next.
Before you finish any piece of work, update it in the same change:
- Add what you leave open: anything not checked, a question for Chris or dad, an idea
  that was agreed but not built. A pull request's "Not checked" list goes here too.
- Delete what got finished, and move what Chris turned down to "Decided no".

Keep each item to a line or two and link to the details.

`docs/experiment-results.md` is the one place for what an experiment did on the laser. Add runs
there, in its layout; a test checks it against the catalog.

## Layout

    src/MercuryLaser/            class library: ALL of the logic; one NuGet package, Clipper2 (kerf, D69)
      Machine/                   job format: JobWriter, RasterRowEncoder, PenSetting, MercuryMachine
      Geometry/                  Length, Point2, PixelPoint, Affine, Subpath, MonoBitmap, PolygonRasterizer, PathSimplifier
      Imaging/                   pictures: PngDecoder, GrayImage, ImageAdjustments, ImageRasterizer (resample + dither)
      LightBurn/                 .lbrn2 reader and LightBurnConverter
      LightBurn/Api/             LightBurn's local HTTP API: which file is open (Follow LightBurn)
      Xps/                       XPS printout reader and XpsConverter (parked route, still works)
      Conversion/                PenWork, JobBuilder (shared back end)
      Workflow/                  DrawingConverter (entry point), and what the window decides: SendGate, SendApprover, FollowPlan (D64)
      Sending/                   SendRunner (every send goes through it), JobSender, LprClient, RawTcpClient
      Calibration/               TestPattern
      MaterialTests/             the Material test window's grid of squares, its parts and presets (D72)
      Experiments/               the guided experiments (D62): catalog, overrides, limit check, stamp
      Configuration/             LaserSettings and its parts
      Release/                   AppVersion, ReleaseInfo (two values that must never change, D63)
    src/MercuryLaser.Cli/        console app, builds as "mercury": make, convert, send, experiment
    src/LaserSend/               Windows Forms window for dad, and its Material test and Experiments windows. UpdateCheck updates it (Velopack)
    src/MercuryLaser.Sim/        the simulated laser, no window: print server, job reader, motion, panel, burn marks (D68)
    src/LaserSim/                its window, for Chris. Not released to dad
    tests/MercuryLaser.Tests/    xUnit tests; Support/ has the independent JobDecoder; Golden/ the 49 saved jobs
    tools/render_job.py          decode a .prn back into a summary and a picture
    tools/make_icon.py           draws src/LaserSend/LaserSend.ico and assets/*.png (needs Pillow)
    assets/                      the icon as one PNG per size
    lightburn/Mercury.lbzip      the LightBurn device to import (597 x 410 mm, origin front left)
    pattern.json                 settings (print server, DPI, test pattern, workspace)
    docs/                        notes: read these before changing behavior
    docs/firmware/               how the laser works inside (from firmware 2.28; dad's is 1.42): start with quirks.md
    GitVersion.yml               how the version is worked out from git (D63)
    .config/dotnet-tools.json    GitVersion, and only that: "dotnet tool restore" mixes up two tools on a fresh machine
    .gitleaks.toml               rules for the secret scan
    .github/workflows/           ci.yml (pull requests), gate.yml (the checks), release.yml (every merge to main)

`docs/architecture.md` lists every type and what it is for.

## Build, test, run

    dotnet build lightburn-mercury.slnx
    dotnet test

    dotnet run --project src/MercuryLaser.Cli -- make                 # test pattern -> test-pattern.prn
    dotnet run --project src/MercuryLaser.Cli -- convert file.lbrn2   # -> file.prn next to the input
    dotnet run --project src/MercuryLaser.Cli -- experiment 7         # experiment 7's jobs -> E7S<m>.prn (never sends)
    dotnet run --project src/MercuryLaser.Cli -- convert file.lbrn2 --page 2   # one page of a multi-page file
    dotnet run --project src/MercuryLaser.Cli -- send file.prn        # SENDS TO THE LASER (rule 1)
    dotnet run --project src/MercuryLaser.Cli -- lightburn            # what LightBurn has open and whether its machine matches (asks LightBurn for permission once)
    dotnet run --project src/LaserSend                                # the window (Windows only)
    dotnet run --project src/LaserSim                                 # the simulated laser: point Laser Send at 127.0.0.1 (docs/simulator.md)
    dotnet run --project src/MercuryLaser.Cli -- --version            # 0.0.0-dev on your own machine

Releases (D63): each merge to `main` that touches more than docs goes out as the next
version. `+semver: minor` or `+semver: major` in a commit message takes a bigger step;
`=semver: none` in a commit inside the pull request means do not release. Actions >
Release > Run workflow packs without releasing.

## Code style

`.editorconfig` is the authority and the build reports its warning-level rules.
The ones that matter most:

- **One type per file.** Class, struct, record, enum, interface: each in its own
  file, named after the type, in the folder that matches its namespace.
- **The type must be evident on every line.** `var` only when the right-hand side
  spells the type out (`new Foo()`, a cast). Never for built-in types and never
  for a method's return value. Write `LaserJob job = Convert(...)`, not
  `var job = Convert(...)`. The same goes for `foreach` variables and tuple
  deconstruction.
- Explicit accessibility modifiers (`private` is written out).
- File-scoped namespaces. Usings outside the namespace, System first.
- `_camelCase` private fields, PascalCase everything public and all constants.
- A one-line `if (x) return;` is fine without braces. Anything that wraps gets
  braces.
- Give meaning a name: a small record or enum beats a tuple or a string that
  crosses method boundaries.
- XML doc comments on types and on anything whose purpose is not obvious from
  its name. Comments explain why, in plain words.

Other conventions:

- No NuGet packages in `src/`, except Velopack in LaserSend (D63) and
  Clipper2 in the library (D69). Ask before adding one.
- Coordinates: LightBurn side is millimetres. Job side is pixels at the job DPI,
  top-left origin, Y down ("page pixels"). `JobWriter` adds the machine X offset.
- Errors the user can cause are `InvalidOperationException` (or
  `NotSupportedException` / `InvalidDataException` for files) with a message
  written for dad. The console and the window show the message as is.
- When input has something we do not handle, skip it and add a note to the
  report. Never guess silently.

## How to check a change

1. `dotnet test`. Add or update tests with the change. Tests assert on what the
   laser would do, by decoding the job with `Support/JobDecoder`, not on the
   writer's internals.
2. `CapturedJobTests` compares our writer with the one real job from the old
   driver, byte for byte. If it fails, the change is wrong, not the test.
   When a test on the laser settles something, change the simulator with it
   (docs/simulator.md, "When we learn something").
3. `GoldenJobTests` runs every drawing in `tests/MercuryLaser.Tests/Golden/Cases`
   and compares the job and the report with the stored ones. A failure there
   means the change altered a job or a message. If that was intended, run
   `MERCURY_UPDATE_GOLDEN=1 dotnet test tests/MercuryLaser.Tests --filter
   "FullyQualifiedName~Golden"`, review the diff of the `expected.txt` files, and
   commit them with the change. Never regenerate just to make a failure go away.
   A new feature or bug fix gets its own case folder (see the README there).
   `LightBurnPictureTests` compares each case LightBurn saved with LightBurn's own picture in the file:
   if that fails, the reader is wrong. Never delete the picture to make it pass.
4. For anything that changes what a drawing turns into, also look at it:
   `python tools/render_job.py file.prn file.png` (needs Pillow). The summary
   must say `bad 0`.
5. If you change the job format code, update `docs/job-format.md` in the same
   change and keep its verified / code / inferred markers honest.
6. CI (`.github/workflows/ci.yml`, on every pull request, Windows runner) runs the
   same gate: `dotnet format --verify-no-changes`, a `-warnaserror` build of the
   whole solution, `dotnet test`, and a smoke test that converts the test pattern
   and `lightburnTestFiles/SimpleShaleTestFile.lbrn2` and requires `bad 0` from
   `tools/render_job.py`. Locally, the build half is
   `dotnet build lightburn-mercury.slnx -c Release -warnaserror -p:EnableWindowsTargeting=true`.
   CI never sends to the laser. It also scans every pull request for secrets with
   Gitleaks; locally that is `gitleaks git -v .`.

## Working in a cloud sandbox

- `apt-get install dotnet-sdk-10.0` works. NuGet does not, so `dotnet test`
  cannot restore xUnit there. `docs/testing.md` describes the stand-in that was
  used to run the tests anyway. Say so plainly when that is how tests were run.
- Projects without packages restore offline with a `NuGet.config` that clears
  the package sources. Put it in a temporary copy, not in the repo.
- Windows Forms cannot be built off Windows. `src/LaserSend` can only be
  compiled against stand-in types there.

## Current state in one paragraph

Job format decoded, and our writer reproduces the one real captured job byte for
byte. LightBurn reader checked on real files from LightBurn 0.9 to 2.2. Test
pattern, LPR/raw sender, XPS reader, and the LaserSend window are written.
LaserSend can follow the file open in LightBurn through LightBurn's local API
(seen working on Chris's PC), and flags a LightBurn device whose working size
does not match the settings (LightBurn reports that size in millimetres even
when set to inches). The window follows Windows' light or dark setting (seen in
dark mode). The details panel stays visible: Chris's call, do not hide it.
LightBurn's origin corner is not a setting: it is read from each file's MirrorX /
MirrorY flags, so the job matches LightBurn's screen and the LightBurn device may
use any corner (D51, D55; dad uses front left, D53). Right-hand corners are
followed with a warning because no such file has been seen. The window marks the
corner on the job picture and names it in the details; that drawing has been
compiled but not seen running. The table is 597 x 410 mm (D54, D56: width by
ruler, depth from two test cuts; the old driver says 635 x 458), and that is the
most the bed size on the Settings page can be. Check connection opens an LPR job
and aborts it to see whether the print server knows the queue; not yet tried
on the real box.
The window has a Settings page for the laser's address, queue name, send
method and bed size (in inches, D52; the bed drives the LightBurn size check,
the table-edge check and the picture), saved per Windows user (LocalState),
which wins over pattern.json.
Send is blocked while more than one LightBurn window is open (D40). A file
with more than one LightBurn page sends one page: the page showing when it
was saved, or the one picked in the window's Page list or with `--page N`
(D59; pages after the first are groups with SubType="Page", D47). Pages
stored in any other way are still refused. The Settings page can read the queue name off the print server's web pages
(built without ever seeing those pages). Before sending, the window shows the
job drawn on the table, flags skipped work, asks once about unsaved changes or
a repeat send, and logs every send (D46). On 2026-12-08 the command line on a
Mac sent jobs over LPR to the real print server and they ran on the laser: the
test pattern on cardboard and wood, a 16-pen grid of fills, and LightBurn-format
files with filled and outlined lettering. All ran to the end and looked right to
Chris; per-pen settings do differ. The test pattern takes any grid of powers and
speeds up to 16 pens. Sending tries again when the print server does not answer,
but never after job data has started to go out, and writes a diary
(`activity.log`) beside the send log (D57). A LightBurn layer's speed is a real
speed (D48): the file stores mm/s, and 1067 mm/s (the driver's SPEED_MAX and the
manual's 42 inch/sec) is the laser's 100%; not measured. `pattern.json` pens and
the test pattern stay in percent. Speeds and sizes are shown in LightBurn's own
units, read from its API (D49; pairing asks for `project` and `state`). A
LightBurn file's DPI comes from its Fill layers' line interval (default 0.1 mm,
so 250 DPI); a DPI the laser lacks, layers that disagree, and PPI or frequency
switched on are flagged (D50). The LightBurn device dad imports is in the repo
(`lightburn/Mercury.lbzip`, D58). Pictures on LightBurn Image layers are
engraved as dots by the layer's Image Mode (D65, our own PNG decoder and
dithers). Grayscale burns darker parts deeper through the old driver's 3D mode,
and our writer reproduces two captured 3D jobs byte for byte (job-format.md
section 6). Engraving can run front to back, with the laser's airflow (D60,
`engraveOrder` or `--front-to-back`): rows step back toward home and fills go
front edge first across layers. The default stays back to front until both have
been cut on scrap; a backward step in raster mode has never run on the laser.
Cuts inside a closed outline go before it, following the file's LightBurn
Optimization Settings (D61: inner shapes first, inside each layer while Order
by Layer is on), and an outline cut before another layer's lines inside it is
flagged; not run on the laser.
The rules for sending and following live in the library (D64), not in the window; the
window with them has been compiled, not run. An Experiments window (D62) opens from the
main window: 25 guided experiments for dad (1 to 29; 3, 20, 23 and 24 are retired), numbers changeable from
`experiments.json`, speed capped at 90 and power at 100 by a check that reads
each job before it is sent. Experiments ran on 2026-12-19 and 2026-12-21
(`docs/experiment-results.md`): settings must go out in full sets of 16 or later jobs are
off by one until a restart, so `SettingsBlockCheck` refuses anything else (D66); power 0
does not turn the laser off, so a layer or job at power 0 is refused (`ZeroPowerCheck`, D67); settings are sent once per job, never
changed partway (D67); one engraving jumped 72 mm sideways once, cause unknown; 3D mode works, and dad has engraved Grayscale pictures. A Line layer's Kerf Offset moves its cuts (D69): holes the other way,
open shapes stay on the line with a note; not cut, and no file with it seen. About 1340 unit tests pass under
`dotnet test` on a Mac (point it at the test project, since the window only
builds on Windows, though it compiles from a Mac with
`-p:EnableWindowsTargeting=true`); CI on Windows last ran 706, before the page
choice and everything after it. Not done yet: the window has not been seen with
the origin mark, the bed size or the Page list, no cut from a file dad's LightBurn saved is on record (several were sent, docs/testing.md),
a LightBurn text object has not been tried, and faster outlines came out darker in experiment 27, cause unknown. Experiments can be dragged about on the table picture (D76), not run that way. A Material test window like
LightBurn's (D72) burns a grid of speeds and powers, in parts of 16 settings; opened on
Windows, not run on the laser. See `docs/testing.md`.
