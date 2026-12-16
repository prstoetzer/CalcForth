---
title: Questions
description: Which file to choose, keeping CalcForth up to date, memory, the standard, working from a computer, stopping a program, and reporting a problem.
---
# Questions

## Which file do I need?

The one for the core board in your PicoCalc: `calcforth-pico2w.uf2` for a
Pico 2 W, `calcforth-pico2.uf2` for a Pico 2, and `calcforth-pico.uf2` for
a Pico or a Pico W. Only the Pico 2 W has the network and Bluetooth; on a
Pico W, CalcForth runs without them. The [downloads](downloads.html) page
has the three.

## Does it replace the PicoCalc's other firmware?

Not with the SD-card boot loader that recent PicoCalc cards come with:
CalcForth is then one of the programs on the card, chosen from the
loader's menu, and the others stay there to choose instead. Copied to the
Pico itself, with BOOTSEL held, it takes the place of what was there until
you copy another. Either way the files on the SD card stay as they are.

## Has it been tried on a PicoCalc?

On a Pico 2 W: it starts, the screen and the keyboard work, and it joins
Wi-Fi. CalcForth was developed without a PicoCalc to hand, so much of the
rest has run only on the host builds and in an emulator. [Status](status.html)
says what has been checked where, and the
[hardware checklist](../docs/HARDWARE-CHECKLIST.md) lists what only a
PicoCalc can confirm. Reports of what works, and of what does not, are
very welcome.

## How do I put the apps on the SD card?

Unzip the release's `calcforth-apps.zip` and copy its `apps` folder into
the `forth` folder on the card, so that the card has
`/forth/apps/menu.fs`. Then `INCLUDE apps/menu.fs` and `MENU` open the
home screen; **P** there makes the PicoCalc start with it.

## How do I keep it up to date?

From **Settings**, **Files and updates**. On a Pico 2 W, **Check for
updates** asks GitHub what the newest release changed: **A** then puts in
the new apps, libraries and books, only the files that changed, and **F**
fetches the newest firmware for the SD-card boot loader. On any PicoCalc,
copy a newer `calcforth-apps.zip` to the card and choose **Update from a
zip on the card**. **Undo the last update** puts back what it replaced.

## How much room is there for my programs?

On a Pico, 92 KB of the dictionary is free at the start; a Pico 2 has a
256 KB dictionary, and a Pico 2 W 170 KB free. Each also has a heap for
`ALLOCATE` and 8 MB of PSRAM. `.FREE` shows what is left, and `MARKER`
and `FORGET` give space back. The [memory](start.html#memory) table has
the details.

## Is it standard Forth?

Yes: CalcForth is a Forth-2012 system, with the word sets that
[What it does](index.html#features) lists, and it passes the standard's
test suite and the floating-point tests on the 32- and 64-bit host
builds. What you learn from a book on Forth works here. The words CalcForth
adds for the PicoCalc are in the [manual](../docs/MANUAL.md), and the
[word index](words.html) lists them.

## Can I use it from a computer?

Everything on the screen also goes to the PicoCalc's USB-C serial port at
115200 baud, and to the Pico's own USB port, so a terminal program on a
computer can type at the prompt. `tools/picocalc.py` sends and fetches
files, runs Forth and takes pictures of the screen from there, over Wi-Fi
too, and `tools/picocalc_mcp.py` lets a coding assistant do the same. On a
Pico 2 W, `TELNET-ON` opens a console over the network, and **Share
files** puts the card in a web browser and on SFTP. `USB-DRIVE` makes the
card a drive on the computer. Chapter 22 of the
[book](../docs/book/README.md#22-working-from-a-computer) goes through it.

## A program will not stop. What do I do?

Press Brk (Shift and Esc) or Ctrl-C: that stops whatever is running and
comes back to the prompt. If `autoexec.fs` starts something you do not
want, hold any key while the PicoCalc starts, and it is left out once.

## Can I try it without a PicoCalc?

Yes, on Linux: the host build runs the same Forth with a simulated
PicoCalc screen, which it can save as a picture. Everything in the first
two parts of the [book](../docs/book/README.md) runs on it, and
[Developers](../docs/DEVELOPING.md) says how to build it.

## Something went wrong. How do I tell you?

[Reporting a problem](../docs/REPORTING.md) lists what helps: the first
line CalcForth prints, the keyboard's BIOS, what you did and what
happened, and the self-test's log. Open an issue on
[GitHub](https://github.com/prstoetzer/CalcForth/issues) with them.
