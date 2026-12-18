# More experiment ideas, and details the first seven need

From the "explore undocumented driver commands" session, 2026-12-17, at the
request of the experiments session. Nothing here has been sent to the laser.
Companion to `2026-12-17-driver-findings-for-experiments.md`.

**Confidence** is how sure I am that the **driver** supports the premise, from
its code or INI. It says nothing about what the laser does: none of this has
run. Addresses are virtual addresses in `GL358_MER.dll` (v3.58) unless marked UI
(`GL358_MERUI.dll`).

## Part 1: details for the seven already accepted

### 1. Redefine a pen partway through a job

Known [verified]: the header sends `VS<speed>;FS<power>;` 16 times, and the
laser gives pair N to pen N (our 16-pen grid came out varied, so it is by
position). Speed is 0.1% units (0 to 1000), power is whole percent (0 to 100).
The driver writes this only in the header (`0x410c5f`), never mid-job.

Job, all cuts, after the ordinary header with pen 1 at power 10 and pen 2 at
power 10:

```
... cut square A with SP1; (normal)
PU;
VS<v>;FS90;                       form 1: one pair (pen 1 again? or pen 17?)
SP1;
PR;PU<dx>,<dy>;PD...              square B
PU;
VS<v>;FS90; x16                    form 2: a full block of 16 pairs, all FS90
SP2;
PR;PU<dx>,<dy>;PD...              square C on pen 2
```

What dad sees: A faint. B dark means one pair re-sets pen 1. C dark (with B
faint) means a whole block is needed. All faint: no redefinition mid-job. Error
on the panel: the parser refuses it, which is a useful answer too. Splitting it
into two jobs (one per form) gives the cleaner reading.

Do not use `ESC IN;` mid-job to "reset": it is the job-start command and could
end or restart the job.

Risk: low (cardboard, cut at most power 90 on one pen at a slow speed you pick).
This depends on experiment 1 (cut-only start). If that fails, put a small
engraved mark first.

### 2. A 17th pen

Header: 17 pairs (pen 17 at FS90, pens 1 to 16 at FS10), `RS65535;`, the rest
as usual. Cut one square with `SP17;`, then one with `SP1;` for comparison.
Outcomes: dark means 17 pens exist. Faint means it fell back to another pen.
Nothing means it was ignored. A panel error means it was refused. Also watch
whether pen 1's square is still faint: a 17th pair might have shifted or
overwritten the table. Risk: low. Confidence that the driver could ever do it:
low (`PENMAX` is 16 everywhere).

### 3. Arcs

The Mercury output table has no arc commands. HP-GL forms to try, in our
relative-coordinate style, 500 DPI:

```
PU...;PD;CI250;          circle radius 250 px (12.7 mm) round the current point.
                          In HP-GL, CI lowers the pen by itself and returns to the center.
PU...;PD;AR250,0,90;     relative arc: center 250 px to the right, sweep 90 degrees
```

Put the arc probes after a normal `PD` square, so a job that stops at the probe
still shows the square. Risk: medium-low. Unknown commands could make the panel
show an error or hang the job; power off clears it. Use cardboard and low power.
Confidence that the firmware has them: low.

### 4. Framing at zero power

A cut job tracing the work's bounding box with pen 1 at `FS0`. First on paper,
to see whether FS0 marks at all (a CO2 tube can still fire weakly). Depends on
the cut-only start (experiment 1). If it works it becomes a feature: "Show me
where it will go".

### 5. Rows in one direction only

Today each row starts at the end nearer the head. To go left to right always,
end each row and return in one combined move, the form already seen in the
capture for blank bands [verified, `PR120,501;`]:

```
ESC*b<n>W <row>  PR<w>,0;        burn left to right
PR-<w>,1;                         back to the left and down one row, laser off
```

Compare with a normal back-and-forth square at the same setting, at high
speed. Look at the left and right edges with a magnifier: back and forth often
shows a sawtooth there. Risk: low. Confidence that the format allows it: high.

### 6. Shorter run-up

The padding on each side of a row, from the driver (all integer maths):

```
v     = 1067 * vs / 1000                 vs = the pen's VS value
d     = v * v * 10 / (3 * 19600)
mm    = clamp((d + 5) / 10 + 2, 3, 24)
px    = (mm * dpi * 1000 / 2540 + 5) / 10
bytes = (px + 7) >> 3                    zero bytes before and after the content
```

