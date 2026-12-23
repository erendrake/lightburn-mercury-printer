# The simulated laser

A window that stands in for the print server and the laser. Laser Send sends to it
over the network code it always uses; the job waits on the panel, and Start runs it on the
picture of the table. Written 2026-12-22 (D68).

**It is not evidence.** It does what we believe the laser does. A job that looks right here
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
| The panel, bottom left | The laser's own keys, lights and screen, where dad's photo of 2026-12-23 has them. Pale keys do nothing yet: nobody has written down what the real ones do |
| SPEED, POWER | The up and down arrows change the value, ENTER keeps it, ESC drops it. How the real keys work is a guess |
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
| The screen while a job runs, or while a value is changed | Ours | Open. Nobody has photographed it |
| A job's name cut off at 10 letters | Yes | Likely. `Test_3mm-2` filled the line |
| 3 mm Baltic birch cuts through at power 100, speed 3 or slower, one pass | Yes | Seen on the laser: experiment 9, reported 2026-12-23 |
| Lines up to power 90 at speed 10 only mark it | Yes | Seen on the laser: experiment 27 version 2, 2026-12-22, same wood and focus as experiment 9 |
| How dark a line is at speeds 10 to 90 | Lighter when faster | **Wrong.** On the wood the faster rows were a little darker. Left as it is until we know why (testing.md) |
| Lines between those two, and passes adding up | Amber, never a cut | Open. Experiment 9 with faster speeds |
| Power over speed is what decides a cut | Yes | Assumed. Weaker and slower loses more heat |
| Changing SPEED or POWER on the panel replaces every pen's | Switch, on | Open |
| ... and stays for later jobs | Switch, off | Open |
| The screen shows the first pen a job uses | Switch, on | Open |
| PAUSE and RESUME hold and carry on; NEXT FILE goes round | Yes | Assumed |
| Job format, positions, row directions, order of work | As in job-format.md | Checked against the four captured jobs |
| A job waits for Start | Yes | Seen on the laser |
| Settings sent again partway apply from the next cut | Yes | Seen on the laser |
| ... and to the last 10 shapes sent before them, but never the job's first | Switch, on | Likely. Fits experiments 19 and 27 version 1, 2026-12-21. The count of 10 is from one photo |
| Settings fill 16 places in a ring that carries on into the next job, until a restart | Switch, on | Likely |
| Power 0 burns | Yes | Seen on the laser, 2026-12-21 |
| ... with the power that place had before | Switch, on | Likely |
| A 3D shade is a share of the pen's power | Switch, off | Likely not: 2026-12-21, experiments 26 and 27 |
| The head goes home before a job | Switch, on | Open. Experiment 18 |
| Speed 100% is 1067 mm/s, acceleration 3 g | Yes | From the old driver. Never timed |
| Travel speed, slowing at corners | Full speed; stops at turns over 30 degrees | Our choice |
| How dark a burn is | Power over speed, adding up | A guess, for comparing marks in one job |
| Air (`RS`) | Shows what the job asks for | Open. Experiment 7 |
| Shape commands | Not drawn, noted | Open. Experiment 22 |
| A job over 16 MB | Runs, noted | Open. Experiment 24 was to ask, but was retired without running |
| Jobs kept after they run; the newest one selected | Yes | Open. Experiment 21 |
| Stop ends the job; it cannot carry on | Yes | Open |
| What the 16 places hold at power on | Power 0 | Open |
| A wrong queue name | Refused | Never tried on the real box |
| Rows from front to back | Runs | Never run on the laser |
| Engraving that jumps sideways partway (experiment 28, once) | Not simulated | Cause not known |

The runs behind these are in testing.md, "Results".

## When we learn something

1. **A switch is settled:** change its default in `LaserBeliefs` and its text in `Belief.All`,
   or take the switch out and keep the behavior.
2. **A new doubt:** add a property to `LaserBeliefs` and an entry to `Belief.All`. The window
   makes the tick box by itself.
3. **The head is timed:** `MotionPlanner` has the acceleration and corner rule,
   `MercuryMachine.TopSpeedMmPerSecond` the top speed.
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
      Laser/       VirtualLaser: memory, buttons, head. SettingPlaces, LaserBeliefs, PanelDisplay
      Burning/     BurnMap: how burned each spot is. SheetMaterial: what cuts through
    src/LaserSim/  the window: BedView, PanelView, LogView, SimForm

`VirtualLaser` only moves when `Advance(seconds)` is called, so tests need no waiting.
