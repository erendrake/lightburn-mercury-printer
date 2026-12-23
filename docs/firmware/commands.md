# The job language

What the laser does with each command. [../job-format.md](../job-format.md) says what a job of ours looks like, byte by
byte. This adds what is behind it. All from firmware 2.28 unless marked otherwise ([README.md](README.md)).

It is HP-GL, a pen plotter's language, with GCC's own `ESC` commands for engraving.

## Reading

- Lower case works. Spaces and extra `;` are skipped.
- `ESC %N` turns on **driver mode**. In it, an unknown command is skipped without a word. The first cut turns it off. From then on an
  unknown command shows "Command error", and the job goes on with the next one.
- A number out of range means the command is ignored. Extra numbers are ignored.
- Nothing checks a row's contents. There is no checksum anywhere.

## `ESC` commands

| Command | What it does |
|---|---|
| `ESC %N<name>` | Driver mode: the job's own settings count, not the panel's 16 setups. The name shows on the panel, 10 letters of it |
| `ESC %A` | Engraving with 1 bit a pixel |
| `ESC %D` | Engraving with 1 byte a pixel, 0 to 200. The byte is the power |
| `ESC %S` | Engraving with 4 bits a pixel, as a share of the pen's power. Never used by the driver we have |
| `ESC %E` | End of engraving. **Also sets the speed to 50%** until the next `SP` |
| `ESC *t<dpi>R` | The dot clock. 1000, 600, 500, 300 and 250 have their own; every other number gets the one for 200. Not compared with `SC` |
| `ESC *b1M` | Packed rows |
| `ESC *b<n>W` | One row, n bytes, at most 32,767 |
| `ESC *U<n>R`, `*U<n>V` | Pulse period for engraving and for lines. Ours: 200. See [power.md](power.md) |
| `ESC *M<n>F` | The longest pulse period the power ramp may use. Ours: 4300 |

## Rows

- A row burns during the `PR` after it. The sign of that `PR` alone sets the direction, so a leftward row must be sent backwards.
- Rows may come in any order. Nothing looks at Y, so front to back should work [2.28 likely].
- Unpacked, a row may have 30,363 bytes. The widest we can send is far below that.
- If a row holds less than it says, **leftover bytes of an earlier row burn**.

## Settings and pens

| Command | What it does |
|---|---|
| `VS<n>` | Speed in 0.1%, 1 to 1000. Goes in the next speed place at once |
| `FS<n>` | Power in percent. Goes in the next power place at once. Up to 500 is taken; over 100 makes no sense |
| `SP<n>` | Selects pen 1 to 16 and lifts it. This waits its turn in the queue, and is when the speed is looked up |
| `SP0`, `SP17` to `SP99` | Only lift the pen |
| `RS<mask>` | **The power ramp**, one bit a pen, bit 0 for pen 1. Only lines. Our notes had it as the air, from the driver's code. No command for the air was found |
| `PI` | Only shown on the screen |

## Lines and shapes

`PU`, `PD`, `PA`, `PR`, `SC` and `IP` do what HP-GL says. These draw by themselves. None has been tried on dad's laser (experiment 22).

| Command | Draws | Where the head ends |
|---|---|---|
| `CI<r>[,<degrees>]` | A circle round the head, in pieces of 5 degrees unless told otherwise. Send it with the pen **up** | The centre. With the pen down it burns its way there |
| `AA<x>,<y>,<sweep>` | An arc round a point | The end of the arc |
| `AR<dx>,<dy>,<sweep>` | The same, the point counted from the head | The end of the arc |
| `EA<x>,<y>`, `ER<dx>,<dy>` | A box from the head | Where it began |
| `EW<r>,<start>,<sweep>` | A wedge | Where it began |
| `BZ`, `BR` | Nothing: 2.28 does not have them | |

A circle is cut as straight pieces all the same, so it is no smoother than ours. The gain is a smaller job.

## Never send

| Command | Why |
|---|---|
| `OH` | Writes half values over the stored bed size |
| `PS` | Changes the limits of the work area |
| `RO` | Turns the axes |
| `DC` | Waits for a person at the panel |
| `PG<n>` with a number | Moves the head sideways |
| `SP100` and up | Reach internal codes |
| `OS` | Not understood |

## The edge

Work is cut off at the machine's limits, with "Graph was clipped" once a job, and the rest runs. The limits are wider than dad's
597 x 410 mm bed, so **the laser will not stop a job that runs off the wood**. Our own check does that.
