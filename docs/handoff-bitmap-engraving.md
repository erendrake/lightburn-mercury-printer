# Handoff: engraving LightBurn images (grayscale depth and dithered)

Written 2026-12-17 at the end of a brainstorming and disassembly session.

**Status, 2026-12-18:** steps 1 to 4 are built (decisions D59). Pictures are
engraved as dots, or as depth in Grayscale through 3D mode. Dad made the captures
section 4 asked for; `job-format.md` section 6 has what they show, and it
**replaces section 4 where they differ**: the gray is not cut into 15 steps, it
uses all 200 levels. Step 5 (the laser) is not started. Still open: centre or
corner placement (centre assumed), the stored names of the Image Modes other than
`stucki` and `dithered`, and a negative-image switch. The rest is the plan as
written.

Read
[job-format.md](job-format.md) and [lightburn-file-format.md](lightburn-file-format.md)
first.

Markers, as in job-format.md: **[verified]** seen in a real file or capture,
**[code]** read from the old driver's machine code, **[inferred]**, **[open]**.

## 1. What dad wants

Today Image layers are skipped with a note (D9). Dad wants to engrave pictures,
and specifically to have **gray mean depth**: darker pixels burn deeper, in one
job, the way the old driver's 3D mode did. The other LightBurn image modes
(dithers) should also work, as ordinary engraving.

So there are two features:

| LightBurn Image Mode | What it means on the Mercury | Job raster mode |
|---|---|---|
| **Grayscale** | depth: power varies per pixel | 3D mode, `ESC %D;`, one byte per pixel |
| Stucki, Jarvis, Dither, Atkinson, Ordered, Threshold, ... | drawing: dots of one power | ordinary raster, `ESC %A;`, one bit per pixel (what we already send) |

Fill layers keep working as they do now.

Dithered images need no new job commands. Grayscale needs 3D mode, which has
never been produced by us or run on the laser.

## 2. How dad sets it up in LightBurn

- Put the picture on its own layer. LightBurn locks the layer's **Mode** to
  "Image" for any layer holding a picture; that is normal.
- Double-click the layer (Cut Settings Editor) or right-click the picture >
  **Adjust Image**, and pick **Image Mode**. Chris confirmed on 2026-12-17 that
  **Grayscale** is in the list with our "No Machine" device.
- For depth: Grayscale, Max Power = deepest burn, Min Power = burn for white
  (usually 0). The picture should be a depth map (dark = deep), not a shaded
  photo. LightBurn's own docs say Grayscale on a CO2 laser gives depth.
- For dots: Stucki or Jarvis.
- Image DPI should be one the Mercury has: 200, 250, 300, 500, 600, 1000.

## 3. The LightBurn file

From `lightburnTestFiles/DEgg.lbrn2` (LightBurn 2.2.02, "No Machine") [verified]:

```xml
<CutSetting_Img type="Image">
    <index Value="0"/>
    <name Value="C00"/>
    <maxPower Value="20"/>
    <maxPower2 Value="20"/>
    <speed Value="100"/>
    <fgPathAlgorithm Value="CutGantry"/>
    <priority Value="0"/>
    <ditherMode Value="stucki"/>
</CutSetting_Img>

<Shape Type="Bitmap" CutIndex="0" W="44.856491" H="29.76886" Gamma="1" Contrast="0"
       Brightness="0" EnhanceAmount="0" EnhanceRadius="0" EnhanceDenoise="0"
       File="" SourceHash="0" Data="(base64 PNG)">
    <XForm>0.99998903 0 0 1.0000046 35.565079 23.245018</XForm>
</Shape>
```

- Image layers use `<CutSetting_Img>`, not `<CutSetting>`. `LbrnReader` reads
  neither the element nor the `Bitmap` shape today (`LbrnShapeWalker.cs`, case
  `"Bitmap"`, skips it).
- `Data` is a base64 PNG. DEgg's is 883 x 586 px, 8-bit grayscale (color type 0),
  which is about 500 px per inch at 44.86 mm wide.
