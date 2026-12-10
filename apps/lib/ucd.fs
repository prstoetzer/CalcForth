\ ucd.fs -- Unicode: code points in UTF-8 and UTF-16, the characters the
\ PicoCalc's fonts can draw, and character names and blocks from the
\ Unicode Character Database (apps/lib/ucd.dat, made by tools/ucd-data.py).
\ CalcForth apps library.   REQUIRE apps/lib/ucd.fs
\
\   $E9 UTF8 DUMP                 \ C3 A9
\   $E9 CP$ TYPE                  \ U+00E9
\   $2500 NAME$ TYPE              \ BOX DRAWINGS LIGHT HORIZONTAL
\   $2500 UBLOCK DROP TYPE 2DROP  \ Box Drawing
\   S" snowman" 0 FIND-NAME .     \ 9731 (U+2603)
\
\ The data file is opened when it is first needed and stays open; names
\ are kept for the Basic Multilingual Plane and the symbol, emoji and
\ mathematical blocks of the other planes.

REQUIRE apps/lib/util.fs
REQUIRE apps/lib/text.fs
DECIMAL

\ ---------------------------------------------------------------- encodings
\ UTF8, UTF8@ and the fonts' characters (GLYPH) are in text.fs

\ UTF-16: one code unit, or a surrogate pair
: UTF16 ( cp -- u 1 | hi lo 2 )
  DUP $10000 U< IF 1 EXIT THEN
  $10000 - DUP 10 RSHIFT $D800 OR SWAP $3FF AND $DC00 OR 2 ;

: HEX$ ( u digits -- c-addr u )   \ upper-case hex, at least digits long
  BASE @ >R HEX  >R 0 <# R> 0 ?DO # LOOP BEGIN 2DUP OR WHILE # REPEAT #>  R> BASE ! ;
: CP$ ( cp -- c-addr u )  <$ S" U+" $+ 4 HEX$ $+ $> ;   \ U+00E9

\ ---------------------------------------------------------------- the data file

0 VALUE UCD                     \ the open file, or 0
CREATE UCD-RAW 52 ALLOT   CREATE UCD-NUMS 12 CELLS ALLOT
: LE32 ( addr -- u )  DUP C@ OVER 1+ C@ 8 LSHIFT OR OVER 2 + C@ 16 LSHIFT OR SWAP 3 + C@ 24 LSHIFT OR ;
: UCD-OPEN ( -- flag )   \ open the file if it is not open; false if it is not there
  UCD IF TRUE EXIT THEN
  S" apps/lib/ucd.dat" R/O BIN OPEN-FILE IF DROP FALSE EXIT THEN TO UCD
  UCD-RAW 52 UCD READ-FILE NIP  UCD-RAW 4 S" CFU1" COMPARE OR IF
    UCD CLOSE-FILE DROP 0 TO UCD FALSE EXIT THEN
  12 0 DO UCD-RAW 4 + I 4 * + LE32 UCD-NUMS I CELLS + ! LOOP  TRUE ;
: UCD-CLOSE ( -- )  UCD IF UCD CLOSE-FILE DROP 0 TO UCD THEN ;
: HEAD@ ( i -- u )  CELLS UCD-NUMS + @ ;
: #WORDS ( -- n )     0 HEAD@ ;     : P-OFFSETS ( -- n )  1 HEAD@ ;
: P-WORDS ( -- n )    2 HEAD@ ;     : #UBLOCKS ( -- n )   3 HEAD@ ;
: P-BLOCKS ( -- n )   4 HEAD@ ;     : #NAMES ( -- n )     5 HEAD@ ;
: #INDEX ( -- n )     6 HEAD@ ;     : P-INDEX ( -- n )    7 HEAD@ ;
: P-RECORDS ( -- n )  8 HEAD@ ;     : #RANGES ( -- n )    9 HEAD@ ;
: P-RANGES ( -- n )   10 HEAD@ ;
: UNICODE-VERSION ( -- major minor )  11 HEAD@ 256 /MOD SWAP ;

\ Reading the file a buffer at a time
CREATE RBUF 512 ALLOT   0 VALUE RPOS   0 VALUE RLEN
: R-AT ( offset -- )  0 UCD REPOSITION-FILE THROW  0 TO RPOS 0 TO RLEN ;
: R8 ( -- c )
  RPOS RLEN = IF RBUF 512 UCD READ-FILE THROW TO RLEN 0 TO RPOS  RLEN 0= IF 0 EXIT THEN THEN
  RBUF RPOS + C@  RPOS 1+ TO RPOS ;
: R24 ( -- u )  R8 R8 8 LSHIFT OR R8 16 LSHIFT OR ;
: R32 ( -- u )  R24 R8 24 LSHIFT OR ;
0 VALUE TARGET   \ the code point being looked for

