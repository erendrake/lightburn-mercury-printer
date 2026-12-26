# The machine

Marks: see [README.md](README.md). Dad's is an L-50: 50 W, bed measured at 597 x 410 mm (decisions D54, D56).

| Thing | Value | Mark |
|---|---|---|
| Laser | Sealed CO2 tube, 25 to 120 W by model. Two makes of tube, Synrad and Deos, each with its own firmware build in 2.28 | [manual, 2.28] |
| Work area | 635 x 458 mm | [manual]. Dad's measures 597 x 410 [seen] |
| Travel before the switch offsets | 688 x 464.75 mm | [2.28]. The real limit is this less two settings in the laser's own memory |
| Drive | DC servo motors with encoders, on belts | [manual] |
| Smallest step the motors see | X 1/3000 inch, Y 0.005 mm | [2.28 likely] |
| Top speed | 42 inch/s (1067 mm/s) | [manual]. 2.28 works out at 1040 to 1050 |
| Resolutions | 200, 250, 300, 500, 600, 1000 DPI | [manual]. 2.28 also takes 2000 |
| Pens | 16, each with a speed of 0.1 to 100% and a power of 0 to 100% | [seen, manual] |
| Memory | 16 MB, can be 64. For jobs: 16,162,816 bytes of the 16 MB | [manual, 2.28] |
| Jobs in memory | 100 | [manual, 2.28] |
| Lenses | 1.5, 2.0 (standard), 2.5 and 4.0 inch | [manual] |
| Connections | Parallel port and serial port (9600 to 57600 baud) | [manual] |
| Processor | Motorola 68000 family (CPU32) | [2.28] |

## What it can and cannot sense

- Home switches for X and Y, the focus pin, the ends of the table's travel, the doors, and in 2.28 the tube's
  temperature. Half a second of "too hot" pauses the job by itself [2.28 likely].
- Motor position, all the time. If the head falls too far behind, it stops with "X motor malfunction".
- **Not** the material, the lens fitted, whether the beam comes out, or whether the air is on.
- It tells the computer nothing. There is no way for Laser Send to know that a job ran.

## Switching on

1. The start-up text, 2 seconds [seen, 2.28].
2. "Initializing, Please wait". The head finds the X switch, then the Y switch. The table goes down about 50 mm
   so that nothing is hit [manual].
3. In multiple file mode it is stopped and waits. In single file mode it is started and **runs the next job
   that arrives** [manual].

This is the only time it goes home by itself [2.28 likely].

## Keys held while switching on

For service. Not simulated.

| Keys | What it does | Mark |
|---|---|---|
| RESUME | Starts the firmware loader. **Do not.** We have no copy of 1.42 to put back | noted on 2026-12-23 |
| START/STOP + PAUSE | Hidden diagnostics: memory, switches, encoders, motors, serial port, **and firing the laser** | [manual] |
| ENTER + START | Sets the origin: move the red dot to the inner corner of the rulers with the arrows, then ENTER, then restart | [manual] |

The last one matters if the main board is ever changed. The new board does not know the bed's edges, and homes in
the wrong place until this is done. Doing it by accident moves every job.