At speed 50.0 (`VS500`) and 500 DPI that is 18 bytes, as in the capture. To
scale, multiply `bytes` by 1.0, 0.75, 0.5, 0.25 for four squares (each its own
pen, same power and speed). Rows must stay on the table: the X offset (490 px at
500 DPI) is the full 24 mm run-up, so shrinking padding never moves work
off-table. Look for darker or rounded left and right edges as padding shrinks
(the head still speeding up while burning). Risk: low. Run it at the fastest
speed you plan to use, since that is where it shows.

### 7. 3D mode gray ramp

What the code shows [code], with the open points [open]:

- The raster section starts as today, but the marker before the rows is
  `ESC %D;` in place of `ESC %A;` (`0x4111df`: modes 3 and 4 send `ESC %D;`
  when `3DSTAMP_LEVEL` is 200, the Mercury's value).
- One byte per pixel (`0x40f189`). Byte = `table[step] x top / 100`, with
  `top = (FS x 199 + 50) / 100` (`0x40b263`, levels 200) and
  `step = intensity x 14 / levels`. The table is probably the INI's
  `[SHOULDER]` list: 0, 6, 13, 19, 26, 33, 39, 46, 53, 59, 66, 73, 79, 86, 93,
  100. So pen FS50 gives bytes 0 to 100.
- [open] Whether rows are still `ESC *b<n>W` with (count, value) run-length
  pairs. Likely: the coding is already byte-wise. The 2-byte length would then
  be the pixel count, and the run-up padding is presumably in pixels (bytes) too.
- [open] Which end of the byte scale burns: 0 should be "no burn", since white
  is step 0 and table[0] is 0.
- [open] Whether the laser reads the byte as absolute power (byte / 199) or
  relative to the pen's FS.

A ramp job: 10 bands, each about 5 x 20 mm, at byte values 0, 11, 22, ... 100
with pen FS50, on scrap wood, slowish speed. Outcomes: deeper toward one end
means the premise holds. All one depth means the bytes were read as on/off. A
garbled pattern means the row layout guess is wrong. A panel error means
`ESC %D;` is refused in this form. Risk: low-medium (power capped by FS50).
**Better first:** one print-to-file capture of a gray ramp from the old 32-bit VM
in 3D mode, which removes the guesswork. Nothing goes to the laser for that.

### Rotary (if dad has the attachment)

- Driver behaviour: Rotary Fixture sets the page to 440 mm wide (`[ROTARY]
  DEFAULT_X`) by `diameter x 31416 / 10000` tall (UI `0x40db62`, diameter 5 to
  180 mm). The start position is always Home. There is no rotary command [code].
- From the Mercury manual: the attachment bolts to the bed at the 24 cm mark
  and plugs into its own port at the front middle. The laser detects it at
  power-on and lowers the table. Objects about 90 to 180 mm across, up to 450 mm
  long, 7 kg. Use the 4 inch lens on small ones.
- Experiment: a cylinder of known diameter (measure it). Engrave a line around
  it as long as the full circumference, plus a 100 mm line along Y. Outcomes: the
  first line's ends meet, and the second measures 100 mm with a flexible tape,
  means no Y scaling is needed (friction drive, as I expect). A gap or overlap
  means Y needs scaling by that ratio. Risk: low. Confidence: high that the
  driver only changes the page size. Whether the job needs scaling is [inferred].

## Part 2: new ideas

Ordered by how useful the answer is to dad.

### A. Start where the head is (relative start)  [confidence: high]

Question: can a job run from wherever dad has moved the head (with the panel
arrows and red dot) instead of from the table's corner? That would let him
place work on odd scraps without measuring.

Driver evidence: `[POSITION]` in the INI offers Home, Without Home, Relative and
Center. The start switch at `0x41109f` (`[esi+0x1c48]`) writes the first raster
move as `PA<x+offset>,<y>;` (mode 0, absolute, what we send) or
`PR<x-1>,<y>;` (mode 1, relative, no machine X offset). Mode 2 is relative and
centered on the page. The cut-only start has the same pair: `PU;PA%d,%d;`
(`0x4114bd`) and `PU;PR%d,%d;` (`0x411473`). End mode 5, "Back Origin Point",
returns the head to where it started.

Job: identical to a normal small job, but the first move is `PR` measured from
the head instead of `PA`. For example, a 20 mm square engraved plus an outline,
placed at page (0, 0). Setup: dad moves the head with the panel arrows until the
red dot is on a pencil cross drawn on the material, then Send and Start.
Outcome: the square's corner lands on the cross. If it lands in the table's
corner instead, relative start is not honored (or the laser homes first).
Risk: low, but **the bed check cannot know where the work lands**. Keep the job
tiny and tell dad to put the cross well inside the material. Whether the laser
homes before a job, wiping out the jog, is the main unknown. The manual's
"Without Home" option suggests it can skip homing, but the job bytes for it are
not traced.

### B. Engrave every other row: line interval separate from detail  [confidence: high]

Question: can engraving go faster by stepping 2 or 4 rows at a time while each
row keeps full 500 DPI detail along X? (LightBurn's line interval and DPI are
separate ideas; the Mercury job has one DPI.)

Job: three filled squares with the same pen. Rows at 500 DPI. After each row
move down `PR0,1;`, `PR0,2;` or `PR0,4;`. Moves of more than one row are
already [verified] (the blank-band skip). Outcome: lighter and faster as the
step grows, with stripes visible at 4. Dad times each square with a phone. Risk:
none beyond a normal engrave.

### C. Bottom-up engraving  [confidence: medium]

Question: can rows go from the front to the back, so smoke and residue blow
away from work already done?

Driver evidence: INI `[DIRECTION]` has `DIR_TD` (top down) and `DIR_BU` (bottom
up), both enabled. How the driver writes bottom up is not traced. The natural
form is starting at the last row and moving `PR0,-1;` between rows. Job: two
identical squares, one top-down, one bottom-up. Outcome: both engrave the same
picture (the bottom-up one not mirrored). Compare the brown haze above and below
each. Risk: low. If the laser refuses a negative row step, the square may come
out squashed or on one line.

### D. Jobs kept in the laser's memory  [confidence: medium, from the manual]

Question: does the laser keep several jobs, and can dad run one again without
the PC? The manual's panel menus include "Set memory buffer?", "Delete all
files?" and "Delete current file?", and the machine has 16 MB of memory.

Steps: send two small, clearly different jobs (a square named `ExpDSquare`, a
cross named `ExpDCross`) without pressing Start. Look at the panel: are both
listed? Run the cross, then the square, then the square again by pressing Start
only. Outcome: tells Chris whether "send once, cut ten" works, and how the panel
names jobs. Risk: none (low-power marks).

### E. How much of the job name the panel shows  [confidence: high]

Fold into any experiment: give its jobs names of known length, such as
`Exp5Step1ABCDEFGHIJKLMNOPQRSTUVWXYZ`. Dad reads the panel to Chris. The name is
`ESC %N<name>`, ended by the next `ESC`. Answers how many characters and which
letters Laser Send can usefully put there (a file name, a time). Risk: none.
Also try one name with lowercase and a space. Characters outside plain ASCII
are not worth it.

### F. The panel's power ramp  [confidence: medium, from the manual]

Question: does the panel setting "Set power ramp?" reduce burning at corners?
Job: a star with sharp points cut at a slow speed, run once with the ramp off
and once on (dad changes it on the panel; the steps must spell out the menu
path, which Chris reads from the manual). Outcome: rounder, lighter corners
with the ramp on. Risk: low. No job change, but it tells us whether jobs need
to slow at corners themselves.

### G. Air while cutting  [confidence: high that no command exists]

The driver loads `BLOWV` (air while cutting) but sends nothing for it. Add to
the air experiment: a cut with `RS0` and one with `RS65535`. Watch the gauge.
Expected: air the same in both, which confirms that `RS` is engraving-only and
that cut air is fixed by the laser (or the panel). Risk: wood cut without air
can flare. Use cardboard and low power, or skip if the first air step shows `RS`
has no effect.

### H. A job bigger than the laser's memory  [confidence: low value, low risk]

Question: does a job over 16 MB stream through, or fail? A 1000 DPI photo over a
large area could get there. Job: a raster at `FS0` (no burn) of rows that do
not compress (alternating `AA` and `55` bytes, so every pair is a new run), about
20 MB. Outcome: the head sweeps to the end, or stops with a panel message. Risk:
none to the material. It takes a while, so make it narrow and long. Only worth
it once photos are near.

### Not recommended

- Speeds above 100% (`VS` over 1000) or power over 100. The driver clamps both.
  Pushing the motion system past its rating risks lost steps or mechanical harm,
  for no clear gain.
- `ESC IN;` mid-job, `MS`, `ZS`, `ESC %1B;`: the last three belong to the
  driver's other output table, not the Mercury's.
- Anything past the table edge to find the head's real reach (the old driver
  says 635 x 458). It means bypassing the bed check.
