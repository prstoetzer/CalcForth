# Tools

Calculators and tools for math, electronics and amateur radio. Open them
from the Tools tile of the [menu](../README.md), or on their own:

```forth
INCLUDE apps/tools/tools.fs
TOOLS
```

![The tools](images/tools.png)

| Tool | Word | What it does |
|---|---|---|
| Calculator | `CALC` | a scientific RPN calculator with the stack in view: SI prefixes (`4k7`, `100n`), `sin`, `sqrt`, `par` and the rest, and any CalcForth word |
| Programmer's calc | `PROG` | RPN as on the HP-16C: whole numbers of 1 to 64 bits, signed or not, in hex, decimal, octal or binary, with the bits, the character and the IEEE float of X |
| Graphs | `GRAPH` | plots y = f(x), written as the calculator takes it (`x sin x /`), and finds roots, maxima and minima, slopes and areas |
| ASCII table | `ASCII` | each code in four bases, its name, how to type it, and the PicoCalc's characters 128 to 255 |
| Unicode | `UNICODE` | a Unicode character map: browse by block, find characters by name, and see each one's UTF-8, UTF-16 and escapes |
| Ohm's law | `OHM` | any two of volts, amps, ohms and watts give the other two |
| Resistors | `RESISTOR` | the nearest E-series value and its colour bands, a divider from standard values, series and parallel |
| Reactance | `LC` | LC resonance, reactances, RC and L/R time constants and corner frequencies |
| Coils | `COIL` | turns on toroid cores for an inductance, and air-core coils |
| Antennas | `ANTENNA` | dipoles, verticals and loops for a frequency, and lengths in feed line |
| SWR and coax | `SWR` | SWR, return loss and mismatch loss from each other or from a load, and feed-line loss |
| L networks | `LMATCH` | the two ways to match a load with one coil or capacitor in series and one across |
| Power and dB | `POWER` | watts, dBm, volts and S units at an impedance; ratios in dB; a receiver's noise floor |
| Radio paths | `PATH` | free-space loss, delay and Fresnel zone; a link budget; the radio horizon |
| Propagation | `MUF` | the highest usable frequency on an HF path, hour by hour (MINIMUF), with solar data from NOAA |
| Locators | `GRID` | two places as Maidenhead locators or latitude and longitude: distance, bearings both ways, sunrise and sunset |
| Morse code | `CW` | a Koch-method trainer, random callsigns to copy, and sending what you type |

Many tools are worksheets: Up and Down choose a row, typing a value and
Enter puts it in, Left and Right change a choice, Del clears a value, and
the rest is worked out at once. Values can have SI prefixes (`4k7` or
`4.7k`, `100n`). `?` shows the keys.

## Propagation

![MUF from Washington, D.C. to London](images/muf.png)

`MUF` shows, for a path, the maximum usable frequency (yellow) through the
day in UTC, and the optimum working frequency, 85% of it (green), against
the amateur bands. Left and Right choose an hour; below the chart are the
best band at that hour and the highest one open.

- **T** sets the place to reach: a Maidenhead locator (`JO01`), a latitude
  and longitude (`51.5 -0.1`), or a city's name, chosen from the 540 cities
  of the world clock. **F** sets where you are; it starts at SatTrack's
  location.
- **U** fetches the solar data from NOAA's Space Weather Prediction Center
  on a Pico 2 W: today's 10.7 cm solar flux, the smoothed sunspot number
  NOAA predicts for the month, and the planetary K index. They are kept in
  `apps/tools/solar.txt` for use without Wi-Fi. **S** and **N** type a flux
  or a sunspot number in instead.
- **M** chooses what the prediction works from: today's flux (turned into a
  sunspot number, by the usual relation) or the month's sunspot number.
  The model was made for the second; the first follows the Sun from day to
  day. **D** predicts for another date.

MINIMUF 3.5 is R. B. Rose's model for the US Navy, published for radio
amateurs in QST in December 1982. It looks at the F2 layer about 2000 km
from each end of the path, from the time of day, the season and the
sunspot number. Its MUFs are monthly medians, so on half the days the real
MUF is higher; it knows nothing of sporadic E or of the absorption that
closes the low bands by day, and a magnetic storm (Kp 5 or more) can close
a path it shows open. The steps follow David L. Mills's C version, whose
notice is in `apps/lib/minimuf.fs`.

## Morse code

`CW` has four parts: **K** the Koch method (groups of the characters
learned so far, at full speed; when you copy 90% or more right, + adds the
next character), **C** random callsigns to copy, **S** sending what you
type, and **T** a table of the code. **O** sets the speed, the Farnsworth spacing,
the tone, the Koch level and the groups' length; they are kept in
`apps/tools/cw.cfg`.
