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
keys 1 to 9 and 0) choose a tile, Enter opens it, and Esc goes back to
Forth.
Most tiles open a menu of programs, where Up and Down choose and Enter runs
one; Esc goes back a step.

| Tile | What is in it |
|---|---|
| Satellites | [SatTrack](sattrack/README.md): where amateur satellites are, their passes, Doppler-corrected frequencies, the sky and a map |
| Radio | [radio programs](radio/README.md): a logbook (ADIF, POTA and SOTA, dupes), callsigns with QRZ.com lookups, the band plan, MUF, space weather and moonbounce, a DX cluster, POTA and SOTA spots, PSKReporter and APRS, and tools for antennas, feed lines, matching, power, paths and RF exposure |
| Tools | [calculators and tools](tools/README.md): scientific and programmer's calculators, graphs, an equation solver, statistics, units, dates, ASCII and Unicode tables, and electronics: resistors, SMD codes, reactance, coils, LC filters, the 555 and a Smith chart |
| Internet | [programs for a Pico 2 W](net/README.md): the weather, news feeds, stock prices, Wikipedia, a web browser for text, Gopher, and a terminal for other computers over telnet and SSH |
| Office | [a text editor, a spreadsheet, a calendar and a to-do list](office/README.md) |
| Files | [the files on the SD card](files/README.md): folders, viewing, editing, copying, renaming and deleting |
| World | [a world clock, an atlas](world/README.md) of the countries, their capitals and facts about them, earthquakes, an almanac of the Sun and the Moon, and a star chart |
| Games | [seventeen games](games/README.md): Snake, Breakout, Lander, Blocks, 2048, Mines, Code breaker, Sudoku, chess, Reversi, Klondike, FreeCell, Spider, Blackjack, Hangman, a capitals quiz, and text adventures (a Z-machine) |
| Media | [music, a piano, pictures, painting, videos and books](media/README.md): MOD, MIDI, MP3 and WAV files, the keyboard as a piano that records, JPEG, PNG, GIF and BMP pictures, a drawing program, Motion-JPEG videos, and EPUB books |
| Settings | [the PicoCalc's settings](settings/README.md): the processor's speed, the screen, sound, serial ports, the time zone and clock, Wi-Fi, and what the PicoCalc has |

**P** on the home screen makes the PicoCalc start with the menu: it adds
the line `INCLUDE apps/menu.fs  MENU` to `autoexec.fs` (keeping the file's
other lines), and P again takes it out. Hold any key while the PicoCalc
starts to skip `autoexec.fs` once.

Each folder's menu can also be used on its own (`INCLUDE apps/tools/tools.fs`
then `TOOLS`; `RADIO`, `GAMES`, `NET`, `OFFICE`, `WORLD`, `MEDIA` likewise), and so can each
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
| Dictionary | 112 KB, 95 KB free at start | 256 KB | 192 KB |
| SatTrack and its libraries | 82 KB, without the deep-space part | 103 KB | 103 KB |
| The tools' menu, then the largest tool | 34 KB, then 36 KB | the same | the same |
| The radio menu, then the logbook | 45 KB, then 35 KB, without QRZ.com | 45 KB, then 60 KB | the same as the Pico 2 |
| The games' menu, then the Z-machine | 20 KB, then 47 KB | the same | the same |
| The media menu, then the book reader | 22 KB, then 50 KB | the same | the same |
| Settings | 24 KB | the same | the same |
| The Internet menu and the web browser | | | 158 KB |

On a Pico the deep-space part of SGP4 (`lib/sdp4.fs`, 21 KB) is left out;
SatTrack's guide says what that means. The QRZ.com part of the logbook and
the callsign program is left out too, as a Pico has no Wi-Fi to reach it.
The Internet programs, and the radio programs that fetch spots, need a
Pico 2 W to fetch anything, and its 192 KB.

Some programs keep their data in the heap (`ALLOCATE`), which is 48 KB on
a Pico, 128 KB on a Pico 2 and 64 KB on a Pico 2 W: the logbook up to 1000
QSOs (32 KB), statistics up to 500 values, and the Z-machine a story's
dynamic memory and up to 32 KB of the rest of it, less when there is less
room.

Two things make this work, and are there for programs of your own (see
[the library](lib/README.md)): `lib/require.fs` makes `REQUIRE` load a
library again after a `MARKER` has forgotten it (CalcForth's own `REQUIRE`
remembers that a file was loaded even then), and a library that keeps memory
from the heap gives a word to free it, which the menus run before they
forget it.

## Where things come from

The apps use data and methods from others, each named in its folder's
guide: AMSAT's GP data (SatTrack); the CIA World Factbook, Natural Earth's
maps, the tz database and the Yale Bright Star Catalogue (World); the
Unicode Character Database (Tools); R. B. Rose's MINIMUF, as David L.
Mills wrote it in C (Radio); Tomasz Michniewski's simplified evaluation
tables (chess); the Windows FreeCell's numbering of its deals; and Graham
Nelson's Z-Machine Standards Document. AD1C's `cty.dat` and Z-machine
story files are not included: the guides say where to get them. What the
Internet and radio programs show comes from those services when you ask
(Open-Meteo, NOAA's Space Weather Prediction Center, the USGS, QRZ.com,
POTA, SOTAwatch, PSKReporter, APRS-IS, DX clusters and the sites you
visit), under their own terms.

## Testing

From the repository, `tests/apps/run.sh build/host32/calcforth` checks the
libraries on the Linux host build: the orbits, the Sun and the Moon against
the Python `sgp4` and PyEphem packages, time zones against the tz database,
and the text, JSON, MINIMUF and `REQUIRE` words, then the spreadsheet's
formulas. Then it checks the programs' own working: the tools' sums, the
games' rules (FreeCell's numbered deals, chess move generation against
the standard counts, Sudoku puzzles with one answer), the Z-machine with
two test stories that `tests/apps/zasm.py` assembles, and the radio
programs with a made-up `cty.dat` and made-up QRZ.com answers
(`tests/apps/data`). Then the sound engine, the pictures, the video
player, the settings, and the libraries the media programs read books and
folders with, on made-up files. `make test` runs it with the other tests.
