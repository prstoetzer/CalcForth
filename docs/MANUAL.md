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
  extensions; on the Pico 2 W, networking words as well (section 12). Not provided: the assembler words `CODE`, `;CODE`,
  `ASSEMBLER`, and the `EDITOR` vocabulary.
- **Errors** print the word, the code and a message; inside a file they also
  show the file name, line number and the source line with a marker. Standard
  `THROW` codes are used (-4 stack underflow, -13 undefined word, ...);
  -300 means no SD card, and -310 to -324 are network errors (section 12).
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

At power-up CalcForth initialises the screen, keyboard, SD card, PSRAM and
sound, prints a banner, starts joining the saved Wi-Fi network (Pico 2 W
firmware, if `WIFI-SETUP` saved one), then looks for `autoexec.fs`: if `/forth` exists it
becomes the current directory and `autoexec.fs` is loaded from there,
otherwise from the card's root. Hold any key while the PicoCalc starts to
skip it.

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

| Word | Stack | Meaning |
|---|---|---|
| `SERIAL-ON` `SERIAL-OFF` | ( -- ) | mirror output to the serial ports or stop |
| `BAUD` | ( u -- ) | set the UART0 baud rate |
| `USB-ON` `USB-OFF` | ( -- ) | mirror output to USB or stop |
| `USB?` | ( -- flag ) | is a USB host connected? |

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
| `STATUS-ON` `STATUS-OFF` | ( -- ) | show or hide the status line (clears the screen) |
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

## 4. Sound

The PicoCalc's two speakers play square waves.

| Word | Stack | Meaning |
|---|---|---|
| `TONE` | ( freq ms -- ) | play a tone and wait |
| `SOUND` | ( freq -- ) | start a continuous tone (0 stops it) |
| `QUIET` | ( -- ) | stop any sound or music |
| `BEEP` | ( -- ) | a short beep |
| `VOLUME` | ( 0-100 -- ) | loudness |
| `VOLUME@` | ( -- n ) | current loudness |
| `PLAY` | ( c-addr u -- ) | play a tune in Music Macro Language, in the background |
| `PLAYING?` | ( -- flag ) | is a tune still playing? |

Music Macro Language, as in many BASICs: notes `A`-`G` with `#` or `+` for
sharp and `-` for flat, an optional length (1 whole, 2 half, 4 quarter, 8 ...)
and dots; `R` or `P` rest; `On` octave (4 holds middle C); `<` `>` octave
down/up; `Ln` default length; `Tn` tempo in quarter notes per minute; `Vn`
volume 0-15; `Nn` note number; `MS` `MN` `ML` staccato, normal, legato.
Spaces are ignored. The tune keeps playing while you type.

