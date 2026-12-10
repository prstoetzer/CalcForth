# Changes

## 1.2.4

1.2.4 adds words for reading directories, and is the first release with
the apps: a menu of programs on the SD card, and a library of words for
programs of your own.

New:

- `DIR-OPEN`, `DIR-READ`, `DIR-INFO` and `DIR-CLOSE` read a directory's
  names, sizes and dates from a program, as `READ-LINE` reads a file's
  lines (docs/MANUAL.md, section 6). The Files program uses them, the
  self-test checks them, and the book's Chapter 13 shows them at work,
  with two new exercises.
- The book's last appendix introduces the apps.
- `make book` typesets the tutorial book as a PDF, with contents, page
  references between the exercises and the answers, and highlighted
  listings (docs/book/pdf).
- The `apps` folder, for programs larger than the examples, and a library
  of words for programs of your own (apps/lib): dates and times, the Sun and
  the Moon, SGP4 and SDP4 satellite orbits, AMSAT GP data and TLE files
  (with downloading on a Pico 2 W), passes and Doppler shift, Maidenhead
  grid squares, a world map, and a string builder. `tests/apps` checks them
  against the Python sgp4 and PyEphem packages; `make test` runs it.
- SatTrack (apps/sattrack), an amateur-satellite tracker: where a satellite
  is and where to point an antenna, its passes with a plot and a pointing
  table, the next pass of every satellite, the sky, a map with footprints,
  Doppler-corrected frequencies, favourites, and looking ahead in time. It
  uses AMSAT's GP data, from the SD card or downloaded on a Pico 2 W.
- A menu for all the apps (`INCLUDE apps/menu.fs` then `MENU`): a home
  screen with a tile for each kind of program, and a menu of programs in
  each. Each program is loaded when chosen and forgotten when it ends, the
  home screen too while a program runs, so everything fits on a Pico. P
  makes the PicoCalc start with the menu, with a line in `autoexec.fs`.
- Radio programs (apps/radio): a logbook kept as ADIF, with each call's
  country, zones and beam heading, dupes, POTA and SOTA activations,
  contest numbers, QRZ.com lookups and ADIF files to upload; callsigns from
  AD1C's cty.dat (not included: copy it, or download it on a Pico 2 W),
  with QRZ.com's XML service for the station's record; the US band plan by
  licence class; HF propagation by MINIMUF 3.5, with the solar flux,
  sunspot number and K index from NOAA; space weather; moonbounce (the
  Moon for two stations, Doppler, path loss, polarisation); on a Pico 2 W
  a DX cluster by telnet, POTA and SOTA spots, PSKReporter and APRS-IS, on
  maps; antennas, SWR and coax, L networks, power and dB, radio paths, RF
  exposure by the FCC's rules, locators and a Morse code trainer; and My
  station, the callsign, grid square and logins they share.
- Tools (apps/tools): scientific and programmer's calculators, graphs, an
  equation solver (polynomials, f(x) = 0, linear equations), statistics
  with five kinds of curve fit and CSV files, units, dates, ASCII and
  Unicode tables, Ohm's law, resistors, SMD codes, reactance, coils, LC
  filters (Butterworth and Chebyshev), the 555 timer and a Smith chart.
