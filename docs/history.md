# History

What was done, in the order it happened. Dead ends are included because they
explain why the code looks the way it does.

## 1. The starting question

Chris had the GCC driver package (`Driver_Mercury-1_32Bit_Ver_3.58.zip`) and
asked how hard it would be to make something that works on 64-bit Windows. His
dad runs the laser from CorelDRAW X8 on a 32-bit Windows VM. That setup works
but is out of support, awkward, and has a bug: it does not handle multiple power
levels in one job.

## 2. Looking at the driver

See [old-driver.md](old-driver.md) for detail. The conclusions:

- It is a classic user-mode Windows printer driver (v3 model), built in 2007 from
  Microsoft's plotter driver sample. There is no source. A 64-bit Windows print
  spooler cannot load its 32-bit DLLs.
- Porting it means rewriting a printer driver from disassembly and getting it
  signed. A large job for a fragile result.
- The data it sends to the laser is simple. Writing that data ourselves and
  skipping the driver is a small job.

That reframed the project from "port a driver" to "produce the job format".

## 3. Decoding the job format

The driver DLL was disassembled with a handful of throwaway Python scripts and
read function by function, together with the model INI file (`GL358_MER.ini`).

- First mistake: the driver has two output back ends. The first one decoded was
  the binary "Explorer" format (header starts `ESC !v`). The INI says the Mercury
  is `MACH_TYPE = 0`, which selects the other one: plain HP-GL style text. The
  work was redone for the right back end.
- The result was written up as a spec with every item marked by how sure we were.
  It is now [job-format.md](job-format.md).

## 4. Deciding what dad should use

Options discussed, in order:

1. Swap the laser's controller for a modern one that LightBurn drives directly.
   Rejected: Chris wants the machine stock.
2. Stay in CorelDRAW on the VM. Rejected as the end state: out of support, and
   Chris has no confidence in it.
3. LightBurn with G-code output, converted to the Mercury format. A Python
   converter for cuts only was written (`mercury_gcode.py`, not in this repo).
   Parked: the converter covered cuts only, and turning G-code back into pens and
   engraved rows looked like the bigger lift once engraved text became a
   requirement.
4. Print from any program to Windows' XPS writer, convert the XPS file. Built and
   working (see section 7). Parked when option 5 turned out better.
5. Read the LightBurn project file directly. Current approach (section 8).

Chris clarified along the way: dad wants to learn LightBurn; Chris wants him
cutting as soon as possible; after one on-site test the 32-bit machine should be
retired.

## 5. Requirements, from two short interviews

- A handful of pens with different power levels. Even basic XY with two power
  levels would be enough.
- Engraved (raster) text.
- Speed and power both entered as 0 to 100, the same numbers the old driver uses.
- Position: fixed, measured from the home corner.
- One job at a time: send, then press Start on the laser.
- Not needed: photos, rotary, stamp mode, 3D mode.
- No migration of old CorelDRAW designs. Starting fresh.
- New code in C# / .NET. Chris has the .NET 10 SDK.
- Chris can visit occasionally to test. No remote access to the old machine.
- "The stuff that doesn't work is fine. He will understand as long as he has a
  process."
- Layer colors for the template: red = cut, black = engrave, blue = light score,
  green = text.

How the laser is connected: its parallel port goes to a TRENDnet TEW-P1PG
wireless print server, which the old PC sees as a parallel port. On dad's network
it is at 192.168.1.43.

## 6. The capture, and what it corrected

Dad printed a test drawing to a file from CorelDRAW X8 through the old driver
(two hairline squares, a filled square, a filled rectangle, the word TEST, 500
DPI). That file is the only real job we have. Decoding it back to a picture
reproduced the drawing exactly, which confirmed the spec. It also corrected it:

- The spec had a `PUSPPG;` after the final `PG;` (the string is in the driver).
  Real output ends at `PG;`. Removed.
- The blank run-up on each side of an engraved row was assumed constant. The
  capture showed 18 bytes; the driver code computes it from the pen's speed. The
  formula was derived from the code and reproduces 18 at the capture's settings.
- It explained the multiple-power bug: the red square was sent on pen 14 (gray),
  not pen 2 (red). The drawing's colors are being converted to gray before the
  driver sees them, so the red pen's settings never apply. Details in
  [old-driver.md](old-driver.md).

## 7. MercuryTest: test pattern, sender, XPS converter

Chris asked for a test pattern and a way to send it: "a grid of time and power
that does 6 outlines, 6 fill and one cutout", sized for thin plywood or MDF.

- `make` builds a 13-pen job: six engraved squares (3 powers x 2 speeds), six
  outlined squares (3 powers x 2 speeds), one cut around the lot. Its purpose is
  to answer the biggest open question: does the laser really apply different
  power per pen.
- `send` talks to the print server directly, LPR by default with raw TCP as the
  alternative. Tested against small stand-in servers on the same machine, not
  the real print server.
- `convert` for XPS: Chris wanted dad off the 32-bit machine even if he stayed in
  CorelDRAW for a while, and the old driver's settings pages would be gone. The
  idea: print to Microsoft XPS Document Writer, read the XPS (a zip of XML with
  vector paths), map colors to a pens list in `pattern.json`, stroke = cut,
  fill = engrave. Tested on printouts from CorelDRAW Web and from LightBurn.
  Both converted correctly; the CorelDRAW one came out nearly identical to the
  old driver's job for the same drawing.
- Problem found: LightBurn's printout centers the artwork on the page, so
  position on the table is lost. A `moveTopLeftTo` setting was added as a
  workaround.

## 8. The pivot: read the LightBurn file

Chris: "why not just do this as a printer, build a simple ui and use the
LightBurn definitions for everything", then picked the variant where a separate
app reads the saved file. He also noted the layout problems came from not having
a real device set up in LightBurn, and would not exist if everything lived in
LightBurn.

- Checked whether LightBurn has a plugin system: it does not. LightBurn 2.2 has a
  new local HTTP API (a Labs feature) that reports the open file name and layer
  settings but not geometry. Useful later for convenience, not for the core.
- The `.lbrn2` format is XML and not officially documented. A Python prototype
  reader was written and checked against sample files from an open-source
  project (LightBurn 0.9 to 1.4), then ported to C# as `Lbrn.cs`.
- Chris then supplied his own file from LightBurn 2.2.02. It exposed one bug:
  identical shapes share their point lists and segment lists by ID, and a shared
  segment list of `LineClosed` has to be expanded per shape. Fixed.
- `Converter.cs` was restructured so the LightBurn and XPS front ends share one
  back end that builds the job.
- His file converts to a 44 KB job: two cut squares (pens 1 and 2) and one
  engraved layer (pen 3), engraving first.

## 9. LaserSend and the repo

- `LaserSend`, a small Windows Forms window: open or drop a file, read the layer
  list, click Send. Written without a Windows build machine. It was compiled
  against hand-written stand-ins for the Windows Forms types it uses, which
  checks the code but not the real API.
- Added `Tidy` in the converter: merges runs of short collinear cut segments
  (rounded corners were producing 3-pixel moves along straight edges).
- Chris created this repo. The code was copied in on 2026-12-03, uncommitted.

## Corrections Chris made along the way

Kept because they are easy to get wrong again.

- The machine is a laser engraver, not a 3D printer.
- Red is the conventional cut color, not black.
- "It kinda works" meant: there is a working 32-bit VM, but it has a bug with
  multiple power levels and he does not trust it.
- The 32-bit machine must not be opened to the internet.
