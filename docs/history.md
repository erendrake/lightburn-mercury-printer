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
  project (LightBurn 0.9 to 1.4), then ported to C# (now the `LightBurn` folder
  of the library).
- Chris then supplied his own file from LightBurn 2.2.02. It exposed one bug:
  identical shapes share their point lists and segment lists by ID, and a shared
  segment list of `LineClosed` has to be expanded per shape. Fixed.
- The converter was restructured so the LightBurn and XPS front ends share one
  back end that builds the job (now `JobBuilder`).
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

## 10. Notes, structure, tests, and a style file

Chris asked for three things in a row on 2026-12-03.

- **Notes.** `CLAUDE.md` and this `docs` folder.
- **Structure.** "1 class/struct/enum etc per file. I would like it to be more
  readable." The four big source files became a class library
  (`src/MercuryLaser`, about 40 files in folders by subject), a thin console app
  (`src/MercuryLaser.Cli`), and the window (`src/LaserSend`). Tuples that carried
  meaning became named types (`Point2`, `PixelPoint`, `PenSetting`, `MonoBitmap`,
  `FillRegion`, `LaserJob`). The console tool is no longer called `MercuryTest`.
  Before the change, the old code's output was captured for 48 runs (the test
  pattern and 23 drawings, each under two settings files). After it, all 24 jobs
  and all 48 console outputs were byte-for-byte identical.
- **Unit tests.** `tests/MercuryLaser.Tests`, xUnit, about 330 test cases. The
  tests decode jobs with their own reader (`JobDecoder`) instead of trusting the
  writer. Writing them turned up three things worth knowing:
  - Our writer reproduces the real captured job byte for byte, from the header
    to the last cut, when given the same drawing and pen settings. Only the
    final parking move differs, by design.
  - The old driver does not strictly alternate row direction. It starts each row
    from the end nearer the head, which is what our writer already did.
  - A cut-only job selects its first pen twice (`SP1;ESC%E;SP1;`). That is what
    the driver code does; it is not a bug in ours.
- **Style.** An `.editorconfig`, with the rule Chris asked for at warning level:
  the type must be evident on every line, so `var` only where the right-hand
  side spells the type out. `Directory.Build.props` turns style checks on during
  build.

The package feed was not reachable where this was written, so the tests were run
through a small stand-in for xUnit, not through `dotnet test`. See
[testing.md](testing.md).

## 11. Follow LightBurn

Chris asked for the window to use LightBurn's API to see which file is open and
load it by itself. Built from LightBurn's published API documentation (pairing,
a per-minute token, `GET /api/project`). The window gained a "Follow LightBurn"
tick box; the command line gained `mercury lightburn` to print what LightBurn
reports. 47 more test cases, all against a fake. Not yet tried against a real
LightBurn. The documentation does not say whether the reported file name
includes its folder, so the code handles both.

## 12. Color, the pen list, and the thumbnail

Chris asked for the thumbnail embedded in the file to show in LaserSend, for
some color in the interface, and whether the API could create the LightBurn
device (it cannot; see decisions D34). The window got a dark bar, a big green Send
button across the bottom, colored note and status strips, a real list of pens with each
LightBurn layer's color, and the picture LightBurn saves in the file. The
library's job description gained the same information in pieces (`PenSummary`,
placement, notes, thumbnail) so the window does not have to parse text. The
command line's text output is unchanged, byte for byte. The window was written
without being able to run it.

## 13. Follow Windows, bound the window, and check LightBurn's machine

Chris ran the colored window and sent a screenshot: Follow LightBurn worked
against his real LightBurn, and the list, colors and picture showed. He did not
like the title bar or the edgeless look, thought the Send button should be
bounded, and asked for UI feedback with a 77-year-old in mind. Of the
suggestions, he chose: both bars follow Windows' light or dark setting, and the
details stay on screen ("its not clutter to dad"). He then fixed the device in
his own LightBurn and asked for the app to flag a machine that is not set up
correctly.

Done: the window follows Windows' color mode, content sits inside a margin
with edged panels and a bounded Send button, and a machine check was added
(decisions D35 to D37). The library gained `LightBurnDeviceInfo`,
`MachineSetupCheck` and the file's device name; `mercury lightburn` prints the
machine and a verdict. 38 more test cases. Job bytes are unchanged for all
sample files; the only report change is the new "no machine chosen" note on the
one file saved that way. Suggestions from the review that were not taken up
and are still open: larger text, plainer wording in the list, a larger picture.

Chris ran it within minutes. Dark mode, the margins and the bounded button
showed as intended. The machine check called his correct device
"16129 x 11633.2 mm": LightBurn sends the size in millimetres while naming
inches as the units, and the code had converted it (decisions D37, correction).
Fixed, with his exact case as a test. The same screenshot showed two more
things: the list had a sideways scroll bar (the last column now fills the
width), and the re-saved file carries a mirror flag while LightBurn's thumbnail
shows the drawing mirrored left to right. That last one is open; see
lightburn-file-format.md, "Coordinates".

