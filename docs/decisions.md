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

### D7. LightBurn's speed number is used as a percent (Chris) [replaced by D48]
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
**Replaced by D65** for images: dithered Image Modes are engraved.

### D10. Engrave everything first, then cut
Within each group, layers go in LightBurn's order (priority, then index).
Why: the one real job we have puts the raster section before the vector section
and we keep to that shape. Engraving before cutting is also right for the
material (cut parts can shift).
Cost: LightBurn's order is not honored across the engrave/cut boundary. A Line
layer placed above a Fill layer in LightBurn still runs after it.

### D11. Fill is engraved at the job DPI; LightBurn's line interval is ignored
**Replaced by D50** for LightBurn files: the line interval now sets the job DPI.
Still true for XPS printouts and the test pattern, which use `dpi` from
`pattern.json` (default 500, the only resolution seen in a real job).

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
measures from was a setting (`lightBurnOrigin`). Its default was bottom left
until D41 made it back left. Since D51 it comes from each file instead.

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
  else. (Widened by D49 to `project` and `state`, both read-only.) LightBurn's documentation notes that `project` also covers the camera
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
(635 x 458 mm, origin back left, see D41), export it from the Devices window, keep that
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
button tests them without sending a job (D42).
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
- **Not on the page, on purpose:** resolution and the LightBurn origin corner
  (since D51 the origin comes from each file). The workspace size was here too
  until D52 put the bed size on the page.
Cost: the address can now come from two places. The page shows what is in use.

### D39. The icon
A laser head firing down onto wood, with a spark and the line already cut.
Drawn by `tools/make_icon.py` (Pillow) into `src/LaserSend/LaserSend.ico`, sizes
16 to 256. Sizes of 32 and under use a simpler version. The same script writes
each size as its own PNG into `assets/` (Chris asked for them in the repo), for
a shortcut, a README or a Mac build later. The program itself uses only the
`.ico`. All of it is checked in; the script only needs running if the drawing
changes.

### D40. Block when it is not clear which drawing is meant (Chris)
Chris asked whether to flag, offer a choice, or block when several LightBurn
windows or documents are open, and chose block. Two cases:
- **More than one LightBurn window.** Each LightBurn window is a running copy
  of its own with one drawing (File > New Window starts another). LightBurn's
  API listens on one fixed port, so only one window answers, and nothing says
  which. While Follow LightBurn is ticked and more than one LightBurn is
  running, the window shows a red note, turns the Send button off, and asks
  LightBurn nothing. It clears by itself when one window is left. The count is
  checked again at the moment Send is clicked. Counting is by running programs
  named `LightBurn` (`LightBurnWindows`). A file opened by hand is not blocked:
  that choice was explicit.
- **More than one page in the file.** LightBurn 2.2 files can hold several
  pages (the tabs in LightBurn). We do not know how the file says which shape
  is on which page, so the reader would pile every page into one job. A file
  that lists more than one page is refused with a message naming the pages.
A choice list was not built: with two windows the API can only speak for one
of them, so there is nothing reliable to choose between.
Not verified: that the program is called `LightBurn` on dad's PC (the
`mercury lightburn` command prints the count, which shows it), which window
answers the API when two are open. How a real multi-page file lists its pages
was assumed here (`Page0Name`, `Page1Name`, ...) and the assumption was wrong:
see D47.

### D41. LightBurn's origin is back left (Chris)
Chris set his LightBurn device's origin to back left, and said that is what dad
would pick too. Back left is the laser's own home corner, so with it LightBurn's
numbers are the laser's numbers: x to the right, y toward the front, nothing
flipped. `lightBurnOrigin` now defaults to `topLeft` in the code and in
`pattern.json`.
The old warning ("saved with a mirrored device origin") fired on every file
from such a device. It is replaced by a comparison: the file's `MirrorX` /
`MirrorY` flags say whether it was saved for front left (neither set) or for
some other corner, and a note appears only when that disagrees with the
setting. The note tells the person to open the file in LightBurn with the laser
chosen, check it, and save it again.
Limits: which flag goes with which corner is still not verified, so a file
saved for back right would not be told apart from back left. And nothing has
been cut yet, so "back left needs no flip" rests on LightBurn's own before and
after pictures (lightburn-file-format.md, "Coordinates"), not on the laser.

### D42. Check connection asks the print server a real question (Chris)
The first version only opened a connection. On Chris's network a Windows PC sat
at the laser's address and accepted it, so the check said all was well.
The second version named the queue and read the one-byte answer. The same
Windows PC said yes to an invented queue name ("PS-12345-P1") and the check went
green again. So a "yes" alone proves nothing: some machines accept any name.
The check now, for LPR, in up to three steps:
1. Name our queue and read the answer, then cancel with LPD's "abort job"
   before any file is announced. No answer or "no" is red.
2. Do the same with a made-up queue name. "No" to that and "yes" to ours means
   the machine really knows our queue: green.
3. If it says yes to the made-up name too, read the machine's own web pages for
   our queue name (`QueueNameFinder`). Found: green. Not found: amber, with a
   message that it accepts any name and may not be the laser's print server.
Amber also when the queue name is not set yet, or the method is Raw: then all
that can be said is that something accepts connections.
No job is sent at any step.
Cost and unknowns: this opens a job on the print server (twice, in step 2) and
cancels it. That is the same first step every real send makes, but it has not
been tried on the TRENDnet box. The first use on site should be watched: the
laser should do nothing. Whether the TRENDnet box refuses unknown names is not
known. If it accepts any name, green then depends on step 3, which depends on
its pages being readable (D45). If neither works on the real box, the check
will sit at amber for a correct setup, and will need rethinking with the box
in hand.

### D43. "Ready" only when a job could actually go (Chris)
The status line said "Ready" with the placeholder queue name still in place,
where Send would have been refused. Now the settings are checked when a file is
loaded (`JobSender.WhyNotReady`): no address, or no real queue name for LPR,
gives an amber "Not ready to send. ... Click Settings." and a gray Send button.
Saving the Settings page loads the file again, so the line updates.
This looks at the settings only. A queue name that is filled in but wrong still
says Ready; Check connection is what catches that.

### D44. Larger text, a picture that grows, and a plainer Settings page (Chris)
- Text is 12 pt (was 10), the Send button 18 pt. Strip heights, list columns
  and the details box grew to match.
- The picture takes 30 % of the window's width, between 340 and 580 px, so it
  grows when the window does.
- Chris disliked how Windows marks the text box being typed in (a colored
  underline). The Settings page now uses its own box (`FieldBox`): a thin edge
  all round that becomes a thicker one in Windows' highlight color. The page
  sizes itself to its contents instead of leaving a gap, and has a line above
  Save and Cancel.

### D45. "Find it for me" reads the queue name off the print server (Chris)
Chris asked why the program could not get the queue name itself. It can try.
The print server shows the name on its own setup pages, and the name has a
fixed shape (`PS-`, six letters or digits, `-P1`). `QueueNameFinder` opens the
front page at the address, follows the links and frames on it (same machine
only, 25 pages at most), and takes anything of that shape. One name found is
put in the box; none, or more than one, says so and falls back to the by-hand
instructions. It only reads pages. Check connection then confirms the name.
Not verified: the real box's pages have never been seen, so this is built on
the name's shape rather than on a known page. If the page builds the name with
script instead of carrying it in the text, or needs a password, it will find
nothing. On site, if it finds nothing, save the System page from a browser so
the finder can be taught where to look.

### D46. Six guardrails (Chris)
Asked what else would make this safer for dad, Chris took all six suggested:
1. **A picture of the job on the laser's table.** `JobBuilder` hands back the
   placed shapes in millimetres from the home corner (`JobPicture`), and the
   window draws them on the table's outline with the home corner and the front
   marked (`JobPictureView`). It is made from the same shapes the job is made
   from, after placement, so a flip or an offset shows. It is not decoded from
   the job's bytes, so it would not show a fault in the writer itself.
   LightBurn's own picture stays, smaller, underneath.
