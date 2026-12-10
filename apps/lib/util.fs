\ util.fs -- shared helpers for the CalcForth apps: constants, angles,
\ number formatting and a small string builder.
\ CalcForth apps library.   REQUIRE apps/lib/util.fs
\
\ The library files load each other with paths that start at apps/, so run
\ them from the directory that holds the apps folder (/forth on the SD card).

DECIMAL

\ ---------------------------------------------------------------- constants

PI 2E0 F*   FCONSTANT TWOPI
PI 180E0 F/ FCONSTANT DEG2RAD     \ multiply degrees by this for radians

\ Declare float values, all zero, up to the end of the line:
\   FVALUES A B C
: FVALUES ( "name ..." -- )          \ up to the end of the line or a \ comment
  BEGIN  >IN @  PARSE-NAME
    2DUP S" \" COMPARE 0= IF  2DROP DROP  SOURCE NIP >IN !  EXIT  THEN
    NIP  WHILE  >IN !  0E0 FVALUE  REPEAT  DROP ;

\ ---------------------------------------------------------------- angles

: FWRAP ( F: x m -- x' )          \ x modulo m, in the range [0, m)
  FTUCK FMOD FDUP F0< IF F+ ELSE FNIP THEN ;
: WRAP360 ( F: deg -- deg' )  360E0 FWRAP ;           \ 0 <= deg' < 360
: WRAP180 ( F: deg -- deg' )                          \ -180 <= deg' < 180
  180E0 F+ 360E0 FWRAP 180E0 F- ;

\ ---------------------------------------------------------------- numbers to text
\ The results live in the pictured-numeric-output area: use or copy them
\ before the next number is formatted.

: F>$ ( places -- c-addr u ) ( F: r -- )   \ r rounded to places decimals
  >R  R@ 0 ?DO 10E0 F* LOOP  FROUND F>D
  TUCK DABS <#  R@ 0 ?DO # LOOP  R> IF [CHAR] . HOLD THEN  #S  ROT SIGN  #> ;

: N>$ ( n -- c-addr u )  DUP ABS 0 <# #S ROT SIGN #> ;   \ signed integer
: N>$0 ( u width -- c-addr u )                           \ zero-padded
  >R 0 <# R> 0 ?DO # LOOP  BEGIN 2DUP OR WHILE # REPEAT #> ;

\ ---------------------------------------------------------------- string builder
\ $CLEAR starts a string, $+ and $C+ add to it, $@ gives it back:
\   $CLEAR S" El " $+ SAT-EL 1 F>$ $+ $@ TYPE
\ Words that return text (JD>$, DURATION$, LATLON>GRID ...) build it
\ between <$ and $>, one level up, so they can be used while another
\ string is being built. Their text lasts until the next word of that kind
\ runs. $CLEAR always goes back to the bottom level.

160 CONSTANT /$                       \ the longest string
CREATE $BUFS  /$ CELL+ 4 * ALLOT      \ four levels: a length, then the text
VARIABLE $LEVEL   0 $LEVEL !
: $CUR ( -- addr )  $LEVEL @ /$ CELL+ * $BUFS + ;
: $CLEAR ( -- )  0 $LEVEL !  0 $CUR ! ;
: $@ ( -- c-addr u )  $CUR DUP CELL+ SWAP @ ;
: $+ ( c-addr u -- )
  /$ $CUR @ - MIN 0 MAX  >R  $@ + R@ MOVE  R> $CUR +! ;
: $C+ ( char -- )  $CUR @ /$ < IF $@ + C!  1 $CUR +! ELSE DROP THEN ;
: <$ ( -- )  $LEVEL @ 1+ 3 MIN $LEVEL !  0 $CUR ! ;   \ start a string a level up
: $> ( -- c-addr u )  $@  $LEVEL @ 1- 0 MAX $LEVEL ! ;  \ ... and finish it
: $SPACES ( n -- )  0 MAX 0 ?DO BL $C+ LOOP ;
: $PAD ( width -- )  $CUR @ - $SPACES ;                 \ pad to a width
: $RIGHT ( c-addr u width -- )  OVER - $SPACES $+ ;     \ add right-aligned

\ Copy a string into a counted-string buffer of size bytes, cutting it short
: PLACE-MAX ( c-addr u dest size -- )  1- ROT MIN SWAP PLACE ;

\ Characters and simple parsing
: DIGIT? ( char -- n true | false )
  [CHAR] 0 - DUP 10 U< IF TRUE ELSE DROP FALSE THEN ;
: >UPPER ( char -- char' )
  DUP [CHAR] a [CHAR] z 1+ WITHIN IF 32 - THEN ;
: TRIM ( c-addr u -- c-addr' u' )   \ without spaces, tabs or line ends at either end
  BEGIN DUP IF OVER C@ BL 1+ U< ELSE FALSE THEN WHILE 1 /STRING REPEAT
  BEGIN DUP IF 2DUP + 1- C@ BL 1+ U< ELSE FALSE THEN WHILE 1- REPEAT ;
\ Does the first string start with the second, in either case?
: PREFIX? ( c-addr u c-addr2 u2 -- flag )
  {: a u b v :}  v u > IF FALSE EXIT THEN
  v 0 ?DO a I + C@ >UPPER b I + C@ >UPPER <> IF FALSE UNLOOP EXIT THEN LOOP TRUE ;
\ The next word of a string (up to a space), and what is left after it
: NEXT-TOKEN ( c-addr u -- rest-addr rest-u tok-addr tok-u )
  BEGIN DUP IF OVER C@ BL = ELSE FALSE THEN WHILE 1 /STRING REPEAT
  2DUP BEGIN DUP IF OVER C@ BL <> ELSE FALSE THEN WHILE 1 /STRING REPEAT
  2SWAP 2 PICK - ;

[UNDEFINED] FCEIL [IF]
: FCEIL ( F: r -- r' )  FNEGATE FLOOR FNEGATE ;   \ the next whole number up
[THEN]

\ ---------------------------------------------------------------- settings files

\ Load a file of settings if it is there; an error stops only that file
: ?INCLUDE ( c-addr u -- ior )
  2DUP FILE-EXISTS? 0= IF 2DROP 0 EXIT THEN
  ['] INCLUDED CATCH DUP IF NIP NIP ['] [ EXECUTE THEN ;
: $WRITE ( fileid -- )  $@ ROT WRITE-LINE DROP ;   \ the string being built, as a line