```forth
S" T140 O4 L4 EEFG GFED CCDE E.D8D2" PLAY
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
| `BACKLIGHT@` | ( -- n ) | |
| `KBD-BACKLIGHT` | ( 0-255 -- ) | keyboard light |
| `KBD-BACKLIGHT@` | ( -- n ) | |
| `POWER-OFF` | ( -- ) | switch the PicoCalc off (needs keyboard BIOS 1.4 or later) |
| `BIOS-VERSION` | ( -- n ) | keyboard controller firmware ("BIOS") version: 16 for 1.6, 17 for 1.7; 0 for versions before 1.6, which do not report it; -1 without the controller |
| `KEYBOARD?` `SD?` | ( -- flag ) | is the keyboard controller / an SD card present? |
| `.KBD` | ( -- ) | how the conversation with the keyboard controller is going: whether it answers, its BIOS version, requests and reads made and refused, the quiet times before refused and accepted transfers, the present pace, timeouts, garbled answers, and the bus lines |
| `CPU-TEMP` | ( -- n ) | chip temperature in tenths of a degree C |
| `CPU-MHZ` | ( -- n ) | system clock |
| `LCD-MHZ` | ( n -- ) | LCD SPI clock; the default is the panel's rated 62.5 MHz, which an RP2350 rounds down to 37.5 MHz. Many panels also work at 75 (`75 LCD-MHZ`) |
| `LCD-KHZ@` | ( -- n ) | the LCD SPI clock actually in use |
| `REBOOT` | ( -- ) | restart CalcForth |
| `BOOTSEL` | ( -- ) | restart into the USB boot loader to install firmware |

`INKEY` returns the low 8 bits of the key code, so it can be compared with
the `K-` constants directly. Function keys F1-F10, arrows and the editing keys
all have codes; `Shift+Esc` is Brk.

**GPIO and ADC** (for pins on the PicoCalc's expansion headers; take care not
to drive pins that the PicoCalc itself uses):

| Word | Stack | Meaning |
|---|---|---|
| `PIN-INPUT` `PIN-OUTPUT` `PIN-PULLUP` `PIN-PULLDOWN` | ( pin -- ) | configure a GPIO |
| `PIN!` | ( flag pin -- ) | set an output |
| `PIN@` | ( pin -- flag ) | read a pin |
| `ADC@` | ( channel -- u ) | 12-bit reading of ADC channel 0-3, 4 = temperature sensor |
| `LED` | ( flag -- ) | the Pico's on-board LED (not on Pico W boards) |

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
| `TIME-IT` | ( i*x xt -- j*x ) | run xt and print how long it took |
| `TZ` | ( c-addr u -- ) | time zone with daylight saving time: a zone name such as `S" America/New_York" TZ`, or a POSIX rule such as `S" EST5EDT,M3.2.0,M11.1.0" TZ` |
| `TZ@` | ( -- c-addr u ) | the zone set by `TZ`, or an empty string |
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
`REBOOT` but must be set again after power-up. The Pico 2 W firmware sets the
clock from the internet each time Wi-Fi connects (NTP, section 12), so
`autoexec.fs` only needs the time zone, for example
`S" America/New_York" TZ`.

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
| `CURL` url | ( -- ) | show a page or text file on the screen |
| `WGET` url [file] | ( -- ) | save a URL to the SD card (the name defaults to the last part of the URL) |
| `INCLUDE` url | ( -- ) | load Forth source from the web; `INCLUDED` and `REQUIRE` accept URLs too |

URLs start with `http://` or `https://`; redirects are followed, and chunked
and fixed-length bodies are decoded as they are read. A request for a missing
page still gives a file id with the error page; check `HTTP-STATUS`. `CURL`
and `WGET` report the status themselves, and `INCLUDE` refuses anything but
a 2xx answer. Text from the web is UTF-8; `CURL` shows accented letters and
common punctuation, and `?` for the rest.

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
| `TLS-CA-OFF` | ( -- ) | stop checking certificates |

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
| -317 | HTTP failure: bad URL, bad answer, or too many redirects |
| -318 | out of network memory or connections |
| -319 | Wi-Fi password rejected |
| -320 | Wi-Fi network not found |
| -321 | Wi-Fi connection failed |
| -322 | no Wi-Fi on this board |
| -323 | connection closed |
| -324 | port already in use |

**Pins.** On a Pico 2 W, GP23, GP24, GP25 and GP29 belong to the wireless
chip, so the `PIN-` words refuse them and `ADC@` refuses channel 3. The
on-board LED is wired to the wireless chip; `LED` starts the radio to reach it.

## 13. Hardware notes

| Device | Connection |
|---|---|
| LCD, ST7365P 320x320 | SPI1: GP10 SCK, GP11 MOSI, GP12 MISO, GP13 CS, GP14 D/C, GP15 reset |
| SD card | SPI0: GP16 MISO, GP17 CS, GP18 SCK, GP19 MOSI, GP22 card detect |
| Keyboard and battery controller | I2C1: GP6 SDA, GP7 SCL, address 0x1F, 10 kHz; 4.7 kOhm pull-ups on the board |
| PSRAM, 8 MB | PIO: GP20 CS, GP21 SCK, GP2 MOSI, GP3 MISO |
| Speakers | PWM: GP26, GP27 |
| Serial console | UART0: GP0 TX, GP1 RX |
| Wi-Fi (Pico 2 W) | CYW43439 on the Pico module: GP23, GP24, GP25, GP29 |

The CalcForth firmware is a normal UF2 image linked at the start of flash. It
does not write to flash, so it works with the SD-card UF2 loader, which keeps
the top of flash for itself.

**If the keyboard stops answering.** The keyboard controller is an STM32
running ClockworkPi's firmware ("BIOS"). If its I2C bus is disturbed, it can
stop answering altogether: CalcForth then says so at start-up, `KEYBOARD?`
returns false and `.KBD` counts refused requests. Switching the PicoCalc off
and on restarts the controller. BIOS 1.6 and later also restart their I2C by
themselves after 2.5 seconds without traffic. The serial console keeps
working meanwhile.

## 14. Writing programs

- Programs are plain text files; edit them on the PicoCalc with `EDIT` or on a
  computer, then `INCLUDE` them.
- `MARKER name` before loading a program lets you remove it again with `name`.
- Long-running loops can be stopped with Brk or Ctrl-C at any time.
- Use `PAGE CURSOR-OFF` at the start of a graphics program and
  `CURSOR-ON PAGE` at the end, and avoid printing while drawing: printing at
  the bottom of the screen scrolls the picture.
- `INKEY` reads the keyboard without waiting, for games.
- The host build (`make host`) runs the same Forth on a computer, with
  `-s file.png` to save the simulated screen, which is a quick way to try
  programs.