- `ditherMode`: only `stucki` has been seen. **[open]** The exact values for
  Grayscale and the other modes. Get them by saving one small file per mode in
  LightBurn (Chris confirmed Grayscale can be chosen). Expect lowercase names.
- `W`, `H` are mm. **[open]** Whether `XForm` places the picture by its center or
  a corner. Check against the thumbnail LightBurn saves in the file
  (`ReadThumbnail`), the same way the origin corner was checked.
- LightBurn writes a setting only when it is not the default. So `minPower`,
  `dpi` and a negative-image flag will only appear in files where they were
  changed. **[open]** Their names. `lightburn-file-format.md` says Image layers
  have their own `dpi`. DEgg has none, so it is on the default.

## 4. What the old driver's 3D mode sends

Read from `GL358_MER.dll` (v3.58) on 2026-12-17. The driver package is in
`lightburnTestFiles/Driver_Mercury-1_32Bit_Ver_3.58.zip`, which is not tracked (it is
GCC's software). Disassemble with macOS `objdump -d --x86-asm-syntax=intel`.
Addresses are virtual addresses in that DLL.

### What is reasonably solid [code]

- **Image mode.** The driver has four marking modes (`[MarkMode]` in the INI):
  B/W 1, Color Fill 2, 3D 3, Stamp 4. At `0x4111df`, modes 1 and 2 write
  `ESC %A;` before the raster rows. Modes 3 and 4 write `ESC %D;` when
  `3DSTAMP_LEVEL` is 200, else `ESC %S;`. The Mercury INI has
  `3DSTAMP_LEVEL = 200`, so **on the Mercury both 3D and Stamp send `ESC %D;`**.
  The mode applies to the whole document: one marker per job.
- **Levels.** `3DSTAMP_LEVEL` is the number of levels. At `0x40b2a3` the driver
  branches on it: 200 levels uses an 8-bit-per-pixel converter (`0x40f2df`), 16
  levels a 4-bit one (`0x40f202`). The Mercury is the 200-level, 8-bit case.
- **Top level from the pen's power.** Before converting, it computes
  `top = (pen FS x (levels - 1) + 50) / 100`, so with power 50 the darkest pixel
  is 100 of 199.
- **One byte per pixel.** The row converter at `0x40f189` writes one byte per
  pixel: `byte = table[step] x top / 100`, where
  `step = intensity x 14 / levels`. `table` is a 16-entry percent table, most
  likely the INI's `[SHOULDER]` power levels
  (0, 6, 13, 19, 26, 33, 39, 46, 53, 59, 66, 73, 79, 86, 93, 100: a straight
  line). So the gray is cut into **15 steps**, each mapped to a power level.

### What is not known [open]

1. Whether `intensity` 0 is white or black: which end burns.
2. Which table the converter uses: `[SHOULDER]`, or the `LEVEL1_%d` / `FACTOR`
   keys the DLL also reads.
3. How the rows are sent in 3D mode. Most likely the same `ESC *b<n>W` rows and
   (count, value) run-length pairs as now, which already work on bytes. The
   uncompressed length would then count pixels, not pixels / 8. The run-up
   padding would also be in pixels.
4. Whether the laser takes each byte as an absolute power (byte / 199) or
   relative to the pen's `FS`. The driver both caps the bytes by `FS` and sends
   `FS` in the header, so it could be either.
5. Whether `ESC *U / *M` or `PI` change in 3D mode.
6. What depth one level gives on real material.

### The cheapest way to close most of these

**One capture from the old 32-bit VM.** Make a picture of a gray ramp, white to
black, about 50 x 10 mm. In the driver's settings choose 3D mode and a known pen
power, for example 50. Print to file. Do it again at power 100 if possible.
Decoding the files answers items 1, 3, 4 (partly) and 5, and confirms the byte
formula. Nothing goes to the laser.

**Done 2026-12-18:** see `job-format.md`, section 6. Dad made the captures on the old
computer (over Remote Desktop on the home network, no internet), from CorelDRAW
with print to file. The picture is `lightburnTestFiles/gray-ramp-3d.png` (made by
`tools/make_gray_ramp.py`): 80 x 18 mm at 500 DPI, 16 flat steps of gray 255 down
to 0 in steps of 17 on top, a smooth ramp below, and a 2 mm black square at the
left of the gap between them to show mirroring. Every job uses 500 DPI, pen 1 at
the power given, every other pen at 30:

| File | Mode | Pen 1 power |
|---|---|---|
| `ramp-3d-p50.prn` | 3D | 50 |
| `ramp-3d-p100.prn` | 3D | 100 |
| `ramp-stamp-p50.prn` | Stamp | 50 |

They are in `tests/MercuryLaser.Tests/Fixtures`.

Without the VM, build from the code reading. Then test a small ramp at low power
on scrap: if a guess is wrong, the likely result is a badly shaded ramp.

## 5. Plan

In the order I would build it. Each step has its own tests and is useful alone.

### Step 1: read images from `.lbrn2`

- Read `<CutSetting_Img>` into a layer (mode "Image", `ditherMode`,
  `minPower`, `maxPower`, `speed`, `numPasses`, `dpi`, `priority`, output).
- Read `Bitmap` shapes: `W`, `H`, `XForm`, the adjustment attributes, and the
  PNG bytes.
- Decode the PNG in the library. **No NuGet** (CLAUDE.md), and `System.Drawing`
  is Windows-only while the CLI runs on the Mac. A small decoder is enough:
  `System.IO.Compression.ZLibStream` for the data, the five row filters, color
  types 0, 2, 4 and 6 at bit depth 8 (add 1, 2, 4 and 16 only if a real file
  needs them), no interlace. Refuse anything else with a plain message.
- Color to gray: **[inferred]** LightBurn's formula is unknown. Use Rec. 601
  luma (0.299 R + 0.587 G + 0.114 B) and treat transparent as white.
- New types, one per file, e.g. `LbrnImage`, `GrayImage`, `PngDecoder`.

### Step 2: place the picture on the job

- Map the picture to page pixels with its `XForm` and the origin corner, as
  shapes already are (`LightBurnConverter.ToPagePixels`).
- Resample to the job DPI: for each job pixel center, look up the image pixel
  through the inverse transform (nearest neighbor first, bilinear later if it
  shows).
- Apply LightBurn's adjustments: Gamma, Contrast, Brightness, negative.
  **[inferred]** LightBurn's exact formulas are not published. Use the standard
  ones and compare against LightBurn's own preview. Enhance (unsharp mask) can
  come later; until then, note it when it is non-zero.
- DPI: the image layer's `dpi` joins the one-DPI-per-job rule (D50) with the
  Fill layers.

### Step 3: dithered images (no new commands)

- Implement the dithers by `ditherMode`: Floyd-Steinberg (probably LightBurn's
  "Dither"), Jarvis, Stucki, Atkinson, ordered (Bayer), threshold. Newsprint,
  Halftone and Sketch: refuse with a note, or fall back to Stucki with a note.
- The result is a `MonoBitmap` and goes through `JobWriter.EngraveBitmap`
  like a Fill. Nothing in the job format changes.
- Note for DEgg itself: its picture already contains a halftone dot screen.
  Dithering it again can give moiré. Compare with `DEgg-halftone.svg` in
  Threshold mode.

### Step 4: grayscale depth (3D mode)

- Get the capture (section 4) or settle the open items another way first.
- A byte-per-pixel raster: something like `GrayBitmap` and a row encoder for
  byte rows. The run-length pairs are already byte-based.
- `JobWriter` needs a raster mode for the whole job: `ESC %A;` or `ESC %D;`.
  It writes the marker once, at the start of the raster section.
- Map LightBurn's gray to levels. Darkest = Max Power, white = Min Power.
  Decide whether to copy the driver's 15 steps through the shoulder table, or
  send the full 0 to 199 range. The capture shows what the laser is used to.
  The full range may give smoother depth.
- **Mixing.** One marker per job means a job with a Grayscale image is all 3D
  mode. Fill layers in that job can be sent as byte rows at their pen's top
  level. That is very likely what the driver did, since it converts the whole
  page. Dithered images in the same job would also go out as bytes (0 or top).
  Until a hardware test shows a job can switch modes partway (end the raster
  section with `ESC %E;`, start again in the other mode), do not try that.
- `tools/render_job.py` must learn to decode `ESC %D;` rows. Without that,
  CLAUDE.md's "look at it" check cannot be done. Show depth as gray in the
  picture.
- Update `job-format.md` with the 3D mode section and honest markers, and add a
  decision (next free number is D60; D59 is the dithered pictures).

### Step 5: on the laser (only when Chris asks, CLAUDE.md rule 1)

1. A gray ramp in 3D mode, 10 steps, low power, on scrap wood. Expect it to get
   deeper toward the dark end. Measure depth if possible.
2. The same ramp at a higher power: the top level should scale with the pen.
3. DEgg dithered (Stucki) at 500 DPI, then DEgg in Grayscale.
4. Write results into `testing.md`'s status table.

## 6. Other findings from the same session

Not part of this feature, but found in the same disassembly and worth recording
in `job-format.md` / `old-driver.md`:

- `ESC *U200R;ESC *U200V;ESC *M4300F;` are the INI's `MAX_FREQ_RAST`,
  `MAX_FREQ_VECT` and `MIN_FREQ`: the pulse-frequency limits used when PPI is
  Auto. [code, from the INI comments]
- `RS<n>` is the per-pen raster air-assist mask: bit (pen - 1) set when the
  pen's `BLOWR` is on, all on gives 65535 (header loop at `0x410c5f`). There is
  no command for vector air (`BLOWV`). [code] A LightBurn layer's Air Assist
  could drive it. Not tested on the laser.
- Rotary: the driver sends no rotary command. Ticking Rotary Fixture sets the
  page to 440 mm by `diameter x 3.1416` (UI DLL, `0x40db62`). The laser
  detects the attachment at power-on; it has its own motor and port. [code, and
  the Mercury user manual]
- The pen table is written for `PENMAX` pens (16), positionally. Whether `VS`/`FS`
  can be sent again mid-job to redefine a pen is untested.
- `MS`, `ZS0;RS0;` and `ESC %1B;` in the DLL belong to the other output table
  (not the Mercury's). Ignore them.
- The Mercury user manual (25 x 18 inch table, matches dad's machine) is online at
  https://vaasa.hacklab.fi/wp-content/uploads/2014/01/mercury_manual.pdf. It
  has the rotary limits, panel menus and the driver chapter.

## 7. Files to start from

| Where | Why |
|---|---|
| `lightburnTestFiles/DEgg.lbrn2` | the first test file: one Stucki image layer |
| `lightburnTestFiles/DEgg-gray.svg`, `DEgg-halftone.svg` | the same picture as gray and as a 1-bit halftone |
| `src/MercuryLaser/LightBurn/LbrnReader.cs`, `LbrnShapeWalker.cs` | where images are skipped today |
| `src/MercuryLaser/LightBurn/LightBurnConverter.cs` | layer to `PenWork` |
| `src/MercuryLaser/Conversion/PenWork.cs`, `JobBuilder.cs` | add image work next to `Fills` and `Cuts` |
| `src/MercuryLaser/Machine/JobWriter.cs`, `RasterRowEncoder.cs` | raster mode marker, byte rows |
| `src/MercuryLaser/LightBurn/LightBurnResolution.cs` | one DPI per job (D50) |
| `tools/render_job.py` | decoder: needs 3D rows |
| `tests/MercuryLaser.Tests/Support/JobDecoder` | the test-side decoder: needs 3D rows |
