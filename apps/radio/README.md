# Radio

Programs for amateur radio: a logbook, callsigns and the band plan,
propagation and the Moon, spots from the Internet, and tools for the
station. Open them from the Radio tile of the [menu](../README.md), or on
their own:

```forth
INCLUDE apps/radio/radio.fs
RADIO
```

![The radio programs](images/radio.png)

| Program | Word | What it does |
|---|---|---|
| Logbook | `LOGBOOK` | QSOs as they happen, kept as ADIF: each call's country, zones and beam heading, dupes, POTA and SOTA activations, contest numbers, QRZ.com lookups, ADIF files to upload |
| Callsigns | `CALLSIGN` | where a callsign is from (its DXCC entity, zones and local time), the beam heading and distance, the path on a map; with a QRZ.com login, the station's record |
| Band plan | `BANDS` | the US amateur bands, and what each licence class may send in each part of them |
| Morse code | `CW` | a Koch-method trainer, random callsigns to copy, and sending what you type |
| Locators | `GRID` | two places as Maidenhead locators or latitude and longitude: distance, bearings both ways, sunrise and sunset |
| MUF | `MUF` | the highest usable frequency on an HF path, hour by hour (MINIMUF), with solar data from NOAA |
| Space weather | `SPACEWX` | the solar flux, sunspot number, K index, X-rays (flares), solar wind and NOAA's scales (Pico 2 W) |
| Moonbounce | `EME` | the Moon for you and a DX station, Doppler, path loss, polarisation offset, and when you share the Moon |
| DX cluster | `DXCLUSTER` | spots from a DX cluster by telnet, with their countries, by band and on a map (Pico 2 W) |
| POTA and SOTA | `SPOTS` | who is on the air from parks and summits, by band and on a map (Pico 2 W) |
| PSKReporter | `PSK` | who has heard you lately, by band, by distance and on a map (Pico 2 W) |
| APRS | `APRS` | the stations around you through APRS-IS, in a list and on a map, and messages (Pico 2 W) |
| My station | `SETUP` | your callsign, grid square, QRZ.com login, DX cluster and APRS-IS passcode, for the others |
| Antennas | `ANTENNA` | dipoles, verticals and loops for a frequency, and lengths in feed line |
| SWR and coax | `SWR` | SWR, return loss and mismatch loss from each other or from a load, and feed-line loss |
| L networks | `LMATCH` | the two ways to match a load with one coil or capacitor in series and one across |
| Power and dB | `POWER` | watts, dBm, volts and S units at an impedance; ratios in dB; a receiver's noise floor |
| Radio paths | `PATH` | free-space loss, delay and Fresnel zone; a link budget; the radio horizon |
| RF exposure | `RFEXP` | the FCC's exposure limits for a frequency, the power density at a distance, safe distances, and whether a station is exempt from an evaluation |

The programs marked Pico 2 W fetch what they show over Wi-Fi (set it up
with `WIFI-SETUP` at the `ok` prompt); the others work anywhere. F1 (or
`?` in the worksheets) shows each one's keys. In the worksheets a
frequency typed as a plain number is in MHz (`14.2`); a prefix says
otherwise (`7125k`, `2.4G`).

## My station

Start here: **My station** keeps your callsign and grid square for the
others, in `apps/radio/station.cfg`, with your QRZ.com login, the DX
cluster to use (host and port, `ve7cc.net 23` to begin with) and your
APRS-IS passcode (`-1` only listens) and range. Without a grid square,
the programs use SatTrack's location. The QRZ.com password is kept as
plain text on the SD card.

## Logbook

![The logbook (made-up QSOs)](images/logbook.png)

Type a QSO into the fields: Tab or Down goes to the next, Up back, and
Enter logs it with the time (UTC) into `apps/radio/log.adi`, an ADIF file
that logging programs and upload sites read. The frequency (in MHz) and
mode stay for the next QSO. Leaving the call shows its country, zones and
beam heading, or **DUPE** when it was worked on that band and mode today
(POTA's rule), or since a contest began.

- **F2** sets your park or summit for an activation (`US-1234`,
  `W7A/CN-001`); the QSOs logged then carry it.
- **F3** turns contest numbers on, sent from a number you choose; the
  dupes then count from the start of the contest.
- **F4** writes an ADIF file of this activation, named the way POTA likes
  it (`CALL@PARK-DATE.adi`), of today, or of the whole log.
- **F5** shows the whole log; Del deletes a QSO.
- **F6** asks QRZ.com for the name, QTH and grid (Pico 2 W).

## Callsigns

![A callsign looked up (the QRZ.com record is made up)](images/callsign.png)

**C** (or Enter) looks up a callsign in AD1C's country file, `cty.dat`:
its DXCC entity, continent, zones and local time, and from your grid
square the beam heading, the long path and the distance, with the path on
a map (**M**). A call such as DL/W1ABC is taken to be where its shorter
part says, W1ABC/4 is taken to be in the 4 area, and /P, /M and the like
are left out. **U** makes the station the MUF tool's destination.

`cty.dat` is not part of CalcForth. On a Pico 2 W, **D** downloads it
from www.country-files.com; or copy it (the contest version or the big
one) into `apps/radio` on the SD card. Get a new one now and then: new
prefixes and DXpeditions come and go. The logbook and the DX cluster use
it too.

**Q** asks QRZ.com's XML service for the station's record: name,
address, grid square, county, licence class and expiry, QSL routes and
e-mail, and the beam heading then uses the grid square it gives. It needs
a Pico 2 W and a QRZ.com login, typed into My station; most fields need a
QRZ XML Logbook Data subscription. On a Pico, which has no Wi-Fi, the
QRZ.com part is not loaded at all, to leave the room for the rest.

## Band plan

![20 m, with 14.074 MHz marked](images/bands.png)

The US amateur bands (ITU Region 2), from the FCC's rules (47 CFR 97.301,
97.305 and 97.313) as they stood in 2026: Enter shows a band's chart, with
a bar for each licence class coloured by what it may send; **F** finds a
frequency and says who may use it, for what; **C** chooses your class.
Rules change: check the FCC's own text before you rely on an edge.

