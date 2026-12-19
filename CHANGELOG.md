# Changes

## 1.3.2

Checking for updates over Wi-Fi failed with "The server answered 618".
GitHub sends a release's files from a signed address of about 950
characters, and the firmware cut it short, so GitHub refused the request.
1.3.2's firmware follows addresses up to 1,535 characters long, and needs
a little less memory than 1.3.1's did. Put it in by hand once (as the
first time, or with the SD-card UF2 loader), since 1.3.0 and 1.3.1 cannot
fetch it themselves; Check for updates then brings the apps up to date.

Fixed:

- Updates from GitHub, the apps and the firmware alike, failed with "The
  server answered 618": a redirect's address was cut to 383 characters.
- `HTTP-GET`, `HTTP-POST`, `HTTP-REQUEST`, `CURL` and `WGET` cut a URL
  longer than 259 characters short, and asked for a different address.
  They take 1,535 characters now, and refuse a longer URL with -317.
- A redirect to an address too long to follow is refused with -317, not
  followed cut short.
- A redirect to another query of the same page (`?page=2`) lost the page's
  name, and one to a path with a URL in its query
  (`/login?next=https://...`) was refused. Redirects are resolved as
  RFC 3986 says.
- The web library called any answer of 500 or more "a fault at its end";
  only 500 to 599 are.

The network tests' servers now redirect as GitHub's do: twice, the second
time to a signed address of over 1,100 characters on another host, which
answers 618 if the address comes cut short.

## 1.3.1

SatTrack fetches AMSAT's orbital data from orbdata.amsat.org, and a few
bugs found while photographing the programs for the new website are
fixed. The website, built from these documents and published with GitHub
Pages, has the manual and the book a chapter a page, an index of the
words and a search box, and the guides have pictures of the programs
1.3.0 added.

Changed:

- SatTrack and the library's `GP-DOWNLOAD` fetch AMSAT's orbital data from
  orbdata.amsat.org, and the guides point there for the GP and TLE files.
  The copy that comes with SatTrack is from 19 December 2026.
- The host build's ADC can take as long as the chip's would
  (`CALCFORTH_ADC_REALTIME`), for pictures and demonstrations.

Fixed:

- The Scope's CW decoder stopped with a stack underflow as soon as it had
  heard a character, and it wrote what it heard in black on black.
- The Forth tutor's stacks were printed on the line typed at its prompt.
- The Tracker's line in the Media menu was too long for the screen.
- Chapter 4 of the book promised the questions the interpreter asks of each
  word, and then left them out.
- A backtick key, written in bold, garbled a paragraph of the web browser's
  guide.

## 1.3.0

1.3.0 is about getting files and work on and off the PicoCalc, and keeping
it current without a computer: the SD card as a USB drive, file transfers
by XMODEM, YMODEM, ZMODEM and Kermit, a tool and an MCP server for the
computer, the card shared over Wi-Fi by web and SFTP, and updates of the
apps and the firmware from the PicoCalc itself. The sound engine moves to
the second core, programs can run background jobs, and SatTrack tunes a
radio. It also fixes the faults a review of 1.2.6 found, and adds the
testing that the review asked for.

Fixed:

- A PNG whose header gives a bit depth PNG does not allow divided by zero
  or read past the end of each row; a JPEG of width or height 0 divided by
  zero. Both are refused now.
- `PLACE` and `+PLACE` with a negative count wrote far past the buffer;
  they copy nothing now.
- Bluetooth checks that a pairing reached the flash, and `.BT` says if
  pairings cannot be saved.
- An HTTP request that outgrew its buffer would have run off it; it stops
  at the first part that does not fit.
- Loops that started at a count of 0 ran almost for ever in a few apps (the
  Files app on an empty folder, Quakes, To-do, Stocks, Weather, Music,
  Equations, Statistics and the GP data loader).
- The Books app lost a cell of the stack for each chapter it indexed.
- The book's EPUB title page linked to a file not in the book; the
  changelog offered GP8 and GP9 for serial ports without saying that on the
  PicoCalc they reach only the keyboard controller; seven of the manual's
  table rows had no meaning text.

New in the firmware (docs/MANUAL.md):

- `USB-DRIVE`, `USB-DRIVE-ON`, `USB-DRIVE-OFF`, `USB-DRIVE?`: the SD card as
  a USB drive on a computer at the Pico's own USB port, beside the serial
  console, until the computer ejects it or a key is pressed.
