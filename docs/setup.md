# Setup and day-to-day process

How the 64-bit PC is meant to be set up, and what dad does each time. Parts of
this are a plan, not yet done on his machine.

## The pieces

```
64-bit Windows PC                               network                    laser
┌──────────────────────────────┐          ┌──────────────────┐      ┌──────────────┐
│ LightBurn  ── save .lbrn2 ──┐│          │ TRENDnet TEW-P1PG│      │ Mercury-1    │
│                             ▼│   LPR    │ print server     │ LPT  │ parallel port│
│ LaserSend ── read, convert ──┼─────────>│ 192.168.1.43     ├─────>│              │
└──────────────────────────────┘          └──────────────────┘      └──────────────┘
                                                                     press Start
```

Nothing is installed as a printer. No driver. The old 32-bit PC / VM is not part
of this and stays off the internet.

## One-time setup on the PC

1. **LaserSend.** Download `MercuryLaserSend-win-Setup.exe` from the newest release at
   https://github.com/erendrake/lightburn-mercury-printer/releases and run it. It
   needs no administrator and nothing else installed, and puts a shortcut on the
   desktop. Windows may say "Windows protected your PC", because the program is not
   signed: click More info, then Run anyway.
   - From then on it keeps itself up to date (D63): it looks for a newer version when
     it opens and installs it after the window is closed.
   - Coming from the older single `LaserSend.exe`: delete that one, so there is only
     one Laser Send. The settings and the send history carry over.
2. **.NET.** Only needed to build from source: the .NET 10 SDK.
3. **Where the laser is: the Settings button in LaserSend.**
   - Queue name: click Find it for me. If that finds nothing, it is the Port
     Name on the print server's System page, or in the old printer's port settings. Until this is set,
     sending is refused.
   - Address: `192.168.1.43` on dad's network today. If the router ever gives the
     print server a new address, sending fails with "Could not reach ...".
     Reserving the address in the router avoids that.
   - Check connection asks the print server whether it knows that queue name.
     Green means yes. It sends no job. See print-server.md for where the queue
     name is found.
   - These are saved for this Windows user on this PC and survive installing a
     newer LaserSend. `pattern.json` holds the defaults and everything else
     (`host`, `lprQueue`, `sendMethod` there are used only until the Settings
     page is saved once). Leave the rest of `pattern.json` alone unless the
     on-site test says otherwise.
4. **LightBurn device.** Drag `lightburn/Mercury.lbzip` from this repo into
   LightBurn's window and click Import. That adds a device called Mercury with
   the right size and origin, and files saved with it no longer say "No
   Machine". (LightBurn 2.0 or newer. The file is a device Chris exported from
   LightBurn 2.2.02 on 2026-12-08; importing it on another PC has not been
   tried yet.)

   To make one by hand instead, or after the table size changes: create a
   device manually (LightBurn will not find the laser, and does not need to),
   then export it from the Devices window and replace the file in the repo.
   A test compares the file with the table size in the code.
   - work area the size of the bed: 597 mm wide, 410 mm high for the whole
     table, or whatever smaller bed is set on Laser Send's Settings page (in
     inches)
   - origin at any corner. Laser Send has no setting for this. It reads the
     corner from each saved file and shows it: a purple dot with X and Y
     arrows on the picture of the table, and a line in the details
     ("LightBurn's 0, 0 is the front left corner of the table"). Dad's device
     is front left. The left-hand corners have been seen in real files; a file
     saved for a right-hand corner is followed but gets a warning to check the
     picture. A drawing made while the origin was somewhere else gets flipped
     by LightBurn; flip it back there and save it again
   - any G-code type will do. LightBurn never talks to the laser. Its Start,
     Frame, and Send buttons are not used.

   LaserSend checks the size while Follow LightBurn is ticked and shows a red
   strip if it is not the bed size from the Settings page (597 x 410 mm, the
   whole table, until one is set). `mercury lightburn` prints the same check.
   Neither can see the device's origin corner; that comes from the saved file
   instead, so save after changing it.
