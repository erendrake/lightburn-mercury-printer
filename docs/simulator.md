# The simulated laser

A window that stands in for the print server and the laser. Laser Send sends to it
over the network code it always uses; the job waits on the panel, and Start runs it on the
picture of the table. Written 2026-12-22 (D68).

**It is not evidence.** It does what we believe the laser does: what was seen on it, then what GCC's
manuals say, then what firmware 2.28 does ([firmware/](firmware/README.md)). Dad's runs 1.42. A job that looks right here
has been checked against our notes, not against the laser.

## Using it

    dotnet run --project src/LaserSim

1. In Laser Send, open Settings. Write down the address and queue name that are there. Set the address to
   `127.0.0.1`, the queue name to `PS-12345-P1` and Send using to LPR. Check connection
   should come out green.
2. Send a job. It appears on the simulator's panel.
3. Press START/STOP on the simulator's panel.

**When done, put the real address and queue name back.** Laser Send remembers them, and only they
tell the simulator and the real laser apart.

`LaserSim [--port N] [--queue NAME] [job.prn ...]` changes the port or queue, or puts jobs
straight in memory. "Open a job..." does the same as the last. If port 515 is taken, the log
says so; another port also needs `lprPort` in `pattern.json`.

| Control | What it does |
|---|---|
| The panel, bottom left | The laser's own keys, lights and screen, where dad's photo of 2026-12-23 has them. What each key does is in [firmware/panel.md](firmware/panel.md) |
| Changing speed or power partway | PAUSE, SPEED or POWER, the arrows, ENTER, RESUME. On a stopped laser those keys only change the panel's own setups, which our jobs do not use |
| DEL FILE | Asks first. Press it again to delete |
| Material | What is on the table. It decides which lines count as cut through |
| Show what cuts through | Dark: cuts through. Amber: no test says. Brown: only marks the wood |
| Laser off | The power switch |
| Time | Real speed, or up to 500 times faster |
| Pause time, Finish now | Freeze the simulator, or jump to the end of the job |
| New material | Clears the burn marks. They stay from job to job until then |
| Color marks by pen | Which pen made each mark, in Laser Send's experiment colors |
| Print server on | Switch it off to see how Laser Send copes with no answer |
| Stuck | Hangs up on every job, as the real box did for three hours on 2026-12-19 |
| Network speed | How fast the print server takes a job: about 70 KB/s on dad's cable, about 20 on the wireless he had before |
| What we are not sure of | The switches below |

The log shows each job's problems in red, and in amber each place where the simulator had
to guess.

## What it knows and what it guesses

