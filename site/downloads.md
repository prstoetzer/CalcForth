---
title: Downloads
description: The firmware for each core board, the apps and the books, the self-test and the book as a PDF, from CalcForth's latest release.
---
# Downloads

CalcForth {{version}} is the latest release. The files below come from it,
on GitHub; its [release page](https://github.com/prstoetzer/CalcForth/releases/latest)
has the notes, and [the list of releases](https://github.com/prstoetzer/CalcForth/releases)
the older ones. [Get started](start.html) says how to put the firmware on
the PicoCalc.

## The firmware

One file for each kind of core board, the Pico in the PicoCalc's slot.

| File | For |
|---|---|
| [calcforth-pico2w.uf2](https://github.com/prstoetzer/CalcForth/releases/latest/download/calcforth-pico2w.uf2) | the Raspberry Pi Pico 2 W: everything, with Wi-Fi, the internet and Bluetooth |
| [calcforth-pico2.uf2](https://github.com/prstoetzer/CalcForth/releases/latest/download/calcforth-pico2.uf2) | the Raspberry Pi Pico 2: everything but the network (it also runs on a Pico 2 W, without Wi-Fi) |
| [calcforth-pico.uf2](https://github.com/prstoetzer/CalcForth/releases/latest/download/calcforth-pico.uf2) | the Raspberry Pi Pico, or a Pico W: no networking |

## The apps and the books

| File | What it is |
|---|---|
| [calcforth-apps.zip](https://github.com/prstoetzer/CalcForth/releases/latest/download/calcforth-apps.zip) | the apps and their library, and the documentation as EPUB books: its `apps` folder goes into `/forth` on the SD card, and its `books` folder at the top of the card, where the Books app looks first |
| [programming-the-picocalc-in-forth.pdf](https://github.com/prstoetzer/CalcForth/releases/latest/download/programming-the-picocalc-in-forth.pdf) | the [book](../docs/book/README.md) as a PDF, to print or to read on a computer |
| [selftest.fs](https://github.com/prstoetzer/CalcForth/releases/latest/download/selftest.fs) | the self-test: copy it to the top of the card and type `INCLUDE selftest.fs`; it checks every word that can be checked without help |

## Checking the files

[SHA256SUMS](https://github.com/prstoetzer/CalcForth/releases/latest/download/SHA256SUMS)
lists each file's SHA-256, for `sha256sum -c SHA256SUMS` in the folder the
files are in. `calcforth-manifest.txt`, also in the release, is for the
PicoCalc: the updater in **Settings** reads it to see what has changed.

## The source

CalcForth is free software under the [MIT licence](licence.html). The
source is on [GitHub](https://github.com/prstoetzer/CalcForth), and
[Developers](../docs/DEVELOPING.md) says how to build the firmware and the
host build for Linux, which runs the same Forth with a simulated PicoCalc
screen.