- Games (apps/games): Snake, Breakout, Lander, Blocks, 2048, Mines, Code
  breaker, Sudoku (puzzles made on the PicoCalc, with one answer each),
  chess against the PicoCalc, Reversi, Klondike, FreeCell (with the Windows
  game's numbered deals), Spider, Blackjack, Hangman, a capitals quiz, and
  a Z-machine for Infocom's and Inform's text adventures (versions 3, 4, 5,
  7 and 8; no story files are included), with best scores.
- Internet programs for the Pico 2 W (apps/net): the weather from
  Open-Meteo, news from RSS and Atom feeds, stock prices and charts, a
  Wikipedia reader, a web browser for text in the manner of Lynx, and a
  Gopher client.
- Office programs (apps/office): a text editor, a spreadsheet with
  formulas, saved as CSV, a calendar and a to-do list (todo.txt).
- Files (apps/files): the folders and files on the SD card, to view, edit,
  copy, rename, move and delete.
- World programs (apps/world): a world clock with the night side on a map,
  an atlas of 252 countries and territories with facts from the CIA World
  Factbook, earthquakes from the USGS, an almanac of the Sun and the Moon,
  and a star chart from the Yale Bright Star Catalogue.
- Libraries for them (apps/lib): screens, lists and menus, worksheets, SI
  prefixes, text and UTF-8, HTML, XML and JSON (with big JSON files read a
  piece at a time), fetching from the web, lines over TCP, time zones
  (POSIX rules), seven-segment digits, files used last, MINIMUF, your
  station's settings, cty.dat and QRZ.com, places typed in, playing cards,
  and a `REQUIRE` that a `MARKER` undoes (`require.fs`). The world map can
  show part of the world, the night side, great-circle paths and more
  detailed lines. `tests/apps` checks the libraries, the spreadsheet's
  formulas, the tools' and games' working, the Z-machine with two test
  stories its own small assembler makes, and the radio programs with
  made-up data.

## 1.2.3

1.2.1 and 1.2.2 were test builds; 1.2.3 includes their fixes.

Fixed:

- The keyboard stopped working on a Pico 2 W with 1.2.0, and the start-up
  screen said "Keyboard controller not responding". 1.2.0 checked the
  keyboard bus at start-up before configuring its pins. The RP2350 leaves a
  pin's input switched off until it is configured, so the bus looked stuck
  low, and CalcForth sent its "bus clear" sequence, which ends with a START
  followed at once by a STOP. The keyboard controller's I2C library (ST's HAL
  for the STM32F1) treats that as a bus error and holds its I2C in reset. The
  controller then answers nothing until it restarts: after 2.5 s of silence
  with BIOS 1.6 or later, only when the PicoCalc is switched off with an
  older BIOS. CalcForth now configures the pins first, as ClockworkPi's
  drivers do, and touches the bus outside the I2C block only to free a bus
  that it really finds held low: nine clock pulses, so the controller can
  finish its byte, then a STOP made without a START before it.
- The keyboard controller refused about a third of CalcForth's requests,
  and did not answer at all for the first seconds after start-up. It refuses
  a transfer that starts too soon after the last one. CalcForth asked again
  10 ms after an answer, at once after a key, and at once after a refusal;
  it now leaves at least 16 ms between any two transfers, as ClockworkPi's
  PicoMite does, and up to 48 ms after a refused request. The controller
  also refuses about one read in thirty, however long the pause before it;
  such a read is tried again on its own, up to six times, without slowing
  the pace, so a key the controller has already taken from its queue is
  not lost. The key queue is read about 27 times a second.
- Each keyboard transfer now runs as the Pico SDK's own transfers do, and
  the next one starts only once the last has ended with its STOP. A
  transfer that does not end is stopped with the I2C block's own abort,
  never by resetting the block in the middle of a byte. `REBOOT`, `BOOTSEL`
  and a crash let a transfer that is under way finish first.

New:

- `.KBD` reports how the conversation with the keyboard controller is going:
  whether it answers, its BIOS version, requests and reads made and refused,
  the quiet times after which transfers were refused and accepted, the
  present pace, timeouts, garbled answers and the state of the bus lines.
- A PSRAM transfer runs with interrupts off. If the PSRAM's state machine
  ever stopped, CalcForth would wait for it for ever and freeze solid. A
  transfer that takes longer than 100 ms (it normally takes about 6 us) now
  switches PSRAM off instead, and `.PSRAM` says why.
- `BIOS-VERSION` asks for the battery level first, so that an answer left
  over from an earlier request cannot pass for "before 1.6".
- `examples/selftest.fs` stopped at its first question ("Press Y within 10
  seconds") with "interpreting a compile-only word" unless `ST-ASK` was
  defined: it used `[CHAR]` outside a definition.
- If the controller does not answer at start-up, CalcForth says to switch
  the PicoCalc off and on, which restarts it.

## 1.2.0

New:

- Time zones with daylight saving time: `S" America/New_York" TZ`, or any
  POSIX rule such as `S" EST5EDT,M3.2.0,M11.1.0" TZ`. About 60 common zone
  names are built in. `.TIME` shows the zone's abbreviation, and `TZ@`,
  `UTC-TIME&DATE`, `.UTC` and `CLOCK-SET?` are new. The zone is kept across
  `REBOOT`. `TIMEZONE` still sets a fixed offset.
- NTP (Pico 2 W) now sets the clock to within a few milliseconds, using the
  server's timestamps and the round trip; it checks again every six hours,
  and after a failure tries again in one, two, four ... minutes. `.NTP`
  reports the last sync, how far it moved the clock and when the next is due;
  `NTP-SERVER@` returns the server in use.
- `examples/selftest.fs` exercises every word that can be checked without
  help, from the stack to the network, puts back what it changes, and reports
  what passed and failed.
- `.PSRAM` says what start-up found: size, chip ID, SPI clock and read delay,
  or why there is no PSRAM.
- A terminal opening the Pico's USB serial port is greeted, so the console no
  longer looks dead until a key is pressed. Serial input understands UTF-8.

Fixed, after the first reports from a real PicoCalc with a Pico 2 W:

- PSRAM was not found. The driver clocked the chip at about 62 MHz through a
  fractional divider, which jitters on the RP2350, and read each bit at a fixed
  point. It now runs at about 20 MHz from a whole divider, measures at
  start-up how late the chip's answers arrive (from its ID, or failing that a
  write and read back), lines reads up accordingly, checks itself with a data
  test, and keeps every transfer within the chip's 8 us refresh limit.
