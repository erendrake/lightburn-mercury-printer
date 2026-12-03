# Testing: what is verified, how, and what comes next

Keep the status table current. When something is tried on the laser, change its
row and add the date.

## Status as of 2026-12-03

| Thing | Status | Evidence |
|---|---|---|
| Job format: header, coordinates, raster rows, cuts after raster, job end | Matches one real job | The capture decodes back to the exact drawing |
| Our writer's output is well formed | Checked on a desk | Every job we produce is decoded by `tools/render_job.py` with `bad 0` and the right picture |
| Our writer's output runs on the laser | **Not tested** | |
| Laser applies different power per pen, on cuts | **Not tested** | The capture had identical settings on all pens |
| Laser applies different power per pen, inside engraving | **Not tested** | From driver code only |
| Cuts-only job (no engraving first) | **Not tested** | Start sequence is from driver code only |
| Speed / power units away from the defaults | **Not tested** | Only `VS500;FS50` seen |
| DPI other than 500 | **Not tested** | |
| LPR send | Checked against a stand-in server on the same machine | Never against the TRENDnet box; queue name unknown |
| Raw TCP send | Checked against a stand-in server | Unknown whether the TRENDnet box listens on 9100 |
| LightBurn reader: geometry | Checked on Chris's 2.2.02 file and 8 older sample files | Pictures look right; see lightburn-file-format.md |
| LightBurn reader: position and orientation on the table | **Assumed** | Bottom-left origin, Y up, 635 x 458 mm |
| LightBurn 2.2 text objects | **Not tested** | No sample contains one |
| XPS reader | Checked on a CorelDRAW Web printout and a LightBurn printout | Desktop CorelDRAW X8 output never seen |
| LaserSend window | **Never built or run on Windows** | Compiled against stand-in types only |
| Shared code on .NET 10 | **Not built** | Built and run on .NET 8 only |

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
identical through the LightBurn work.

**Stand-in servers.** Two tiny local servers, one speaking enough LPD to accept
a job and one accepting raw TCP, confirmed that `Sender` delivers the exact
bytes. They do not prove anything about the TRENDnet box.

**Building.** The work was done in a Linux sandbox with only the .NET 8 SDK and
no package feed. The projects target .NET 10, so each build used a temporary
copy retargeted to `net8.0`. Nothing in the code needs a newer runtime, but the
real target has not been built.

**The window.** Windows Forms cannot be compiled off Windows. `MainForm.cs` was
compiled against about 60 lines of hand-written stand-ins for the types it uses
(`Form`, `Button`, `TextBox`, and so on). That catches mistakes in our own code.
It does not prove the real API is used correctly, or that the layout looks right.

## First build on Windows

Do this before the visit.

    dotnet build lightburn-mercury.slnx
    cd MercuryTest
    dotnet run -- make
    dotnet run -- convert path\to\Big_Laser_Test_File.lbrn2
    cd ..\LaserSend
    dotnet run

Expect possible compile errors in `LaserSend`. Likely spots: a name in the
shared code clashing with `System.Drawing` or `System.Windows.Forms` (both are
global usings in that project), or a Windows Forms member used wrongly.

Then check in the window: the report shows with proper line breaks, drag and
drop works, a bad file shows a message instead of crashing, and Send with the
placeholder queue name says to set `lprQueue`.

Also worth doing at a desk first: in LightBurn 2.2, type some text on a Fill
layer, save, convert. If the report says text was skipped for having no
outlines, dad's process needs a "convert text to path" step, or the reader
needs work.

## On-site test, in order

Bring: scrap 3 mm plywood or MDF, a camera, a USB stick, this repo built.

1. **Find the LPR queue name.** The print server's status page at
   `http://192.168.1.43`, or the port settings of the old printer on the 32-bit
   machine. Put it in `pattern.json` as `lprQueue`.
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
| LightBurn job upside down or mirrored | Origin assumption wrong | Change `lightBurnOrigin` in `pattern.json` |
| Engraving has a ragged left or right edge | Run-up padding or our per-row trimming | Make rows fixed-width per band, like the capture |
| Curves are slow or rough | Too many tiny segments | Raise the flattening step in `Lbrn.cs` (`CurveStepMm`) |

The single most useful extra capture, if the old setup still runs: a job printed
with three pens set to clearly different speed and power. That would settle the
units and show exactly what the driver sends for mixed pens.

## Open questions

1. Does the laser apply per-pen power on cuts? Inside engraving?
2. Are `VS` and `FS` really 0.1% and 1% units across the range?
3. Does the cuts-only start sequence work?
4. What does `RS` do? What do explicit PPI values change?
5. Does the TRENDnet box accept LPR from a PC other than the one it was set up
   with? What is its queue name? Does it also listen on 9100?
6. Which corner does LightBurn measure from once a real 635 x 458 device is set
   up, and do the mirror flags change the saved coordinates?
7. Does LightBurn 2.2 save outlines with text?
8. Are curves smooth enough as short straight cuts?
9. Do repeated passes on engraving behave?

## Known gaps in the code

- No automated tests. A natural first set: round-trip the capture through a C#
  decoder, golden-file the test pattern, and convert the sample LightBurn files.
- "Nothing to do" errors do not include the notes that explain why.
- No warning when LightBurn has unsaved changes.
- Engraved rows extend past the artwork by the run-up padding on both sides.
  On the left the fixed X offset already allows for it. On the right nothing
  checks it, and it is unknown whether the laser needs room there at the far
  edge of the table.