## 14. Icon, Settings page, and the mirror puzzle explained

The same night: an icon (a laser head firing onto wood), and a Settings page
so dad can change the laser's address himself (decisions D38, D39). 11 more
test cases.

The mirrored picture was explained by Chris: he set the device origin to back
left, and then rotated the drawing 180 degrees. A back-left origin flips an
existing drawing top to bottom; rotating it half a turn on top of that leaves
a left-to-right mirror, which is what LightBurn's picture showed. So the simple
reading holds: the numbers in the file are measured from the device's origin
corner. With his device at back left, `lightBurnOrigin` should be `topLeft`.
Not changed yet; see lightburn-file-format.md, "Coordinates".

## 15. Icon files in the repo, and blocking when the drawing is ambiguous

The icon's sizes went into `assets/` as PNG files. Chris then asked for
several LightBurn windows or documents to be handled, and chose blocking over
a warning or a choice list (decisions D40): following stops and Send is off
while more than one LightBurn is running, and a file with more than one page
is refused. 10 more test cases.

## 16. Back-left origin, an honest "Ready", a real connection check

After a second screenshot Chris asked for larger text and a picture that
grows, confirmed back left as the origin, and pointed out three things that
were wrong or weak:
- "Ready" showed while the queue name was still the placeholder. Fixed (D43).
- Check connection passed against a Windows PC that happened to be at the
  laser's address. It now asks the print server about the queue (D42).
- The Settings page's text boxes looked wrong to him (Windows' colored
  underline). Rebuilt with our own boxes (D44).
He also asked for the print server's documentation to be kept, since the box
will not last: `print-server.md`. 24 more test cases. Job bytes unchanged for
every sample file under both settings files; the default origin changed, so
files read with default settings now come out the other way up, on purpose.

## 17. Guardrails, and the connection check wrong a second time

Chris asked what else would make it safer for dad and took six of the
suggestions (decisions D46): a picture of the job on the table, a question
before sending with unsaved changes or sending the same job twice, a send log,
a warning for files from a newer LightBurn, and skipped work shown loudly.
Automatic updates and an installer were left for later.

While that was being built he tried Check connection with an invented queue
name against the Windows PC at the laser's address, and it went green. The
check had assumed a "yes" to a queue name meant the name was known. It now
asks about a made-up name as well and, if that is accepted too, looks at the
machine's own web pages (D42, rewritten). He also asked for a straight answer
on how likely all this is to work; the answer given is in the conversation and
comes down to: the job format is well supported by the captured job, the
network path is probably fine, position and orientation are reasoned and not
cut, and the window gets one small fix per round of testing.

A build error (WFO1000) on the Settings page's new text box was fixed on the
way. 62 more test cases.

## 18. The page block that never fired
Chris sent a screenshot of the new job picture. It showed two of most shapes
and two squares LightBurn's picture did not have. Cause: his file had a second
page, and the page block (section 15) looked for an attribute that LightBurn
does not write, so both pages were stacked into one job. He copied the file
into the repo, then added a third page (named "Hi Claude, here is a 3rd page",
a face of four ovals). Both files are now fixtures. Pages after the first are
groups marked `SubType="Page"`; the block counts those (D47). The same
screenshot showed the list's sideways scroll bar back, caused by a 240 px
minimum on the last column; lowered to 120. His real printer turned out to sit
at the laser's address on his own network, behind a login page, which is why
Check connection had answered at all.

## 19. On site: the Mac, the first real send, and front left

2026-12-08, on dad's network. The .NET 10 and 11 SDKs went onto Chris's Mac and
`dotnet test` ran for real for the first time: all passed. The library and the
command line run there as they are. The window does not: Windows Forms.
The print server was not at 192.168.1.43 but at 192.168.1.28, handed out by
DHCP. Its status page gave the queue name, `PS-7270EE-P1`. The test pattern
went over LPR from the Mac, the box counted the job, and the laser's panel
listed it. Chris deleted it there and a second one was sent, named
`LowerLeftTest` and placed 20 mm up from the front edge of a 458 mm table.
Dad asked for the origin at the lower left and Chris agreed (D53).
Dad then measured the bed with a ruler, about 23.5 x 16 inches, smaller than
the driver's 25 x 18. The table became 597 x 406 mm everywhere (D54).
Chris then asked to follow the origin LightBurn saves in each file, with no
setting to get out of step, and to mark that corner in the window (D55).
The pattern was run on cardboard (out of focus: two squares showed) and on
wood (in focus: all squares told apart, but close). Both landed 24 mm from
the front edge against 20 aimed for, so the depth became 410 mm (D56).
Not done that day in this session: pressing Start, Check connection, the
window, a LightBurn file.

## Corrections Chris made along the way

Kept because they are easy to get wrong again.

- The machine is a laser engraver, not a 3D printer.
- Red is the conventional cut color, not black.
- "It kinda works" meant: there is a working 32-bit VM, but it has a bug with
  multiple power levels and he does not trust it.
- The 32-bit machine must not be opened to the internet.