5. **Follow LightBurn (optional, needs LightBurn 2.2 or newer).** With LightBurn
   open, tick "Follow LightBurn" in LaserSend. LightBurn shows a dialog asking
   to allow "Laser Send": click Allow within 30 seconds. This happens once per
   person per computer. After that LaserSend loads whatever file LightBurn has
   open, reloads it on every save, and shows a yellow note while LightBurn has
   changes that are not saved.
6. **LightBurn template.** A starter file with four layers already set, so dad
   only picks a color:

   | Color | Mode | Purpose | Power | Speed in mm/s (starting guess, replace after the test) | Laser's percent |
   |---|---|---|---|---|---|
   | Red | Line | cut through | 100 | 21 | 2 |
   | Black | Fill | engrave | 40 | 1067 | 100 |
   | Blue | Line | light score | 20 | 160 | 15 |
   | Green | Fill | text | 30 | 1067 | 100 |

   Speed is a real speed: 1067 mm/s is the laser's 100%, so a percent from the
   old driver or GCC's material tables times 10.67 is the mm/s to type. Any of
   LightBurn's speed units works: in mm/min the numbers are 60 times larger
   (100% is 64,020). While Follow LightBurn is ticked, Laser Send shows speeds
   in the same units LightBurn does. Not yet checked: that LightBurn's
   Speed box accepts numbers this large for a G-code device. Power is Max
   Power. The starting numbers are placeholders for thin plywood or MDF; the
   test pattern is how real ones get chosen.

## What dad does each time

1. Draw in LightBurn. Put each thing on the layer for what it should do.
2. Save.
3. In LaserSend: with Follow LightBurn ticked, the file is already there and
   updates on every save. Otherwise open the file, or drag it onto the window.
4. Read the list. It shows each layer, its power and speed, what it will do, the
   overall size, and where the top-left corner will be on the table.
5. Click **Send to laser**.
6. At the laser: load material, focus, press **Start**.

To stop a job: the laser's own panel. The PC cannot stop it.

## Finding settings for a new material

1. In Laser Send, click **Material test...**.
2. Pick **Quick cut test** or **Quick engrave test** from the list at the top.
3. Put a scrap of the material on the table. In the lower picture, drag the test to
   where the scrap is. **Move to the front left corner** puts it where it is easy to
   reach. The text under the picture says exactly where it will burn.
4. Click **Send to laser**, then press **Start** on the laser. Stay with it.
5. Find the square you like. Its speed is at the left and its power at the front.
   Type those numbers into the layer in LightBurn.

A bigger test comes in parts. Send one part, press Start, wait until it stops,
then send the next. Do not move the material until the last part is done.

## When Chris asks you to run an experiment

Chris will be on the phone and tell you which one.

1. In Laser Send, click **Experiments...** (next to Material test).
2. Pick the experiment Chris names from the list at the top. Its number and the
   step you are on are always shown in big letters: read them out to Chris.
3. Read the step. It says what material you need, how to set it up, and what
   to look for. The picture on the right shows where on the table the work
   will go: put the material there.
4. Click the Send button (**Send step N to laser**), then press **Start** on
   the laser, unless the step says not to. Some steps send nothing: they ask you to look, measure, or change
   something on the laser's panel.
5. Watch, and tell Chris what you see. Then click **Next >**.
6. When you are finished, click **Close experiments** at the top right. You
   are back in Laser Send.

If anything looks wrong while the laser runs, press Stop on the laser and tell
Chris. Nothing is sent until you click Send.

### For Chris: changing an experiment's numbers

Every number an experiment uses has a default in the code. To change one
without a new build, put `experiments.json` beside `pattern.json` (beside
`LaserSend.exe`, over remote access to the 64-bit PC; rule 2). The window reads
it when it opens, so dad closes and opens the Experiments window again.
Comments and trailing commas are allowed. Example, from the design:

    { "limits": { "maxPower": 100, "maxSpeed": 90 },
      "9": { "speeds": [2, 1.5, 1, 0.8], "power": 100 } }

