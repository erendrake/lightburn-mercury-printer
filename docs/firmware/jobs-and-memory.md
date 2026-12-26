# Jobs, memory and the queues

Marks: see [README.md](README.md).

## Memory mode

Set with FUNCTION, "Set memory buffer ?".

| | Multiple / 100 files | Single / 1 file | Single / No Repeat |
|---|---|---|---|
| A job runs | When START is pressed [seen] | As it arrives, once START has been pressed [manual] | The same |
| Size | Must fit in memory | Any [manual] | Any |
| Kept after | Until deleted or switched off | No, by the manual. 2.28 can repeat one that fitted | No |
| NEXT FILE, DEL FILE | Work | Do nothing [manual] | Do nothing |
| After switching on | Stopped | **Started** | **Started** |

Dad's must be in multiple file mode: his jobs wait for Start. **In single file mode nobody has to press Start**, so a job sent
from another room would burn right away. Leave it in multiple.

## When a job is complete

In multiple file mode the laser counts a job when the last four bytes are `;PG;` [2.28].

- Until then START says "Wait until at least one complete file is received".
- A job cut off on the way never appears, and **the next job is glued to its end** [2.28]. After a broken send, switch the laser off and on.
- A job that does not fit is cut off, and shows "Not a complete file due to out of memory".
- The 101st job is refused.

## Choosing and running

- START runs the chosen job from its first byte. Pressing it again runs it again.
- STOP drops everything waiting. The job cannot carry on, only start over. PAUSE and RESUME can.
- Right after a job is sent, START has always run that one [seen]. In 2.28 a new job does **not** take over when an older one is
  chosen. If both are true, dad's memory was empty each time. Look at the name before START.
- Jobs can arrive while one runs [manual].
- The head stays where a job leaves it. There is no trip home [2.28 likely]. A job that starts with a relative move starts from there.

## The queues, and why late settings go wrong

    job bytes -> reader -> 120 words -> planner -> 240 words -> motion -> 20 moves -> motors

| Thing | Words |
|---|---|
| Pen up or down | 1 |
| Selecting a pen | 2 |
| A move | 5 |

`VS` and `FS` do not queue. They change the 16 places the moment they are read, while up to 360 words of older work still wait. That work
then gets the new values: its **speed** when its `SP` comes out of the queue, its **power** when the move is handed to the motors.

One outlined square is 29 words, so 8 to 11 squares are caught [2.28]. On 2026-12-21 it was 10 [seen].

For engraving the reader is about 30 rows ahead, 1.5 mm at 500 DPI. New powers reach the last 20 rows, new speeds none.

Two ways round it, if settings ever must change inside a job: give each set pens of its own, or put 350 words of other work between.
Neither has been tried.
