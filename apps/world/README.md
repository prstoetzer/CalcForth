# World

A world clock, an atlas of the countries and territories with their
capitals and facts about each, the latest earthquakes, the Sun and the
Moon for a place and a day, and a chart of the night sky. Open them from
the World tile of the [menu](../README.md), or on their own:

```forth
INCLUDE apps/world/world.fs
WORLD
```

![The World menu](images/world.png)

## World clock

![The world clock](images/clocks.png)

`CLOCKS` shows the time in up to 16 cities, and a map with the night side
shaded and each city on it, yellow by day and grey by night. Up and Down
choose a city, whose time is shown big with its date and time zone; **A**
adds a city from a list of over 500 (type part of its name, or of its
country's), **D** takes the chosen one off. The list is kept in
`apps/world/clocks.txt`.

The first line, Here, is the PicoCalc's own time: set its time zone with
`TZ` at the prompt, as in `S" America/New_York" TZ`, and its clock with
`SET-TIME` (a Pico 2 W sets the clock from the Internet). If the grid
square in the Radio menu's My station (or else SatTrack) says where you
are, Here is on the map too.

## Atlas

| | |
|---|---|
| ![The atlas](images/atlas.png) | ![A country's facts](images/facts.png) |

`ATLAS` shows a map of the 252 countries and territories with their
capitals, and under it the chosen one's name, the time there, and its
first facts. The arrows go to the next country in that direction; **+** and
**-** (or **Z** and **X**) zoom in and out, to 8 times; Enter shows all of
its facts: capital, where it is, population, area, languages, government,
independence, currency, GDP a head, life expectancy, highest point,
national symbols and Internet code. **F** finds a country by part of its
name, and **L** lists them all (a letter jumps to it). It starts at the
country nearest My station's grid square (or SatTrack's location), if
there is one.

## Earthquakes

![Earthquakes (made-up ones)](images/quakes.png)

On a Pico 2 W, `QUAKES` fetches the US Geological Survey's feed of
earthquakes and shows them on a map, each a ring as many pixels across as
its magnitude, red when shallow (under 70 km deep), orange to 300 km and
yellow deeper; Tab shows the list, newest or strongest first (**O**), and
Enter one quake's details, with a map of the land around it. **F** chooses the feed: magnitude 2.5 and over
today, 4.5 and over this week, the significant ones this month, or 2.5 and
over this week. The last one fetched is kept in `apps/world/quakes.json`.

## Almanac

![The almanac for My station](images/almanac.png)

`ALMANAC` gives, for a place and a day, sunrise and sunset (the top of the
Sun on the horizon, with refraction), noon and the length of the day;
civil, nautical and astronomical twilight; moonrise and moonset, the
Moon's phase and the next new and full moons; and a picture of the day
from midnight to midnight, with the Sun's height in yellow and the Moon's
in white. Left and Right go a day, PgUp and PgDn a month, **T** back to
today. **P** chooses a place: a city (in its own time zone), a locator
such as `FN31`, or a latitude and longitude; to start with it is the grid
square in the Radio menu's My station, in the PicoCalc's time zone. The
times are good to a minute or two.

## Star chart

![The night sky](images/stars.png)

`STARS` draws the whole sky as if held overhead: the zenith in the middle,
the horizon round the edge, north at the top and east on the left. The
stars down to magnitude 5 are coloured by their temperature (**M** shows
fewer), **L** draws the shapes of some constellations and names the
brightest stars, and the planets, the Moon and the Sun are named; the sky
is blue by day. Left and Right move an hour, Up and Down a day, **N** goes
back to now and **P** chooses a place; Tab lists how high and in which
direction each of the planets is. The stars are from the Yale Bright Star
Catalogue, and the planets are worked out by Paul Schlyter's method, good
to about a tenth of a degree.

## Where the data comes from

- The facts: the CIA World Factbook, which is in the public domain, from
  [factbook.json](https://github.com/factbook/factbook.json). The CIA
  stopped publishing the Factbook in February 2026; this is its last
  edition, and most of its figures are estimates for 2024 and 2025.
- The coastline and borders: [Natural Earth](https://www.naturalearthdata.com)'s
  1:110m data, in the public domain.
- The time zones: the tz database (version 2026f), in the public domain:
  the rules in force for the year from December 2026. A country that
  changes its rules later will be wrong after the change. Cuba, whose
  daylight time in this version lasts from March 2026 to November 2027, is
  shown on daylight time all year.
- The cities: the tz database's zones, the capitals, and some big cities
  more.
- The stars: the Yale Bright Star Catalogue, 5th revised edition
  (Hoffleit and Warren, 1991), in the JSON form of
  [brettonw/YaleBrightStarCatalog](https://github.com/brettonw/YaleBrightStarCatalog):
  the stars to magnitude 5.0, with their colours. `tools/star-data.py`
  makes `stars.dat` from it, with the constellations' figures and names.
- The earthquakes: the USGS's GeoJSON feeds, fetched when you ask.

`tools/world-data.py` makes the data files (`atlas.dat` and its index
`atlas.idx`, `cities.dat`, `coast.dat` and `borders.dat`) from those
sources; its first lines say how.
