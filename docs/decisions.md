# Decisions

Each entry: what was decided, why, and what it costs. Numbered for reference, not
ranked. "Chris" marks decisions he made outright; the rest were proposed during
the work and accepted, or are implementation choices that have not been
challenged yet.

## Direction

### D1. The laser stays stock (Chris)
No controller swap. A modern controller would make LightBurn work natively, but
Chris wants the machine unmodified.
Cost: we own a converter and the knowledge of an undocumented job format.

### D2. Bypass the driver; do not port it
The driver is a 32-bit user-mode printer driver with no source. Its output
format is simple. We produce that output ourselves.
Cost: everything the driver's settings pages did (pens, DPI, modes) has to come
from somewhere else. See D6.

### D3. No printer driver of our own
A custom 64-bit printer driver was considered ("why not just do this as a
printer"). Rejected in favor of an ordinary app: no driver signing, no spooler
plug-ins, nothing to break on a Windows update.
Cost: dad cannot "print to the laser" from arbitrary programs. The parked XPS
route (D20) covers that case if it is ever needed.

### D4. LightBurn is the design tool; the app reads its saved `.lbrn2` file (Chris)
Alternatives were LightBurn's G-code output and printing from LightBurn. Reading
the project file gives us exact geometry in millimetres, table position, and the
layer settings, with no intermediate format.
Cost: the file format is undocumented and could change between LightBurn
versions. The reader reports what it does not recognise instead of guessing.
LightBurn has no plugin system, so this has to be a separate app.

### D5. Get dad cutting first; polish later (Chris)
One on-site test, then retire the 32-bit setup. Features that do not work are
acceptable if there is a clear process and clear messages.

## How LightBurn maps to the laser

### D6. LightBurn's layer settings are the only source of settings
One laser pen per LightBurn layer. Mode, power, speed, passes, order, and the
Output switch all come from the layer. The app has no settings table of its own
for LightBurn files.
Why: one place to look, and it is the place dad is learning anyway.
Cost: at most 16 layers with output per job (the laser has 16 pens). Sub-layers
are ignored with a note.

### D7. LightBurn's speed number is used as a percent (Chris)
LightBurn stores speed in mm/s. We use the number as 0.1 to 100 percent, the
same scale as the old driver. Chris: "0-100 being both speed and power should be
fine. The other alternative is to measure speed."
Cost: LightBurn's label says mm/s (or mm/min) and that is not what happens.
Values above 100 are clamped with a note. If real speeds are ever wanted,
measure the laser at 100% and add a conversion.

### D8. Power is the layer's Max Power
Min Power is ignored. The Mercury has one power value per pen.

### D9. Line = cut, Fill = engrave, Offset Fill = engrave as normal Fill
Image layers and images are skipped with a note (photos are out of scope). Tool
layers are ignored silently, as in LightBurn.

### D10. Engrave everything first, then cut
Within each group, layers go in LightBurn's order (priority, then index).
Why: the one real job we have puts the raster section before the vector section
and we keep to that shape. Engraving before cutting is also right for the
material (cut parts can shift).
Cost: LightBurn's order is not honored across the engrave/cut boundary. A Line
layer placed above a Fill layer in LightBurn still runs after it.

### D11. Fill is engraved at the job DPI; LightBurn's line interval is ignored
Default 500 DPI, the only resolution seen in a real job.
Cost: dad cannot trade resolution for time per layer. Changing `dpi` in
`pattern.json` changes it for the whole job.

### D12. A Fill layer is filled as one picture, even-odd
All closed shapes on the layer are filled together, so a shape inside another
makes a hole. This is how LightBurn treats a Fill layer and it makes letters
with holes work. Open shapes on a Fill layer are skipped with a note.

### D13. Curves become short straight cuts
Flattened at 0.15 mm steps, then collinear runs are merged. The job format has
no arc or curve command that we know of.
Cost: untested on the laser for smoothness and speed around curves.

### D14. Text comes from the outlines LightBurn saves with it
A LightBurn text object carries its letter outlines. We use those, so fonts do
not matter. If a text object has none, it is skipped with a message telling dad
to convert it to a path.

### D15. Position is fixed from the home corner (Chris)
The drawing's position in LightBurn's workspace is its position on the table.
No "current position" or "user origin" modes.
This requires the LightBurn device to be 635 x 458 mm. The corner LightBurn
measures from is a setting (`lightBurnOrigin`, default bottom left) so a mirrored
first job is a one-word fix.

## Process

### D16. One job at a time; dad presses Start on the laser (Chris)
The app only sends. It never starts the laser and cannot stop it. Stopping is
the laser's own panel.

### D17. The file is re-read when Send is clicked
What goes to the laser is whatever was last saved, even if the window has been
open for a while. Cost: unsaved changes in LightBurn are not sent, and nothing
warns about that yet. The LightBurn local API could (see D22).

### D18. Off-table and over-limit are errors, not clamps
A drawing that leaves the table, or more than 16 layers, stops with a message.
Nothing is silently moved or dropped.

### D19. Template colors (Chris)
Red = cut, black = engrave, blue = light score, green = text (engrave). With the
file route the color carries no meaning to the app; the layer's mode does. The
colors are a convention for the LightBurn template.

## Things kept but not on the main path

### D20. XPS print route: parked, still in the code
`convert file.oxps` works: any program prints to Microsoft XPS Document Writer,
colors pick pens from the `pens` list in `pattern.json`. Kept as the way to run
CorelDRAW or other drawings without the old driver.
Known gap: LightBurn centers its printout on the page, so position is lost;
`moveTopLeftToXmm/Ymm` places the drawing at a fixed spot instead.

### D21. G-code route: parked, not in the repo
A Python G-code to Mercury converter (cuts only) exists outside the repo.

### D22. LightBurn local API: later, convenience only
LightBurn 2.2 has a local HTTP API (Labs feature). It can tell us which file is
open and whether it has unsaved changes. It does not expose geometry, so it
cannot replace reading the file.

## Transport and safety

### D23. Send straight to the print server; no Windows printer
LPR (port 515) by default, raw TCP (port 9100) as the alternative. The print
server is the existing TRENDnet TEW-P1PG.
Why: no driver, no spooler, works the same from any PC on the network.
Cost: needs the server's LPR queue name. The app refuses to send while the
placeholder is still in `pattern.json`.

### D24. Unused pens are sent with zero power
The header always sets all 16 pens. The old driver sends defaults (speed 50,
power 50) for unused ones. We send power 0 so a stray pen select cannot burn.

### D25. The 32-bit machine is never exposed to the internet (Chris)
"I haven't wanted to open his very out of support 32 bit machine to the
internet." Any remote help goes to the 64-bit PC.

### D26. After the job the head parks up and to the right of the work
Same idea as the old driver's Home mode: `parkTopRight` moves the head 10 mm
past the right edge of the work, at the top, so the piece is clear.

## Code

### D27. C# / .NET 10, no NuGet packages (Chris chose the language)
Framework only: `System.Text.Json`, `System.Xml.Linq`, `System.IO.Compression`,
sockets. Builds anywhere the SDK is installed.

### D28. Windows Forms for the window
The simplest way to get a native window from the SDK alone. The window is thin;
all logic is in the shared files.
Cost: Windows only, and it could not be built where it was written.

### D29. Shared code is linked, not a class library
`LaserSend.csproj` compiles `..\MercuryTest\*.cs`. Two projects, no project
reference, one copy of the source.
Cost: both programs carry both entry points (`StartupObject` picks one), and
shared code must avoid names that clash with Windows Forms' global usings. If
the code grows, move it to a `Mercury.Core` library.

### D30. Settings live in a JSON file with comments
`pattern.json`, read from the current folder, then from beside the program. The
name is left over from the test pattern and is a candidate for renaming.

## Open decisions

- Whether to keep `MercuryTest` as the name of the console tool and namespace.
- Whether engraving passes should repeat the whole area (current) or be dropped.
- Whether dad needs a picture preview in LaserSend before sending.
- What to do if the laser turns out not to honor pen changes inside engraving:
  one engrave layer per job, or one job per engrave layer sent back to back.
