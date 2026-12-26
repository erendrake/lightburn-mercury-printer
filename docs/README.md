# Project notes

Written 2026-12-03, covering the work from late November 2026 to that date.

| File | What it holds |
|---|---|
| [backlog.md](backlog.md) | Every open thread: what waits on whom, what to test, what to build |
| [history.md](history.md) | What was done, in order, including the dead ends |
| [decisions.md](decisions.md) | Each decision, why it was made, what it costs |
| [old-driver.md](old-driver.md) | What the 32-bit GCC driver is, how it was decoded, and the "multiple power levels" bug |
| [job-format.md](job-format.md) | The laser's job format, with each item marked verified / code / inferred / open |
| [lightburn-file-format.md](lightburn-file-format.md) | What we know about `.lbrn2` and how the reader maps it to laser work |
| [architecture.md](architecture.md) | Code map, data flow, settings reference |
| [testing.md](testing.md) | What is and is not verified, how it was checked, the on-site test plan, open questions |
| [experiment-results.md](experiment-results.md) | What each experiment showed on the laser: state at a glance, then every run, verdict and measurement |
| [setup.md](setup.md) | Setting up the 64-bit PC and LightBurn, and dad's day-to-day process |
| [print-server.md](print-server.md) | The TRENDnet print server: queue name, reset, what to do when it dies, links to its manuals |
| [firmware/](firmware/README.md) | How the laser works inside, from GCC's firmware 2.28 and the manuals: quirks, commands, motion, power, memory, every key of the panel |
| [simulator.md](simulator.md) | The simulated laser: how to use it, what it knows, what it guesses, how to teach it |
| [handoff-bitmap-engraving.md](handoff-bitmap-engraving.md) | LightBurn images: dithers as ordinary engraving (built, D65); grayscale as depth via the driver's 3D mode (built, engraved) |

## The short version

- The laser is a GCC LaserPro Mercury (Mercury-1). Its Windows driver (v3.58,
  2007) is 32-bit only.
- Porting the driver is hard. Bypassing it is easy: the laser takes a simple
  text-based job (HP-GL style commands plus run-length coded bitmap rows) over a
  parallel port, and that port is already on the network through a TRENDnet
  print server.
- So: read the LightBurn project file, write the job ourselves, send it over the
  network. LightBurn's own layer settings (mode, power, speed, passes, order)
  drive everything.
- Status: jobs sent from the command line on a Mac have run on the laser
  (2026-12-08); the window sent its first jobs on 2026-12-19, from the Experiments
  window (D62): eight of its guided experiments had run by 2026-12-21. 1328 unit tests pass (Windows, 2026-12-21).
  testing.md has the details.

## Terms

- **Pen**: one of the laser's 16 setting slots (speed and power). A job's header
  sets all 16; `SP<n>;` switches between them. One LightBurn layer becomes one pen.
- **Engrave / raster / fill**: the head sweeps back and forth burning a bitmap.
- **Cut / vector / line**: the head follows an outline.
- **Page pixels**: job coordinates. Pixels at the job DPI, origin at the top left
  of the table, Y down.
- **Job / `.prn`**: the byte stream the laser accepts.
- **Capture**: the one real job we have from the old driver (CorelDRAW X8, Print
  to file, 2026-12-02). Chris keeps it as `Big_Laser_Test_File.prn_`.