- The keyboard controller's registers (battery, backlights, `BIOS-VERSION`,
  power-off) gave no readings. ClockworkPi's own code waits 16 ms between
  asking for a register and reading the answer; CalcForth read back at once.
  It now asks, waits and reads, checks that the answer belongs to the
  question and asks again if not, and waits longer before giving up.
- `BIOS-VERSION` returns 16 for BIOS 1.6, 17 for 1.7, and 0 for versions before
  1.6, which do not report a version.
- Stray characters could appear at start-up and while Wi-Fi joined: noise on
  the USB-C serial line (whose USB chip is unpowered without a cable), or a
  garbled reply from the keyboard controller, was taken as typing. The serial
  input now has a pull-up and ignores bytes with framing errors and bytes that
  are not UTF-8, and keyboard events are only accepted with a valid state and
  a key code the keyboard can send.
- "Keyboard controller not responding" no longer appears at start-up when the
  controller is merely slow to answer: CalcForth keeps asking for up to two
  seconds, and still picks the controller up if it answers later.
- A restart in the middle of a keyboard read (`REBOOT`, `BOOTSEL`, a crash)
  could leave the controller holding the I2C bus; CalcForth now frees it.
- After a crash restart, the clock no longer goes back to the time it was
  last set: it is saved just before the restart.
- `SET-TIME` rejects impossible times (error -11).

## 1.1.1

- A return stack left unbalanced (`>R` without `R>`, an `R> DROP` too many,
  `EXIT` from inside a `DO` loop without `UNLOOP`) now stops the program with
  error -25, "return stack imbalance", instead of crashing the host build or
  hanging the PicoCalc. `EXIT`, `DOES>` and `LEAVE` check the address they
  return to; a copy of each return address kept beside the return stack keeps
  the usual case fast. Code made mostly of calls, such as a recursive
  Fibonacci, runs about 6% slower on the RP2040 (measured in an emulator).
- Typing a vocabulary's name on its own no longer traps you: `FORTH`, `ONLY`,
  `ALSO`, `PREVIOUS`, `DEFINITIONS`, `ORDER`, `WORDS`, `FORTH-WORDLIST`,
  `GET-ORDER` and `SET-ORDER` are found whatever the search order holds.
- A word that is defined, but in a word list that is not in the search order,
  is reported as "not in the search order" instead of "undefined word".
- The editor's key reminder fits every font; it was cut off in the standard
  font ("F1 h").

## 1.1

- Networking on the Pico 2 W (`calcforth-pico2w.uf2`): `WIFI-SETUP` and the
  other Wi-Fi words, joining the saved network at start-up, TCP and UDP
  connections as file ids, listeners, DNS, `PING`, HTTP and HTTPS (`HTTP-GET`,
  `HTTP-POST`, `CURL`, `WGET`, `INCLUDE` of a URL), TLS with optional
  certificate checking (`TLS-CA`), NTP time, and a telnet console (`TELNET-ON`).
  A network that has worked is rejoined automatically after it is lost.
  See section 12 of the manual.
- New examples: `weather.fs`, `webserver.fs`, `term.fs`.
- The clock runs in UTC: `TIMEZONE` and `TIMEZONE@` set and read the local
  offset, and the clock now stays accurate across `REBOOT`.
- File ids can stand for network streams; on them `READ-FILE` returns as soon
  as data has arrived and `WRITE-LINE` ends lines with CR LF.
- Four transient buffers for interpreted `S"`, `S\"` and `C"` (was two).
- On the RP2350 the C stack can grow to 24 KB.
- `make host-net` and `make test-net`: the network code on Linux over a TAP
  interface, with its tests.

## 1.0

- First release: Forth-2012 system for the PicoCalc with the Pico and Pico 2.
