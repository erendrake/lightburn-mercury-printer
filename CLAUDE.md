# CLAUDE.md

Guidance for Claude when working in this repo.

## What this is

A small C# / .NET 10 app that lets a stock GCC LaserPro Mercury (Mercury-1) laser
engraver be run from 64-bit Windows. The laser's only driver is 32-bit. We do not
port or replace the driver. We read a saved LightBurn project (`.lbrn2`), build the
laser's job format ourselves, and send the bytes to the laser's network print
server. The person then presses Start on the laser.

Read `docs/README.md` first. It indexes the notes on history, decisions, the job
format, the LightBurn file format, and testing.

## Who it is for

- Chris: owner of the repo, senior C# / .NET engineer. Wants concise, direct
  writing and honest tradeoffs. No em-dashes in prose, comments, or messages.
- Chris's dad: the end user. Sharp, but loses the thread when a process has many
  steps. Everything he touches must be few steps, with plain-language messages
  that say what happened and what to do next. Unsupported features may simply not
  work, as long as the message is clear.

## Hard rules

1. **Never send anything to the laser unless Chris asks for it in the current
   session.** That means `--send`, the `send` command, and the Send button. A sent
   job sits on a real machine that burns things. Converting and writing `.prn`
   files is always safe.
2. **The old 32-bit PC / VM is never exposed to the internet.** No remote access
   tools, port forwards, or cloud sync involving it. Remote access goes to the
   64-bit PC only.
3. **The laser stays stock.** No controller swap, no firmware changes.
4. **Do not present unverified behavior as verified.** As of the last update to
   this file, nothing here has run on the real laser. See `docs/testing.md` and
   keep its status table current when something gets tested.
5. Do not commit or push unless asked.

## Layout

    MercuryTest/        console tool and ALL of the real code
      Program.cs        settings, machine constants, JobWriter, test pattern, Sender, CLI
      Lbrn.cs           LightBurn .lbrn2 reader
      Converter.cs      layers/shapes -> pens -> job (shared by LightBurn and XPS inputs)
      Xps.cs            XPS printout reader (parked route, still works)
      pattern.json      settings (print server, DPI, test pattern, workspace)
    LaserSend/          Windows Forms window for dad; links MercuryTest/*.cs
    tools/render_job.py decode a .prn back into a summary and a picture
    docs/               notes: read these before changing behavior

## Build and run

    dotnet build lightburn-mercury.slnx

    cd MercuryTest
    dotnet run -- make                      # test pattern -> test-pattern.prn
    dotnet run -- convert file.lbrn2        # -> file.prn next to the input, prints the pen list
    dotnet run -- send file.prn             # SENDS TO THE LASER (rule 1)

    cd LaserSend
    dotnet run                              # the window (Windows only)

No NuGet packages. Keep it that way unless Chris agrees; it keeps the build
trivial on dad's PC and in sandboxes with no package feed.

## How to check a change

There are no unit tests yet. The working method so far:

1. Convert a file, then decode the result with the independent reader:
   `python tools/render_job.py file.prn file.png` (needs Pillow). The summary must
   say `bad 0`. Look at the picture.
2. Regression: `make` output must stay byte-identical unless you meant to change
   the format. Keep a copy of `test-pattern.prn` from before your change and
   compare.
3. The one real reference is the job captured from the old driver (Chris has it
   as `Big_Laser_Test_File.prn_`). Anything that contradicts it is wrong.

If you change the job format code, update `docs/job-format.md` in the same change
and keep its verified / code / inferred markers honest.

## Conventions

- .NET 10, nullable enabled, implicit usings, file-scoped namespaces.
- LaserSend compiles the same source files as MercuryTest (linked, not a class
  library). Windows Forms adds global usings for `System.Drawing` and
  `System.Windows.Forms`, so avoid type names in shared code that clash with them.
- Coordinates: LightBurn side is millimetres. Job side is pixels at the job DPI,
  top-left origin, Y down ("page pixels"). `JobWriter` adds the machine X offset.
- Errors the user can cause are `InvalidOperationException` (or
  `NotSupportedException` / `InvalidDataException` for files) with a message
  written for dad. The CLI and the window show the message as is.
- When input has something we do not handle, skip it and add a note to the
  report. Never guess silently.
- Comments explain why, in plain words.

## Working in a cloud sandbox

- Only .NET 8 is installable there. Build a temporary copy retargeted to
  `net8.0`; do not change the repo's target.
- Windows Forms cannot be built off Windows. `docs/testing.md` describes the
  stand-in compile that was used for `LaserSend/MainForm.cs`.

## Current state in one paragraph

Job format decoded and checked against one real captured job. Test pattern,
LPR/raw sender, LightBurn reader, XPS reader, and the LaserSend window are
written. Sender tested only against local stand-in servers. LightBurn reader
checked on real files from LightBurn 0.9 to 2.2. LaserSend has never been built
or run on Windows. Nothing has run on the laser. Next step is the on-site test
in `docs/testing.md`.
