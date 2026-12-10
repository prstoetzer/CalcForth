# CalcForth apps

Programs written in CalcForth, and the library of words they are built
from, for programs of your own.

| | |
|---|---|
| [SatTrack](sattrack/README.md) | an amateur-satellite tracker: where a satellite is, its passes, Doppler, the sky and a map, from AMSAT's orbital data |
| [lib](lib/README.md) | words for dates and times, the Sun and the Moon, satellite orbits (SGP4), AMSAT GP and TLE data, passes and Doppler shift, Maidenhead grid squares, a world map, and numbers as text |

![SatTrack](sattrack/images/track.png)

## Installing

Copy this `apps` folder into the `forth` folder on the SD card, so that the
card has `/forth/apps/sattrack/sattrack.fs`. CalcForth starts in `/forth`,
and the files load each other with paths that start at `apps/`, so use them
from there (`PWD` shows where you are; `CD /forth` goes back).

Then, at the `ok` prompt:

```forth
INCLUDE apps/sattrack/sattrack.fs
SATTRACK
```

Loading takes a few seconds. Put the `INCLUDE` line in `autoexec.fs` to have
SatTrack ready at every start-up, and type `SATTRACK` when you want it.

## Memory

| | Pico | Pico 2 | Pico 2 W |
|---|---|---|---|
| Dictionary | 112 KB, 99 KB free at start | 256 KB | 192 KB |
| SatTrack and its libraries | 82 KB, without the deep-space part | 103 KB | 103 KB |

On a Pico the deep-space part of SGP4 (`lib/sdp4.fs`, 21 KB) is left out;
SatTrack's guide says what that means. The libraries on their own take from
2 KB (`util.fs`) to 43 KB (everything but `sdp4.fs` and `worldmap.fs`), so
programs of your own have room on any of them.

## Testing

From the repository, `tests/apps/run.sh build/host32/calcforth` checks the
libraries on the Linux host build against reference values from the Python
`sgp4` and PyEphem packages; `make test` runs it with the other tests.
