\ tools.fs -- a menu of the Forth tutor and the math and electronics
\ tools. Each is loaded from the SD card when chosen and forgotten when it
\ ends, so they all fit in a Pico's memory. (The radio tools are in
\ apps/radio.)
\   INCLUDE apps/tools/tools.fs   then   TOOLS
\ Each tool can also be loaded on its own: INCLUDE apps/tools/ohm.fs  OHM

\ The libraries most tools use are loaded with the menu, so that going from
\ one tool to another is quick. apps/lib/require.fs comes first: with it, a
\ library that a tool loads itself (the Unicode data, for the ASCII,
\ Unicode and programmer's tools) is loaded again the next time it is needed.
REQUIRE apps/lib/require.fs
REQUIRE apps/lib/form.fs
REQUIRE apps/lib/rpn.fs
REQUIRE apps/lib/launch.fs
DECIMAL

\ The menu: a file name (none for a heading), a title and a description
CREATE TOOL-MENU
  ," " ," Learning" ," "
  ," tutor" ," Forth tutor" ," Forth step by step, with tasks"
  ," " ," Math" ," "
  ," calc" ," Calculator" ," scientific, RPN, with a stack"
  ," prog" ," Programmer's calc" ," bases, bits, 8 to 64-bit words"
  ," graph" ," Graphs" ," plot a formula; roots, areas"
  ," solve" ," Equations" ," roots, f(x) = 0, linear sets"
  ," stats" ," Statistics" ," averages, spread, fitting lines"
  ," units" ," Units" ," lengths, weights, temperatures"
  ," dates" ," Dates" ," days between, weekdays, weeks"
  ," " ," Characters" ," "
  ," ascii" ," ASCII table" ," codes, names, Latin-1"
  ," unicode" ," Unicode" ," code points, UTF-8, names"
  ," " ," Electronics" ," "
  ," ohm" ," Ohm's law" ," volts, amps, ohms, watts"
  ," resistor" ," Resistors" ," E-series, colours, dividers"
  ," smd" ," SMD codes" ," resistor and capacitor markings"
  ," lc" ," Reactance" ," LC resonance, RC and L/R"
  ," coil" ," Coils" ," toroids and air-core coils"
  ," filter" ," Filters" ," LC low, high and band-pass"
  ," ne555" ," 555 timer" ," astable and monostable"
  ," smith" ," Smith chart" ," impedances, matching on a chart"
  ," scope" ," Scope" ," wave, spectrum and CW from GP28"
  0 C, 0 C, 0 C,

: TOOLS ( -- )  TOOL-MENU S" apps/tools/" S" Tools" LAUNCHER ;
