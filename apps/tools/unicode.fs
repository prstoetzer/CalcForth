\ unicode.fs -- a Unicode character map: browse the code points by block,
\ find characters by name, and see each one's name, block, UTF-8 and UTF-16
\ forms and escapes. The PicoCalc's fonts draw Latin-1 and 32 graphics
\ characters; the rest are shown by name.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/unicode.fs  then  UNICODE

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/ucd.fs
DECIMAL

$10FFFF CONSTANT MAX-CP
0 VALUE CUR          \ the code point chosen
0 VALUE PAGE-CP     \ the first code point on the screen: a multiple of 16
-1 VALUE B-FIRST  -1 VALUE B-LAST    \ the block of CP, when known
CREATE B-NAME 64 ALLOT   0 B-NAME C!
CREATE QUERY$ 40 ALLOT   0 QUERY$ C!   CREATE GO$ 40 ALLOT

3 CONSTANT GRID-ROW   \ the first row of the grid
9 CONSTANT GRID-COL
: CP-AT ( cp -- col row )  PAGE-CP - 16 /MOD SWAP 2* GRID-COL + SWAP GRID-ROW + ;
CREATE ONE 1 ALLOT
: SHOW-CP ( cp -- )   \ one cell of the grid
  DUP CUR = IF CYAN ELSE BLACK THEN TEXT-BG !
  DUP GLYPH ?DUP IF ONE C! DUP CUR = IF BLACK ELSE WHITE THEN
  ELSE 183 ONE C! DUP CUR = IF BLACK ELSE GRAY THEN THEN COLOR
  CP-AT ONE 1 AT-TEXT  BLACK TEXT-BG ! ;
: SHOW-GRID ( -- )
  YELLOW COLOR  16 0 DO I 2* GRID-COL + GRID-ROW 1- I 1 HEX$ AT-TEXT LOOP
  8 0 DO
    LIGHT-GRAY COLOR  0 GRID-ROW I + PAGE-CP I 16 * + CP$ 8 AT-FIELD
    16 0 DO PAGE-CP J 16 * + I + DUP MAX-CP > IF DROP ELSE SHOW-CP THEN LOOP
  LOOP ;

: FIND-BLOCK ( -- )   \ the block CUR is in
  CUR B-FIRST B-LAST 1+ WITHIN IF EXIT THEN
  CUR UBLOCK IF B-NAME 64 PLACE-MAX TO B-LAST TO B-FIRST
  ELSE CUR TO B-FIRST CUR TO B-LAST S" No block" B-NAME 64 PLACE-MAX THEN ;
: SHOW-BLOCK ( -- )
  YELLOW COLOR $CLEAR B-NAME COUNT $+
  B-FIRST B-LAST <> IF S"   " $+ B-FIRST CP$ $+ S" .." $+ B-LAST CP$ $+ THEN
  0 1 $@ 53 AT-FIELD ;

\ The name, over two lines if it is long
: SHOW-NAME ( c-addr u -- )
  DUP 0= IF 2DROP
    B-NAME COUNT S" Private Use" SEARCH NIP NIP IF S" (private use)" ELSE
    B-NAME COUNT S" Surrogates" SEARCH NIP NIP IF S" (a surrogate: half of a UTF-16 pair)" ELSE
    S" (no name kept here, or not assigned)" THEN THEN
    GRAY COLOR 0 13 2SWAP 53 AT-FIELD  0 14 S" " 53 AT-FIELD EXIT THEN
  WHITE COLOR
  DUP 53 > 0= IF 0 13 2SWAP 53 AT-FIELD 0 14 S" " 53 AT-FIELD EXIT THEN
  {: a u :}  53 BEGIN 1- DUP 0= a 2 PICK + C@ BL = OR UNTIL     \ the last space that fits
  DUP 0= IF DROP 53 0 ELSE 1 THEN {: n gap :}
  0 13 a n 53 AT-FIELD  0 14 a n + gap + u n - gap - 53 AT-FIELD ;
: BYTES$ ( c-addr u -- )   \ add bytes to the string, in hex
  0 ?DO DUP I + C@ 2 HEX$ $+ BL $C+ LOOP DROP ;
