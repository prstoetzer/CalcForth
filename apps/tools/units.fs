\ units.fs -- convert between units: type a value in any unit of a kind
\ (length, area, volume, mass, temperature, speed, pressure, energy,
\ power, force, data, angle, time, fuel economy) and see it in all the
\ others.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/units.fs  then  UNITS

REQUIRE apps/lib/rpn.fs
REQUIRE apps/lib/screen.fs
DECIMAL

\ ---------------------------------------------------------------- the units
\ Each unit is a factor (and an offset) from the kind's base unit:
\ base = value x factor + offset; an inverse unit has base = factor / value

16 CONSTANT #KINDS-MAX   140 CONSTANT #UNITS-MAX   24 CONSTANT /UNAME
CREATE KIND-NAMES #KINDS-MAX 16 * ALLOT   CREATE KIND-FIRST #KINDS-MAX CELLS ALLOT
CREATE KIND-VALUE #KINDS-MAX FLOATS ALLOT   CREATE KIND-SEL #KINDS-MAX CELLS ALLOT
CREATE UNAMES #UNITS-MAX /UNAME * ALLOT
CREATE UFACT #UNITS-MAX FLOATS ALLOT   CREATE UOFF #UNITS-MAX FLOATS ALLOT
CREATE UINV #UNITS-MAX ALLOT
0 VALUE #KINDS   0 VALUE #UNITS

: KIND" ( "name<quote>" -- )
  [CHAR] " PARSE #KINDS 16 * KIND-NAMES + 16 PLACE-MAX
  #UNITS #KINDS CELLS KIND-FIRST + !  0 #KINDS CELLS KIND-SEL + !  #KINDS 1+ TO #KINDS ;
: +UNIT ( c-addr u inverse -- ) ( F: factor offset -- )
  #UNITS UINV + C!  #UNITS /UNAME * UNAMES + /UNAME PLACE-MAX
  #UNITS FLOATS UOFF + F!  #UNITS FLOATS UFACT + F!  #UNITS 1+ TO #UNITS ;
: UNIT" ( "name<quote>" -- ) ( F: factor -- )  0E0 [CHAR] " PARSE 0 +UNIT ;
: SHIFTED" ( "name<quote>" -- ) ( F: factor offset -- )  [CHAR] " PARSE 0 +UNIT ;
: INVERSE" ( "name<quote>" -- ) ( F: factor -- )  0E0 [CHAR] " PARSE 1 +UNIT ;

