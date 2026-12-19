# The apps library

Words for CalcForth programs of your own: dates and times, the Sun and the
Moon, satellite orbits (SGP4 and SDP4), AMSAT GP and TLE data, passes and
Doppler shift, Maidenhead grid squares, a world map, HF propagation, number
formatting; screens, lists, menus, worksheets and a file browser; text,
UTF-8, HTML, XML and JSON; ZIP files; fetching from the web on a Pico 2 W;
time zones; file transfers (XMODEM, YMODEM, ZMODEM, Kermit) and updates;
SFTP, MQTT, email and language models; formulas as on paper; Morse code;
tuning a radio; and a `REQUIRE` that works with `MARKER`. The
[apps](../README.md) are built from them.

| File | What it gives you | Needs | Dictionary |
|---|---|---|---|
| `util.fs` | angles, numbers as text, a string builder, parsing words | | 3 KB |
| `astro.fs` | dates, the clock, sidereal time, the observer, look angles, the Sun and the Moon, the Earth's shadow | util | 7 KB |
| `sgp4.fs` | SGP4: satellite positions from orbital elements | astro | 14 KB |
| `sdp4.fs` | the deep-space part of SGP4, for orbits of 225 minutes or more | sgp4 | 21 KB |
| `gpdata.fs` | a table of satellites loaded from AMSAT GP data (JSON) or TLE files; downloading on a Pico 2 W | sgp4 | 10 KB |
| `track.fs` | where a satellite is, range rate and Doppler, sunlight, orbit number, passes | gpdata | 5 KB |
| `maidenhead.fs` | grid squares to and from latitude and longitude; great-circle distance and bearing | astro | 2 KB |
| `worldmap.fs` | a world map with coastlines, dots, footprint circles and the day/night line | astro | 3 KB |
| `world.dat` | the coastline for `worldmap.fs` (Natural Earth, public domain), read into the heap | | 7 KB of heap |
| `require.fs` | `REQUIRE` and `REQUIRED` that a `MARKER` undoes, and hooks run before a `MARKER` forgets a library | | 3 KB |
| `screen.fs` | the apps' screen: text at a row and column, fields, title and key bars, typing a line, a list to choose from, pages of help | util | 5 KB |
| `launch.fs` | a menu of programs, each loaded when chosen and forgotten when it ends; menus nest | screen | 4 KB |
| `autostart.fs` | whether the PicoCalc starts with the menu: the line in `autoexec.fs` | util | 1 KB |
| `form.fs` | worksheets: rows of values, typed in or worked out | eng, screen | 9 KB |
| `eng.fs` | SI prefixes in and out (`4k7`), decibels, engineering notation | util | 6 KB |
| `rpn.fs` | the calculators' language: numbers with SI prefixes and names like `sin` and `par` on the float stack | eng | 4 KB |
| `complex.fs` | complex numbers: impedances, reflection coefficients | util | 1 KB |
| `radio.fs` | S-meter readings and the amateur bands | eng | 2 KB |
| `text.fs` | UTF-8, the fonts' characters (and stand-ins for the rest), HTML and XML to text, entities, line breaking | util | 15 KB |
| `ucd.fs`, `ucd.dat` | Unicode characters' names and blocks, from a data file on the SD card | text | 7 KB |
| `view.fs` | reading text a screen at a time, from memory or a file: headings, sections, finding | text, screen | 10 KB |
| `html.fs` | HTML and XHTML files (web pages, the chapters of e-books) made into text for `view.fs`, a piece at a time | text | 10 KB |
| `zip.fs` | ZIP files, such as EPUB books: finding a file in one and taking it out | util | 4 KB |
| `json.fs` | JSON values by key, place or path, as numbers or text | text | 4 KB |
| `web.fs` | fetching a page into memory or a file on a Pico 2 W, URLs with their parts encoded, errors in words; files stand in for pages on the computer | util | 6 KB |
| `time.fs` | days since 1970, weekdays, Unix time, POSIX time-zone rules, the dates of RSS and JSON | util | 8 KB |
| `segment.fs` | big seven-segment digits, for clocks and readings | util | 2 KB |
| `files.fs` | a list of the files used last to choose from, and saving through a temporary file | screen | 3 KB |
| `browse.fs` | choosing a file by going through the SD card's folders, showing only the kinds wanted | screen | 6 KB, and 14 KB of heap while in use |
| `game.fs` | what the games share: steady frames, big digits, best scores | screen | 4 KB |
| `minimuf.fs` | MINIMUF 3.5: the maximum usable frequency of an HF path | util | 4 KB |
| `station.fs` | your station for the radio programs: callsign, grid square, logins, kept in `apps/radio/station.cfg` | maidenhead | 3 KB |
| `cty.fs` | a callsign's DXCC entity, zones and place, from AD1C's `cty.dat` on the SD card | util | 6 KB |
| `qrz.fs` | a callsign's record from QRZ.com's XML service, on a Pico 2 W | text, web, station | 5 KB |
| `tcp.fs` | a line at a time over TCP, as a DX cluster, APRS-IS and Gopher talk, without waiting | web | 6 KB |
| `jsonfile.fs` | JSON too big for memory, an object at a time from a file | json | 2 KB |
| `places.fs` | a place typed in: a locator, a latitude and longitude, or a city with its time zone | screen, maidenhead | 2 KB |
| `cards.fs` | playing cards for patience games: piles, moves taken back, cards drawn | game | 3 KB |
| `xfer.fs` | sending and receiving files over any link: XMODEM, YMODEM and plain text | util | 13 KB |
| `zmodem.fs` | ZMODEM, sending and receiving, carrying on a broken transfer | xfer | 12 KB |
| `kermit.fs` | Kermit, sending and receiving, for links that eat control characters | xfer | 15 KB |
| `sha.fs` | SHA-256 of a string or a file, as hex | | 2 KB |
| `update.fs` | bringing the apps and books up to the newest release, over Wi-Fi or from a zip; the firmware's UF2 | util, zip, sha, web | 15 KB |
| `roots.pem` | the root certificates most web sites chain to, for `TLS-CA` | | |
| `sftp.fs` | files on another computer over SSH (SFTP), on a Pico 2 W | util | 14 KB |
| `mqtt.fs` | MQTT: publishing to a broker and hearing what is published, on a Pico 2 W | util | 8 KB |
| `smtp.fs` | sending email through a mail server, on a Pico 2 W | util | 8 KB |
| `llm.fs` | asking a language model through Ollama's or OpenAI's chat API, on a Pico 2 W | util, json | 5 KB |
| `infix.fs` | formulas as on paper (`2*(3+4)^2`) made into the RPN of `rpn.fs` | | 3 KB |
| `morse.fs` | Morse code: each character's code, and the character a code stands for | util | 1 KB |
| `rig.fs` | tuning a radio: Icom CI-V, Yaesu and Kenwood CAT, over a serial port or a Bluetooth LE adapter | | 2 KB |

Each file loads the ones it needs with `REQUIRE`, using paths that start
at `apps/`, so run your program from the folder that holds `apps` (`/forth`
on the SD card; see [the apps README](../README.md)). Words a file uses only
inside itself are kept in a word list of its own (`ASTRO-WORDS`,
`SGP4-WORDS`, `GP-WORDS`, `TRACK-WORDS`, `GRID-WORDS`, `MAP-WORDS`), so they
do not get in the way of your names.

## Conventions

- **Time** is a Julian date (JD) in UTC on the float stack: days since noon
  UTC on 1 January 4713 BC, so `2451545E0` is 2000-01-01 12:00 UTC. One
  minute is `1E0 1440E0 F/`. `NOW` gives the current time.
- **Angles** are degrees in the words you call; latitude is positive north,
  longitude positive east, azimuth clockwise from north.
- **Distances** are kilometres, except the observer's height, in metres.
- **Positions** are km in the Earth-centred TEME frame SGP4 works in
  (x towards the equinox, z towards the north pole).
- **Results** that come in sets are left in `FVALUE`s (`SAT-AZ`, `SAT-EL`,
  `PASS-AOS`, ...) rather than on the stack. Read them with their names; set
  them with `TO`.
- **Text** is returned as `c-addr u`. It lives in a buffer that the next
  word of the same kind reuses, so use it or copy it first.

## A first program

```forth
REQUIRE apps/lib/track.fs
REQUIRE apps/lib/maidenhead.fs

S" FN31pr" GRID>QTH DROP                       \ where you are
S" apps/sattrack/amsat-gp.json" GP-LOAD .      \ 92 satellites
S" ISS" FIND-SAT USE-SAT                       \ the one to work on

NOW SAT-AT  SAT-AZ F. SAT-EL F.                \ where to point the antenna now
5 PASSES                                       \ its next five passes (UTC)
```

`PASSES` prints:

```
ISS passes (UTC)
Date  AOS      LOS      Length  MaxEl AzAOS AzLOS
12-10 13:25:16 13:35:40  10:25   27.9   263    51
12-10 15:03:15 15:12:49   9:34   15.0   295    60
12-10 16:40:38 16:50:45  10:08   21.5   308    87
...
```

A word that beeps while the ISS is above the horizon:

```forth
: ISS-UP ( -- )   \ any key stops it
  S" ISS" FIND-SAT USE-SAT
  BEGIN  NOW SAT-AT  SAT-EL F0> IF BEEP THEN  1000 MS  KEY? UNTIL ;
```

## util.fs