: SHOW-DETAILS ( -- )
  FIND-BLOCK SHOW-BLOCK
  YELLOW COLOR $CLEAR CUR CP$ $+ S"   in " $+ B-NAME COUNT $+  0 12 $@ 53 AT-FIELD
  CUR NAME$ SHOW-NAME
  WHITE COLOR
  $CLEAR S" Decimal " $+ CUR N>$ $+ 22 $PAD S" UTF-8   " $+ CUR UTF8 BYTES$  0 16 $@ 53 AT-FIELD
  $CLEAR S" UTF-16  " $+ CUR UTF16 1 = IF 4 HEX$ $+ ELSE SWAP 4 HEX$ $+ BL $C+ 4 HEX$ $+ THEN
  22 $PAD S" HTML    &#x" $+ CUR 1 HEX$ $+ [CHAR] ; $C+  0 17 $@ 53 AT-FIELD
  $CLEAR S" Escape  " $+ CUR $10000 < IF S" \u" $+ CUR 4 HEX$ ELSE S" \U" $+ CUR 8 HEX$ THEN $+
  22 $PAD S" Forth   $" $+ CUR 1 HEX$ $+  0 18 $@ 53 AT-FIELD
  $CLEAR CUR GLYPH ?DUP IF S" The fonts draw it: " $+ DUP ONE C! ONE 1 $+
    DUP 127 > IF S"   (character " $+ N>$ $+ [CHAR] ) $C+ ELSE DROP THEN
  ELSE S" Not in the PicoCalc's fonts" $+ THEN
  LIGHT-GRAY COLOR 0 20 $@ 53 AT-FIELD ;

: UNI-SCREEN ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !  S" Unicode" TITLE-BAR
  UCD-OPEN 0= IF RED COLOR 0 22 S" apps/lib/ucd.dat is missing: no names or blocks" AT-TEXT THEN
  SHOW-GRID SHOW-DETAILS
  S" Arrows PgUp PgDn  [ ] blocks  G go  F find  N next  ?" KEY-BAR ;
: GO ( cp -- )   \ choose a code point, moving the page if it is off the screen
  0 MAX MAX-CP MIN  CUR SWAP TO CUR
  CUR PAGE-CP DUP 128 + WITHIN IF SHOW-CP CUR SHOW-CP SHOW-DETAILS EXIT THEN
  DROP
  CUR PAGE-CP < IF CUR -16 AND ELSE CUR -16 AND 112 - 0 MAX THEN TO PAGE-CP
  23 23 CLEAR-ROWS  GRID-ROW DUP 7 + CLEAR-ROWS  SHOW-GRID SHOW-DETAILS ;
: JUMP ( cp -- )   \ choose a code point and put it at the top of the screen
  0 MAX MAX-CP MIN DUP TO CUR -16 AND TO PAGE-CP
  23 23 CLEAR-ROWS  GRID-ROW DUP 7 + CLEAR-ROWS  SHOW-GRID SHOW-DETAILS ;
: NOTE ( c-addr u -- )  YELLOW COLOR 0 23 2SWAP 53 AT-FIELD ;

\ G: a code point in hex (2603, U+2603, $2603), #decimal, 'c for a
\ character, or part of a block's name
: HEX? ( c-addr u -- u true | false )
  BASE @ >R HEX 0 0 2SWAP >NUMBER R> BASE !  NIP IF 2DROP FALSE ELSE D>S TRUE THEN ;
: BLOCK-NAMED ( c-addr u -- cp true | false )   \ the first block whose name has this in it
  GO$ 40 PLACE-MAX  GO$ COUNT BOUNDS ?DO I C@ >UPPER I C! LOOP
  P-BLOCKS R-AT
  #UBLOCKS 0 ?DO
    (BLOCK) 2DUP BOUNDS ?DO I C@ >UPPER I C! LOOP
    GO$ COUNT SEARCH NIP NIP IF DROP TRUE UNLOOP EXIT THEN 2DROP
  LOOP FALSE ;
: ASK ( c-addr u -- c-addr' u' flag )   \ a line typed at the bottom
  YELLOW COLOR 0 22 2SWAP 53 AT-FIELD  WHITE COLOR DARK-GRAY TEXT-BG !
  0 0 0 23 53 EDIT-LINE  BLACK TEXT-BG !  22 23 CLEAR-ROWS ;
