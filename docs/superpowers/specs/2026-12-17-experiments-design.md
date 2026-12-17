# Experiments: a guided way for dad to find out what the laser can do

Date: 2026-12-17. Status: design, not built.

## Why

Most of what the laser does with our jobs is still unknown (see `docs/testing.md`
and `docs/job-format.md` section 11): whether cuts get per-pen power, whether a
cut-only job starts, what the `RS` mask does (probably air assist), whether
1067 mm/s really is 100% speed, what other DPIs look like, how passes behave,
where the bed really ends. Each answer needs a job on the real laser and someone
watching it. Dad is at the laser; Chris is not.

So Laser Send gets an **Experiments** button. Dad picks an experiment, the window
tells him what material to load, how to set up, what to press, and what he should
see. Chris is on the phone with him the whole time and hears what happened.
Nothing is recorded in the app.

Dad does not hear well. No step may depend on hearing something (the air pump,
the head moving, a beep). Every "did it happen?" has a way to see or feel it.

## Goals

- One button next to Settings. One window. A dropdown of experiments.
- Each experiment has one or more **steps**. A step is: what to load, how to set
  up, then Send, then what to look for. Some steps send a job; some are only
  "look and measure" with no job.
- All the numbers (powers, speeds, DPI, passes, air) are chosen in code. Dad never
  picks a setting.
- Experiment and step numbers are big and always on screen, so the phone call can
  say "experiment 3, step 2".
- The job picture (the existing `JobPictureView`) shows where on the table the
  work lands, so he knows where to put the material.
- Sending goes through the same path as the main window: settings check, the
  repeat-send question, retries, the send log and the activity log.

## Non-goals

- Recording results in the app (Chris is on the phone).
- Experiments defined outside the code (JSON, LightBurn files). Approach C can
  come later if adding experiments in the field becomes common.
- PPI values. We do not know how they change the `ESC *U` / `ESC *M` numbers, and
  guessing could send something odd to the laser. Left out until the old driver
  is decoded further.
- Hooking LightBurn's Start button, 2.5D engraving.
- The candidate experiments in the driver findings note (redefining a pen
  partway through a job, a 17th pen, arcs, a zero-power framing run, rows in one
  direction only, a shorter run-up, a 3D gray ramp, rotary). Each needs new
  `JobWriter` commands. A second batch, once this window exists.

## Anti-goals (it fails even if it works, if...)

- Dad has to choose or type a number.
- A step only makes sense if you can hear the machine.
- A step's text uses words like pen, DPI, raster, mask. Those go in a small
  "for Chris" line, not in dad's instructions.
- Anything goes to the laser without dad clicking Send.

## Approaches considered

- **A. Experiments in code, their own window (chosen by Chris).** Each experiment
  is a C# class that builds its jobs. Full control over the job (air mask,
  cut-only, DPI per step), testable with `JobDecoder` like everything else. New
  experiments need a new build.
- B. LightBurn files plus instruction text. Cannot express air, cut-only control,
  or the job details. Rejected: half the list is out of reach.
- C. Experiments described in JSON. New ones without a build, but each new kind
  still needs code and it is another settings format to validate. Deferred.

## Design

### Library: `src/MercuryLaser/Experiments/`

- `Experiment` (record): `Number` (1, 2, ...), `Title` (dad's words, a question:
  "Does each cut line get its own power?"), `ForChris` (one line on what it
  answers, in our terms), `Steps`.
