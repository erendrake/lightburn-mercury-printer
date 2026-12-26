# Golden cases

A regression battery: each folder is a drawing and the exact job it must turn
into. `GoldenJobTests` converts every drawing with the current code and
compares the result with what is stored here. Any change to the bytes sent to
the laser, or to a message the person reads, fails the test until the expected
files are regenerated on purpose.

These pin down what the code does today. They say nothing about whether the
laser cuts it right; `docs/testing.md` keeps that status.

## What is in a folder

| File | What it is |
|---|---|
| `<name>.lbrn2` | The drawing. Exactly one per folder. Its file name is the job name, so it is part of the bytes. |
| `settings.json` | Optional. Read like `pattern.json`; anything left out keeps the built-in default. Without it, the built-in defaults are used (not the repo's `pattern.json`, so editing that never breaks a case). |
| `expected.prn` | The job, byte for byte. Missing when the drawing is meant to be refused. |
| `expected.txt` | The same job for people: the report and notes the person sees, the pens, what each pen engraves and cuts (decoded by `Support/JobDecoder`), a coarse picture, and every command except the engraved rows. For a refused drawing, the message the person reads. |
| `actual.prn`, `actual.txt` | Written when a case fails, so you can compare. Ignored by git; deleted when the case passes again. |

## When a case fails

The failure names the first different line of `expected.txt` and the first
different byte of the job. Compare the two:

    git diff --no-index tests/MercuryLaser.Tests/Golden/Cases/<name>/expected.txt tests/MercuryLaser.Tests/Golden/Cases/<name>/actual.txt

If the change is a mistake, fix the code. If it is intended, regenerate every
case and review what moved:

    MERCURY_UPDATE_GOLDEN=1 dotnet test tests/MercuryLaser.Tests --filter "FullyQualifiedName~Golden"
    git diff --stat tests/MercuryLaser.Tests/Golden/Cases
    git diff tests/MercuryLaser.Tests/Golden/Cases/*/expected.txt

On Windows (PowerShell): `$env:MERCURY_UPDATE_GOLDEN=1; dotnet test ...; Remove-Item Env:MERCURY_UPDATE_GOLDEN`.

When the drawing itself changed, also look at it:
`python tools/render_job.py tests/MercuryLaser.Tests/Golden/Cases/<name>/expected.prn out.png`
must say `bad 0` and show the right picture.

## Checked against LightBurn's own picture

LightBurn puts a small picture of the drawing in every file it saves. `LightBurnPictureTests` finds
every case that has one and checks that our outlines lie on it, within 2.5 pixels of 256. That is the only
test here that can show we misread the format, so for a hand-made drawing: open it in LightBurn, save it
over the original, and run the tests. If the picture test fails, the reader is wrong, not the file.

## Adding a case

1. Make a folder with a short name that says what it checks, and put one
   `.lbrn2` file in it (a real file saved from LightBurn is best). Add a
   `settings.json` if the case is about a setting.
2. Run the tests with `MERCURY_UPDATE_GOLDEN=1` to write the expected files.
3. Read `expected.txt` and check the picture with `tools/render_job.py` before
   committing. A golden file only helps if what it froze was right.

## The cases

Real files saved from LightBurn 2.2.02: `real-big-laser-test-file` (Chris's
first drawing), `real-simple-shale` (five layers, back-left origin),
`real-multi-page` (four pages; sends page 2, the one showing when it was saved).

`bezier-path` was made by hand, then opened and saved in LightBurn 2.2.02. Its curve
handles have no `y` part, and the thumbnail inside the file is LightBurn's own drawing of it.

`curve-forms` and `odd-curve-forms` are sheets of curves and paths, each written in a different way:
the first in ways LightBurn might, the second in ways it probably does not.
Chris saved both in LightBurn 2.2.02 on 2026-12-26, so they are checked against its drawing.
`polygons` (3, 4 and 6 sides; 7 and 8 sides, and 6 stretched and turned) **has not been saved by
LightBurn yet: its expected job is only our reading.**

`curve-forms`, as seen on screen:

| Row | Column 1 | Column 2 | Column 3 | Column 4 | Column 5 |
|---|---|---|---|---|---|
| 1 | full handles, S shape | leaving handle with no y | arriving handle with no y | both handles with no y | handle on its own point |
| 2 | curve that loops | curve with a sharp point | one point, closed on itself | circle of four curves | lines and curves, closed |
| 3 | two outlines in one path | figure eight through one point | open line, handles stored but unused | closed line, handles stored but unused | turned 30 degrees |
| 4 | mirrored | stretched | skewed | turned inside a turned group | points shared with the next shape |
| 5 | copy: no points of its own, mirrored | rounded rectangle, turned | rectangle with a negative corner radius | ellipse, turned | points and handles below zero |

`odd-curve-forms`:

| Row | Column 1 | Column 2 | Column 3 | Column 4 |
|---|---|---|---|---|
| 1 | bare handles on both ends of a curve | curve with no handles stored | only the leaving handle stored | only the arriving handle stored |
| 2 | handle with no x | zeros written out | arriving handle written first | exponents and a plus sign |
| 3 | segments out of order | segment stored backwards | spaces between segments | segment to a point that is not there |
| 4 | the same point twice | corner radius too big | closed line of two points | polygon |

The rest are small hand-made files, one feature each: basic cuts and fills,
resolution from the line interval, layer order, passes, curves, rotated groups,
holes, open shapes on a Fill layer, skipped content (images, text without
outlines, output switched off), settings the laser cannot honor (speed, PPI,
frequency, DPI), pictures as dots and as 3D mode depth, inner cuts first (on and
off), kerf offset, each origin corner, the bed corners, three `settings.json`
variations, and the common refusals the converter has (off the bed, nothing to send,
17 layers, power 0, not a LightBurn file, an empty drawing).