2. **Unsaved changes ask before sending.** While following, if LightBurn says
   the drawing has unsaved changes, Send asks first: the laser would get the
   last saved version.
3. **A send log.** Every attempt is a line in
   `%LocalAppData%\LaserSend\sent\sends.jsonl` (time, file, a fingerprint of
   the job, size, where it went, whether it went). The last 100 jobs are kept
   beside it as `.prn` with the report shown for each. The Settings page has a
   "Sent jobs..." button that opens the folder. Nothing in the log can stop a
   send: if it cannot be written it is skipped. (20 until 2026-12-22: a day of
   experiments had pushed out the jobs dad asked about. 100 of his largest are
   about 150 MB.)
4. **Double-send question.** If the very same job (same bytes) was the last
   thing sent, within 10 minutes, Send asks before sending it again. Ten
   minutes is a guess at "by mistake" versus "making another one"; it is
   `SendConcerns.JustSentWindow`.
5. **Newer LightBurn warning.** A file saved by a LightBurn newer than the one
   the reader was checked with (2.2.02, `LightBurnConverter.NewestCheckedVersion`)
   gets a warning. Raise the constant after checking a newer version's file.
6. **Skipped work is loud.** Notes that mean "this may not be what you expect"
   (skipped layers, changed speeds, origin mismatch, no machine, newer
   LightBurn) are now the job's `Warnings`. One shows in an amber strip; more
   than one shows a count, with each marked "Check:" at the top of the details.
   "Read as: ..." stays a plain note.
The three questions (machine mismatch from D37, unsaved changes, double send)
are asked together in one box with No as the default (`SendConcerns`), so he is
asked once.

### D23. Send straight to the print server; no Windows printer### D23. Send straight to the print server; no Windows printer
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

### D27. C# / .NET 10, no NuGet packages in the shipped code (Chris chose the language) [exceptions: D63, D69]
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

Added 2026-12-22: **one window at a time** (`OneWindow`). Dad's diary shows Laser
Send starting two or three times in the same second, five times on 2026-12-19,
probably because it was slow to appear. A second one now brings the first
forward and ends. If the first is just closing, the second waits and then opens.

### D47. The page block, rebuilt on real files (Chris)
The page block of D40 never fired. Chris added a second page to his test
drawing, and Laser Send loaded it and stacked both pages into one job. He saw
it in the new job picture (D46): it showed shapes that LightBurn's own picture
did not. The check had looked for `Page1Name`, a guess from a one-page file.
LightBurn stores later pages as groups marked `SubType="Page"` instead (see
lightburn-file-format.md).
- **Now:** the pages are `Page0Name` plus every page group. More than one is
  refused, with the page names in the message. Still a block, as Chris chose
  in D40.
- **Nets:** `Page1Name`-style attributes still count, and a `CurrentPage`
  past the pages found counts as more pages. The second would have caught
  this file even with the wrong guess.
- **Fixtures:** Chris's two-page and three-page files are in the test
  fixtures, so the real layout is what the tests run against.
- **Possible later:** send only the current page. The files show which page
  that is and LightBurn's picture shows the same page, so the two pictures
  would agree. Not built: Chris asked for a block.
Lesson kept: a guard built on an unseen file format is not a guard until a
real file has gone through it. The same holds for the queue finder (D45) and
the made-up-queue step (D42), which have not met the real print server.
Also learned from these files: a device with its origin at back left saves
`MirrorY="True"` and `MirrorX="False"`.

### D48. LightBurn speeds are real speeds (Chris)
Replaces D7. LightBurn has no percent unit for speed, only per second or per
minute, and its file always stores millimetres per second. So the layer's
speed is now read as what LightBurn says it is, and turned into the laser's
percent: `percent = mm/s / 1067 x 100`.
- **Where 1067 comes from:** the old driver's `SPEED_MAX = 1067` in
  `GL358_MER.ini`. Chris asked for it to be checked first. The original
  Mercury's manual agrees twice: "The maximum engraving speed of LaserPro
  Mercury is 1066 mm/sec (42 inch/sec)" and, in the specification, "Speed
  Control: Adjustable from 0.1% to 100% of 42 inch/sec". 42 x 25.4 = 1066.8.
  The Mercury II and III documents say the same.
- **What it fixes:** under D7, a LightBurn set to mm/min stored 50 as 0.83 and
  we sent 0.8% without a word. Now the display unit does not matter.
- **Limits:** a speed above 1067 mm/s is sent as 100% with a note. A speed
  below half the smallest step (0.1% = 1.07 mm/s) is sent as 0.1% with a
  note. Steps are 0.1%, about 1.07 mm/s or 64 mm/min. Since 2026-12-22 a layer
  that ends up more than 10% off gets a warning: dad's Test_3mm asked for
  1.7 mm/s and went out as 0.2%, about 2.1 mm/s.
- **Shown:** the pen list has both numbers, mm/s as in LightBurn and the
  percent the laser's own panel shows.
- **Not changed:** `pattern.json` pens and the test pattern still take
  percent. They are the old driver's numbers and have no LightBurn behind
  them.
- **Honest limits:** nobody has measured the head. The manual describes 100%
  as the speed the motion system travels when cutting or engraving straight,
  so curves and short cut lines run slower than the number.
  Whether percent is linear in between is the driver's own assumption (its
  run-up formula), not something seen. LightBurn's time estimates know
  nothing about this laser.
- **Cost:** GCC's material tables and the old driver's settings are in
  percent. Multiply by 10.67 for mm/s, or by 640 for mm/min. Files saved
  under D7 need their speeds retyped: 100 used to mean full speed and is now
  9.4%.
- **What the on-site tests of 2026-12-08 mean under this:** every job cut
  that day was in percent. The test patterns still are. The one LightBurn
  format job, `TextTest`, was read under D7: its fill at "50" ran at 50% and
  its outline at "10" at 10%. The same file today would run at 4.7% and 0.9%.
  To repeat that result from LightBurn, type about 530 mm/s for the fill and
  about 107 mm/s for the outline. On that wood, engraving at 25% speed and
  below (about 270 mm/s) with power 40 or more burned too much to be useful,
  and LightBurn's own default of 100 mm/s is 9.4%: slow, and hot.

### D49. Speeds shown in LightBurn's own units (Chris)
D48 made speeds real but showed them in mm/s. LightBurn can show speeds in
mm/s, mm/min, in/s or in/min, and Chris asked for Laser Send to follow it.
- **Source:** `GET /api/units`, `"units"`, a fixed list of those four names.
  LightBurn's spec calls it "strictly the speed unit and always accurate"
  (fixed in 2.2.00 RC4; earlier builds said mm/s for in/s).
- **Cost:** `/api/units` needs the `state` capability, so pairing now asks for
  `project` and `state`. Both are read-only; `state` also covers position,
  jog settings and events, which we do not use. A pairing's capabilities can't
  be widened, so existing pairings keep working as they are, and a new pairing
  shows one dialog listing both.
- **Fallback for an older pairing:** `/api/units` answers it with 401. Then
  the `speed` label in `/api/project`'s `units` is used, but only when it is
  one of the four names. The spec gives that label no fixed list (its distance
  label is translated), so anything else means mm/s.
- **Only the display changes.** The job comes from the file's mm/s whatever
  the unit. The report, the notes, and the window's speed column use the unit;
  the window shows the file again if the unit changes, and remembers the last
  unit for files opened without following. `mercury convert` stays in mm/s;
  `mercury lightburn` prints the unit.