- `ExperimentStep` (record): `Title`, `Material` (one line, e.g. "A piece of
  cardboard at least 6 x 4 inches"), `SetUp` (numbered lines), `WatchFor`
  (numbered lines: what he should see, and how to see what you would normally
  hear), `Build` (a `Func<LaserSettings, LaserJob>?`; null for a step that sends
  nothing).
- `ExperimentCatalog.All`: the list, in order.
- Jobs are built with `JobBuilder.Build` from `PenWork` lists, so the picture,
  report and bed check come for free. Each job's name is `Exp<n>Step<m>`, so it
  is readable on the laser's panel.
- Placement: every experiment's work sits near the front-left corner of the
  table (dad's LightBurn origin, D53), within a stated size, so the setup can
  always say "lay the material in the front-left corner". The builder picks the
  exact offsets; the picture shows them.

### Air: the `RS` mask

From the old driver's code (see `docs/superpowers/notes/2026-12-17-driver-findings-for-experiments.md`):
`RS` is the sum of `2^(pen-1)` over the pens whose "air while engraving"
(`PENnBLOWR`) is on; all 16 on is `RS65535`. Air while cutting (`BLOWV`) is never
sent: there is no command for it.

So air is a per-pen flag, not a raw number: `PenWork` gets `AirWhileEngraving`
(default on), `JobBuilder` turns the pens' flags into the mask, and `JobWriter`
takes the mask (default 65535). Pens a job does not use keep their bit on, so
every existing job, and the captured-job test, stays byte for byte the same.
`docs/job-format.md` changes in the same commit: the meaning moves from
inferred to code; whether the laser obeys it stays open until experiment 2.

### The window: `src/LaserSend/ExperimentsForm.cs`

Opened by an **Experiments...** button placed right after Settings in the top bar.
Modal, same theme as the main window, same 12 pt text.

    +-----------------------------------------------------------------+
    | Experiment: [ 3. Does the air turn on?                      v ] |
    |-----------------------------------------------------------------|
    |  EXPERIMENT 3  -  STEP 2 OF 3          |  [ job on the table ]  |
    |  Air off                               |                        |
    |                                        |                        |
    |  You need: a scrap of plain wood,      |                        |
    |  at least 6 x 4 inches.                |                        |
    |                                        |                        |
    |  Set up                                |                        |
    |   1. Lay the wood in the front-left    |                        |
    |      corner, as in the picture.        |                        |
    |   2. Focus on the wood as usual.       |                        |
    |                                        |                        |
    |  Then click Send, and press Start      |                        |
    |  on the laser.                         |                        |
    |                                        |                        |
    |  What you should see                   |                        |
    |   1. ...                               |                        |
    |  For Chris: RS0, power 40 speed 50     |                        |
    |-----------------------------------------------------------------|
    |  [ < Back ]   [       Send step 2 to laser       ]   [ Next > ] |
    |  status line: Sent at 3:41 PM. Press Start on the laser.        |
    +-----------------------------------------------------------------+

- Steps with no job show "Nothing to send for this step" in place of the Send
  button.
- Send is disabled with the same "Not ready to send ... Click Settings" status as
  the main window when the settings cannot reach the laser.
- Choosing a different experiment goes to its step 1.

### Sharing the send path

The body of `MainForm.SendAsync` from building the target string through logging
becomes a small class in `src/LaserSend` (e.g. `JobSendRunner`) used by both
windows. It takes the settings, the `LaserJob`, a name for the logs ("Experiment
3, step 2") and a status callback. The main window keeps its own checks
(LightBurn windows, unsaved changes, machine setup); the experiments window asks
only the repeat-send question. Both log the same way. While the experiments
window is open, the main window cannot send (it is modal).

### First experiments

Materials are ones already used on 2026-12-08 (cardboard, plain wood, 1/8 inch
plywood). The builder settles exact numbers; these are the intent.

1. **Does each cut line get its own power?** (Answers: per-pen power on cuts,
   and the cut-only start sequence, since the job has no engraving.)
   Cardboard. Step 1: a row of outlined squares, power low to high at one slow
   speed, and nothing engraved. Watch for: lines from faint to cut through, left
   to right. If nothing happens at all after Start, that answers the cut-only
   question; tell Chris and go on to step 2. Step 2: the same squares after a
   small engraved mark, which is the start that has already run on the laser,
   so per-pen cut power is answered even if step 1 did nothing. (Builder's call,
   from the builder check: one visit answers both.)
2. **Does the air turn on?** (Answers: `RS`.) Plain wood. The air comes from an
   outside compressor line, and the old driver has switched it on and off per
   job with the supply unchanged (Chris, 2026-12-17), so the laser opens a valve
   of its own and `RS` is the likely switch. Step 1, nothing sent: make sure the
   compressor is on and up to pressure for both runs, and find something to
   watch: the compressor's pressure gauge (the needle dips when air flows), or
   the compressor starting up to refill, which he can see and feel with a hand
   on its body. Step 2: engraved squares only, with `RS0`. Step 3: the same with
   `RS65535`. Step 4: one job, two engraved squares on pens 1 and 2 with `RS1`:
   air should run during the first square only, which shows the mask works per
   pen (from the driver findings). Engraving only (builder's call): job-format notes say `RS` is most
   likely "air assist (raster)", so engraving is where it would show, and it
   avoids cutting wood with the air off while dad cannot hear trouble. Watch
   for, without hearing: the gauge needle dipping (or the compressor kicking on)
   only during the air-on run; with air the smoke is pushed sideways at the
   nozzle instead of rising; less brown stain around the squares. Compare the
   two pieces side by side afterwards.
3. **How fast is full speed?** (Answers: 1067 mm/s = 100%.) Cardboard. Long
   straight lines back and forth at a low speed and very low power, sized so the
   run takes about a minute at the expected speed. Dad times it with a phone
   stopwatch from when the head first moves to when it stops. The step says the
   expected time, so he can tell Chris "it took 58 seconds, it said about 60".
4. **How fine can it engrave?** (Answers: DPI other than 500.) Plain wood. Three
   steps, one job each at 250, 500 and 1000 DPI: a small filled square and fine
   lines. Watch for: smoother and darker at higher numbers, slower too. Keep the
   three pieces in order.
5. **Does going over it twice burn deeper?** (Answers: passes on engraving.)
   Plain wood. One step: three squares, one, two and three passes, same setting.
   Watch for: the head going back over the second and third squares; darker
   squares.
6. **Where are the edges of the table?** (Answers: bed size, D54 / D56.) A large
   sheet of cardboard. One step: small crosses 10 mm in from each corner of the
   597 x 410 mm table, from `MercuryMachine.TableXmm` / `TableYmm`, not the
   Settings page size, so the result does not depend on what was typed there.
   Nothing goes past the table: finding the head's real reach (the old driver
   says 635 x 458) would mean getting around the bed check, a safety guard, and
   is out of scope. Dad measures each cross from the left edge and from the front
   edge, which also checks that the left edge is the laser's zero (D56).
   (Builder's calls, from the builder check.)

Each step's DPI comes from its own copy of the settings; the main window's
`moveTopLeftTo` placement never applies to experiments.

### Command line

`mercury experiment <n> [<step>]` writes the step's job to `Exp<n>Step<m>.prn`
(never sends), so Chris can render each one with `tools/render_job.py`. Adding
the experiments to the CI smoke test means editing `.github/workflows/ci.yml`,
which Chris does himself.

### Tests

- Every step of every experiment builds, fits the bed at the default settings,
  uses at most 16 pens, and decodes with `JobDecoder` with no faults.
- Experiment 1 step 1 has no raster section; step 2 engraves before cutting.
- Air steps decode with the mask they asked for (`RS0`, `RS65535`, `RS1`); with
  every pen's air on the writer's output is unchanged (captured-job test).
- DPI steps decode at their DPI.
- Text checks: dad's lines contain none of the banned words (pen, DPI, raster,
  vector, mask, RS); every step has material, setup and watch-for text.
- The window itself: compiled with `-p:EnableWindowsTargeting=true`, not seen
  running until Chris runs it on Windows.

### Docs

- `docs/decisions.md`: the next free decision number (D59 is taken by the
  dithered-images work in the `bitmap-engraving-handoff` worktree, whichever
  lands first), for the experiments window and approach A.
- `docs/testing.md`: a short section mapping each experiment to the row it will
  update; the window row says not seen running.
- `docs/job-format.md`: the air mask.
- `docs/architecture.md`: the new types.
- `docs/setup.md`: one paragraph for dad's process: "when Chris asks you to run
  an experiment".

## Left to the builder

Exact powers, speeds, sizes and offsets in each experiment; control names and
spacing in the window; whether `ExperimentStep.Build` returns the job or the pen
list; the name of the shared send class.

## Settled after the first draft

- **Air (2026-12-17, Chris).** An outside compressor line supplies the air. The
  old driver has run jobs with air on and with air off while the supply was
  unchanged, so the laser switches it. Experiment 2 keeps its two runs, with
  the compressor on for both.
