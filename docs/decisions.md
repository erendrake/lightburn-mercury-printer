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
open for a while. Cost: unsaved changes in LightBurn are not sent. When
following LightBurn (D22) the window shows a warning while LightBurn has
unsaved changes. It does not block Send.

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

### D22. Follow LightBurn through its local API (Chris asked for this)
LightBurn 2.2 has a local HTTP API (a Labs feature). LaserSend can ask it which
file is open and load that file by itself, reload it each time it is saved, and
warn while LightBurn has unsaved changes. The API does not expose geometry, so
the drawing is still read from the saved file.

Choices inside this:
- **Opt in.** A "Follow LightBurn" tick box. Nothing contacts LightBurn until it
  is ticked, because the first contact makes LightBurn show a permission dialog.
  The choice is remembered. Opening or dropping a file by hand unticks it.
- **Least access.** We ask for the read-only `project` capability and nothing
  else. LightBurn's documentation notes that `project` also covers the camera
  overlay image; we never request it.
- **The secret is per person, per computer.** Stored in the user's application
  data folder (`LaserSend/state.json`), not in `pattern.json` and not in the repo.
  It is a plain file. It only works on this computer unless network access is
  switched on in LightBurn.
- **Polling, every 2 seconds, only while ticked.** Simple, and cheap on loopback.
  LightBurn also offers an event stream; not needed for this.
- **Unknown at the time of writing:** whether LightBurn's `filename` is a full
  path or just a name. The code handles both: a full path is used as is, a bare
  name is looked for in the folder of the current file, the last folder used,
  then Documents, Desktop and Downloads.
- Using the API means accepting LightBurn's API terms (API-EULA.md in their
  LightBurn-REST repository). It is not version-stable yet and may change.

## Transport and safety

### D33. The window shows LightBurn's own colors and picture (Chris asked for color and the thumbnail)
- The pen list shows each layer's LightBurn color in its first cell, so a row
  can be matched to the drawing without reading names.
- The picture is the thumbnail LightBurn saves inside the file. It costs
  nothing and is exactly what dad saw in LightBurn. Cost: it is the drawing as
  saved, not the job. It shows layers that are switched off or skipped, and it
  cannot show a mistake in our conversion.