KIND" Length"
1E0 UNIT" metres"              1E3 UNIT" kilometres"          1E-2 UNIT" centimetres"
1E-3 UNIT" millimetres"        1E-6 UNIT" micrometres"        0.0254E0 UNIT" inches"
0.3048E0 UNIT" feet"           0.9144E0 UNIT" yards"          1609.344E0 UNIT" miles"
1852E0 UNIT" nautical miles"   2.54E-5 UNIT" thou (mils)"     1.495978707E11 UNIT" astronomical units"
9.4607304725808E15 UNIT" light years"   3.0856775814913673E16 UNIT" parsecs"
KIND" Area"
1E0 UNIT" square metres"       1E6 UNIT" square kilometres"   1E4 UNIT" hectares"
1E-4 UNIT" square centimetres" 1E-6 UNIT" square millimetres" 6.4516E-4 UNIT" square inches"
0.09290304E0 UNIT" square feet"     0.83612736E0 UNIT" square yards"
4046.8564224E0 UNIT" acres"         2589988.110336E0 UNIT" square miles"
KIND" Volume"
1E-3 UNIT" litres"             1E-6 UNIT" millilitres"        1E0 UNIT" cubic metres"
1.6387064E-5 UNIT" cubic inches"    0.028316846592E0 UNIT" cubic feet"
3.785411784E-3 UNIT" US gallons"    9.46352946E-4 UNIT" US quarts"     4.73176473E-4 UNIT" US pints"
2.365882365E-4 UNIT" US cups"       2.95735295625E-5 UNIT" US fluid ounces"
1.478676478125E-5 UNIT" US tablespoons"  4.92892159375E-6 UNIT" US teaspoons"
4.54609E-3 UNIT" UK gallons"        5.6826125E-4 UNIT" UK pints"       2.84130625E-5 UNIT" UK fluid ounces"
KIND" Mass"
1E0 UNIT" kilograms"           1E-3 UNIT" grams"              1E-6 UNIT" milligrams"
1E3 UNIT" tonnes"              0.45359237E0 UNIT" pounds"     0.028349523125E0 UNIT" ounces"
6.35029318E0 UNIT" stone"      907.18474E0 UNIT" short tons (US)"     1016.0469088E0 UNIT" long tons (UK)"
0.0311034768E0 UNIT" troy ounces"   2E-4 UNIT" carats"        6.479891E-5 UNIT" grains"
KIND" Temperature"   #KINDS 1- CONSTANT TEMPERATURE
1E0 273.15E0 SHIFTED" Celsius"
0.5555555555555556E0 255.37222222222223E0 SHIFTED" Fahrenheit"
1E0 UNIT" kelvin"              0.5555555555555556E0 UNIT" Rankine"
KIND" Speed"
1E0 UNIT" metres per second"   0.2777777777777778E0 UNIT" kilometres per hour"
0.44704E0 UNIT" miles per hour"     0.5144444444444445E0 UNIT" knots"
0.3048E0 UNIT" feet per second"     340.29E0 UNIT" Mach (sea level)"
299792458E0 UNIT" the speed of light"
KIND" Pressure"
1E0 UNIT" pascals"             100E0 UNIT" hectopascals, mbar"   1E3 UNIT" kilopascals"
1E5 UNIT" bar"                 101325E0 UNIT" atmospheres"    6894.757293168E0 UNIT" pounds per square inch"
133.322387415E0 UNIT" mm of mercury"     3386.389E0 UNIT" inches of mercury"
249.08891E0 UNIT" inches of water"
KIND" Energy"
1E0 UNIT" joules"              1E3 UNIT" kilojoules"          4.184E0 UNIT" calories"
4184E0 UNIT" kilocalories"     3600E0 UNIT" watt hours"       3.6E6 UNIT" kilowatt hours"
1055.05585262E0 UNIT" BTU"     1.3558179483314004E0 UNIT" foot-pounds"
1.602176634E-19 UNIT" electronvolts"     1E-7 UNIT" ergs"
KIND" Power"
1E0 UNIT" watts"               1E-3 UNIT" milliwatts"         1E3 UNIT" kilowatts"
1E6 UNIT" megawatts"           745.6998715822702E0 UNIT" horsepower"
735.49875E0 UNIT" metric horsepower"     0.29307107017E0 UNIT" BTU per hour"
KIND" Force"
1E0 UNIT" newtons"             1E3 UNIT" kilonewtons"         9.80665E0 UNIT" kilograms-force"
4.4482216152605E0 UNIT" pounds-force"     1E-5 UNIT" dynes"   0.138254954376E0 UNIT" poundals"
KIND" Data"
0.125E0 UNIT" bits"            1E0 UNIT" bytes"               1E3 UNIT" kilobytes, kB"
1024E0 UNIT" kibibytes, KiB"   1E6 UNIT" megabytes, MB"       1048576E0 UNIT" mebibytes, MiB"
1E9 UNIT" gigabytes, GB"       1073741824E0 UNIT" gibibytes, GiB"
1E12 UNIT" terabytes, TB"      1099511627776E0 UNIT" tebibytes, TiB"
KIND" Angle"
0.017453292519943295E0 UNIT" degrees"   1E0 UNIT" radians"   0.015707963267948967E0 UNIT" gradians"
2.908882086657216E-4 UNIT" minutes of arc"   4.84813681109536E-6 UNIT" seconds of arc"
6.283185307179586E0 UNIT" turns"        9.817477042468103E-4 UNIT" mils (6400 a turn)"
KIND" Time"
1E0 UNIT" seconds"             1E-3 UNIT" milliseconds"       1E-6 UNIT" microseconds"
60E0 UNIT" minutes"            3600E0 UNIT" hours"            86400E0 UNIT" days"
604800E0 UNIT" weeks"          2629746E0 UNIT" months (average)"   31556952E0 UNIT" years (average)"
KIND" Fuel economy"   #KINDS 1- CONSTANT FUEL
1E0 UNIT" litres per 100 km"   235.2145833E0 INVERSE" miles per US gallon"
282.4809363E0 INVERSE" miles per UK gallon"     100E0 INVERSE" kilometres per litre"

