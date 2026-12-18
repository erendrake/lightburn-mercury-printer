# Driver findings for the experiments window

Decision numbers here are superseded: the experiments are D62; the picture work takes a later number.

From the "explore undocumented driver commands" session, 2026-12-17. Chris asked
for this to be handed to the experiments work. It is context, not a design
change: decide what to use. Nothing here has run on the laser.

Sources: the old driver (`GL358_MER.dll`, `GL358_MERUI.dll`, `GL358_MER.ini`, v3.58)
disassembled on the Mac. The zip is untracked in the main checkout at
`lightburnTestFiles/Driver_Mercury-1_32Bit_Ver_3.58.zip` (GCC's software, keep it out
of git). Unzip it to `$TMPDIR` and use `objdump -d --x86-asm-syntax=intel`.
Addresses below are virtual addresses in `GL358_MER.dll` unless marked UI.

The fuller write-up for images and 3D mode is in the `bitmap-engraving-handoff`
worktree: `docs/handoff-bitmap-engraving.md`.

## Changes the current design should know about

### `RS` is now read from code, not guessed (experiment 2)

- The INI has two air switches per pen: `PENnBLOWR` (air while engraving, default
  1) and `PENnBLOWV` (air while cutting, default 0).
- The header writer (`0x410c5f`) builds `RS` as the sum of `2^(pen-1)` over the
  pens whose `BLOWR` is on. Pen 1 is bit 0. All 16 on gives `RS65535`. [code]
- Nothing in the job carries `BLOWV`. There is no command for air while cutting.
  So `RS` should only affect engraving, which matches the design's choice of
  engraving-only steps for experiment 2.
- **Stronger single-job test:** one job with two engraved squares on different
  pens and `RS1;`, so air is on for pen 1 and off for pen 2. If the gauge needle
  dips only during the first square, the mask works per pen, not just per job.
  That is one step instead of two, and it shows the per-pen meaning. Keep the
  `RS0` / `RS65535` pair too if a whole-job answer is wanted first.
- Still open: whether the firmware obeys it, and whether a panel setting
  overrides it.

### PPI (a non-goal today) is partly decoded

- `ESC *U200R;ESC *U200V;ESC *M4300F;` are the INI's `MAX_FREQ_RAST`,
  `MAX_FREQ_VECT` and `MIN_FREQ`: frequency limits used when PPI is Auto. [code,
  from INI comments]
- The header writes `PI%s;` only when a flag is set (`0x410cbf`). How a numeric
  PPI changes the `*U` / `*M` numbers is still not traced. Keeping PPI out is
  still right; this just narrows what is unknown.

### Decision number clash

The experiments design plans `D59` for the experiments window. The
`bitmap-engraving-handoff` worktree's `docs/README.md` now says dithered images
are "built, D59". Whichever lands second needs the next free number.

## Candidate experiments from this session

None of these is in the design. All are visual (dad does not hear well). Each
would need `JobWriter` support for what it sends.

1. **Can a pen be changed partway through a job?** Header: pen 1 at low power.
   Cut square A with `SP1;`. Send `VS..;FS90;` again (one pair, and a full block
   of 16). Cut square B with `SP1;`. If B is darker or deeper, pens can be
   redefined, and the 16-layer limit (D18) could go. Most valuable unknown.
2. **Is there a 17th pen?** Write 17 `VS;FS;` pairs, pen 17 strong, cut with
   `SP17;`. Does it burn as pen 17, another pen, nothing, or error on the panel?
   The driver writes `PENMAX` (16) pairs, by position. Standard HP-GL would apply
   a bare `VS` to all pens; our 16-pen grid came out varied, so the firmware's
   parser is GCC's own.
3. **Does the laser know arcs?** The Mercury command set (every format string in
   the Mercury output table) has only `PU`, `PD`, `PA`, `PR` for motion. No
   `AA`, `AR`, `CI` or `BZ`. Probe on cardboard, low power: a `PD` square
   (control), `PD;CI250;`, `PD;AR250,0,90;`, and the same quarter arc as
   segments. Results: smooth arc, skipped, or error. `tools/render_job.py` would
   need to draw `CI` / `AR` first. Riskier than the others, so last.
4. **Frame the job with zero power.** Trace the job's bounding box at `FS0` so
   dad can see where the work will land before burning. Test on paper first to
   confirm FS0 does not mark. Useful as a feature, not just an experiment.
5. **Rows in one direction only.** Every engraved row left to right, compared
   with back and forth, at high speed. Look at the left and right edges of a
   filled square for raggedness.
6. **Shorter run-up.** The same filled rectangle with the run-up padding at 100%,
   75%, 50%, 25% of the driver's formula. Look for burnt or uneven edges.
7. **3D mode gray ramp (2.5D, a non-goal today).** Needs the decode in the
   bitmap handoff, and ideally one print-to-file capture from the old VM first.

## Other facts found

- **Rotary.** The Mercury had an optional rotary attachment: its own motor,
  its own front port, detected at power-on (the table drops). The driver sends
  no rotary command. Ticking Rotary Fixture only sets the page to 440 mm wide by
  `diameter x 3.1416` tall (UI DLL, `0x40db62`; diameter 5 to 180 mm), and the
  start is always Home. Probably a small change for us. Unknown: does dad have
  one? A "measure 100 mm around a known cylinder" step would answer scaling.
  Mercury manual:
  https://vaasa.hacklab.fi/wp-content/uploads/2014/01/mercury_manual.pdf
- **Hidden driver settings** (in the INI, not shown in the UI): per-pen
  `AUTOFOCUS`, `IMMEDIATE`, `USE_ACC_AREA`, `LOWSPEED`, `NO_SKIP_WHITE`,
  `LASER_TUNING`. None traced to job bytes. There is no per-pen autofocus
  command in the Mercury table.
- **3D and stamp mode** both send `ESC %D;` on the Mercury (`3DSTAMP_LEVEL =
  200`), then one byte per pixel. The darkest level is capped by the pen's
  power. See the bitmap handoff for the details.
- `MS`, `ZS0;RS0;` and `ESC %1B;` strings in the DLL belong to the other output
  table, not the Mercury's. Not commands to try.
