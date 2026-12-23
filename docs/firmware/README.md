# How the laser works inside

What the Mercury's own firmware does with a job, for driving the laser and for understanding
its quirks. Written 2026-12-23.

| File | What it holds |
|---|---|
| [quirks.md](quirks.md) | **Start here.** The traps, what we do about each, and the tests that would settle the rest |
| [machine.md](machine.md) | The hardware: limits, sizes, memory, sensors, the hidden power-on key combinations |
| [commands.md](commands.md) | Every command that matters in a job, and which never to send |
| [jobs-and-memory.md](jobs-and-memory.md) | When a job counts as complete, memory modes, the read-ahead queues |
| [motion.md](motion.md) | Real speeds, acceleration, corners, how long a job takes |
| [power.md](power.md) | How power becomes laser pulses, the power ramp, gray levels, power 0 |
| [panel.md](panel.md) | What each key does and what each screen says |
| [versions.md](versions.md) | Firmware versions, what changed between them, and how 2.28 was read |
| [ideas.md](ideas.md) | Speculation: a Raspberry Pi, G-code, and new firmware |

## Read this first: it is the wrong version

Dad's laser runs **V1.42, copyright 2001**. What we could read is **V2.28, built 11 March 2010**.
No copy of 1.42 has been found. So everything here that comes from the firmware is a
strong hint about dad's laser, and not proof.

Each statement carries one of these:

| Mark | Meaning |
|---|---|
| **[seen]** | Seen on dad's laser: on wood, on the panel or in how a job ran |
| **[manual]** | In GCC's user or maintenance manual, which are from the years of dad's machine |
| **[2.28]** | Followed through the code of firmware 2.28 |
| **[2.28 likely]** | Read in 2.28, but some step of it was not followed to the end |
| **[guess]** | Our own idea |

When they disagree, trust them in that order. The simulator does the same (docs/simulator.md).

## Where 2.28 agrees with dad's laser

Reasons to think much of it carries over:

- Its queue sizes give 8 to 11 squares that pick up settings sent too late. The wood showed 10.
- It fills 16 setting places in a ring that is never reset between jobs. The wood showed that too.
- Its lines speed up so gently that small squares come out alike at speeds 10, 50 and 90. So they did.
- Its gray levels ignore the pen's power. So did the 3D test.
- Its screen for a waiting job matches dad's photo, column for column.

## Where it does not

- **Power 0.** 2.28 gives about 0.5%. Dad's laser burned about as dark as the line before.
- **Faster lines were a little darker** on the wood. Nothing in 2.28 does that.
- **The power ramp.** 2.28 would make small fast squares much weaker. They were not.
- **The numbers on the panel.** 2.28 would have shown other ones than the 65.0% and 40% in the photo of
  2026-12-23, if that photo shows the job we think it does.

GCC's firmware and the decompiled code are GCC's. They stay out of this repo. Chris has them in
`C:\Users\erend\source\mercury-firmware`. Addresses such as `0x16dfe` are places in that image.