: FIRST ( kind -- u )  CELLS KIND-FIRST + @ ;
: #IN ( kind -- n )  DUP 1+ #KINDS = IF #UNITS ELSE DUP 1+ FIRST THEN SWAP FIRST - ;
: UNAME ( u -- c-addr u )  /UNAME * UNAMES + COUNT ;
: >BASE ( u -- ) ( F: value -- base )
  DUP UINV + C@ IF FLOATS UFACT + F@ FSWAP F/ EXIT THEN
  DUP FLOATS UFACT + F@ F*  FLOATS UOFF + F@ F+ ;
: BASE> ( u -- ) ( F: base -- value )
  DUP UINV + C@ IF FLOATS UFACT + F@ FSWAP F/ EXIT THEN
  DUP FLOATS UOFF + F@ F-  FLOATS UFACT + F@ F/ ;

\ To start with: one of the first unit, 20 Celsius, 6 litres per 100 km
: START-VALUES ( -- )
  #KINDS 0 DO 1E0 I FIRST >BASE I FLOATS KIND-VALUE + F! LOOP
  20E0 TEMPERATURE FIRST >BASE TEMPERATURE FLOATS KIND-VALUE + F!
  6E0 FUEL FIRST >BASE FUEL FLOATS KIND-VALUE + F! ;
START-VALUES

\ ---------------------------------------------------------------- the screen

0 VALUE KIND
: SEL ( -- k )  KIND CELLS KIND-SEL + @ ;
: SEL! ( k -- )  KIND CELLS KIND-SEL + ! ;
: KIND-BASE ( F: -- base )  KIND FLOATS KIND-VALUE + F@ ;

\ A value: up to 9 significant digits, with a power of ten for the very
\ large and the very small (1.6e-19)
: SCI ( F: r -- )
  {: | e :}
  FDUP F0< IF [CHAR] - $C+ FABS THEN
  FDUP FLOG FLOOR F>S TO e  e NEGATE S>F FALOG F*
  FDUP 9.9999999995E0 F> IF 10E0 F/ e 1+ TO e THEN
  $CUR @ >R 7 F>$ $+ R> $TRIM0  [CHAR] e $C+ e N>$ $+ ;
: (NUM) ( F: r -- )
  FDUP FDUP F= 0= IF FDROP S" -" $+ EXIT THEN                \ not a number
  FDUP F0= IF FDROP [CHAR] 0 $C+ EXIT THEN
  FDUP FABS 1E-4 F<  FDUP FABS 1E12 F< 0= OR IF SCI EXIT THEN
  9 (PLAIN) ;

: UNIT-ROW ( k -- )   \ the kind's unit k, on screen row k+2
  {: k :}
  k SEL = HILITE
  $CLEAR BL $C+ KIND FIRST k + UNAME $+  0 k 2 + 25 $AT-FIELD
  k SEL <> IF WHITE COLOR THEN
  $CLEAR KIND-BASE KIND FIRST k + BASE> <$ (NUM) $> 27 $RIGHT BL $C+  25 k 2 + 28 $AT-FIELD
  BLACK TEXT-BG ! ;
: DRAW-UNITS ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  $CLEAR S" Units: " $+ KIND 16 * KIND-NAMES + COUNT $+ $@ TITLE-BAR
  KIND #IN 0 ?DO I UNIT-ROW LOOP
  LIGHT-GRAY COLOR
  $CLEAR KIND 1+ N>$ $+ S"  of " $+ #KINDS N>$ $+ S"  kinds: Left and Right for the others" $+
  0 23 $@ AT-TEXT
  S" Up/Down, type a value, Left/Right kind, ?, Esc" KEY-BAR ;

