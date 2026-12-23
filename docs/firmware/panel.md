# The panel

What each key does, from the user manual and firmware 2.28. Marks: see [README.md](README.md). The simulator's panel follows this page.

## Keys

| Key | Stopped | While a job runs | Paused |
|---|---|---|---|
| START/STOP | Runs the job on the screen. In single file mode: waits for a job and runs it as it comes | Stops for good. The next START begins again | The same |
| PAUSE | - | Beam off, the head waits, even partway along a line | - |
| RESUME | - | - | Carries on. Not while a number is being changed |
| NEXT FILE | The next job, and after the last the first. Shows the free memory | - | - |
| DEL FILE | Asks. **Pressing it again deletes.** ESC does not | - | - |
| SPEED, POWER | Changes one of the panel's own 16 setups. **Jobs from Laser Send do not use them** | - | **Changes the pen at work**, for the rest of the job |
| FUNCTION | The menu below. Each press is the next question | - | - |
| ENTER | Keeps a number or a choice | - | Keeps the number |
| ESC (the left arrow) | Leaves the menu or drops the change. Otherwise moves the head | - | Drops the change |
| Arrows | A number, a choice, or moving the head | - | The number |
| UP, DOWN | The table. They also stop AUTO FOCUS | - | - |
| AUTO FOCUS | The table comes up until the work touches the focus pin, then goes to focus | - | - |
| RED BEAM | The pointer on or off | not known | not known |

"-" is nothing. The table is [manual] except: moving the head with the arrows [2.28], and what does nothing while running [2.28 likely].

### Changing the speed or power of a running job [manual]

PAUSE, then SPEED or POWER, then the arrows, then **ENTER**, then RESUME.

- It changes the pen at work, not the others, and only for this run [2.28].
- Speed goes by 0.1% below 3% and by 1% above [2.28].
- Try power on scrap first: 2.28 burns at twice the number set this way ([quirks.md](quirks.md)).

## The FUNCTION menu [manual]

ENTER answers a question and goes to the next one. ESC leaves.

| Question | Choices, the usual one first | For us |
|---|---|---|
| Set memory buffer ? | Multiple/100 files, Single/1 file, Single/No Repeat | Leave on Multiple ([jobs-and-memory.md](jobs-and-memory.md)) |
| Z init/AF position ? | - | Table back to the last focus, or to where it was after switching on |
| Delete all files ? | Asks "Are you sure ?" | |
| Select lens ? | 2.0, 1.5, 2.5, 4.0 inch | Must match the lens, or AUTO FOCUS is wrong. Press AUTO FOCUS after a change |
| Set power ramp ? | Enable, Disable | Our jobs bring their own (`RS`) |
| Select unit ? | mm, inch | Only the screen |
| Set EOF alarm ? | Enable, Disable | A beep when a job ends |
| Tune (Autofocusing) ? | - | Corrects the focus height |
| Select setup #1-16 ? | 1 to 16 | For programs without GCC's driver. Not for us |
| Select baud rate ? | 57600, 9600, 19200, 38400 | Serial port only |
| Set Data bit/parity ? | 8 bits no parity, and five more | Serial port only |
| Select Language ? | English and others | |

Firmware 2.24 added "Set autofocusing ?" before the language. Dad's should not have it.

## The screen: 4 lines of 20 letters

A waiting job [seen, 2026-12-23]:

    File:#  1 Test_3mm-2
    Speed: 65.0%
    Power:  40% PPI:Auto
    DPI:  250 Copies   0

- The name: 10 letters.
- Speed and power: the **first ones in the job**, so pen 1's, whichever pen it uses [2.28].
- A speed from 10.0 to 99.9% loses its last digit: 23.4 shows as 23.0 [2.28].

Running [2.28]: the time in place of the name, and the speed and power of the pen at work. PAUSE shows at the bottom right. After it: STOP, how long
it took, and the free memory.

## Messages

| Message | What it means | What to do |
|---|---|---|
| Do setup or send at least one file... | Memory is empty | Send a job |
| Wait until at least one complete file is received | START with no complete job | Wait. If it stays, laser off and on, and send again |
| Graph was clipped | A line goes past the machine's limits. The rest was cut | Check where the drawing sits |
| Command error | Something in the job is not understood | Send it again. If it keeps coming with good jobs, the memory module may be bad [manual] |
| Not a complete file due to out of memory | The job did not fit | Delete jobs, send again |
| More than 100 files are not allowed | Memory full of jobs | Delete some |
| Laser tube temp high, wait 20 mins | Only seen in 2.28 | Wait |
| X (or Y) motor malfunction | The head could not follow: dirt, a tight belt, a cable, the motor | Laser off. Move the head by hand to feel for it |
| Laser malfunction | Only seen in 2.28 | Service |