- `limits` caps power and speed for every experiment: 100 and 90 by default
  (D62). Every job is checked against them before it is sent, defaults
  included.
- Each other key is an experiment number. `mercury experiment list` prints
  every number's name, meaning and current value, and marks the changed ones.
- A mistake (an unknown name, a value out of range, a DPI the laser lacks,
  speed 0, too many values) shows as one plain message at the top of the
  window, and that experiment keeps its defaults. Invalid JSON means every
  experiment uses its defaults. Numbers that pass but make a job too big for
  the table or for 16 settings give a plain message on that step instead, and
  Send stays off.
- `mercury experiment <n> [<step>]` writes the jobs as `E<n>S<m>.prn` (`E19V2S1.prn` for a version 2) with the
  same file, for `tools/render_job.py`. It never sends.

## Rules of thumb for drawings

- Stay inside the 597 x 410 mm workspace. Anything outside is refused.
- At most 16 layers switched on per file.
- Line layers cut. Fill layers engrave. Everything engraved is done before
  anything is cut.
- Shapes on a Fill layer must be closed. A shape inside another makes a hole.
- Pictures go on an Image layer. In LightBurn, pick the layer's Image Mode:
  Stucki or Jarvis for dots, or Grayscale to burn darker parts deeper (Max Power
  for black, Min Power for white). Neither has been tried on the laser yet. Set the Image layer's DPI to one the laser
  has: 200, 250, 300, 500, 600 or 1000.
- If the list says text was skipped, select the text in LightBurn and use
  Edit > Convert to Path, save, and try again.
- Turn a layer's Output switch off in LightBurn to leave it out of the job.

## Messages dad may see

| Message | Meaning |
|---|---|
| "This file can't be sent: ..." | Something in the drawing has to change. The text says what. |
| "The drawing spans ... which is off the ... bed." | Move or shrink it in LightBurn, or check the bed size on the Settings page. |
| "The drawing uses N different settings. The laser can hold 16 in one job." | Too many layers. Turn some off or split the job. |
| Amber "No answer from the print server at ... yet. Trying again in 6 seconds (try 3 of 4)." | Nothing to do. The print server is slow to answer or has dropped off the network for a moment. Laser Send tries four times over about a minute. |
| "Not sent: Could not reach ... Nothing answered at that address. ... Tried 4 times over ... seconds." | Print server off, PC off the network, or address changed. Settings > Check connection tells which. |
| "Not sent: ... Something answered at that address, but it does not take jobs there." | The address belongs to some other machine, or the send method is wrong. Fix it under Settings. This is not tried again. |
| "Not sent: The connection to the print server broke while the job was going to the laser. Part of it may have arrived. ..." | Look at the laser's panel. If the job is listed, delete it there. Then send again. Laser Send never repeats this one by itself, so the laser cannot end up with one and a half jobs. |
| "Not sent: The print server refused the job ..." | Queue name wrong. Fix it under Settings. |
| "Not sent: The print server's queue name has not been set yet. ..." | Type the queue name under Settings. |
| "Sent at 3:42 PM. Press Start on the laser." | Done. |
| "Wait until the job has gone to the laser, then close this window." | The window was being closed in the middle of sending. Wait for the line that says it was sent. |
| Green "A newer Laser Send (...) is ready. It will be installed when you close this window." | Nothing to do. Close the window when finished, as always. |
| Settings, beside Check for updates: "You have the newest version." or "Laser Send ... is ready. It will be installed when you close Laser Send." | Nothing to do. |
| Settings, beside Check for updates: "Could not get updates. Is this PC on the internet?" | Check that a web page opens, then click it again. The cause is in `activity.log`. |
| "Laser Send is installing a newer version of itself. Open it again in a minute." | It was opened again right after closing. Wait a minute and open it. |
| "LightBurn has unsaved changes to ... Save there to include them." | What would be sent is the last saved version. Save in LightBurn first. |
| "LightBurn is not answering. ..." | LightBurn is closed, or older than 2.2. |
| "The drawing in LightBurn has not been saved yet. ..." | Save it in LightBurn. |
| "LightBurn has "..." open, but its folder is not known here. ..." | Open that file once with the Open button. |
| "LightBurn no longer recognises this program. ..." | Tick Follow LightBurn again and click Allow in LightBurn. |
| Red note: "2 LightBurn windows are open. ..." and the Send button is gray | Close all but one LightBurn window. Sending comes back by itself. |
| A Page list in the bar | The file has more than one page. Laser Send sends one: the page showing in LightBurn when the file was saved, unless another is picked in the list (D59). |
| "This LightBurn file has pages (...) stored in a way Laser Send has not seen before ..." | Rare. Put the work to be sent in a file with a single page. |
| Amber "Not ready to send. The print server's queue name has not been set yet. Click Settings." | Type the queue name under Settings (print-server.md says where to find it). |
| The purple origin mark is not in the front left corner | The file was saved while the LightBurn device had its origin in another corner (back left, for a while). The job still matches LightBurn's screen. To move the origin: set it in LightBurn's Device Settings, check the drawing is the right way up, save it again. |
| "Layer ... has its power at 0, but the laser may still burn there. ..." | If the layer should not be burned, switch off Output for it in LightBurn and save. |
| "This file was saved with LightBurn's origin at the front right (or back right) corner. ..." | Laser Send has never been checked with a right-hand origin. Compare the picture of the job with LightBurn's screen before sending, or change the device's origin to front left and save again. |
| A question box before sending | It lists what is worth a second thought: unsaved changes in LightBurn, the same job sent a moment ago, or a LightBurn machine that does not match. No is the safe answer. |
| Amber strip above the list | Something in the drawing was skipped or changed. Read it, or the lines marked "Check:" in the details, before sending. |
| Red strip: "LightBurn's machine ... is set to ... It should be 597 x 410 mm ..." | LightBurn's device has the wrong working size, so the work would land in the wrong place. Fix it in LightBurn under Edit > Device Settings, then check the drawing. Send asks before going ahead while this shows. |
| "Note: This file was saved with no machine chosen in LightBurn. ..." | The file was saved before the laser was set up as LightBurn's device. Choose the laser in LightBurn, check where the drawing sits, save again. |

