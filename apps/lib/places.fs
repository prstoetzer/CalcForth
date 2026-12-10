\ places.fs -- a place typed in: a Maidenhead locator, a latitude and
\ longitude, or the name of a city in apps/world/cities.dat (then chosen
\ from a list if more than one has it), with the city's time zone.
\ CalcForth apps library.   REQUIRE apps/lib/places.fs
\
\   S" reykjavik" PLACE? IF PLACE-NAME COUNT TYPE F. F. THEN
\
\ PLACE-NAME holds the place's name (the text typed, or the city), and
\ PLACE-TZ its POSIX time-zone rule when it is a city (else it is empty).

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/maidenhead.fs
DECIMAL

CREATE PLACE-NAME 34 ALLOT   0 PLACE-NAME C!
CREATE PLACE-TZ 50 ALLOT   0 PLACE-TZ C!
0 VALUE #FOUND   0 VALUE FOUND
CREATE CITY-LINE 130 ALLOT
: |FIELD ( c-addr u n -- c-addr' u' )   \ the nth part (from 0) of a line with | between
  0 ?DO  BEGIN DUP IF OVER C@ [CHAR] | <> ELSE FALSE THEN WHILE 1 /STRING REPEAT  DUP IF 1 /STRING THEN  LOOP
  2DUP BEGIN DUP IF OVER C@ [CHAR] | <> ELSE FALSE THEN WHILE 1 /STRING REPEAT NIP - ;
: HAS? ( c-addr u c-addr2 u2 -- flag )   \ is the second in the first, in either case?
  {: a u b v :}
  u v - 1+ 0 MAX 0 ?DO a I + u I - b v PREFIX? IF TRUE UNLOOP EXIT THEN LOOP FALSE ;
: FIND-CITIES ( c-addr u -- )   \ up to 40 lines of cities.dat naming it, into FOUND
  {: a u :}  0 TO #FOUND
  S" apps/world/cities.dat" R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN #FOUND 40 < IF CITY-LINE 128 f READ-LINE 0= AND ELSE 0 FALSE THEN WHILE
    CITY-LINE SWAP  2DUP 0 |FIELD a u HAS?
    IF #FOUND 100 * FOUND + 100 PLACE-MAX  #FOUND 1+ TO #FOUND ELSE 2DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP ;
: FOUND$ ( i -- c-addr u )  100 * FOUND + COUNT ;
: FOUND-ROW ( ix row -- )
  {: ix row :}  $CLEAR S"  " $+ ix FOUND$ 0 |FIELD $+ S" , " $+ ix FOUND$ 1 |FIELD $+  0 row 53 $AT-FIELD ;
: COMMAS>SPACES ( c-addr u -- )  BOUNDS ?DO I C@ [CHAR] , = IF BL I C! THEN LOOP ;
: NUMBER-TOKEN ( c-addr u -- c-addr' u' flag ) ( F: -- r | )   \ the next word, as a number
  NEXT-TOKEN DUP 0= IF 2DROP FALSE EXIT THEN >FLOAT ;
: TWO-NUMBERS ( c-addr u -- flag ) ( F: -- a b | )   \ two numbers, and nothing else
  2DUP COMMAS>SPACES
  NUMBER-TOKEN 0= IF 2DROP FALSE EXIT THEN
  NUMBER-TOKEN 0= IF 2DROP FDROP FALSE EXIT THEN
  TRIM NIP 0= IF TRUE ELSE FDROP FDROP FALSE THEN ;
: PLACE? ( c-addr u -- flag ) ( F: -- lat lon | )
  0 PLACE-TZ C!  TRIM DUP 0= IF 2DROP FALSE EXIT THEN
  2DUP PLACE-NAME 34 PLACE-MAX
  2DUP GRID>LATLON IF 2DROP TRUE EXIT THEN
  2DUP CITY-LINE 128 PLACE-MAX  CITY-LINE COUNT TWO-NUMBERS IF
    FOVER FABS 90E0 F> FDUP FABS 180E0 F> OR IF FDROP FDROP 2DROP FALSE EXIT THEN 2DROP TRUE EXIT THEN
  4000 ALLOCATE IF DROP 2DROP FALSE EXIT THEN TO FOUND
  FIND-CITIES
  #FOUND 0= IF FOUND FREE DROP S" No such locator, place or city -- any key" NOTE-BAR GETKEY DROP FALSE EXIT THEN
  #FOUND 1 = IF 0 ELSE
    BLACK FILL-SCREEN  S" Which one?" TITLE-BAR  S" Up/Down choose, Enter takes it, Esc not" KEY-BAR
    0 TO LIST-TOP  1 TO LIST-H  2 TO LIST-ROW  21 TO LIST-ROWS
    #FOUND 0 ['] FOUND-ROW LIST-PICK  1 TO LIST-ROW 23 TO LIST-ROWS
    K-ENTER <> IF DROP FOUND FREE DROP FALSE EXIT THEN
  THEN
  FOUND$ 2DUP 0 |FIELD PLACE-NAME 34 PLACE-MAX  2DUP 4 |FIELD PLACE-TZ 50 PLACE-MAX
  2DUP 2 |FIELD >FLOAT 0= IF 0E0 THEN  3 |FIELD >FLOAT 0= IF 0E0 THEN
  FOUND FREE DROP TRUE ;
