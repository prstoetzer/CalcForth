# CalcForth apps

Programs written in CalcForth, a menu to run them from, and the library of
words they are built from, for programs of your own.

![The menu](images/menu.png)

## The menu

At the `ok` prompt:

```forth
INCLUDE apps/menu.fs
MENU
```

The home screen has a tile for each kind of program. The arrows (or the
keys 1 to 6) choose a tile, Enter opens it, and Esc goes back to Forth.
Most tiles open a menu of programs, where Up and Down choose and Enter runs
one; Esc goes back a step.

| Tile | What is in it |
|---|---|
| Satellites | [SatTrack](sattrack/README.md): where amateur satellites are, their passes, Doppler-corrected frequencies, the sky and a map |
| Tools | [calculators and tools](tools/README.md): scientific and programmer's calculators, graphs, ASCII and Unicode tables, electronics, antennas, feed lines, radio paths, HF propagation (MINIMUF), locators and a Morse code trainer |
| Games | [eleven games](games/README.md): Snake, Breakout, Lander, Blocks, 2048, Mines, Code breaker, Reversi, Klondike, Blackjack and Hangman |
| Internet | [programs for a Pico 2 W](net/README.md): the weather, news feeds, stock prices, Wikipedia and a web browser for text |
| Office | [a text editor and a spreadsheet](office/README.md) |
| World | [a world clock and an atlas](world/README.md) of the countries, their capitals and facts about them |

**P** on the home screen makes the PicoCalc start with the menu: it adds
the line `INCLUDE apps/menu.fs  MENU` to `autoexec.fs` (keeping the file's
other lines), and P again takes it out. Hold any key while the PicoCalc
starts to skip `autoexec.fs` once.

Each folder's menu can also be used on its own (`INCLUDE apps/tools/tools.fs`
then `TOOLS`; `GAMES`, `NET`, `OFFICE`, `WORLD` likewise), and so can each
program (`INCLUDE apps/tools/ohm.fs` then `OHM`). The first lines of each
file say how.

## Installing

Copy this `apps` folder into the `forth` folder on the SD card, so that the
card has `/forth/apps/menu.fs`. CalcForth starts in `/forth`, and the files
load each other with paths that start at `apps/`, so use them from there
(`PWD` shows where you are; `CD /forth` goes back). The programs keep their
settings and files in their own folders.

## Memory

Each program is loaded from the SD card when it is chosen, and forgotten
when it ends, with the libraries it loaded; the home screen is forgotten
too while a program runs. The menu itself keeps 4 KB. So everything fits,
even on a Pico, though loading takes a moment.

| | Pico | Pico 2 | Pico 2 W |
|---|---|---|---|
| Dictionary | 112 KB, 99 KB free at start | 256 KB | 192 KB |
| SatTrack and its libraries | 82 KB, without the deep-space part | 103 KB | 103 KB |
| The tools' menu, then the largest tool | 43 KB, then 37 KB | the same | the same |
| The Internet menu and the web browser | | | 154 KB |

On a Pico the deep-space part of SGP4 (`lib/sdp4.fs`, 21 KB) is left out;
SatTrack's guide says what that means. The Internet programs need a Pico 2
W to fetch anything, and its 192 KB.

Two things make this work, and are there for programs of your own (see
[the library](lib/README.md)): `lib/require.fs` makes `REQUIRE` load a
library again after a `MARKER` has forgotten it (CalcForth's own `REQUIRE`
remembers that a file was loaded even then), and a library that keeps memory
from the heap gives a word to free it, which the menus run before they
forget it.

## Testing

From the repository, `tests/apps/run.sh build/host32/calcforth` checks the
libraries on the Linux host build: the orbits, the Sun and the Moon against
the Python `sgp4` and PyEphem packages, time zones against the tz database,
and the text, JSON, MINIMUF and `REQUIRE` words, then the spreadsheet's
formulas. `make test` runs it with the other tests.