\ ---------------------------------------------------------------- typing a value

: FDROP-TO ( n -- )  BEGIN FDEPTH OVER > WHILE FDROP REPEAT DROP ;
0E0 FVALUE KEPT
\ A number (with an SI prefix: 4k7), or a sum for the calculator: 5 9 /
: VALUE? ( c-addr u -- flag ) ( F: -- r | )
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN
  2DUP S"  " SEARCH NIP NIP 0= IF 2DUP SI>F IF 2DROP TRUE EXIT THEN THEN
  FDEPTH >R  ['] RPN-LINE CATCH IF 2DROP R> FDROP-TO FALSE EXIT THEN
  FDEPTH R@ > IF TO KEPT R@ FDROP-TO KEPT R> DROP TRUE EXIT THEN   \ the top one
  R> DROP FALSE ;
: ENTER-VALUE ( c-addr u -- )   \ edit the chosen unit's value, starting with this text
  DARK-GRAY TEXT-BG ! WHITE COLOR  25 SEL 2 + 28 EDIT-LINE  BLACK TEXT-BG !
  IF VALUE? IF KIND FIRST SEL + >BASE KIND FLOATS KIND-VALUE + F!
    ELSE S" That is not a number" NOTE-BAR GETKEY DROP THEN
  ELSE 2DROP THEN ;
: EDIT-VALUE ( -- )   \ Enter: change the value shown
  <$ KIND-BASE KIND FIRST SEL + BASE> (NUM) $> ENTER-VALUE ;

CREATE KEY-CHAR 1 ALLOT
: NUMBER-KEY? ( key -- flag )
  DUP [CHAR] 0 - 10 U< OVER [CHAR] . = OR OVER [CHAR] - = OR SWAP [CHAR] + = OR ;
: NEW-KIND ( dir -- )  KIND + #KINDS + #KINDS MOD TO KIND ;
: MOVE-SEL ( dir -- )  SEL + KIND #IN + KIND #IN MOD SEL! ;

: UNITS-HELP ( -- )
  S" Units" TEXT-PAGE
  S" Up, Down      choose a unit" PAGE-LINE
  S" 0-9 . -       type a value in that unit" PAGE-LINE
  S" Enter         change the value shown" PAGE-LINE
  S" Left, Right   another kind of unit (Tab too)" PAGE-LINE
  S" Esc           leave" PAGE-LINE  S" " PAGE-LINE
  S" A value can have an SI prefix (4k7, 2.5M) or be a" PAGE-LINE
  S" sum for the calculator: 5 9 / or 12 0.3048 *." PAGE-LINE
  S" Each kind keeps its value while the tool runs." PAGE-LINE  S" " PAGE-LINE
  S" US and UK gallons, pints and fluid ounces differ;" PAGE-LINE
  S" a year here is 365.2425 days, a month a twelfth" PAGE-LINE
  S" of that. Mach is at sea level, 15 C." PAGE-LINE
  WAIT-PAGE ;

: UNITS ( -- )
  APP-SCREEN
  BEGIN
    DRAW-UNITS
    GETKEY CASE
      K-UP OF -1 MOVE-SEL ENDOF
      K-DOWN OF 1 MOVE-SEL ENDOF
      K-LEFT OF -1 NEW-KIND ENDOF
      K-RIGHT OF 1 NEW-KIND ENDOF
      K-TAB OF 1 NEW-KIND ENDOF
      K-ENTER OF EDIT-VALUE ENDOF
      K-F1 OF UNITS-HELP ENDOF
      [CHAR] ? OF UNITS-HELP ENDOF
      K-ESC OF END-APP-SCREEN EXIT ENDOF
      DUP NUMBER-KEY? IF DUP KEY-CHAR C! KEY-CHAR 1 ENTER-VALUE THEN
    ENDCASE
  AGAIN ;
