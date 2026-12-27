# Backlog

Every open thread, in one place. If it is not here, nobody is tracking it.

- One line or two per item. Details stay in the linked doc, PR or decision.
- An item has a short **name**, not a number, so two branches cannot pick the same one.
- Finished: delete the item. The result goes in [testing.md](testing.md), or
  [experiment-results.md](experiment-results.md) for an experiment, the reasoning in
  [decisions.md](decisions.md), and git keeps the rest.
- Decided against: move it to "Decided no" with the reason, so it is not proposed again.
- Order within a section is priority. Last full sweep: 2026-12-23.

## Now: waiting on Chris

- **Dec 22 visit.** 9 and 27 version 2 are written down. Chris ran a few more experiments that
  are not, so some items below may already be answered.
- **Simulator, PR #22.** Draft, CI green. Left: click Send in Laser Send with the simulator as
  the address, then put the real address back. Then merge or drop.
- **Fire wording.** Experiments 9, 10 and 27 step 8 need what to do if a flame keeps burning after Stop
  (`CuttingThroughExperiment.FireResponse`). They stay "only when Chris asks" until then.
- **Power ramp menu steps.** Experiment 12 needs the panel path from the Mercury manual
  (`CornersExperiment.PanelRampSteps`).

## At the laser

- **Smaller experiments (D75).** Watch the first one: does wood lined up with the corner still catch
  work that starts 10 mm in, and are 5 mm squares big enough for dad to judge?
- **Dragged experiments (D76).** Drag one to the middle of the table and measure where it burns.

In this order. What each experiment answers is in [testing.md](testing.md#experiments-d62).

- **Big send.** One of dad's jobs over 1 MB sends and runs. First real check of PR #19.
- **Speed on lines (27 step 8, slow lines).** 27's outlines came out darker at higher speeds. One job on
  3 mm Baltic birch settles it, with Chris there ([27, Open](experiment-results.md#27-material-test-every-speed-and-power)).
  Also: where between speeds 1 and 10 does it stop cutting? Needs "Fire wording".
- **Curves in longer pieces.** One word with round and straight letters, cut as lines on scrap, before and
  after D71. Do round letters now burn like straight ones?
- **Material test window.** Run the quick cut test and the quick engrave test (D72), then type a good
  square's numbers into LightBurn and see that it burns the same.
- **29, read-ahead.** On cardboard, after a restart. If it gives a number, the Material test's outlines can
  be one job in place of up to 7 (D73).
- **26 again.** Clean piece, not turned between the steps. Do ordinary fills burn darker than
  3D shades? It matters because a Grayscale picture puts every fill in that job in 3D mode.
- **9 again, faster.** After "Speed on lines": the default speeds all cut through. With Chris there. Needs "Fire wording".
- **Kerf.** Save a 20 mm square with a 5 mm hole and kerf set, compare with LightBurn's
  Preview, cut, measure (D69).
- **Front to back.** Same pattern both ways on scrap. Decides the `engraveOrder` default (D60).
- **Inner cuts first.** A nested part from a real file, against LightBurn's Preview (D61).
- **Speed scale.** Time the head: is 1067 mm/s really 100%? (D48)
- **25 step 2, sloped stamp.** On scrap wood first. The text still tells dad to wait for Chris.
- **Never run:** experiments 2, 5 to 8, 10 (after 9), 11 to 13, 15 to 18, 21 and 22. Pick by need, not to finish.

## Ask dad

- **Lost results.** How did 1, 4 step 2, 14 and 25 step 1 come out? All sent 2026-12-19.
- **Test_3mm.** Did it cut through? It ran about 26% faster than he asked. Which calendar
  cutout speed worked, 10 or 100 mm/s?
- **Why move the picture?** If it is to line up with the wood, that is "Show me where" below.
- **Stamps.** Does he make them often, and did the old software's come out well?
- **Photo plus lettering.** Does he ever put both in one drawing? See "26 again".
- **Dinosaur ticks, dragon passes.** Were the ticks in the drawing? Was the dragon two passes?

## Bugs and unknowns

- **Sideways jump.** An engraving moved 72 mm right partway, once. Not our job file: the same
  bytes ran clean. Watching for a second one; note the time, file and place.
- **Right edge run-up.** Engraved rows run past the artwork and nothing checks for room at the
  far right of the table.
- **No-release marker.** `=semver: none` (D63, CLAUDE.md) did not stop a normal merge in a GitVersion rehearsal,
  2026-12-26. A squash merge with it in the message did (PR #31). Fix the docs, or skip releases for `tests/**`.
- **Saved job `curve-forms` differs on Chris's Mac.** `GoldenJobTests` fails there on plain `main` (2026-12-26):
  a few curve points land a pixel or two off the stored job. Not looked into; maybe rounding differs by
  processor. Job bytes should be the same everywhere, so do not regenerate it to make it pass.
- **Slow print server test fails on Chris's Mac.** `RawTcpClientTests.A_slow_print_server_may_take_longer_than_the_limit_over_the_whole_job`
  fails every time there (2026-12-23): the send takes 1.6 s, too short for what it checks.
- **Checks no test covers.** Found by mutation testing: the test pattern's outline, sizes and
  origin checks (`TestPattern.Validate`), and a picture cut short (`PngDecoder`). Many small
  changes to `ImageRasterizer` also go unnoticed.
- **Redundant tests.** 24 could be deleted or merged, optional tidying: [the list](testing.md#tests-that-may-be-redundant).
- **"Nothing to do" hides why.** That error leaves out the notes that explain it.

## Build next

- **Share settings between layers.** Layers with the same speed and power, as sent, use one
  of the 16 settings. Agreed in principle, waiting for a yes to build.
- **See the window.** One sitting on Windows, nothing sent: Page list,
  progress bar, power 0 message, light mode, Experiments. Checklists are in testing.md.
- **Process sheet.** One page to keep by the laser, and a LightBurn template file for dad.
- **Stale docs.** testing.md still calls self-updating unseen, though dad's copy went from
  0.3.1 to 0.4.0. Test counts disagree between files.

## Ideas

- **Split into parts.** More than 16 different settings becomes "Part 1 of 2, leave the wood
  where it is". After "Share settings" and 27. No file of dad's has needed it.
- **Show me where.** Trace the job's outline with the beam off, using the move between cuts.
  Needs a cardboard test: power 0 does burn.
- **Stamp edges for LightBurn files.** Only experiment 25 can slope an edge today.
- **Air Assist from LightBurn.** The setting is not read. Wait for experiment 7.
- **Start where the head is.** For odd scraps. Wait for experiment 18.
- **Rotary.** Only if dad has the attachment.
- **Experiments in the CI smoke test.** Today it converts only the pattern and SimpleShale.
- **Retire the 32-bit PC.** After a trial period.

## Decided no

- **Moving the job in Laser Send.** The saved file would no longer match the burn (D67).
- **3D mode to get past 16 settings in LightBurn files.** (The Material test does use it, D72.) Fills may burn differently, and it does nothing for lines.
- **Changing settings partway through a job.** The laser mixes them up (D67). Experiment 29 may reopen it (D73).
- **Questions in the Experiments window.** Chris took them back out, 2026-12-21.