## Propagation

![MUF from Washington, D.C. to London](images/muf.png)

`MUF` shows, for a path, the maximum usable frequency (yellow) through the
day in UTC, and the optimum working frequency, 85% of it (green), against
the amateur bands. Left and Right choose an hour; below the chart are the
best band at that hour and the highest one open.

- **T** sets the place to reach: a Maidenhead locator (`JO01`), a latitude
  and longitude (`51.5 -0.1`), or a city's name, chosen from the 540 cities
  of the world clock. **F** sets where you are; it starts at My station's
  grid square.
- **U** fetches the solar data from NOAA's Space Weather Prediction Center
  on a Pico 2 W: today's 10.7 cm solar flux, the smoothed sunspot number
  NOAA predicts for the month, and the planetary K index. They are kept in
  `apps/radio/solar.txt` for use without Wi-Fi (Space weather keeps them
  there too). **S** and **N** type a flux or a sunspot number in instead.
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

## Space weather

| ![Space weather (made-up values)](images/spacewx.png) | ![Moonbounce](images/eme.png) |
|---|---|

`SPACEWX` fetches from NOAA's Space Weather Prediction Center: the 10.7 cm
solar flux, the sunspot number NOAA predicts for the month, the planetary
K index for the last week, the X-ray flux for the last six hours (flares
are classed A, B, C, M and X, each ten times the last), the solar wind's
speed and Bz, and NOAA's R, S and G scales. What came last is kept in
`apps/radio/spacewx.txt`, and the flux, sunspot number and K index go to
the MUF tool. The outlook line is only a rough rule of thumb.

## Moonbounce

`EME` shows the Moon for you (from My station's grid square) and for a DX
station (**D**: a grid square, or a callsign, which gives its country's
centre): azimuth and elevation, the Doppler shift of your own echoes and
of the DX station's signal on the band chosen (**B**), the path loss by
the radar equation (the Moon reflecting 6.5% of what hits it) and how much
more it is than at perigee, the spatial polarisation offset between two
linear antennas (Faraday rotation is left out), and bars for when the
Moon is up for each of you, and for both, over the next 24 hours. Left
and Right move an hour, **N** goes back to now.

## Spots

| ![The DX cluster (made-up spots)](images/dxcluster.png) | ![POTA and SOTA (made-up spots)](images/spots.png) |
|---|---|
| ![PSKReporter (made-up reports)](images/psk.png) | ![APRS (made-up stations)](images/aprs.png) |

On a Pico 2 W:

- **DX cluster** logs in to the cluster set in My station by telnet, with
  your callsign, and asks for the last 20 spots. Tab shows the list, a
  map (with your path to the spot chosen) or the cluster's own text; **B**
  shows one band, Enter a spot's country, zones and heading, and **C**
  sends the cluster a command (`SH/DX 20`, `SET/NOANN`, or a spot:
  `DX 14025 W1ABC thanks`). The Reverse Beacon Network's skimmers can be
  had the same way: set `telnet.reversebeacon.net 7000` (CW and RTTY) or
  `7001` (FT8) as the cluster.
- **POTA and SOTA** shows the activators in parks (pota.app) and on
  summits (SOTAwatch), newest first, fetched when it starts, on **U** and
  every 3 minutes. **P** chooses POTA, SOTA or both, **B** a band, Tab a
  map of the parks, Enter a spot's heading and distance. To log a
  park-to-park QSO, type the park into the logbook's Ref field.
- **PSKReporter** shows who has reported hearing your callsign (or
  another, **C**) over the last 15 minutes, hour, 6 hours or day (**W**):
  by band, in a list by distance, and on a map. PSKReporter asks programs
  to wait five minutes between queries, so **U** fetches again only after
  that; the last answer is kept in `apps/radio/psk.xml`.
- **APRS** reads the stations around you from APRS-IS, within the range
  set in My station, in a list (nearest first) and on a map, and shows
  messages. With your own APRS-IS passcode **M** sends a message (as from
  your callsign: only a licensed amateur may send one) and the messages
  sent to you are acknowledged; the passcode `-1` only listens.

## RF exposure

`RFEXP` works out the FCC's exposure limits for a frequency (47 CFR
1.1310), for people who know of the exposure and can control it (averaged
over 6 minutes) and for everyone else (over 30 minutes); the average power
from the power at the antenna, the mode's duty factor and the share of the
time you transmit; the power density at a distance and the distances at
which it is within each limit, as OET Bulletin 65 works them out (with or
without its factor of 2.56 for a reflection from the ground); and whether
the station is exempt from an evaluation (1.1307(b)(3)). These are
far-field estimates: closer than a wavelength or so, they are only a
guide.

## Morse code

`CW` has four parts: **K** the Koch method (groups of the characters
learned so far, at full speed; when you copy 90% or more right, + adds the
next character), **C** random callsigns to copy, **S** sending what you
type, and **T** a table of the code. **O** sets the speed, the Farnsworth
spacing, the tone, the Koch level and the groups' length; they are kept in
`apps/radio/cw.cfg`.

## Files

The programs keep their settings and data in this folder:
`station.cfg`, `log.adi` and `logbook.cfg`, `cty.dat` (yours), `bands.cfg`,
`eme.cfg`, `solar.txt`, `spacewx.txt`, `psk.xml` and `psk.cfg`, `cw.cfg`
and `muf.cfg`. The ADIF files the logbook writes for upload go here too.
