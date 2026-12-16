# CalcForth

A full Forth-2012 system for the [ClockworkPi PicoCalc](https://www.clockworkpi.com/picocalc),
for the Raspberry Pi Pico (RP2040), Pico 2 (RP2350) and Pico 2 W core boards.
It boots straight to an interactive Forth prompt on the PicoCalc's 320x320 screen
and keyboard, with an SD-card file system, a full-screen editor, graphics and
pictures, sound and music, video, the 8 MB PSRAM, serial ports, I2C, SPI and
PIO on the free pins and, on the Pico 2 W, Wi-Fi, the internet and Bluetooth.
A suite of programs comes with it, from a satellite tracker to a music
player, an e-book reader and a terminal for SSH, serial ports and Bluetooth.
The [website](https://prstoetzer.github.io/CalcForth/) has all the
documentation, a page a chapter, with an index of the words and a search
box.

![CalcForth screens](docs/img/gallery.png)

## Features

- **Forth-2012**: all of Core, Core Extensions, Block, Double-Number, Exception,
  Facility (+ext), File-Access (+ext), Floating-Point (+ext, IEEE double precision),
  Locals, Memory-Allocation, Programming-Tools, Search-Order and String word sets.
  It passes the Forth-2012 test suite and the floating-point tests (including
  `paranoia`) with no errors on the 32- and 64-bit host builds.
- **Fast**: token-threaded code with computed-goto dispatch, a cached top of stack,
  and a separate floating-point stack. 32-bit cells on the PicoCalc.
- **Console**: hardware-scrolled text console with three fonts (5x8, 6x12, 8x16:
  64, 53 or 40 columns), 16 colours, ANSI escape sequences, a blinking cursor,
  and a status line showing the number base, the top of the stack, the clock and
  the battery level. It can also be a VT100 (with xterm's additions), a VT52 or
  a dumb terminal, with UTF-8 and line drawing, for programs that talk to other
  computers.
- **Line editor** with history (Up/Down), Tab completion of word names,
  insert/overwrite, and the usual Ctrl keys.
- **Screen editor**: `EDIT file.fs` opens a full-screen editor with Forth syntax
  colouring, find, go-to-line, cut/copy/paste of lines; F5 saves and runs the file.
- **SD card**: FAT32/exFAT with long file names, directories, the File-Access word
  set, `INCLUDE`/`REQUIRE`, Forth blocks stored in a file, shell words
  (`LS CD PWD CAT CP MV RM MKDIR RMDIR DF`), and `DIR-OPEN`/`DIR-READ` for
  programs that read directories. `/forth/autoexec.fs` runs at start-up.
- **Graphics**: pixels, lines, rectangles, circles, ellipses, triangles (outline
  and filled), flood fill, bitmap blits and text anywhere on screen, in 16-bit
  colour; reading the screen back and saving it as a BMP file.
- **Pictures**: JPEG, PNG, GIF and BMP files drawn straight from the SD card,
  scaled to fit, a few rows at a time, so a photograph of any size can be shown.
- **Sound**: a 16-voice engine in 16-bit stereo on the PicoCalc's speakers:
  tones, a background Music Macro Language player (`PLAY`), notes on eight
  instruments and a drum kit, ProTracker MOD and MIDI files, and MP3 (on the
  RP2350) and WAV files played straight from the SD card.
- **Video**: AVI files with Motion-JPEG pictures and PCM sound, kept in step
  with the sound.
- **Hardware**: battery level and charging state, screen and keyboard backlights,
  power off, raw key state, GPIO, ADC (and capture by DMA at up to 500,000
  samples a second), 8 MB PSRAM, CPU temperature, and the keyboard
  controller's and the screen controller's own registers; with
  JackCarterSmith's keyboard BIOS, its battery-backed clock.
- **Both cores**: the sound engine mixes on the second core, so music and
  effects cost a program nothing and a busy moment does not stall them.
  Background jobs (`EVERY`, `AFTER`) run words at the moments CalcForth
  waits.
- **The SD card as a USB drive** on a computer, over the Pico's own USB
  port, beside the serial console (`USB-DRIVE`).
- **Pins and buses**: serial ports as files on any free pins (UART0, UART1, or
  made with PIO; one-wire for Icom's CI-V), I2C, SPI, PWM (servos too),
  counted edges and timed pulses, the watchdog, hardware random numbers, and
  the chips' PIO with an assembler for pioasm's syntax (whole `.pio` files
  from the SDK, and the RP2350's additions). `.PINS` shows every
  pin's use, and the manual has a table of every part of the PicoCalc and the
  words that reach it.
- **Settings kept in flash**, as MMBasic's `OPTION`: the processor's speed (48
  to 250 MHz, with a safe fallback if a chip cannot run that fast), the screen's
  bus, font and colours, the lights, the screen turning off, the volume, the
  serial ports, the time zone and a Bluetooth keyboard's layout.
- **Clock**: time zones with automatic daylight saving time (`S" America/New_York" TZ`,
  or any POSIX rule), UTC and local time, and on the Pico 2 W the clock set from
  the internet by NTP when Wi-Fi connects and every six hours after.
- **Safety nets**: stack over/underflow checks, Ctrl-C or Brk stops a runaway
  program, and a bad memory access gives error -9 instead of a crash.
- **Serial console**: everything is mirrored on the PicoCalc's USB-C serial port
  (115200 baud) and the Pico's own USB port, so you can also work from a computer.
  `tools/picocalc.py` sends and fetches files, runs Forth and takes
  screenshots from there (over Wi-Fi too), and `tools/picocalc_mcp.py` lets
  a coding assistant do the same.
- **File transfers**: XMODEM, YMODEM, ZMODEM and Kermit over the console's
  own link, any serial port, a network connection or a Bluetooth link, at the
  prompt (`RZ`, `SZ`...), in the Terminal and in Settings.
- **Updates from the PicoCalc**: the apps, libraries and books brought up to
  the newest release over Wi-Fi (only what changed, each file checked against
  its SHA-256) or from a zip on the card, and the new firmware fetched for
  the SD-card UF2 loader.
- **Networking** (Pico 2 W): `WIFI-SETUP` joins a network and remembers it;
  TCP and UDP connections behave like files (`READ-LINE`, `WRITE-LINE` ...);
  DNS, ping, HTTP and HTTPS (`HTTP-GET`, `CURL`, `WGET`, and `INCLUDE` straight
  from a URL), TLS with optional certificate checking, NTP, an SSH client
  (Ed25519, ECDSA and RSA host keys, AES-GCM and AES-CTR) with SFTP, an
  SFTP server, and a telnet console so you can use the PicoCalc from a
  computer over Wi-Fi. The apps library adds MQTT, email and language
  models (Ollama and OpenAI-style APIs).
- **Bluetooth** (Pico 2 W), Classic and Low Energy: serial links as files
  (SPP, the Nordic UART service, HM-10 modules), LE devices' characteristics
  by UUID, keyboards (in ten layouts) and gamepads, sound to headphones, and a
  Bluetooth console. Pairings are kept.
- **Compressed data**: `INFLATE` unpacks DEFLATE data, as in ZIP files and
  EPUB books.
- **Self-test**: `INCLUDE selftest.fs` exercises every word that can be checked
  without help and reports what passed and failed.

## Installing

Three firmware files are attached to each [release](../../releases/latest):

| File | Core board |
|---|---|
| `calcforth-pico.uf2` | Raspberry Pi Pico / Pico W (RP2040), no networking |
| `calcforth-pico2.uf2` | Raspberry Pi Pico 2 (RP2350); also runs on a Pico 2 W, without Wi-Fi |
| `calcforth-pico2w.uf2` | Raspberry Pi Pico 2 W (RP2350 with Wi-Fi), everything including networking and Bluetooth |

**With the SD-card boot loader** (the [UF2 loader](https://github.com/pelrun/uf2loader)
that ships on recent PicoCalc SD cards): copy `calcforth-pico.uf2` to the card's
`/pico1-apps` folder, or `calcforth-pico2.uf2` or `calcforth-pico2w.uf2` to
`/pico2-apps`, then choose it from the loader's menu.

**Directly**: hold the Pico's BOOTSEL button while connecting its USB port to a
computer, then copy the UF2 file to the `RPI-RP2` (or `RP2350`) drive that appears.
Once CalcForth is running, the word `BOOTSEL` restarts into this mode, so you can
update without opening the case.

## First steps

```forth
2 3 + .                     \ 5
: SQUARE  DUP * ;  7 SQUARE .  \ 49
WORDS                       \ list every word;  APROPOS LINE  finds some
SEE SQUARE                  \ decompile
RED COLOR 160 160 60 FILL-CIRCLE
S" T120 L8 CDEFGAB>C" PLAY  \ a scale, played in the background
HELP                        \ a short tour
```

On a Pico 2 W:

```forth
WIFI-SETUP                  \ pick a network, type the password, save it
.WIFI                       \ address, signal strength
PING example.com
CURL https://example.com/   \ show a page
-300 TIMEZONE .TIME         \ the clock was set from the internet
TELNET-ON                   \ now: telnet <address> from a computer
```

The `examples` folder has programs to copy to the SD card (for example to `/forth`):

| File | What it does |
|---|---|
| `mandel.fs` | the Mandelbrot set, fixed-point maths with a floating-point palette |
| `turtle.fs` | turtle graphics: `TREE-DEMO`, `SNOW-DEMO` (Koch snowflake) |
| `snake.fs` | the snake game, steered with the arrow keys |
| `clock.fs` | an analog clock |
| `music.fs` | tunes and sound effects |
| `files.fs` | reading and writing files, a `wc` clone |
| `bench.fs` | sieve, Fibonacci, floating-point and graphics benchmarks |
| `autoexec.fs` | a commented start-up file to customise |
| `weather.fs` | current weather from Open-Meteo over HTTPS (Pico 2 W) |
| `webserver.fs` | a web page served by the PicoCalc, with a form that writes on its screen (Pico 2 W) |
| `term.fs` | a telnet terminal for bulletin boards and other computers (Pico 2 W) |
| `selftest.fs` | checks the whole system and reports what passed and failed |
| `hello-net.fs` | a two-line file for trying `INCLUDE` from a URL (Pico 2 W) |

Load one with `INCLUDE mandel.fs`.

The `apps` folder has larger programs, a menu to run them from, and a
library of words for programs of your own ([apps](apps/README.md)). Copy it
into `/forth` on the SD card, then `INCLUDE apps/menu.fs` and `MENU`:

![The apps' home screen](apps/images/menu.png)

| | What is there |
|---|---|
| [SatTrack](apps/sattrack/README.md) | tracks amateur satellites from AMSAT's orbital data: where a satellite is and where to point an antenna, its passes, Doppler-corrected frequencies, what is in the sky, and a map with its footprint; your location as a Maidenhead grid square |
| [Radio](apps/radio/README.md) | a logbook (ADIF, dupes, POTA and SOTA activations, contest numbers), callsigns from cty.dat with QRZ.com lookups, the US band plan, HF propagation (MINIMUF, with solar data from NOAA), space weather, moonbounce, and on a Pico 2 W a DX cluster, POTA and SOTA spots, PSKReporter and APRS; antennas, SWR, L networks, power and dB, radio paths, RF exposure, locators and a Morse code trainer |
| [Tools](apps/tools/README.md) | scientific and programmer's calculators, graphs, an equation solver, statistics with curve fitting, units, dates, ASCII and Unicode tables, Ohm's law, resistors, SMD codes, reactance, coils, LC filters, the 555 timer and a Smith chart |
| [Games](apps/games/README.md) | Snake, Breakout, Lander, Blocks, 2048, Mines, Code breaker, Sudoku, chess, Reversi, Klondike, FreeCell, Spider, Blackjack, Hangman, a capitals quiz, and text adventures (a Z-machine for Infocom and Inform story files) |
| [Internet](apps/net/README.md) | on a Pico 2 W: the weather, news feeds, stock prices, Wikipedia, a web browser for text, Gopher, and a terminal for other computers over telnet and SSH |
| [Office](apps/office/README.md) | a text editor, a spreadsheet, a calendar and a to-do list |
| [Files](apps/files/README.md) | the folders and files on the SD card: view, edit, copy, rename, move and delete |
| [World](apps/world/README.md) | a world clock with the night side on a map, an atlas of the countries with their capitals and facts, the latest earthquakes, an almanac of the Sun and the Moon, and a star chart |
| [Media](apps/media/README.md) | a music player for MOD, MIDI, MP3 and WAV files, a piano that records MIDI files, a picture viewer, a drawing program, a video player, and an EPUB book reader |
| [Settings](apps/settings/README.md) | the processor's speed, the screen and its light, sound, the serial ports, the time zone and the clock, Wi-Fi, and what the PicoCalc has |

The [library](apps/lib/README.md) has words for dates, times and time
zones, the Sun and the Moon, satellite orbits (SGP4 and SDP4), AMSAT GP and
TLE data, passes and Doppler shift, Maidenhead grid squares, a world map,
HF propagation, callsigns (cty.dat and QRZ.com), screens, menus,
worksheets and a file browser, playing cards, UTF-8, HTML and JSON, ZIP
files, fetching from the web and talking to servers over TCP, and numbers
as text.

## Keys

| Key | At the prompt |
|---|---|
| Brk (Shift+Esc) or Ctrl-C | stop the running program |
| Up / Down (Ctrl-P / Ctrl-N) | previous / next line in the history |
| Left / Right, Home / End | move in the line (Ctrl-B, Ctrl-F, Ctrl-A, Ctrl-E) |
| Tab | complete a word name; press again for the next match |
| Del (Ctrl-D), Backspace | delete |
| Ctrl-U / Ctrl-K / Ctrl-W | delete to the start / to the end / the previous word |
| Esc | clear the line |
| Ins | toggle overwrite |
| Ctrl-L | clear the screen |

In the screen editor (`EDIT name`, `ED name`, or `EDIT` alone for the last file):

| Key | Action |
|---|---|
| F2 or Ctrl-S | save |
| F5 or Ctrl-R | save, leave the editor and `INCLUDE` the file |
| Esc, F10 or Ctrl-Q | leave (asks before discarding changes) |
| Ctrl-F, F3 | find, find next |
| Ctrl-G | go to a line |
| Ctrl-K / Ctrl-C / Ctrl-U | cut line / copy line / paste lines |
| Ctrl+Home, Ctrl+End | top / bottom of the file |
| F1 | help |

Hold any key while the PicoCalc starts to skip `autoexec.fs`.

## Memory

| | Pico (RP2040) | Pico 2 (RP2350) | Pico 2 W |
|---|---|---|---|
| Dictionary | 112 KB (92 KB free at start) | 256 KB | 192 KB (170 KB free) |
| `ALLOCATE` heap | 48 KB | 128 KB | 64 KB |
| PSRAM (via `PSRAM@` `>PSRAM` ...) | 8 MB | 8 MB | 8 MB |
| Stacks (cells) | data 512, return 512, float 64 | same | same |

On the Pico 2 W about 130 KB of RAM goes to the network stack and TLS, and
Bluetooth keeps 12 KB more, and takes more from the same heap while it is on.

`.FREE` shows what is left. `MARKER` and `FORGET` reclaim dictionary space.

## Documentation

[docs/MANUAL.md](docs/MANUAL.md) is the reference for everything beyond the
standard: screen, graphics, sound, files, networking, the PicoCalc hardware,
and the implementation details (cell size, error codes, limits). The apps
have a guide in each folder ([apps/README.md](apps/README.md) lists them),
and the Tools menu has a Forth tutor with lessons and tasks.

[docs/REPORTING.md](docs/REPORTING.md) says what to send when something goes
wrong on a PicoCalc, [docs/HARDWARE-CHECKLIST.md](docs/HARDWARE-CHECKLIST.md)
lists what only a PicoCalc can confirm, and
[docs/DEVELOPING.md](docs/DEVELOPING.md) is for working on CalcForth itself:
the source, the tests, adding words, and releases.

[Programming the PicoCalc in Forth](docs/book/README.md) is a tutorial book in
22 chapters: the Forth language from the first keystroke, then the PicoCalc's
console, graphics, keyboard, sound, files and hardware, and networking on the
Pico 2 W, with exercises and answers. Every example in it was run through
CalcForth, and the output it shows is the output CalcForth gave. `make book`
builds it as a PDF ([docs/book/pdf](docs/book/pdf/README.md)).

The book, the manual, the apps' guides and this README also come as EPUB
books, to read on the PicoCalc itself with the Books app (Media on the home
screen) or on any e-book reader. The release's `calcforth-apps.zip` has them
in its `books` folder: copy that folder to the top of the SD card, where the
Books app looks first. `make epub` makes them in `build/epub` (it needs
Python's `markdown` and `beautifulsoup4`).

## Building from source

You need the [Raspberry Pi Pico SDK](https://github.com/raspberrypi/pico-sdk) 2.x
with its submodules (`git submodule update --init` in the SDK: `tinyusb`, and
for the Pico 2 W `cyw43-driver`, `lwip`, `mbedtls` and `btstack`), CMake, an
`arm-none-eabi` GCC and Python 3 (BTstack's GATT compiler runs at build time).

```sh
export PICO_SDK_PATH=/path/to/pico-sdk
./build.sh          # builds all three boards into dist/
```

Or one board at a time:
`cmake -S . -B build/pico2w -DPICO_BOARD=pico2_w && cmake --build build/pico2w`.
`-DPICO_BOARD=pico_w` builds an experimental Pico W version with networking;
its RAM is tight for TLS, and it has not been tried.

### Host build and tests

The same Forth core builds as a Linux program, with a simulated PicoCalc screen that
can be saved as a PNG. It is handy for developing programs and for testing.

```sh
make host                           # build/host/calcforth
build/host/calcforth                # interactive, with line editing
build/host/calcforth -s shot.png prog.fs   # run a file, save the screen at exit
make test                           # Forth-2012 test suite, 32- and 64-bit cells,
                                    # the apps library checks (tests/apps),
                                    # typing ahead into a busy console (tests/paste.py)
                                    # and the terminal on a serial port
```

It plays no sound, though the sound engine runs at the PicoCalc's pace, and
it has four words of its own (`SCREENSHOT`, `SYSTEM`, `SOUND-RENDER`,
`LCD-BYTES`); the [manual](docs/MANUAL.md#the-host-build) lists them and
the program's options.

`make host-net` (with `PICO_SDK_PATH` set) builds the host version with the
network code, the same lwIP and mbedTLS as the firmware, on a Linux TAP
interface (run it as root). Wi-Fi is simulated: `WIFI-SCAN` finds three
networks, and `CalcLab` with the password `forth2012` connects, giving the
PicoCalc side 10.77.0.2 and the computer 10.77.0.1. `make test-net` runs the
network tests against local DNS, NTP, HTTP, HTTPS and echo servers on that link,
and the telnet and SSH tests against scripted servers (`tests/net/telnet_lab.py`
and `tests/net/ssh_lab.py`, which needs Python's `cryptography` package).

[docs/DEVELOPING.md](docs/DEVELOPING.md) lists the other suites: the book's
examples (`make test-book`), the sanitizers (`make check-asan`), fuzzing
(`make fuzz`) and the RP2040 firmware in an emulator (`make test-emu`).

## Status

CalcForth was developed without PicoCalc hardware to hand. What has been
checked where:

| Part | Host builds | Emulator (RP2040) | PicoCalc |
|---|---|---|---|
| Forth-2012 system | the test suite passes, 32 and 64 bits | boots, interprets over serial | boots (Pico 2 W) |
| Console, screen, graphics | screenshots compared | the LCD's SPI output renders | works (Pico 2 W) |
| Keyboard | | the controller modelled at the bus level | works (Pico 2 W); 1.2.3's fixes unconfirmed |
| SD card, files, `INFLATE` | checked, and fuzzed | no SD card | |
| Sound engine, MOD, MIDI, MP3, WAV | rendered and measured | PWM output at the right pitch; mixing on core 0 (no second core) | not yet heard; core 1 untried |
| Pictures, video, e-books | pixel by pixel, frame by frame, fuzzed | | |
| `OPTION` kept in flash | checked | checked, with the speed fallback | the RP2350's boot ROM path untried |
| Pins, buses, PIO | the Terminal on a pty | UARTs, I2C, SPI, PWM, edges, PIO programs pass | the RP2350's PIO additions untried |
| USB drive, custom BIOS clock, ADC capture | stand-ins only | | untried |
| Wi-Fi, TLS, HTTP, SSH, SFTP, MQTT, mail | against local servers (`host-net`) | | joins Wi-Fi (Pico 2 W) |
| Bluetooth | keyboard layouts unit-tested | | untried (compiles) |
| The apps | each driven by its checks | | |
| The self-test | passes | passes but the CPU temperature (not modelled) | please run it and report |

Notes:

- The Pico 2 W's first contact with a PicoCalc found three problems, fixed in
  1.2.0 following ClockworkPi's reference code; 1.2.3 then fixed a keyboard
  bus check that silenced the controller and requests that came faster than
  it can answer. The emulator models the controller's I2C at that level,
  including how it locks up after a bus error. The Pico 2 (without Wi-Fi)
  has not run anywhere.
- The emulator's DMA timers and PIO were corrected to match the chip (the
  timers had their period upside down; PIO ran every instruction in one step
  and did not join or flush FIFOs as the chip does); the patches are in
  `tests/emu`.
- The SSH client passes against a scripted server for each kind of key, key
  exchange and cipher, and its Ed25519 check against reference signatures;
  the SFTP server against OpenSSH's `sftp`.
- 1.3's USB drive, the second core's mixing, the custom BIOS's clock, ADC
  capture by DMA, Bluetooth keyboard layouts and rig control compile into
  the firmware and are tested on the host with stand-ins where that is
  possible, but only a PicoCalc can confirm them:
  [docs/HARDWARE-CHECKLIST.md](docs/HARDWARE-CHECKLIST.md) lists how. The
  custom BIOS's clock follows that BIOS's source of 2025, whose author has
  said its registers may change at its version 1.

Reports are very welcome ([docs/REPORTING.md](docs/REPORTING.md)).

## Licence

CalcForth is released under the MIT licence (see `LICENSE`). The console fonts are
derived from [Spleen](https://github.com/fcambus/spleen) by Frederic Cambus
(BSD 2-Clause, see `docs/LICENSE.spleen`). FatFs is by ChaN (BSD-style licence);
the build takes it from the copy inside the Pico SDK's TinyUSB library. The
Pico 2 W firmware also contains lwIP (BSD licence), Mbed TLS (Apache 2.0), and
the CYW43 driver and Wi-Fi chip firmware from the Pico SDK, which Raspberry Pi
licenses for use with its own microcontrollers only, and
[BTstack](https://github.com/bluekitchen/btstack) by BlueKitchen, which the
Pico SDK includes under Raspberry Pi's licence for use with its wireless
boards (the SDK's `src/rp2_common/pico_btstack/LICENSE.RP`). MP3 files are decoded with
[minimp3](https://github.com/lieff/minimp3) by lieff (public domain, CC0),
and the SSH client's Ed25519 arithmetic follows TweetNaCl (public domain).
