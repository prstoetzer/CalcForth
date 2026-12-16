---
title: Get started
description: Choose the firmware for your Pico, put it on the PicoCalc, type the first lines of Forth, learn the keys, and copy the apps to the SD card.
---
# Get started

CalcForth runs on the ClockworkPi PicoCalc with a Raspberry Pi Pico, Pico 2
or Pico 2 W as its core board. Putting it on takes a few minutes: choose the
firmware file for your board, load it, then copy the apps to the SD card if
you want them. The [downloads](downloads.html) page has every file of the
latest release.

{{include README.md#installing}}

{{include README.md#first-steps}}

## Installing the apps

{{include apps/README.md#installing body}}

The release's [calcforth-apps.zip](downloads.html#the-apps-and-the-books)
has the folder, and the EPUB books in a `books` folder, which goes at the
top of the card. Once the apps are there, **Settings**, then **Files and
updates**, brings them up to date from the PicoCalc itself: over Wi-Fi on a
Pico 2 W, or from a newer zip copied to the card on any PicoCalc.

{{include README.md#keys}}

{{include README.md#memory}}

## Where next

- [Programming the PicoCalc in Forth](../docs/book/README.md) teaches the
  language from the first number on the stack, then the screen, the
  keyboard, sound, files, the hardware and the network, with exercises.
- The [Forth tutor](../apps/tools/README.md#forth-tutor) in the Tools menu
  does the same on the PicoCalc, a page at a time, and checks the tasks.
- The [manual](../docs/MANUAL.md) has every word CalcForth adds to the
  standard, and the [word index](words.html) finds one quickly.
- [Questions](faq.html) answers the usual ones, and the
  [apps' guides](../apps/README.md) say what each program does.