| Word | Stack | Meaning |
|---|---|---|
| `TWOPI` `DEG2RAD` | ( F: -- r ) | 2π; π/180, to turn degrees into radians |
| `FVALUES` *names* | ( "name ..." -- ) | make float values, all 0, up to the end of the line or a `\` comment: `FVALUES A B C` |
| `FWRAP` | ( F: x m -- x' ) | x modulo m, from 0 up to m |
| `WRAP360` | ( F: deg -- deg' ) | into 0 to 360 |
| `WRAP180` | ( F: deg -- deg' ) | into -180 to 180 |
| `FCEIL` | ( F: r -- r' ) | the next whole number up |
| `F>$` | ( places -- c-addr u ) ( F: r -- ) | r as text, rounded to places decimals: `-0.5` |
| `N>$` | ( n -- c-addr u ) | a signed number as text |
| `N>$0` | ( u width -- c-addr u ) | with leading zeros: `5 2 N>$0` gives `05` |
| `PLACE-MAX` | ( c-addr u dest size -- ) | copy a string into a counted-string buffer of size bytes, cut to fit |
| `DIGIT?` | ( char -- n true \| false ) | a decimal digit's value |
| `>UPPER` | ( char -- char' ) | a lower-case letter in upper case |
| `TRIM` | ( c-addr u -- c-addr' u' ) | without spaces, tabs or line ends at either end |
| `PREFIX?` | ( c-addr u c-addr2 u2 -- flag ) | does the first string start with the second, in either case? |
| `NEXT-TOKEN` | ( c-addr u -- rest u token u ) | the next word of a string (after any spaces, up to a space), and what is left after it |
| `?INCLUDE` | ( c-addr u -- ior ) | load a file of settings if it is there (0 if not); an error in it stops only that file, and its code is the ior |

`F>$`, `N>$` and `N>$0` use the pictured-number buffer, so use their text
before the next number is formatted.

**The string builder** puts text together for the screen or a file:

| Word | Stack | Meaning |
|---|---|---|
| `$CLEAR` | ( -- ) | start a string |
| `$+` | ( c-addr u -- ) | add text |
| `$C+` | ( char -- ) | add a character |
| `$SPACES` | ( n -- ) | add spaces |
| `$PAD` | ( width -- ) | add spaces up to a width |
| `$RIGHT` | ( c-addr u width -- ) | add text right-aligned in a field of width characters |
| `$@` | ( -- c-addr u ) | the string so far |
| `<$` `$>` | ( -- ) ( -- c-addr u ) | build a string one level up, for words that return text |
| `/$` | ( -- 160 ) | the longest string |
| `$WRITE` | ( fileid -- ) | write the string as a line of a file |

```forth
$CLEAR S" El " $+ SAT-EL 1 F>$ $+ S"  deg" $+ $@ TYPE
```

Words that return text, such as `JD>$` and `LATLON>GRID`, build it between
`<$` and `$>`, so they can be used in the middle of a string of your own:

```forth
$CLEAR S" AOS " $+ PASS-AOS JD>HMS$ $+ S"  LOS " $+ PASS-LOS JD>HMS$ $+ $@ TYPE
: DEG$ ( F: r -- ) ( -- c-addr u )  <$ 1 F>$ $+ S"  deg" $+ $> ;
```

## astro.fs

**Dates and the clock**

| Word | Stack | Meaning |
|---|---|---|
| `UTC>JD` | ( sec min hour day month year -- ) ( F: -- jd ) | a UTC date and time as a Julian date |
| `JD>UTC` | ( F: jd -- ) ( -- sec min hour day month year ) | and back, to the nearest second |
| `YMD>JDN` | ( day month year -- jdn ) | the Julian day number (Gregorian calendar) |
| `DAY-OF-WEEK` | ( F: jd -- ) ( -- n ) | 0 Sunday to 6 Saturday |
| `NOW` | ( F: -- jd ) | the time now, from the clock, plus `TIME-OFFSET` |
| `TIME-OFFSET` | ( F: -- days ) | an `FVALUE` added to `NOW`, to look ahead or back |
| `CLOCK-JD` | ( F: -- jd ) | the clock, to the millisecond |
| `LOCAL-OFFSET` | ( F: -- days ) | local time minus UTC, as `TZ` or `TIMEZONE` set it |

`NOW` is deferred: `:NONAME 2461384.5E0 ; IS NOW` makes every word that asks
for the time use another one, which is handy for testing.

**Times as text** (in UTC; add `LOCAL-OFFSET` first for local time)

| Word | Stack | Text |
|---|---|---|
| `JD>$` | ( F: jd -- ) ( -- c-addr u ) | `2026-12-10 06:45:12` |
| `JD>HMS$` | ( F: jd -- ) ( -- c-addr u ) | `06:45:12` |
| `JD>HM$` | ( F: jd -- ) ( -- c-addr u ) | `06:45`, to the nearest minute |
| `JD>MD$` | ( F: jd -- ) ( -- c-addr u ) | `12-10` |
| `.JD` | ( F: jd -- ) | print `JD>$` |
| `DURATION$` | ( F: days -- ) ( -- c-addr u ) | a length of time: `1:02:05`, or `10:25` under an hour |

**The observer and look angles**

| Word | Stack | Meaning |
|---|---|---|
| `QTH!` | ( F: lat lon metres -- ) | set the observer's position (degrees; height above sea level) |
| `QTH-LAT` `QTH-LON` `QTH-ALT` | ( F: -- r ) | the observer's position |
| `LOOK` | ( F: x y z vx vy vz jd -- ) | look angles to an object at x y z (km) moving at vx vy vz (km/s): sets `LOOK-AZ`, `LOOK-EL` (degrees), `LOOK-RANGE` (km) and `LOOK-RATE` (km/s, positive going away) |
| `SUBPOINT` | ( F: x y z jd -- lat lon height ) | the point on the Earth below an object, and its height (km) |
| `GMST` | ( F: jd -- rad ) | Greenwich mean sidereal time |
| `COMPASS` | ( F: az -- ) ( -- c-addr u ) | the compass point: `N`, `NNE`, ... `NNW` |
| `EARTH-A` `EARTH-F` `EARTH-W` | ( F: -- r ) | WGS-84 radius (km) and flattening; the Earth's rotation (rad/s) |

**The Sun and the Moon** (the Astronomical Almanac's low-precision formulas:
about 0.01° for the Sun and 0.3° for the Moon)

| Word | Stack | Meaning |
|---|---|---|
| `SUN-AZEL` | ( F: jd -- az el ) | where the Sun is in your sky |
| `MOON-AZEL` | ( F: jd -- az el ) | where the Moon is |
| `SUN-ECI` `MOON-ECI` | ( F: jd -- x y z ) | their positions, km |
| `SHADOW?` | ( F: x y z jd -- ) ( -- flag ) | is an object at x y z in the Earth's shadow? |

## sgp4.fs and sdp4.fs

David Vallado's SGP4 ("Revisiting Spacetrack Report #3", 2006, with his
later corrections), with the WGS-72 constants and the improved operation
mode: the same model as the Python `sgp4` library, AMSAT's pass predictions
and most current trackers. `tests/apps/check.fs` compares it with the
Python library; it agrees to the last few digits.

| Word | Stack | Meaning |
|---|---|---|
| `EL-EPOCH` | ( F: -- jd ) | the elements' epoch |
| `EL-N` | ( F: -- r ) | mean motion, revolutions a day |
| `EL-E` | ( F: -- r ) | eccentricity |
| `EL-I` `EL-RAAN` `EL-ARGP` `EL-M` | ( F: -- r ) | inclination, right ascension of the ascending node, argument of perigee, mean anomaly: degrees |
| `EL-BSTAR` | ( F: -- r ) | the drag term B* |
| `SGP4-INIT` | ( -- ) | get ready for the elements in the `EL-` values |
| `SGP4` | ( F: minutes -- ) | position and velocity this many minutes from the epoch |
| `SGP4-AT` | ( F: jd -- ) | ... at a Julian date |
| `SAT-X` `SAT-Y` `SAT-Z` | ( F: -- km ) | the position SGP4 found |
| `SAT-VX` `SAT-VY` `SAT-VZ` | ( F: -- km/s ) | the velocity |
| `SGP4-ERROR` | ( -- n ) | 0, or Vallado's error code: 1 to 4 for elements that no longer make sense, 6 for a satellite that has decayed |
| `SGP4-PERIOD` | ( F: -- minutes ) | the orbital period |
| `SGP4-DEEP?` | ( -- flag ) | are the deep-space terms in use? |
| `SDP4?` | ( -- flag ) | is `sdp4.fs` loaded? |

`USE-SAT` (in `gpdata.fs`) sets the `EL-` values and runs `SGP4-INIT` for a
satellite in the table, so most programs never touch them.

Orbits of 225 minutes or more need the deep-space terms in `sdp4.fs`:
lunar and solar perturbations, and the resonances of 12- and 24-hour
orbits. They take 21 KB, so they are a file of their own; `REQUIRE
apps/lib/sdp4.fs` adds them, before or after `sgp4.fs`. Without them, those
satellites get the near-Earth model: in tests that stayed within a few tens
of kilometres over a week (a few hundredths of a degree for QO-100), but it
is not the real thing for eccentric orbits.

## gpdata.fs

A table of satellites in the heap, loaded from a file. `GP-LOAD` reads
either kind of file:

- **GP data** in JSON: AMSAT's daily bulletin
  (`https://orbdata.amsat.org/gpdata/current/daily-bulletin.json`, new
  twice a day), or CelesTrak's GP JSON. It
  reads the OMM fields (`MEAN_MOTION`, `ECCENTRICITY`, ...) or `TLE_LINE1`
  and `TLE_LINE2`, and names a satellite by `AMSAT_NAME`, else `OBJECT_NAME`.
- **TLE files**, two-line elements with or without a name line before each
  pair, such as AMSAT's `https://orbdata.amsat.org/tle/current/daily-bulletin.txt`
  (the text before the first pair is passed over).

Records without elements are skipped. The table is sorted by name.

