# The old driver

Notes on the GCC driver package and what was learned from it. The package is not
in this repo (it is GCC's software). Chris has it as
`Driver_Mercury-1_32Bit_Ver_3.58.zip`.

## What is in the package

| File | Role |
|---|---|
| `GL358_MER.dll` | The rendering half of the driver. Turns Windows drawing calls into the laser's job. This is the file that was disassembled. Built 2007-01-25. |
| `GL358_MERUI.dll` | The settings pages (pens, DPI, modes). |
| `GL358_MER.ini` | Model data: pen colors, table size, machine constants. Plain text, very useful. |
| `GL358.inf`, `GL358.PCD` | Install information and the plotter characterization data. |
| `GL358LNG.ini`, `GL358MLNG.ini` | UI strings. |
| `Readme.txt` | "Mercury v358 for windows 2000 & XP". |

## What kind of driver it is

- A user-mode Windows printer driver of the old v3 model, written in C and built
  with the Windows 2000 era driver kit.
- It is derived from Microsoft's plotter driver sample (MSPlot). That sample
  produces HP-GL/2 for pen plotters, which is why the laser's language looks
  like HP-GL: pens, `PU`/`PD` moves, `SP` to select a pen.
- "Printer standard" in use: the Windows GDI printer driver interface on the PC
  side; an HP-GL dialect with PCL-style raster escapes on the wire.

## Why it cannot simply run on 64-bit Windows

The 64-bit print spooler loads driver DLLs into 64-bit processes. A 32-bit DLL
cannot be loaded there, and there is no compatibility layer for printer drivers.
Without source, a port means rewriting both DLLs from disassembly against the
64-bit driver kit and getting the result signed.

## Why bypassing it is easy

Everything the driver does ends in a byte stream written to a parallel port. As
far as the code shows, the driver only writes; it does not wait on anything from
the laser. If we write the same byte stream, the laser cannot tell the
difference. The stream is documented in
[job-format.md](job-format.md).

## Two back ends

The rendering DLL holds two complete output paths, chosen by `MACH_TYPE` in the
INI's `[MACHINE]` section:

- `MACH_TYPE = 0`, "Mercury" group: HP-GL style text. **This is ours.**
- `MACH_TYPE = 1`, "Explorer" group: a binary format whose header starts
  `ESC !v`. Used by other GCC models. Decoded first by mistake; ignore it.

## Machine constants used by our code

From `GL358_MER.ini`, `[MACHINE]`, mirrored in `MercuryMachine`:

| INI key | Value | Meaning |
|---|---|---|
| `SPEED_MAX` | 1067 | Top head speed in mm/s (the manual's 42 inch/sec), used in the run-up calculation and to turn LightBurn's mm/s into a percent |
| `ACC` | 3 | Acceleration term in the same calculation |
| `LEN_MIN` | 3 | Shortest run-up, mm |
| `LEN_MAX` | 24 | Longest run-up, mm. Also the fixed X offset of the page |
| `OFFSET` | 1000 | Extra X offset, 0.001 mm units (so 1 mm) |
| `MACH_TYPE` | 0 | Selects the HP-GL back end |

Also from the INI and the UI: 16 pens with default colors (listed in
job-format.md), table 635 x 458 mm (25 x 18 inches), DPI choices 1000, 600, 500,
300, 250, 200.

## How the old driver chooses pens

- Each pen has a color. The driver sends every object on the pen whose color is
  nearest (in RGB) to the object's color. White means "do nothing".
- In the capture, filled shapes and text went into the raster section and
  hairline outlines into the vector section.
- Per pen, the settings page sets speed (0.1 to 100.0 %), power (0 to 100 %) and
  PPI, plus some on/off options that were not fully mapped. Photograph those
  pages during the on-site visit before the old setup is retired.

## The "multiple power levels" bug

Symptom: on dad's setup, different colors do not get different power.

What the capture shows:

- The job header had all 16 pens at the defaults (`VS500;FS50`). No pen had been
  given its own settings for that print.
- The red hairline square was sent with `SP14;`. Pen 14 is gray (128,128,128).
  Pen 2 is red.
- The driver does not convert vector colors to gray. It matches whatever color
  it is handed. So the red arrived at the driver already gray.

Most likely cause: CorelDRAW X8's print settings are converting colors to
grayscale before they reach the driver. Red as a gray lands nearest to pen 14.
So when dad sets power on the red pen, his red lines never use it.

Things to try on the old setup, if it is ever needed again:

- In CorelDRAW's Print dialog, Color tab: output colors as RGB, not grayscale.
- Or, as a workaround, put the wanted settings on the gray pen.

This is a diagnosis from one capture, not a confirmed fix. It no longer matters
once the old setup is retired, since our path does not use colors at all for
LightBurn files.

## How the decode was done

- Small Python scripts: list the DLL's sections and imports, dump strings, find
  where each string is referenced, disassemble the functions around them.
- The command strings (`VS`, `FS`, `SP`, `ESC*b%dW`, and so on) are in the DLL as
  format strings, which makes the output functions easy to find.
- Each claim in the spec was then tagged by evidence: seen in the capture, read
  from code only, inferred, or open.
- The scripts were throwaway and are not in the repo. `tools/render_job.py` is
  the part worth keeping: an independent reader for the job format.