## The parked XPS route (other programs)

Kept for the day a drawing has to come from something other than LightBurn.

1. Make sure Windows has the "Microsoft XPS Document Writer" printer. On Windows
   11 it is an optional feature if missing.
2. Print the drawing to it and save the `.oxps` file.
3. `mercury convert file.oxps` (or open it in LaserSend).

Rules: a shape's color picks the nearest pen in the `pens` list of
`pattern.json`; outlines are cut if that pen has `cut` on; fills are engraved if
it has `engrave` on; white is ignored. Text usually arrives as outlines; if the
report says text was skipped, convert it to curves before printing.
Position: the printed page's top-left is the table's home corner, unless
`moveTopLeftToXmm/Ymm` are set. LightBurn's own printout centers the artwork, so
do not use this route for LightBurn files.

## When dad calls

Settings > Sent jobs... opens `%LocalAppData%\LaserSend\sent`. `sends.jsonl` has a
line for every send (time, file, where it went, whether it went). The `jobs`
folder has the last 100 jobs exactly as sent (`.prn`) and what the window showed
for each (`.txt`). `python tools/render_job.py <file>.prn out.png` draws one.

`activity.log` in the same folder is the diary: a line with the time for every
send, every try inside it, every Check connection, and for each failure the
system's own error text after a `|`. The window shows dad plain words; this is
where the technical cause is. Ask for this file first. Each line of
`sends.jsonl` also says how many tries a send took and how long.

Which version he has is in the window's title. If it is not the newest one on the
Releases page: close every Laser Send window, open it, wait for the green line that
says a newer one is ready, and close it again. `activity.log` says what went wrong if
that line never comes.

## Not done yet

- Install on dad's PC from a release.
- The LightBurn device profile, exported and kept in the repo, and the template file.
- A one-page process sheet to keep by the laser.
- Retiring the 32-bit setup, after a trial period.