| Word | Stack | Meaning |
|---|---|---|
| `GP-LOAD` | ( c-addr u -- n ) | load a file in place of the table; the number of satellites, 0 if none (a file that cannot be opened leaves the table as it was) |
| `#SATS` | ( -- n ) | satellites in the table |
| `FIND-SAT` | ( c-addr u -- n \| -1 ) | a satellite by catalogue number, name, or the start of a name, in either case |
| `NORAD>SAT` | ( norad -- n \| -1 ) | by catalogue number |
| `USE-SAT` | ( n -- ) | make satellite n the one SGP4 works on |
| `SAT#` | ( -- n ) | the satellite in use, -1 for none |
| `SAT-NAME` | ( -- c-addr u ) | its name |
| `SAT-NORAD` | ( -- n ) | its catalogue number |
| `SAT-AGE` | ( F: jd -- days ) | how old its elements are at jd |
| `GP-NEWEST` | ( F: -- jd ) | the most recent epoch in the table |
| `SAT-REC` | ( n -- addr ) | satellite n's record, with the fields below |
| `GP-URL` | ( -- c-addr ) | the address `GP-DOWNLOAD` fetches, a counted string (AMSAT's daily bulletin) |
| `GP-DOWNLOAD` | ( c-addr u -- n ) | Pico 2 W only: fetch `GP-URL` into a file and load it |
| `GP-PROGRESS` | ( bytes -- ) | deferred, called as the download goes on (`' DROP` by default) |

Record fields (`n SAT-REC SAT>NAME COUNT TYPE`): `SAT>NAME` (counted
string, up to 23 characters), `SAT>NORAD`, `SAT>REV` (orbit number at the
epoch), and the floats `SAT>EPOCH`, `SAT>N`, `SAT>E`, `SAT>I`, `SAT>RAAN`,
`SAT>ARGP`, `SAT>M`, `SAT>BSTAR`, `SAT>NDOT`.

`GP-DOWNLOAD` writes to the file name with `.tmp` added, and replaces the
file only when the new one holds ten satellites or more, so a failed
download leaves the old data in place (and loaded). It returns 0 if it
failed; `HTTP-STATUS` tells why.

```forth
S" amsat-gp.json" GP-DOWNLOAD .       \ on a Pico 2 W with Wi-Fi
```

## track.fs

**Where the satellite in use is**

| Word | Stack | Meaning |
|---|---|---|
| `SAT-AT` | ( F: jd -- ) | work out where it is at a time: sets `SAT-AZ`, `SAT-EL` (degrees), `SAT-RANGE` (km), `SAT-RATE` (km/s) and `SAT-JD` |
| `SAT-GEO` | ( -- ) | after `SAT-AT`: the point below it, `SAT-LAT` `SAT-LON`, and `SAT-HEIGHT` (km) |
| `SAT-SUNLIT?` | ( -- flag ) | after `SAT-AT`: is it in sunlight? |
| `SAT-ALTITUDE` | ( F: -- km ) | a quick height above a round Earth |
| `ORBIT#` | ( -- n ) | the orbit number at `SAT-JD` |
| `PHASE` | ( -- n ) | the mean anomaly in 256ths, 0 to 255 |
| `FOOTPRINT` | ( F: height -- km ) | how far over the ground it can be seen from that height |
| `DOPPLER` | ( F: hz -- shift ) | after `SAT-AT`: the shift in Hz on a signal of hz sent by the satellite; add it to the frequency to listen on |
| `UPLINK` | ( F: hz -- hz' ) | the frequency to send on for the satellite to hear hz |
| `GEOSTATIONARY?` | ( -- flag ) | is the satellite in use geostationary? |
| `CAN-RISE?` | ( -- flag ) | can it ever come above the horizon here? |

**Passes**

| Word | Stack | Meaning |
|---|---|---|
| `NEXT-PASS` | ( F: jd -- ) ( -- flag ) | the next pass from jd (or the one in progress) that peaks at `MIN-EL` or higher, within `PASS-DAYS`; false if there is none |
| `PASS-AOS` `PASS-TCA` `PASS-LOS` | ( F: -- jd ) | when it rises, is highest, and sets |
| `PASS-MAXEL` | ( F: -- deg ) | its highest elevation |
| `PASS-AOS-AZ` `PASS-TCA-AZ` `PASS-LOS-AZ` | ( F: -- deg ) | the azimuths at those times |
| `PASS-VISIBLE` | ( -- flag ) | could you see it? (sunlit, with the Sun 6° below your horizon, at its highest) |
| `HORIZON` | ( F: -- deg ) | the elevation that counts as rising and setting (0) |
| `MIN-EL` | ( F: -- deg ) | passes that peak lower are skipped (0) |
| `PASS-DAYS` | ( F: -- days ) | how far `NEXT-PASS` looks (3) |
| `.PASS` | ( -- ) | print the pass found, on one line |
| `PASSES` | ( n -- ) | print the next n passes from `NOW` |

```forth
10E0 TO MIN-EL                    \ only passes that reach 10 degrees
: NEXT-AOS ( -- )  NOW NEXT-PASS IF PASS-AOS .JD ELSE ." none" THEN ;
```

The search steps as PREDICT does: in big jumps while the satellite is far
below the horizon, then in small ones; it finds rising and setting to the
second by bisection and the highest point by golden-section search. Passes
that only graze the horizon for less than a minute can be missed.

## maidenhead.fs

| Word | Stack | Meaning |
|---|---|---|
| `GRID>LATLON` | ( c-addr u -- flag ) ( F: -- lat lon \| ) | the centre of a grid square of 2, 4, 6, 8 or 10 characters, in either case; false if it is not one |
| `LATLON>GRID` | ( n -- c-addr u ) ( F: lat lon -- ) | the grid square of n characters (2 to 10): `FN31pr` |
| `GRID>QTH` | ( c-addr u -- flag ) | put the observer at the centre of a grid square (the height is kept) |
| `QTH>GRID` | ( n -- c-addr u ) | the observer's grid square |
| `GC-DIST` | ( F: lat1 lon1 lat2 lon2 -- km ) | great-circle distance |
| `GC-BEARING` | ( F: lat1 lon1 lat2 lon2 -- deg ) | the initial bearing from point 1 to point 2 |
| `GRID-DIST` | ( c-addr1 u1 c-addr2 u2 -- flag ) ( F: -- km bearing \| ) | distance and bearing between two grid squares |
| `EARTH-R` | ( F: -- 6371 ) | the Earth's mean radius used for those, km |

```forth
S" FN31" S" JO01" GRID-DIST DROP F. F.     \ bearing, then km
```

## worldmap.fs

An equirectangular map (longitude across, latitude up) in a rectangle you
choose; a 2:1 rectangle keeps the proportions.

| Word | Stack | Meaning |
|---|---|---|
| `MAP-AT` | ( x y w h -- ) | where on the screen the map goes (0 20 320 160 to start with) |
| `DRAW-WORLD` | ( -- ) | ocean, a 30° grid and the coastline |
| `DRAW-COAST` | ( -- ) | just the coastline, in the current colour |
| `DRAW-GRID` | ( step -- ) | lines every step degrees, in the current colour |
| `LL>XY` | ( F: lat lon -- ) ( -- x y ) | a place to a pixel |
| `MAP-DOT` | ( F: lat lon -- ) ( r -- ) | a filled circle at a place |
| `MAP-PEN-UP` `MAP-LINE-TO` | ( -- ) ( F: lat lon -- ) | draw a track; lines are not drawn across the edge of the map |
| `MAP-CIRCLE` | ( F: lat lon km -- ) | everything within km of a place: a footprint or a radio range |
| `MAP-NIGHT` | ( F: jd -- ) | the line between day and night |
| `MAP-DARK` | ( F: jd -- ) | the night side filled in the current colour (draw it before the grid and coastline) |
| `MAP-VIEW` `MAP-WHOLE` | ( west north span-x span-y -- ) ( -- ) | show part of the world (tenths of a degree), or all of it |
| `XY>LL` `ON-MAP?` | ( x y -- ) ( F: -- lat lon ) ( x y -- flag ) | a pixel to a place; is a pixel on the map? |
| `MAP-GC` | ( F: lat1 lon1 lat2 lon2 -- ) | the great circle between two places, the short way: a radio path |
| `CLIP-LINE` | ( x0 y0 x1 y1 -- ) | the part of a line that is on the map |
| `DRAW-FILE` | ( c-addr u -- ) | lines from a file like `world.dat`, such as `apps/world/coast.dat` and `borders.dat` |
| `FREE-WORLD` | ( -- ) | give the coastline's heap memory back |
| `WORLD-FILE` | ( -- c-addr ) | the coastline file, a counted string |

```forth
REQUIRE apps/lib/worldmap.fs
PAGE  0 80 320 160 MAP-AT  DRAW-WORLD
ORANGE COLOR NOW MAP-NIGHT
RED COLOR QTH-LAT QTH-LON 3 MAP-DOT
```

`world.dat` holds the Natural Earth 1:110m coastline, simplified to 1,634
points (`tools/world-map.py` makes it): a count, then longitude and
latitude in tenths of a degree, as 16-bit numbers, for each line; a count
of 0 ends it.

## require.fs

CalcForth's own `REQUIRE` remembers each file it has loaded, even after a
`MARKER` has forgotten the file's words, and then will not load it again.
After `REQUIRE apps/lib/require.fs`, `REQUIRE` and `REQUIRED` remember a file
with a word in a word list of their own, which a `MARKER` forgets with the
rest, so the file is loaded again the next time it is needed. Load it
before the other libraries: a file loaded before it is taken to be there
still.

| Word | Stack | Meaning |
|---|---|---|
| `REQUIRE` *file* `REQUIRED` | ( "file" -- ) ( c-addr u -- ) | load a file unless it is there |
| `ON-FORGET` | ( xt -- ) | run xt before a `MARKER` forgets it (a library that keeps heap memory in a value gives a word that frees it) |
| `FORGETTING` | ( addr -- ) | run the hooks of the words from addr on: give it `HERE` from just before the `MARKER` |

```forth
HERE  MARKER -PROGRAM-  INCLUDE myprog.fs  MYPROG
FORGETTING  -PROGRAM-              \ everything it loaded, and its heap memory, gone
```

## screen.fs

The apps' screen is font 1: 53 columns and 26 rows of 6x12 characters.
Row 0 is the title bar and the strip below row 24 (y 300) the key bar;
rows 1 to 24 are the program's. Text is drawn in the colour `COLOR` set,
on the background in `TEXT-BG`.

| Word | Stack | Meaning |
|---|---|---|
| `APP-SCREEN` `END-APP-SCREEN` | ( -- ) | start and end a program's screen: font 1, no status line or cursor; the end puts the font and the status line back as they were. Calls nest: only the outermost `END-APP-SCREEN` puts the console back |
| `TEXT-BG` | ( -- addr ) | a variable: the background of text (black) |
| `AT-TEXT` | ( col row c-addr u -- ) | text at a column and row |
| `XY-TEXT` `CTEXT` | ( x y c-addr u -- ) | text at a pixel; centred on x |
| `CR>XY` | ( col row -- x y ) | the pixel where a column and row start |
| `AT-FIELD` | ( col row c-addr u width -- ) | text padded with spaces or cut to a width, so it covers what was there |
| `$AT-FIELD` | ( col row width -- ) | the same for the string being built (util.fs) |
| `CLEAR-ROWS` | ( first last -- ) | blank whole rows |
| `HILITE` | ( flag -- ) | the colours of a row in a list: black on cyan when chosen, else white on black |
| `TITLE-BAR` | ( c-addr u -- ) | the title, white on navy, on row 0 |
| `KEY-BAR` `NOTE-BAR` | ( c-addr u -- ) | the bottom strip: the keys that work (light grey), or a message (yellow) |
| `BOTTOM-BAR` | ( c-addr u color -- ) | the bottom strip in a colour of your own |
| `GETKEY` | ( -- key ) | wait for a key: a character, or one of the `K-` codes (`K-UP`, `K-ENTER`, `K-ESC` ...) |
| `TEXT-PAGE` `PAGE-LINE` `WAIT-PAGE` | ( c-addr u -- ) ( c-addr u -- ) ( -- ) | a page of help: a title, then a line at a time, then wait for a key |

**Typing a line**

| Word | Stack | Meaning |
|---|---|---|
| `EDIT-LINE` | ( c-addr u col row width -- c-addr' u' flag ) | type a line in place, starting from some text: Enter gives true, Esc false. Left, Right, Home and End move; Backspace deletes before the cursor, Del under it (at the end, the whole line). The text is in a buffer the next `EDIT-LINE` reuses |
| `LINE-MAX` | ( -- n ) | a value: the longest line, which then scrolls in the field (0: width-1 characters) |
| `LINE-MOVES` | ( -- flag ) | a value: when true, Tab, Up, Down, PgUp, PgDn and F1-F12 end the line too, as Enter does |
| `LINE-KEY` | ( -- key ) | the key that ended the last `EDIT-LINE` |
| `ASK-LINE` | ( c-addr u -- c-addr' u' flag ) | ask a question on row 23 and type the answer on row 24 (the caller draws those rows again afterwards) |
| `ASK-LONG` | ( c-addr u max -- c-addr' u' flag ) | the same, for an answer of up to max characters |
| `ASK-EDIT` | ( c-addr u text u max -- c-addr' u' flag ) | the same, starting from some text |

**A list to choose from**

`LIST-PICK` ( n first xt -- i key ) shows n things, with thing first chosen,
and lets Up, Down, PgUp, PgDn, Home and End move; any other key ends it,
giving the thing chosen and the key. xt ( i row -- ) draws thing i from a
row in the colours `HILITE` has set, filling the width. The values
`LIST-ROW` (1) and `LIST-ROWS` (23) give the rows the list takes, `LIST-H`
(1) the rows each thing takes, and `LIST-TOP` the first thing shown (set it
to 0 for a new list).

```forth
: FRUIT ( i -- c-addr u )  S" apple banana cherry " ROT 0 ?DO NEXT-TOKEN 2DROP LOOP NEXT-TOKEN 2NIP ;
: FRUIT-ROW ( i row -- )  0 SWAP ROT FRUIT 53 AT-FIELD ;
: CHOOSE ( -- )  APP-SCREEN  S" Fruit" TITLE-BAR  S" Enter chooses" KEY-BAR
  0 TO LIST-TOP  3 0 ['] FRUIT-ROW LIST-PICK  END-APP-SCREEN
  K-ENTER = IF FRUIT TYPE ELSE DROP THEN ;
```

## launch.fs

```forth
CREATE MY-MENU  ," " ," Things" ," "                 \ a heading
                ," ohm" ," Ohm's law" ," V, I, R, P"  \ apps/x/ohm.fs, word OHM
                0 C, 0 C, 0 C,
: MINE ( -- )  MY-MENU S" apps/x/" S" My programs" LAUNCHER ;
```

`LAUNCHER` ( menu c-addr u title-addr u -- ) shows a menu until Esc. An
entry is a file's name (none for a heading), a title and a line about it;
the program's file is the folder, the name and `.fs`, and its word is the
name (the part after the last `/`). Each program is loaded when chosen,
run, and forgotten, with what it loaded; a program can be a menu itself.
`USE-MENU` and `RUN-ENTRY` ( i -- ) do the same from a screen of your own.

## autostart.fs

| Word | Stack | Meaning |
|---|---|---|
| `AUTOSTART?` | ( -- flag ) | does `autoexec.fs` (in the folder CalcForth starts in) have the line that loads the menu? |
| `SET-AUTOSTART` | ( flag -- ior ) | add the line `INCLUDE apps/menu.fs  MENU`, or take it out, keeping the file's other lines (the new file is written as `autoexec.new` first; a file left with no lines is deleted) |
| `CONTAINS?` | ( c-addr u c-addr2 u2 -- flag ) | is the second string in the first, in either case? |

The home screen's P key and the Settings program use them.

## time.fs

Times are seconds since 1970 in a cell (UTC unless it says otherwise), so
they run out in 2038 where cells are 32 bits; days are days since 1970.

| Word | Stack | Meaning |
|---|---|---|
| `DAYS` `CIVIL` | ( y m d -- n ) ( n -- y m d ) | a date to days since 1970, and back |
| `WEEKDAY` `DAY$` `MONTH$` | ( n -- 0..6 ) ( 0..6 -- c-addr 3 ) ( 1..12 -- c-addr 3 ) | the day of the week (0 Sunday) and the names |
| `UNIX-NOW` `LOCAL-NOW` | ( -- secs ) | the clock, in UTC and in its time zone |
| `SECS>DAYS` `SECS>TIME` | ( secs -- days ) ( secs -- s m h ) | |
| `HH:MM$` `DATE$` `DAY-MONTH$` | ( secs -- c-addr u ) ( days -- c-addr u ) | `14:05`, `Thu 10 Dec 2026`, `Thu 10 Dec` |
| `TZ-LOCAL` | ( utc c-addr u -- local ) | the time by a POSIX time-zone rule, such as `EST5EDT,M3.2.0,M11.1.0` |
| `TZ-ABBR` `TZ-EAST` | ( -- c-addr u ) ( -- secs ) | then: the zone's short name (`EDT`), and how far ahead of UTC |
| `UTC-OFFSET$` | ( secs -- c-addr u ) | `UTC+5:30`, `UTC-5`, `UTC` |
| `WEB-DATE>SECS` | ( c-addr u -- secs true \| false ) | an RSS (RFC 822) or ISO 8601 date |
| `AGE$` | ( secs -- c-addr u ) | how long ago: `now`, `5m`, `3h`, `2d` |
| `AGO+` | ( secs -- ) | add how long ago to the string being built: `now`, or `5m ago` |
| `MONTH-DAYS` | ( y m -- n ) | the days in a month |
| `ISO>DAYS` | ( c-addr u -- days true \| false ) | a date written `2026-12-10` |
| `ISO>SECS` | ( c-addr u -- secs true \| false ) | `2026-12-10T14:05` (the time can be left out, and seconds added) |
| `CLOCK>SECS` | ( s m h d mo y -- secs ) | a time as `TIME&DATE` gives it |
| `RFC822>SECS` `ISO8601>SECS` | ( c-addr u -- secs true \| false ) | `Thu, 10 Dec 2026 13:12:27 GMT` (RSS) and `2026-12-10T10:00:25-05:00` (Atom), as UTC |
| `MONTH#` | ( c-addr u -- 1..12 \| 0 ) | a month by its name (the first three letters count), in either case |
| `ZONE-SECS` | ( c-addr u -- secs ) | how far ahead of UTC a date's zone is: `+0100`, `-05:00`, `GMT`, `EST`, `PDT` ... |
| `TZ-RULE` | ( c-addr u -- ) | take a POSIX rule apart: `TZ-STD` and `TZ-DST` then hold how far west of UTC standard and summer time are, in seconds, and `TZ-SUMMER?` whether there is summer time; after `TZ-LOCAL`, `TZ-IN-SUMMER` says whether it was in force |
| `DAY-SECS` | ( -- 86400 ) | |

## web.fs and json.fs

```forth
<URL S" https://api.example.com/find?q=" URL+  S" fish & chips" URL-ENC+
URL> BUF 4000 FETCH  ( u ior )        \ ior 0: u bytes in BUF
BUF SWAP S" results.0.name" JSON-PATH IF  PAD 80 JSON$ TYPE  THEN
```

| Word | Stack | Meaning |
|---|---|---|
| `<URL` `URL+` `URL-ENC+` `URL-N+` `URL>` | | build a URL, with parts percent-encoded |
| `FETCH` | ( url u buf size -- u ior ) | a page into memory; `WEB-FULL` says whether it was cut short |
| `FETCH-FILE` | ( url u file u -- ior ) | a page into a file |
| `WEB-OPEN` | ( url u -- fileid ior ) | a page to read a piece at a time |
| `WEB-ERROR$` | ( ior -- c-addr u ) | what went wrong, in words |
| `NET-READY?` | ( -- flag ) | Wi-Fi up, waiting a while if it is joining |
| `FAKE-URL` | ( key u file u -- ) | on the computer: a URL with key in it reads the file instead |
| `JSON-PATH` | ( c-addr u path u -- value u true \| false ) | a value by a path such as `a.b.0.c` |
| `JSON-KEY` `JSON-ITEM` `JSON-ITEMS` `JSON-NEXT` `JSON-COUNT` | | by key, by place, one by one |
| `JSON>F` `JSON>N` `JSON-NULL?` `JSON-TRUE?` | | a value as a number or a flag |
| `JSON$` | ( value u dest size -- dest u' ) | a string's text, escapes undone |

## minimuf.fs

| Word | Stack | Meaning |
|---|---|---|
| `MUF-PATH` | ( F: lat1 lon1 lat2 lon2 -- ) | the path, in degrees (north and east positive) |
| `MINIMUF` | ( F: month day hour ssn -- mhz ) | the MUF at an hour (UTC) for a sunspot number |
| `FLUX>SSN` | ( F: flux -- ssn ) | a sunspot number from the 10.7 cm flux (Stewart and Leftin) |
| `MUF-KM` | ( F: -- km ) | the path's length, after `MINIMUF` |

```forth
38.9E0 -77.0E0 51.5E0 -0.1E0 MUF-PATH
24 0 DO  12E0 10E0 I S>F 72E0 MINIMUF  I . F. CR  LOOP     \ a day's MUFs
```

## station.fs, cty.fs and qrz.fs

The radio programs share your station's settings, from the file
`apps/radio/station.cfg` (the Radio menu's My station writes it).

| Word | Stack | Meaning |
|---|---|---|
| `STATION-LOAD` `STATION-SAVE` | ( -- ) ( -- ior ) | read the settings, or write them |
| `MY-CALL` `MY-GRID` | ( -- c-addr u ) | your callsign and grid square (blank if not set) |
| `MY-QTH` | ( -- flag ) ( F: -- lat lon \| ) | where you are: the grid square, or else SatTrack's location |
| `QRZ-USER` `QRZ-PASS` `APRS-PASS` | ( -- c-addr u ) | logins |
| `CLUSTER-HOST` `CLUSTER-PORT` `APRS-RANGE` | ( -- c-addr u ) ( -- n ) ( -- km ) | the DX cluster, and how far APRS looks |
| `SETTING!` | ( c-addr u i -- ) | change setting i (0 the call, 1 the grid, 2 and 3 the QRZ.com login, 4 the cluster, 5 the APRS-IS passcode, 6 its range) |
| `CTY-FIND` | ( c-addr u -- flag ) | a callsign's entity, into the words below; false if not found (`CTY-WHY`: 1 no file, 2 not found, 3 at sea) |
| `CTY-NAME` `CTY-PFX` `CTY-CONT` | ( -- c-addr ) | its name, main prefix and continent, counted strings |
| `CTY-CQ` `CTY-ITU` | ( -- n ) | its zones |
| `CTY-LAT` `CTY-LON` `CTY-UTC` | ( F: -- r ) | where it is (north and east positive), and its hours ahead of UTC |
| `CTY-FILE` | ( -- c-addr ) | the file, a counted string: `apps/radio/cty.dat` |
| `QRZ-LOOKUP` | ( c-addr u -- ior ) | a callsign's record; 0 when it came (it logs in first, and again when the session runs out) |
| `QRZ-FIELD` | ( c-addr u -- c-addr' u' ) | a field of the record, by its name in QRZ.com's XML (`fname`, `addr2`, `grid`, `qslmgr`...), or nothing |
| `QRZ-ERROR$` | ( ior -- c-addr u ) | what went wrong, in words |

On a Pico, which has no Wi-Fi, `qrz.fs` loads only stand-ins for these
four words, which say that QRZ.com needs a Pico 2 W, to leave its 26 KB
(with the text and web libraries) to the program.

## tcp.fs

A program that talks to a server a line at a time (a DX cluster, APRS-IS,
Gopher) opens one connection, sends lines, and takes the lines that come
when it likes, so it can watch the keys meanwhile.

| Word | Stack | Meaning |
|---|---|---|
| `TCP-OPEN` | ( c-addr u port -- ior ) | connect to a host |
| `TCP-SEND` | ( c-addr u -- ior ) | a line, with CR LF after it |
| `TCP-LINE?` | ( -- c-addr u true \| false ) | a line, if a whole one has come; a prompt that does not end (`login: `) comes after a second and a half, with `TCP-PROMPT?` true |
| `TCP-WAIT-LINE` | ( ms -- c-addr u true \| false ) | the next line, waiting up to ms |
| `TCP-OPEN?` | ( -- flag ) | still connected? |
| `TCP-CLOSE` | ( -- ) | close it |
| `FAKE-TCP` | ( host u file u -- ) | on the computer: a host that sends a file's lines instead; the last line sent is kept in `TCP-SENT` |

## jsonfile.fs, places.fs and cards.fs

| Word | Stack | Meaning |
|---|---|---|
| `JSON-EACH-FILE` | ( c-addr u depth xt -- ior ) | hand each object or array at a depth in a JSON file to xt ( c-addr u -- flag ), which reads it with `json.fs` and gives true to go on: depth 1 for the items of `[ {..}, {..} ]`, 2 for those one level down |
| `JSON-EACH` | ( fileid depth xt -- ) | the same, for a file already open |
| `PLACE?` | ( c-addr u -- flag ) ( F: -- lat lon \| ) | a place typed in: `FN31pr`, `51.5 -0.1`, or a city's name from `apps/world/cities.dat` (chosen from a list when there are several); `PLACE-NAME` holds its name and `PLACE-TZ` a city's time-zone rule |
| `USE-PILES` | ( addr n size -- ) | n piles of up to size - 1 cards, in memory of yours |
| `PUSH` `POP` `TOP@` `CARD@` `#CARDS` | ( c n -- ) ( n -- c ) ( n -- c ) ( n i -- c ) ( n -- u ) | cards on and off pile n |
| `SHIFT` | ( src dst i -- ) | the cards from place i of one pile onto another |
| `RANK` `SUIT` `RED?` `DOWN?` `RANK$` | ( c -- n ) ... | a card (0 to 51, ace first, spades, hearts, diamonds, clubs; 128 more when face down) |
| `SHUFFLE` `TURN-UP` | ( n -- ) | shuffle a pile; turn its top card up |
| `USE-UNDO` `SNAPSHOT` `UNDO` | ( addr n cards -- ) ( -- ) ( -- flag ) | keep the piles before each move, and go back |
| `CARD-AT` `FRAME-AT` | ( c x y -- ) ( x y color -- ) | draw a card (face up or down), or a frame round one |

## form.fs

A worksheet is a screen of rows, numbered from 0: values to type, values
worked out from them, choices and headings, as in a spreadsheet with one
column. The program lists the rows and gives `RUN-SHEET` a word that works
out the results; it runs each time a value changes.

```forth
REQUIRE apps/lib/form.fs
0 CONSTANT VOLTS   1 CONSTANT AMPS   2 CONSTANT RES
: WORK ( -- )   VOLTS SET? AMPS SET? AND 0= IF RES NO-RESULT EXIT THEN
  VOLTS VAL AMPS VAL F/ RES RESULT ;
: OHM ( -- )
  S" Ohm's law" NEW-SHEET
  S" Voltage" S" V" 4 SIG IN-ROW
  S" Current" S" A" 4 SIG IN-ROW
  S" Resistance" OHM$ 4 SIG OUT-ROW
  ['] WORK RUN-SHEET ;
```

**Building a sheet**

| Word | Stack | Meaning |
|---|---|---|
| `NEW-SHEET` | ( c-addr u -- ) | start a sheet with a title |
| `IN-ROW` | ( label u unit u fmt -- ) | a value to type, or to be worked out from the others |
| `OUT-ROW` | ( label u unit u fmt -- ) | a value that is only worked out |
| `HEAD-ROW` `GAP-ROW` | ( c-addr u -- ) ( -- ) | a heading in yellow; an empty row |
| `CHOICE-ROW` | ( label u xt count -- ) | one of count choices, changed with Left and Right; xt ( i -- c-addr u ) names choice i |
| `TEXT-ROW` | ( label u buf size -- ) | text typed into a counted-string buffer of size bytes |
| `LENGTH-ROW` `LENGTH-OUT` | ( label u -- ) | a length to type or be worked out, or one only worked out: shown in metres and feet (millimetres and inches under a metre), typed in any of them (`LEN>F`) |
| `RF-ROW` | ( label u digits -- ) | a radio frequency: shown in Hz with a prefix, typed in MHz unless a prefix says otherwise (`RF>F`) |
| `RUN-SHEET` | ( xt -- ) | show the sheet until Esc; xt ( -- ) works out the results |
| `MAX-ROWS` | ( -- 21 ) | the most rows a sheet can have |

A row's format says how its value is shown: `n SIG` with n significant
digits and an SI prefix (`4.7k`), `n DEC` with n decimal places and no
prefix, `n PLAIN` with n significant digits and no prefix; or the xt of a
word ( F: r -- ) that adds the value, with its unit, to the string being
built (util.fs), in up to 31 characters.

**Values**

| Word | Stack | Meaning |
|---|---|---|
| `VAL` | ( n -- ) ( F: -- r ) | row n's value |
| `SET?` | ( n -- flag ) | does it have one? |
| `TYPED?` | ( n -- flag ) | was it typed (rather than worked out)? |
| `KIND` | ( n -- kind ) | `ROW-IN`, `ROW-OUT`, `ROW-CHOICE`, `ROW-HEAD` or `ROW-TEXT` |
| `RESULT` | ( n -- ) ( F: r -- ) | give a row a worked-out value |
| `NO-RESULT` | ( n -- ) | the row has no value |
| `TYPE-VALUE` | ( n -- ) ( F: r -- ) | give a row a value as if it had just been typed |
| `PRESET` | ( n -- ) ( F: r -- ) | a starting value, older than anything typed |
| `CHOICE` `CHOICE!` | ( n -- i ) ( i n -- ) | a choice row's choice |
| `TEXT$` | ( n -- c-addr u ) | a text row's text |
| `LABEL!` `UNIT!` | ( c-addr u n -- ) | change a row's label or unit (the text must stay where it is) |
| `PARSER!` | ( xt n -- ) | how typed text becomes the row's value: xt ( c-addr u -- flag ) ( F: -- r \| ); `SI>F` unless set |
| `AS-SHOWN` | ( n -- ) | Enter on the row edits the text shown (the parser must read it back) |
| `SHEET-NOTE` | ( c-addr u -- ) | a line under the rows, in yellow |
| `REWORK` | ( -- ) | work out the results again and draw them (after a key of the program's own) |

A row can often be worked out from more than one other: power from voltage
and current, or from voltage and resistance. These words tell which values
the person typed last, so the work word can use those:

| Word | Stack | Meaning |
|---|---|---|
| `NEWEST-TWO` | ( first last -- n1 n2 true \| false ) | of rows first to last, the two typed most recently, the newest first |
| `NEWEST` | ( first last -- n true \| false ) | the one typed most recently |
| `LATER` | ( n1 n2 -- n true \| false ) | which of two rows was typed later |
| `OTHERS-UNSET` | ( first last n1 n2 -- ) | rows first to last other than n1 and n2 lose their values |
| `NO-RESULTS` | ( -- ) | every value worked out goes back to unset |

Three deferred words let a program add to the sheet; `NEW-SHEET` sets them
to do nothing (and the help to the keys' help):

| Word | Stack | Meaning |
|---|---|---|
| `SHEET-DRAW` | ( -- ) | more drawing below the rows, such as a picture |
| `SHEET-KEY` | ( key -- key \| 0 ) | keys the program handles itself; give 0 for a key handled |
| `SHEET-HELP` | ( -- ) | the help that ? and F1 show (`SHEET-KEYS-HELP` is the keys') |

The keys: Up and Down choose a row; a digit, `.`, `-` or `+` starts typing a
value, which Enter takes and Esc does not; Enter changes the value there;
Left and Right change a choice; Del or Backspace clears a value; ? or F1
shows the help; Esc leaves. Typed values are white, those worked out cyan,
and rows without a value show `-` in grey.

## eng.fs

| Word | Stack | Meaning |
|---|---|---|
| `SI>F` | ( c-addr u -- flag ) ( F: -- r \| ) | a number with an SI prefix: `4k7`, `4.7k`, `100n`, `2.2u`, `14.074M`, `47R`; a prefix between digits is also the decimal point, and anything after the number (a unit) is ignored |
| `ENG$` | ( digits -- c-addr u ) ( F: r -- ) | r with digits significant digits and an SI prefix: `4.7k`, `14.074M`, `100n` (the micro sign is character 181) |
| `PLAIN$` | ( digits -- c-addr u ) ( F: r -- ) | r with digits significant digits and no prefix: `20.12`, `0.0591` (very large numbers get a prefix after all) |
| `(ENG)` `(PLAIN)` | ( digits -- char ) ( F: r -- ) ( digits -- ) ( F: r -- ) | the same, added to the string being built; `(ENG)` gives the prefix letter, or a space, rather than adding it |
| `SI-EXP` `SI-LETTER` | ( char -- n true \| false ) ( n -- char ) | a prefix letter's power of ten, and the letter for a power (a multiple of 3) |
| `LEN>F` | ( c-addr u -- flag ) ( F: -- metres \| ) | a length: `25` or `25m`, `25mm`, `2.5cm`, `1.2km`, `66ft` or `66'`, `12in` or `12"`, `2mi` |
| `RF>F` | ( c-addr u -- flag ) ( F: -- hz \| ) | a radio frequency as a ham types it: `14.2` is MHz, `14200000` (100000 or more) Hz, and a prefix says otherwise: `7125k`, `2.4G` |
| `>DB` `DB>` | ( F: ratio -- dB ) ( F: dB -- ratio ) | power ratios |
| `>DBV` `DBV>` | ( F: ratio -- dB ) ( F: dB -- ratio ) | voltage ratios |
| `W>DBM` `DBM>W` | ( F: watts -- dBm ) ( F: dBm -- watts ) | |
| `E-NEAREST` | ( n -- ) ( F: r -- r' ) | the value of the E-series En nearest to r (as a ratio): n is 3, 6, 12, 24, 48, 96 or 192 |
| `E-VALUE` | ( i n -- u ) | value i (from 0) of series En, as three digits: 100, 110, 120 ... 910 for E24 |
| `E-COUNT?` | ( n -- flag ) | is n a series these words know? |
| `C0` `MU0` `EPS0` `K-BOLTZ` | ( F: -- r ) | the speed of light (m/s), the magnetic and electric constants, the Boltzmann constant |
| `DEG$` `OHM$` | ( -- c-addr u ) | the units `°` and `ohm` |
| `CH-DEG` `CH-PM` `CH-SQ` `CH-MICRO` `CH-TIMES` `CH-DIV` | ( -- char ) | the fonts' characters ° ± ² µ × ÷ (176, 177, 178, 181, 215, 247) |

## rpn.fs

The calculators' language: a line of numbers and names worked on the float
stack, as on an RPN calculator. Numbers can have SI prefixes (`4k7`).
The names are in the word list `RPN-WORDS`: arithmetic (`+ - * / ^ inv sq
sqrt cbrt`), `sin cos tan` and their inverses and hyperbolic forms, `ln log
exp alog`, the stack (`dup drop swap over rot clr`), `pi e c` (the speed of
light), `par` and `ser` (two resistances in parallel and in series), `xl`
and `xc` (reactance from f and L or C), `res` (resonance of L and C), `wl`
(wavelength), `db dbv undb undbv dbm w`, `r>p p>r`, `rad deg`, and `sto`
and `rcl`. Any other CalcForth word can be used as well.

| Word | Stack | Meaning |
|---|---|---|
| `RPN-LINE` | ( c-addr u -- ) | work through a line: `S" 4k7 2k2 par" RPN-LINE F.` |
| `RPN-TOKEN` | ( c-addr u -- ) | one word: a number goes on the float stack, a name runs |
| `RPN-FIND` | ( c-addr u -- xt true \| false ) | a calculator name, then any other word |
| `RPN-COMPILE` | ( c-addr u -- xt ) | make a formula into a word ( F: -- r ) that reads `X`: `S" x sin x /" RPN-COMPILE`; it throws if a name is unknown |
| `RPN-FORGET-LITS` | ( -- ) | before compiling a new set of formulas: their numbers are kept in a table of 32 |
| `X` | ( F: -- r ) | the formula's variable, an `FVALUE` |
| `MEMORY` | ( F: -- r ) | what `sto` keeps and `rcl` gives |
| `DEGREES?` | ( -- flag ) | a value: trigonometry in degrees (true, as it starts) or radians |
| `>RAD` `RAD>` | ( F: angle -- rad ) ( F: rad -- angle ) | in whichever unit `DEGREES?` says |

`GET-ORDER RPN-WORDS SWAP 1+ SET-ORDER WORDS PREVIOUS` lists the names.

## complex.fs

A complex number is two floats, the real part under the imaginary part:
( F: re im ). 50 + j25 ohms is `50E0 25E0`.

| Word | Stack | Meaning |
|---|---|---|
| `Z+` `Z-` `Z*` `Z/` | ( F: z1 z2 -- z ) | arithmetic |
| `ZNEGATE` `ZCONJ` `ZINV` | ( F: z -- z' ) | -z, the conjugate, 1/z |
| `Z*R` | ( F: z r -- z' ) | times a real number |
| `Z\|\|` | ( F: z1 z2 -- z ) | in parallel: z1 z2 / (z1 + z2) |
| `ZABS` `ZABS2` | ( F: z -- r ) | the magnitude, and its square |
| `ZARG` | ( F: z -- deg ) | the angle, -180 to 180 degrees |
| `>POLAR` `POLAR>` | ( F: re im -- mag deg ) ( F: mag deg -- re im ) | |
| `ZDUP` `ZDROP` `ZSWAP` `ZOVER` | | the float stack, two at a time |
| `Z.` | ( F: z -- ) | print, as `F.` does: `20. -j40.` |

```forth
50E0 25E0  50E0 0E0  Z-  50E0 25E0 50E0 0E0 Z+  Z/  ZABS F.   \ |rho| 0.2425...
```

## radio.fs

| Word | Stack | Meaning |
|---|---|---|
| `S-UNITS$` | ( F: dbm s9 -- ) ( -- c-addr u ) | a signal as an S-meter reading: `S5`, `S9`, `S9+20 dB`, `below S1` (6 dB an S unit) |
| `(S-UNITS)` | ( F: dbm s9 -- ) | the same, added to the string being built |
| `S9-HF` `S9-VHF` | ( F: -- dbm ) | S9: -73 dBm on HF, -93 dBm above 30 MHz (IARU Region 1) |
| `S9-AT` | ( F: hz -- dbm ) | S9 for a frequency |
| `BAND$` | ( F: hz -- ) ( -- c-addr u ) | the amateur band a frequency is in (`20 m`), or an empty string |
| `(BAND)` | ( i -- lo hi c-addr u \| 0 0 0 0 ) | band i: its edges in kHz (the widest of the three IARU regions' allocations) and its name |
| `#BANDS` | ( -- n ) | how many bands there are |

## text.fs

Text for the PicoCalc's fonts, which have ASCII, Latin-1 and some line
drawing and other symbols (codes 128 to 159), but not the rest of Unicode.

**The output buffer.** The words that convert text write it to a buffer
that `<OUT` sets up, and `OUT>` gives what they wrote; what does not fit is
left out.

```forth
CREATE BUF 500 ALLOT
BUF 500 <OUT  S" <p>Fish &amp; chips</p>" HTML>OUT  OUT> TYPE   \ Fish & chips
```

| Word | Stack | Meaning |
|---|---|---|
| `<OUT` | ( c-addr size -- ) | write to a buffer from now on |
| `OUT>` | ( -- c-addr u ) | what has been written |
| `OUT-C` `OUT-S` | ( char -- ) ( c-addr u -- ) | a character or text, as it is |
| `OUT-SPACE` | ( -- ) | a space, unless there is one, or a new line, already |
| `OUT-BREAK` `OUT-PARA` | ( -- ) | a new line, or a blank line, unless there is one already |
| `OUT-TRIM` | ( -- ) | no spaces or line ends at the end |
| `OUT-FULL?` | ( -- flag ) | has the buffer filled? |
| `OUT-LAST` | ( -- char ) | the last character written (10 before anything) |

**UTF-8 and the fonts**

| Word | Stack | Meaning |
|---|---|---|
| `UTF8` | ( cp -- c-addr u ) | the UTF-8 bytes of a code point (in a buffer the next `UTF8` reuses) |
| `UTF8@` | ( c-addr u -- cp n ) | the first character of some UTF-8 text and the bytes it took; -1 1 for a byte that does not start a good character |
| `UTF8-NEXT` | ( c-addr u -- cp n ) | the same, taking a byte that is not good UTF-8 as a Latin-1 character |
| `U8-BYTE` | ( byte -- cp true \| false ) | UTF-8 a byte at a time, for text that comes in pieces: true when a character is complete |
| `GLYPH` | ( cp -- char \| 0 ) | the font character that draws a code point, or 0 if there is none |
| `GLYPH>CP` | ( char -- cp ) | the code point a font character shows |
| `STAND-IN` | ( cp -- char false \| c-addr u true ) | what to draw for a code point: its font character, or a few that stand for it: Latin letters the fonts lack as the nearest letter they have, Greek and Cyrillic in Latin letters, curly quotes and dashes as `"` `'` `-` `--`, `...`, `EUR`, `TM`, `<=`, sub- and superscript digits as digits; nothing for marks, controls and joiners |
| `OUT-CP` | ( cp -- ) | a code point, as the fonts can show it |
| `UTF8>OUT` | ( c-addr u -- ) | UTF-8 text, in the fonts' characters |

**Finding things in text**

| Word | Stack | Meaning |
|---|---|---|
| `ISEARCH` | ( c-addr u c-addr2 u2 -- offset true \| false ) | where some text first is in other text, in either case: `S" Hello World" S" world" ISEARCH` gives 6 true |
| `ISAME?` | ( c-addr u c-addr2 u2 -- flag ) | the same text, in either case? |
| `INDEX-OF` | ( c-addr u char -- n \| -1 ) | where a character first is |
| `SKIP-PAST` | ( c-addr u char -- c-addr' u' ) | the text after a character, or nothing |
| `STR-PAST` | ( c-addr u c-addr2 u2 -- c-addr' u' ) | the text after some text (in either case), or nothing |
| `NAME#` | ( c-addr u list u -- n true \| false ) | which word of a list of words, separated by spaces, a name is (the case counts) |
| `LISTED?` | ( c-addr u list u -- flag ) | is a name (in either case) in a list written `\|p\|div\|`? |

**HTML and XML**

| Word | Stack | Meaning |
|---|---|---|
| `HTML>OUT` | ( c-addr u -- ) | HTML as plain text: tags left out (`p`, `div`, headings, lists, `br` and the like making new lines; `li` a bullet), comments, scripts and styles left out, entities replaced, runs of spaces made one, UTF-8 in the fonts' characters |
| `XML>OUT` | ( c-addr u -- ) | the text of an XML element: its `CDATA` taken as HTML, or else its entities replaced (in place) and the result taken as HTML |
| `ELEMENT` | ( c-addr u name u -- inner u true \| false ) | find an element by its name in XML: what is inside it. `EL-ATTRS` `#EL-ATTRS` are the rest of its start tag, `EL-END` where it ends (an element that does not end takes the rest of the text) |
| `ATTR` | ( tag u name u -- value u true \| false ) | an attribute's value in the text of a start tag: `href="..."` or `href='...'` |
| `ENTITY` | ( c-addr u -- cp true \| false ) | the character an entity names, without `&` and `;`: `amp`, `eacute`, `#8217`, `#x2019` |
| `XML-UNESCAPE` | ( c-addr u -- c-addr u' ) | XML's entities replaced by their UTF-8 bytes, in place |
| `CDATA` | ( c-addr u -- c-addr' u' flag ) | the text inside `<![CDATA[ ... ]]>`, and true if it was there |
| `TAG?` | ( c-addr u -- flag ) | at a `<`: does it start a tag, rather than being a less-than sign? |
| `TAG-NAME` | ( c-addr u -- c-addr n ) | the name at the start of a tag's text |

**Lines**

| Word | Stack | Meaning |
|---|---|---|
| `NEXT-LINE` | ( c-addr u width -- rest u line u ) | the next line that fits in width characters, broken after a space if it can be, or at a line end (10); and the text after it |
| `#LINES` | ( c-addr u width -- n ) | how many lines text takes at a width |

```forth
S" one two three" 7 NEXT-LINE TYPE 2DROP      \ one two
```

## ucd.fs

Unicode characters' names and blocks, from the Unicode Character Database,
in the data file `apps/lib/ucd.dat` (made by `tools/ucd-data.py`). The file
is opened when it is first needed and stays open; names are kept for the
Basic Multilingual Plane and the symbol, emoji and mathematical blocks of
the other planes.

| Word | Stack | Meaning |
|---|---|---|
| `NAME$` | ( cp -- c-addr u ) | a character's name: `$2500 NAME$` gives `BOX DRAWINGS LIGHT HORIZONTAL`; an empty string if it has none |
| `FIND-NAME` | ( c-addr u from -- cp \| -1 ) | the first character from from on whose name has every word of the query, each as part of a word of the name: `S" arrow left" 0 FIND-NAME`. Names made from the code point (CJK ideographs, Hangul syllables) are not searched |
| `UBLOCK` | ( cp -- first last c-addr u true \| false ) | the block a character is in: its first and last code points and its name |
| `BLOCK-N` | ( i -- first last c-addr u ) | block i, from 0 to `#UBLOCKS` - 1 |
| `BLOCK#` | ( cp -- i ) | the number of the block a code point is in, or of the first block after it |
| `#UBLOCKS` | ( -- n ) | how many blocks there are |
| `MADE-UP?` | ( cp -- kind \| 0 ) | is the character's name made from its code point? |
| `UNICODE-VERSION` | ( -- major minor ) | the version of Unicode the file holds |
| `UTF16` | ( cp -- u 1 \| hi lo 2 ) | UTF-16: one code unit, or a surrogate pair |
| `CP$` | ( cp -- c-addr u ) | `U+00E9` |
| `HEX$` | ( u digits -- c-addr u ) | upper-case hex, at least digits long |
| `UCD-OPEN` `UCD-CLOSE` | ( -- flag ) ( -- ) | open the file (false if it is not there), and close it |

`UTF8`, `UTF8@` and the fonts' characters (`GLYPH`) are in text.fs.

## view.fs

Reading text a screen at a time: text in memory or a file, broken into lines
that fit the screen (53 characters, rows 1 to 23), with scrolling, headings
to jump between, and words to find.

| Word | Stack | Meaning |
|---|---|---|
| `VIEW-TEXT` | ( c-addr u title u -- ) | read text in memory |
| `VIEW-FILE` | ( name u title u -- ) | read a text file; it is read a piece at a time, so it can be bigger than memory |
| `VIEW-KEYS` | ( -- xt \| 0 ) | a value: a word ( key -- flag ) for keys of the program's own, run before the viewer's; when it gives true, viewing ends |
| `VIEW-BAR` | ( -- xt \| 0 ) | a value: a word ( -- ) that draws the key bar in place of the viewer's |

The text is in the fonts' characters (text.fs), with line ends (10)
between paragraphs. A line that starts with character 1 is a heading: it
is drawn in yellow, and S lists the headings to jump to. The keys: Up and
Down a line; PgUp, PgDn, Left, Right and Space a screen; Home and End; `[`
and `]` the headings before and after; S the headings; F find; N find the
next; Esc back.

Each line takes a byte of the heap, and every 64th line a cell more, and
the room doubles as it is needed: a novel of 1 MB (some 20,000 lines) takes
34 KB. A Pico (48 KB of heap) or Pico 2 W (64 KB) can take about 32,000
lines, some 1.5 MB of prose, and a Pico 2 twice that. Where the heap runs
out the text is cut short, and the key bar says so at its end.

To start at a place in a file and learn where the reader left it, as the
book reader does, take `VIEW-FILE` apart:

```forth
: READ-AT ( name u offset -- offset' )   \ offsets in the file
  >R R/O OPEN-FILE THROW TO VFID  VFID FILE-SIZE 2DROP TO VSIZE  0 TO VBASE
  S" My file" VTITLE 54 PLACE-MAX
  VINDEX  R> VSIZE 1- MIN 0 MAX VLINE-OF VGO  VLOOP
  VTOP VSTART  VFREE  VFID CLOSE-FILE DROP  0 TO VFID ;
```

`VINDEX` breaks the text into lines, `VLINE-OF` ( offset -- line ) gives the
line an offset is in, `VGO` ( line -- ) makes it the top line, `VLOOP` runs
the viewer, `VTOP` is the line at the top when it ended, `VSTART`
( line -- offset ) where a line starts, and `VFREE` gives the lines' memory
back.

## html.fs

`HTML>TEXT` ( in-fileid out-fileid -- ) turns an HTML or XHTML file (a web
page, a chapter of an e-book) into text for view.fs, reading one file and
writing to the other a piece at a time, so a long page fits. The text is
added to the out file where it stands. Paragraphs end with a blank line;
list items get bullets, or numbers in a numbered list, and are indented when
lists are nested; a picture gives its description (`alt`) in brackets, if
it has one; entities and UTF-8 come out in the fonts' characters; the head,
scripts, styles and SVG are left out. While the value `HTML-HEADS` is true (as
it starts), `h1` to `h3` become headings that view.fs lists: their lines
start with character 1.

```forth
REQUIRE apps/lib/html.fs
REQUIRE apps/lib/view.fs
: SHOW-PAGE ( name u -- )
  R/O OPEN-FILE THROW  S" page.txt" W/O CREATE-FILE THROW  {: in out :}
  in out HTML>TEXT  in CLOSE-FILE DROP  out CLOSE-FILE DROP
  APP-SCREEN  S" page.txt" S" A page" VIEW-FILE  END-APP-SCREEN ;
```

## zip.fs

Reading ZIP files, such as EPUB books: finding a file in one by its name,
and taking it out into a file or into memory. Files stored as they are or
compressed with DEFLATE (as nearly all are) can be taken out; not encrypted
ones, nor ZIP64 files over 4 GB. It needs the firmware's `INFLATE`
(CalcForth 1.2.5).

| Word | Stack | Meaning |
|---|---|---|
| `ZIP-OPEN` | ( c-addr u -- ior ) | open a ZIP file and find its directory |
| `ZIP-CLOSE` | ( -- ) | close it |
| `ZIP-FIND` | ( c-addr u -- flag ) | a file in it by its whole name (`OEBPS/text/one.xhtml`); it becomes the current file |
| `ZIP-EACH` | ( xt -- ) | xt ( c-addr u -- ) for the name of every file in it |
| `ZIP-SEARCH` | ( xt -- flag ) | xt ( c-addr u -- flag ) for each name until it gives true; that file is then the current one |
| `ZIP-SIZE` | ( -- u ) | the current file's size when taken out (`ZIP-CSIZE` as it is stored, `ZIP-METHOD` 0 stored or 8 DEFLATE) |
| `ZIP-EXTRACT` | ( c-addr u -- ior ) | take the current file out into a file of that name |
| `ZIP>FILE` | ( fileid -- ior ) | ... into a file that is open |
| `ZIP-READ` | ( addr max -- u ior ) | ... into memory: at most max bytes of it (through the file `ZIP-TEMP`, `zip.tmp` in the current folder) |
| `ZIP-ENTRIES` | ( -- n ) | how many files the directory lists |

```forth
REQUIRE apps/lib/zip.fs
: CONTAINER ( c-addr u -- )   \ the part of an EPUB book that says where the rest is
  ZIP-OPEN THROW
  S" META-INF/container.xml" ZIP-FIND IF  PAD 200 ZIP-READ THROW  PAD SWAP TYPE  THEN
  ZIP-CLOSE ;
S" book.epub" CONTAINER
```

## browse.fs

`BROWSE` ( title u folder u kinds u -- c-addr u flag ) lets the person go
through the SD card's folders and choose a file. It starts in a folder (at
the top of the card if that is not there), shows the folders first and then
only the kinds of file wanted, and gives the path of the file chosen, or
false. The kinds are file name extensions separated by spaces, in either
case (`S" MOD MP3 WAV"`); none shows every file. Up, Down, PgUp, PgDn, Home
and End choose; Enter opens a folder or takes a file; Backspace or Left goes
up a folder; Esc, Tab and F1 give false, and `BROWSE-KEY` says which. Names
starting with a dot, and the card's `System Volume Information` folder, are
not shown.

After it, the program can go on to the other files of the folder (as the
music player goes to the next track):

| Word | Stack | Meaning |
|---|---|---|
| `BROWSE-DIR` | ( -- c-addr ) | the folder shown last, a counted string |
| `BROWSE-KEY` | ( -- key ) | the key that ended `BROWSE` |
| `#FOUND` | ( -- n ) | how many files (not folders) were shown |
| `FOUND` | ( i -- c-addr u ) | file i's path, in the order shown (the next `FOUND` overwrites it) |
| `FOUND#` | ( -- i ) | the file chosen |
| `B-OPEN` | ( -- ) | read `BROWSE-DIR` again, without showing it |
| `B-FREE` | ( -- ) | give back its memory: up to 300 names, in 14 KB of the heap that `BROWSE` takes the first time (a menu does this itself when the program ends) |
| `EXTENSION` | ( c-addr u -- c-addr' u' ) | the part of a name after its last dot (empty if none) |
| `BASE-NAME` | ( c-addr u -- c-addr' u' ) | the last part of a path |
| `SIZE$` | ( u -- c-addr u ) | a size in bytes, KB or MB |

It needs the firmware's directory words (`DIR-OPEN` ... , CalcForth 1.2.4).

```forth
REQUIRE apps/lib/browse.fs
: PICK-TUNE ( -- )
  APP-SCREEN  S" A tune" S" /music" S" MP3 WAV" BROWSE  END-APP-SCREEN
  IF 2DUP EXTENSION S" WAV" S=I IF WAV-PLAY ELSE MP3-PLAY THEN THROW ELSE 2DROP THEN ;
```

## files.fs

For programs that open and save files they name themselves, such as the
text editor: a list of the files used last (kept in a file on the SD card)
to choose from or type a name, and saving so that the old file is replaced
only once the new one is written.

| Word | Stack | Meaning |
|---|---|---|
| `LOAD-RECENT` | ( c-addr u -- ) | the list of files used last, from a file (say `apps/office/recent.txt`) |
| `RECENT+` | ( c-addr u -- ) | put a name at the top of the list and save the list (10 names at most) |
| `PICK-FILE` | ( title u default u -- c-addr u flag ) | choose one of the files used last, or type a name (starting from a default) |
| `SAVE-SAFELY` | ( name u xt -- ior ) | write a file through xt ( fileid -- ): into the name with `~` added first, which then replaces the old file |
| `#RECENT` `RECENT-NAME` | ( -- n ) ( i -- c-addr u ) | the list |

`browse.fs` chooses a file from the card's folders instead.

## segment.fs

Big numbers in seven segments, for clocks and readings, in the drawing
colour.

| Word | Stack | Meaning |
|---|---|---|
| `SEG-TEXT` | ( c-addr u x y -- x' ) | text from x, y; x' is where it ends. It can have digits, `-` `.` `:` a space, 176 for a degree sign, and the letters `A b C d E F H L n o P r t U y` |
| `SEG-CHAR` | ( char x y -- x' ) | one character |
| `SEG-WIDTH` | ( c-addr u -- pixels ) | how wide `SEG-TEXT` draws some text |
| `SEG-SIZE` | ( w h t gap -- ) | the size of a digit, the thickness of its strokes, and the space after it (24 44 6 6 to start with); the values `SEG-W` `SEG-H` `SEG-T` `SEG-GAP` hold them |
| `SEG-DRAW` | ( mask x y -- ) | some segments: a (top) 1, b 2, c 4, d (bottom) 8, e 16, f 32, g (middle) 64 |

```forth
YELLOW COLOR  S" 12:05" 10 40 SEG-TEXT DROP
```

## game.fs

What the games share.

| Word | Stack | Meaning |
|---|---|---|
| `FRAME-START` | ( -- ) | start timing frames |
| `FRAME` | ( ms -- ) | wait until ms after the last frame began (at once if behind), for a steady speed |
| `BIG-NUMBER` | ( u x y size -- ) | a number in big digits (3 by 5 dots of size pixels), its left edge at x, in the drawing colour |
| `BIG-WIDTH` | ( u size -- pixels ) | how wide `BIG-NUMBER` draws it |
| `BIG-DIGIT` | ( digit x y size -- ) | one digit |
| `HIGH@` | ( name u -- n ) | a game's best score (0 if none), from `apps/games/high.txt` |
| `HIGH!` | ( n name u -- flag ) | keep a score if it is the best; true if it is |
| `LOW!` | ( n name u -- flag ) | the same where less is better (a time) |
| `GAME-OVER` | ( score name u -- flag ) | the end of a game: the score and the best; true to play again (Enter), false to stop (Esc) |
| `MESSAGE` | ( c-addr u -- ) | a message in the middle of the screen, until a key |
| `PANEL` | ( -- ) | a box in the middle of the screen |
| `CENTRE` | ( row c-addr u -- ) | text in the middle of a row |
| `WAIT-ENTER-ESC` | ( -- flag ) | true for Enter, false for Esc |

```forth
: RUN ( -- )  FRAME-START  BEGIN  ( move and draw )  20 FRAME  KEY? UNTIL ;
```

## xfer.fs, zmodem.fs and kermit.fs

File transfers over a link: any file id that reads and writes a stream, a
UART's, a TCP connection's, a Bluetooth link's, an SSH session's, or
`CONSOLE-PORT`'s (the console's own serial links). The Terminal and Files
apps use them; at the console the words below run a transfer through the
console's serial links with a terminal program on the computer (Tera Term,
minicom, SyncTERM, `sz`/`rz`, `kermit`).

| Word | Stack | Meaning |
|---|---|---|
| `XF-LINK` | ( -- fileid ) | a `VALUE`: the link the transfers use |
| `XM-SEND` `XM-RECEIVE` | ( c-addr u -- ior ) | a file by XMODEM (CRC and 1K blocks, or checksum with an old receiver) |
| `YM-SEND` | ( c-addr u -- ior ) | files by YMODEM, their names separated by spaces |
| `YM-RECEIVE` | ( -- ior ) | YMODEM files into the current folder (`TRUE TO YM-STREAM` asks for YMODEM-G) |
| `AS-SEND` `AS-CAPTURE` | ( c-addr u -- ior ) | a text file line by line; what comes, into a file, until Esc or `AS-QUIET` ms (a minute) of quiet |
| `ZM-SEND` `ZM-RECEIVE` | ( c-addr u -- ior ) ( -- ior ) | ZMODEM (zmodem.fs) |
| `K-SEND` `K-RECEIVE` | ( c-addr u -- ior ) ( -- ior ) | Kermit (kermit.fs) |
| `RX` `SX` `RB` `SB` `RZ` `SZ` `RK` `SK` | ( "name ..." -- ) | at the console: receive or send by XMODEM, YMODEM, ZMODEM or Kermit |
| `XF-FILES` `XF-TOTAL` | ( -- n ) | the files and bytes the last transfer moved |

An ior is 0, -1 when the other end cancelled or gave up, or the file's or
the link's error; Brk stops a transfer (-28), and so does Esc (-1, telling
the other end). `ZM-ESCAPE` escapes every control character for a link that
eats some, `ZM-WINDOW` limits how far a ZMODEM sender gets ahead of the
answers for a link that can lose bytes, and `ZM-RESUME` lets a file be
carried on from what the other end has already. Each file's header says the
rest.

## sha.fs and update.fs

`S" abc" SHA256$` gives the 64 hex digits of a string's SHA-256, and
`S" name" FILE-SHA256 ( -- c-addr u ior )` a file's, with the firmware's
`SHA256-INIT`, `SHA256-ADD` and `SHA256-END` underneath.

update.fs brings the apps, libraries and books on the card up to the newest
release, as Settings' "Files and updates" does: over Wi-Fi from GitHub, or
from a release's `calcforth-apps.zip` on the card. It replaces only what
changed, checks every file against the SHA-256 the release lists in its
`calcforth-manifest.txt`, carries on a download that broke off, keeps what
it replaced so that `UNDO-UPDATE` can put it back, and leaves a file you
changed alone, with the new one beside it as `name.new`. GitHub's
certificates are checked against `roots.pem`.

| Word | Stack | Meaning |
|---|---|---|
| `UPDATE-CHECK` | ( -- ior ) | what the newest release would change: `U-VERSION` (counted), `U-NEW#` files of `U-BYTES` bytes, `U-KEEP#` of them yours |
| `UPDATE-INSTALL` | ( -- ior ) | then fetch the apps zip and put the files in |
| `UPDATE-APPS` | ( -- ior ) | both |
| `.UPDATES` | ( -- ) | check, and say what was found |
| `UPDATE-FROM-ZIP` | ( c-addr u -- ior ) | the same from a zip on the card |
| `UNDO-UPDATE` | ( -- ior ) | put back what the last update replaced |
| `FIRMWARE-GET` | ( -- c-addr u ior ) | the release's UF2 file for this PicoCalc, into the UF2 loader's folder |
| `GET-URL` | ( url u path u sum u -- ior ) | any file into a file, carried on if it breaks off, checked if sum (hex) is given |
| `U-ERROR$` | ( ior -- c-addr u ) | what went wrong, in words |

## sftp.fs, mqtt.fs, smtp.fs and llm.fs

Internet services for a Pico 2 W. Each file's header has an example; in
short:

```forth
S" 10.0.0.5" 22 SFTP-CONNECT THROW  SFTP-KEY TYPE     \ check the host key!
S" my password" S" paul" SFTP-LOGIN THROW
S" notes.txt" S" /notes.txt" SFTP-GET THROW            \ remote, then local
S" /forth/x.fs" S" x.fs" SFTP-PUT THROW                \ local, then remote
SFTP-CLOSE

S" broker.lan" 1883 S" picocalc" MQTT-CONNECT THROW
S" 21.5" S" picocalc/temp" MQTT-PUBLISH THROW
S" home/#" MQTT-SUBSCRIBE THROW
BEGIN MQTT-POLL IF MQTT-TOPIC TYPE SPACE MQTT-MESSAGE TYPE CR THEN KEY? UNTIL

S" smtp.example.com" 465 SMTP-SERVER
S" me@example.com" S" my password" SMTP-LOGIN  S" me@example.com" SMTP-FROM
S" you@example.org" S" Hello" S" A note from my PicoCalc." SMTP-SEND THROW

S" http://192.168.1.20:11434/api/chat" LLM-URL  S" llama3.2" LLM-MODEL
S" Why is the sky blue? In a sentence." LLM-ASK THROW TYPE
```

SFTP also lists, renames and removes (`SFTP-LIST`, `SFTP-RENAME`,
`SFTP-RM`, `SFTP-MKDIR`, `SFTP-RMDIR`, `SFTP-STAT`). MQTT works at QoS 0,
with a login (`MQTT-USER`), TLS (`MQTT-TLS`) and retained messages
(`MQTT-RETAIN`). Mail goes over TLS on port 465 unless `FALSE TO SMTP-TLS`
(a relay on your own network). The language model may be Ollama's or any
server with OpenAI's chat API (OpenAI, Groq, OpenRouter, LM Studio,
llama.cpp), with `LLM-KEY` for a key; the conversation is kept until
`LLM-FORGET`.

## infix.fs

`INFIX>RPN ( c-addr u -- c-addr' u' ior )` turns a formula written as on
paper into the language of `rpn.fs`, which the calculators and the grapher
work out: `S" sin(x)/x" INFIX>RPN THROW TYPE` shows `x sin x /`. It knows
`+ - * / ^` (powers from the right: `2^3^2` is `2^9`), a `-` in front, `!`
after a number, brackets, functions with their arguments separated by commas
(`atan2(y, x)`), and the numbers `rpn.fs` reads (`4k7`, `100n`). A formula
that is not one gives `INFIX-BAD`.

## morse.fs and rig.fs

morse.fs has each character's Morse code: `CHAR K CODE$ TYPE` shows `-.-`,
and `CODE>CHAR` reads a code back (kept as bits, a 1 and then a bit for each
element, 1 for a dah). The Morse trainer and the Scope's decoder use it.

rig.fs tunes a radio, as SatTrack does through a pass:

```forth
ICOM-SAT  $A2 TO CIV-ADDR  TRUE TO UP-ON-MAIN     \ an IC-9700 in satellite mode
19200 28 28 RIG-UART THROW                        \ CI-V, one wire on GP28
145.950E6 RIG-DOWN THROW   435.300E6 RIG-UP THROW
RIG-CLOSE
```

The kinds are `ICOM` `ICOM-SAT` `FT817` `FT847` `YAESU` and `KENWOOD`;
`RIG-DOWN` tunes the receiver and `RIG-UP` the transmitter, in hertz as
floats; `RIG-BLE ( c-addr u -- ior )` reaches the radio through a Bluetooth
LE serial adapter by its address instead. The SatTrack guide has a table of
which radios each kind suits.

## The rest of util.fs, astro.fs, gpdata.fs, track.fs, maidenhead.fs and worldmap.fs

| Word | Stack | Meaning |
|---|---|---|
| `AU` `SUN-RADIUS` | ( F: -- km ) | astro.fs: the astronomical unit and the Sun's radius |
| `FREE-SATS` | ( -- ) | gpdata.fs: give the table of satellites' memory back |
| `SAT-ORBITS` | ( F: -- revs ) | track.fs: revolutions since the epoch at `SAT-JD`, from perigee |
| `C-KM/S` | ( F: -- km/s ) | track.fs: the speed of light |
| `SATTRACK-QTH` | ( -- flag ) ( F: -- lat lon \| ) | maidenhead.fs: the location SatTrack saved, if it has |
| `MAP-X` `MAP-Y` `MAP-W` `MAP-H` | ( -- n ) | worldmap.fs: where the map is on the screen, as `MAP-AT` set it |
| `MAP-WEST` `MAP-NORTH` `MAP-SPAN-X` `MAP-SPAN-Y` | ( -- n ) | the part of the world shown, in tenths of a degree, as `MAP-VIEW` set it |
| `LOAD-WORLD` | ( -- flag ) | read `world.dat` into the heap, if it is not there (`DRAW-WORLD` does it) |

## Testing

`tests/apps/run.sh build/host32/calcforth` checks these words against
reference values from the Python `sgp4` and PyEphem packages
(`tests/apps/make-reference.py` makes them), the tz database and an
independent transcription of MINIMUF; then the spreadsheet's formulas,
the tools' and games' own working (`tests/apps/programs.fs`), and the
radio programs' (`tests/apps/radio.fs`, with the made-up `cty.dat` and
QRZ.com answers in `tests/apps/data`). `tests/apps/media.fs` checks
`zip.fs`, `html.fs`, `view.fs` and `browse.fs` with a made-up book and
folder, and the sound, picture and option checks (`sound.fs`, `images.fs`,
`options.fs`) the firmware words the media programs use. `make test` runs
them all.
