# The apps library

Words for CalcForth programs of your own: dates and times, the Sun and the
Moon, satellite orbits (SGP4 and SDP4), AMSAT GP and TLE data, passes and
Doppler shift, Maidenhead grid squares, a world map, HF propagation, number
formatting; screens, lists, menus and worksheets; text, UTF-8, HTML, XML
and JSON; fetching from the web on a Pico 2 W; time zones; and a `REQUIRE`
that works with `MARKER`. The [apps](../README.md) are built from them.

| File | What it gives you | Needs | Dictionary |
|---|---|---|---|
| `util.fs` | angles, numbers as text, a string builder | | 2 KB |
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
| `form.fs` | worksheets: rows of values, typed in or worked out | eng, screen | 9 KB |
| `eng.fs` | SI prefixes in and out (`4k7`), decibels, engineering notation | util | 6 KB |
| `rpn.fs` | the calculators' language: numbers with SI prefixes and names like `sin` and `par` on the float stack | eng | 4 KB |
| `complex.fs` | complex numbers: impedances, reflection coefficients | util | 1 KB |
| `radio.fs` | S-meter readings and the amateur bands | eng | 2 KB |
| `text.fs` | UTF-8, the fonts' characters (and stand-ins for the rest), HTML and XML to text, entities, line breaking | util | 15 KB |
| `ucd.fs`, `ucd.dat` | Unicode characters' names and blocks, from a data file on the SD card | text | 7 KB |
| `view.fs` | reading text a screen at a time, from memory or a file: headings, sections, finding | text, screen | 10 KB |
| `json.fs` | JSON values by key, place or path, as numbers or text | text | 4 KB |
| `web.fs` | fetching a page into memory or a file on a Pico 2 W, URLs with their parts encoded, errors in words; files stand in for pages on the computer | util | 6 KB |
| `time.fs` | days since 1970, weekdays, Unix time, POSIX time-zone rules, the dates of RSS and JSON | util | 8 KB |
| `segment.fs` | big seven-segment digits, for clocks and readings | util | 2 KB |
| `files.fs` | a list of the files used last to choose from, and saving through a temporary file | screen | 3 KB |
| `game.fs` | what the games share: steady frames, big digits, best scores | screen | 4 KB |
| `minimuf.fs` | MINIMUF 3.5: the maximum usable frequency of an HF path | util | 4 KB |
| `station.fs` | your station for the radio programs: callsign, grid square, logins, kept in `apps/radio/station.cfg` | maidenhead | 3 KB |
| `cty.fs` | a callsign's DXCC entity, zones and place, from AD1C's `cty.dat` on the SD card | util | 6 KB |
| `qrz.fs` | a callsign's record from QRZ.com's XML service, on a Pico 2 W | text, web, station | 5 KB |
| `tcp.fs` | a line at a time over TCP, as a DX cluster, APRS-IS and Gopher talk, without waiting | web | 6 KB |
| `jsonfile.fs` | JSON too big for memory, an object at a time from a file | json | 2 KB |
| `places.fs` | a place typed in: a locator, a latitude and longitude, or a city with its time zone | screen, maidenhead | 2 KB |
| `cards.fs` | playing cards for patience games: piles, moves taken back, cards drawn | game | 3 KB |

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
| `TRIM` | ( c-addr u -- c-addr' u' ) | without spaces at either end |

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
  (`https://newark192.amsat.org/gpdata/current/daily-bulletin.json`, the
  data behind AMSAT's online pass predictions), or CelesTrak's GP JSON. It
  reads the OMM fields (`MEAN_MOTION`, `ECCENTRICITY`, ...) or `TLE_LINE1`
  and `TLE_LINE2`, and names a satellite by `AMSAT_NAME`, else `OBJECT_NAME`.
- **TLE files**, two-line elements with or without a name line before each
  pair, such as AMSAT's `https://www.amsat.org/tle/dailytle.txt`.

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

## Testing

`tests/apps/run.sh build/host32/calcforth` checks these words against
reference values from the Python `sgp4` and PyEphem packages
(`tests/apps/make-reference.py` makes them), the tz database and an
independent transcription of MINIMUF; then the spreadsheet's formulas,
the tools' and games' own working (`tests/apps/programs.fs`), and the
radio programs' (`tests/apps/radio.fs`, with the made-up `cty.dat` and
QRZ.com answers in `tests/apps/data`). `make test` runs it.
