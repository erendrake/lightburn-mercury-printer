# Power

Marks: see [README.md](README.md).

## From percent to beam

The laser is always at full strength and is switched on and off very fast. The power setting is the share of the time it is on.
With the `ESC *U200` every job sends, one period is 200 ticks, and the beam is on for `2 x power - 1` of them, at least 1 [2.28]:

| Power | 0 | 1 | 10 | 50 | 100 |
|---|---|---|---|---|---|
| On | 0.5% | 0.5% | 9.5% | 49.5% | 99.5% |

How many periods there are a second is set by the electronics and was not found.

## Power 0

- On dad's laser it burned about as dark as the line before it [seen]. **Never use it as "off".**
- 2.28 gives 0.5%, so it does not explain that.
- A possible reason [guess]: 2.28 treats 0 as a special case. Without that, the sum for 0 is minus one, which wraps round to a huge
  number and is cut to **full power**. An older firmware may lack the special case. Test 3 in [quirks.md](quirks.md) would tell.

## Lines and the power ramp

At one power, a slow head burns deeper. So corners and the ends of lines come out darker [seen].

The power ramp is there to stop that: it stretches the pulse period when the head is slower than the setting, so every millimetre
gets the same [manual, 2.28]. It works only

- in lines, never in engraving
- at speed 3% or more
- for pens whose bit is on in the job's `RS`. A job without `RS` uses the panel's "Set power ramp ?".

**Our jobs, like the driver's, send `RS65535`: on for all pens.** So the panel's setting should not matter for them.

But the wood says it was not working. With the ramp, an 8 mm square at speed 90 should be about 8 times weaker than at speed 10, because
the head never gets near 90. On 2026-12-22 it was a little darker, and the corners were dark. Either 1.42 has another ramp, or `RS` is something else
there. The simulator has a switch for it, off.

If a later test shows the ramp can be turned on, small fast outlines will need much more power than they do now.

## Engraving

- 1 bit a pixel: the pen's power, at a fixed rate whatever the speed.
- 3D mode: each pixel brings its own power, 0 (off) to 200. The pen's power is not used [seen, 2.28].
- Power is not corrected for speed. The run-up sees to it that the speed is even.

## When the beam goes off

| When | What the firmware does | Mark |
|---|---|---|
| STOP | Shuts the beam at once | [2.28] |
| PAUSE | Shuts it when the pause gets through the queue, so a few moves may still finish | [2.28 likely] |
| A motor falls behind | Power down to 0.5%, then the fault screen | [2.28] |
| Door open | 0.5%, and for 2 seconds after closing | [2.28 likely] |

For the door, trust the switches in the machine and not this table ([quirks.md](quirks.md)).

## The first moment of a line

At each pen-down 2.28 resets the pulse to "on for the whole period", opens the beam, and loads the pen's own power one motor tick later. So a
line starts with about 0.4 ms at full power, whatever its power [2.28 likely].

- No command avoids it. `ESC *U<n>V` sets the on-time and the period together, so every value gives 100%.
- It comes once for each pen-up, not for each `PD`.
- Engraved rows do not have it: their power is loaded before the beam opens.
- It is small: about 17% more in the first 0.2 mm of a line at power 20, speed 9.4. The slow start of the line does far more, and so does the
  slow stop at the other end.

On 2026-12-23 Chris reported holes along two **adjacent** sides of a grid of short lines, all drawn back to front and left to right [seen]. So one end of
each line burned harder than the other. 2.28 does not explain that. Which end it was is not known yet.
