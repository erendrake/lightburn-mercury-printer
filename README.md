# lightburn-mercury-printer

Sends LightBurn projects to a stock GCC LaserPro Mercury (Mercury-1) from 64-bit Windows.
No printer driver. The app reads the saved `.lbrn2` file, builds the laser's job
format itself, and sends it to the print server over the network.

## Status

Nothing here has run on the real laser yet. The job format was decoded from the
32-bit driver and checked byte for byte against one real job captured from it.
The LightBurn reader was checked against real files from LightBurn 0.9 to 2.2.
The LaserSend window has only been compiled against stand-ins for Windows Forms,
never built or run on Windows.

## Notes

`docs/` holds the full notes: history, decisions, the laser's job format, the
LightBurn file format, architecture, and the test plan. Start at
`docs/README.md`. `CLAUDE.md` is the short guide for working on the code.

## Projects

- `MercuryTest` command line: test pattern, convert, send. Holds all the real code.
- `LaserSend` the window dad uses. Links the same source files. Open or drop a
  `.lbrn2`, read the list, click Send to laser, press Start on the laser.
- `tools/render_job.py` decodes a job file back into a summary and a picture.
  This is how output is checked without the laser.

## Run

    cd MercuryTest
    dotnet run -- make                           # writes test-pattern.prn
    dotnet run -- convert some-file.lbrn2        # writes some-file.prn and prints the pen list
    dotnet run -- convert some-file.lbrn2 --send
    dotnet run -- send some-file.prn

    cd LaserSend
    dotnet run

Before the first send, set `lprQueue` in `MercuryTest/pattern.json` to the print
server's real queue name. `host` is the TRENDnet TEW-P1PG (192.168.1.43).

## How LightBurn layers are used

- One laser pen per LightBurn layer, 16 at most. Layers with Output off are skipped.
- Line layers are cut. Fill and Offset Fill layers are engraved. Image and Tool
  layers are skipped.
- Power = the layer's Max Power. Speed = the layer's speed number used as a
  percent (0.1 to 100), the same numbers the old driver took.
- Engraving runs first, then cuts in LightBurn's layer order.
- Fill is engraved at the job DPI (`dpi` in pattern.json). LightBurn's line
  interval is ignored.

## LightBurn setup

Create a device with a 635 x 458 mm work area and origin at the bottom left.
If a job comes out mirrored top to bottom, change `lightBurnOrigin` in
pattern.json to `topLeft` instead of changing LightBurn.

## First test at the laser, in this order

1. `send` the job dad captured from the old driver. Proves the network path.
2. `make --send` the test pattern. Proves the format and per-pen power.
3. `convert --send` a LightBurn file.
