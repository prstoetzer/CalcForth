\ tools.fs -- a menu of the math, engineering and radio tools. Each tool is
\ loaded from the SD card when chosen and forgotten when it ends, so they
\ all fit in a Pico's memory.
\   INCLUDE apps/tools/tools.fs   then   TOOLS
\ Each tool can also be loaded on its own: INCLUDE apps/tools/ohm.fs  OHM

\ The libraries most tools use are loaded with the menu, so that going from
\ one tool to another is quick. apps/lib/require.fs comes first: with it, a
\ library that a tool loads itself (the Unicode data, for the ASCII,
\ Unicode and programmer's tools) is loaded again the next time it is needed.
REQUIRE apps/lib/require.fs
REQUIRE apps/lib/form.fs
REQUIRE apps/lib/rpn.fs
REQUIRE apps/lib/radio.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/launch.fs
DECIMAL

\ The menu: a file name (none for a heading), a title and a description
CREATE TOOL-MENU
  ," " ," Math" ," "
  ," calc" ," Calculator" ," scientific, RPN, with a stack"
  ," prog" ," Programmer's calc" ," bases, bits, 8 to 64-bit words"
  ," graph" ," Graphs" ," plot a formula; roots, areas"
  ," ascii" ," ASCII table" ," codes, names, Latin-1"
  ," unicode" ," Unicode" ," code points, UTF-8, names"
  ," " ," Electronics" ," "
  ," ohm" ," Ohm's law" ," volts, amps, ohms, watts"
  ," resistor" ," Resistors" ," E-series, colours, dividers"
  ," lc" ," Reactance" ," LC resonance, RC and L/R"
  ," coil" ," Coils" ," toroids and air-core coils"
  ," " ," Radio" ," "
  ," antenna" ," Antennas" ," dipoles, verticals, loops"
  ," swr" ," SWR and coax" ," mismatch and feed-line loss"
  ," lmatch" ," L networks" ," matching a load"
  ," power" ," Power and dB" ," dBm, volts, S units, noise"
  ," path" ," Radio paths" ," path loss, link budget, horizon"
  ," muf" ," Propagation" ," MUF by the hour (MINIMUF)"
  ," grid" ," Locators" ," distance, bearing, sunrise"
  ," cw" ," Morse code" ," Koch trainer, callsigns, keyer"
  0 C, 0 C, 0 C,

: TOOLS ( -- )  TOOL-MENU S" apps/tools/" S" Tools" LAUNCHER ;