\ ---------------------------------------------------------------- blocks

CREATE BLOCK-NAME 64 ALLOT
: (BLOCK) ( -- first last c-addr u )   \ the next block in the file
  R24 R24  R8 DUP >R 0 ?DO R8 BLOCK-NAME I + C! LOOP  BLOCK-NAME R> ;
\ The block a code point is in
: UBLOCK ( cp -- first last c-addr u true | false )
  UCD-OPEN 0= IF DROP FALSE EXIT THEN
  TO TARGET  P-BLOCKS R-AT
  #UBLOCKS 0 ?DO
    (BLOCK) 2>R 2DUP TARGET -ROT 1+ WITHIN IF 2R> TRUE UNLOOP EXIT THEN 2DROP 2R> 2DROP
  LOOP FALSE ;
\ Block number i (0 to #UBLOCKS-1)
: BLOCK-N ( i -- first last c-addr u )
  UCD-OPEN 0= IF DROP 0 0 0 0 EXIT THEN
  P-BLOCKS R-AT  0 ?DO (BLOCK) 2DROP 2DROP LOOP (BLOCK) ;
\ The number of the block a code point is in, or of the first block after it
: BLOCK# ( cp -- i )
  UCD-OPEN 0= IF DROP 0 EXIT THEN
  TO TARGET  P-BLOCKS R-AT
  #UBLOCKS 0 ?DO (BLOCK) 2DROP NIP TARGET < 0= IF I UNLOOP EXIT THEN LOOP #UBLOCKS 1- ;

\ ---------------------------------------------------------------- names

CREATE NAME-BUF 130 ALLOT   0 VALUE #NAME
: N+ ( c-addr u -- )  DUP #NAME + 128 > IF 2DROP EXIT THEN NAME-BUF #NAME + SWAP DUP #NAME + TO #NAME MOVE ;
: NC+ ( char -- )  #NAME 128 < IF NAME-BUF #NAME + C! #NAME 1+ TO #NAME ELSE DROP THEN ;

CREATE WORD-BUF 64 ALLOT
: WORD-N ( n -- c-addr u )   \ word n of the names
  3 * P-OFFSETS + 0 UCD REPOSITION-FILE THROW
  WORD-BUF 3 UCD READ-FILE THROW DROP
  WORD-BUF C@ WORD-BUF 1+ C@ 8 LSHIFT OR WORD-BUF 2 + C@ 16 LSHIFT OR
  0 UCD REPOSITION-FILE THROW
  WORD-BUF 64 UCD READ-FILE THROW DROP  WORD-BUF COUNT 63 MIN ;

\ Names made from the code point
: JAMO ( i c-addr u -- )   \ part i of a Hangul syllable's name: words of a string, _ for none
  ROT 0 ?DO NEXT-TOKEN 2DROP LOOP NEXT-TOKEN 2SWAP 2DROP
  2DUP S" _" COMPARE IF N+ ELSE 2DROP THEN ;
: MADE-UP ( cp kind -- )
  CASE
    1 OF S" CJK UNIFIED IDEOGRAPH-" N+ 4 HEX$ N+ ENDOF
    2 OF S" CJK COMPATIBILITY IDEOGRAPH-" N+ 4 HEX$ N+ ENDOF
    3 OF S" HANGUL SYLLABLE " N+  $AC00 - 588 /MOD
         S" G GG N D DD R M B BB S SS _ J JJ C K T P H" JAMO  28 /MOD
         S" A AE YA YAE EO E YEO YE O WA WAE OE YO U WEO WE WI YU EU YI I" JAMO
         S" _ G GG GS N NJ NH D L LG LM LB LS LT LP LH M B BS S SS NG J C K T P H" JAMO ENDOF
    4 OF S" TANGUT IDEOGRAPH-" N+ 4 HEX$ N+ ENDOF
    5 OF S" KHITAN SMALL SCRIPT CHARACTER-" N+ 4 HEX$ N+ ENDOF
    6 OF S" NUSHU CHARACTER-" N+ 4 HEX$ N+ ENDOF
    NIP
  ENDCASE ;
: MADE-UP? ( cp -- kind | 0 )   \ is the name made from the code point?
  TO TARGET  P-RANGES R-AT
  #RANGES 0 ?DO R24 R24 R8 >R  TARGET -ROT 1+ WITHIN IF R> UNLOOP EXIT THEN R> DROP LOOP 0 ;

CREATE REFS 32 CELLS ALLOT   0 VALUE #REFS   0 VALUE LEFT   0 VALUE KCH
: REF ( -- n )   \ a word number from a record
  R8 DUP $80 AND IF $7F AND 8 LSHIFT R8 OR THEN ;
: RECORD ( -- )   \ a record's word numbers into REFS (its step has been read)
  R8 DUP 32 MIN TO #REFS  0 ?DO REF I 32 < IF REFS I CELLS + ! ELSE DROP THEN LOOP ;
: STEP ( cp -- cp' )   \ the code point of the next record
  R8 DUP 255 = IF 2DROP R24 ELSE + THEN ;
\ Go to the stretch of records that may hold a code point, and give the
\ code point before it; LEFT is how many records there are from there on
: CHUNK ( cp -- prev )
  TO TARGET  P-INDEX R-AT  0 0  0 TO KCH
  #INDEX 0 ?DO
    R24 R32  OVER TARGET < I 0= OR IF 2SWAP 2DROP I TO KCH ELSE 2DROP LEAVE THEN
  LOOP
  R-AT  #NAMES KCH 64 * - TO LEFT ;
: NAME$ ( cp -- c-addr u )   \ a character's name, or an empty string
  0 TO #NAME  UCD-OPEN 0= IF DROP NAME-BUF 0 EXIT THEN
  DUP MADE-UP? ?DUP IF MADE-UP NAME-BUF #NAME EXIT THEN
  DUP CHUNK                               ( cp prev )
  BEGIN
    LEFT 0= IF 2DROP NAME-BUF 0 EXIT THEN  LEFT 1- TO LEFT
    STEP DUP 2 PICK < WHILE  R8 0 ?DO REF DROP LOOP
  REPEAT
  OVER = IF
    DROP RECORD
    #REFS 0 ?DO I IF BL NC+ THEN REFS I CELLS + @ WORD-N N+ LOOP
  ELSE DROP THEN
  NAME-BUF #NAME ;

\ ---------------------------------------------------------------- searching names

\ The words of a query, each with a bitmap of the name words that hold it
3 CONSTANT MAX-TERMS
CREATE TERMS MAX-TERMS 2* CELLS ALLOT   0 VALUE #TERMS   0 VALUE MAPS   CREATE QUERY 40 ALLOT
: MAP ( term -- addr )  #WORDS 8 / 1+ * MAPS + ;
: BIT? ( n term -- flag )  MAP OVER 3 RSHIFT + C@ SWAP 7 AND RSHIFT 1 AND ;
: BIT! ( n term -- )  MAP OVER 3 RSHIFT + DUP C@ ROT 7 AND 1 SWAP LSHIFT OR SWAP C! ;
: TERM ( i -- c-addr u )  2* CELLS TERMS + 2@ ;
: SET-TERMS ( c-addr u -- )   \ up to three words of the query, in capitals
  38 MIN QUERY SWAP DUP >R MOVE  QUERY R>  2DUP BOUNDS ?DO I C@ >UPPER I C! LOOP
  0 TO #TERMS
  BEGIN NEXT-TOKEN DUP #TERMS MAX-TERMS < AND WHILE
    #TERMS 2* CELLS TERMS + 2!  #TERMS 1+ TO #TERMS
  REPEAT 2DROP 2DROP ;
: MARK-WORDS ( -- )   \ which name words hold each term
  P-WORDS R-AT
  #WORDS 0 ?DO
    R8 DUP WORD-BUF C!  0 ?DO R8 WORD-BUF 1+ I + C! LOOP
    #TERMS 0 ?DO WORD-BUF COUNT I TERM SEARCH NIP NIP IF J I BIT! THEN LOOP
  LOOP ;
: MATCH? ( -- flag )   \ does the record in REFS have every term?
  #TERMS 0 ?DO
    FALSE #REFS 0 ?DO REFS I CELLS + @ J BIT? IF 0= LEAVE THEN LOOP
    0= IF FALSE UNLOOP EXIT THEN
  LOOP TRUE ;
\ The first code point from from on whose name holds every word of the
\ query (each a part of a word of the name: "arrow left"), or -1. Names made
\ from the code point are not searched.
: FIND-NAME ( c-addr u from -- cp | -1 )
  >R SET-TERMS R>
  #TERMS 0= IF DROP -1 EXIT THEN
  UCD-OPEN 0= IF DROP -1 EXIT THEN
  #WORDS 8 / 1+ #TERMS * DUP ALLOCATE IF 2DROP DROP -1 EXIT THEN
  TO MAPS  MAPS SWAP ERASE
  MARK-WORDS
  DUP CHUNK                               ( from cp )
  BEGIN LEFT WHILE
    LEFT 1- TO LEFT
    STEP RECORD
    DUP 2 PICK < 0= IF MATCH? IF NIP MAPS FREE DROP EXIT THEN THEN
  REPEAT
  2DROP MAPS FREE DROP -1 ;
