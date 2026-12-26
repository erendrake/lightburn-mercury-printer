# Ideas: a Raspberry Pi, G-code, and new firmware

**Speculation**, asked for by Chris on 2026-12-23. Nothing here is built or decided. Marks: see [README.md](README.md).

The question: could a Raspberry Pi with a parallel port take control of the laser, so that LightBurn drives it directly with G-code?

## Three ways, from easy to hard

| | What it takes | Laser stays stock? | Verdict |
|---|---|---|---|
| 1. A G-code translator | A Pi that LightBurn sees as a G-code laser. It writes the laser's own language to the parallel port | Yes | **Possible.** Worth trying on the simulator |
| 2. A new controller | A modern laser board driving the motors and the tube | No (D1) | Known to work on other machines. Weeks of wiring |
| 3. New firmware on the old board | Our own program in place of GCC's | No | Possible on paper. Not worth it |

## 1. The translator

    LightBurn -> G-code over the network -> Pi -> VS/FS/SP/PU/PD and rows -> parallel port -> laser

LightBurn can talk to GRBL-type controllers. The Pi would answer like one.

**Collected into jobs.** The Pi gathers one whole job, turns it into one of ours and sends it. The laser waits for START as today. This is Laser Send with
another front door: LightBurn's own Send button works, and nothing is less safe.

**Live, in single file mode.** The laser then runs a job of any size *while it arrives* [manual]. So the Pi could pass moves on as LightBurn makes them. The limits:

- **Nothing comes back.** LightBurn would see where the Pi thinks the head is.
- **It runs far ahead.** Hundreds of words wait in the queues, so Stop in LightBurn takes effect late. Only the panel stops it at once.
- **Settings are fixed at the start.** Changing them partway reaches earlier work ([jobs-and-memory.md](jobs-and-memory.md)). 16 pens, sent once, still hold.
- **Nobody presses START.** Anything that reaches the Pi burns. That takes away the one step where a person looks at the laser first. For
  dad's machine, that alone rules it out unless a real button is added.
- Engraving would have to be turned back from G-code into rows, or it would run at the 0.1 g of lines and be very slow.

What the port needs: the Pi's pins are 3.3 V and the laser's parallel port is 5 V, so level shifters or a USB printer adapter. Speed is no problem. The TRENDnet
box already does this part, so a first version needs no Pi at all: any computer can translate and send to the box.

## 2. A new controller

The motors are DC servos with encoders, not the stepper motors most hobby boards drive. Each needs a servo drive, and the laser, doors, focus, table and air need new
wiring. In return LightBurn works fully. Chris ruled this out in D1.

## 3. New firmware

A Pi on the parallel port would not control anything by itself: that port only brings bytes in. The program inside the laser would have to be replaced.

It would need to keep two motors in place 2500 times a second, time the pulses, watch the doors and the tube, and run the screen. Every chip on the board would have
to be worked out from GCC's code, with no drawing of the board. A mistake can crash the head, or leave the beam on. And without a copy of 1.42 there is
no way back. The one sensible first step would be reading 1.42 out of its Flash chips, which is worth having anyway.

## If we want to go on

1. A small program that takes LightBurn's G-code, saved to a file, and writes one of our jobs. Try it on the simulator.
2. Compare with what Laser Send already makes from the `.lbrn2` file. **If it is no better, stop here.** The gain is LightBurn's own Send button, and its own
   handling of fills and text.
3. Then the network part, in the collected form, still with START on the laser.