- The Send button is big, green, and runs along the bottom (Chris's call). It
  is the one control that reaches the laser, so it is the one that cannot be
  missed. It turns gray when there is nothing to send. Since D35 it sits inside
  the window's margin instead of touching the edges.
- The note and status strips are green, amber, red or blue by what they say.
  All colors live in one file (`Theme`).

### D34. The LightBurn device is set up by hand or imported, not through the API
Chris asked whether the API could create the device. It cannot: the API reads
state and project data, changes layer cut settings, and imports files. It has
nothing for devices. The route instead: create the device once in LightBurn
(635 x 458 mm, origin bottom left), export it from the Devices window, keep that
file in the repo, and import it on dad's PC. Not done yet.

### D35. The window follows Windows' light or dark setting, and nothing touches its edge (Chris)
The first colored version had a dark slate bar under a light title bar, panels
that ran to the window's edge, and a Send button that ran edge to edge. Chris
disliked the title bar and the edgeless look, and asked for both bars (the
title bar and the app's own bar) to match Windows: dark when Windows is dark,
light when it is light.
- `Application.SetColorMode(SystemColorMode.System)` at startup. Windows Forms
  then darkens the title bar and its own controls when Windows is dark.
- The bar, the window background, the list and the details box use Windows'
  system colors, so they need no code to switch. Only the message strips and the
  Send button have colors of our own, each with a light and a dark version
  (`Theme`).
- Everything under the bar sits inside a 16 px margin. The list, the details
  box and the picture have a one-pixel edge. The Send button is still wide and
  green but bounded by the margin.
- The picture stays on white in dark mode. LightBurn draws it for a white page
  (black layers would vanish on a dark background).
Cost: the color-mode API was marked experimental in .NET 9 (warning WFO5001,
switched off in `LaserSend.csproj`). Windows Forms does not support it in
Windows' High Contrast mode, where the window falls back to the classic look.
Whether an already open window flips when Windows is switched is not known;
the window re-applies its own colors if Windows tells it the colors changed.
None of this has been seen running by its author.

### D36. The details stay on screen (Chris)
A review suggested hiding the technical details (placement, notes) behind a
button to make the window calmer for a 77-year-old. Chris's answer: the details
are important to dad and are not clutter to him. They stay visible. Do not
hide them in a later tidy-up.

### D37. Flag a LightBurn machine that does not match the laser (Chris)
A drawing's place on the table is worked out from the working-area size in
`pattern.json` (635 x 458 mm). If LightBurn's device has another size, every job
lands in the wrong place with no error. Two checks:
- **While following LightBurn:** `GET /api/project` reports the device's name and
  working-area size. `MachineSetupCheck` compares the size with the settings,
  within 1 mm. The size is read as millimetres whatever units LightBurn names
  (see the correction below). A mismatch shows a red strip at the top of the window saying what
  LightBurn has, what it should be, and where to fix it. Send then asks
  "Send to the laser anyway?" with No as the default. It warns and asks rather
  than refuses: the API is a Labs feature, and a wrong reading must not leave
  dad unable to work.
- **Always, from the file:** LightBurn writes the device name into the file.
  "No Machine" means no device was set up when it was saved, and adds a note.
- If LightBurn is closed after a mismatch was seen, the warning stays until
  LightBurn answers again or a file is opened by hand: the file was still drawn
  on that machine.
What this cannot catch: the **origin corner**. The API does not report it. The
file's `MirrorX` / `MirrorY` flags are the only hint and their meaning is not
verified. `mercury lightburn` prints a reminder of the expected corner.
**Correction, same evening.** The first version converted the size by
`units.distance`, because LightBurn's API specification says distances come in
the person's display units. On Chris's PC (LightBurn 2.2.02) the device was
correct and the check called it 16129 x 11633.2 mm: LightBurn had sent 635 x 458
with the units named as inches, and the code multiplied by 25.4. So
`machine_size` is in millimetres regardless of the display units, at least in
2.2.02. The check now reads it as millimetres. If LightBurn names inches, a
size that is right when read as inches is also accepted, in case another
version follows the specification. `mercury lightburn` prints the numbers and
the unit name exactly as reported.
What is verified, from Chris's PC: the device name and size are read from a
real LightBurn, and "No Machine" is what a file carries when no device was set
up. Not verified: what the API reports with no device, and the exact unit name
LightBurn uses for inches ("in", "inch" and "inches" are recognised).

### D38. A Settings page for where the laser is, saved per computer (Chris)
Dad needs to be able to fix the laser's address without editing a file. The
window has a Settings button that opens a small page with three things: the
print server's address, its queue name, and LPR or raw. A "Check connection"
button connects to the print server and hangs up without sending anything, so
it proves the address and port but not the queue name.
- **Where it is saved:** in `LocalState` (`%LocalAppData%\LaserSend\state.json`),
  not in `pattern.json`. These three values belong to one network, and
  `pattern.json` is replaced every time a new copy of the program is installed.
  The repo's copy still has the placeholder queue name, so writing dad's values
  there would lose them on every update.
- **Which wins:** what the Settings page saved, over `pattern.json`. Anything not
  set on the page comes from the file. The ports stay in the file only.
- **Command line:** uses the same saved values when run without `--config`, so
  `mercury send` goes where the window sends. With `--config` it uses that
  file alone.
- **Not on the page, on purpose:** resolution, the LightBurn origin corner and
  workspace size. Those decide where the laser burns and are not for adjusting
  on the day.
Cost: the address can now come from two places. The page shows what is in use.

### D39. The icon
A laser head firing down onto wood, with a spark and the line already cut.
Drawn by `tools/make_icon.py` (Pillow) into `src/LaserSend/LaserSend.ico`, sizes
16 to 256. Sizes of 32 and under use a simpler version. The `.ico` is checked
in; the script only needs running if the drawing changes.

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

### D27. C# / .NET 10, no NuGet packages in the shipped code (Chris chose the language)
Framework only: `System.Text.Json`, `System.Xml.Linq`, `System.IO.Compression`,
sockets. The library and both apps build anywhere the SDK is installed. The test
project is the one exception: it needs xUnit from NuGet.

### D28. Windows Forms for the window
The simplest way to get a native window from the SDK alone. The window is thin;
all logic is in the shared files.
Cost: Windows only, and it could not be built where it was written.

### D29. One class library, two thin apps (Chris asked for more structure)
`src/MercuryLaser` holds everything. `src/MercuryLaser.Cli` and `src/LaserSend`
only parse input and show output. This replaced the first arrangement, where
the window compiled the console tool's source files directly.
One type per file, file named after the type, folders by subject, namespace
matching the folder.

### D30. Settings live in a JSON file with comments
`pattern.json` at the repo root, copied beside each program by the build. Read
from the current folder, then from beside the program. The name is left over
from the test pattern and is a candidate for renaming.

### D31. Tests check the writer with an independent reader
The test project has its own decoder for the job format (`JobDecoder`), written
from the spec and proven on the real captured job. Tests build a job, decode it,
and assert on what the laser would do: which pixels burn, which segments are
cut, with which pen, in what order. A writer bug cannot hide behind a matching
bug in the tests' expectations.
The captured job and Chris's LightBurn file are in the repo as test fixtures.
xUnit was chosen as the most common .NET test framework; nothing depends on it
beyond `[Fact]`, `[Theory]` and `Assert`.

### D32. The type must be evident on every line (Chris)
`var` only when the right-hand side spells the type out. Never for built-in
types or for a method's return value. Enforced by `.editorconfig` at warning
level and checked during build. Explicit accessibility modifiers and
file-scoped namespaces are enforced the same way. Other style rules are
suggestions.

## Open decisions

- Names: the library is `MercuryLaser`, the console tool builds as `mercury`. Chosen
  during the restructure without asking; easy to rename.
- Whether to rename `pattern.json`.
- Whether engraving passes should repeat the whole area (current) or be dropped.
- Whether dad needs a picture preview in LaserSend before sending.
- What to do if the laser turns out not to honor pen changes inside engraving:
  one engrave layer per job, or one job per engrave layer sent back to back.
