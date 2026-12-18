# Picture engraving: notes for the engraving experiments

Decision numbers here are superseded: the experiments are D62; the picture work takes a later number.

From the "bitmap-engraving-handoff" session, 2026-12-17, sent at Chris's request
and saved here by the experiments session. Context, not a design change.
Nothing here has run on the laser.

The code is in the bitmap-engraving-handoff worktree (branch
`worktree-bitmap-engraving-handoff`). It was NOT committed when this was written.
It reads pictures from LightBurn files and engraves them as dots. It takes
decision D59, so the experiments window takes the next free number (D62, as it turned out: D59 to D61 went to other work, and the picture work takes a later number).

## What now exists that the experiments can use

- `Imaging/GrayImage`: a picture as one byte of gray per pixel (0 = black).
- `Imaging/PngDecoder`: reads any PNG except interlaced. No packages, runs on the Mac.
- `Imaging/ImageRasterizer.Draw(bitmap, left, top, image, imageToPage, method)`:
  places a gray picture on a `MonoBitmap`, averaging when the picture is finer
  than the job, then dithers: Threshold, Ordered, Floyd-Steinberg, Jarvis,
  Stucki, Atkinson. It never burns outside the picture.
- `Conversion/PlacedImage` in `PenWork.Images`: `JobBuilder` engraves pictures in
  the pen's bitmap together with its fills. Ordinary `ESC %A;` rows, nothing new
  in the job format.
- `tools/render_job.py job.prn out.png 1`: the third argument renders at full
  size, so single dots can be seen. The default shrink of 4 blurs dots into gray.

## Experiment 25 (stamp test)

- Step 1 (plain fill, no slope) can be a `PlacedImage` with
  `DitherMethod.Threshold`: the window's black-and-white text picture then goes
  through the same path as a LightBurn picture.
- The command line and tests could take the text as a PNG through
  `PngDecoder`, so a real font rendering can be a checked-in test file and still
  run on a Mac.
- Step 2 (`ESC %D;`) has the same open questions as experiment 23. `GrayImage`
  is the natural input for the shoulder.

## Experiment 23 (3D gray ramp)

- Neither `tools/render_job.py` nor the test `JobDecoder` reads `ESC %D;` rows
  yet; both need it before the ramp can be checked on a desk.
- Fullest write-up: `docs/handoff-bitmap-engraving.md`, section 4, in the bitmap
  worktree. A print-to-file capture from the old VM is still the cheapest way to
  settle it.

## Experiment 8 (how fine can it engrave?)

Add one dithered gray ramp to each of the three DPI jobs: 10 steps from white to
black, Stucki, about 50 x 10 mm. Dots spread on wood (dot gain), so at 1000 DPI
the ramp may go solid long before its black end. Watch for: the first step that
looks fully dark, at each DPI. That picks the DPI to tell dad to use for
pictures, which no other experiment measures.

## Experiment 13 (both ways or one way)

A dithered patch shows a row-to-row shift between directions more plainly than
a solid bar. Add a small middle-gray Stucki patch beside the bars. Watch for: a
faint double image or vertical streaks in the both-ways patch.

## Experiment 16 (row spacing apart from detail)

If row steps of 2 or 4 are adopted for LightBurn fills, pictures should keep a
step of 1 or be resampled to the coarser spacing first: skipping rows of a
dithered picture drops dots unevenly. The change would go in
`ImageRasterizer`'s row loop.

## A new candidate: a picture as dots

Group 3, low risk, ordinary fill rows. Wood. One job, four pens at the same
power and speed (the fill setting dad liked in experiment 1). The same small
picture side by side (a gray ramp plus a face or DEgg, about 40 x 30 mm) in
Stucki, Jarvis, Atkinson and Ordered, at 250 DPI. Step 2: the winner at 500 DPI.
Watch for: which looks most like the picture at arm's length, and whether the
light end of the ramp shows. The answer becomes the Image Mode to tell dad to
choose in LightBurn; today an Image layer that does not state its mode gets
Jarvis, a guess (D59).

# Follow-up: grayscale experiments

From the picture-engraving session, 2026-12-17. Grayscale (darker pixels burn deeper) is what dad actually asked for. The catalog has it only as #23 (a bare 3D-mode ramp) and #25 step 2. These are proposals, not yet approved by Chris. Nothing here has run on the laser.

## G1. Gray by settings: depth without 3D mode (Group 3, low risk)

Cut the gray into N levels and give each level its own pen, power rising from light to dark. Each level is ordinary 1-bit `ESC %A` raster on its pen. testing.md already shows different pens burn differently (16-pen grid on wood, 2026-12-08), so no new command is needed.

- Job: 8-step ramp, white to black, about 80 x 10 mm, on wood. Pens 1 to 8 in equal power steps from the faintest mark (experiment 2) up to the fill power dad liked (experiment 1). One speed for all. Pen 16 stays free.
- Step 2: the same at 15 levels, to compare with the driver's 15 shoulder steps.
- Watch for: each step a little darker and deeper (fingernail or coin edge), no white gaps or double-burned seams between steps, and the time taken. Each pen sweeps its own rows, so N levels can mean N sweeps over the area; timing tells whether it is practical.
- Why: if it works, Grayscale ships without 3D mode. Code side: split the GrayImage into N MonoBitmaps by level, one PenWork each. A Grayscale layer would use up to 15 pens (16-layer limit).

## G2. Experiment 23 as a fair comparison (3D mode)

- Same size and the same 8 (then 15) steps and top power as G1, side by side on the same board: "3D mode against gray-by-pens".
- Bytes from the driver formula: top = (FS x 199 + 50) / 100, byte = shoulder[step] x top / 100, shoulder = 0, 6, 13, 19, 26, 33, 39, 46, 53, 59, 66, 73, 79, 86, 93, 100. White = byte 0 is a guess; if the dark end is light, the scale is inverted, try the reverse ramp.
- Outcomes: deeper toward one end = 3D mode works; one depth = bytes read as on/off; garbled = row layout guess wrong; panel error = `%D` refused in this form.
- render_job.py and JobDecoder must decode `%D` rows first, so the job can be checked before sending.
- Step 3 (open point): can one job switch from `%A` to `%D` partway (`ESC %E;` then `ESC %D;`)? A small `%A` fill square, then the `%D` ramp, in one job. Watch for both, only the first, or a panel error. If not, a job with a Grayscale picture must send everything else as byte rows too.

## G3. A real picture in grayscale (after G1 or G2 works)

Use a simple depth map, such as a radial gradient (a dome) or a word with a soft drop-off, about 45 x 30 mm on wood, run by whichever of G1 or G2 won. Judge by feel: does the dome feel domed? Watch for smooth depth with no bands, and the darkest area as deep as the dark end of the ramp. (DEgg.lbrn2 is a shaded picture with a halftone screen, not a depth map; its grays would not look like the picture as depth.)
