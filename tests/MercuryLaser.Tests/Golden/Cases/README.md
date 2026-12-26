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

The rest are small hand-made files, one feature each: basic cuts and fills,
resolution from the line interval, layer order, passes, curves, rotated groups,
holes, open shapes on a Fill layer, skipped content (images, text without
outlines, output switched off), settings the laser cannot honor (speed, PPI,
frequency, DPI), pictures as dots and as 3D mode depth, inner cuts first (on and
off), kerf offset, each origin corner, the bed corners, three `settings.json`
variations, and the common refusals the converter has (off the bed, nothing to send,
17 layers, power 0, not a LightBurn file, an empty drawing).
