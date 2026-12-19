# CalcForth manual

CalcForth is a Forth-2012 standard system. This manual covers what a Forth
programmer needs beyond the standard: how the system is put together, and the
words it adds for the PicoCalc. For the standard words themselves, see the
[Forth-2012 standard](https://forth-standard.org/standard/words).

Stack comments use the usual names: `n` signed number, `u` unsigned,
`flag` true (-1) or false (0), `c-addr u` a string, `x y` screen
coordinates in pixels, `color` a 16-bit RGB565 colour, `( F: r )` the
floating-point stack.

## 1. The system

- **Cells** are 32 bits on the PicoCalc (64 bits on 64-bit host builds).
  Characters are 8 bits. Double numbers are 64 bits.
- **Floating point** is IEEE double precision on a separate stack of 64 items.
  `PRECISION` starts at 15 significant digits.
- **Names** are case-insensitive and up to 63 characters.
- **Numbers** accept the Forth-2012 prefixes `#` (decimal), `$` (hex) and
  `%` (binary), plus `&` (decimal), `0x` (hex) and `'c'` (a character).
  A trailing `.` makes a double number (`1234567890123.`). A number with an
  exponent is a float: `1.5E0`, `-2e-3`, `6.02E23`.
- **Word sets**: Core, Core Ext, Block, Double, Exception, Facility, File,
  Floating-Point, Locals, Memory, Tools, Search-Order and String, with their
  extensions; on the Pico 2 W, networking and Bluetooth words as well
  (sections 12 and 14). Not provided: the assembler words `CODE`, `;CODE`,
  `ASSEMBLER`, and the `EDITOR` vocabulary.
- **Errors** print the word, the code and a message; inside a file they also
  show the file name, line number and the source line with a marker. A word
  that knows more says so after the message (`result out of range: VOLUME is
  0 to 100`, `non-existent file: notes.txt`). Standard `THROW` codes are used
  (-4 stack underflow, -13 undefined word, ...); -300 means no SD card,
  -310 to -324 are network errors (section 12), -330 to -332 sound files and
  pictures CalcForth cannot read (sections 3 and 4), -340 to -343 SSH
  (section 12), -350 to -354 serial ports, buses, pins and PIO (section 13)
  and -360 to -363 Bluetooth (section 14). `ERROR$` gives the message for a
  code.
- **Interrupting**: Brk (Shift+Esc) or Ctrl-C stops a running program with
  error -28. Stack overflow and underflow are always checked, `EXECUTE` checks
  its execution token, and a memory access the processor faults on (an
  unaligned cell access on the RP2040, or an address with nothing behind it)
  gives error -9 ("invalid memory address") instead of hanging the PicoCalc.
- **Return stack**: `EXIT`, `DOES>` and `LEAVE` check the return address
  they take off the return stack, so a word that leaves something there with
  `>R`, or takes its own return address away with `R>` or `RDROP`, stops with
  error -25 ("return stack imbalance") instead of crashing. Words that change
  their return address on purpose, such as `R> CELL+ >R` to skip inline data,
  still work, as long as the new address is threaded code.
- **Search order**: `FORTH`, `ONLY`, `ALSO`, `PREVIOUS`, `DEFINITIONS`,
  `ORDER`, `WORDS`, `FORTH-WORDLIST`, `GET-ORDER` and `SET-ORDER` are found
  whatever the search order holds, so typing a vocabulary's name on its own
  (which replaces `FORTH` at the top of the order) can always be undone with
  `FORTH`. A word that exists, but in a word list that is not in the search
  order, is reported as "not in the search order" rather than "undefined word".
- **Internals**: words used by the compiler live in a separate `INTERNALS`
  word list; `ALSO INTERNALS WORDS PREVIOUS` lists them.

### Start-up

At power-up CalcForth sets the processor's speed, initialises the screen,
keyboard, SD card, PSRAM and sound, puts the saved `OPTION` settings into
effect (section 5: the font, colours, lights, volume, serial ports, time
zone ...), prints a banner, starts joining the saved Wi-Fi network (Pico 2 W
firmware, if `WIFI-SETUP` saved one), then looks for `autoexec.fs`: if
`/forth` exists it becomes the current directory and `autoexec.fs` is
loaded from there, otherwise from the card's root. Hold any key while the
PicoCalc starts to skip it.

### Self-test

`examples/selftest.fs` checks the whole system: copy it to the SD card and
type `INCLUDE selftest.fs`. It runs every word that can be checked without
help, from stack words to graphics (drawn and read back from the screen),
sound, the keyboard controller, PSRAM, the clock and time zones, files and
blocks in a temporary folder, and on the Pico 2 W the network: DNS, TCP, TLS,
HTTP and HTTPS, UDP, NTP, `CURL`, `WGET` and `INCLUDE` from a URL. It puts back
whatever it changes and ends with a summary such as `CalcForth self-test: 320
passed, 0 failed, 2 skipped`, followed by the lines that failed. If you press Y
within 10 seconds of starting it, it also asks whether the drawing and the sound
looked and sounded right, and asks you to press some keys. A few words are
not run because they would restart or switch off the PicoCalc, or change the
saved Wi-Fi settings; the summary lists them.

### Serial console

All output is mirrored to UART0 (the PicoCalc's USB-C port, through its CH340
USB serial chip, 115200 8N1) and to the Pico's own USB port (a USB serial
device). Input from either is treated like typing on the keyboard, including
ANSI arrow and function keys and UTF-8 for accented letters, so a terminal
program on a computer gives full line editing, and the screen editor works too.
A terminal that opens the Pico's USB port is greeted with a line naming
CalcForth; press Enter for the `ok` prompt.

To connect, plug a USB cable into either port and open the serial device at
115200 baud:

- **macOS**: `screen /dev/cu.usbserial-* 115200` for the USB-C port (or
  `/dev/cu.wchusbserial*` with WCH's driver), `screen /dev/cu.usbmodem* 115200`
  for the Pico's port. Leave `screen` with Ctrl-A then K.
- **Linux**: `screen /dev/ttyUSB0 115200` (USB-C) or `/dev/ttyACM0` (the Pico's
  port); `tio` and `picocom` work as well.
- **Windows**: PuTTY or Windows Terminal on the COM port that appears.

Characters that cannot come from a terminal, such as a lone byte of line noise
from the USB-C chip while it has no cable, are ignored.

Text pasted into the terminal is read in its turn: while a line is still
running (drawing, waiting with `MS`, loading a file), what comes after it
waits until the prompt asks for it. The USB-C port keeps about 2 KB waiting;
it cannot ask the computer to stop sending, so a longer paste behind a line
that runs for a long time loses the rest. The Pico's USB port and a telnet
client are held back instead, so nothing is lost there. Ctrl-C still stops
a running line while other input waits, though on the Pico's USB port and
over telnet only while less than about 1 KB waits: beyond that, the
computer holds the Ctrl-C back with the rest.

| Word | Stack | Meaning |
|---|---|---|
| `SERIAL-ON` `SERIAL-OFF` | ( -- ) | mirror output to the serial ports or stop |
| `BAUD` | ( u -- ) | set the UART0 baud rate |
| `USB-ON` `USB-OFF` | ( -- ) | mirror output to USB or stop |
| `USB?` | ( -- flag ) | is a USB host connected? |
| `CONSOLE-PORT` | ( -- fileid ior ) | the console's serial links (the USB-C port, the Pico's USB port and a telnet client) as a file id, byte for byte, for a file transfer or a program of the computer's to talk to: the console stops reading them until `CLOSE-FILE` |

`CONSOLE-PORT` is how the Terminal's XMODEM, YMODEM, ZMODEM and Kermit
transfers (apps/net/termxfer.fs), Settings' "Receive over USB serial", and
the computer's `tools/picocalc.py` move files through the console's own
cable.

### From a computer

`tools/picocalc.py`, in the repository, works on a PicoCalc from a
computer through either USB port, with nothing but Python (and pyserial on
Windows): the PicoCalc must be at its prompt.

```sh
python3 tools/picocalc.py repl                 # a terminal (Ctrl-] leaves)
python3 tools/picocalc.py exec "3 4 + ."       # run Forth, print what it prints
python3 tools/picocalc.py run game.fs          # send a file and INCLUDE it
python3 tools/picocalc.py put a.fs b.fs :/forth/mine
python3 tools/picocalc.py get /forth/log.txt
python3 tools/picocalc.py push myapp :/forth/myapp   # a folder, and those in it
python3 tools/picocalc.py ls /forth
python3 tools/picocalc.py screenshot shot.png
```

The port is `--port`, `$PICOCALC_PORT`, or the first USB serial port found.
With `--wifi ADDRESS --pin PIN` the file commands go over Wi-Fi to a Pico 2
W running Share files instead. `tools/picocalc_mcp.py` offers the same to a
coding assistant as an MCP server (its first lines say how to add it).

## 2. Console

The console is a hardware-scrolled text screen. Its size depends on the font:

| `FONT` | Glyphs | Columns x rows (status line on / off) |
|---|---|---|
| `0 FONT` | 5x8 | 64 x 39 / 64 x 40 |
| `1 FONT` | 6x12 (default) | 53 x 26 / 53 x 26 |
| `2 FONT` | 8x16 | 40 x 19 / 40 x 20 |

| Word | Stack | Meaning |
|---|---|---|
| `PAGE` `CLS` | ( -- ) | clear the screen, cursor to the top left |
| `AT-XY` | ( col row -- ) | move the cursor (0-based) |
| `AT-XY?` | ( -- col row ) | where the cursor is |
| `FORM` | ( -- rows cols ) | console size |
| `COLS` `ROWS` | ( -- n ) | console width, height |
| `FONT` | ( n -- ) | choose font 0, 1 or 2 (clears the screen) |
| `FONT@` | ( -- n ) | the current font |
| `INK` `PAPER` | ( n -- ) | text foreground / background colour, palette index 0-15 |
| `PALETTE!` | ( color n -- ) | redefine palette entry n |
| `PALETTE@` | ( n -- color ) | read palette entry n |
| `CURSOR-ON` `CURSOR-OFF` | ( -- ) | show or hide the cursor |
| `CURSOR-TICK` | ( -- ) | for a program that reads keys with `KEY?` or `EKEY?` in a loop of its own: show the cursor where output left it, blinking, as `KEY` does while it waits (call it on each turn of the loop) |
| `STATUS-ON` `STATUS-OFF` | ( -- ) | show or hide the status line (clears the screen) |
| `STATUS?` | ( -- flag ) | is the status line shown? |
| `STATUS-UPDATE` | ( -- ) | redraw the status line now |
| `REDRAW` | ( -- ) | repaint the whole console |
| `DISPLAY` | ( flag -- ) | turn the LCD on or off |
| `CHAR-SIZE` | ( -- w h ) | glyph size in pixels |
| `?CR` | ( -- ) | `CR` unless already at the start of a line |
| `OUT` | ( -- a-addr ) | variable holding the output column |

The palette: 0 black, 1 red, 2 green, 3 yellow, 4 blue, 5 magenta, 6 cyan,
7 white (light grey), 8 grey, 9-15 bright red, green, yellow, blue, magenta,
cyan and white.

The status line shows the number base, the stack depth in brackets, the top
three stack items, the top of the float stack, the time (once it has been set)
and the battery level (`+` while charging). It is updated at each prompt.

**ANSI escapes**: the console understands the common VT100/ANSI sequences:
cursor movement (`ESC[` A-H), erase (J, K, X), insert and delete characters and
lines (@, P, L, M), colours with `ESC[...m` (16-colour, 256-colour and 24-bit
forms, mapped to the nearest palette entry), save/restore cursor (s, u,
`ESC 7`, `ESC 8`) and `ESC[?25l` / `ESC[?25h` to hide and show the cursor.
`TERMINAL-MODE` (below) makes it a fuller terminal, for showing what another
computer sends.

**Graphics characters**: codes 128-159 are drawn as box-drawing and block
graphics in every font:

| Code | Glyph | Code | Glyph | Code | Glyph | Code | Glyph |
|---|---|---|---|---|---|---|---|
| 128 | ─ | 136 | ┬ | 144 | ░ | 152 | ● |
| 129 | │ | 137 | ┴ | 145 | ▒ | 153 | ♥ |
| 130 | ┌ | 138 | ┼ | 146 | ▓ | 154 | ♦ |
| 131 | ┐ | 139 | █ | 147 | ← | 155 | ♣ |
| 132 | └ | 140 | ▀ | 148 | ↑ | 156 | ♠ |
| 133 | ┘ | 141 | ▄ | 149 | → | 157 | ✓ |
| 134 | ├ | 142 | ▌ | 150 | ↓ | 158 | ▲ |
| 135 | ┤ | 143 | ▐ | 151 | ■ | 159 | ▼ |

`131 EMIT` draws ┐. Over the serial port these characters are sent as UTF-8.

### Terminal emulation

In its usual mode the console is CalcForth's own: a line feed starts a new
line, and codes 128-255 are the font's characters. `TERMINAL-MODE` makes it
a terminal for another computer instead, as the Terminal program
(apps/net/terminal.fs) uses it for telnet and SSH sessions: what the other
computer sends is given to `TYPE` as it comes.

| Mode | What the console is |
|---|---|
| 0 | CalcForth's console (the usual) |
| 1 | a VT100 with the xterm additions programs expect (`TERM=xterm`) |
| 2 | a VT52 |
| 3 | a dumb terminal: text, CR, LF (a new line), backspace, tab and bell |