- `CONSOLE-PORT`: the console's serial links as a file id, for transfers
  and programs on the computer. `READ-TIMEOUT` and `READ-AVAILABLE` for
  every kind of stream; `MAKE-DIR` (with the folders above) and
  `DELETE-DIR`.
- The sound engine mixes on the second core, so music and effects no longer
  cost the program on core 0 and a busy moment does not stall them; flash
  writes park core 1 meanwhile.
- Background jobs: `EVERY`, `AFTER`, `STOP-JOB`, `STOP-JOBS`, `JOBS`,
  `JOB?`, `PAUSE` and `IDLE-XT!` run words while `KEY` and `MS` wait.
- `ADC-CAPTURE` fills a buffer from an ADC channel by DMA, at up to 500,000
  samples a second.
- With JackCarterSmith's custom keyboard BIOS, the clock is read from its
  battery-backed clock at start-up: `BIOS-TYPE`, `BIOS-CLOCK`,
  `BIOS-CLOCK!`.
- Bluetooth keyboards in ten layouts, with AltGr and dead keys:
  `OPTION KEYBOARD` (`us uk de fr es it se no dk dvorak`).
- The SSH client runs commands and subsystems (`SSH-EXEC`,
  `SSH-SUBSYSTEM`, which the apps library's SFTP client uses), and an SFTP
  server serves the card: `SFTPD-KEY`, `SFTPD-PASSWORD`, `SFTPD-ROOT`,
  `SFTPD-SESSION` and the rest.
- HTTP: `HTTP-REQUEST` for any method, `HTTP-HEADER` for headers of your
  own, `HTTP-LENGTH` and `HTTP-TYPE` for the response's length and content
  type. `TLS-CA-FILE` and `TLS-CA?` for programs.
- `CRC16`, `CRC32`, `SHA256-INIT`, `SHA256-ADD`, `SHA256-END`, `>BASE64`,
  `BASE64>`, `VERSION$` and `FIRMWARE$`.

New and changed in the apps:

- Settings has a Files and updates page: updates of the apps, libraries
  and books from GitHub or a zip on the card (only what changed, checked
  against SHA-256, files you changed kept), undoing them, fetching the
  firmware for the UF2 loader, sharing the card, fetching a file, transfers
  over the USB serial link, and the card as a USB drive.
- The Terminal sends and receives files by ZMODEM, YMODEM, XMODEM, Kermit
  or as text, over any of its connections, and starts by itself when the
  other computer starts ZMODEM or Kermit.
- New Internet programs: Share files (the card in a web browser and over
  SFTP), SFTP, Send mail, MQTT and AI chat. The web browser shows pictures.
- New in Tools: a Forth tutor, with lessons in Forth-2012 and CalcForth's
  own words and tasks it checks; the Scope, with a wave, a spectrum and a
  Morse decoder on GP28. The calculator takes formulas as on paper (Tab),
  and so does the grapher.
- New in Media: a tracker for writing MOD songs. New in Games: a CHIP-8 and
  SUPER-CHIP interpreter.
- SatTrack tunes a radio's Doppler shift (R): Icom CI-V, Yaesu and Kenwood
  CAT, over a serial port or a Bluetooth LE adapter, set in `rig.cfg`
  (Pico 2 and Pico 2 W).
- Books opens EPUBs of any size: their parts and contents are read a piece
  at a time.
- New libraries: `xfer.fs`, `zmodem.fs`, `kermit.fs`, `sha.fs`,
  `update.fs`, `sftp.fs`, `mqtt.fs`, `smtp.fs`, `llm.fs`, `infix.fs`,
  `morse.fs` and `rig.fs`, and `roots.pem` with the certificates most sites
  chain to.

On the computer:

- `tools/picocalc.py` sends and fetches files, lists and removes them,
  runs Forth and takes screenshots, over the USB serial port or over Wi-Fi
  to Share files; `tools/picocalc_mcp.py` offers the same to coding
  assistants as an MCP server.

Testing and releases:

- A GitHub workflow runs the suites and builds the firmware on every push,
  runs it in the emulator, and attaches the files to a published release.
- `make check-asan` and `make fuzz` (sanitizers, and damaged pictures,
  sounds and films), `make test-book` (every example in the book against
  the output it shows), `make test-emu` (the emulator tests, now in the
  repository), and `make release` (checks the versions agree and builds
  every file a release carries, with a manifest for the updater).
- New guides: docs/REPORTING.md (with an issue form),
  docs/HARDWARE-CHECKLIST.md and docs/DEVELOPING.md. The README's status is
  a table of what has run where.

## 1.2.6

1.2.6 reaches the rest of the PicoCalc's hardware from Forth: serial ports
on any free pins (one-wire ones for Icom's CI-V among them), I2C, SPI, PWM,
pin events and the chips' PIO, with an assembler for PIO programs; and on
the Pico 2 W, Bluetooth. The Terminal app connects over serial ports and
Bluetooth as well as the network, and the documentation comes as EPUB books
for the Books app.

New in the firmware (docs/MANUAL.md, sections 13 and 14):

- UARTs as file ids: `UART-OPEN` on GP0/GP1 (UART0, taken from the console
  while open), GP4/GP5 or GP8/GP9 (UART1; on the PicoCalc GP8 and GP9 are
  wired only to the keyboard controller, so they reach nothing else), or
  any free pins (made with PIO), two-wire or one-wire, with `UART-BAUD`, `UART-FORMAT`,
  `UART-TIMEOUT`, `UART-AVAILABLE`, `UART-KEY`, `UART-EMIT`, `UART-CLEAR`.
- I2C as a controller (I2C0 on GP4/GP5, else driven by the processor):
  `I2C-OPEN`, `I2C-WRITE`, `I2C-READ`, `I2C-EXCHANGE`, `I2C-REG@`,
  `I2C-REG!`, `I2C?`, `I2C-SCAN`. SPI on any free pins: `SPI-OPEN`,
  `SPI-XFER`, `SPI-WRITE`, `SPI-READ`, `SPI-BYTE`.
- PWM on any free pin: `PWM-FREQ`, `PWM-DUTY`, `PWM-US` (servos),
  `PWM-OFF`, `PWM@`. Edges counted and pulses timed: `PIN-EDGES`,
  `PIN-EDGES@`, `PULSE-IN`.
- PIO: `PIO:` ... `;PIO` assembles programs written in the syntax of the
  Pico SDK's pioasm, whole `.pio` files from the SDK included (checked
  against pioasm's own output), with the RP2350's additions (`wait jmppin`,
  `irq prev` and `next`, `mov rxfifo[]` and the rest) and the directives
  that set a state machine up (`.in`, `.out`, `.set`, `.fifo`,
  `.mov_status`, `.clock_div`). The PIO words load programs, give them
  pins, a clock and shift settings, and talk to their FIFOs: `PIO-SM`,
  `PIO-START`, `PIO-PUT`, `PIO-GET`, `PIO-EXEC`, `PIO-STATUS`, `PIO-RXF@`
  and `PIO-RXF!` (the RP2350's FIFO registers), `.PIO` and the rest.
- The rest: `BOARD-ID`, `ENTROPY`, `WATCHDOG`, `PSRAM-OFF` (GP2, GP3 and
  GP21 for other uses), `LCD-COMMAND`, `KBD-REG@` and `KBD-REG!` (any of the
  keyboard controller's registers), `.PINS` (every pin: the PicoCalc's use,
  the header pin, and what has it now), and a table in the manual of every
  part of the PicoCalc and the words that reach it.
- `PIN-OUTPUT` and the other words that set a pin up or drive it refuse the
  pins the screen, the SD card, the keyboard, the PSRAM and the speakers
  use, saying which; `ADC@` refuses channels 0 and 1, which would stop the
  sound.
- Bluetooth on the Pico 2 W, Classic and LE together (BTstack): scanning,
  pairing (kept in flash), serial links as file ids (SPP in and out, the
  Nordic UART service as a peripheral and as a central, HM-10 modules, any
  pair of characteristics), LE devices' characteristics read and written by
  UUID, keyboards and gamepads (Classic and HID over GATT; a keyboard types
  into the console), sound to headphones and speakers (A2DP), and
  `BT-CONSOLE` to share the console with a Bluetooth terminal.
- A message an ior came with stays with it: `THROW` shows it, and the new
  `ERROR$` gives an error's text, with that message, to programs that show
  errors themselves.
- Room for more words written in C (the Pico 2 W's have passed 640).

New and changed in the apps:

- Terminal connects over a serial port on the PicoCalc's pins (any
  PicoCalc) and over Bluetooth (SPP or BLE serial, F3 finding devices
  nearby), as well as telnet, SSH and raw TCP.
- The satellite tracker's tile on the home screen says SatTrack, which fits
  when it is highlighted.

Documentation:

- EPUB editions of the book, the manual, the apps' guides and the README,
  for the Books app or any e-book reader: `make epub` makes them, and the
  release's apps zip has them in `books/`, where the Books app looks first.
- The book has the pins, serial ports, I2C, PIO and Bluetooth in Chapters
  18 and 20, and `ERROR$` in Chapter 11. Its PDF shows a `|` in a table as
  `|`, where 1.2.5's showed `\|`.

## 1.2.5

1.2.5 adds sound and music, pictures, video, settings kept in flash, terminal
emulation and an SSH client to the firmware, and new programs that use them:
a music player, a piano, a picture viewer, a drawing program, a video player,
an e-book reader, Settings and a terminal. The apps were also gone over for
how they work and look.

New in the firmware:

- A sound engine: up to 16 voices mixed in 16-bit stereo at about 44.1 kHz
  on the PicoCalc's speakers. Tones, `PLAY`'s tunes and the rest all play on
  it, together if need be (docs/MANUAL.md, section 4).
  - Notes on eight instruments (piano, electric piano, organ, strings,
    flute, square wave, plucked string, marimba) and a drum kit, each with
    its own envelope:
    `NOTE-ON`, `NOTE-OFF`, `NOTES-OFF`, `VOICE-NOTE`, `VOICE-LEVEL`.
  - ProTracker MOD files, four to eight channels with all of ProTracker 2's
    effects: `MOD-PLAY` and the words to follow and steer the song.
  - Standard MIDI files on the eight instruments and the drums: `MIDI-PLAY`,
    `MIDI-TIME`, `MIDI-SEEK`.
  - MP3 (with minimp3, on the RP2350) and WAV files streamed from the SD
    card: `MP3-PLAY`, `WAV-PLAY`, `STREAM-TIME`, `STREAM-SEEK`,
    `STREAM-INFO`.
  - `SOUND-LEVEL` for level meters, `SOUND-PAUSE`, `SOUND-RATE`; `QUIET`
    stops everything.
- Pictures: JPEG (baseline), PNG (every kind), GIF and BMP files drawn
  straight from the SD card, made smaller to fit a box, a few rows at a
  time (`IMAGE-DRAW`, `IMAGE-SIZE`, `IMAGE-PART` to look closer;
  `JPEG-DRAW` for a JPEG in memory).
- Video: AVI files with Motion-JPEG pictures and PCM sound, the pictures
  kept in step with the sound by leaving out frames that are late
  (`VIDEO-OPEN`, `VIDEO-FRAME`, `VIDEO-SEEK` and others).
- The screen read back: `READ-RECT`, `SAVE-BMP` (a part of the screen to a
  BMP file), `FLOOD` and `FLOOD-BOX` (flood fill), and `SCREEN>PSRAM`
  `PSRAM>SCREEN` (copies, for undoing).
- `INFLATE` unpacks DEFLATE data (ZIP files, EPUB books).
- `OPTION`, as in MMBasic: settings kept in flash across power-off and put
  into effect at each start: the processor's speed (48 to 250 MHz, with the
  core voltage raised above the standard speed), the screen's bus, the
  font and colours at the prompt, the screen and keyboard lights, turning
  the screen off after a while without a key, the status line, the volume,
  the serial ports and their speed, and the time zone. A start at a speed
  the chip cannot manage is caught by the watchdog, and the next start is
  at the standard speed, with the option put back. `OPTION LIST`,
  `OPTION RESET`, and for programs `OPTION@`, `OPTION!`, `SAVE-OPTIONS` and
  the rest (section 5). The options' flash sector is kept clear of the SD
  card's UF2 loader (section 13).
- Terminal emulation in the console: `TERMINAL-MODE` makes it a VT100 with
  xterm's additions (scrolling regions, insert and delete, the alternate
  screen, cursor keys, DEC line drawing, UTF-8 and box drawing in the fonts'
  characters, answers to the cursor and device reports), a VT52 or a dumb
  terminal; `TERMINAL-KEY` gives the bytes each key sends, and
  `TERMINAL-REPLY` the answers to send back (section 2).
- An SSH client on the Pico 2 W: `SSH-OPEN`, `SSH-LOGIN`, `SSH-SHELL`,
  `SSH-RESIZE`, with curve25519 and NIST P-256 key exchange, Ed25519, ECDSA
  and RSA host keys, AES-GCM and AES-CTR, password and keyboard-interactive
  logins; an SSH connection is a file id, as a TCP one is (section 12).
- `TZ-NAME` lists the time zones `TZ` knows by name, `CPU-MHZ?` the speeds
  the processor can be set to, `STATUS?` whether the status line is on,
  `SCREEN-ON` wakes the screen, `RAW-KEYS` passes keys through untouched,
  and `CURSOR-TICK` keeps the cursor blinking in a program's own loop.
- An error now shows the message a word left with it for the standard
  codes too (`result out of range: VOLUME is 0 to 100`), and `CATCH`
  clears it.
- The start-up banner counts the dictionary free after the core words are
  loaded, as `UNUSED` does.

New programs (apps):

- Media (apps/media): Music plays MOD, MIDI, MP3 and WAV files through a
  folder, with shuffle, repeat, seeking and level meters; Piano plays the
  keyboard as a musical keyboard on the eight instruments and the drums,
  records, and saves and opens MIDI files; Pictures shows JPEG, PNG, GIF
  and BMP files, closer up or as a slide show; Paint draws with ten tools
  and 32 colours, with undo, and saves BMP files; Videos plays AVI films;
  Books reads EPUB books and text files, with chapters, finding and the
  place kept.
- Settings (apps/settings): the `OPTION` settings, the time zone from a
  list, the clock, starting with the menu, Wi-Fi, and what the PicoCalc has.
- Terminal (apps/net): telnet, SSH and raw TCP connections to other
  computers, as a VT100, VT52 or dumb terminal, with the connections kept,
  three sizes of letters, and SSH host keys checked against
  `apps/net/known_hosts`.
- The home screen has ten tiles, with Media and Settings; the keys 1 to 9
  and 0 choose them.
- Library (apps/lib): `browse.fs` (choosing a file through the card's
  folders), `zip.fs` (ZIP files), `html.fs` (HTML files into text, a piece
  at a time), `autostart.fs` (the menu at start-up); `RF>F` and `RF-ROW`
  (frequencies typed in MHz) in eng.fs and form.fs, and `AGO+` in time.fs.
  The library's guide now covers every library, with each one's words
  (apps/lib/README.md).

Changed:

- The apps were gone over for how they work and look: the world clock's
  big digits no longer cover the place's name; the Sun and Moon by each
  city show on the chosen row too; the star chart's names stay on the
  screen; the earthquakes' details have a map of the land around the
  quake; the APRS map has the finer coastline and keeps names from lying
  over each other; DX cluster talk is wrapped at spaces instead of cut
  off; the MUF chart names the bands clear of its lines; Gopher breaks long
  menu lines at spaces to fit the screen instead of running off it; the
  weather's "today" is the day where the forecast is for, and its lists
  start at the current hour; column headings line up in the band plan
  and spots; and the logbook says when it is empty.
- Programs that need to know where you are (the world clock, atlas,
  weather, MUF, paths and locators) start from the grid square in the
  Radio menu's My station, else SatTrack's location.
- Worksheets take a radio frequency typed as a plain number in MHz
  (`14.2`), as hams type them; a prefix says otherwise (`7125k`).
- A program run from the menu leaves the status line as it found it,
  rather than always turning it on.
- view.fs says when a text was too long for memory and was cut short.
- time.fs's internal `TZ-NAME` is now `TZ-LETTERS`, so it no longer hides
  the firmware's `TZ-NAME`.
- The manual covers every word the firmware has beyond the standard,
  including the host build's own (`SCREENSHOT`, `SYSTEM`, `SOUND-RENDER`,
  `LCD-BYTES`) and its options.
- The self-test checks the new words too: the terminal modes, reading the
  screen back and flood fill, notes, a MOD and a MIDI file it makes in
  memory, the options, a BMP it saves and reads back, INFLATE, and a WAV
  file it writes and plays.
- An error that reaches the prompt puts the console back in its own mode
  (`0 TERMINAL-MODE`) with `RAW-KEYS` off, so stopping a terminal program
  with Brk leaves a usable prompt.
- Text typed or pasted ahead into the serial ports or telnet while a line
  is still running is no longer cut short after 256 characters: what the
  key queue has no room for waits its turn (about 2 KB on the USB-C port;
  the Pico's USB port and telnet hold the computer back instead), and
  Ctrl-C still stops the running line.
- New checks (`make test`): the sound engine, the picture decoders,
  `INFLATE`, the options, the video player and the libraries the media
  programs use, on made-up files, and typing ahead into a busy console
  (tests/paste.py); and (`make test-net`) the Terminal over telnet and
  SSH, the SSH client against a scripted server for each kind of key, key
  exchange and cipher, and a long paste into the telnet console.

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
