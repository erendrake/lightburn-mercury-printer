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

1. **.NET.** To build: the .NET 10 SDK. To only run a published copy: nothing,
   if published self-contained (`dotnet publish -c Release -r win-x64
   --self-contained`), otherwise the .NET 10 Desktop Runtime.
2. **LaserSend.** Build or publish `LaserSend`, put a shortcut on the desktop.
   `pattern.json` must sit beside `LaserSend.exe` (the build copies it there).
3. **`pattern.json`.**
   - `lprQueue`: the print server's queue name. Find it on the print server's
     status page or in the old printer's port settings. Until this is set,
     sending is refused.
   - `host`: `192.168.1.43` on dad's network today. If the router ever gives the
     print server a new address, sending fails with "Could not reach ...".
     Reserving the address in the router avoids that.
   - Leave the rest alone unless the on-site test says otherwise.
4. **LightBurn device.** Create a device manually (LightBurn will not find the
   laser, and does not need to):
   - work area 635 mm wide, 458 mm high
   - origin at the bottom left (LightBurn's usual default; if the first job comes
     out flipped, change `lightBurnOrigin` in `pattern.json`, not LightBurn)
   - any G-code type will do. LightBurn never talks to the laser. Its Start,
     Frame, and Send buttons are not used.
5. **LightBurn template.** A starter file with four layers already set, so dad
   only picks a color:

   | Color | Mode | Purpose | Power / speed (starting guess, replace after the test) |
   |---|---|---|---|
   | Red | Line | cut through | 100 / 2 |
   | Black | Fill | engrave | 40 / 100 |
   | Blue | Line | light score | 20 / 15 |
   | Green | Fill | text | 30 / 100 |

   Speed is the number typed in LightBurn's Speed box, read as a percent. Power
   is Max Power. The starting numbers are placeholders for thin plywood or MDF;
   the test pattern is how real ones get chosen.

## What dad does each time

1. Draw in LightBurn. Put each thing on the layer for what it should do.
2. Save.
3. In LaserSend: open the file (or drag it onto the window).
4. Read the list. It shows each layer, its power and speed, what it will do, the
   overall size, and where the top-left corner will be on the table.
5. Click **Send to laser**.
6. At the laser: load material, focus, press **Start**.

To stop a job: the laser's own panel. The PC cannot stop it.

## Rules of thumb for drawings

- Stay inside the 635 x 458 mm workspace. Anything outside is refused.
- At most 16 layers switched on per file.
- Line layers cut. Fill layers engrave. Everything engraved is done before
  anything is cut.
- Shapes on a Fill layer must be closed. A shape inside another makes a hole.
- Pictures (photos, bitmaps) are skipped.
- If the list says text was skipped, select the text in LightBurn and use
  Edit > Convert to Path, save, and try again.
- Turn a layer's Output switch off in LightBurn to leave it out of the job.

## Messages dad may see

| Message | Meaning |
|---|---|
| "This file can't be sent: ..." | Something in the drawing has to change. The text says what. |
| "The drawing spans ... which is off the 635 x 458 mm table." | Move or shrink it in LightBurn. |
| "The drawing uses N different settings. The laser can hold 16 in one job." | Too many layers. Turn some off or split the job. |
| "Not sent: Could not reach ..." | Print server off, PC off the network, or address changed. |
| "Not sent: The print server refused the job ..." | Queue name wrong in `pattern.json`. |
| "Sent at 3:42 PM. Press Start on the laser." | Done. |

## The parked XPS route (other programs)

Kept for the day a drawing has to come from something other than LightBurn.

1. Make sure Windows has the "Microsoft XPS Document Writer" printer. On Windows
   11 it is an optional feature if missing.
2. Print the drawing to it and save the `.oxps` file.
3. `MercuryTest convert file.oxps` (or open it in LaserSend).

Rules: a shape's color picks the nearest pen in the `pens` list of
`pattern.json`; outlines are cut if that pen has `cut` on; fills are engraved if
it has `engrave` on; white is ignored. Text usually arrives as outlines; if the
report says text was skipped, convert it to curves before printing.
Position: the printed page's top-left is the table's home corner, unless
`moveTopLeftToXmm/Ymm` are set. LightBurn's own printout centers the artwork, so
do not use this route for LightBurn files.

## Not done yet

- Publish and install on dad's PC.
- The LightBurn device profile and template file.
- A one-page process sheet to keep by the laser.
- Retiring the 32-bit setup, after a trial period.
