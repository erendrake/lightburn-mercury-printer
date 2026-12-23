# The print server (TRENDnet TEW-P1PG)

Written 2026-12-04 from TRENDnet's own FAQ, quick installation guide and
Windows 7 note for this model. Nothing here has been checked against dad's
actual unit yet. It is in the repo because the box is old (2006), TRENDnet's
pages may not stay up, and the box itself will not last forever.

## What it is and what it does here

A small box with a network connection on one side (RJ-45, plus 802.11g
wireless) and a parallel printer plug on the other. The laser's parallel port
is plugged into it. It makes the laser look like a network printer.

LaserSend talks to it with LPR, the same protocol the old Windows printer port
used: connect to port 515, name the queue, hand over the job as a file to be
passed through untouched. The box copies the bytes to the parallel port. It
does not understand the job.

Power: 5 V DC, 2.5 A adapter.

## The facts that matter

| What | Value | Where it comes from |
|---|---|---|
| Address on dad's network | `192.168.1.28` on 2026-12-08, given out by DHCP. It was expected at `192.168.1.43` | Its own status page. It moves until it is reserved in the router |
| Address after a factory reset | `192.168.0.1` | Quick installation guide |
| Setup page | Type the address into a web browser | FAQ |
| Password | None by default | Windows 7 note |
| Server name | `PS-xxxxxx` (six characters particular to the unit) | Quick installation guide |
| **Queue name for LPR** | **`PS-7270EE-P1`** on dad's unit (seen 2026-12-08, and it accepted jobs under that name). The general shape is `PS-xxxxxx-P1`; TRENDnet calls it the Port Name. Capital letters matter | Status page; FAQ |
| Where the queue name is shown | On dad's unit: the first page that opens (`StsSys.htm`), under Printer Status (LPT), as **Printer Name**. TRENDnet's FAQ says: click **System**, read **Port Name** | Status page, 2026-12-08; FAQ |
| LPR byte counting | Normally on. LaserSend always sends the job's length first, which is what this setting expects | FAQ |
| Status back from the printer | Not passed on. TRENDnet says its print servers do not relay printer status to the PC | FAQ |
| Parallel speed | Setup page, Configuration > System, Speed. TRENDnet's fix for garbage on parallel printers is to set it to Low | FAQ |

How dad gets the queue name: in LaserSend's Settings page, click **Find it for
me**. It reads the print server's setup pages and fills the name in. If it
finds nothing, do it by hand: open a web browser, type `192.168.1.43`, click
System, copy the Port Name into the Settings page exactly as shown. Either way,
click Check connection afterwards. The
check turns green only if a print server at that address accepts that queue
name. The name is also visible on the old 32-bit PC, in the printer's
properties on the Ports tab.

"No status back" also answers whether LaserSend can show the laser's progress:
not through this box. The laser's own panel is the only place that shows it.

## If the address is lost

TRENDnet's Windows program "PS-Utility" finds the box on the network and can
change its address. It is old software; TRENDnet published a Windows 7 version.
Simpler routes first: the router's list of connected devices, or a factory
reset (below), which puts it back at `192.168.0.1`.

## Factory reset

There is a reset button on the back. TRENDnet's instructions for this family
say to hold it for 15 seconds, after which the box answers at
`http://192.168.0.1` with no password. A PC has to be put on the 192.168.0.x
network for a moment to reach it and give it the right address again. After a
reset the queue name should be the same (it belongs to the unit), but check it.

## Wireless

It can join an 802.11g network, and TRENDnet's instructions only mention WEP
keys, which is security from 2006. Use the network cable. If it has to be
wireless, that is a reason to replace it.

Dad moved it from wireless to a cable around 2026-12-19. His send log shows it, though
the exact time is a guess from the log: up to that afternoon jobs went out at 11 to
27 KB/s, large ones broke, and the box stopped answering. Since 17:59 that day most go
at 70 KB/s or more, up to 1.5 MB, and none has failed (checked to 2026-12-21).

## What we do not know about this box

- Whether it listens on port 9100 (LaserSend's "Raw" method). The documents
  read do not mention it. LPR is the documented way.
- Whether a wrong queue name is refused at the first step. LaserSend's Check
  connection asks about a made-up name to find out, and falls back to the
  box's own web page if any name is accepted. To be seen on site.
- What its setup pages actually look like. "Find it for me" searches them for
  the name's shape without knowing which page holds it.

## When it dies

LaserSend needs one thing from whatever replaces it: a network address that
takes bytes and puts them on the laser's parallel port unchanged. Two kinds of
replacement do that:

1. **Another parallel print server that speaks LPR.** Any brand. Find its
   queue name in its own setup page and type the new address and queue name
   into LaserSend's Settings page. Nothing else changes.
2. **A print server or small computer that offers a raw port (9100).** For
   example a Raspberry Pi with a USB-to-parallel cable running a raw print
   daemon. In LaserSend's Settings choose Raw. Not tried.

Either way, send dad's captured job first (`mercury send` with
`tests/MercuryLaser.Tests/Fixtures/captured-job.bin`): the laser has already
accepted that exact job from the old driver, so it tests only the new box.

## TRENDnet's documents

These are TRENDnet's files and are linked, not copied. If you want them in the
repo for the day the links die, download them into `docs/vendor/`.

- FAQ: https://downloads.trendnet.com/F.A.Q/FAQ-TEW-P1PG.pdf
- Quick installation guide: https://downloads.trendnet.com/TEW-P1PG(B1)/Manual/EN_QIG_TEW-P1PG.pdf
- Windows 7 installation note (covers the reset procedure): https://downloads.trendnet.com/TEW-P1PG(B1)/Manual/TE100-P1P_TEW-P1PG_Win7_Instuction.pdf
- Data sheet: https://downloads.trendnet.com/tew-p1pg(b1)/datasheet/en_spec_tew-p1pg(b1.1r).pdf
- The full User's Guide was on the CD that came with the unit. A copy is
  viewable at https://manualmachine.com/trendnet/tewp1pg/434983-user-manual
  (not TRENDnet's site, so it may go first).

## Seen on dad's unit, 2026-12-08

Read from its status page (`http://192.168.1.28/StsSys.htm`, no password asked)
from Chris's Mac on dad's network. Only that one page was read.

| What | Value |
|---|---|
| Model | TEW-P1PG |
| Server name | `PS_LaserPro` (renamed at some point; not the `PS-xxxxxx` default) |
| Printer Name (the LPR queue) | `PS-7270EE-P1` |
| Firmware | 3.39 (2008-11-17) |
| Address | 192.168.1.28, by DHCP |
| Parallel speed | Low |
| Connection | Wireless then, with the Ethernet link shown as down. **On a cable since about 2026-12-19** (dad) |
| Printer status | On line, idle |

What happened when a job was sent with LPR (`mercury send` from the Mac):
- The page showed Printing, protocol LPR, the job's full size as spooled and a
  growing count passed on to the laser. A few seconds later it was idle again,
  with Total Print Jobs up by one.
- The laser's panel then listed the job (Chris). So the box passes our bytes
  through and the laser accepts them as a job. Whether the job runs correctly
  is a separate question, not answered yet.
- Five jobs went through that day. The fifth failed on the first try with
  "Could not reach 192.168.1.28 on port 515": the box did not answer pings
  either, for a minute or so, then came back at the same address without
  having restarted (its up time kept counting). The second try went through.
  It is on wireless, which is the likely cause. Nothing was delivered by the
  failed try. For dad that message means: wait a moment and click Send again.
- Still unknown: whether the box refuses a wrong queue name (Check connection
  was not tried), and whether it listens on port 9100.