| Behavior | Here | How sure |
|---|---|---|
| The panel's keys and lights, the start-up text, the screen for a waiting job | Letter for letter | Photos of dad's panel, 2026-12-23 |
| What the keys do, the FUNCTION menu | As in firmware/panel.md | The manual, and firmware 2.28 for the rest |
| How far one press of an arrow, UP or DOWN moves | 1 mm | Ours. The real ones move while held |
| The other screens | As in firmware 2.28 | Likely. Nobody has photographed them |
| Changing the memory mode clears the memory | Yes | Assumed |
| 3 mm Baltic birch cuts through at power 100, speed 3 or slower, one pass | Yes | Seen on the laser: experiment 9, reported 2026-12-23 |
| Lines up to power 90 at speed 10 only mark it | Yes | Seen on the laser: experiment 27 version 2, 2026-12-22, same wood and focus as experiment 9 |
| Lines between those two, and passes adding up | Amber, never a cut | Open. Experiment 9 with faster speeds |
| Power over speed is what decides a cut | By the settings, not the real speed | Assumed. A short line at a high setting really gets more than this says |
| Small squares alike at speeds 10, 50 and 90 | Yes | Fits the wood, 2026-12-22. That the faster ones were a little **darker** is still not explained |
| Lines darker at corners and ends | Yes | Fits the photo of the same squares |
| The power ramp in lines | Switch, off | Open. 2.28 and the manual have it, the wood says no |
| Job format, positions, row directions, order of work | As in job-format.md | Checked against the four captured jobs |
| A job waits for Start | Yes | Seen on the laser |
| In single file mode it runs as it arrives | Yes | The manual |
| A job without `;PG;` at its end is not listed, and the next is glued to it | Yes | Firmware 2.28 |
| New settings partway reach work still in the queue, about 10 small squares | Switch, on | Likely. Experiments 19 and 27 version 1, and 2.28's queue sizes |
| Settings fill 16 places in a ring that carries on into the next job, until a restart | Switch, on | Likely: seen once, and 2.28 does it. Speeds and powers have a ring each |
| Power 0 burns | Yes | Seen on the laser, 2026-12-21 |
| ... with the power that place had before | Switch, on | Likely. 2.28 does not do this |
| Lines after engraving run at 50% when no pen is selected | Switch, on | Firmware 2.28. Never tried |
| A 3D shade is a share of the pen's power | Switch, off | Likely not: 2026-12-21, and 2.28 |
| The head goes home before a job | Switch, off | Likely not, from 2.28. Experiment 18 |
| Power set during a pause counts double | Switch, off | Open. 2.28 does it |
| A new job is the one Start runs | Switch, on | Seen after each send. 2.28 stays on the older job. Experiment 21 |
| The screen shows the first pen a job uses | Switch, off | Likely not: 2.28 shows pen 1 |
| Speeds, acceleration, corners | firmware/motion.md | Firmware 2.28. Never timed |
| How dark a burn is | Power over the head's real speed, adding up | A guess, for comparing marks in one job |
| Shape commands | Drawn as 2.28 does it; switch | Never tried. Experiment 22 |
| A job too big for memory | Lost, with the real message | The manual and 2.28 |
| Stop ends the job; it cannot carry on | Yes | Firmware 2.28 |
| What the 16 places hold at power on | Power 0 | Firmware 2.28 |
| A wrong queue name | Refused | Never tried on the real box |
| Rows from front to back | Runs | 2.28 has nothing against it. Never run on the laser |
| Engraving that jumps sideways partway (experiment 28, once) | Happens when a byte is missing from a row | Likely. Firmware 2.28 |
| Doors, the tube's temperature, motor faults, keys held while switching on | Not simulated | |

The runs behind these are in [experiment-results.md](experiment-results.md).

## When we learn something

1. **A switch is settled:** change its default in `LaserBeliefs` and its text in `Belief.All`,
   or take the switch out and keep the behavior.
2. **A new doubt:** add a property to `LaserBeliefs` and an entry to `Belief.All`. The window
   makes the tick box by itself.
3. **The head is timed:** `MotionPlanner` has the acceleration and corner rule,
   and `RealSpeed` what each setting stands for.
4. **Marks are compared with wood:** `BurnMap.FillStrength` and `LineStrength`.
5. **More of the panel is seen:** `PanelDisplay` has every word on the screen, `PanelView` every key.
6. **A material is tested:** change or add its entry in `SheetMaterial`, with the settings that cut,
   the settings that only marked, and where that is written down.
7. Update the table above, and add a test that replays what happened on the laser.
   `VirtualLaserTests` has one for the mixed-up settings of 2026-12-19, `SheetMaterialTests` one
   for experiment 9.

## The code

    src/MercuryLaser.Sim/
      Printing/    VirtualPrintServer: the LPR queue, on 127.0.0.1 only
      Jobs/        JobInterpreter: bytes to moves, with notes. JobRun is the result
      Motion/      MotionPlanner gives each MotionStep its place in time
      Laser/       VirtualLaser: memory, keys, head. PanelMenu, PanelDisplay, SettingPlaces, LaserBeliefs
      Burning/     BurnMap: how burned each spot is. SheetMaterial: what cuts through
    src/LaserSim/  the window: BedView, PanelView, LogView, SimForm

`VirtualLaser` only moves when `Advance(seconds)` is called, so tests need no waiting.
