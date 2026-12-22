# lightburn-mercury-printer

Sends LightBurn projects to a stock GCC LaserPro Mercury (Mercury-1) from 64-bit Windows.
No printer driver. The app reads the saved `.lbrn2` file, builds the laser's job
format itself, and sends it to the print server over the network.

## Status

Nothing here has run on the real laser yet.

- The job format was decoded from the 32-bit driver. Our writer reproduces one
  real job captured from that driver byte for byte.
- The LightBurn reader was checked against real files from LightBurn 0.9 to 2.2.
- About 1240 unit tests pass under `dotnet test`, on a Mac and on Windows.
  CI (`.github/workflows/ci.yml`) runs them on Windows for every pull request.
- "Follow LightBurn" uses LightBurn 2.2's local API. Following a file and
  reading the device's size have been seen working on one PC.

## Install

Download `MercuryLaserSend-win-Setup.exe` from the newest
[release](https://github.com/erendrake/lightburn-mercury-printer/releases) and run it.
It needs no administrator, and from then on Laser Send keeps itself up to date. It is
not signed, so Windows may ask once: More info, then Run anyway. Every merge to `main`
that changes code is released this way (`docs/decisions.md`, D63).

## Layout

- `src/MercuryLaser` the library: job format, LightBurn and XPS readers,
  conversion, sending. One package, Clipper2.
- `src/MercuryLaser.Cli` command line (`mercury`): test pattern, convert, send.
- `src/LaserSend` the window dad uses. Open or drop a `.lbrn2`, or tick Follow
  LightBurn to load whatever LightBurn has open. Read the list, click Send to
  laser, press Start on the laser. The Settings button sets where the
  laser is on the network (saved per Windows user, not in `pattern.json`).
- `tests/MercuryLaser.Tests` unit tests (xUnit).
- `tools/render_job.py` decodes a job file back into a summary and a picture.
- `tools/make_icon.py` draws the LaserSend icon (`src/LaserSend/LaserSend.ico`)
  and one PNG per size into `assets/`.
- `docs/` the full notes: history, decisions, the laser's job format, the
  LightBurn file format, architecture, and the test plan. Start at
  `docs/README.md`. `CLAUDE.md` is the short guide for working on the code.

## Build, test, run

    dotnet build lightburn-mercury.slnx
    dotnet test

    dotnet run --project src/MercuryLaser.Cli -- make                        # writes test-pattern.prn
    dotnet run --project src/MercuryLaser.Cli -- convert some-file.lbrn2     # writes some-file.prn, prints the pen list
    dotnet run --project src/MercuryLaser.Cli -- convert some-file.lbrn2 --send
    dotnet run --project src/MercuryLaser.Cli -- send some-file.prn
    dotnet run --project src/MercuryLaser.Cli -- lightburn                   # what LightBurn has open, and whether its machine is set up right

    dotnet run --project src/LaserSend

Before the first send, set `lprQueue` in `pattern.json` to the print server's
real queue name. `host` is the TRENDnet TEW-P1PG (192.168.1.43).

## How LightBurn layers are used

- One laser pen per LightBurn layer, 16 at most. Layers with Output off are skipped.
- Line layers are cut. Fill and Offset Fill layers are engraved. Image layers'
  pictures are engraved as dots, by the layer's Image Mode (Stucki, Jarvis,
  Dither, Atkinson, Ordered, Threshold); in Grayscale, darker parts burn
  deeper (not tried on the laser yet). Tool layers are skipped.
- Power = the layer's Max Power. Speed = the layer's speed as LightBurn has it,
  turned into the laser's percent: 1067 mm/s (64,020 mm/min, 42 inches a second)
  is 100%. It does not matter which speed units LightBurn shows.
- Engraving runs first, then cuts in LightBurn's layer order.
- Fill is engraved at the job DPI (`dpi` in pattern.json). LightBurn's line
  interval is ignored.

## LightBurn setup

Import `lightburn/Mercury.lbzip` into LightBurn (drag it into the window), or
create a device with a 597 x 410 mm work area by hand. The origin can be any
corner: it is not set anywhere in Laser Send, but read from each saved file, and
the window marks that corner on its picture of the table. A smaller bed can be
set in inches on Laser Send's Settings page; LightBurn's device must match it.

## Code style

See `.editorconfig`. One type per file. The type is written out on every line:
`var` only where the right-hand side already names it.

## First test at the laser, in this order

1. `send` the job dad captured from the old driver. Proves the network path.
2. `make --send` the test pattern. Proves the format and per-pen power.
3. `convert --send` a LightBurn file.
