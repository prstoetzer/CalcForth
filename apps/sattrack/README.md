# SatTrack

SatTrack tracks amateur satellites on the PicoCalc. It shows where a
satellite is now and where to point an antenna, when it will next pass over
and how high it will climb, which satellites are coming up next, what is in
the sky, and a map with the satellite's footprint. It shows the frequencies
to listen and send on with the Doppler shift worked out. The orbits come
from AMSAT's GP data, kept on the SD card so SatTrack works anywhere; a
Pico 2 W can download fresh data over Wi-Fi. You give your location as a
Maidenhead grid square.

![The tracking screen during a pass of the ISS](images/track.png)

## Getting started

1. Copy the `apps` folder into `/forth` on the SD card (see
   [the apps README](../README.md)).
2. At the `ok` prompt:

   ```forth
   INCLUDE apps/sattrack/sattrack.fs
   SATTRACK
   ```

3. The first time, SatTrack opens its settings. Press **G**, type your grid
   square (such as `FN31pr`) and press Enter. **L** takes a latitude and
   longitude instead. **Esc** goes on to the tracking screen.
4. SatTrack needs the right time. A Pico 2 W on Wi-Fi sets its clock by
   itself. Otherwise press **G** for the settings, then **C**, and type the
   date and time in UTC. While the clock is not set, the time at the top
   right is red.

For local times, set your time zone in `autoexec.fs`, for example
`S" America/New_York" TZ` (see section 9 of the [manual](../../docs/MANUAL.md)).
**T** switches between local time and UTC.

## The screens

The number keys or F1 to F5 go from screen to screen; **S** chooses a
satellite, **G** opens the settings, **?** lists the keys, and **Q** or
**Esc** on the tracking screen leaves SatTrack.

### 1 Tracking

The screen above. At the top: the satellite's azimuth and elevation (green
when it is above the horizon), its distance and range rate, its height and
orbit number, the point below it with its grid square, and whether it is in
sunlight. Then the pass in progress or the next one, and the frequencies to
use (below).

The plot shows the pass across your sky, north at the top, the horizon at
the edge and rings at 30° and 60°; the dot marks where the pass starts. While
the satellite is up, a yellow dot (white when it is in shadow) shows where
it is. Beside the plot are the times of AOS, the highest point and LOS, with
their azimuths, and the Sun and the Moon. "Visible to the eye" means the
satellite will be in sunlight while your sky is dark.

The last line tells you how old the orbital elements are: yellow after a
week, red after two. Enter goes to the passes.

### 2 Passes

![The passes of the ISS](images/passes.png)

The next 22 passes of the satellite: date, AOS and LOS, length, highest
elevation, and the azimuths at AOS and LOS. Passes you could see by eye are
in yellow. Up and Down move along the list; Enter shows the pass in detail.

![One pass in detail](images/detail.png)

The detail screen has the plot of the pass and a table of azimuth and
elevation, a row a minute (or more for a long pass), for pointing an
antenna by hand. Up and Down go to the previous or next pass; Esc goes back
to the list.

### 3 Next passes

![The next pass of each satellite](images/next.png)

The next pass of every satellite, in order: satellites in view now come
first ("now", in green, with the time to LOS), then the rest with the time
until AOS. A geostationary satellite above your horizon shows as "GEO".
SatTrack works the list out a satellite at a time, so it fills in over a few
seconds (longer on a Pico) while the keys keep working. When a pass
ends, that satellite's next one takes its place. Enter chooses the
satellite on the highlighted line.

### 4 Sky

![What is in the sky](images/sky.png)

Everything above your horizon now, with the Sun and the Moon. The chosen
satellite is yellow. The plot is redrawn every five seconds.

### 5 Map

![The map](images/map.png)

A world map with every satellite as a dot, the line between day and night
in orange, and you in red. The chosen satellite is yellow, with its track
for the next orbit and, in cyan, its footprint: everywhere it is above the
horizon, so everyone inside can work everyone else through it. The map is
redrawn every 15 seconds.

### Choosing a satellite

![The satellite list](images/choose.png)

**S** lists the satellites by name, with their catalogue numbers and how
old their elements are. Type the start of a name or a number to jump to it
(here every letter, Q included, is part of the name); Backspace takes a
letter back. Up, Down, PgUp and PgDn move, **\*** marks or unmarks a
favourite, Enter chooses, and Esc clears what you typed, then goes back.

Satellites whose elements are more than 30 days from now are grey. Most
likely they have re-entered or are no longer tracked, and SatTrack leaves
them out of the Next passes, Sky and Map screens, where their old elements
would put them in the wrong place.

### Settings

![The settings](images/settings.png)

