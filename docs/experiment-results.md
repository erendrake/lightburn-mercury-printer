# Experiment results

What the laser did, one experiment at a time. What each experiment is for is in
[testing.md](testing.md#what-each-experiment-answers). What to run next is in
[backlog.md](backlog.md#at-the-laser).

## At a glance

| # | Experiment | Version | State | What we know |
|---|---|---|---|---|
| 1 | Find settings for a new material | 2 | Sent, no result | Sent 2026-12-19. Ask dad |
| 2 | The faintest mark | 1 | No run on record | |
| 3 | The laser at power 0 | Retired | Answered | Power 0 still burns |
| 4 | Does each outline get its own power? | 2 | Answered | Yes. A job with only lines runs too |
| 5 | Measuring sheet: edges, distance, round and square | 1 | No run on record | |
| 6 | Does going over it again burn deeper? | 1 | No run on record | |
| 7 | Does the air turn on? | 1 | No run on record | |
| 8 | How fine can it engrave? | 1 | No run on record | |
| 9 | Cutting through | 2 | Partly answered | Power 100 cuts 3 mm Baltic birch in one pass at speed 3 and below. The fastest speed that cuts is not found |
| 10 | How wide is the cut? | 1 | No run on record | |
| 11 | Same spot twice | 1 | No run on record | |
| 12 | Corners | 1 | No run on record | |
| 13 | Both ways or one way | 1 | No run on record | |
| 14 | Filling with lines at an angle | 2 | Sent, no result | Sent twice, 2026-12-19. Ask dad |
| 15 | Less room before each row | 1 | No run on record | |
| 16 | Rows spaced apart | 1 | No run on record | |
| 17 | Filling the other way | 1 | No run on record | |
| 18 | Can a job start where the head is? | 1 | No run on record | |
| 19 | Can a setting change partway through a job? | 3 | Answered | Yes after one square. Not safe in a bigger job: see 27 |
| 20 | A 17th setting | Retired | Answered | There is no usable 17th setting, and trying one spoils the jobs after it |
| 21 | Does the laser keep jobs in its memory? | 1 | No run on record | |
| 22 | Does the laser know shapes? | 1 | No run on record | |
| 23 | Gray ramp | Retired | Answered | 3D mode works. What a level is worth moved to 26 |
| 24 | A very large job | Retired | No run on record | Retired before it ran: it needed power 0 to be off |
| 25 | Stamp test | 2 | Sent, no result | Step 1 sent 2026-12-19. Ask dad. Step 2 has no run on record |
| 26 | Matching shades to ordinary squares | 2 | Partly answered | A level is likely a power of its own. Whether ordinary fills burn darker is open |
| 27 | Material test: every speed and power | 3 | Partly answered | Fills: a good chart for 3 mm birch. Outlines: power works, speed came out backwards |
| 28 | The same picture as shades and as dots | 2 | Partly answered | Both work. One run jumped 72 mm sideways, cause unknown |
| 29 | How far ahead does the laser read? | 1 | No run on record | |

## How to read and add to this page

**State** is one of these:

- **Answered**: the question has its answer.
- **Partly answered**: it ran, and something still needs another run.
- **Sent, no result**: it went to the laser and nobody wrote down what came out. "Sent" means the
  print server took it, not that it was run.
- **No run on record**: nothing says it ran.

**Verdict** starts with one of three words: **Confirmed**, **Likely** (fits, not proven) or
**Open**.

Results are mostly written up in an AI session, from what Chris says and dad's photos. In that session:

- **Get the facts first:** the day, version and step, the wood or cardboard and its thickness, whether the
  laser was restarted before it, any numbers changed in `experiments.json`, and what came out. Dad's
  Sent jobs folder shows what was sent and when.
- **Ask once for what is missing, in one go.** If nobody knows, write "not written down". Do not fill it in.
- **Say where it comes from:** "(Chris)" for what he said. A reading from a photo is a measurement, not a
  verdict. Only call it Confirmed when nothing else explains it.
- **Keep old runs.** Correct a wrong one with "corrected" and the date.
- **Then follow it through:** the status row in testing.md, and the open items in backlog.md.

To add a run: put a line in that experiment's Runs table, change its Answer and Open if they moved,
then its line in "At a glance". An experiment that runs for the first time gets a section, copied
from this:

    ## 7. Does the air turn on?

    **Question:** one sentence.

    **Answer:** what we know now, or "None yet."

    **Open:** what is still not known, or "Nothing."

    | Date | Version, step | Material and setup | What happened | Verdict |
    |---|---|---|---|---|

    Measurements and notes go under the table.

Dates are the day it ran. "Reported" means only the day we heard is known. Numbers are the
experiment's defaults unless the setup says otherwise. The version at a glance is the one in the code now;
the runs name the version that ran. Every run so far was at the bigger sizes from before D75. Darkness is measured from phone photos, so
compare it only within one photo. `ExperimentResultsPageTests` checks that this page and the
experiments in the code agree.

## 3. The laser at power 0

**Question:** does power 0 turn the laser off, so a job can show where work will land?

**Answer:** no. So a layer or job at power 0 is refused (D67), and 3 is retired.

**Open:** whether it keeps the power from before. Likely, not proven.

| Date | Version, step | Material and setup | What happened | Verdict |
|---|---|---|---|---|
| 2026-12-21 | 2, steps 1 and 2 | Cardboard. Sent 81 seconds apart, so a restart in between is unlikely but not ruled out | The power 0 rectangle is about as dark as the power 40 square | **Confirmed:** power 0 does not turn the laser off |

## 4. Does each outline get its own power?

**Question:** does a job with only line work start, and does each line setting keep its own power?

**Answer:** yes to both.

**Open:** nothing that matters. Step 2 was sent on 2026-12-19 and its result was not written down.

| Date | Version, step | Material and setup | What happened | Verdict |
|---|---|---|---|---|
| 2026-12-19 | 1, step 1 | Cardboard, straight after 20 | Wrong order: outline 1 dark with heavy corners, 2 corner ticks only, 3 to 5 rising (0.59, 0.00, 0.46, 0.58, 0.62). The panel showed speed 10.0% | **Likely:** 20 left every setting one place late, so 2 to 5 got 10, 25, 40 and 55 |
| 2026-12-19 | 1, step 1 | Clean cardboard, after a restart (assumed) | Faint to dark in drawing order | **Confirmed:** each setting has its own power on lines, a job with only lines runs, and a restart fixed the order (Chris, 2026-12-20) |

Speed 10 is the panel's 10.0% (confirmed).

This is also the check to run when settings come out wrong: laser off for 30 seconds, on again, then
step 1.

## 9. Cutting through

**Question:** which speed cuts 1/8 inch plywood at full power?

**Answer:** every default speed cuts 3 mm Baltic birch in one pass at power 100.

**Open:** the fastest speed that still cuts. Try 3, 4, 5, 6, 8, 10 and 12, but settle 27's speed
question first: speeds from about 10 up may all come out the same.

| Date | Version, step | Material and setup | What happened | Verdict |
|---|---|---|---|---|
| Reported 2026-12-23 | 1 | 3 mm Baltic birch, power 100, one pass, five 25 mm squares | All five dropped out by themselves. Clean holes, square corners, light browning on top | **Confirmed** (Chris) |

| Square | Speed % | mm/s, if 100% is 1067 (D48, not timed) | Cut through |
|---|---|---|---|
| 1 | 3 | 32 | Yes |
| 2 | 2 | 21 | Yes |
| 3 | 1.5 | 16 | Yes |
| 4 | 1 | 11 | Yes |
| 5 | 0.8 | 9 | Yes |

The lightest cut had the least burnt edges (Chris). Likely that is square 1; which one was not
written down.

Not measured yet: the pieces and holes. Hole minus piece is twice the cut width, and halfway between
the two should be 25.0 mm if the scale is right.

## 19. Can a setting change partway through a job?

**Question:** can new settings be sent after the line work has started?

**Answer:** yes after one square. In a bigger job new settings reach squares not drawn yet (27,
version 1, step 2), so settings go out once per job (D67).

**Open:** how many laser-off moves would make it safe. Experiment 29 asks.

| Date | Version, step | Material and setup | What happened | Verdict |
|---|---|---|---|---|
| 2026-12-19 | 1, step 1 | Cardboard | First square faint, second dark | **Confirmed:** a setting sent partway applies from the next cut. Likely the lone setting also moved the places again |
| 2026-12-19 | 1, step 2 | Cardboard, no restart (assumed) | Reversed: first dark, second faint | **Likely** step 1's shift |
| 2026-12-21 | 2, steps 1 and 2 | Cardboard, all 16 settings sent again | Faint then dark, both times | **Confirmed** for one square before the change |

Laser Send copies from before D66 can still send version 1. Do not run it.

## 20. A 17th setting

**Question:** can a job use more than 16 settings?

**Answer:** no, and trying shifts the settings of later jobs until a restart. Retired (D66).

**Open:** nothing.

| Date | Version, step | Material and setup | What happened | Verdict |
|---|---|---|---|---|
| 2026-12-19 | 1 | Cardboard | Both squares equally heavy (burn score 1.70 and 1.72), about 3 times the strongest outline in 4. No panel error reported | **Confirmed:** no usable 17th setting. Likely the 17th (power 90) landed in place 1 |

Laser Send copies from before D66 can still send it. Do not run it.

## 23. Gray ramp

**Question:** does the laser accept 3D mode, where each dot has its own level?

**Answer:** yes, and the level changes the burn. Retired (D66).

**Open:** what a level is worth. Experiment 26 asks.

| Date | Version, step | Material and setup | What happened | Verdict |
|---|---|---|---|---|
| 2026-12-19 | 1 | Pine, ten bands from level 0 to 99 at power 50. After 19 with no restart, so its settings may have been off | Band 1 blank, 2 faint, 3 to 10 burned: nearly one color, but deeper toward the end by feel. No alternating rows | **Confirmed:** 3D mode is accepted and levels change the burn |

## 26. Matching shades to ordinary squares

**Question:** what power does a 3D mode level give, next to ordinary fills on the same wood?

**Answer:** a level is likely a power of its own, not a share of the setting's power.

**Open:** whether an ordinary fill burns darker than the same level, or it was the grain. Run it again
on a clean piece, not turned between the steps.

| Date | Version, step | Material and setup | What happened | Verdict |
|---|---|---|---|---|
| 2026-12-21 | 1, steps 1 and 2 | Light plywood. The board was turned between the steps, so the grain runs differently | Fills darker than levels at every power but 10 | **Open:** fill or grain |

Levels against ordinary fills, darkness in percent:

| | Power 10 | Power 20 | Power 30 | Power 40 | Power 50 |
|---|---|---|---|---|---|
| Levels | 17 | 24 | 27 | 26 | 33 |
| Ordinary fills | 15 | 31 | 34 | 40 | 50 |

Levels here against levels in 27 step 1, same board, grain and speed 20, in percent. They match closely
though one job's setting was at twice the power, which is why a level is likely a power of its own:

| | Power 10 | Power 20 | Power 30 | Power 40 | Power 50 |
|---|---|---|---|---|---|
| Setting at power 50 | 20 | 27 | 34 | 33 | 43 |
| Setting at power 100 | 17 | 22 | 32 | 34 | 37 |

27 was burned on this board afterwards, so the later photo shows both.

## 27. Material test: every speed and power

**Question:** how dark is every speed and power, 10 to 90, filled and as outlines?

**Answer:** fills get lighter with speed and darker with power, as they should. Outlines get darker
with power, but speed came out backwards. Splitting the outlines into six jobs on one piece works.

**Open:** why faster outlines are darker, and how deep the filled squares are.

| Date | Version, step | Material and setup | What happened | Verdict |
|---|---|---|---|---|
| 2026-12-21 | 1, step 1 (filled) | Light plywood, probably 3 mm Baltic birch | All 81 squares in order, labels readable. Power 10 barely marks at speed 60 and up. Speed 10 is very dark, with heavy soot from about power 40 | **Confirmed:** works, a fair chart for that wood |
| 2026-12-21 | 1, step 2 (outlines) | The same board, new settings every 16 squares | Power 10 and 20 dark in several rows, 30 faint, the whole speed 30 row too light | **Likely:** new settings reach squares not drawn yet. Fixed in version 2 |
| 2026-12-22 | 2, steps 2 to 7 (outlines) | 3 mm Baltic birch, focused as for 9 | All 81 squares there, power rises to the right in every row. None cut through, not even power 90 at speed 10. Faster rows came out darker | **Confirmed:** six jobs line up on one piece, and speed came out backwards. The cause is open |
| Reported 2026-12-23 | 2, step 1 (filled) | 3 mm Baltic birch. The same job as version 1 | Lighter with speed, darker with power. None went through, but they "got quite deep" (Chris) | **Confirmed:** speed works on fills |

**Filled squares, version 2.** Darkness against the bare wood beside each square, in percent:

| Speed | Power 10 | Power 50 | Power 90 | Row average |
|---|---|---|---|---|
| 10 | 38 | 64 | 75 | 57 |
| 50 | -2 (no mark) | 27 | 32 | 24 |
| 90 | -10 (no mark) | 20 | 22 | 15 |

- Power 10 leaves no mark from speed 50 up, and only streaks at 30 and 40.
- Darker does not always mean more energy: power 40 at speed 20 is paler (13%) than power 30 (37%),
  probably because deep burns blow clean. Depth would show it better. It is not measured.
- Heavy soot blew toward the back from the speed 10 row, as the order of the rows expects.

**Outlines, version 2.** Darkness times width of the lines, at the middle of each side:

| Speed | Power 10 | Power 50 | Power 90 | Row average |
|---|---|---|---|---|
| 10 | 5.7 | 16.6 | 16.1 | 14.6 |
| 50 | 6.4 | 21.4 | 22.5 | 18.8 |
| 90 | 7.5 | 23.2 | 27.4 | 21.4 |

Speed 90 should have put in a ninth of what speed 10 did. The jobs, built again on 2026-12-23, are
right: each square has the speed and power on its label.

- Speed is not ignored on lines: 9 cut at speed 3 with nearly the same power.
- **Likely:** on 8 mm sides the head never reaches the speeds asked for. Lines darken toward every
  corner, and power 10 marked at every speed as an outline but not as a fill. An engraved row gets a
  run-up; an outline starts from a stop at each corner.
- Speed 90 was always the front row and burned first, so the outlines alone cannot tell speed from place.
  The fills had the same order and came out the right way round, though on another piece of wood.
- Chris does not think anyone changed the speed on the panel, but is not sure.

To settle it: step 8, slow lines, not run yet. One job on its own piece, boxes 20 mm wide and 10 mm deep (version 3), powers 40 and 100,
speeds 90, 10, 5, 3, 1, 10, 90 from front to back. Photograph the panel first.

Power 100 at speed 3 should drop out, as in 9; if not, something else changed. Both speed 90 rows
darker than the 10 rows: it is speed. Only the front one: it is the place. Both lighter: speed works on
20 mm sides. Judge the front and back lines.

**Outlines, version 1: what went wrong.** The settings went out 16 at a time. In each set the first 6
squares fit their own settings, and from the 7th on they fit the next set's. A change after square 6 fits the
measured darkness best, of all 17 places it could be. **Likely:** the laser reads ahead, and the new set
overwrites the places waiting squares will use. The slowest row burned dark where the next set had
power 0, which fits 3. So settings are sent once per job (D67).

## 28. The same picture as shades and as dots

**Question:** how does one picture compare as Grayscale and as dots?

**Answer:** both work.

**Open:** why one run jumped sideways, and how the two compare: there is no photo of a good dots run.

| Date | Version, step | Material and setup | What happened | Verdict |
|---|---|---|---|---|
| 2026-12-21 | 1, step 1 (shades) | A knotty softwood | Good. The light end of the strip and the light side of the ball are bare. Lines 0.3 mm wide stay apart, 0.2 mm fill in | **Confirmed:** works |
| 2026-12-21 | 1, step 2 (dots) | The same wood | 10.6 mm in from the back it jumped about 72 mm to the right and carried on. Dad did not touch it | **Open:** cause unknown |
| 2026-12-21 | 1, step 2 (dots) | Sent again | Ran fine. No photo yet | **Confirmed:** the job is not the cause |

**The jump: a lost move back.** Each engraved row starts where the last one ended. The jump measures
71.7 mm and the rows there are 71.5 mm wide (1408 px), so one missed `PR-1408,0;` would do exactly this.
Dad's Sent jobs folder has the copy that jumped and the one that did not: the same bytes, both sent on
the first try. Whether it was lost between the PC and the laser or in the laser is open. Any engraving
could do it. Note the time, file and place if it happens again. Until then, stay near long jobs.

## Visits

What was the same for every run that day.

| Date | Laser Send | Conditions |
|---|---|---|
| 2026-12-19 | 0.3.1 | Default numbers as far as is known. Order: 20, 4 step 1 twice, 19 step 1, 19 step 2, 23. Where 1, 4 step 2, 14 and 25 step 1 fell is not in these notes |
| 2026-12-21 | 0.4.0 (his send log) | Chris told dad to switch the laser off and on before every test, and he says he did |
| 2026-12-22 | Not written down | 27 version 2, steps 2 to 7. Chris ran a few more experiments and has not gone through them yet |

## Seen outside the experiments

- **Dinosaur picture** (2026-12-19, settings and restart not recorded). Came out well but very dark, with two sets of
  evenly spaced ticks just outside its left edge. **Open.** Chris thinks they were part of the job and
  will ask dad.
- **Dragon and phoenix.** A photo taken mid-run shows the wood clearly darker on one side of the row being
  engraved, which looks like a second pass over the first. The saved job is dots with 4 passes, not 3D
  mode (corrected 2026-12-23). **Likely:** a second pass burns darker. Experiment 6 asks.
