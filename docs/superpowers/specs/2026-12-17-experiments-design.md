# Experiments: a guided way for dad to find out what the laser can do

Date: 2026-12-17. Status: design, not built.

Sources: this conversation with Chris; `docs/testing.md`; `docs/job-format.md`;
the old-driver findings in `docs/superpowers/notes/` (two notes from the
"explore undocumented driver commands" session, read from the driver's code and
INI; nothing in them has run on the laser).

## Why

Most of what the laser does with our jobs is still unknown: per-pen power on
cuts, the cut-only start, air, real top speed, other DPIs, passes, where the
table really ends, and a set of driver features we have decoded but never tried
(relative start, 3D mode, rows in one direction, run-up length, and more). Each
answer needs a job on the real laser and someone watching. Dad is at the laser;
Chris is on the phone with him. Nothing is recorded in the app.

Two things shape everything below:

- **Dad does not hear well.** No step depends on hearing (the air, the head, a
  beep). Every "did it happen?" has something to see, feel or measure.
- **Dad should not have to install new builds often (Chris).** So the whole
  catalog ships in one build, and the numbers in each experiment can be changed
  without a build (see "Changing numbers without a new build").

## Goals

- One **Experiments...** button right after Settings. One window. A dropdown of
  every experiment, in groups.
- Each experiment has numbered **steps**. A step is: what material, how to set
  up, then Send and Start, then what to look for. Some steps send nothing (look,
  measure, change a panel setting).
- Dad never picks a number. All settings come from code, or from an override
  file Chris puts on the PC.
