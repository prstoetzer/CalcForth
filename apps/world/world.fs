\ world.fs -- a menu of the World programs: clocks for cities around the
\ world, and an atlas of the countries. Each is loaded from the SD card
\ when chosen and forgotten when it ends.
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
  0 C, 0 C, 0 C,

: WORLD ( -- )  WORLD-MENU S" apps/world/" S" World" LAUNCHER ;