**G** opens the settings. Press the letter in yellow to change one:

| Key | Setting |
|---|---|
| G | your grid square, 4 to 10 characters |
| L | your latitude and longitude, in degrees, south and west negative (`-33.86 151.21`) |
| H | your height above sea level, in metres |
| E | the lowest pass worth listing: passes that peak below this elevation are left out |
| D | how many days ahead to look for a pass (3) |
| T | local time or UTC |
| C | set the clock, in UTC: `2026-12-10 18:30` (the seconds are optional) |
| U | download fresh orbital data (Pico 2 W) |

SatTrack keeps its settings, your favourites and the satellite you last
chose in `apps/sattrack/sattrack.cfg`, which it writes whenever they change.

## Keys

| Key | Does |
|---|---|
| 1 to 5, F1 to F5 | tracking, passes, next passes, sky, map |
| Left, Right | the previous or next satellite (favourites only, if there are any) |
| S | choose a satellite |
| \* | mark or unmark the satellite as a favourite |
| A | favourites only, or every satellite (when there are favourites) |
| D | the satellite's next frequency, on the tracking screen |
| R | start or stop tuning the radio (see Tuning a radio) |
| Enter | tracking: the passes. Passes: one in detail. Next passes: choose |
| Up, Down, PgUp, PgDn | move in a list |
| - and + | 10 minutes back or ahead |
| [ and ] | an hour back or ahead |
| N | back to now |
| T | local time or UTC |
| G | settings |
| ? | the keys |
| Esc | back; on the tracking screen, leave SatTrack |
| Q | leave SatTrack |

## Looking ahead

**+** and **-** move SatTrack's time 10 minutes at a time, **]** and **[** an
hour, so you can see where a satellite will be and what its pass will look
like. The time at the top right turns yellow and shows how far it is from
now, such as `+110m`. Every screen uses that time. **N** brings it back to
now.

## Favourites

Mark the satellites you work with **\***. Once there are favourites, Left
and Right step through them only, and the Next passes, Sky and Map screens
show only them; **A** switches those screens between your favourites and
every satellite. Favourites have a star after their name.

## Frequencies and Doppler

The frequency line on the tracking screen comes from `freqs.fs`, a list of
lines like

```
FREQ: 25544 437.800 145.990 FM voice, 67 Hz
```

the catalogue number, the downlink and the uplink in MHz (0 when there is
none), and a label. **D** steps through a satellite's lines. RX is the
downlink with the Doppler shift added, the frequency to listen on now; TX is
the frequency to send on so that the satellite hears the uplink frequency,
which is how to keep your own signal in one place on a linear transponder.
For a linear transponder the file gives the middle of the passband. A
satellite with no line in the file gets the Doppler shift at 145.9 and
435.9 MHz instead.