In mode 1 the console takes, besides the sequences above: a scrolling
region (`ESC[t;br`) for line feeds, `ESC D`, `ESC M` (reverse index),
`ESC E`, `ESC[S` and `ESC[T` (scroll up and down) and inserting and deleting
lines; line feeds that only move down; tab stops every 8 columns that move
the cursor without erasing; insert mode (`ESC[4h`); the cursor-key mode
(`ESC[?1h`), origin mode (`ESC[?6h`) and wrapping at the right edge
(`ESC[?7l` turns it off); the other screen (`ESC[?1049h`, `?47h`, `?1047h`:
cleared rather than kept); the DEC line-drawing set (`ESC(0`, `ESC)0`, SO
and SI) drawn with the box-drawing characters; answers to "where is the
cursor?" (`ESC[6n`), "are you there?" (`ESC[5n`) and "what are you?"
(`ESC[c`, `ESC[>c`, `ESC Z`); `ESC c` (reset) and `ESC[!p` (soft reset); and
it passes over window titles and other strings (`ESC]`, `ESC P`, `ESC _`
... up to BEL or `ESC \`) and sequences it does not know. Text is read as
UTF-8: Latin-1 letters as the font has them, box drawing, blocks, arrows
and card suits as the graphics characters 128-159, a few others (dashes,
quotes) as their nearest ASCII, accents that combine with the letter before
them left out, wide characters (Chinese, Japanese, emoji) as `??` so the
columns stay in step, and anything else as `?`. A byte from 160 up that is
not part of UTF-8 is taken as Latin-1. In mode 2 the console takes the VT52's
`ESC A` to `ESC D`, `ESC H`, `ESC I`, `ESC J`, `ESC K`, `ESC Y` row col,
`ESC F` and `ESC G` (graphics), `ESC Z` and `ESC <` (into mode 1).

While a terminal mode is on, the serial ports are sent the other computer's
bytes as they came, so a terminal on the USB-C port shows the session too. An
error that reaches the prompt (Brk, say) puts the console back in mode 0
and `RAW-KEYS` off.

| Word | Stack | Meaning |
|---|---|---|
| `TERMINAL-MODE` | ( n -- ) | 0 CalcForth's console, 1 VT100/xterm, 2 VT52, 3 dumb (resets the colours, scrolling region and modes) |
| `TERMINAL-MODE@` | ( -- n ) | the mode in use |
| `TERMINAL-KEY` | ( key -- c-addr u ) | the bytes a key (as `EKEY` gives it, with Shift, Ctrl and Alt) sends to the other computer in this mode: arrows as `ESC[A` or `ESC OA` (in cursor-key mode), `ESC[1;5A` with Ctrl and so on, Home and End, Ins, Del, PgUp, PgDn, F1-F12 as xterm sends them, Backspace as DEL (127; BS in modes 2 and 3), Shift+Tab as `ESC[Z`, Alt+key with `ESC` before it, a Latin-1 letter as UTF-8; in mode 2 the VT52's keys; mode 3 has no keys for moving about |
| `TERMINAL-REPLY` | ( -- c-addr u ) | the answers the console owes the other computer (to "where is the cursor?" and the like), to be sent to it; taking them empties the queue |
| `RAW-KEYS` | ( flag -- ) | true: Ctrl-C is a key like any other (code 3), for sending on; only Brk (Shift+Esc) stops a program |

```forth
\ a session's loop, with CONN a connection's file id (see section 12)
CREATE IN 256 ALLOT
: SHOW ( -- )  CONN SOCKET-AVAILABLE 0 MAX 256 MIN ?DUP IF IN SWAP CONN READ-FILE THROW IN SWAP TYPE THEN ;
: SEND-KEYS ( -- )  BEGIN EKEY? WHILE EKEY TERMINAL-KEY CONN WRITE-FILE THROW REPEAT ;
: SESSION ( -- )  1 TERMINAL-MODE  TRUE RAW-KEYS
  BEGIN SHOW  TERMINAL-REPLY CONN WRITE-FILE THROW  SEND-KEYS  CURSOR-TICK  1 MS AGAIN ;
```

## 3. Graphics

The screen is 320 x 320 pixels, (0,0) at the top left. The status line covers
rows 0-7 when it is on. Drawing goes straight to the LCD; the console scrolls
whatever is on the screen, so graphics programs usually start with `PAGE` and
`CURSOR-OFF`. Most words draw in the current colour set by `COLOR`.

| Word | Stack | Meaning |
|---|---|---|
| `RGB` | ( r g b -- color ) | make a colour from 0-255 components |
| `COLOR` | ( color -- ) | set the drawing colour |
| `COLOR@` | ( -- color ) | the drawing colour |
| `PLOT` | ( x y -- ) | set a pixel in the drawing colour |
| `PIXEL` | ( x y color -- ) | set a pixel |
| `PIXEL@` | ( x y -- color ) | read a pixel back from the LCD |
| `LINE` | ( x0 y0 x1 y1 -- ) | line |
| `RECT` `FILL-RECT` | ( x y w h -- ) | rectangle outline, filled |
| `CIRCLE` `FILL-CIRCLE` | ( x y r -- ) | circle |
| `ELLIPSE` `FILL-ELLIPSE` | ( x y rx ry -- ) | ellipse |
| `TRIANGLE` `FILL-TRIANGLE` | ( x0 y0 x1 y1 x2 y2 -- ) | triangle |
| `FILL-SCREEN` | ( color -- ) | fill the whole screen |
| `BLIT` | ( addr x y w h -- ) | copy w*h 16-bit RGB565 pixels from memory |
| `GTEXT` | ( x y c-addr u -- ) | draw text in the drawing colour, transparent background |
| `GTEXT-BG` | ( x y c-addr u color -- ) | draw text on a solid background |
| `READ-RECT` | ( addr x y w h -- ) | read a rectangle of the screen into memory, w*h 16-bit RGB565 pixels a row at a time (the parts off the screen are left as they were) |
| `FLOOD` | ( x y -- ) | fill the area of one colour around x y with the drawing colour, as far as the flood box goes |
| `FLOOD-BOX` | ( x y w h -- ) | the box `FLOOD` keeps inside (the whole screen until it is set) |
| `SAVE-BMP` | ( x y w h c-addr u -- ior ) | write a rectangle of the screen to a file as a 24-bit BMP picture |
| `SCREEN>PSRAM` | ( paddr x y w h -- ) | copy a rectangle of the screen to PSRAM at paddr, 2 bytes a pixel (an undo, say) |
| `PSRAM>SCREEN` | ( paddr x y w h -- ) | and back |
| `SCREEN-WIDTH` `SCREEN-HEIGHT` | ( -- 320 ) | screen size |

Colour constants: `BLACK WHITE RED GREEN BLUE YELLOW CYAN MAGENTA GRAY
DARK-GRAY LIGHT-GRAY ORANGE BROWN PINK PURPLE NAVY TEAL OLIVE MAROON DARK-GREEN`.

```forth
PAGE CURSOR-OFF
NAVY FILL-SCREEN
YELLOW COLOR 160 160 80 FILL-CIRCLE
BLACK COLOR 130 140 10 FILL-CIRCLE  190 140 10 FILL-CIRCLE
WHITE COLOR 100 300 S" Hello, PicoCalc" GTEXT
```

`READ-RECT`, `FLOOD`, `SAVE-BMP` and the PSRAM copies read the screen back
from the LCD, so they see whatever is drawn there, text included.

### Pictures

JPEG, PNG, GIF and BMP files are drawn straight from the SD card, made
smaller to fit a box and centred in it (never made larger), so a photograph
of any size can be shown. No more of the picture is held in memory than a
few rows at a time.

| Word | Stack | Meaning |
|---|---|---|
| `IMAGE-SIZE` | ( c-addr u -- w h ior ) | a picture file's width and height, read from its header |
| `IMAGE-DRAW` | ( c-addr u x y w h -- ior ) | draw a picture file to fit the box x y w h, keeping its shape |
| `IMAGE-PART` | ( x y w h -- ) | for the next `IMAGE-DRAW` only: draw just this part of the picture (in the picture's own pixels), to fit the box, for looking closer |
| `JPEG-DRAW` | ( addr u x y -- ior ) | draw a JPEG held in memory at its own size, its top left at x y (what does not fit is left out) |
| `JPEG-SIZE` | ( addr u -- w h ior ) | a JPEG in memory's width and height |

- **JPEG**: baseline and extended (Huffman) files, 8-bit, grey or colour
  with any subsampling up to 2x2, with restart markers. A picture more than
  twice the box's size is decoded at 1/2, 1/4 or 1/8 of its size, which
  is much quicker. Progressive and arithmetic-coded JPEGs give -332.
- **PNG**: every colour type and bit depth, transparency (`tRNS` and
  alpha), and interlaced files (drawn from their last pass).
- **GIF**: the first picture of the file, transparency and interlacing.
- **BMP**: 1, 4, 8, 16, 24 and 32 bits a pixel, uncompressed or with bit
  fields; RLE-compressed BMPs give -332.

Rows that come from the top down are averaged into the screen's pixels,
so pictures made smaller stay smooth; interlaced rows are sampled.
Transparent parts take the drawing colour (`COLOR`), so a picture can be
shown on any background. The errors: -331 not a picture CalcForth can read
(or a damaged one), -332 a kind it does not draw, -59 not enough memory
(the decoders use the heap, then the C heap, a few kilobytes for most
pictures and up to about 40 KB for large JPEGs), -38 no such file. Brk
stops a large picture part way with -28.

```forth
S" /pictures/garden.jpg" 0 0 320 320 IMAGE-DRAW THROW
\ the top-left quarter of a 640 x 480 picture, as large as the screen allows
0 0 320 240 IMAGE-PART  S" /pictures/map.png" 0 0 320 320 IMAGE-DRAW THROW
```

## 4. Sound and video

The PicoCalc's two speakers are driven by a sample engine: up to 16 voices
mixed into 16-bit stereo at about 44.1 kHz (`SOUND-RATE` gives the rate
exactly). It starts when something plays and lets the speakers rest when
nothing has played for two seconds. On it play tones and tunes, notes on
eight instruments and a drum kit, ProTracker MOD files, MIDI files, and MP3
and WAV files from the SD card, all at once if need be. `VOLUME` sets the
loudness of everything.

| Word | Stack | Meaning |
|---|---|---|
| `TONE` | ( freq ms -- ) | play a square-wave tone and wait |
| `SOUND` | ( freq -- ) | start a continuous tone (0 stops it) |
| `QUIET` | ( -- ) | stop every sound: tones, tunes, notes, MOD and MIDI files and streams |
| `BEEP` | ( -- ) | a short beep |
| `VOLUME` | ( 0-100 -- ) | loudness, for everything (60 at the start, or `OPTION VOLUME`) |
| `VOLUME@` | ( -- n ) | current loudness |
| `PLAY` | ( c-addr u -- ) | play a tune in Music Macro Language, in the background |
| `PLAYING?` | ( -- flag ) | is a tune still playing? |
| `SOUND-RATE` | ( -- hz ) | the engine's sample rate |
| `SOUND-LEVEL` | ( -- left right ) | how loud the output has been lately, 0-255 each side, for level meters |
| `SOUND-PAUSE` | ( flag -- ) | true holds the MOD and MIDI players and the stream where they are; false lets them go on |

Music Macro Language, as in many BASICs: notes `A`-`G` with `#` or `+` for
sharp and `-` for flat, an optional length (1 whole, 2 half, 4 quarter, 8 ...)
and dots; `R` or `P` rest; `On` octave (4 holds middle C); `<` `>` octave
down/up; `Ln` default length; `Tn` tempo in quarter notes per minute; `Vn`
volume 0-15; `Nn` note number; `MS` `MN` `ML` staccato, normal, legato.
Spaces are ignored. The tune keeps playing while you type.

```forth
S" T140 O4 L4 EEFG GFED CCDE E.D8D2" PLAY
```

### Notes and instruments

Notes are numbered as in MIDI: 60 is middle C, 69 the A at 440 Hz, and each
step is a semitone. Velocity 1-127 is how hard the note is struck: louder,
and on the piano brighter. A note sounds until `NOTE-OFF`, then dies away
as its instrument does (a piano or a plucked string also dies away while it
is held). Voices are shared: when all are busy the oldest dying note, or
else the oldest note, gives way.

| Word | Stack | Meaning |
|---|---|---|
| `NOTE-ON` | ( note velocity instrument -- voice ) | start a note; the voice playing it, or -1 |
| `NOTE-OFF` | ( voice -- ) | let it go |
| `NOTES-OFF` | ( -- ) | let every note go |
| `VOICE-NOTE` | ( voice -- note ) | the note a voice holds (and is not letting go), or -1, so a program can light the keys being played |
| `VOICE-LEVEL` | ( voice -- 0-255 ) | how loud a voice is now |

| Instrument | | Instrument | |
|---|---|---|---|
| 0 | piano | 5 | square wave |
| 1 | electric piano | 6 | plucked string |
| 2 | organ | 7 | marimba |
| 3 | strings | 8 | drums |
| 4 | flute | | |

The drums follow General MIDI's percussion notes: 35 and 36 bass drum,
37 side stick, 38 and 40 snare, 39 clap, 41, 43, 45, 47, 48 and 50 toms
(low to high), 42 and 44 closed hi-hat, 46 open hi-hat, 49, 52, 55 and 57
crash cymbals, 51, 53 and 59 ride; any other note is a burst of noise.

```forth
60 100 0 NOTE-ON  64 100 0 NOTE-ON  67 100 0 NOTE-ON   \ a C major chord on the piano
1000 MS  NOTES-OFF
36 120 8 NOTE-ON DROP   \ a bass drum
```

### MOD files

ProTracker MOD files play from memory, which must hold the whole file and
stay put while it plays: load it with `READ-FILE` into memory from
`ALLOCATE` or `ALLOT`. Four to eight channels (`M.K.`, `4CHN`, `6CHN`,
`8CHN`, `FLT4`, `FLT8` and the like), 31 samples or the oldest
Soundtracker files' 15, speed and tempo, and all of ProTracker 2's effects,
the E commands included. A MOD takes as many voices as it has channels,
from voice 0, while it plays.

| Word | Stack | Meaning |
|---|---|---|
| `MOD-PLAY` | ( addr u -- ior ) | play a MOD file held in memory; -330 if it is not one |
| `MOD-STOP` | ( -- ) | stop it |
| `MOD-PLAYING?` | ( -- flag ) | is one playing? |
| `MOD-LOOP` | ( flag -- ) | true: start again at the end, for ever; false: stop at the end (it stays set from one MOD to the next) |
| `MOD-POSITION` | ( -- order row ) | where it is: the place in the song's order list, and the row of that pattern (0-63) |
| `MOD-JUMP` | ( order -- ) | go to a place in the song |
| `MOD-INFO` | ( -- orders channels ) | the song's length and channels |
| `MOD-SAMPLES` | ( -- n ) | 31, or 15 for an old Soundtracker file (0 without a MOD) |
| `MOD-PATTERN` | ( order -- pattern ) | the pattern at a place in the song |
| `MOD-CELL` | ( order row channel -- x ) | one note of the song as the file holds it: 4 bytes, the first in the top 8 bits: the sample number's high 4 bits and the 12-bit period, then its low 4 bits, the effect and its parameter |

### MIDI files

Standard MIDI files (format 0 or 1) play from memory, as MOD files do, on
the instruments above: each General MIDI program is played by the nearest
of the eight, and channel 10 by the drums. The player follows tempo
changes, channel volume and expression, the sustain pedal, pitch bend and
the controllers that turn notes off.

| Word | Stack | Meaning |
|---|---|---|
| `MIDI-PLAY` | ( addr u -- ior ) | play a MIDI file held in memory; -330 if it is not one |
| `MIDI-STOP` | ( -- ) | stop it |
| `MIDI-PLAYING?` | ( -- flag ) | is one playing? |
| `MIDI-LOOP` | ( flag -- ) | start again at the end |
| `MIDI-TIME` | ( -- ms total-ms ) | how far it has played, and how long it is |
| `MIDI-SEEK` | ( ms -- ) | go to a time |

### MP3 and WAV files

MP3 and WAV files are played straight from the SD card, a piece at a time,
so they may be of any length. MP3 needs the RP2350's floating-point unit:
it is in the Pico 2 and Pico 2 W firmware (MPEG-1, 2 and 2.5 layer III, any
bit rate, mono or stereo). WAV files may be 8, 16 or 24-bit PCM, mono or
stereo, at any rate. One stream plays at a time; starting another stops it.

| Word | Stack | Meaning |
|---|---|---|
| `MP3-PLAY` | ( c-addr u -- ior ) | play an MP3 file (-21 on a board without MP3) |
| `WAV-PLAY` | ( c-addr u -- ior ) | play a WAV file |
| `STREAM-STOP` | ( -- ) | stop it |
| `STREAM-PLAYING?` | ( -- flag ) | is one playing? |
| `STREAM-TIME` | ( -- ms total-ms ) | how far it has played, and how long it is |
| `STREAM-SEEK` | ( ms -- ) | go to a time |
| `STREAM-INFO` | ( -- rate channels kbps ) | the file's sample rate, channels and bit rate (a WAV's worked out from its format) |

```forth
S" /music/song.mp3" MP3-PLAY THROW
BEGIN STREAM-PLAYING? WHILE STREAM-TIME DROP 1000 / . 500 MS REPEAT
```

The Music program (apps/media/music.fs) plays all four kinds of file,
reading their titles and artists from ID3 tags, WAV `INFO` lists, MOD
titles and MIDI text.

### Videos

AVI files with Motion-JPEG pictures and PCM sound play from the SD card:
`VIDEO-FRAME`, called often, shows the frame that is due by the sound's
clock and passes over the frames there was no time to draw, so the sound
never waits. Frames larger than the box are drawn at 1/2, 1/4 or 1/8 of
their size, centred. ffmpeg makes such a file from almost any video:

```sh
ffmpeg -i film.mp4 -vf "scale=320:-2,fps=15" -c:v mjpeg -q:v 5 -c:a pcm_s16le -ar 22050 -ac 1 film.avi
```

(on a Pico 1, `scale=240:-2,fps=12` keeps up better).

| Word | Stack | Meaning |
|---|---|---|
| `VIDEO-OPEN` | ( c-addr u -- ior ) | open an AVI file (closing any open one) |
| `VIDEO-FRAME` | ( -- flag ) | keep the sound fed and show the frame due now; false once it has all played |
| `VIDEO-CLOSE` | ( -- ) | stop and close it |
| `VIDEO-INFO` | ( -- w h fps*100 frames ) | its size, frame rate (times 100) and number of frames |
| `VIDEO-SOUND` | ( -- rate channels bits ) | its sound (0 0 0 if it has none) |
| `VIDEO-TIME` | ( -- ms total-ms ) | how far it has played, and how long it is |
| `VIDEO-SEEK` | ( ms -- ior ) | go to a time (needs the file's index; -21 without one) |
| `VIDEO-PAUSE` | ( flag -- ) | hold it, or let it go on |
| `VIDEO-BOX` | ( x y w h -- ) | the part of the screen it is shown in (the whole screen at first) |
| `VIDEO-SHOWN` | ( -- frame ) | the number of the frame on the screen, -1 before the first |

```forth
S" /videos/film.avi" VIDEO-OPEN THROW  PAGE CURSOR-OFF
BEGIN VIDEO-FRAME KEY? 0= AND WHILE REPEAT  VIDEO-CLOSE
```

## 5. Keyboard, power and hardware

| Word | Stack | Meaning |
|---|---|---|
| `KEY?` `KEY` `EKEY` `EKEY?` | | standard; `EKEY` includes modifier bits |
| `INKEY` | ( -- char \| 0 ) | the next key if one is waiting, else 0 |
| `KEY-DOWN?` | ( key -- flag ) | is this key held down right now? |
| `WAIT-KEY` | ( -- ) | wait for any key |
| `K-LEFT` `K-RIGHT` `K-UP` `K-DOWN` `K-HOME` `K-END` `K-PRIOR` `K-NEXT` `K-INSERT` `K-DELETE` `K-F1` ... `K-F12` `K-ESC` `K-ENTER` `K-BS` `K-TAB` | ( -- key ) | key codes |
| `K-SHIFT-MASK` `K-CTRL-MASK` `K-ALT-MASK` | ( -- u ) | modifier bits in `EKEY` values |
| `BATTERY` | ( -- percent ) | battery level, -1 if unknown |
| `CHARGING?` | ( -- flag ) | is the battery charging? |
| `BACKLIGHT` | ( 0-255 -- ) | screen brightness |
| `BACKLIGHT@` | ( -- n ) | the screen brightness, as the keyboard controller has it; -1 without the controller |
| `KBD-BACKLIGHT` | ( 0-255 -- ) | keyboard light |
| `KBD-BACKLIGHT@` | ( -- n ) | the keyboard light, as the controller has it; -1 without the controller |
| `POWER-OFF` | ( -- ) | switch the PicoCalc off (needs keyboard BIOS 1.4 or later) |
| `BIOS-VERSION` | ( -- n ) | keyboard controller firmware ("BIOS") version: 16 for 1.6, 17 for 1.7; 0 for versions before 1.6, which do not report it; -1 without the controller |
| `KEYBOARD?` `SD?` | ( -- flag ) | is the keyboard controller / an SD card present? |
| `.KBD` | ( -- ) | how the conversation with the keyboard controller is going: whether it answers, its BIOS version, requests and reads made and refused, the quiet times before refused and accepted transfers, the present pace, timeouts, garbled answers, and the bus lines |
| `CPU-TEMP` | ( -- n ) | chip temperature in tenths of a degree C |
| `CPU-MHZ` | ( -- n ) | system clock (`OPTION CPU-SPEED` sets it) |
| `CPU-MHZ?` | ( n -- flag ) | can the processor be set to n MHz (48 to 250, and a speed its clock can make)? |
| `LCD-MHZ` | ( n -- ) | LCD SPI clock; the default is the panel's rated 62.5 MHz, which an RP2350 at 150 MHz rounds down to 37.5 MHz. Many panels also work at 75 (`75 LCD-MHZ`); `OPTION LCD-SPEED` keeps one |
| `LCD-KHZ@` | ( -- n ) | the LCD SPI clock actually in use |
| `SCREEN-ON` | ( -- ) | count as a key press for `OPTION SCREEN-OFF`: light the screen again if it went dark, and start the minutes again (a slide show calls it; `VIDEO-FRAME` does it itself) |
| `RAW-KEYS` | ( flag -- ) | true: Ctrl-C is a key (code 3) rather than a break, for a terminal program; Brk still breaks |
| `REBOOT` | ( -- ) | restart CalcForth |
| `BOOTSEL` | ( -- ) | restart into the USB boot loader to install firmware |

`INKEY` returns the low 8 bits of the key code, so it can be compared with
the `K-` constants directly. Function keys F1-F10, arrows and the editing keys
all have codes; `Shift+Esc` is Brk.

### Settings that are kept: OPTION

As in MMBasic, `OPTION` sets something about the PicoCalc and keeps it
across power-off: it is put into effect at once (the processor's speed at
the next start) and again at every start-up. The options live in one 4 KB
sector of the Pico's flash, the last one below the part kept for the SD-card
UF2 loader (section 15); installing new firmware leaves them alone. The host
build keeps them in the file `$CALCFORTH_OPTIONS`, or `~/.calcforth-options`.
The Settings program (apps/settings) sets the same things from a menu.

```forth
OPTION LIST            \ every option: a * marks those changed
OPTION CPU-SPEED 200   \ the processor at 200 MHz: CalcForth restarts
OPTION FONT 0          \ small letters at the prompt from now on
OPTION INK BRIGHT-YELLOW
OPTION TZ Europe/London
OPTION VOLUME DEFAULT  \ back to the standard value
OPTION RESET           \ all of them back
```

| Option | Values | Standard | What it does |
|---|---|---|---|
| `CPU-SPEED` | 48-250 MHz | 125 (RP2040), 150 (RP2350) | the processor's clock, from the next start (MMBasic's `CPUSPEED` and its kHz, as in `OPTION CPUSPEED 200000`, work too) |
| `LCD-SPEED` | 10-80 MHz, such as 62.5 | 62.5 | the screen's SPI clock (the hardware makes the nearest it can at or below this: `LCD-KHZ@` gives it) |
| `FONT` | 0-2 | 1 | the console's font at start-up |
| `INK` `PAPER` | 0-15, or a name | 15, 0 | the console's colours at start-up: `BLACK RED GREEN YELLOW BLUE MAGENTA CYAN LIGHT-GREY GREY BRIGHT-RED BRIGHT-GREEN BRIGHT-YELLOW BRIGHT-BLUE BRIGHT-MAGENTA BRIGHT-CYAN WHITE` (the palette of section 2); the two may not be the same |
| `BACKLIGHT` | 16-255 | as the keyboard controller keeps it | the screen's brightness at start-up |
| `KBD-BACKLIGHT` | 0-255 | as the keyboard controller keeps it | the keyboard's light |
| `SCREEN-OFF` | 0-120 minutes | 0, never | turn the screen's light off after so long without a key; the next key lights it again, and does nothing else |
| `STATUS-BAR` | ON or OFF | ON | the status line at start-up |
| `VOLUME` | 0-100 | 60 | the loudness at start-up |
| `BAUD` | 300-921600 | 115200 | the USB-C serial port's speed (MMBasic's `BAUDRATE` works too) |
| `SERIAL` | ON or OFF | ON | copy the console to the USB-C serial port |
| `USB` | ON or OFF | ON | copy the console to the Pico's own USB port |
| `KEYBOARD` | `us` `uk` `de` `fr` `es` `it` `se` `no` `dk` `dvorak` | us | the layout of a Bluetooth keyboard (section 14): US, UK, German, French, Spanish, Italian, Swedish and Finnish, Norwegian, Danish, or US Dvorak |
| `TZ` | a zone name or POSIX rule | none (UTC) | the time zone at start-up, as `TZ` takes it (section 9); `REBOOT` keeps the zone in use instead |

Each takes `DEFAULT` (or `STANDARD`) for its standard value; flags also take
`YES` `NO` `TRUE` `FALSE`. `OPTION name` on its own shows one. A value that
is the standard one is not kept, so a later firmware's standard applies to
it. Writing the flash takes a moment, during which the sound stops; it is
written only when an option changes.

| Word | Stack | Meaning |
|---|---|---|
| `OPTION` | ( "name" "value" -- ) | set an option, put it into effect and keep it; `OPTION LIST` shows them, `OPTION RESET` puts them all back (a parsing word for the prompt and for files, as MMBasic's is) |
| `OPTION@` | ( c-addr u -- n ) | an option's value (flags as `TRUE` or `FALSE`, the backlights -1 if CalcForth leaves them alone), by name: `S" VOLUME" OPTION@` |
| `OPTION!` | ( n c-addr u -- ) | set an option and put it into effect, without keeping it yet (for a settings program, which then calls `SAVE-OPTIONS` once) |
| `OPTION$@` | ( c-addr u -- c-addr2 u2 ) | the text of an option that is text (`TZ`) |
| `OPTION$!` | ( c-addr2 u2 c-addr u -- ) | set a text option |
| `OPTION-DEFAULT` | ( c-addr u -- n ) | an option's standard value |
| `SAVE-OPTIONS` | ( -- ) | keep the options in flash, if they have changed |

**The processor's speed.** Faster runs Forth, the screen and decoding
quicker and uses more battery; slower saves it. Above the standard speed
CalcForth raises the core voltage a little (1.15 V above 133 MHz on the
RP2040 and above 150 MHz on the RP2350, 1.20 V above 200 MHz). The
peripheral clock follows the processor's, and the screen's and SD card's
buses are set from it (the screen's comes as near 62.5 MHz as the new
clock allows: `LCD-KHZ@` shows it); the Wi-Fi chip's bus is slowed to keep
within its limits. Not every chip runs at the highest speeds: so that a
speed a chip cannot manage does not leave the PicoCalc unable to start, the
first part of each start at a changed speed runs under the watchdog. If it hangs or
crashes, the PicoCalc starts again at the standard speed, says
`CalcForth did not start at 250 MHz, so OPTION CPU-SPEED is back to the
standard 125 MHz.`, and puts the option back.

**GPIO and ADC**, for the pins on the PicoCalc's headers (section 13 lists
them, and has UARTs, I2C, SPI, PWM and PIO for them):

| Word | Stack | Meaning |
|---|---|---|
| `PIN-INPUT` `PIN-OUTPUT` `PIN-PULLUP` `PIN-PULLDOWN` | ( pin -- ) | configure a GPIO |
| `PIN!` | ( flag pin -- ) | set an output |
| `PIN@` | ( pin -- flag ) | read a pin (any pin) |
| `ADC@` | ( channel -- u ) | 12-bit reading of ADC channel 2 (GP28) or 3 (VSYS / 3 on a Pico without Wi-Fi); 4 is the temperature sensor |
| `LED` | ( flag -- ) | the Pico's on-board LED |

The words that set a pin up or drive it refuse the pins the PicoCalc uses
(the screen's, the SD card's, the speakers' ...), and pins a UART or the
like has, with error -353 or -352 and a message naming the user. `ADC@`
refuses channels 0 and 1: GP26 and GP27 are the speakers, and reading them
would stop the sound.

## 6. Files

The SD card is FAT32 or exFAT, with long file names and directories. Paths
use `/`; relative paths start from the current directory. The card can be
removed and reinserted; CalcForth notices and remounts it.

The whole File-Access word set is available (`OPEN-FILE`, `READ-LINE`,
`WRITE-FILE`, ...). `INCLUDE name` and `INCLUDED` load source files, adding
`.fs` if the name has no extension and no such file exists. `REQUIRE name`
loads a file only once.

Shell words parse their arguments from the input line:

| Word | Meaning |
|---|---|
| `LS` [path], `DIR` | list a directory |
| `CD` path | change directory |
| `PWD` | print the current directory |
| `MKDIR` path, `RMDIR` path | make, remove a directory |
| `RM` file | delete a file |
| `MV` old new | rename or move |
| `CP` from to | copy a file |
| `CAT` file | print a file |
| `DF` | free and total space on the card |
| `FILE-EXISTS?` ( c-addr u -- flag ) | does a file exist? |
| `MOUNT` ( -- flag ), `UNMOUNT` ( -- ) | mount or release the card |
| `MAKE-DIR` ( c-addr u -- ior ) | make a folder, and any folders above it that are not there; 0 if it is there already |
| `DELETE-DIR` ( c-addr u -- ior ) | remove an empty folder |

Two words serve every kind of file id, and matter for streams (serial
ports, network connections, Bluetooth links, SSH, `CONSOLE-PORT`):
`READ-TIMEOUT` ( ms fileid -- ) sets how long `READ-FILE` waits for
anything to come (a file on the card never waits), and `READ-AVAILABLE`
( fileid -- n ) gives how many bytes can be read now without waiting, or -1
once a stream has ended and all of it has been read.

**The card as a USB drive.** `USB-DRIVE` lends the SD card to a computer on
the Pico's own USB port: the PicoCalc connects again as a USB drive as
well as the serial port, the card shows on the computer like a USB stick,
and CalcForth leaves it alone meanwhile (file words answer as if there
were no card). Ejecting the drive on the computer ends it, or a key on the
PicoCalc (it asks first if the computer may still be writing); the card is
then CalcForth's again. Settings' "Files and updates" page does the same
from a menu. A program can use the words themselves:

| Word | Stack | Meaning |
|---|---|---|
| `USB-DRIVE` | ( -- ) | lend the card until the computer ejects it or a key is pressed |
| `USB-DRIVE-ON` | ( -- ior ) | lend it: -21 if no computer is on the Pico's USB port, -300 if there is no card |
| `USB-DRIVE-OFF` | ( -- ) | take it back |
| `USB-DRIVE?` | ( -- n ) | 0 not lent; 1 offered to the computer; 2 the computer is using it; 3 the computer ejected it |

**Compressed data**: `INFLATE` ( fileid1 fileid2 -- ior ) decompresses raw
DEFLATE data (RFC 1951, as in ZIP files, EPUB books and PNG pictures) read
from fileid1, from where it stands, writing the result to fileid2. When it
ends, fileid1 is left just after the compressed data, so what follows it can
be read. It needs about 40 KB of memory while it runs (from the heap, else
the C heap); damaged data gives -331. The apps library's zip.fs uses it to
read ZIP files.

### Reading a directory

A program reads a directory's names one at a time, much as it reads the
lines of a file. Up to three directories can be open at once.

| Word | Stack | Meaning |
|---|---|---|
| `DIR-OPEN` | ( c-addr u -- dirid ior ) | open a directory; an empty name is the current one |
| `DIR-READ` | ( c-addr u1 dirid -- u2 flag ior ) | the next name into the buffer, as `READ-LINE` gives a line: flag is false when there are no more; `.` and `..` are left out |
| `DIR-INFO` | ( dirid -- ud time flag ) | the entry just read: its size, when it was last changed (FAT's date and time: year − 1980, month and day in the top 16 bits, hours, minutes and seconds / 2 below; 0 if not known), and true for a directory |
| `DIR-CLOSE` | ( dirid -- ior ) | close it |

The iors are those of the file words: −38 for a directory that is not
there, −300 with no card, −69 when three are open already, and −70 or −62
for a dirid that is not open.

```forth
CREATE NAME-BUF 64 ALLOT
: FILES ( -- )   \ the names in the current directory, with their sizes
  S" " DIR-OPEN THROW >R
  BEGIN NAME-BUF 64 R@ DIR-READ THROW WHILE
    NAME-BUF SWAP TYPE SPACE  R@ DIR-INFO IF ." (dir)" 2DROP DROP ELSE DROP D. THEN CR
  REPEAT DROP
  R> DIR-CLOSE THROW ;
```

### Blocks

Blocks are kept in a file, `blocks.fb` in the current directory unless `USE`
names another. Block u lives at byte offset u x 1024; the file grows as needed.
`BLOCK`, `BUFFER`, `UPDATE`, `SAVE-BUFFERS`, `FLUSH`, `LOAD`, `THRU`,
`LIST` and `SCR` work as the standard says.

| Word | Meaning |
|---|---|
| `USE` name | use another block file |

## 7. The screen editor

`EDIT name` (or `ED name`) opens a file in the full-screen editor, creating it
if needed. `EDIT` alone reopens the last file. `EDIT-FILE ( c-addr u -- )`
does the same with a string. Forth source is coloured: definitions, comments,
strings, numbers and control-flow words each have their own colour.

| Key | Action |
|---|---|
| Arrows, Home, End, PgUp, PgDn | move |
| Ctrl+Home, Ctrl+End | top, bottom of the file |
| Ctrl-A, Ctrl-E | start, end of the line |
| F2 or Ctrl-S | save |
| F5 or Ctrl-R | save, leave and `INCLUDE` the file |
| Esc, F10, Ctrl-Q or Ctrl-X | leave (asks before discarding changes) |
| Ctrl-F, F3 | find, find next |
| Ctrl-G | go to a line number |
| Ctrl-K | cut the line (repeat to cut several) |
| Ctrl-C | copy the line |
| Ctrl-U or Ctrl-V | paste the cut or copied lines |
| Ins | overwrite mode |
| Tab | indent to the next multiple of 4 columns |
| Ctrl-L | redraw the screen |
| F1 | key help |

The bottom line reminds you of the most used keys, in as many words as the
font leaves room for; F1 shows them all.

## 8. Memory

| Word | Stack | Meaning |
|---|---|---|
| `ALLOCATE` `FREE` `RESIZE` | | standard, from the heap |
| `HEAP-UNUSED` | ( -- u ) | free heap bytes |
| `.FREE` | ( -- ) | dictionary and heap space left |
| `UNUSED` | ( -- u ) | free dictionary bytes |
| `W@` `W!` | ( addr -- u ) ( u addr -- ) | 16-bit fetch, store |
| `L@` `L!` | ( addr -- u ) ( u addr -- ) | 32-bit fetch, store |

**PSRAM**: the PicoCalc's 8 MB PSRAM chip is not in the processor's address
space; these words copy data in and out. PSRAM addresses run from 0 to
`PSRAM-SIZE` - 1. The chip is driven at about 20 MHz, and at start-up
CalcForth reads its ID and measures how late its answers arrive on this board,
so reads line up whatever the board's timing.

| Word | Stack | Meaning |
|---|---|---|
| `PSRAM-SIZE` | ( -- u ) | bytes of PSRAM, 0 if none was found |
| `.PSRAM` | ( -- ) | what start-up found: size, chip ID, SPI clock and read delay, or why there is none |
| `PSRAM@` `PSRAM!` | ( paddr -- x ) ( x paddr -- ) | cell |
| `PSRAMC@` `PSRAMC!` | ( paddr -- char ) ( char paddr -- ) | byte |
| `>PSRAM` | ( addr paddr u -- ) | copy u bytes to PSRAM |
| `PSRAM>` | ( paddr addr u -- ) | copy u bytes from PSRAM |

## 9. Time

| Word | Stack | Meaning |
|---|---|---|
| `TIME&DATE` | ( -- sec min hour day month year ) | standard |
| `SET-TIME` | ( sec min hour day month year -- ) | set the clock |
| `.TIME` | ( -- ) | print date and time |
| `MS` | ( u -- ) | wait u milliseconds |
| `US` | ( u -- ) | wait u microseconds |
| `SECONDS` | ( u -- ) | wait u seconds |
| `TICKS` | ( -- u ) | milliseconds since start-up |
| `UTIME` | ( -- ud ) | microseconds since start-up |
| `TIME-IT` | ( i\*x xt -- j\*x ) | run xt and print how long it took |
| `TZ` | ( c-addr u -- ) | time zone with daylight saving time: a zone name such as `S" America/New_York" TZ`, or a POSIX rule such as `S" EST5EDT,M3.2.0,M11.1.0" TZ` |
| `TZ@` | ( -- c-addr u ) | the zone set by `TZ`, or an empty string |
| `TZ-NAME` | ( n -- c-addr u ) | the n-th of the names `TZ` knows (from 0), or 0 0 past the last: for a list to choose from |
| `TIMEZONE` | ( minutes -- ) | a fixed offset from UTC instead, e.g. `-300 TIMEZONE` |
| `TIMEZONE@` | ( -- minutes ) | the offset in use now, daylight saving included |
| `UTC-TIME&DATE` | ( -- sec min hour day month year ) | the time in UTC |
| `.UTC` | ( -- ) | print the date and time in UTC |
| `CLOCK-SET?` | ( -- flag ) | has the clock been set since power-up (by NTP, `SET-TIME`, or before a `REBOOT`)? |

The clock runs in UTC; `TIME&DATE`, `SET-TIME`, `.TIME`, the status line and
file dates use local time. With `TZ`, local time moves to and from daylight
saving time by itself, and `.TIME` adds the zone's abbreviation
(`2026-12-09 14:52:07 EST`). `TZ` knows these names: America/New_York,
America/Chicago, America/Denver, America/Phoenix, America/Los_Angeles,
America/Anchorage, Pacific/Honolulu (and US/Eastern, US/Central,
US/Mountain, US/Arizona, US/Pacific, US/Alaska, US/Hawaii), America/Toronto,
America/Vancouver, America/Halifax, America/St_Johns, America/Puerto_Rico,
America/Mexico_City, America/Sao_Paulo, America/Argentina/Buenos_Aires,
Europe/London, Dublin, Lisbon, Paris, Berlin, Madrid, Rome, Amsterdam,
Brussels, Vienna, Zurich, Stockholm, Oslo, Copenhagen, Warsaw, Prague,
Budapest, Athens, Helsinki, Kyiv, Bucharest, Moscow and Istanbul,
Africa/Lagos, Johannesburg and Nairobi, Asia/Dubai, Kolkata, Shanghai,
Hong_Kong, Singapore, Tokyo and Seoul, Australia/Perth, Darwin, Adelaide,
Brisbane, Sydney and Melbourne, Pacific/Auckland, and UTC. Anywhere else,
give the POSIX rule, which is the last line of the zone's file in a computer's
`/usr/share/zoneinfo`: `std offset dst [offset],start[/time],end[/time]`,
offsets in hours west of UTC, and `Mm.w.d` meaning day d (0 = Sunday) of week
w (5 = last) of month m, at 02:00 unless `/time` says otherwise.

The PicoCalc has no battery-backed clock: the time and zone are kept across
`REBOOT` but must be set again after power-up. The exception is a keyboard
controller running JackCarterSmith's custom BIOS, which keeps the STM32's own
clock: CalcForth reads it at start-up when its type register says so, and
`BIOS-CLOCK!` sets it (section 5). The Pico 2 W firmware sets the
clock from the internet each time Wi-Fi connects (NTP, section 12), so only
the time zone needs keeping: `OPTION TZ America/New_York` keeps it in flash
for every start (section 5), as a line such as `S" America/New_York" TZ` in
`autoexec.fs` also would.

## 10. Random numbers

| Word | Stack | Meaning |
|---|---|---|
| `RANDOM` | ( -- u ) | 32 random bits |
| `RND` | ( n -- 0..n-1 ) | random number below n |
| `FRANDOM` | ( F: -- r ) | random float in [0, 1) |
| `SEED` | ( u -- ) | restart the generator from a fixed seed, to repeat a sequence (it is seeded from the timer and temperature sensor at start-up) |

## 11. Tools

| Word | Stack | Meaning |
|---|---|---|
| `WORDS` | ( -- ) | list the words in the first search-order word list |
| `APROPOS` name | ( -- ) | list words whose names contain a string |
| `SEE` name | ( -- ) | decompile a word |
| `.S` `F.S` | ( -- ) | show the data / float stack |
| `DUMP` | ( addr u -- ) | hex dump |
| `ID.` | ( nt -- ) | print a word's name |
| `>NAME` | ( xt -- nt \| 0 ) | name token of an execution token |
| `ORDER` | ( -- ) | show the search order |
| `VOCABULARY` name | ( -- ) | make a vocabulary |
| `HELP` `.ABOUT` `.VERSION` | ( -- ) | information |
| `H.` `DEC.` `BIN.` `UD.` | ( n -- ) | print in hex, decimal, binary; unsigned double |
| `BINARY` `OCTAL` | ( -- ) | set `BASE` |
| `S>NUMBER?` | ( c-addr u -- d flag ) | convert a string with the interpreter's rules |
| `COMPILE-ONLY` | ( -- ) | mark the last word compile-only |
| `+TO` name | ( n -- ) | add to a `VALUE` |
| `VERSION$` | ( -- c-addr u ) | the firmware's version, as `1.3.2` |
| `FIRMWARE$` | ( -- c-addr u ) | which firmware this is: `calcforth-pico.uf2`, `calcforth-pico2.uf2` or `calcforth-pico2w.uf2` (`calcforth-host` on a computer) |
| `>BASE64` | ( c-addr u buf -- buf u2 ) | bytes as base64 (RFC 4648) into buf, which needs 4 characters for each 3 bytes or part of 3 |
| `BASE64>` | ( c-addr u buf -- buf u2 ) | base64 text back to bytes (3 for each 4 characters at most); spaces and line ends are passed over; u2 is -1 if it is not base64 |
| `CRC16` | ( u1 c-addr u -- u2 ) | CRC-16/XMODEM (polynomial $1021) of the bytes, carried on from u1: start with 0 |
| `CRC32` | ( u1 c-addr u -- u2 ) | CRC-32 as ZIP and PNG have it, carried on from u1: start with 0 |
| `SHA256-INIT` | ( -- ) | start a SHA-256 |
| `SHA256-ADD` | ( c-addr u -- ) | add bytes to it |
| `SHA256-END` | ( -- c-addr 32 ) | the hash of all the bytes added since `SHA256-INIT`, 32 bytes |

### Background jobs

A job is a word run again and again (or once), at the moments CalcForth
waits: while `KEY`, `EKEY` and the prompt wait for a key, during `MS`, and
wherever a program calls `PAUSE`. It suits a clock on the screen, a check
of the network now and then, or a reminder. A job runs to its end each
time, on the stacks of whatever was waiting, so it must be quick and leave
the stacks as it found them. One that fails is stopped, with a note of its
error; one that leaves the stacks deeper or shallower is stopped too, and
the stacks are put back. A job runs interpreting, even while a definition
is being typed, and `BASE` is put back after it. Brk while a job runs stops
the job and, as always, what was waiting.

| Word | Stack | Meaning |
|---|---|---|
| `EVERY` | ( xt ms -- id ) | run xt every ms milliseconds (0: whenever possible, at most every 10 ms); the job's number, or -1 if all 16 places are taken |
| `AFTER` | ( xt ms -- id ) | run xt once, after ms |
| `STOP-JOB` | ( id -- ) | stop a job |
| `STOP-JOBS` | ( -- ) | stop them all |
| `JOBS` | ( -- ) | list them |
| `JOB?` | ( id -- ms xt \| 0 ) | a job's word and its period (below 0 for one that runs once), or 0 if there is none |
| `PAUSE` | ( -- ) | run the jobs that are due (a loop of a program's own calls it to let them run) |
| `IDLE-XT!` | ( xt \| 0 -- ) | a word of your own for the waits to run every 10 ms as well, after the jobs (0: none) |

```forth
: CLOCK-CORNER  41 0 AT-XY .TIME ;      \ the time in the top right corner
' CLOCK-CORNER 1000 EVERY DROP
```

### Other extra words

Stack: `-ROT` `2NIP` `2TUCK` `-2ROT` `3DUP` `3DROP` `RDROP` `UNDER+`
`SP@` `SP!` `RP@` `RP!` `PERFORM` ( addr -- ) executes the xt stored at addr.
Arithmetic: `ARSHIFT` `<=` `>=` `CLAMP` ( n lo hi -- n' ) `SQUARE`
`D+!` `BOUNDS` `CELL` `CELL-` `ON` `OFF` `TIMES` ( xt n -- ).
Strings: `PLACE` `+PLACE` ( c-addr u dest -- ) counted-string build,
`UPPER` `LOWER` ( c-addr u -- ) in place, `-LEADING`, `S=` `S=I`
( c-addr1 u1 c-addr2 u2 -- flag ) exact and case-insensitive comparison,
`CENTER` ( c-addr u -- ) print centred.
Floating point: `F=` `F<>` `F>` `F0>` `FPICK` `FNIP` `FTUCK` `F2*` `F2/`
`FSQUARE` `FCBRT` `FHYPOT` `FMOD` `FFRAC` `1/F` `FROUND>S` `F+!` `F,`
`F.R` ( F: r ) ( width places -- ), `PI`, `DEG>RAD`, `RAD>DEG`.
Structures: `WFIELD:` (16-bit field) beside the standard `FIELD:` and `CFIELD:`.
Loops: `K` is the third loop index.
Other: `NOOP` ( -- ) does nothing (a harmless action for a `DEFER` or a
table of execution tokens).

## 12. Networking (Pico 2 W)

The `calcforth-pico2w.uf2` firmware drives the Pico 2 W's wireless chip:
Wi-Fi, IPv4 with DHCP and DNS, TCP and UDP, TLS for HTTPS, NTP time and a
telnet console. The status line shows `WiFi` while connected (`WiFi..` while
joining, `WiFi+T` with a telnet client attached).

### Getting connected

`WIFI-SETUP` scans for networks, lets you pick one by number, asks for the
password (typed as asterisks), connects, and offers to save the settings in
`/forth/wifi.cfg` so the PicoCalc joins that network by itself at every
start-up. The password is stored in that file as plain text; `WIFI-FORGET`
deletes it. From a program, `WIFI-CONNECT` does the same without questions:

```forth
S" MyNetwork" S" my password" WIFI-CONNECT THROW
.WIFI
```

| Word | Stack | Meaning |
|---|---|---|
| `WIFI-SETUP` | ( -- ) | choose a network, connect, offer to save it |
| `WIFI-SCAN` | ( -- ) | list nearby networks, strongest first |
| `WIFI-CONNECT` | ( c-addr1 u1 c-addr2 u2 -- ior ) | join network 1 with password 2 (empty for an open network) and wait for an address, up to a minute |
| `WIFI-JOIN` | ( c-addr1 u1 c-addr2 u2 -- ) | start joining in the background and return at once |
| `WIFI-WAIT` | ( ms -- flag ) | wait until connected; false if it failed or took too long |
| `WIFI?` | ( -- flag ) | connected, with an address? |
| `WIFI-STATUS` | ( -- n ) | 3 connected, 2 waiting for an address, 1 joining, 0 off; -1 failed, -2 network not found, -3 password rejected |
| `.WIFI` | ( -- ) | show the connection, addresses and signal strength |
| `RSSI` | ( -- n ) | signal strength in dBm |
| `WIFI-DISCONNECT` | ( -- ) | leave the network |
| `WIFI-ON` `WIFI-OFF` | ( -- ) | power the radio up, or down (closing every connection) |
| `WIFI-FORGET` | ( -- ) | delete the saved settings |
| `WIFI-COUNTRY` | ( c-addr u -- ) | two-letter country code for the radio rules, e.g. `S" US"`; before the radio starts (`WIFI-SETUP` saves it) |
| `WIFI-HOSTNAME` | ( c-addr u -- ) | the name the PicoCalc gives the router (default `picocalc`) |

If a network that has worked goes away (out of range, router restarted),
CalcForth keeps trying to rejoin it every 20 seconds until it is back or
`WIFI-DISCONNECT` says otherwise.

WPA2 and WPA3 networks are both tried; WPA2/WPA3 "enterprise" networks (with
a user name) are not supported, and neither is 5 GHz: the chip works on
2.4 GHz only.

### Addresses and names

IPv4 addresses are single numbers: 10.0.0.23 is `$0A000017`. `.IP` prints one
in the usual form.

| Word | Stack | Meaning |
|---|---|---|
| `IP-ADDRESS` | ( -- ipaddr ) | the PicoCalc's address |
| `.IP` | ( ipaddr -- ) | print an address |
| `RESOLVE` | ( c-addr u -- ipaddr ior ) | look a name up in DNS (a dotted address is converted directly) |
| `PING` name | ( -- ) | send four pings and show the replies |

### Connections are file ids

A TCP connection is a file id, so `READ-LINE`, `READ-FILE`, `WRITE-LINE`,
`WRITE-FILE`, `FLUSH-FILE`, `CLOSE-FILE` and even `INCLUDE-FILE` work on it.
`WRITE-LINE` ends lines with CR LF, as network protocols expect. `READ-FILE`
returns as soon as some data has arrived; 0 bytes means the other end closed
the connection. `READ-LINE` accepts CR LF, LF or CR line ends.

```forth
S" example.com" 80 TCP-CONNECT THROW VALUE WEB
S" HEAD / HTTP/1.0" WEB WRITE-LINE THROW
S" " WEB WRITE-LINE THROW
CREATE LINE 256 ALLOT
: SHOW  BEGIN LINE 256 WEB READ-LINE THROW WHILE LINE SWAP TYPE CR REPEAT DROP ;
SHOW  WEB CLOSE-FILE THROW
```

| Word | Stack | Meaning |
|---|---|---|
| `TCP-CONNECT` | ( c-addr u port -- fileid ior ) | connect to a host name or address |
| `TLS-CONNECT` | ( c-addr u port -- fileid ior ) | the same, encrypted with TLS |
| `TCP-LISTEN` | ( port -- fileid ior ) | accept connections on a port |
| `TCP-ACCEPT` | ( fileid1 -- fileid2 ior ) | wait for the next connection to a listening file id |
| `TCP-ACCEPT?` | ( fileid -- flag ) | is a connection waiting? |
| `SOCKET-AVAILABLE` | ( fileid -- n ) | bytes that can be read without waiting; -1 once the other end has closed |
| `SOCKET-TIMEOUT` | ( ms fileid -- ) | how long reads, `TCP-ACCEPT` and `UDP-RECEIVE` wait before ior -314 (0 = for ever; listeners start at for ever, everything else at 30 s) |
| `SOCKET-PEER` | ( fileid -- ipaddr port ) | the other end of a connection |
| `UDP-OPEN` | ( port -- fileid ior ) | a UDP socket on a port (0 picks one) |
| `UDP-SEND` | ( c-addr u ipaddr port fileid -- ior ) | send a datagram (at most 1472 bytes) |
| `UDP-RECEIVE` | ( c-addr u fileid -- u2 ipaddr port ior ) | wait for a datagram and copy up to u bytes of it |

`CLOSE-FILE` closes connections, listeners and UDP sockets alike. Up to 12
network connections can be open at once; they share the 16 file ids with
files on the SD card. A TLS connection needs about 25 KB of RAM while it is
open, which allows three or four at a time. Waiting for the network never blocks the PicoCalc:
the keyboard keeps working, and Brk or Ctrl-C ends the wait with ior -28.

### The web

| Word | Stack | Meaning |
|---|---|---|
| `HTTP-GET` | ( c-addr u -- fileid ior ) | fetch a URL; the file id reads the body |
| `HTTP-POST` | ( c-addr1 u1 c-addr2 u2 c-addr3 u3 -- fileid ior ) | send body 1, of content type 2, to URL 3 |
| `HTTP-STATUS` | ( -- n ) | the status code of the last request (200, 404, ...) |
| `HTTP-REQUEST` | ( body u type u url u method u -- fileid ior ) | any method (`PUT`, `DELETE`, `PATCH`, ...), with a body of a content type (0 0 for none) |
| `HTTP-HEADER` | ( c-addr u -- ) | a header line for the next request, such as `S" Authorization: Bearer abc"`; several may be given; they go with that request only, and not to another host if it is redirected |
| `HTTP-LENGTH` | ( -- n ) | the length of the last response's body, or -1 if it did not say (chunked) |
| `HTTP-TYPE` | ( -- c-addr u ) | the last response's content type, in lower case and without its parameters (`image/png`) |
| `CURL` url | ( -- ) | show a page or text file on the screen |
| `WGET` url [file] | ( -- ) | save a URL to the SD card (the name defaults to the last part of the URL) |
| `INCLUDE` url | ( -- ) | load Forth source from the web; `INCLUDED` and `REQUIRE` accept URLs too |

URLs start with `http://` or `https://` and may be up to 1,535 characters
long, the query included (a longer one is refused with -317). Redirects are
followed, up to five of them, to addresses as long (GitHub sends release
files from signed ones of about 950 characters); one longer is refused, not
followed cut short. Chunked and fixed-length bodies are decoded as they are
read. A request for a missing page still gives a file id with the error
page; check `HTTP-STATUS`. `CURL` and `WGET` report the status themselves,
and `INCLUDE` refuses anything but a 2xx answer. Text from the web is UTF-8;
`CURL` shows accented letters and common punctuation, and `?` for the rest.

```forth
INCLUDE https://example.org/forth/tools.fs
WGET https://example.org/forth/game.fs
S" https://api.example.org/data" HTTP-GET THROW VALUE ANSWER
```

**Certificates.** HTTPS and `TLS-CONNECT` always encrypt (TLS 1.2), but
until certificates are loaded they do not check who is at the other end.
`TLS-CA file` loads one or more trusted root certificates in PEM form from the
SD card; from then on a connection whose certificate does not lead to one of
them, or does not match the host name, fails with -316. Most web sites chain
to a handful of roots (for example ISRG Root X1 for Let's Encrypt), so a small
file is enough. Certificate dates are not checked. `TLS-CA-OFF` stops
checking.

| Word | Stack | Meaning |
|---|---|---|
| `TLS-CA` file | ( -- ) | trust the certificates in a PEM file |
| `TLS-CA-FILE` | ( c-addr u -- ior ) | the same, for programs |
| `TLS-CA?` | ( -- flag ) | are certificates being checked? |
| `TLS-CA-OFF` | ( -- ) | stop checking certificates |

The apps library has a file of the roots most sites chain to,
`apps/lib/roots.pem` (Let's Encrypt's, DigiCert's, Sectigo's and
USERTrust's), which the app updater loads.

### Time from the network

Each time Wi-Fi connects, CalcForth asks `pool.ntp.org` for the time and sets
the clock, then asks again every six hours to correct the drift of the
Pico's crystal. If an attempt fails it tries again after a minute, then two,
four and so on, up to an hour apart. The answer's timestamps and the round
trip set the clock to within a few milliseconds of the server, and `TZ` or
`TIMEZONE` (section 9) turn it into local time.

| Word | Stack | Meaning |
|---|---|---|
| `NTP-SYNC` | ( -- ior ) | set the clock now |
| `NTP-SERVER` | ( c-addr u -- ) | use another time server (a name or a dotted address) |
| `NTP-SERVER@` | ( -- c-addr u ) | the time server in use |
| `.NTP` | ( -- ) | the server, when the clock was last set and by how much it moved, the round trip, and when the next check is due |

### Remote console

`TELNET-ON` lets a computer on the same network use the PicoCalc's console
with any telnet program (`telnet 10.0.0.23`). Everything shown on the screen
goes to the telnet client as well, and what it types arrives as keystrokes,
so the line editor and the screen editor work remotely. One client at a time.
Telnet is not encrypted: set a password, and use it only on networks you
trust.

| Word | Stack | Meaning |
|---|---|---|
| `TELNET-ON` | ( -- ) | listen on port 23 (it waits for Wi-Fi if necessary) |
| `TELNET-OFF` | ( -- ) | stop, disconnecting any client |
| `TELNET-PASSWORD` | ( c-addr u -- ) | ask clients for this password (an empty string turns it off) |

### SSH

CalcForth can use other computers over SSH, encrypted, as the Terminal
program does (apps/net/terminal.fs, with telnet and plain TCP as well). An
SSH connection is a file id like a TCP connection: once a shell is open,
`READ-FILE`, `WRITE-FILE`, `SOCKET-AVAILABLE`, `SOCKET-TIMEOUT` and
`CLOSE-FILE` work on it, with what the shell shows and what is typed to it.

| Word | Stack | Meaning |
|---|---|---|
| `SSH-OPEN` | ( c-addr u port -- fileid ior ) | connect and agree the keys; the server's host key is then known, the user not yet logged in |
| `SSH-HOST-KEY` | ( fileid -- c-addr u ) | the server's host key: its type and SHA-256 fingerprint, as OpenSSH shows them (`ssh-ed25519 SHA256:jkL0...`) |
| `SSH-LOGIN` | ( c-addr1 u1 c-addr2 u2 fileid -- ior ) | log in as user 2 with password 1: by password, or, if the server wants it, by keyboard-interactive with the password as each answer; -341 if refused (try again on the same connection) |
| `SSH-SHELL` | ( cols rows c-addr u fileid -- ior ) | open a session with a pseudo-terminal of that size and type (`S" xterm"`), and a shell in it |
| `SSH-RESIZE` | ( cols rows fileid -- ) | tell the shell the window's new size |
| `SSH-EXEC` | ( c-addr u fileid -- ior ) | instead of a shell, run a command: the file id then reads its output |
| `SSH-SUBSYSTEM` | ( c-addr u fileid -- ior ) | instead of a shell, start a subsystem, such as `S" sftp"` (the apps library's sftp.fs speaks SFTP over it) |

What it speaks:

- key exchange: curve25519-sha256 (and its @libssh.org name) and
  ecdh-sha2-nistp256, with OpenSSH's strict key exchange (against the
  Terrapin attack) when the server offers it; a new exchange the server
  starts later is followed, with the same host key required;
- host keys: ssh-ed25519, ecdsa-sha2-nistp256, rsa-sha2-512 and
  rsa-sha2-256 (RSA keys of up to 8192 bits);
- ciphers: aes128-gcm@openssh.com, aes256-gcm@openssh.com, aes128-ctr and
  aes256-ctr, the last two with hmac-sha2-256 or hmac-sha2-256-etm@openssh.com;
- logging in by password or keyboard-interactive (not by key).

These are what OpenSSH, Dropbear and most other servers offer. **Checking the
host key is the program's job**: SSH-OPEN gives the key, and a program should
compare it with the one it has seen before for that server, to know that it
is talking to the right computer. The Terminal program keeps the keys
trusted in `apps/net/known_hosts` (a line each: the server, then the key) and
asks before trusting a new one; a changed key stops it with a warning.

```forth
CREATE IN 512 ALLOT
S" 10.0.0.5" 22 SSH-OPEN THROW VALUE SH
SH SSH-HOST-KEY TYPE CR                        \ check it!
S" my password" S" paul" SH SSH-LOGIN THROW
53 26 S" xterm" SH SSH-SHELL THROW
S\" uptime\r" SH WRITE-FILE THROW
2000 MS  SH SOCKET-AVAILABLE 0 MAX 512 MIN IN SWAP SH READ-FILE THROW IN SWAP TYPE
SH CLOSE-FILE THROW
```

**An SFTP server.** CalcForth can also be the server, for SFTP alone: a
computer's `sftp` or `scp`, or a file manager such as WinSCP or Cyberduck,
then reaches the SD card over Wi-Fi. It logs in anyone who gives the
password set (any user name), offers no shell, and serves the files under
one folder. Its host key (ecdsa-sha2-nistp256) is made the first time and
kept in a file, so a computer can trust it. The Share files program
(apps/net/share.fs) runs it beside its web page.

| Word | Stack | Meaning |
|---|---|---|
| `SFTPD-KEY` | ( c-addr u -- ior ) | the host key from a file, made and kept there the first time |
| `SFTPD-FINGERPRINT` | ( -- c-addr u ) | its fingerprint, as `ssh` shows it (`SHA256:...`) |
| `SFTPD-PASSWORD` | ( c-addr u -- ) | the password clients must give |
| `SFTPD-ROOT` | ( c-addr u -- ) | the folder clients see as `/` |
| `SFTPD-SESSION` | ( fileid -- ior ) | serve one client on a connection that `TCP-ACCEPT` gave, until it goes |
| `SFTPD-COUNTS` | ( -- read written ) | the files read and written since start-up |

A connection needs about 28 KB of RAM while it is open. The errors:

| ior | Meaning |
|---|---|
| -340 | no key exchange, host key, cipher or MAC that both ends know |
| -341 | the user name or password was refused |
| -342 | the host key's signature did not check out, or the key changed in a new exchange |
| -343 | the server broke the protocol, or a packet was damaged |

### Network errors

| ior | Meaning |
|---|---|
| -310 | the network is down (not connected) |
| -311 | host not found |
| -312 | connection refused |
| -313 | connection reset |
| -314 | timed out |
| -315 | TLS handshake failed |
| -316 | certificate not trusted, or for another name |
| -317 | HTTP failure: bad or too long URL, bad answer, or too many redirects |
| -318 | out of network memory or connections |
| -319 | Wi-Fi password rejected |
| -320 | Wi-Fi network not found |
| -321 | Wi-Fi connection failed |
| -322 | no Wi-Fi on this board |
| -323 | connection closed |
| -324 | port already in use |
| -340 to -343 | SSH (above) |

**Pins.** On a Pico 2 W, GP23, GP24, GP25 and GP29 belong to the wireless
chip, so the `PIN-` words refuse them and `ADC@` refuses channel 3. The
on-board LED is wired to the wireless chip; `LED` starts the radio to reach it.

## 13. Serial ports, buses and pins

Most of the Pico's pins are the PicoCalc's own: the screen, the SD card, the
keyboard controller, the PSRAM and the speakers. Free for other things are
the side header **J703** (pin 1 3.3 V, pins 2 to 7 GP2, GP3, GP4, GP5, GP21,
GP28, pin 8 ground), where GP2, GP3 and GP21 belong to the PSRAM until
`PSRAM-OFF` lets them go, and GP28 is also analogue input 2; and on a Pico or
Pico 2 without Wi-Fi, the LED's GP25. The other header, **J702**, has UART0
(pin 2 RX on GP1, pin 3 TX on GP0), which the USB-C port's serial chip shares
with the console. The pins are 3.3 V: a level shifter is needed for 5 V or
RS-232.

The words in this section, and `PIN-OUTPUT` and its kin, refuse a pin the
PicoCalc uses with error -353 and say what has it (`those pins cannot do
that: GP10 is used by the screen`), and a pin another of these words has
with -352 (`in use already: GP28 is in use by a UART (PIO)`). Reading a pin
with `PIN@` is always allowed. `.PINS` lists every pin: what has it, where
the free ones are found, and what a program has it for now.

| Word | Stack | Meaning |
|---|---|---|
| `.PINS` | ( -- ) | every pin: the PicoCalc's use, the header pin, and what has it now |
| `ERROR$` | ( n -- c-addr u ) | what an error code means, with what the word that gave it said (as `THROW` would show it) |

### UARTs

A UART is a file id, as a network connection is: `READ-FILE`, `READ-LINE`,
`WRITE-FILE`, `WRITE-LINE`, `FLUSH-FILE` and `CLOSE-FILE` work on it.

| Word | Stack | Meaning |
|---|---|---|
| `UART-OPEN` | ( baud tx rx -- fileid ior ) | open a serial port on two pins, or one-wire on one (tx = rx); 50 to 4000000 baud |
| `UART-BAUD` | ( baud fileid -- ) | change the speed |
| `UART-BAUD@` | ( fileid -- baud ) | the speed in use |
| `UART-FORMAT` | ( bits parity stops fileid -- ) | 5 to 8 bits, parity 0 none / 1 odd / 2 even, 1 or 2 stop bits (UART0 and UART1; a PIO port is 8N1) |
| `UART-TIMEOUT` | ( ms fileid -- ) | how long a read waits for its first byte (0, as it starts: for ever) |
| `UART-AVAILABLE` | ( fileid -- u ) | bytes received and waiting |
| `UART-KEY` | ( fileid -- char ) | the next byte (-351 if the timeout passes) |
| `UART-EMIT` | ( char fileid -- ) | send a byte |
| `UART-CLEAR` | ( fileid -- ) | forget what has been received |

Which UART a port gets depends on its pins: **UART0** on GP0 and GP1 (the
console stays on the screen and USB meanwhile, and goes back to UART0 when
the port is closed), **UART1** on GP4 and GP5, or on GP8 and GP9 (the
keyboard controller's spare serial link, its UART3, for controller firmware
that uses it), and on any other free pins a UART made with **PIO**, up to
four ports at once. A read waits for at least one byte and returns what has
come; `FLUSH-FILE` waits until the last byte has gone. Brk or Ctrl-C ends a
wait with -28. Each port keeps the last 1 KB received.

A **one-wire** port (the same pin given as TX and RX) is the bus of Icom's
CI-V and similar: the PicoCalc only pulls the line low, an internal pull-up
(or the radio's) holds it high, and the port hears what it sends, as every
device on such a bus does:

```forth
\ An Icom radio on GP28, 19200 baud, address $94: ask its frequency
19200 28 28 UART-OPEN THROW VALUE CIV   300 CIV UART-TIMEOUT
CREATE ASK  $FE C, $FE C, $94 C, $E0 C, $03 C, $FD C,
ASK 6 CIV WRITE-FILE THROW  CIV FLUSH-FILE THROW
PAD 40 CIV READ-FILE THROW  PAD SWAP DUMP   \ our 6 bytes, then the answer
```

The Terminal app (apps/net) uses these ports as well as the network.

### I2C

| Word | Stack | Meaning |
|---|---|---|
| `I2C-OPEN` | ( khz sda scl -- ) | an I2C bus as controller, 1 to 1000 kHz (one bus at a time; opening another closes the first) |
| `I2C-CLOSE` | ( -- ) | let the bus go: its two pins return to plain inputs, free for other uses |
| `I2C-WRITE` | ( c-addr u addr -- ior ) | send bytes to a device |
| `I2C-READ` | ( c-addr u addr -- ior ) | read bytes from it |
| `I2C-EXCHANGE` | ( c-addr1 u1 c-addr2 u2 addr -- ior ) | send, then read after a repeated start (a register's contents, typically) |
| `I2C-REG@` | ( reg addr -- byte ) | read an 8-bit register |
| `I2C-REG!` | ( byte reg addr -- ) | write one |
| `I2C?` | ( addr -- flag ) | does a device answer at that address? |
| `I2C-SCAN` | ( -- ) | list the addresses that answer, $08 to $77 |

On GP4 and GP5 the bus is the chip's I2C0; on other free pins it is driven
by the processor, with clock stretching. The pins' internal pull-ups are
turned on; above 100 kHz, or with long wires, add 4.7 kOhm resistors to
3.3 V. Addresses are 7-bit. A device that does not answer gives -350;
`I2C-REG@` and `I2C-REG!` throw it.

### SPI

| Word | Stack | Meaning |
|---|---|---|
| `SPI-OPEN` | ( hz mode sck mosi miso -- ) | an SPI bus as controller, 1 Hz to 10 MHz, mode 0 to 3; mosi or miso may be -1 |
| `SPI-CLOSE` | ( -- ) | let the bus go: its pins return to plain inputs, free for other uses |
| `SPI-XFER` | ( c-addr u -- ) | send the bytes, and keep what comes back in their place |
| `SPI-WRITE` | ( c-addr u -- ) | send |
| `SPI-READ` | ( c-addr u -- ) | read, sending $FF |
| `SPI-BYTE` | ( b -- b' ) | one byte each way |

The bus is driven by the processor, on any free pins. A device's chip
select is an ordinary pin: `PIN-OUTPUT` it, and `PIN!` it low around each
transfer.

### PWM

| Word | Stack | Meaning |
|---|---|---|
| `PWM-FREQ` | ( hz pin -- ) | a square wave, 1 Hz to half the processor clock; a pin just started is at half duty |
| `PWM-DUTY` | ( u pin -- ) | the share of each period the pin is high, 0 to 65536 (starts at 1 kHz) |
| `PWM-US` | ( us pin -- ) | the high time in microseconds, as servos want (starts at 50 Hz) |
| `PWM-OFF` | ( pin -- ) | stop the wave: the pin returns to a plain input, free for other uses |
| `PWM@` | ( pin -- hz duty ) | what is set |

Pins share frequencies in groups: GP2 and GP3; GP4, GP5, GP20 and GP21;
GP28 and GP29; GP24 and GP25. Within them, GP4 and GP20 are the same output,
as are GP5 and GP21, so they show the same signal.

### Pin events

| Word | Stack | Meaning |
|---|---|---|
| `PIN-EDGES` | ( mode pin -- ) | count edges: 1 rising, 2 falling, 3 both, 0 stop |
| `PIN-EDGES@` | ( pin -- u ) | the count so far |
| `PULSE-IN` | ( flag pin us -- us' \| -1 ) | wait up to us microseconds for a pulse at that level, and time it |

Edges are counted by an interrupt, so none is missed while a program does
something else (up to some tens of thousands a second). `PULSE-IN` measures
to the microsecond: a sensor's echo, an RC servo's signal, a button held.

### PIO

The RP2040 and RP2350 have programmable I/O blocks (PIO): small state
machines that run programs of up to 32 instructions with exact timing,
beside the processor. CalcForth has an assembler for them that reads the
syntax of the Raspberry Pi SDK's pioasm, so programs from the SDK, the
datasheets and elsewhere can be typed or pasted in as they are. `PIO:`
assembles a program into a word that gives its address; `;PIO` ends it.

```forth
PIO: square
.side_set 1
    nop side 1 [7]       ; 8 cycles high
    nop side 0 [7]       ; 8 cycles low
;PIO
square PIO-SM VALUE SQ           \ load it and take a state machine
28 SQ PIO-SIDE-PINS              \ side-set drives GP28
28 1 TRUE SQ PIO-PINDIRS         \ as an output
1600000 SQ PIO-CLOCK             \ 1.6 MHz: 100 kHz out
SQ PIO-START
```

| Word | Stack | Meaning |
|---|---|---|
| `PIO:` name | ( "text" -- ) | assemble the lines up to `;PIO`; name gives the program |
| `PIO-CODE` | ( prog -- addr u ) | its instructions, u 16-bit values |
| `.PIO-CODE` | ( prog -- ) | list them in hex, with the wrap and the program's settings |
| `PIO-SM` | ( prog -- sm ) | load the program (once in a block, however many run it) and take a state machine |
| `PIO-FREE` | ( sm -- ) | give it back, with its pins and, when the last user goes, the program |
| `PIO-OUT-PINS` `PIO-SET-PINS` `PIO-IN-PINS` | ( base count sm -- ) | the pins `out`, `set` and `in` use |
| `PIO-SIDE-PINS` | ( base sm -- ) | the first side-set pin (the program says how many) |
| `PIO-JMP-PIN` | ( pin sm -- ) | the pin `jmp pin` tests |
| `PIO-PINDIRS` | ( base count flag sm -- ) | make those pins outputs (true) or inputs |
| `PIO-PINS!` | ( x base count sm -- ) | set those outputs' levels from the low bits of x |
| `PIO-CLOCK` | ( hz sm -- ) | the state machine's clock (as it starts: the processor's) |
| `PIO-OUT-SHIFT` `PIO-IN-SHIFT` | ( right? auto? bits sm -- ) | shift direction, autopull or autopush, and its threshold |
| `PIO-JOIN` | ( n sm -- ) | the FIFOs: 0 four words each way, 1 eight for TX, 2 eight for RX; on an RP2350 also 3 txput, 4 txget, 5 putget |
| `PIO-STATUS` | ( type n sm -- ) | what `mov x, status` tests: 0 TX FIFO below n words, 1 RX FIFO below n, 2 (RP2350) IRQ n set |
| `PIO-RXF@` | ( n sm -- x ) | RX FIFO entry n (0 to 3) as a register the program puts into: RP2350, joined txput |
| `PIO-RXF!` | ( x n sm -- ) | the same, for a program that gets from it: RP2350, joined txget |
| `PIO-START` | ( sm -- ) | run from the program's start, with the FIFOs emptied |
| `PIO-STOP` `PIO-RESUME` | ( sm -- ) | pause; carry on |
| `PIO-PUT` | ( x sm -- ) | a word into the TX FIFO, waiting while it is full |
| `PIO-GET` | ( sm -- x ) | a word from the RX FIFO, waiting while it is empty |
| `PIO-PUT?` | ( sm -- flag ) | is there room? |
| `PIO-GET?` | ( sm -- u ) | words waiting |
| `PIO-EXEC` | ( c-addr u sm -- ) | assemble one instruction and run it at once (`S" set pindirs, 1" SQ PIO-EXEC`) |
| `PIO-PC@` | ( sm -- u ) | where it is in its program |
| `PIO-IRQ@` | ( sm -- u ) | its block's eight IRQ flags |
| `PIO-IRQ-CLEAR` | ( u sm -- ) | clear the flags whose bits are set |
| `.PIO` | ( -- ) | each block: free instruction space, and what each state machine runs |

The assembler knows every instruction (`jmp`, `wait`, `in`, `out`, `push`,
`pull`, `mov`, `irq`, `set`, `nop`) with `side` and `[delay]`, labels
(`public` ones too), and the directives `.program`, `.side_set` (with `opt`
and `pindirs`), `.wrap_target`, `.wrap`, `.origin`, `.define`, `.word` and
`.pio_version`; `.lang_opt` lines are left out. Values are numbers (decimal,
`0x`, `0b`), names from `.define` or labels, or expressions in brackets with
`+ - * / & | ^ << >>` and `::` (bit reverse). Comments start with `;`, `//`
or `\`. Case does not matter, except in names, as in pioasm: `HSYNC` and
`hsync` are two names. A jump's address is from the program's start;
loading moves it. An error gives -354 and says what was wrong. On the host
build programs assemble, but there is no PIO to run them.

A whole `.pio` file from the SDK can be pasted between `PIO:` and `;PIO`.
Its `% c-sdk {` ... `%}` blocks are left out, and when it holds several
programs, `PIO:` keeps the one whose `.program` name is its own name, or
else the first.

These directives set the state machine up when `PIO-SM` loads the program,
as the SDK's `_program_get_default_config` does; the words above can still
change each setting afterwards:

| Directive | Sets |
|---|---|
| `.in n [left\|right] [auto\|manual] [threshold]` | the IN shift, autopush and its threshold; fewer than 32 pins needs an RP2350 |
| `.out n [left\|right] [auto\|manual] [threshold]` | the OUT pin count, shift, autopull and its threshold |
| `.set n` | the SET pin count, 0 to 5 |
| `.fifo txrx\|tx\|rx\|txput\|txget\|putget` | how the FIFOs are joined; the last three need an RP2350 |
| `.mov_status txfifo < n`, `rxfifo < n`, `irq [next\|prev] set n` | what `mov x, status` tests; `irq` needs an RP2350 |
| `.clock_div n` | the clock divider, 1 to 65535 with a fraction (`.clock_div 2.5`) |

The RP2350's PIO (version 1) adds `wait jmppin [+ n]`, `irq prev` and `irq
next` (and the same for `wait irq`), `mov pindirs, source`, `mov rxfifo[y]`
or `mov rxfifo[n], isr`, and `mov osr, rxfifo[y]` or `rxfifo[n]`. A
program that uses any of them is marked for the RP2350, `.PIO-CODE` says
`RP2350 only`, and on a Pico `PIO-SM` refuses it (-21). `.pio_version 0`
makes the assembler refuse them instead, and `.pio_version 1` (or `rp2350`)
marks a program for the RP2350 whatever it uses.

A state machine's pins must be free (or belong to another state machine of
the same block); they are taken until `PIO-FREE`. The firmware's own state
machines (the PSRAM's, the UARTs', the Wi-Fi chip's) are left alone: `.PIO`
shows them. An RP2040 has two blocks (state machines 0 to 7), an RP2350
three (0 to 11).

### The rest of the hardware

| Word | Stack | Meaning |
|---|---|---|
| `BOARD-ID` | ( -- c-addr u ) | the flash chip's unique ID, 16 hex digits |
| `ENTROPY` | ( -- u ) | a random cell from the hardware (the RP2350's TRNG, the RP2040's ring oscillator), for seeds and keys |
| `WATCHDOG` | ( ms -- ) | restart the PicoCalc unless fed within ms (1 to 8000); 0 stops it |
| `WATCHDOG-FEED` | ( -- ) | start the watchdog's count again; feed it more often than the time `WATCHDOG` was given |
| `WATCHDOG?` | ( -- flag ) | did the watchdog cause this start? |
| `PSRAM-OFF` | ( -- ) | switch the PSRAM off and give GP2, GP3 and GP21 to other uses (until the next start) |
| `LCD-COMMAND` | ( c-addr u cmd -- ) | send the screen's controller (ST7365P) a command with up to 64 bytes of parameters |
| `KBD-REG@` | ( reg -- u ) | read a keyboard controller register: its two answer bytes, the register then the value |
| `KBD-REG!` | ( n reg -- ) | write one |
| `BIOS-TYPE` | ( -- n ) | which keyboard BIOS: 0 ClockworkPi's, $CA JackCarterSmith's custom one (its register $00), -1 no answer |
| `BIOS-CLOCK` | ( -- flag ) | set the clock from the custom BIOS's (as start-up does); false if there is none, or it holds no real date |
| `BIOS-CLOCK!` | ( -- ior ) | set the custom BIOS's clock from this one, in UTC (after `NTP-SYNC`, say); -21 if there is no such clock or this one is not set |
| `ADC-CAPTURE` | ( addr n channel rate -- ior ) | fill a buffer (n 16-bit samples, at an even address) from an ADC channel at a rate of 1 to 500,000 a second, by DMA; channel 2 is GP28, the free one (GP26 and GP27 are the speakers', 4 the temperature sensor); Brk stops it with -28 |

The custom BIOS's clock is read from its registers $14 (the date: weekday,
month, day, year in the century) and $15 (hours, minutes, seconds), as
CalcForth reads that BIOS's source of 2025; its author has said the map may
change at its version 1, so if the time comes out wrong, please report it
(docs/REPORTING.md). CalcForth keeps that clock in UTC and takes nothing
that is not a real date, so a wrong reading leaves the clock unset rather
than wrong. On the computer, `CALCFORTH_BIOS_CLOCK` (seconds since 1970) stands
in for it, and `CALCFORTH_ADC_FILE` (16-bit samples) for the ADC, which
takes as long as the chip would with `CALCFORTH_ADC_REALTIME` set.

The Scope tool (apps/tools/scope.fs) draws a signal on GP28 with
`ADC-CAPTURE`, its spectrum, and decodes Morse from it. A signal needs a
bias of 1.65 V and a capacitor to come in: the pin takes 0 to 3.3 V.

The keyboard controller's registers include $05 the screen light, $0A the
keyboard's, $0B the battery, $06 the debounce time and $07 how often it
scans; $0D holds the arrows and Enter as joystick bits.

### Reaching every part of the PicoCalc

| Part | How to reach it |
|---|---|
| Screen (ST7365P, SPI1) | the graphics words (section 3), `BACKLIGHT`, `LCD-MHZ`; `LCD-COMMAND` for the controller's own commands |
| Keyboard, battery, lights (STM32 controller, I2C1) | `KEY` and kin, `BATTERY`, `CHARGING?`, `KBD-BACKLIGHT`, `POWER-OFF`, `BIOS-VERSION`, `.KBD`; `KBD-REG@` `KBD-REG!` for any register |
| Speakers (PWM on GP26, GP27) | the sound words (section 4); with headphones in, the controller turns the speakers off itself |
| SD card (SPI0) | the file words (section 6) |
| PSRAM, 8 MB (PIO) | the PSRAM words (section 8); `PSRAM-OFF` |
| USB-C serial (UART0, or the controller's) | the console; `UART-OPEN` on GP0 and GP1 |
| Side header J703 (GP2-5, GP21, GP28) | `PIN-` words, `ADC@ 2`, UARTs, I2C, SPI, PWM, pin events, PIO (this section) |
| GP8, GP9 (the controller's spare UART) | `UART-OPEN`, for controller firmware that listens there |
| Pico module | `LED` (and PWM on GP25 without Wi-Fi), GP23 power-supply mode (high: less ripple, for `ADC@`), GP24 USB power present, `ADC@ 3` VSYS / 3, `CPU-TEMP`, `ADC@ 4`, `CPU-MHZ` |
| Processor | PIO, PWM, timers (`MS`, `TICKS`, `UTIME`), `WATCHDOG`, `ENTROPY`, `BOARD-ID`; any other peripheral (DMA, the interpolators...) through its registers with `L@` and `L!`, a bad address giving -9 rather than a crash |
| Wi-Fi and Bluetooth (Pico 2 W) | sections 12 and 14 |

Out of reach: the Pico's second processor core (CalcForth runs on one, and
Forth cannot run on the other); the keyboard controller's own USB port and
UART1 on J702, which go only to the STM32; whether headphones are plugged
in, and the power chip's details beyond the battery's charge and charging,
which the controller does not pass on; and USB host mode, since the Pico's
USB port is the console.

## 14. Bluetooth (Pico 2 W)

The Pico 2 W's radio does Bluetooth Classic and Low Energy (LE) at once,
alongside Wi-Fi. `BT-ON` starts it (starting the radio if Wi-Fi has not,
without joining a network); the PicoCalc is then called `PicoCalc` unless
`BT-NAME` says otherwise.

| Word | Stack | Meaning |
|---|---|---|
| `BT-ON` `BT-OFF` | ( -- ) | start and stop Bluetooth |
| `BT?` | ( -- flag ) | is it on? |
| `.BT` | ( -- ) | its state: name, address, links, devices, sound and console |
| `BT-NAME` | ( c-addr u -- ) | the name other devices see, up to 31 characters |
| `BT-NAME@` | ( -- c-addr u ) | the name other devices see |
| `BT-ADDRESS` | ( -- c-addr u ) | the PicoCalc's own address |
| `BT-SCAN` | ( ms -- n ) | look for devices nearby, Classic and LE, for ms milliseconds; n found |
| `.BT-FOUND` | ( -- ) | list them: number, address, LE or BR (Classic), signal, name, and [HID], [audio] or [serial] when they say so |
| `#BT-FOUND` | ( -- n ) | how many were found |
| `BT-FOUND` | ( i -- c-addr u ) | the i-th one's address, from 0 |
| `BT-FOUND-NAME` | ( i -- c-addr u ) | its name, if it gave one |
| `BT-FOUND-LE?` | ( i -- flag ) | was it found by LE? |
| `BT-FORGET` | ( c-addr u -- ) | forget a device's pairing |
| `BT-FORGET-ALL` | ( -- ) | forget every pairing |

Addresses are written as six hex bytes, `12:34:56:78:9A:BC`.

**Pairing** happens when a device is first connected to. The PicoCalc
accepts it, and says on the console what the other side may ask: a number
to check that both show the same, or a code to type on a keyboard and end
with Enter. An older device that asks for a PIN is given 0000. Pairings are
kept in flash (two sectors below `OPTION`'s), so a device paired once
connects without asking again.

### Serial links

| Word | Stack | Meaning |
|---|---|---|
| `BT-SPP-CONNECT` | ( c-addr u -- fileid ior ) | connect to a device's serial port (SPP: a computer, a phone app, an HC-05) |
| `BT-SPP-ACCEPT` | ( ms -- fileid ior ) | let a device connect to the PicoCalc's serial port, waiting up to ms (0: for ever) |
| `BT-BLE-ACCEPT` | ( ms -- fileid ior ) | advertise the Nordic UART service and wait for an LE device (a phone's terminal app) to connect |
| `BT-BLE-SERIAL` | ( conn -- fileid ior ) | the serial link of an LE device opened with `BT-LE-OPEN`: the Nordic UART service, or an HM-10's FFE1 |
| `BT-GATT-SERIAL` | ( c-addr1 u1 c-addr2 u2 conn -- fileid ior ) | a link of any two characteristics: notifications from the first UUID, writes to the second |
| `BT-TIMEOUT` | ( ms fileid -- ) | how long a read waits (0: for ever) |
| `BT-AVAILABLE` | ( fileid -- n ) | bytes waiting, or -1 once the link has closed and all has been read |

A link is a file id, as a UART is: `READ-FILE`, `READ-LINE`, `WRITE-FILE`,
`WRITE-LINE`, `FLUSH-FILE` and `CLOSE-FILE` work on it. A read waits for
at least one byte, and gives 0 bytes once the other end has closed. While
`BT-SPP-ACCEPT` waits, the PicoCalc can be found by other devices. Up to
four links can be open at once. The Terminal app connects over both kinds.

### LE devices

| Word | Stack | Meaning |
|---|---|---|
| `BT-LE-OPEN` | ( c-addr u -- conn ior ) | connect to an LE device and learn its services and characteristics |
| `BT-LE-CLOSE` | ( conn -- ) | disconnect |
| `.BT-GATT` | ( conn -- ) | list its services and characteristics, with what each allows: R read, W write, w write without a response, N notify, I indicate |
| `BT-GATT-READ` | ( c-addr u uuid-addr uuid-u conn -- u2 ior ) | read a characteristic's value into the buffer; u2 bytes came |
| `BT-GATT-WRITE` | ( c-addr u uuid-addr uuid-u conn -- ior ) | write one (up to 512 bytes) |

A UUID is given as text: `2A19`, or `6E400001-B5A3-F393-E0A9-E50E24DCCA9E`.
A device that wants pairing before it answers is paired on the way. An
error from the device gives -363 and says which.

```forth
BT-ON  5000 BT-SCAN . .BT-FOUND
S" 12:34:56:78:9A:BC" BT-LE-OPEN THROW VALUE DEV
DEV .BT-GATT
PAD 1 S" 2A19" DEV BT-GATT-READ THROW DROP  PAD C@ .   \ the battery, in %
DEV BT-LE-CLOSE
```

### Keyboards and gamepads

| Word | Stack | Meaning |
|---|---|---|
| `BT-HID-CONNECT` | ( c-addr u -- ) | connect a keyboard or gamepad, Classic or LE, pairing it the first time (put it in pairing mode, and scan first for an LE one) |
| `BT-HID-OFF` | ( -- ) | disconnect it |
| `BT-HID?` | ( -- flag ) | is one connected? |
| `BT-PAD` | ( -- u ) | a gamepad's buttons, button 1 in bit 0 |
| `BT-PAD-AXIS` | ( n -- n' ) | axis 0 to 5 (X, Y, Z, RX, RY, RZ), -32768 to 32767 |
| `BT-PAD-HAT` | ( -- n ) | the hat (d-pad): 0 up, then clockwise to 7; -1 centred |

A keyboard's keys go into the console as the PicoCalc's own do, with
Shift, Ctrl and Alt, the arrows, the function keys and the rest of a PC
keyboard, in the layout `OPTION KEYBOARD` chooses (US unless set: section
5), and repeat when held; Pause is Brk. The right Alt key is AltGr where the
layout has characters on it, and the dead keys of the European layouts join
the next letter (´ then e is é). Characters are the console's Latin-1, but
twelve of its codes are the PicoCalc's own keys (the arrows, Home, Del and
the like), so ´ µ ¶ · Á Ð Ñ Ò Ô Õ Ö and × cannot be typed. One keyboard or
gamepad at a time. The last one is remembered: after `BT-ON` a Classic one
connects again when a key is pressed, and an LE one is connected to when it
wakes and advertises.

### Sound to headphones

| Word | Stack | Meaning |
|---|---|---|
| `BT-AUDIO-CONNECT` | ( c-addr u -- ) | send the PicoCalc's sound to Bluetooth headphones or a speaker (A2DP, SBC at 44.1 or 48 kHz) |
| `BT-AUDIO-OFF` | ( -- ) | back to the PicoCalc's speakers |
| `BT-AUDIO?` | ( -- flag ) | is sound going to Bluetooth? |

Everything the sound engine plays goes there instead of the speakers:
notes and instruments, MOD and MIDI files, MP3 and WAV files, and videos'
sound. `TONE` and `BEEP` when nothing else is playing still use the
speakers. If the link goes, sound comes back to the speakers.

### The console

`BT-CONSOLE` ( flag -- ) shares the console with a Bluetooth terminal, as
`TELNET-ON` does with a telnet client: while it is on, the PicoCalc can be
found, the first device to connect to its serial port (SPP) or its Nordic
UART service (a phone's terminal app) gets the console's output and types
into it, and another can connect when that one leaves. `FALSE BT-CONSOLE`
ends it.

### Bluetooth errors

| Code | Meaning |
|---|---|
| -360 | Bluetooth is off |
| -361 | the connection failed, or the device did not answer |
| -362 | the device does not offer that (no serial port, no such characteristic) |
| -363 | the device refused a GATT request (the message says why) |

## 15. Hardware notes

| Device | Connection |
|---|---|
| LCD, ST7365P 320x320 | SPI1: GP10 SCK, GP11 MOSI, GP12 MISO, GP13 CS, GP14 D/C, GP15 reset |
| SD card | SPI0: GP16 MISO, GP17 CS, GP18 SCK, GP19 MOSI, GP22 card detect |
| Keyboard and battery controller | I2C1: GP6 SDA, GP7 SCL, address 0x1F, 10 kHz; 4.7 kOhm pull-ups on the board |
| PSRAM, 8 MB | PIO: GP20 CS, GP21 SCK, GP2 MOSI, GP3 MISO |
| Speakers | PWM: GP26, GP27 |
| Serial console | UART0: GP0 TX, GP1 RX (header J702 pins 3 and 2) |
| Keyboard controller's spare serial link | UART1: GP8 TX, GP9 RX (the STM32's UART3) |
| Side header J703 | 3.3 V, GP2, GP3, GP4, GP5, GP21, GP28, ground |
| Wi-Fi and Bluetooth (Pico 2 W) | CYW43439 on the Pico module: GP23, GP24, GP25, GP29 |

The CalcForth firmware is a normal UF2 image linked at the start of flash,
so it can be installed by holding BOOTSEL and copying the UF2 file to the
Pico, or from the SD card with the UF2 loader that PicoCalc SD cards carry.

The only flash it writes is the 4 KB sector that keeps the `OPTION`
settings, and only when an option changes, and on a Pico 2 W the two
sectors below it, which keep Bluetooth pairings. It keeps out of the UF2
loader's part of the flash:

- On an RP2040 (Pico, Pico W) the loader keeps the top 16 KB of flash (half
  of it for Bluetooth) and notes where the programs' part ends. CalcForth
  puts its sector just below that point. Without the loader it still leaves
  the top 16 KB alone, so the loader can be added later; on the 2 MB Pico
  that is the sector at 2 MB - 20 KB.
- On an RP2350 (Pico 2, Pico 2 W) the loader runs a program in a flash
  partition of its own. CalcForth uses the last sector of whatever flash it
  is running in, the partition or (without the loader) the whole flash, and
  writes it through the boot ROM, which checks the partition's limits.

Installing CalcForth again finds the options where they were. If other
firmware has used that sector in between, CalcForth finds nothing it
recognises there (the sector carries a check sum) and starts with the
standard values. `OPTION RESET` puts them all back by hand.

**If the keyboard stops answering.** The keyboard controller is an STM32
running ClockworkPi's firmware ("BIOS"). If its I2C bus is disturbed, it can
stop answering altogether: CalcForth then says so at start-up, `KEYBOARD?`
returns false and `.KBD` counts refused requests. Switching the PicoCalc off
and on restarts the controller. BIOS 1.6 and later also restart their I2C by
themselves after 2.5 seconds without traffic. The serial console keeps
working meanwhile.

## 16. Writing programs

- Programs are plain text files; edit them on the PicoCalc with `EDIT` or on a
  computer, then `INCLUDE` them.
- `MARKER name` before loading a program lets you remove it again with `name`.
- Long-running loops can be stopped with Brk or Ctrl-C at any time.
- Use `PAGE CURSOR-OFF` at the start of a graphics program and
  `CURSOR-ON PAGE` at the end, and avoid printing while drawing: printing at
  the bottom of the screen scrolls the picture.
- `INKEY` reads the keyboard without waiting, for games.
- The host build (`make host`) runs the same Forth on a computer, which is a
  quick way to try programs: see below.

### The host build

`make host` builds `build/host/calcforth`, the same Forth for Linux with
64-bit cells (`make host32`: 32-bit cells, as on the PicoCalc, in
`build/host32`; `make host-net`: with the network code, section 12 and the
README). It keeps a copy of the PicoCalc's 320x320 screen in memory, draws
the console, graphics, pictures and videos into it, and saves it as a PNG
file when asked. Files are the computer's own, from the directory it was
started in, so `apps/` and the examples can be used where they are.

```sh
build/host/calcforth                        # the prompt, with line editing
build/host/calcforth -s shot.png prog.fs    # run a file, save the screen at the end
build/host/calcforth -x -e "2 3 + ." file.fs  # run, then leave instead of waiting
```

| Option | Meaning |
|---|---|
| `-q` | no banner |
| `-i` | edit lines as at a terminal even when standard input is not one |
| `-x` | leave after the files and `-e` strings instead of reading standard input |
| `-s file.png` | save the screen there on leaving, and as `file-0.png`, `file-1.png` ... each time the program gets the signal `SIGUSR1` (`kill -USR1 pid`) |
| `-z n` | save the screen n times its size |
| `-e "text"` | interpret the text; files and `-e` strings are taken in order |

The environment variable `CALCFORTH_OPTIONS` names the file that keeps the
`OPTION` settings (`~/.calcforth-options` without it), and setting
`CALCFORTH_NO_PSRAM` makes it a board without PSRAM. Sound is made by the
same engine as on the PicoCalc and at the same pace, but not played.

The host build has four words of its own:

| Word | Stack | Meaning |
|---|---|---|
| `SCREENSHOT` name | ( -- ) | save the screen as a PNG file now |
| `SYSTEM` | ( c-addr u -- n ) | run a shell command; n is its exit status |
| `SOUND-RENDER` | ( addr frames -- ) | the sound engine's next frames into memory at once, as 16-bit left and right pairs at 44100 Hz (for testing sound programs) |
| `LCD-BYTES` | ( -- n ) | how many bytes have been sent to the simulated screen so far (for measuring how much a program draws) |