- **Distances too (added after the first version):** the same answer carries
  `distance_units` (`mm` or `in`), so sizes in the report, the notes and the
  machine-size warning follow it. The fallback is `/api/project`'s
  `units.distance`, taken when it reads mm, in, inch or inches (seen as `in` on
  Chris's PC). The two parts are independent: a part LightBurn does not name
  stays mm/s or mm. The test pattern stays in mm, like its settings.
- **`mercury lightburn` prints LightBurn's raw answers** to `/api/project`,
  `/api/units`, `/api/status` and `/api/layers`, so the values we do not read
  yet (`workpiece_size`, `workpiece_offset`, `machine_view`, `supports_z`,
  `shape_count`, the layer list) can be judged on a real LightBurn before any
  of them is used.
- **Not seen yet:** any of this against a real LightBurn. See testing.md.

### D50. LightBurn's line interval sets the job DPI; PPI and frequency are flagged (Chris)
Chris asked for the DPI to come from LightBurn instead of always being the
`pattern.json` default, and for anything the Mercury cannot do to be flagged.
- **Where it comes from:** each Fill and Offset Fill layer that will be
  engraved has a line interval (`interval`, mm). Its DPI is 25.4 / interval.
  A file leaves the interval out when it is LightBurn's default, 0.1 mm
  (254 DPI). LightBurn stores no DPI of its own for these layers.
- **One DPI per job.** The job has one scale (`SC`) and every coordinate is a
  pixel at it, so layers cannot each have their own. When Fill layers
  disagree, the finest wins and a warning names the layers that get finer
  lines than they asked for (slower, may burn darker).
- **What the Mercury has:** the old driver's 1000, 600, 500, 300, 250, 200.
  A layer within 2% of one counts as that one, with only a line in the report.
  That covers LightBurn's default 254 (run at 250) and intervals rounded from
  a typed DPI (500 DPI is stored as 0.0508 mm). Anything further off is a
  warning, and the nearest resolution (by ratio) is used.
- **Nothing to engrave:** a cut-only file uses `dpi` from the settings. Line
  layers carry an interval in older files, but LightBurn ignores it on cuts.
- **PPI and frequency:** a sent layer with `enablePPI` or `overrideFrequency`
  switched on gets a warning. Every job is sent with `PIAuto;` because what an
  explicit PPI does to the raster header is unknown (job-format.md, "Still
  open" 6). The values with their switch off are ignored silently, as
  LightBurn does.
Cost and risk: a LightBurn file left on defaults now engraves at 250 DPI, not
500. **No DPI other than 500 has run on the laser** (testing.md). The run-up,
X offset and raster padding formulas for other DPIs come from driver code.
Element names and defaults are from public sample files and LightBurn's
posted settings struct, not from a file Chris saved with these set: a real
file with a non-default interval, PPI on and an Offset Fill layer should be
checked.

### D51. The origin corner comes from the file, not a setting (Chris)
Dad's first job came out wrong: with his LightBurn device's origin at the front
left, the job went toward the front edge of the table instead of where
LightBurn showed it. Cause: placement used the `lightBurnOrigin` setting
(`topLeft`, D41) for every file. The file's own `MirrorX` / `MirrorY` flags only
fed a warning, which did not stop the send. A front-left file was read as if
measured from the back, so the drawing was turned top to bottom on the table.
It stayed inside 0 to 458 mm, so the table-edge check did not catch it.
New evidence made the flags trustworthy for the left-hand corners: a LightBurn
device export (`bareDevice.lbzip`, not in the repo: front left, 597 x 410 mm,
"No Machine") has neither flag set, and Chris's back-left files have `MirrorY`
alone.
Now `LightBurnConverter.OriginOf` reads the corner from the file and the drawing
is placed from it. The setting is gone; an old `pattern.json` that still has it
loads fine (unknown keys are ignored). `MirrorX` is taken to mean a right-hand
corner by the same pattern. No such file has been seen, so those files are
followed but carry a warning to check the picture.
Still from the settings: the workspace size, used to measure from the front or
right edge. Since D52 that is the bed size from the Settings page, which must
match his LightBurn device (D37 checks it). The corner is his choice.
Not verified on the laser: whether a front-left file now lands where LightBurn
shows it. The numbers match the reasoning in lightburn-file-format.md,
"Coordinates".

### D52. The bed size is on the Settings page, in inches (Chris)
The laser can be set up with beds of different sizes, so the size is dad's to
change, not a constant. He sets it on the Settings page in inches, because the
machine is marked in inches and he works in them. It is saved per person in
`LocalState` (`BedWidthInches`, `BedDepthInches`) and becomes
`workspaceWidthMm` / `workspaceHeightMm`, so everything stays in millimetres
inside. Typed as on a tape measure: 24, 24.5 or 24 1/2 (`BedSize`).
What the bed now decides, where the fixed 635 x 458 mm table did before:
- the LightBurn size check (D37): LightBurn's device must match the bed;
- measuring a front- or right-origin file from the bed's front or right edge;
- the table-edge check in `JobBuilder`, whose message now names the bed (in
  LightBurn's units, D49);
- the picture of the job, which is drawn on the bed.
The head's travel (`MercuryMachine.TableXmm` / `TableYmm`, from the old
driver's ini) stays the limit: a bed bigger than that is refused on the page
and held to it in `JobBuilder`. Parking the head after a job still uses the
travel, not the bed.
Assumed, not checked: every bed starts at the laser's home corner (back left),
so a smaller bed only brings the right and front edges in. If a bed sits
somewhere else, this needs an offset as well.
Fixed on the way: the LightBurn size check in the window used the settings
file alone, without what the Settings page saved.

### D53. LightBurn's origin is front left after all (dad, Chris agrees)
On site on 2026-12-08 dad asked for the origin at the lower left, the way
LightBurn and most drawing programs show it, and Chris agreed. This reverses
the corner chosen in D41. `lightBurnOrigin` now defaults to `bottomLeft` in the
code and in `pattern.json`, and the LightBurn device has to be set to front
left to match (setup.md).
- **What changes for a drawing:** LightBurn's y is measured up from the front
  edge. The laser counts from its home corner at the back, so y is turned over
  across the depth of the table (410 mm, see D56). x is unchanged.
- **The warning of D41 stays, the other way round.** A file with no mirror
  flags was saved for front left and now agrees with the default. A file saved
  while the device was at back left carries `MirrorY` and gets the note, until
  it is opened and saved again with the new device.
- **Saved settings are not affected.** The Settings page stores only the
  address, queue name and send method, so the origin comes from `pattern.json`
  or the built-in default. A copy of `pattern.json` that still says `topLeft`
  has to be changed by hand.
- **The test pattern is not affected.** `originXmm` / `originYmm` are still
  measured from the laser's home corner. To put it near the front left, set
  `originYmm` to the table's depth minus the gap minus the pattern's height (335 for the
  default 55 mm pattern, 20 mm up from the front edge).
Cost: the table depth now matters for where a drawing lands. If the depth in the settings is not
the real reach, everything shifts toward or away from the front by the
difference. Nothing has been cut yet to show it.

### D54. The table is 597 x 406 mm, as measured (Chris, dad)
On site on 2026-12-08 dad held a ruler to the bed: about 23.5 x 16 inches.
The code had 635 x 458 mm (25 x 18 inches) from the old driver's INI. Chris
asked for the measured size as the default, in whole millimetres because it
was read by eye: 597 x 406.
- **One number, used everywhere:** `MercuryMachine.TableXmm` / `TableYmm`.
  The LightBurn workspace default, the "off the table" refusal, the test
  pattern's fit check and the job picture all follow it. `pattern.json` says
  the same.
- **The LightBurn device must be set to the same size** (597 x 406 mm, or
  23.5 x 16 inches). The machine check accepts either within a millimetre and
  flags the old 635 x 458.
- **With a front-left origin (D53) the depth decides where things land.**
  A drawing sits 52 mm nearer the back than it did with 458. An error in the
  measured depth moves every drawing toward or away from the front by the
  same amount.
- **Drawings that used the outer 38 mm on the right or 52 mm at the front are
  now refused** as off the table.
Not settled: the driver's 635 x 458 may be how far the head can travel, with
the bed smaller than that. The second test pattern sent that day
(`LowerLeftTest`) was placed 383 to 438 mm from the back, which is past a
406 mm bed. It was started and then stopped before it finished, because the
chiller and the exhaust fan were not connected, so nothing was burned that
could be measured. Chris's impression was that it was heading off the bed or
onto its front edge, which is what those numbers say. One real
cut at a known LightBurn position, measured from the front and left edges,
settles both numbers.

### D55. The origin corner is read from the file, and shown (Chris)
D53 made front left the default of a `lightBurnOrigin` setting. Chris then
asked whether LightBurn says what its origin is, so Laser Send could follow
it. The API does not. The file does: LightBurn writes `MirrorX` and `MirrorY`
from the device's origin on every save. Chris chose to follow the file and
have no override, because a setting in two places would confuse dad, and
asked for the window to make the corner plain.
- **No setting.** `lightBurnOrigin` is gone from the code and from
  `pattern.json`. `LightBurnConverter.OriginOf` maps the flags to a corner
  (table in lightburn-file-format.md). An old settings file that still has
  the line loads, and the line is ignored.
- **The mismatch warning of D41 and D53 is gone.** There is nothing left to
  disagree with. The job follows the file, which is what LightBurn's screen
  shows.
- **Shown in two places.** The picture of the job has a purple dot on the
  corner, arrows for the way x and y grow, and "LightBurn's 0, 0: front left"
  beside it. The details say "LightBurn's 0, 0 is the front left corner of the
  table. That is how this file was saved." The command line's report says
  "origin front left (from the file)".
- **Right-hand corners are a guess.** Front right and back right have never
  been seen in a file. They are followed, by the pattern of the other two,
  and the job gets a note that goes in the amber strip.
- **"No Machine" files** have neither flag and so read as front left. They
  already get a note that their place on the table may be wrong.
Cost: there is no way to tell Laser Send to read a file differently from how
it was saved. The remedy is in LightBurn: set the device's origin, check the
drawing, save. A change to the device's origin is not seen until the file is
saved again.
Not verified: the window's drawing of the mark has only been compiled, and
nothing has been cut from a LightBurn file yet.

### D56. The table depth is 410 mm, from two cuts (Chris)
D54 took 406 mm from a ruler held by eye. The test pattern was then aimed
20 mm up from the front edge of a 406 mm bed (`originYmm` 331) and run twice
on 2026-12-08: on cardboard out of focus, and on wood in focus. Both times its
bottom cut line was about 24 mm from the front edge (just under an inch). So
the front edge is about 410 mm from the laser's zero. Chris agreed to 410.
- `MercuryMachine.TableYmm` and `pattern.json` say 410. The LightBurn device
  has to be 597 x 410 mm to match (the machine check flags 597 x 406).
- A LightBurn drawing now lands 4 mm nearer the front than under D54.
- **Left to right is unchanged.** The left cut line was 27 mm from the left
  edge on cardboard and 32 mm on wood, against 30 aimed for. The two
  straddle it, so the laser's zero is taken to be at the bed's left edge
  until something better is measured. The width, 597 mm, is still the ruler.
- **Positions are from home.** The gantry was moved to the front-left corner
  for autofocus before the wood run and the job landed in the same place
  front to back. Inferred from these two runs, not from the manual.
What this does not show: where the back edge of the bed is. If the laser's
zero is not at the back edge, the bed is not 410 mm deep, but the number is
still right for placing work from the front, which is what a front-left
origin needs.

### D57. Sending tries again, but never once the job has started (Chris)
On 2026-12-08 the print server, which is on wireless, did not answer for about
a minute and then came back. A send failed in that minute. The same day the
window on Windows showed the system's own text for a timeout ("A connection
attempt failed because the connected party did not properly respond..."),
because the address was still the default. Chris asked for retries and good
logging.
- **Tries.** Four, waiting 3, 6 and 12 seconds between them (`RetryPlan`).
  Each try waits up to 8 seconds for an answer, so the worst case is under a
  minute. The status line says which try is next.
- **Only while nothing has gone out.** The print server passes bytes to the
  laser as they arrive. So a failure after the job's own bytes have started
  is never repeated automatically: the message says part of the job may have
  arrived and to look at the laser's panel. A failure before that (no
  answer, connection dropped while naming the queue or sending the control
  file) is safe to repeat.
- **Not tried again:** a refusal. A wrong queue name, or a machine that
  answers and says no, will say no again.
- **Messages are ours.** The system's wording is never shown. It goes to the
  logs as the technical detail.
- **Logging.** `activity.log`, beside `sends.jsonl`, has a line for every
  send, try and connection check, with that detail. `sends.jsonl` gained the
  number of tries, the seconds taken and the detail.
- **The 20 second limit is per piece, not per job** (added 2026-12-22, Chris).
  On 2026-12-19 eight of dad's sends, 0.8 to 1.6 MB, broke partway, nearly all
  about 20 seconds in. The print server was taking about 27 KB/s (508 KB in
  18.6 s) and the limit covered the whole job. Now the job goes out in 16 KB
  pieces (`JobBytes`), and only 20 seconds with nothing taken ends the send.
  Windows' send buffer is held at 64 KB, because by default it takes in a whole
  large job at once and the wait lands on the next write. A failure's detail in
  the logs says how many bytes had been handed over, up to about 64 KB of which
  may not have left the PC. Cost: a slow job takes longer to give an answer, 48
  seconds for 1.3 MB at that speed. Tested only against the stand-in server.
- **The window shows how far a send has got** (added 2026-12-22, Chris), as a bar
  and a percentage under and beside "Sending...". It counts bytes the print server
  has room for, so it can run up to 64 KB ahead, and it stops at 99% until the
  print server confirms. It is about sending only, not about the laser's work.
Cost: a wrong address now takes most of a minute to fail instead of 8 seconds.
The status line says what is happening meanwhile, and Check connection still
answers in one try.
Seen on the real print server: on 2026-12-16 a job went out on the third try.
Not seen there: every kind of failure. The stand-in in the
tests hangs up at each step of the conversation; a real wireless dropout may
look different (a stall instead of a hang-up), which the 20 second read
limit turns into the same failure.

### D58. A LightBurn device ships in the repo (Chris)
Without a device, LightBurn saves files as "No Machine" and Laser Send warns
about each one. Chris asked how hard a real Mercury device would be. He made
one in LightBurn 2.2.02 (Create Manually, type None, 597 x 410 mm, origin
front left), exported it from the Devices window, and it is in the repo as
`lightburn/Mercury.lbzip`. Dad drags it into LightBurn once.
- **What the file is:** LightBurn calls it a User Bundle. It is a zip with
  `LightBurnSoftware.json` (a manifest: one "import-device" entry with the
  device's name and an `icon` of `protocol:No Machine`) and a `.lbdev` file
  (the device as JSON: `DisplayName`, `Width`, `Height`, `MirrorX`, `MirrorY`,
  `Type`, and window layout settings).
- **Kept in step by a test:** `DeviceBundleTests` reads the file and compares
  its size with `MercuryMachine` and its mirror flags with front left. Change
  the table and the test fails until the device is exported again.
- **A logo needs LightBurn's blessing.** A banner image, a custom device icon
  and a menu of links come with a Vendor Bundle (`.lbvendor`). LightBurn's
  documentation says exporting one needs a licence with a Vendor flag, from
  their support. The manifest's `icon` field suggests where an image would be
  named, but the form a custom one takes is not documented and not tried.
  If it is ever done, use Laser Send's own icon (`assets/`), not GCC's
  Mercury logo.
- **Seen in the file, not acted on:** `RestAppApiEnabled` is false and
  `RestAppApiPort` is 0 in this device. That looks like the switch for the
  local API that Follow LightBurn uses. If Follow LightBurn does not connect
  on a PC set up from this bundle, look there first.
Not verified: nobody has imported this file into another LightBurn yet.

### D59. Choose the page to send (Chris)
Chris is starting layered work: one LightBurn file with a page per piece. D40
and D47 refused any file with more than one page. Now one page is sent, and
the person can choose which.
- **Which page by default:** the page LightBurn was showing when the file was
  saved (`CurrentPage`). It is the page LightBurn's own picture shows, and
  usually the one just worked on. D47 named this as the likely next step.
- **Window:** a Page list in the bar, shown only for a file with more than one
  page. Picking a page reads the file again for that page alone. The choice
  holds while the file is saved again from the same page in LightBurn. If it
  is saved from another page, or the chosen page is deleted, the list goes
  back to LightBurn's page: a save from another tab says that tab is the one
  being worked on. A page with nothing to send is refused by name and the
  list stays, so another page can be picked.
- **Command line:** `convert FILE --page N`, counting from 1 as LightBurn's
  tabs do. Without it, the saved page. A page the file lacks is an error that
  lists the pages.
- **What the person sees:** the report's "Read as" line says "page 2 of 3,
  "Back" only". It is not a warning, so it does not light the amber strip.
  The send log keeps the report, and the activity log names the page.
  LightBurn's picture is hidden when another page is chosen, because it only
  shows the saved page.
- **Reading one page:** every page is still walked, because a copy on one page
  names point lists spelled out on another (every path on page 2 of Chris's
  two-page file does). Only the chosen page's shapes are kept, and only its
  skipped items are noted.
- **Still refused:** pages stored in a way no real file has shown
  (`Page1Name`, a `CurrentPage` past the pages found, a page group with no
  `Page0Name` or not at the top level). Which shapes are on which page is not
  known there, so choosing a page would be a guess.
- **Not built:** sending several pages as one job, or one after another.
  LightBurn's API (2.2.02) does not say which tab is showing now, only the file
  does at its last save.
Chris confirmed both defaults on 2026-12-17: LightBurn's page unless one is
picked, and a save from another page in LightBurn wins over a pick. In his
words, the aim is to infer what we can from LightBurn, so Laser Send stays
mostly a Send button with settings.
Not verified: the window's Page list has not been seen running, and no page
other than the first has been sent to the laser.

### D60. Engraving can go from the front of the table to the back (Chris and dad)
The laser's air blows from the front to the back. Our jobs, like the old
driver's, engrave from the back edge forward, so the smoke from each row blows
back over rows already done and stains them. Dad's instinct was to run fills
with the airflow; Chris added that a set of filled boxes should go front to
back as a whole too. This is the usual advice for a laser with its exhaust at
the back (Trotec calls it bottom-up engraving).
- **Setting:** `engraveOrder` in `pattern.json`, `backToFront` (default) or
  `frontToBack`. `mercury make` and `mercury convert` take `--front-to-back`
  to build the other way without touching the file. Not on the Settings page:
  once it is proven, it becomes the default and dad never sees it.
- **Inside a fill:** `JobWriter` sends the rows bottom up, stepping `PR0,-1;`.
  Rows still start from the end nearer the head.
- **Across fills:** `JobBuilder` cuts each pen's picture at its blank rows and
  engraves the pieces front edge first, whatever their layer, then in pen
  order where front edges line up. A grid of boxes on different layers goes
  front row first, left to right. Each piece gets all its passes before the
  next. The test pattern sorts its squares the same way.
- **What it guarantees:** nothing is burned in front of finished work in the
  same columns (`JobAssert.SmokeNeverCrossesFinishedWork`). Two boxes side by
  side are done one after the other, not row by row across both: the smoke
  from the second goes behind it, not over the first, and it saves a pen change
  on every row. Shapes of different layers that overlap front to back (lettering
  of one layer inside a box of another) are not interleaved row by row; the one
  whose piece reaches further forward goes first.
- **Same job otherwise:** the same pixels, the same cuts, the same report.
  With the default the bytes are unchanged (`CapturedJobTests`).
Not verified: the laser has never been sent a backward Y step inside raster
mode. It may take it, refuse the job, or show backlash as rows out of line.
Cut `mercury make` both ways on scrap and compare before changing the default.

### D61. Cuts inside an outline go before it, as LightBurn does (Chris)
Chris pointed out that in many designs the cut-out has to run last, and that
LightBurn sees to this in its cut planner. Our jobs cut layer by layer and each
layer's paths as drawn, so an outline drawn before the holes in it was cut
first: the piece can shift or drop before the holes are cut. Chris's two ideas
were to sort the heaviest power and speed last, or to warn when it is not last.
We went with where shapes sit instead of power, because that is what LightBurn
does and power guesses wrong (a deep score line would be pushed after the
cut-out it belongs inside).
- **What LightBurn does:** its Optimization Settings sort first by the Order by
  choices (default: layer, then priority), and then apply "Cut inner shapes
  first" inside each of those sets. So layer order wins over inner-first. The
  file saves the settings in `UIPrefs` (lightburn-file-format.md). Source:
  LightBurn's Optimization Settings docs; how its forum users describe layer
  order winning agrees.
- **What we do:** `LbrnReader` reads `Optimize_InnerToOuter` and
  `Optimize_ByLayer`, and the converter picks a `CutOrder`:
  `InnerFirstInEachLayer` (LightBurn's default), `InnerFirst` (Order by Layer
  off: across layers), or `AsListed` (inner shapes first off). XPS printouts
  get `InnerFirstInEachLayer`. Paths equally deep keep their order: layer, then
  as drawn. Each run of one pen's paths still gets that pen's passes.
- **Inside or not (`CutNesting`):** only a closed path (ends where it started)
  can surround anything. A path is inside one when its box fits inside the
  outline's box and is smaller, and more than half its points are inside the
  outline (even-odd). Counting a majority lets a tab touching the outline count
  as inside. Shapes that cross, and identical shapes, are inside neither. Open
  score lines inside an outline count as inside (inferred: not checked against
  LightBurn's Preview).
- **The warning (Chris's second idea, by shape):** after ordering, any outline
  cut before something inside it gives one note per pair of layers, telling dad
  to drag the inner layer above the outer one in Cuts / Layers, or to turn on
  Cut inner shapes first. With LightBurn's default this is the case where layer
  order keeps a cut-out ahead of another layer's lines inside it. LightBurn
  would do the same there, so we warn rather than reorder.
- **Not done:** LightBurn's travel reduction, direction, start points, group
  and shape-priority ordering.
Checked: the three sample LightBurn files have nothing nested and come out byte
for byte as before. Not run on the laser.

### D62. An Experiments window, with numbers Chris can change from a file (Chris)
Most of what the laser does with our jobs is still unknown: per-pen power on
lines, the line-only start, air, other DPIs, passes, where the table ends, and
a set of driver commands read from its code but never sent. Each answer needs a
job on the real laser and dad watching, with Chris on the phone. Design:
`docs/superpowers/specs/2026-12-17-experiments-design.md`.
- **Approach A: experiments in code, in their own window.** An
  Experiments... button after Settings opens one window with a dropdown of 25
  experiments in five groups (Everyday, Measuring the machine, Fill settings,
  Only when Chris asks, Stamps). Each has numbered steps: what material, how to
  set up, Send, what to look for. Some steps send nothing. The experiment and
  step numbers are big and always on screen. Rejected: LightBurn files plus
  text (cannot express air, line-only starts, row order, 3D, relative start),
  and experiments wholly in JSON (each new kind still needs code).
- **Numbers from a file, not a build.** Each experiment declares named numbers
  with defaults. `experiments.json`, beside `pattern.json`, overrides them, so
  Chris can rerun an experiment with other numbers without dad installing a
  build. Comments and trailing commas are allowed. Bad content never stops the
  window: one plain message at the top, and the experiment it touches keeps its
  defaults. New kinds of experiment still need a build.
- **Dad picks no numbers,** with one exception Chris asked for: the stamp test
  (25) has its text, font, shoulder angle, depth and a mirror tick, each from a
  short list with a default.
- **Speed at most 90%, power at most 100** (Chris: an older machine, not a
  production shop). Both are in `experiments.json` under `limits`. Override
  values above a limit are refused like any bad value. The real gate is
  `JobLimitCheck`, which reads the finished job's bytes, so defaults and
  overrides are both covered, and fails closed: a speed or power it cannot
  read, a pen with no setting, or unusable limits each refuse the step.
- **Dad's text rules.** Step titles, material, setup, what to look for and
  what to do if something goes wrong never say pen, DPI, raster, vector, mask,
  RS, PPI, run-up or HP-GL (`DadText`, checked over the whole catalog by a
  test). They say "fill" and "line" or "outline"; "cut" only where pieces
  really come out (9, 10). No step depends on hearing: dad does not hear well,
  so every "did it happen?" has something to see, feel or measure. Our terms go
  in a small "For Chris" line, which also shows the numbers in use and marks
  the ones changed in `experiments.json`.
- **One send path.** `JobSendRunner` is shared with the main window: the
  settings check, retries, the send log and the diary. The Experiments window
  asks only the repeat-send question, from its own memory and the send log.
  Experiment 21 tells dad not to press Start (`StartAfterSending`).
- **Ordinary jobs do not change.** New job-format forms sit behind
  `JobOptions` and a few `JobWriter` calls only experiments make; defaults are
  byte for byte the old output (`CapturedJobTests`). Each form is in
  job-format.md section 12 with its marker. A form becomes a real feature only
  after an experiment shows it works, as a separate change.
- **`mercury experiment <n> [<step>]`** writes the `.prn` files of an
  experiment and never sends. `mercury experiment list` prints the catalog and
  the numbers in use.
Cost: a lot of code that ordinary jobs never use, and a
window dad must learn. The catalog is fixed per build.
Not verified: the window has been compiled, never seen running, and nothing
from it has been sent to the laser. What must come from Chris first is in
testing.md, "Experiments".

### D63. Merging is releasing, and Laser Send updates itself (Chris)
Until now a new copy meant running a script on the Mac, putting a zip on Google
Drive, and dad swapping a 52 MB exe on his desktop. Chris wanted a version on
every build and updates that need nothing from dad.
- **Version:** GitVersion works it out from git (`GitVersion.yml`). Each merge to
  `main` adds one to the last number. `+semver: minor` or `+semver: major` in a
  commit or merge message takes a bigger step. `=semver: none` in a commit inside
  the pull request keeps the number, and then nothing is released (`+semver: none`
  does not work, and neither does putting it only in the merge message). A build on
  someone's own machine says `0.0.0-dev`. The version is in the window's title, at
  the start of every session in `activity.log`, and in `mercury --version`.
- **Merging to `main` releases** (`.github/workflows/release.yml`), unless the merge
  only touched docs or sample files. It runs the same gate as a pull request, packs,
  tags the commit `vX.Y.Z`, and publishes on this repo's Releases page. So a merge
  reaches dad: what he should not have yet should not be merged yet.
- **Velopack** does the installing and updating, and is the one NuGet package in
  `src/`, in LaserSend only. It installs for one Windows user without an
  administrator, and an update carries only what changed (151 KB in a trial, against
  54 MB for everything). Rejected: ClickOnce (made for Visual Studio, awkward in CI)
  and an updater of our own (locked files and half-done updates, on a PC Chris cannot
  easily reach).
- **When it updates:** Laser Send looks once, when it opens, downloads quietly, and
  installs after the window has closed. It asks nothing. It does not install while
  another copy of Laser Send or `mercury` is running, because Velopack closes those,
  maybe in the middle of a send. For the same reason the window cannot be closed while
  a job is being sent, and a Laser Send opened while an install is still going on says
  so and steps aside (`InstallMarker`). A failed check is a line in `activity.log` and
  nothing else.
- **Check for updates** is a button on the Settings page (Chris), for a window that
  has been open for days and for help over the phone: it tells "newest" apart from
  "could not look", which the quiet check does not. It downloads like the quiet check
  and still installs on close. Rejected: on the main window (dad never needs it for
  his work), and a "restart now" (a second way to update, and a way to cut off a send).
- **Two things that must never change** (`ReleaseInfo`, pinned by a test). The package
  ID is `MercuryLaserSend`: Velopack deletes `%LocalAppData%\<package ID>` when it is
  uninstalled, and `%LocalAppData%\LaserSend` is where the settings and the send
  history are. And the address of this repo: installed copies look only there and
  without a token, so renaming it, moving it or making it private again stops every
  installed copy from updating, without a word.
- **Secrets:** the repo has to be public for this, so every pull request is scanned
  with Gitleaks (`.gitleaks.toml`). The two made-up values in the LightBurn tests are
  allowed by value, not by file. The whole history was scanned on 2026-12-18 and had
  nothing else.
- **A bad release:** merge a fix or a revert. It goes out as the next version; nothing
  goes backwards by itself.
The first release, 0.1.0, went out by itself on 2026-12-18. Not verified: nothing has
been installed and no update has arrived. See testing.md.

### D64. The send and follow rules live in the library (Chris)

2026-12-18, from a review of the whole code base. The rules for what may be sent, and when,
were in the window, where no test could reach them, and the command line had its own
shorter version.

- **The rules moved** to `Workflow` (`SendGate`, `SendApprover`, `FollowPlan`) and
  `Sending/SendRunner`. The window shows things and passes clicks on.
- **The drawing is checked again after the question.** The question before a send can stay
  open for minutes. If the drawing was saved again, or a second LightBurn window was
  opened, nothing is sent and the window says to look and click Send again. While the
  question is open, following LightBurn changes nothing on screen.
- **Command line sends are in the send log too** (this adds to D46). So the window asks
  before repeating a job that was sent with `mercury send`.
- **The test pattern goes through `JobBuilder`** like every drawing. The bytes are the same.
  The bed size from the Settings page now counts for it, and near the right edge the head
  parks at the table's edge instead of the pattern being refused.
- **An unknown `sendMethod` is refused when the settings file is read**, not when sending,
  so it also stops a conversion. Rejected: falling back to LPR, which would hide the typo.
Not verified: the window has been compiled with this, not run.

### D65. LightBurn pictures are engraved as dots, or as depth in Grayscale (dad, Chris)
Dad wants to engrave pictures (handoff-bitmap-engraving.md). The dithered Image
Modes need nothing new from the laser: a dithered picture is a 1-bit raster,
which is what Fill layers already send. So they come first, and Grayscale (gray
as depth, the old driver's 3D mode) was added on 2026-12-18, after dad's captures
showed what the old driver sends (job-format.md, section 6).
- **Reading:** `<CutSetting_Img>` is read as a layer like `<CutSetting>`, plus
  `ditherMode`, `dpi` and `minPower`. `Bitmap` shapes are read with their PNG,
  size, transform and adjustments. The PNG decoder is our own (no packages,
  and System.Drawing is Windows-only while the console runs on the Mac).
- **Placing:** a picture is centred on its transform like LightBurn's
  rectangles (inferred), with its first stored row at the low-Y edge (seen in
  DEgg.lbrn2 against LightBurn's thumbnail). It goes through the same
  millimetre-to-page transform as every shape. Files saved for a corner other
  than front left get a warning when they have pictures, until one is seen.
- **Resampling:** each job pixel is mapped back into the picture. When the
  picture is finer than the job (DEgg: about 500 pixels per inch, job at 250
  DPI), up to 4 x 4 samples are averaged, so detail turns into the right gray
  instead of being picked at random. Coarser pictures are blended between pixels.
- **Dots:** by the layer's Image Mode, on the job's pixels, as LightBurn does:
  Threshold, Ordered (8 x 8 Bayer), Dither (taken as Floyd-Steinberg), Jarvis,
  Stucki, Atkinson. Error diffusion runs back and forth along the rows. Nothing
  outside the picture is ever burned. The dots go into the pen's engraving
  bitmap with its fills, at the layer's Max Power.
- **Resolution:** an Image layer's `dpi` joins the Fill layers' intervals in
  D50's one-DPI-per-job choice. LightBurn's default, 254, runs at 250.
- **Grayscale:** black burns at the layer's Max Power, white at Min Power, evenly
  in between, over the laser's 200 levels. With Min Power 0 this is exactly the
  old driver's formula. The laser takes one raster mode per job, so in a job with
  a Grayscale picture the Fill layers and dots go out in 3D mode too, at their
  pen's full power. Each such job carried a note that it was untried, until
  2026-12-20: grayscale has been engraved, so Chris had it removed.
- **Runs of 128:** the captures show the driver never packs more than 128 copies
  in one pair. We allowed 255, and now split at 128 in every job.
- **Skipped with a note:** any Image Mode not in the list above (Newsprint, Halftone, Sketch, ...), and
  pictures on a layer that is not an Image layer. A layer that does not say its
  mode is engraved with Jarvis and a note, because LightBurn leaves its default
  out of the file and which mode that is has not been seen.
- **Adjustments:** Gamma, Brightness and Contrast use the usual formulas, with a
  note that LightBurn's are not published. Enhance is not done, with a note.
- **The window's picture of the job** shows a picture as the area it covers, in
  the layer's color, not its dots. `tools/render_job.py job.prn out.png 1` shows
  the dots.
On the laser: 3D mode ran on 2026-12-19 (experiment 23), and dad has engraved several
Grayscale pictures. No dots picture is on record. How deep a level burns is still open (experiment 26). Checked on a desk:
DEgg.lbrn2 in all six dot modes and in Grayscale, and two LightBurn 0.9.24 sample files decode with
`bad 0` and look right, and the right way up against LightBurn's thumbnail.

### D66. After the first runs: retire 20, version 2 of 19, and a labeled grid (Chris)
From the experiments run on 2026-12-19 (testing.md, "Results").
- **Retired numbers are never used again.** 20 is gone from the window and the code, with
  the 17th-pen option. So is 23: 3D mode works, and 26 asks what a level is worth. The number stays taken, so old logs and job names keep their meaning.
- **An experiment whose jobs change after it has been released gets a version**, shown in the
  window, the send log and the job name (`E19V2S1`). 19 version 2 sends all 16
  settings in both steps and starts each from a restart.
- **Jobs whose settings are not in full sets of 16 are refused** in `JobSender`, the one
  place every send passes, so an old `.prn` is caught too. The cost of a miss is
  every later job coming out wrong until the laser is switched off.
- **A layer at power 0 that sends work gets a warning** that the laser may still burn. It is
  not skipped or refused: whether power 0 is off is not known. 3 version 2 tests it, with a
  dark line in the same setting just before the power 0 line.
- **28 engraves one built-in picture as Grayscale and as dots.** The picture is made by
  arithmetic, so a job is the same on every PC.
- **No questions after a step** (Chris). Asking for the material, a restart and the result
  in the Experiments window was built and taken out again before release.
- **26 compares 3D levels with ordinary fills** on the same wood.
- **27 is a 9 x 9 grid of speed against power**, 10 to 90 percent. The filled version uses
  3D mode: 9 speeds are 9 pens and the powers are levels, so it does not need settings
  changed partway. Its pens are at power 100, where a level means the same power whichever way 26
  comes out. The outline version sends all 16 settings again five times and
  waits for 19 version 2. The fastest row is at the front and burns first, the slowest at the
  back and last, because the air runs from front to back and soot from the strong squares
  would spoil the clean ones (Chris). 26 burns its second row behind the first for the same reason. The labels are written last (Chris). In the outline
  version they are line strokes, since a job cannot engrave after line work. They use a small font of our own, so a job is the same on
  every PC. The speed cap of 90 stays; 100 is a change to `experiments.json`.

### D67. Power 0 is refused, and settings are sent once per job (Chris)
From the experiments run on 2026-12-21 (testing.md, "Results, 2026-12-21"). Replaces D66 where they differ.
- **A LightBurn layer at power 0 stops the job**, with a message that says to switch off Output or
  give the layer a power. It was a warning. Skipping the layer was the other choice, but then the
  drawing on screen and the job would differ, and dad may have meant to give it a power.
- **`JobSender` refuses any job that works at power 0** (`ZeroPowerCheck`), so an old `.prn` is caught
  too. Unused settings in the header stay at 0: nothing selects them.
- **3 and 24 are retired.** Both needed power 0 to be off. Showing where work will land could be
  tried again by moving the head with the beam off, the way it already travels between cuts.
- **27 is version 2.** Its outlines are six jobs of up to 16 settings on one piece, not one job
  with new settings partway. The price is pressing Start six times. The filled job is the same bytes
  as before but for its name. Six jobs hold 95 squares, so a 10 x 10 grid is for the fills only.
- **No job changes settings partway**, except experiment 19, which is kept as the test of it, and 29 (D73).
- **Work is moved in LightBurn, not in Laser Send** (Chris). Dad asked to drag the job picture. The
  saved file would then no longer match what was burned.

### D68. A simulated laser, apart from what dad gets (Chris)
A window with the laser's panel and table that takes jobs over LPR, so Laser Send can be
used from end to end with no laser. docs/simulator.md has the details.
- **Its own library and app** (`MercuryLaser.Sim`, `LaserSim`), not part of `MercuryLaser`. The
  release does not publish them, so dad's program does not change. The cost is one exception
  to "all the logic is in one library".
- **It reads jobs with its own reader**, written from job-format.md and sharing nothing with
  `JobWriter`, so a writer mistake shows as a wrong picture. Tests hold it against `JobDecoder`.
- **It listens on 127.0.0.1 only** and never connects to anything.
- **Its queue has a made-up name** (`PS-12345-P1`), the one Chris tests with, not dad's. Laser
  Send remembers the address and the queue, so both go back before a real send.
- **What nobody is sure of is a switch** in the window with its evidence, on the side we
  think likely. A run that depends on one says so in the log.
- **It knows the results of 2026-12-21** (power 0 burns, new settings partway reach waiting work,
  3D levels; testing.md, "Results, 2026-12-21").
- **Its panel is the real one** (2026-12-23, from dad's photos). What only a simulator has sits
  apart from it, so nobody takes it for a key on the laser.
- **It says which lines cut through** a known material, 3 mm Baltic birch first. Only what was tested counts
  as known; the rest is amber. More materials and passes come as they are tested (Chris).
- **Times and darkness are estimates.** Nobody has timed the head, and the darkness scale only
  fits a few remarks about wood. It is not for choosing settings.

### D69. LightBurn's Kerf Offset moves the cut (Chris)
The `kerf` on a Line layer was ignored without a word. Now each closed outline is
moved by it before the drawing becomes pixels, so the job picture and the
table-edge check show the moved line.
- **The line moves by the whole value.** LightBurn's documentation gives the direction
  (positive is outward) but not whether the number is the full beam width or half.
  Posts on its forum say the line moves by the number typed, so half the beam width
  is what a person enters.
- **Holes move the other way**, as LightBurn documents. How many outlines of the same
  layer are around a shape decides (`CutNesting`): one is a hole, two is a part again.
- **Each outline is moved by itself.** Parts that touch after the move stay separate cuts.
- **Corners stay sharp**, up to four times the offset. LightBurn's own corner style is
  not documented.
- **Kerf is never dropped without a note.** Open shapes have no outside, and stay on the
  drawn line. An outline that crosses itself is cut around its outside edge. A
  shape smaller than the kerf is skipped. Fill and Image layers do not use it. A kerf
  under one pixel (0.05 mm at 500 DPI, 0.1 mm at 250) is flagged, because cuts land on whole pixels.
- **Clipper2 does the polygon math** (Chris said yes to the package). Thin necks and small
  letters fold over themselves when moved, and our own code would be easy to get wrong.
Not verified: no file with kerf from Chris's LightBurn has been read, and none has been cut.

### D70. Firmware 2.28 stands in for 1.42 until the wood says otherwise
Chris asked on 2026-12-23 for what the laser's firmware does to be written down (docs/firmware/) and for the simulator to follow it.
- **2.28 is the only firmware we could read.** Dad's laser runs 1.42. Everything is marked with where it comes from.
- **The order of trust:** what was seen on the laser, then GCC's manuals, then 2.28. So power 0 still burns in the simulator and the power
  ramp is off, though 2.28 has both the other way.
- **The simulator's panel does what the manual says.** SPEED and POWER on a stopped laser change the panel's own setups, not the waiting
  job, as we had guessed before. During a pause they change the pen at work.
- **What we send has not changed.** quirks.md lists three changes 2.28 suggests. They wait for Chris.
- **GCC's code stays out of the repo.**
Cost: where 1.42 differs from 2.28 and nobody has looked, the simulator is wrong with more confidence than before.

### D71. Curves are cut in longer pieces
Every curve used to go out in 0.15 mm pieces, rounded to pixels. By firmware 2.28 the laser looks one piece ahead, so it crawls through
pieces that short, and at 250 DPI the rounding makes zigzags sharp enough to stop it. Curves then burn darker than straight lines.
- **Points that matter less than 0.03 mm are dropped** before rounding (`PathSimplifier.Straighten`). Cut lines only: fills keep every point.
- In the simulator a 50 mm circle at speed 10 goes from 3.4 times the burn of a long straight line to 1.4 at 500 DPI, and from 5.4 to 1.4 at 250.
  At speed 3 and slower only 250 DPI changes.
- **Not arc commands.** 2.28 turns those into the same short lines, and nobody has tried them on 1.42.
Not verified: nothing cut this way has run on the laser. If it works, curves burn lighter than before, and settings tuned on curves may need more power.

### D72. A Material test window like LightBurn's (Chris)
LightBurn's own Material Test Generator only drives a laser it is connected to, so it cannot be
used here. A **Material test...** button opens one laid out the same way: rows and columns with
Count, Param, Min, Max and size, center position, title, presets, and text and border.
- **Every square is an ordinary setting**, through `JobBuilder`, at the speed and power a
  LightBurn layer with those numbers would get. So the numbers on the wood can be typed into LightBurn.
- **More than 16 settings means several parts** on the same piece, each with its own Send and
  Start. LightBurn's 10 x 10 with text is 7. New settings partway are not safe (D67). The
  window opens on a test of 15 squares and text, which is one job.
- **Filled squares use 3D mode when that means fewer jobs** (Chris), as experiment 27 step 1 did: one
  setting for each speed, and the power of each square as its level. So 100 filled squares are one job. 3D
  levels may burn lighter than ordinary fills (experiment 26 is open), so the window says when it is used and has a
  tick box to do without. A test that fits in 16 settings stays ordinary. It does nothing for lines.
- **The gentlest row is at the front and burns first**, as in experiment 27 (D66), and nothing is
  written behind the slowest row. Text is thin lines, after the squares. The border is last.
- **Filled squares default to 250 DPI**, what LightBurn's 0.1 mm line interval gives. At the 500 DPI of
  `pattern.json` they would burn darker than dad's drawings.
- **Different from LightBurn:** no Frame (the laser burns at power 0, D67). Pause and Stop are on the
  laser. The material, text and border settings are on the page, not in windows of their own. Params
  are speed, power and passes only. No preset import or export. The space between squares can be set.
- **Fills under 3% speed (32 mm/s) get a warning.** Firmware 2.28 engraves no slower than that, so
  such rows would come out the same. Not timed on dad's laser, which has 1.42.
- **The test is dragged about on the table picture** (Chris), until part 1 has been sent. D67 rules
  that out for LightBurn drawings because the saved file would not match; a test has no file.
- **The limits in `experiments.json` count here too**: speed 90, power 100 unless changed there.
- **Presets are in `material-tests.json`**, not `state.json`, so damage to one cannot lose the other.
Not verified: nothing from it has run on the laser. That parts line up on one piece is the same
open question as experiment 27, steps 2 to 7.

### D73. Experiment 29 finds how far ahead the laser reads (Chris)
An outline test bigger than 16 settings needs new settings partway, and those reach lines the laser
has read but not drawn (D67). Laser-off moves in between should let those lines finish first.
Experiment 29 asks how many it takes.
- **Each row is a number and two boxes** (Chris): a faint box, that many moves, new settings, a dark box.
  Boxes alike mean too few. Very different means enough.
- **200, 150, 100, 80, 60, 40, 20 and 0.** Firmware 2.28 holds up to 72 moves, and the squares caught on
  2026-12-21 come to about 60. The bigger ones are there because dad's laser runs 1.42.
- **0 must fail.** If it passes, the test did not catch the read-ahead and the other rows prove nothing.
- **Each row has its own setting, changed once**, so a row cannot spoil another. That limits it to 15 rows.
- **The numbers are burned first**, so the laser's queue is full before the first row.
D67 stands until it has run: nothing else changes settings partway.

### D74. Experiment results have a page of their own, in one layout
Chris asked for a structured way to show results. They were written up by visit in testing.md, so what we knew about one experiment was in several places.
- **`experiment-results.md`**: one line per experiment with its state, then the same parts for each one that
  has run: question, answer, what is open, a table of runs, and measurements.
- **Lost results show too.** "Sent, no result" and "No run on record" are different states.
- **A test checks the page against the catalog**, so a new experiment, version or retirement cannot be left off it.
- **Written by hand, not asked for in the window.** D66 took the questions out, and that stands.
Rejected: results as JSON with a page made from it. The runs are mostly sentences, and it is one more thing to build.

### D75. Experiments use about half the material (Chris)
Chris asked for smaller experiments: 5 mm where a box was 10 mm, and so on for all of them.
- **Boxes, gaps and shapes are about half as big.** Fills lose nothing: the run-up is outside the shape.
- **The work starts 10 mm in from the left and the front** (was 30 and 20), and the piece dad is asked for has
  15 mm to spare (was 25). For small jobs that strip was most of the wood. The Material test window
  uses the same corner for a new test.
- **27 step 8 keeps boxes 20 mm wide**, and makes them 10 mm deep. Lines speed up at only 0.1 g
  (firmware/motion.md): on 10 mm sides, speeds 90 and 10 would run at nearly the same real speed.
- **1 and 27 outline 5 mm squares**, which top out near speed 7.5 by the same table (10 mm: 10.5). The faster outline rows
  already did not reach their speed; now they fall a little shorter.
- **28 keeps its line widths** (2 to 0.2 mm). Only the picture around them shrank.
- **5 still needs all four corners and the 500 mm line.** Its circle and square are 50 mm, so a
  ruler error counts double there.
- **Versions went up only for experiments that had run or been sent**: 1, 4, 9, 14, 25, 26 and 28 to 2, 19 and 27 to 3.
Not verified: no small one has run on the laser.

### D76. An experiment can be dragged about on the table (dad)
Dad asked to move an experiment's shapes as one group, to where the material is.
- **Drag them on the table picture** in the Experiments window, as in the Material test (D72). Every step of the
  experiment moves by the same amount. A button moves them back to the front left. Picking another
  experiment, or closing the window, starts at the front left again.
- **Not between steps that share a piece** (11, 21, 26, 27 steps 2 to 7, 28). They can be moved on the
  first of those steps, until it is sent. Going back to it allows it again.
- **5 and 18 cannot be moved**: 5 measures the whole table, 18 starts at the head.
- **The edge of the table stops the move.** 17 also keeps its 15 mm in front, for rows that might run the wrong way.
- **"You need" then says where the shapes start**, measured from the left and front edges, and a line says to ignore "front left".
- D67 rules out moving LightBurn drawings because the saved file would not match. An experiment has no file.
Not verified: no dragged experiment has run on the laser.