The file that comes with SatTrack has the FM satellites and linear
transponders from AMSAT's frequency tables. Satellites come and go, so check
[AMSAT's status page](https://www.amsat.org/status/) and edit the file to
suit; SatTrack reads it every time it starts. If a line is wrong, SatTrack
says so at the bottom of the screen when it starts, and keeps the lines
before it.

## Tuning a radio

SatTrack can keep a radio on the satellite through a pass (on a Pico 2 or
Pico 2 W: a Pico has no room for it beside SatTrack): **R** on the
tracking screen starts tuning it, once a second, to the RX and TX
frequencies shown, Doppler and all, and **R** again stops (the radio is left
where it was). The file `rig.cfg` beside SatTrack says which radio it is
and how it is connected. It is a line or two of Forth, read each time R
starts tuning: the kind of radio, then the way to it.

```forth
\ an IC-9700 in satellite mode on a CI-V lead: 19200 baud, one wire on GP28
ICOM-SAT  $A2 TO CIV-ADDR  TRUE TO UP-ON-MAIN
19200 28 28 SERIAL-RIG
```

| Kind | Radios | What it tunes |
|---|---|---|
| `ICOM-SAT` | Icom's satellite radios: IC-9700, IC-910H, IC-820H, IC-821H | RX on the main band and TX on the sub band; `TRUE TO UP-ON-MAIN` the other way round, as the IC-9700 has it in satellite mode |
| `ICOM` | any other Icom (one VFO) | RX only |
| `FT847` | Yaesu FT-847 | its satellite RX and TX |
| `FT817` | Yaesu FT-817, FT-818, FT-857 and FT-897 | RX only |
| `YAESU` | Yaesu's newer radios with text commands (FT-991, FT-710, FTDX10 and others) | RX on VFO A, TX on VFO B |
| `KENWOOD` | Kenwood (TS-2000, TS-590 and others) | RX on VFO A, TX on VFO B |

An Icom answers to its CI-V address, `$94` unless `$A2 TO CIV-ADDR` (the
IC-9700's) or another sets it: the radio's menu shows its own. Set the radio
to the baud rate the line gives, and, for the two-VFO kinds, to split or
satellite mode yourself.

The ways to the radio:

- `baud tx rx SERIAL-RIG`: a serial port on two of the PicoCalc's free pins,
  or on one for Icom's one-wire CI-V (tx and rx the same pin). The pins take
  3.3 V only, so the radio's port needs an interface that suits it: a CI-V
  interface for an Icom, a TTL one for the FT-817's CAT socket, an RS-232
  converter for a radio with a 9-pin port.
- `BLE-RIG address`: a Bluetooth LE serial adapter (Pico 2 W), one with the
  Nordic UART service or an HM-10 module, such as a BLE CI-V adapter (the
  OrbitLinkS3 firmware on an M5StickS3 is one):

```forth
ICOM-SAT  $A2 TO CIV-ADDR  TRUE TO UP-ON-MAIN
BLE-RIG 12:34:56:78:9A:BC
```

  `BT-ON 5000 BT-SCAN . .BT-FOUND` lists the devices near by with their
  addresses; SatTrack starts Bluetooth itself if it is off.

A satellite with no frequency line in `freqs.fs` leaves the radio alone, and
one with no uplink is tuned for RX only. If the radio stops answering,
SatTrack says so and stops tuning. The same commands are in the apps
library's `rig.fs`, for programs of your own.

## Orbital data

SatTrack reads `apps/sattrack/amsat-gp.json`: AMSAT's GP data, the "daily
bulletin" behind AMSAT's own pass predictions, with about 90 amateur
satellites. A copy from 19 December 2026 comes with SatTrack so it works
straight away, but elements age (the tracking screen shows how much), so
get a fresh copy now and then:

- **On a Pico 2 W** with Wi-Fi set up (`WIFI-SETUP`): **G** then **U**. The
  new data goes into `amsat-gp.json`; if the download fails, the old file
  stays.
- **On a computer**: download
  `https://orbdata.amsat.org/gpdata/current/daily-bulletin.json` and save
  it on the card as `apps/sattrack/amsat-gp.json`.

AMSAT puts new elements there twice a day, by 00:00 and 12:00 UTC.

If there is no `amsat-gp.json`, SatTrack reads `apps/sattrack/tle.txt`
instead: two-line elements, with or without a name line before each pair,
such as AMSAT's `https://orbdata.amsat.org/tle/current/daily-bulletin.txt`
or a file from CelesTrak. Two-line elements cannot hold catalog numbers
above 69999, so satellites with such numbers (SO-131 and SO-132, for
instance) are only in the GP data. With neither file, SatTrack says where
to get the data.

## Memory

SatTrack and the libraries it uses take about 87 KB of the dictionary,
and the orbital data and the coastline about 20 KB of the heap.

- **Pico 2 and Pico 2 W**: everything loads, with plenty to spare.
- **Pico**: SatTrack fits beside the menu, with about 2 KB to spare, but
  the deep-space part of SGP4 (`apps/lib/sdp4.fs`, 21 KB) does not, nor
  does tuning a radio (`apps/lib/rig.fs` and its part of SatTrack, 4 KB). SatTrack then works out
  satellites with orbits of 225 minutes or more (in AMSAT's data, only
  QO-100) with the near-Earth model, which for QO-100 is within a few
  hundredths of a degree; the tracking screen says "Approximate".

## How it works

- **Orbits**: SGP4 and SDP4 as David Vallado published them in 2006, with
  his later corrections, the WGS-72 constants and the improved mode: the
  same model as AMSAT's pass predictions and the Python `sgp4` library,
  whose results it matches (`tests/apps` checks that).
- **Passes**: the search steps as PREDICT does, in big jumps while the
  satellite is well below the horizon and small ones near it, then finds AOS
  and LOS to the second and the highest point by golden-section search.
  Passes that only graze the horizon for less than a minute can be missed.
- **Visibility**: a satellite is "visible to the eye" if it is in sunlight
  at its highest point while the Sun is more than 6° below your horizon.
- **Sun and Moon**: the Astronomical Almanac's short formulas, good to about
  0.01° for the Sun and 0.3° for the Moon.
- **Accuracy**: with fresh elements, positions are good to a few
  kilometres, a fraction of a degree in your sky and a second or two in
  time; old elements matter far more than anything else. Local times use
  the time zone in force now, so they can be an hour out across a change to
  or from daylight saving time.

SatTrack is built from the words in [apps/lib](../lib/README.md), which you
can use in programs of your own.
