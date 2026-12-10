# World

A world clock, and an atlas of the countries and territories with their
capitals and facts about each. Open them from the World tile of the
[menu](../README.md), or on their own:

```forth
INCLUDE apps/world/world.fs
WORLD
```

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
`SET-TIME` (a Pico 2 W sets the clock from the Internet). If SatTrack knows
where you are, Here is on the map too.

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
country nearest SatTrack's location, if there is one.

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

`tools/world-data.py` makes the data files (`atlas.dat` and its index
`atlas.idx`, `cities.dat`, `coast.dat` and `borders.dat`) from those
sources; its first lines say how.
