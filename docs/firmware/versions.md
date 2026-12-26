# Versions, and how 2.28 was read

## Two numbers that are easy to mix up

- **Driver** 3.58: the program on the old Windows PC. See [../old-driver.md](../old-driver.md).
- **Firmware**: the program inside the laser. Dad's is **1.42**, copyright 2001.

## What is known about newer firmware

From GCC's release notes on archived reseller pages, and a woodworking forum. There is nothing on what changed between 1.42 and 2.20.

| Version | Date | What changed |
|---|---|---|
| 1.42 | 2001 | Dad's |
| 2.20-01 | February 2004 | No more shift when a relative job is repeated from memory. The laser no longer stays on after the motion system crashes. A crash at the table's limit switch. Support for Deos tubes |
| 2.24 | September 2004 | "Set autofocusing ?" in the menu |
| 2.25 | - | Called stable on the forum |
| 2.27, 2.28 | 2010 | Separate builds for Synrad and Deos tubes. Trouble reported on Synrad |

**The second fix under 2.20 matters:** firmware before it, so perhaps dad's, could leave the laser on after a motion fault. Never leave it running alone.

A 2.24 file is attached to a post on the forum, and needs a login there. It has not been downloaded.

**We are not upgrading** (Chris, 2026-12-23; rule 3 in CLAUDE.md). There is no copy of 1.42 to go back to, and the wrong build for the tube could leave
the laser dead.

## Finding a copy of 1.42

It would settle most of what is marked [2.28] in these notes, and it is the way back if the laser's memory ever fails. Places to look, best first:

1. **The CD or floppy disks that came with the laser**, and any later ones from GCC or the dealer.
2. **The old 32-bit PC**: a folder for GCC, LaserPro or Mercury, a downloads folder, old email with attachments. Copy with a USB stick. That PC stays off
   the internet (rule 2 in CLAUDE.md).
3. The dealer who sold or serviced it.

What it may look like: a file of roughly 200 to 400 KB, or a zip of one, with "FM", "firmware", "Mercury" or "1.42" / "142" in the name. GCC's later ones are called
`L_FM_Mercury_m25_v2-24.zip` and `Firmware_Mercury-1_Deos_Ver_2.28_Deos-01`. A driver is not it: that has `.exe`, `.dll` or `.inf` files. When in doubt, keep a copy of
everything and look later.

**Only copy it. Do not open a loader program with the laser connected**, and do not hold RESUME while switching the laser on.

The last resort is reading the Flash chips on the main board with a chip reader. That means opening the laser, so it is Chris's decision.

## How 2.28 was read

Kept outside this repo, in `C:\Users\erend\source\mercury-firmware`: GCC's two images, the decompiled code, the Ghidra scripts, both
manuals, and the full notes with an address for each claim (`findings/`).

- The image is 324,674 bytes from offset 0x1f in the file. It loads at 0x5000 and starts at 0x5400. Motorola CPU32, big-endian.
- At start it copies code to RAM at 0x700400. Ghidra has to be shown that, or the motor and laser routines are missing.
- 1026 functions came out. 2 failed. The three laser interrupts and the motion interrupt were read by hand, because Ghidra stops inside them.
- The Deos and Synrad builds differ in 26 bytes.
- Check on the load address: with 0x5000, 3007 of 3382 calls land right after the end of another function. The next best address gives 222.

Places worth knowing:

| Address | What |
|---|---|
| 0x15fe6 | Picks the `ESC` command |
| 0x26fbe, 0x2700c | `VS`, `FS` |
| 0x2707c | `RS` |
| 0x1656e | Carries out the queue: pen changes, `ESC %E` (0x16df6) |
| 0x18cca | Makes a move for the motors, with its power (0x18f62) |
| 0x19600 | Speed setting to real speed |
| 0x7011b0 | The motion interrupt |
| 0x7024a8 | The power ramp |
| 0x7041d4 | Looks for `;PG;` |
