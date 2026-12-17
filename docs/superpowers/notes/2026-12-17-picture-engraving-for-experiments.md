# Picture engraving: notes for the engraving experiments

From the "bitmap-engraving-handoff" session, 2026-12-17, sent at Chris's request
and saved here by the experiments session. Context, not a design change.
Nothing here has run on the laser.

The code is in the bitmap-engraving-handoff worktree (branch
`worktree-bitmap-engraving-handoff`). It was NOT committed when this was written.
It reads pictures from LightBurn files and engraves them as dots. It takes
decision D59, so the experiments window takes the next free number (D60).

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