: GO-TO ( -- )
  S" Go to: hex, U+hex, #decimal, 'c, or a block's name" ASK 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP EXIT THEN
  OVER C@ [CHAR] ' = OVER 1 > AND IF DROP 1+ 1 UTF8@ DROP JUMP EXIT THEN
  OVER C@ [CHAR] # = IF 1 /STRING 0 0 2SWAP >NUMBER NIP IF 2DROP S" Not a number" NOTE EXIT THEN
    D>S JUMP EXIT THEN
  OVER C@ [CHAR] $ = IF 1 /STRING THEN
  OVER 2 S" U+" COMPARE 0= OVER 2 > AND IF 2 /STRING THEN
  OVER 2 S" u+" COMPARE 0= OVER 2 > AND IF 2 /STRING THEN
  2DUP HEX? IF NIP NIP JUMP EXIT THEN
  UCD-OPEN 0= IF 2DROP S" No block names: apps/lib/ucd.dat is missing" NOTE EXIT THEN
  BLOCK-NAMED IF JUMP ELSE S" No block has that in its name" NOTE THEN ;
: SEARCH-FROM ( from -- )
  S" Looking..." NOTE
  QUERY$ COUNT ROT FIND-NAME DUP 0< IF DROP S" Nothing more with that in its name" NOTE EXIT THEN
  23 23 CLEAR-ROWS JUMP ;
: FIND-CHARS ( -- )
  S" Find characters whose names have these words in:" ASK 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP EXIT THEN  QUERY$ 40 PLACE-MAX
  UCD-OPEN 0= IF S" No names: apps/lib/ucd.dat is missing" NOTE EXIT THEN
  0 SEARCH-FROM ;
: FIND-NEXT ( -- )
  QUERY$ C@ 0= IF FIND-CHARS EXIT THEN  CUR 1+ SEARCH-FROM ;
: BLOCK-START ( i -- cp )  0 MAX #UBLOCKS 1- MIN BLOCK-N 2DROP DROP ;
: NEXT-BLOCK ( dir -- )   \ to the start of this block or the one before (-1), or the next (1)
  UCD-OPEN 0= IF DROP EXIT THEN
  CUR BLOCK# DUP BLOCK-START                 ( dir i first )
  ROT 0< IF CUR < 0= IF 1- THEN ELSE CUR > 0= IF 1+ THEN THEN
  BLOCK-START JUMP ;

: UNI-HELP ( -- )
  S" Unicode" TEXT-PAGE
  S" Arrows move; PgUp and PgDn move 128; [ and ] go to" PAGE-LINE
  S" the start of the block before or after." PAGE-LINE
  S" G goes to a code point (2603 or U+2603 in hex," PAGE-LINE
  S" #9731 in decimal, 'A for a character) or to the" PAGE-LINE
  S" first block with those letters in its name (box)." PAGE-LINE
  S" F finds characters by name: each word typed must" PAGE-LINE
  S" be part of a word of the name (arrow up). N finds" PAGE-LINE
  S" the next one." PAGE-LINE  S" " PAGE-LINE
  S" The PicoCalc's fonts draw Latin-1 and the lines," PAGE-LINE
  S" blocks, arrows and suits that the font puts at 128" PAGE-LINE
  S" to 159; the rest show as a dot." PAGE-LINE  S" " PAGE-LINE
  S" Names and blocks are from the Unicode Character" PAGE-LINE
  S" Database (Unicode, Inc.), for the Basic Multilingual" PAGE-LINE
  S" Plane and the symbol and emoji blocks above it." PAGE-LINE
  WAIT-PAGE ;

: UNICODE ( -- )
  APP-SCREEN  UNI-SCREEN
  BEGIN
    GETKEY DUP >UPPER CASE
      K-UP OF DROP CUR 16 - GO ENDOF
      K-DOWN OF DROP CUR 16 + GO ENDOF
      K-LEFT OF DROP CUR 1- GO ENDOF
      K-RIGHT OF DROP CUR 1+ GO ENDOF
      K-PRIOR OF DROP CUR 128 - JUMP ENDOF
      K-NEXT OF DROP CUR 128 + JUMP ENDOF
      [CHAR] [ OF DROP -1 NEXT-BLOCK ENDOF
      [CHAR] ] OF DROP 1 NEXT-BLOCK ENDOF
      [CHAR] G OF DROP GO-TO ENDOF
      [CHAR] F OF DROP FIND-CHARS ENDOF
      [CHAR] N OF DROP FIND-NEXT ENDOF
      [CHAR] ? OF DROP UNI-HELP UNI-SCREEN ENDOF
      K-F1 OF DROP UNI-HELP UNI-SCREEN ENDOF
      K-ESC OF DROP END-APP-SCREEN EXIT ENDOF
      NIP
    ENDCASE
  AGAIN ;
