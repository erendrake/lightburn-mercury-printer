# Quirks, and what to do about them

The marks are explained in [README.md](README.md).

## Rules for a job

| Rule | Why | Who sees to it |
|---|---|---|
| Send all 16 `VS`/`FS` pairs, always | The laser fills 16 places in a ring that carries on into the next job. One extra puts every later job a place off, until it is switched off [seen, 2.28] | `SettingsBlockCheck` |
| Never send a speed of 0 or over 100% | `VS0` is refused and takes no place, but its `FS` does. Speeds and powers then slip against each other, also in later jobs [2.28] | `PenSetting` keeps to 0.1 to 100 |
| Never select a pen at power 0 | It burns [seen] | `ZeroPowerCheck` |
| Settings only at the start of a job | New ones reach work the laser has read but not drawn: about 10 small squares [seen, 2.28] | Only experiments do otherwise |
| Engrave first, cut after | A cut ends the laser's driver mode. Rows after it would probably be refused [2.28 likely] | `JobWriter` |
| End with exactly `;PG;` | Without it the job is never listed, and the next one is glued to its end [2.28] | `JobWriter` |
| Stick to 200, 250, 300, 500, 600 and 1000 DPI | Any other number gets the dot timing of 200 [2.28] | `MercuryMachine.DpiChoices` |
| Follow each row with one plain `PR<width>,0;` | Rows and moves are matched by counting. A `PR0,0;`, or a `PR` with two pairs, puts later rows on the wrong moves [2.28] | `JobWriter` |
| Always send `ESC *U200R;` with gray rows | At another value every eighth pixel is burned differently [2.28] | `JobWriter` |

## Surprises

**A line's speed setting often does not matter.** Lines speed up at only 0.1 g. On an 8 mm side the head
never passes about 86 mm/s, so everything from about 10% up is the same movement [2.28, and the wood fits].
For small shapes, set the depth with power, or go below 10%.

**Short lines and corners burn darker.** The head is slow there and the power stays the same [seen, 2.28].

**Curves are slow.** Made of 0.5 mm pieces, a curve runs at about 30 mm/s whatever the setting [2.28]. Longer
pieces run faster, so ours are now as long as the shape allows (D71).

**Cuts below 3% are slower than they say.** They run at about half the speed asked for: 2% is near 1% [2.28].
Engraving goes no slower than 3%.

**Lines straight after engraving may run at 50%.** The end of the engraving sets the speed to 50%, and only
selecting a pen changes it back. The old driver, and so our writer, sends no `SP` when the first line uses the
pen of the last fill [2.28]. See "Open", 1.

**3D shades ignore the pen's power.** The shade is the power [seen, 2.28]. Our converter already multiplies.

**A job can jump sideways without an error.** One byte lost inside a row makes the laser skip the move back, and
everything after it lands one row width to the side. That fits experiment 28: rows of 71.5 mm, a jump of
71.7 mm, and nothing wrong when sent again [2.28 for the mechanism; that it was the cause is likely]. It points at the link to
the laser, not at the job. Rows carry no checksum, so the laser cannot notice.

**Changing the power during a pause may be risky.** In 2.28 the number is stored doubled, so 50 or more burns at full
power [2.28]. It looks like a mistake and may not be in 1.42. Try it on scrap first.

**Do not count on the firmware when the door is open.** In 2.28 it only turns the power down to about 0.5%, and 3D
engraving can undo that [2.28 likely]. What makes it safe is the door switches, which cut
the laser off by themselves unless someone has bridged them [manual].

**"Command error" and "Graph was clipped" can mean bad memory.** GCC's maintenance manual says to change the
memory module when they come up with good jobs [manual].

## Open: what would settle it

None of these has been run. Each one sends to the laser, so only when Chris asks.

| # | Question | Test |
|---|---|---|
| 1 | Do lines after a fill with the same pen run at 50%? | A fill and a 200 mm line with one pen at speed 5, and the same line with another pen at the same settings. Compare how dark they are |
| 2 | Does `RS` switch the power ramp, or the air? | Two 8 mm squares at speed 90 and equal power, one pen's `RS` bit off. With the ramp they differ about 7 times. Listen for the air too |
| 3 | What does power 0 burn like? | A power 0 line beside lines at 40 and 100, one speed. As dark as 100 means a sum that wraps round. As dark as the line before means the old power stays |
| 4 | Is the motion model right? | Time a job with a stopwatch. 1 inch of 500 DPI engraving should spend over 30 seconds standing still between rows |
| 5 | Does the laser draw circles? | Experiment 22. For 2.28 the circle should be sent as `PU;CI<r>;`. Ours sends `PD;CI<r>;`, which also burns a line to the centre |

## Changes to our own code this suggests

Not made. They change what is sent, so they are Chris's to decide.

1. **Send `SP<pen>;` after `ESC %E;` every time.** By 2.28 it cures the 50% speed. It departs from the captured job
   byte for byte, so `CapturedJobTests` would have to allow it.
2. **Send the circle probe with the pen up** (experiment 22).
3. **Rename `AirWhileEngraving` and reword experiment 7**, if test 2 shows that `RS` is the power ramp.
