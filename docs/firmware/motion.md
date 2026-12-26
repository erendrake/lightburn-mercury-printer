# Motion

All from firmware 2.28 unless marked ([README.md](README.md)). The speeds and times assume the motors are updated 2500 times a second. That number was
not found in the code, but with it the top speed, the 3 g and the 0.1 g all come out as round numbers. Nobody has timed dad's laser.

`MotionPlanner` in the simulator does what this page says.

## Real speed for a setting

| Setting | By 10.67 mm/s a percent | Lines | Engraving |
|---|---|---|---|
| 1% | 10.7 | 5.2 | 15.6 |
| 2% | 21 | 10.6 | 15.6 |
| 3% | 32 | 16 | 15.6 |
| 5% | 53 | 38 | 27 |
| 10% | 107 | 92 | 86 |
| 20% | 213 | 200 | 192 |
| 50% | 534 | 524 | 522 |
| 100% | 1067 | 1050 | 1040 |

- From 3% up: `1.08 x tenths - 16` mm/s. So low settings are slower than they look, 14% at speed 10.
- Engraving goes in steps of 11.8 mm/s, about 1%.
- Lines below 3% use a slower mode, at about half what was asked. Experiment 9 cut 3 mm birch at settings 3 to 0.8, so really at about 16 to 4 mm/s.
- Laser Send shows the first column (D48). That is right to within 2% from 50% up.

## Speeding up

| | Acceleration | Distance to reach 50% | 100% |
|---|---|---|---|
| Engraving | 3 g | 5 mm | 18 mm |
| Lines, and travel with the laser off | **0.1 g** | 140 mm | 560 mm |

A move starts and stops at 15.6 mm/s, not from nothing.

The fastest a line gets, from stop to stop, is `sqrt(243 + 981 x (length - 0.6))` mm/s:

| Line | Top speed | Settings above this do nothing |
|---|---|---|
| 8 mm | 86 mm/s | 9.5% |
| 20 mm | 138 mm/s | 14% |
| 100 mm | 313 mm/s | 30% |
| 300 mm | 542 mm/s | 52% |

Travel goes at 50% at most, so across a small drawing it is the 0.1 g that costs the time.

Engraving has its run-up built into each row by the driver, and by us. The laser adds none. If the run-up were too short, the ends of the rows would
burn darker.

## Corners

- A turn of more than 30 degrees is a full stop.
- Below that the head goes through at `15.6 + 293 / degrees` mm/s: 45 mm/s at 10 degrees, 162 at 2.
- It looks only one line ahead, so it must also be able to stop within the next line alone. That is what makes curves slow:

| Pieces of | Highest speed through a curve |
|---|---|
| 0.25 mm | 24 mm/s |
| 0.5 mm | 32 mm/s |
| 1 mm | 45 mm/s |
| 2 mm | 63 mm/s |

- At a stop the head waits 1.6 ms, or 9.6 ms at a slight turn. The laser probably stays on [2.28 likely].

## How long a job takes

An engraved row costs its length at speed, plus the run-up, plus about 67 ms of standing and stepping [2.28 likely]. At 500 DPI that is 34 seconds an inch before
the head has gone anywhere. So for small engravings, fewer rows (a lower DPI) saves more time than a higher speed.
