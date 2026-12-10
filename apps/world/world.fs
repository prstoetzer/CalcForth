\ world.fs -- a menu of the World programs: clocks for cities around the
\ world, an atlas of the countries, the Sun and Moon, the night sky and
\ earthquakes. Each is loaded from the SD card when chosen and forgotten
\ when it ends.
\   INCLUDE apps/world/world.fs   then   WORLD
\ Each can also be loaded on its own: INCLUDE apps/world/atlas.fs  ATLAS

REQUIRE apps/lib/require.fs
REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/worldmap.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/launch.fs
DECIMAL

CREATE WORLD-MENU
  ," " ," Around the world" ," "
  ," clocks" ," World clock" ," times, day and night on a map"
  ," atlas" ," Atlas" ," countries, capitals and facts"
  ," quakes" ," Earthquakes" ," the latest, on a map (Pico 2 W)"
  ," " ," Sky" ," "
  ," almanac" ," Almanac" ," sunrise, twilight, Moon phases"
  ," stars" ," Star chart" ," the sky tonight, and the planets"
  0 C, 0 C, 0 C,

: WORLD ( -- )  WORLD-MENU S" apps/world/" S" World" LAUNCHER ;
