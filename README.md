<img src="assets/laser-send-128.png" alt="Laser Send icon" width="96" align="right">

# lightburn-mercury-printer

**Laser Send** sends LightBurn drawings to a stock GCC LaserPro Mercury
(Mercury-1) from 64-bit Windows. There is no printer driver. The app reads the
saved `.lbrn2` file, builds the laser's job format itself, and sends it to the
laser's print server over the network. Then you press Start on the laser.

![Laser Send showing a clock face ready to send](docs/images/laser-send.png)

## Contents

- [Why this exists](#why-this-exists)
- [Status](#status)
- [Install](#install)
- [How it works](#how-it-works)
- [Using it](#using-it)
- [What stops a bad send](#what-stops-a-bad-send)
- [How LightBurn layers are used](#how-lightburn-layers-are-used)
- [What it does not do](#what-it-does-not-do)
- [Setup](#setup)
- [Material test](#material-test)
- [The simulated laser](#the-simulated-laser)
- [Experiments](#experiments)
- [Build, test, run](#build-test-run)
- [Inside the code](#inside-the-code)
- [Releases](#releases)
- [More notes](#more-notes)

## Why this exists

The Mercury's Windows driver (v3.58, 2007) is 32-bit only. The only way to run
the laser was an old 32-bit PC that is far out of support and has to stay off
the internet.

Porting the driver is hard. Going around it is not: the laser takes a simple
text-based job (HP-GL style commands plus run-length coded bitmap rows) on its
parallel port, and that port is already on the network through a TRENDnet
print server. So this project writes that job directly.

It is built for one person: someone who knows the laser well and wants a short,
fixed process. Things that cannot be done are fine as long as the app says so
plainly. The laser itself is not modified.

## Status

**In use on the real laser.** Laser Send runs on the 64-bit PC beside it and has
sent dozens of jobs. Still, much of what the code can do has not been tried on
wood.

- **Works on the laser:** engraving, line work, different power per layer,
  Grayscale pictures, and cutting through 3 mm Baltic birch (power 100, speed 3%
  or slower).
- **Not tried on the laser:** the Material test window, Kerf Offset, front to back engraving, inner shapes
  cut first, and most of the experiments. Nobody has timed the head, so speeds
  in mm/s rest on GCC's own figure for the top speed.
- **Checked without the laser:** the job writer reproduces a real job from the
  old driver byte for byte, and the LightBurn reader is checked on real files
  from LightBurn 0.9 to 2.2.02.

Every row of evidence is in [docs/testing.md](docs/testing.md). What is open is
in [docs/backlog.md](docs/backlog.md).

## Install

Download `MercuryLaserSend-win-Setup.exe` from the newest
[release](https://github.com/erendrake/lightburn-mercury-printer/releases) and
run it. It needs no administrator, and it keeps itself up to date from then on.
It is not signed, so Windows may ask once: More info, then Run anyway.

Then go through [Setup](#setup).

## How it works

```mermaid
flowchart LR
    subgraph PC["64-bit Windows PC"]
        LB["LightBurn<br/>draw, set layers, save"]
        LS["Laser Send<br/>read, check, convert"]
        LB -- "saves .lbrn2" --> LS
        LB -. "local API: which file is open" .-> LS
    end
    PS["TRENDnet TEW-P1PG<br/>print server"]
    L["GCC LaserPro Mercury<br/>press Start"]
    LS -- "LPR over the network" --> PS
    PS -- "parallel cable" --> L
```

- **LightBurn is only the drawing program.** It never talks to the laser. Its
  Start, Frame and Send buttons are not used.
- **Laser Send reads the file LightBurn saved.** With Follow LightBurn ticked it
  asks LightBurn (2.2 or newer) which file is open and reloads it on every
  save. Without it, open the file or drag it onto the window.
- **The job goes one way.** The PC cannot see progress or stop a job. That is
  done at the laser's panel.
- **Nothing is installed as a printer.** The old 32-bit PC is not part of this.

## Using it

1. Draw in LightBurn. Put each thing on the layer for what it should do.
2. Save.
3. In Laser Send the file is already there if Follow LightBurn is ticked.
   Otherwise open it or drag it onto the window.
4. Read the window (below).
5. Click **Send to laser**.
6. At the laser: load material, focus, press **Start**.

| In the window | What it tells you |
|---|---|
| Layer list | One row per LightBurn layer in use: mode, power, speed, passes, and what the laser will do with it. |
| What the laser will do | The job drawn on the laser's table. A purple dot with X and Y arrows marks LightBurn's 0, 0. |
| As saved in LightBurn | LightBurn's own small picture of the file, to compare against. |
| Page list | Only for a file with more than one page. One page is sent: the one showing when the file was saved, unless you pick another. |
| Details | Size of the drawing, where it lands, and every note about things skipped or assumed. |
| Colored strips | Red: something is wrong. Amber: read this before sending. Green: following LightBurn, or an update is ready. |

Every message the window can show, and what to do about it, is in
[docs/setup.md](docs/setup.md#messages-dad-may-see).

## What stops a bad send

The Send button is off, and the window says why, when:

- the drawing is off the table, has more than 16 layers or a layer at power 0, or
  has nothing in it to do
- the print server's queue name has not been set
- more than one LightBurn window is open while following

After a click on Send to laser:

```mermaid
flowchart LR
    F(["Send clicked"]) --> R["Read the<br/>file again"] --> G{"Anything<br/>doubtful?"}
    G -- "No" --> I["Send"]
    G -- "Yes" --> H{"Send<br/>anyway?"}
    H -- "No, the default" --> X["Not sent"]
    H -- "Yes" --> V{"File changed<br/>meanwhile?"}
    V -- "No" --> I
    V -- "Yes" --> X
```

Doubtful means unsaved changes in LightBurn, the same job sent in the last 10
minutes, or a LightBurn machine that is the wrong size. One question lists them
all.

If the print server does not answer, Laser Send tries four times over about a
minute. Once any of the job has started to go out it never tries again by
itself, so the laser cannot end up with one and a half jobs.

A layer at power 0 is refused because the laser burns there anyway (seen on the
laser, 2026-12-21). To leave a layer out, switch its Output off in LightBurn.

Parts of a drawing that had to be skipped or changed do not block sending. They
show in an amber strip and in the details.

Every send is recorded under `%LocalAppData%\LaserSend\sent`: `sends.jsonl` has
one line per send, `activity.log` has the technical detail, and `jobs` keeps the
last 100 jobs exactly as sent. Settings > Sent jobs... opens the folder.

## How LightBurn layers are used

| LightBurn layer | What the laser does |
|---|---|
| Line | Cuts along the lines, moved by the layer's Kerf Offset if it has one. |
| Fill | Engraves the inside of closed shapes. A shape inside another makes a hole. |
| Offset Fill | Engraved as a plain Fill, with a note. |
| Image, dot modes | Engraves the picture as dots, by the layer's Image Mode: Stucki, Jarvis, Dither, Atkinson, Ordered or Threshold. |
| Image, Grayscale | Darker parts burn deeper: Max Power for black, Min Power for white. |
| Tool, or Output switched off | Left out. |

- **Pens.** Each layer is one of the laser's 16 setting slots, so 16 layers at
  most in a job.
- **Power** is the layer's Max Power, 0 to 100.
- **Speed** is a real speed. 1067 mm/s (64,020 mm/min, 42 inches a second) is
  the laser's 100%. It does not matter which speed units LightBurn shows.
- **Order.** Everything engraved runs first, then the cuts. Cuts follow the
  file's own Optimization Settings, which by default put inner shapes before the
  outline around them.
- **Resolution** is one number for the whole job, taken from the Fill layers'
  Line Interval and the Image layers' DPI. LightBurn's default interval, 0.1 mm,
  gives 250 DPI. The laser has 200, 250, 300, 500, 600 and 1000. Anything else,
  or layers that disagree, gets a note.
- **Position** matches LightBurn's screen. The origin corner is read from each
  file, so it can be any corner. Right-hand corners get a warning, because no
  such file has been seen.

## What it does not do

- Report progress, or stop a job. The laser gives nothing back.
- Send more than one page of a file at a time, or more than 16 layers.
- Rotary, or LightBurn's PPI and frequency settings.
- Text that LightBurn saved without outlines. If the list says text was
  skipped: select it in LightBurn, Edit > Convert to Path, save.

## Setup

Full steps: [docs/setup.md](docs/setup.md). The short version:

1. **LightBurn device.** Drag `lightburn/Mercury.lbzip` into LightBurn and click
   Import (LightBurn 2.0 or newer). Or make one by hand with a 597 x 410 mm work
   area. Any G-code type will do.
2. **Settings in Laser Send.** Enter the print server's address and queue name.
   The queue name is the print server's Port Name, shaped like `PS-xxxxxx-P1`.
   Find it for me tries to read it off the print server's own web page. Until it
   is set, sending is refused. A smaller bed can be set here too, in inches.
   LightBurn's device must match it.
3. **Check connection.** It asks the print server about the queue name and sends
   no job (below).
4. **Follow LightBurn (optional).** Tick the box with LightBurn 2.2 or newer
   open, and click Allow in LightBurn within 30 seconds. Once per person per
   computer.

```mermaid
flowchart LR
    S(["Check<br/>connection"]) --> Q1{"Our queue<br/>name?"}
    Q1 -- "No answer,<br/>or refused" --> R["Failed: wrong address<br/>or queue name"]
    Q1 -- "Accepted" --> Q2{"A made-up<br/>name?"}
    Q2 -- "Refused" --> G["Good"]
    Q2 -- "Accepted too" --> Q3{"Our name on its<br/>web page?"}
    Q3 -- "Yes" --> G
    Q3 -- "No" --> A["Not sure: may not be<br/>the print server"]
```

<details>
<summary>What the Settings page looks like</summary>

The address and queue name here are the simulator's, not a real laser's.

![The Settings page](docs/images/settings.png)

</details>

Where settings live:

| What | Where | Survives an update |
|---|---|---|
| Defaults (print server, bed size, DPI, engrave order, test pattern) | `pattern.json` beside the program | No, it is replaced |
| Everything on the Settings page, and LightBurn's permission. Wins over `pattern.json`. | `%LocalAppData%\LaserSend\state.json` | Yes |
| Sent jobs and logs | `%LocalAppData%\LaserSend\sent` | Yes |

[docs/print-server.md](docs/print-server.md) covers the print server: finding
the queue name, resetting it, and what to do when it dies.

## Material test

The Material test... button finds settings for a new material. It burns a grid of
squares at different speeds and powers, laid out like LightBurn's own Material
Test. Drag it to where the scrap is, send it, and type the best square's numbers
into LightBurn.

![The Material test window](docs/images/material-test.png)

A test with more than 16 settings goes out in parts, each with its own Send and
Start. Do not move the material until the last part is done. Nothing from this
window has run on the laser yet.

## The simulated laser

A window that stands in for the print server and the laser, for working on the
code without burning anything. Laser Send sends to it over the same network code
it always uses. The job waits on the panel, and START/STOP runs it.

![The simulator after running the clock face](docs/images/simulator.png)

```mermaid
flowchart LR
    LS["Laser Send"]
    F["job.prn<br/>written by mercury"]
    subgraph SIM["Laser Simulator, on this PC"]
        VP["Virtual print server<br/>127.0.0.1"] --> VL["Virtual laser<br/>memory, panel, head"] --> BM["Burn marks<br/>and what cuts through"]
    end
    REAL["Real print server<br/>and laser"]
    LS -- "address 127.0.0.1" --> VP
    LS -- "real address" --> REAL
    F -- "opened as a file" --> VL
```

    dotnet run --project src/LaserSim                  # then point Laser Send at 127.0.0.1, queue PS-12345-P1
    dotnet run --project src/LaserSim -- some-file.prn # or put a job straight in its memory

- **Put the real address and queue name back afterwards.** Laser Send remembers
  them, and only they tell the simulator and the real laser apart.
- **It is not evidence.** It does what we believe the laser does. Where nobody is
  sure there is a switch, and the log says when it had to guess.

How to use it, and how sure each behavior is:
[docs/simulator.md](docs/simulator.md). What is known about the laser's insides:
[docs/firmware/](docs/firmware/README.md).

## Experiments

The Experiments... button opens 25 guided experiments that find out what the
laser does: good powers and speeds, cutting through, engraving direction and so
on. Each step says what material it needs, shows where on the table the work
goes, and sends nothing until its Send button is clicked. Every job is checked
against a cap on power (100) and speed (90) first.

![One step of an experiment](docs/images/experiments.png)

What each one answers, and the results so far, are in
[docs/testing.md](docs/testing.md#experiments-d62) and
[docs/experiment-results.md](docs/experiment-results.md).

## Build, test, run

Needs the .NET 10 SDK. The library and the command line build on Windows, macOS
and Linux. The two windows run only on Windows.

    dotnet build lightburn-mercury.slnx
    dotnet test

    dotnet run --project src/LaserSend                                         # the window
    dotnet run --project src/LaserSim                                          # the simulated laser

    dotnet run --project src/MercuryLaser.Cli -- make                          # test pattern -> test-pattern.prn
    dotnet run --project src/MercuryLaser.Cli -- convert some-file.lbrn2       # -> some-file.prn, prints the layer list
    dotnet run --project src/MercuryLaser.Cli -- convert some-file.lbrn2 --page 2
    dotnet run --project src/MercuryLaser.Cli -- experiment list               # the experiments and their numbers
    dotnet run --project src/MercuryLaser.Cli -- experiment 7                  # writes experiment 7's jobs, never sends
    dotnet run --project src/MercuryLaser.Cli -- lightburn                     # what LightBurn has open, and whether its machine is set up right

These send to the laser:

    dotnet run --project src/MercuryLaser.Cli -- send some-file.prn
    dotnet run --project src/MercuryLaser.Cli -- make --send
    dotnet run --project src/MercuryLaser.Cli -- convert some-file.lbrn2 --send

The tests never talk to LightBurn or to a real print server. They use small
stand-ins that listen on this machine only.

`python tools/render_job.py job.prn out.png` decodes any job file back into a
summary and a picture (needs Pillow). It is a separate reader of the format,
which is how jobs are checked without the laser.

## Inside the code

```mermaid
flowchart LR
    F1[".lbrn2"] --> R1["LbrnReader"] --> C1["LightBurnConverter"]
    F2[".oxps<br/>parked route"] --> R2["XpsReader"] --> C2["XpsConverter"]
    C1 --> PW["PenWork list"]
    C2 --> PW
    PW --> JB["JobBuilder"] --> JW["JobWriter"] --> LJ["LaserJob<br/>bytes, report, picture"]
    LJ --> SR["SendRunner"] --> JS["JobSender"] --> PS["Print server"]
```

`DrawingConverter.ConvertFile(settings, path)` is the way in: a file goes in, a
`LaserJob` comes out.

| Path | What it is |
|---|---|
| `src/MercuryLaser` | The library: all of the logic. One package, Clipper2. |
| `src/MercuryLaser.Cli` | Command line, builds as `mercury`. |
| `src/LaserSend` | The window (Windows Forms). |
| `src/MercuryLaser.Sim` | The simulated laser, without a window. |
| `src/LaserSim` | Its window. Not part of a release. |
| `tests/MercuryLaser.Tests` | Unit tests (xUnit). |
| `tools/` | `render_job.py` decodes a job. `make_icon.py` draws the icon and the PNGs in `assets/`. |
| `lightburn/Mercury.lbzip` | The LightBurn device to import. |
| `pattern.json` | Default settings, copied beside each program by the build. |
| `docs/` | The full notes. |
| `CLAUDE.md` | The short guide for working on the code. |

Inside the library, by folder:

| Folder | Job |
|---|---|
| `Machine` | The laser's constants and the job writer. |
| `Geometry` | Points, transforms, outlines, bitmaps and the polygon filler. |
| `Imaging` | Pictures: PNG decoding, adjustments, dithering. |
| `LightBurn` | Reads `.lbrn2` and maps layers to laser work. |
| `LightBurn/Api` | Asks LightBurn what is open and checks its machine size. |
| `Xps` | Reads XPS printouts from other programs. Parked. |
| `Conversion` | The shared back end: checks, engraving, cut order, the report and the picture. |
| `Workflow` | The way in, and the rules for when a job may be sent. |
| `Sending` | LPR and raw TCP, retries, Check connection, the queue name finder, the logs. |
| `MaterialTests` | The Material test grid, its parts and presets. |
| `Experiments` | The guided experiments and their limits. |
| `Configuration` | `pattern.json` and the per-user saved state. |
| `Calibration` | The power and speed test pattern. |
| `Release` | The version, and what the updater needs to know. |

Code style is in `.editorconfig`. One type per file. The type is written out on
every line: `var` only where the right-hand side already names it.

## Releases

**Merging to `main` is releasing.** Every merge that touches more than docs is
tested, versioned, packed and published, and installed copies of Laser Send pick
it up by themselves. To merge without releasing, put `=semver: none` in a commit
inside the pull request. The reasons are in
[docs/decisions.md](docs/decisions.md), D63.

## More notes

| File | What it holds |
|---|---|
| [docs/backlog.md](docs/backlog.md) | Every open thread: what to test, what to build |
| [docs/setup.md](docs/setup.md) | Setting up the PC and LightBurn, the day-to-day process, every message the window can show |
| [docs/testing.md](docs/testing.md) | What is and is not verified, and the on-site test plan |
| [docs/decisions.md](docs/decisions.md) | Each decision, why it was made, what it costs |
| [docs/architecture.md](docs/architecture.md) | Code map, data flow, settings reference |
| [docs/history.md](docs/history.md) | What was done, in order, including the dead ends |
| [docs/simulator.md](docs/simulator.md) | The simulated laser: what it knows and what it guesses |
| [docs/firmware/](docs/firmware/README.md) | How the laser works inside, starting with its quirks |
| [docs/job-format.md](docs/job-format.md) | The laser's job format |
| [docs/lightburn-file-format.md](docs/lightburn-file-format.md) | What is known about `.lbrn2` |
| [docs/old-driver.md](docs/old-driver.md) | The 32-bit driver and how it was decoded |
| [docs/print-server.md](docs/print-server.md) | The TRENDnet print server |
| [docs/handoff-bitmap-engraving.md](docs/handoff-bitmap-engraving.md) | How LightBurn pictures are engraved |