- Experiment and step numbers are big and always on screen ("experiment 12,
  step 3").
- The existing job picture shows where the work lands, so he knows where the
  material goes.
- Sending uses the main window's path: settings check, repeat-send question,
  retries, send log, activity log.

## Non-goals

- Recording results (Chris is on the phone).
- Defining new *kinds* of experiment without a build. Numbers yes, kinds no.
- PPI values (the `ESC *U` / `ESC *M` numbers for a set PPI are not traced).
- Speeds over 100%, power over 100, `ESC IN;` mid-job, the driver's other output
  table (`MS`, `ZS`, `ESC %1B;`), anything past the table edge. From the driver
  session's "not recommended" list.
- Changing how ordinary LightBurn jobs are written. Every new job-format feature
  is used by experiments only until an experiment shows it works; then making it
  a real feature is a separate change.

## Anti-goals (it fails even if it works, if...)

- Dad has to choose or type a number.
- A step only makes sense if you can hear the machine.
- Dad's text uses words like pen, DPI, raster, mask, PPI, run-up. Those go in a
  small "for Chris" line under the steps.
- Anything goes to the laser without dad clicking Send.
- An ordinary LightBurn job comes out different by a single byte
  (`CapturedJobTests` and the existing tests guard this).

## Approaches considered

- **A. Experiments in code, their own window (chosen by Chris).** Full control
  over the job, testable with `JobDecoder`. Extended, after Chris said he does
  not want dad installing builds often: every experiment ships in the first
  build, and each experiment's numbers can be overridden from a file.
- B. LightBurn files plus instruction text. Cannot express most of the catalog
  (air, cut-only, row order, 3D, relative start). Rejected.
- C. Experiments wholly in JSON. Each new kind still needs code, and it is a
  second settings language. Rejected; A's override file covers the real need
  (re-running with different numbers).

## Design

### Library: `src/MercuryLaser/Experiments/`

- `Experiment`: `Number`, `Group`, `Title` (dad's words, a question),
  `ForChris` (what it answers, in our terms), `OnlyWhenChrisAsks` (bool),
  `Parameters` (named numbers with defaults, see below), `Steps`.
- `ExperimentStep`: `Title`, `Material`, `SetUp` (numbered lines), `WatchFor`
  (numbered lines), `IfSomethingGoesWrong` (optional lines, e.g. "If the panel
  shows an error, switch the laser off and on, then tell Chris"), and a build
  function from settings plus parameters to a `LaserJob`, or none for a step
  that sends nothing.
- `ExperimentCatalog.All`: every experiment, in order.
- Jobs are built through `JobBuilder` wherever possible, so the picture, report
  and bed check come for free. Experiments that need commands `JobBuilder`
  cannot produce use `JobWriter`'s experiment options (next section) and build
  their own `JobPicture`.
- Job names: `E<n>S<m>` plus a short word (`E8S2AirOff`), so the panel shows
  something dad can read out. Experiment 22 deliberately uses long names.
- Placement: work sits near the front-left corner (dad's LightBurn origin, D53)
  unless the experiment is about position. Setup always says where, and the
  picture shows it.

### Job format additions, behind options

`JobWriter` gets a `JobOptions` record. Its defaults reproduce today's output
exactly. Ordinary jobs never set anything but the defaults. Each option is a
documented addition to `docs/job-format.md`, marked [code] (from the driver) or
[guess] (not from the driver), and [not run] until an experiment answers it.

| Option | What it writes | Basis |
|---|---|---|
| Air mask | `RS<mask>`, from a per-pen `AirWhileEngraving` flag (default on; unused pens keep their bit, so default is 65535) | code: sum of 2^(pen-1) over pens with BLOWR on |
| Row direction | always left to right: `PR<w>,0;` then `PR-<w>,1;` | code-shaped: combined move verified in the capture |
| Row step | move down 1, 2 or 4 rows between rows (`PR0,n;`), full X detail | verified form (blank-band skip) |
| Bottom-up | start at the last row, `PR0,-1;` between rows | guess: INI has DIR_BU, byte form not traced |
| Run-up scale | padding bytes x 1.0 / 0.75 / 0.5 / 0.25 (driver formula in the notes) | code formula |
| Relative start | first move `PR` from the head (`PU;PR` for cut-only), no machine X offset | code: start switch at 0x41109f |
| Mid-job pen change | `VS..;FS..;` written between cuts, one pair or a full block of 16 | guess: driver only writes it in the header |
| 17 pens in the header | a 17th `VS;FS;` pair | guess: PENMAX is 16 |
| Arc probes | `PD;CI<r>;` and `PD;AR<dx>,<dy>,<deg>;` after a normal square | guess: not in the Mercury table |
| 3D rows | `ESC %D;` in place of `ESC %A;`, one byte per pixel | code, with open points (notes) |

`JobBuilder` gets only what ordinary jobs could later need: the air flag and
pass-through of `JobOptions`. Everything else stays in the experiments'
builders.

`tests/.../Support/JobDecoder` and `tools/render_job.py` learn every addition,
so every experiment job decodes with `bad 0`. Arc and 3D commands are drawn
approximately and flagged in the summary as experimental, not as faults.

### Changing numbers without a new build

Each experiment declares its numbers as named parameters with defaults in code
(e.g. experiment 12: `speeds`, `power`, `lineLengthMm`). An optional
`experiments.json` beside `pattern.json` overrides them:

    { "12": { "speeds": [2, 1.5, 1, 0.8], "power": 100 } }

- Chris copies it to dad's 64-bit PC over remote access (rule 2 allows remote
  access to that PC only). Dad closes and reopens the Experiments window.
- Read when the window opens. An unknown experiment or name, a wrong type, or a
  value out of range (power 0 to 100, speed 0.1 to 100, DPI one of the six,
  sizes that fit the table) is shown as one plain message at the top of the
  window, and that experiment keeps its defaults. The rest still work.
- The "for Chris" line shows the numbers in use and marks overridden ones.
- New kinds of experiment still need a build. That is the only reason left to
  install one.

### The window: `src/LaserSend/ExperimentsForm.cs`

Modal, same theme and text size as the main window.

    +--------------------------------------------------------------------+
    | Experiment: [ 8. Does the air turn on?                         v ] |
    |--------------------------------------------------------------------|
    |  EXPERIMENT 8  -  STEP 2 OF 5             |  [ job on the table ]  |
    |  Air off                                  |                        |
    |  You need: a scrap of plain wood,         |                        |
    |  at least 6 x 4 inches.                   |                        |
    |  Set up                                   |                        |
    |   1. Lay the wood in the front-left       |                        |
    |      corner, as in the picture.           |                        |
    |   2. Focus on the wood as usual.          |                        |
    |  Then click Send, and press Start on the laser.                    |
    |  What you should see                      |                        |
    |   1. ...                                  |                        |
    |  If something goes wrong                  |                        |
    |   1. ...                                  |                        |
    |  For Chris: RS0; power 40, speed 50 (power changed by Chris)       |
    |--------------------------------------------------------------------|
    |  [ < Back ]     [      Send step 2 to laser      ]     [ Next > ]  |
    |  status line: Sent at 3:41 PM. Press Start on the laser.           |
    +--------------------------------------------------------------------+

- The dropdown shows group headings. Experiments marked "only when Chris asks"
  carry that in their title, and their first step says so again.
- Steps with no job show "Nothing to send for this step" where Send would be.
- Send is disabled, with the main window's "Not ready to send ... Click
  Settings" wording, when the settings cannot reach the laser.
- A step that repeats a send on purpose (experiment 15) says in its setup that
  the window will ask "send again?" and to click Yes.

### Sharing the send path

The body of `MainForm.SendAsync` from the target string through logging moves to
a small class in `src/LaserSend` used by both windows. It takes settings, the
`LaserJob`, a name for the logs ("Experiment 8, step 2") and a status callback.
The main window keeps its LightBurn checks; the experiments window asks only the
repeat-send question.

### The catalog

Merged from the first design, the driver session's two notes and the brainstorm.
Where two ideas fit on one piece of material they share a job, to save dad
trips. Steps, numbers and wording are the builder's, within the intent here.
Risk is to the machine and material, not the person.

**Group 1. Everyday** (dad will use these more than once)

1. **Find settings for a new material.** Any material. A grid of up to 15
   power and speed squares plus a cut (today's `TestPattern`, numbers as
   parameters). Watch for: the square he likes; read its label to Chris.
2. **Show me where it will go.** Paper first, then any material. A zero-power
   outline of a fixed shape built into the code (pen at `FS0`), not the file
   open in LightBurn: that would pull the main window's LightBurn checks in, and
   belongs to the later feature. Step 1 on paper: does FS0
   leave any mark? Step 2: does the head trace the box? Depends on the cut-only
   start (experiment 3). If it works, it becomes a feature later.

**Group 2. Measuring the machine** (low risk, ordinary commands)

3. **Does each cut line get its own power?** Cardboard. Step 1: outlined
   squares, power low to high, nothing engraved (also tests the cut-only start;
   "nothing happens" is an answer). Step 2: the same after a small engraved
   mark, so per-pen cut power is answered either way.
4. **Measuring sheet: edges, distance, round and square.** Cardboard in each
   corner and a long strip across. One job: crosses 10 mm in from each corner of
   the 597 x 410 mm table (machine constants, not the Settings size), a 500 mm
   line with a tick every 100 mm, a 100 mm circle and a 100 mm square. Then
   no-send steps: measure each cross from the left and front edges; the ticks
   with a tape; the circle across and down; the square's two diagonals.
5. **The faintest mark.** Cardboard, then wood. Powers 1 to 15 at one speed.
   Watch for: the first square that shows.
6. **How fast is full speed?** Cardboard. Lines back and forth at low speed and
   very low power, sized to take about a minute if 1067 mm/s is 100%. Dad times
   it with a phone; the step shows the expected time.
7. **Does going over it twice burn deeper?** Wood. Squares at 1, 2 and 3
   passes.
8. **Does the air turn on?** Wood, then cardboard. The air comes from an
   outside compressor line, and the old driver has switched it per job with the
   supply unchanged (Chris), so the laser opens a valve of its own. Step 1, no
   send: compressor on and up to pressure, and find the gauge, or a hand on the
   compressor to feel it refill. Step 2: engraved squares, `RS0`. Step 3: the
   same, `RS65535`. Step 4: two squares on pens 1 and 2 with `RS1` (air on the
   first only, if the mask is per pen). Step 5, cardboard, low power: a cut with
   `RS0` then with `RS65535`; expected the same, since there is no command for
   air while cutting. Skip step 5 if steps 2 and 3 looked the same. Watch for:
   the gauge needle dipping or the compressor kicking on; smoke pushed sideways
   instead of rising; less brown stain.
9. **How fine can it engrave?** Wood. Three steps, one job each at 250, 500 and
   1000 DPI: a filled square and pairs of lines at shrinking gaps (no text: the
   library has no font). Watch for: the smallest gap still showing two lines;
   time per job.
10. **Cutting through.** 1/8 inch plywood. Squares cut at slower and slower
    speeds, full power. Watch for: which ones fall out when the sheet is lifted.
11. **How wide is the cut?** The plywood or acrylic dad uses. A 50 mm square
    and a 50 mm hole. Measure the piece and the hole with calipers, or try the
    fit.
12. **Where is the focus sharpest?** A long board propped at a slant (a
    pencil under one end). One long scored line. Watch for: the thinnest point;
    measure its distance from the raised end.
13. **Same spot twice.** Cardboard. The same small job sent twice without
    moving anything. Single lines mean it lands exactly.
14. **Corners.** Cardboard. A sharp star as few segments and as many tiny
    segments. Steps 1 and 2: both stars, panel power ramp off, then on (the step
    spells out the panel menu; Chris fills the exact path from the manual before
    the build). Watch for: dark dots at corners; rounder corners with the ramp.

**Group 3. Faster and cleaner engraving** (low risk, new row forms)

15. **Rows one way vs both ways.** Wood. Thin engraved bars at three high
    speeds, both ways and one way only. Look at the edges with a magnifier for a
    sawtooth.
16. **Shorter run-up.** Wood. Four squares at the fastest planned speed with
    run-up padding x 1.0, 0.75, 0.5, 0.25. Watch for darker or rounded edges.
17. **Every other row.** Wood. Three squares, row step 1, 2, 4. Dad times each.
    Lighter and faster, stripes at 4.
18. **Bottom-up.** Wood. The same square top-down and bottom-up. Same picture,
    not mirrored? Compare the haze. If squashed or on one line, the form is
    wrong.

**Group 4. Only when Chris asks** (unknown commands, or the bed check cannot
protect)

19. **Start where the head is.** Scrap wood with a pencil cross. Dad moves the
    head with the panel arrows until the red dot is on the cross. A tiny
    cut-only job with a relative start (`PU;PR`): a 20 mm outlined square whose
    corner is 30 mm right of and 30 mm in front of the head. No engraving, since
    engraving needs run-up room to the left that may not exist if the laser
    homes first. No end-of-job park move, since the head's position is not known
    to us after a relative start. Either way the square stays on the table: if
    the laser homes first, it lands 30 mm in from the home corner. The setup puts
    the cross at least 60 mm in from every edge of the material. Does it land on
    the cross, or near the home corner?
20. **Change a setting partway through a job.** Cardboard. Two jobs: one pair
    re-sent mid-job, then a full block of 16. Square A faint, B or C dark tells
    which works.
21. **A 17th setting.** Cardboard. 17 pairs in the header, a square on pen 17
    and one on pen 1.
22. **Jobs kept in the laser's memory, and the name on the panel.** Cardboard.
    Send two small jobs with long names of known length without pressing Start.
    Are both listed? How much of each name shows? Run them from the panel, one
    twice.
23. **Does the laser know arcs?** Cardboard, low power. A normal square, then
    `CI` and `AR` probes, then the same arc as segments. Last in the job so a
    stop still leaves the square. If the panel shows an error: switch off and
    on.
24. **3D mode gray ramp.** Wood. 10 bands at byte levels 0 to 100, pen FS50.
    Marked: run only after Chris has a print-to-file capture of a gray ramp from
    the old VM, which may change the job before the build.
25. **Rotary attachment.** Locked until Chris sets `diameterMm` for it in
    `experiments.json` (there is no default), so it cannot run unless Chris knows
    the attachment is there. Step 1, no send: is the attachment fitted and was
    the laser switched on after fitting it (the table drops)? Step 2: a line the
    full circumference and a 100 mm line along the cylinder. Page 440 mm by
    diameter x pi; its own size rule (diameter 5 to 180 mm, as the driver
    allows) in place of the table check.
26. **A very large job.** Cardboard, no burn (`FS0`). About 20 MB of rows that
    do not compress. Does the head sweep to the end? Last in the list.

### Command line

`mercury experiment <n> [<step>]` writes `E<n>S<m>.prn` (never sends), using
`experiments.json` if present, so Chris can render any step with
`tools/render_job.py`. `mercury experiment list` prints the catalog with each
experiment's parameters and their current values.

### Tests

- Every step of every experiment builds at the default settings, fits the
  table (except 19, checked for size and for having no engraving or park
  move, and 25, checked against its own rule), uses at most 16 pens (except
  21), and decodes with `JobDecoder` with no faults.
- With `JobOptions` at defaults, every existing test and `CapturedJobTests` pass
  unchanged.
- Each option decodes to what it promised (mask values, row order, row step,
  padding, relative first move, mid-job pairs, 17 pairs, arc commands, 3D rows).
- Experiment 3 step 1 has no raster section; step 2 engraves first.
- Overrides: valid values change the job; each kind of bad value gives its
  message and leaves defaults.
- Text checks: dad's lines contain none of the banned words; every step has
  material, setup and watch-for text.
- The window compiles with `-p:EnableWindowsTargeting=true`; not seen running
  until Chris runs it on Windows.

### Docs

- `docs/decisions.md`: the next free number (D59 is taken by the dithered-images
  work), for the experiments window, approach A with overrides.
- `docs/job-format.md`: every `JobOptions` addition with its marker.
- `docs/testing.md`: a section mapping each experiment to what it will answer;
  the window row says not seen running.
- `docs/architecture.md`: the new types. `docs/setup.md`: "when Chris asks you
  to run an experiment" and where `experiments.json` goes.
- The CI smoke test could loop over every experiment step; that edit is to
  `.github/workflows/ci.yml`, which Chris makes himself.

### Build order

One build ships, but the work is done in this order so each part is tested
before the next leans on it: (1) shared send path, catalog types, window, and
the override file, with experiments 1 to 14 (ordinary commands, plus the air
mask); (2) `JobOptions` row forms and their decoder support, experiments 15 to
18; (3) the Group 4 additions, experiments 19 to 26.

## Left to the builder

Exact numbers, sizes and offsets; dad's wording within the rules above; control
names and spacing; class names for the shared send path and the options.

## Before the build ships

- Experiment 14 needs the panel menu path for the power ramp from the Mercury
  manual (Chris).
- Experiment 24 should wait for the VM capture; until then it ships with the
  guessed form and its warning.
