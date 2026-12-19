\ gpdata.fs -- GP orbital data: a table of satellites loaded from the AMSAT
\ GP feed (JSON with OMM fields), CelesTrak GP JSON or TLE files, with
\ download and look-up words.
\ CalcForth apps library.   REQUIRE apps/lib/gpdata.fs
\
\   S" amsat-gp.json" GP-LOAD .           \ satellites loaded
\   S" ISS" FIND-SAT USE-SAT              \ ready for SGP4-AT
\   S" amsat-gp.json" GP-DOWNLOAD .       \ Pico 2 W: fetch GP-URL first
\
\ The table lives in the heap (ALLOCATE); about 112 bytes a satellite.

REQUIRE apps/lib/sgp4.fs
DECIMAL

BEGIN-STRUCTURE /SAT
  24 +FIELD SAT>NAME       \ counted string, up to 23 characters
  FIELD:  SAT>NORAD        \ catalogue number
  FIELD:  SAT>REV          \ revolution number at the epoch
  FFIELD: SAT>EPOCH        \ Julian date (UTC)
  FFIELD: SAT>N            \ mean motion, revolutions a day
  FFIELD: SAT>E            \ eccentricity
  FFIELD: SAT>I            \ inclination, degrees
  FFIELD: SAT>RAAN         \ right ascension of the ascending node, degrees
  FFIELD: SAT>ARGP         \ argument of perigee, degrees
  FFIELD: SAT>M            \ mean anomaly, degrees
  FFIELD: SAT>BSTAR        \ drag term
  FFIELD: SAT>NDOT         \ first derivative of the mean motion, rev/day^2
END-STRUCTURE

0 VALUE SATS          \ the table
0 VALUE #SATS         \ satellites in it
0 VALUE SATS-ROOM     \ room for this many
-1 VALUE SAT#         \ the satellite in use (USE-SAT), or -1

: SAT-REC ( n -- addr )  /SAT * SATS + ;
: FREE-SATS ( -- )   \ give the table's memory back
  SATS ?DUP IF FREE DROP THEN  0 TO SATS  0 TO #SATS  0 TO SATS-ROOM ;
[DEFINED] ON-FORGET [IF] ' FREE-SATS ON-FORGET [THEN]

\ AMSAT's GP data, from orbdata.amsat.org (new elements by 00:00 and 12:00 UTC)
CREATE GP-URL 160 ALLOT
S" https://orbdata.amsat.org/gpdata/current/daily-bulletin.json" GP-URL PLACE

WORDLIST CONSTANT GP-WORDS
GET-ORDER GP-WORDS SWAP 1+ SET-ORDER
GET-CURRENT GP-WORDS SET-CURRENT

\ ---------------------------------------------------------------- the table

CREATE NEW /SAT ALLOT ALIGN    \ the record being read
CREATE TMP /SAT ALLOT ALIGN
VARIABLE HAVE                  \ which fields it has: bits below
VARIABLE NAME-RANK             \ 2 for AMSAT_NAME, 1 for OBJECT_NAME or a TLE title
1 CONSTANT H-NAME  2 CONSTANT H-NORAD  4 CONSTANT H-EPOCH  8 CONSTANT H-N
16 CONSTANT H-E  32 CONSTANT H-I  64 CONSTANT H-RAAN  128 CONSTANT H-ARGP  256 CONSTANT H-M
511 CONSTANT H-ALL
: HAVE+ ( bit -- )  HAVE @ OR HAVE ! ;

: NEW-RECORD ( -- )
  NEW /SAT ERASE  0 HAVE !  0 NAME-RANK !
  0E0 NEW SAT>BSTAR F!  0E0 NEW SAT>NDOT F! ;

: ROOM ( -- ior )   \ make room for one more
  #SATS SATS-ROOM < IF 0 EXIT THEN
  SATS-ROOM 2* 32 MAX  DUP /SAT *
  SATS IF SATS SWAP RESIZE ELSE ALLOCATE THEN
  ?DUP IF NIP NIP EXIT THEN  TO SATS  TO SATS-ROOM  0 ;

: KNOWN? ( norad -- flag )
  #SATS 0 ?DO DUP I SAT-REC SAT>NORAD @ = IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;

: END-RECORD ( -- )   \ keep the record if it is complete and new
  NEW SAT>NAME C@ 0= IF                 \ no name: use the number
    S" NORAD " NEW SAT>NAME PLACE  NEW SAT>NORAD @ N>$ NEW SAT>NAME +PLACE
  THEN
  H-NAME HAVE+
  HAVE @ H-ALL <> IF EXIT THEN
  NEW SAT>NORAD @ 1 < IF EXIT THEN
  NEW SAT>N F@ F0> 0= IF EXIT THEN
  NEW SAT>NORAD @ KNOWN? IF EXIT THEN
  ROOM IF EXIT THEN
  NEW #SATS SAT-REC /SAT MOVE  #SATS 1+ TO #SATS ;

\ Case-insensitive ordering, for sorting by name
: CI-COMPARE ( c-addr1 u1 c-addr2 u2 -- -1|0|1 )
  {: a1 u1 a2 u2 :}
  u1 u2 MIN 0 ?DO
    a1 I + C@ >UPPER  a2 I + C@ >UPPER  2DUP <> IF > IF 1 ELSE -1 THEN UNLOOP EXIT THEN 2DROP
  LOOP
  u1 u2 = IF 0 ELSE u1 u2 > IF 1 ELSE -1 THEN THEN ;

: SORT-SATS ( -- )   \ by name (insertion sort: the table is short)
  #SATS 1 MAX 1 ?DO   \ (none or one: nothing to sort)
    I SAT-REC TMP /SAT MOVE
    I BEGIN DUP 0> WHILE
      DUP 1- SAT-REC SAT>NAME COUNT TMP SAT>NAME COUNT CI-COMPARE 0> WHILE
      DUP 1- SAT-REC OVER SAT-REC /SAT MOVE  1-
    REPEAT THEN
    TMP SWAP SAT-REC /SAT MOVE
  LOOP ;

\ ---------------------------------------------------------------- reading a file

CREATE BUF 512 ALLOT   VARIABLE FID   VARIABLE POS   VARIABLE LEN
: GETC ( -- char | -1 )
  POS @ LEN @ = IF
    BUF 512 FID @ READ-FILE IF DROP 0 THEN  DUP LEN !  0 POS !
    0= IF -1 EXIT THEN
  THEN
  BUF POS @ + C@  1 POS +! ;
: UNGETC ( -- )  -1 POS +! ;

CREATE TOK 96 ALLOT   VARIABLE #TOK
: TOK+ ( char -- )  #TOK @ 95 < IF TOK #TOK @ + C!  1 #TOK +! ELSE DROP THEN ;
: TOK$ ( -- c-addr u )  TOK #TOK @ ;
: TOK# ( offset len -- u )  0 0 2SWAP SWAP TOK + SWAP >NUMBER 2DROP D>S ;
: TOK-INT ( -- n true | false )
  0 0 TOK$ TRIM DUP 0= IF 2DROP 2DROP FALSE EXIT THEN
  >NUMBER NIP 0= IF D>S TRUE ELSE 2DROP FALSE THEN ;

\ ---------------------------------------------------------------- TLE lines

: COLUMNS ( addr first last -- c-addr u )  OVER - 1+ >R 1- + R> TRIM ;   \ 1-based columns

\ TLE numbers such as "-.00000012" or "-11606-4" (meaning -0.11606E-4)
: SIGN-SPLIT ( c-addr u -- c-addr' u' )   \ move a leading sign into the string being built
  DUP IF OVER C@ DUP [CHAR] - = SWAP [CHAR] + = OR IF OVER C@ $C+ 1 /STRING THEN THEN ;
: DECIMAL> ( c-addr u -- flag ) ( F: -- r | )     \ .00002182 or 51.6416
  <$ SIGN-SPLIT [CHAR] 0 $C+ $+ $> >FLOAT ;
: IMPLIED> ( c-addr u -- flag ) ( F: -- r | )     \ 21616-3 = 0.21616E-3
  TRIM DUP 3 < IF 2DROP 0E0 TRUE EXIT THEN
  <$ SIGN-SPLIT  2DUP + 2 - >R  2 -
  S" 0." $+ $+ [CHAR] E $C+ R> 2 $+ $> >FLOAT ;

: ALPHA5 ( c-addr u -- n )   \ catalogue number, digits or Alpha-5 (A0001 = 100001)
  OVER C@ [CHAR] A [CHAR] Z 1+ WITHIN IF
    OVER C@ [CHAR] A - 10 +  OVER C@ [CHAR] I > + OVER C@ [CHAR] O > +  >R
    1 /STRING 0 0 2SWAP >NUMBER 2DROP D>S R> 10000 * +
  ELSE 0 0 2SWAP >NUMBER 2DROP D>S THEN ;

: TLE-FLOAT ( addr first last xt bit -- )   \ a column field into NEW
  >R >R COLUMNS DECIMAL> IF NEW R> EXECUTE F! R> HAVE+ ELSE R> R> 2DROP THEN ;

: PAD69 ( c-addr u -- c-addr )   \ blank-fill a short line to 69 columns (buffers have room)
  DUP 69 < IF 2DUP + 69 ROT - BLANK ELSE DROP THEN ;

: TLE1 ( c-addr u -- )   \ line 1: number, epoch, drag
  PAD69 {: a :}
  a 3 7 COLUMNS ALPHA5 NEW SAT>NORAD !  H-NORAD HAVE+
  a 19 20 COLUMNS 0 0 2SWAP >NUMBER 2DROP D>S DUP 57 < IF 2000 ELSE 1900 THEN +   ( year )
  a 21 32 COLUMNS DECIMAL> IF
    1 1 ROT YMD>JDN S>F 1.5E0 F- F+ NEW SAT>EPOCH F! H-EPOCH HAVE+
  ELSE DROP THEN
  a 34 43 COLUMNS DECIMAL> IF NEW SAT>NDOT F! THEN
  a 54 61 COLUMNS IMPLIED> IF NEW SAT>BSTAR F! THEN ;

: TLE2 ( c-addr u -- )   \ line 2: the orbit
  PAD69 {: a :}
  a 9 16 ['] SAT>I H-I TLE-FLOAT
  a 18 25 ['] SAT>RAAN H-RAAN TLE-FLOAT
  <$ S" 0." $+ a 27 33 COLUMNS $+ $> >FLOAT IF NEW SAT>E F! H-E HAVE+ THEN
  a 35 42 ['] SAT>ARGP H-ARGP TLE-FLOAT
  a 44 51 ['] SAT>M H-M TLE-FLOAT
  a 53 63 ['] SAT>N H-N TLE-FLOAT
  a 64 68 COLUMNS 0 0 2SWAP >NUMBER 2DROP D>S NEW SAT>REV ! ;

: TITLE ( c-addr u rank -- )   \ a name, if it beats the one we have
  >R TRIM DUP 0= IF 2DROP R> DROP EXIT THEN
  R@ NAME-RANK @ > IF R> NAME-RANK !  NEW SAT>NAME 24 PLACE-MAX  H-NAME HAVE+
  ELSE 2DROP R> DROP THEN ;

\ ---------------------------------------------------------------- TLE files

CREATE LINE1 82 ALLOT  CREATE LINE2 82 ALLOT  CREATE LINE0 82 ALLOT
VARIABLE #LINE0
: READ-TLE-LINE ( addr -- u flag )  80 FID @ READ-LINE IF 2DROP 0 FALSE THEN ;
: TLE-LINE? ( addr u n -- flag )  \ does the line start with "n " ?
  >R 2 < IF DROP R> DROP FALSE EXIT THEN
  DUP C@ R> [CHAR] 0 + = SWAP 1+ C@ BL = AND ;

: LOAD-TLE ( -- )
  0 #LINE0 !
  BEGIN LINE1 READ-TLE-LINE WHILE
    LINE1 OVER 1 TLE-LINE? IF
      LINE2 READ-TLE-LINE 0= IF 2DROP EXIT THEN
      LINE2 OVER 2 TLE-LINE? IF
        NEW-RECORD
        LINE0 #LINE0 @  2DUP 2 MIN S" 0 " COMPARE 0= IF 2 /STRING THEN  1 TITLE
        LINE1 2 PICK TLE1  LINE2 SWAP TLE2  END-RECORD
        DROP 0 #LINE0 !
      ELSE DROP DROP THEN
    ELSE
      DUP 80 MIN #LINE0 !  LINE1 LINE0 ROT 80 MIN MOVE
    THEN
  REPEAT DROP ;

\ ---------------------------------------------------------------- JSON

\ A small streaming reader for a list of flat objects, such as the AMSAT
\ feed: [ { "AMSAT_NAME": "AO-07", "INCLINATION": 101.9851, ... }, ... ]
: PUNCT? ( char -- flag )
  S" {}[]:," BOUNDS DO DUP I C@ = IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;

: JSTRING ( -- )   \ after the opening quote
  0 #TOK !
  BEGIN GETC DUP -1 <> OVER [CHAR] " <> AND WHILE
    DUP [CHAR] \ = IF
      DROP GETC DUP [CHAR] u = IF DROP 4 0 DO GETC DROP LOOP [CHAR] ? THEN
    THEN TOK+
  REPEAT DROP ;

: JSCALAR ( char -- )   \ a number, null, true or false
  0 #TOK ! TOK+
  BEGIN GETC DUP -1 <> WHILE
    DUP BL > OVER PUNCT? 0= AND WHILE TOK+
  REPEAT UNGETC THEN DROP ;

: JTOKEN ( -- type )   \ one of {}[]:, or [CHAR] S (string) or [CHAR] V (scalar); -1 at the end
  BEGIN GETC DUP -1 <> OVER BL 1+ < AND WHILE DROP REPEAT
  DUP -1 = IF EXIT THEN
  DUP [CHAR] " = IF DROP JSTRING [CHAR] S EXIT THEN
  DUP PUNCT? IF EXIT THEN
  JSCALAR [CHAR] V ;

CREATE KEY$ 32 ALLOT
: KEY= ( c-addr u -- flag )  KEY$ COUNT S=I ;

: TOK-FLOAT ( xt bit -- )   \ the token as a float into a field of NEW
  TOK$ TRIM >FLOAT IF NEW ROT EXECUTE F! HAVE+ ELSE 2DROP THEN ;

: ISO>JD ( -- flag ) ( F: -- jd | )   \ TOK holds 2026-12-09T15:07:52.696128
  #TOK @ 19 < IF FALSE EXIT THEN
  TOK 4 + C@ [CHAR] - <> IF FALSE EXIT THEN
  TOK 17 + #TOK @ 17 -  2DUP + 1- C@ >UPPER [CHAR] Z = IF 1- THEN
  >FLOAT 0= IF FALSE EXIT THEN
  0  14 2 TOK#  11 2 TOK#  8 2 TOK#  5 2 TOK#  0 4 TOK#  UTC>JD
  FSWAP 86400E0 F/ F+ TRUE ;

: JVALUE ( -- )   \ TOK is the value of the key in KEY$
  S" AMSAT_NAME"        KEY= IF TOK$ 2 TITLE EXIT THEN
  S" OBJECT_NAME"       KEY= IF TOK$ 1 TITLE EXIT THEN
  S" EPOCH"             KEY= IF ISO>JD IF NEW SAT>EPOCH F! H-EPOCH HAVE+ THEN EXIT THEN
  S" MEAN_MOTION"       KEY= IF ['] SAT>N H-N TOK-FLOAT EXIT THEN
  S" ECCENTRICITY"      KEY= IF ['] SAT>E H-E TOK-FLOAT EXIT THEN
  S" INCLINATION"       KEY= IF ['] SAT>I H-I TOK-FLOAT EXIT THEN
  S" RA_OF_ASC_NODE"    KEY= IF ['] SAT>RAAN H-RAAN TOK-FLOAT EXIT THEN
  S" ARG_OF_PERICENTER" KEY= IF ['] SAT>ARGP H-ARGP TOK-FLOAT EXIT THEN
  S" MEAN_ANOMALY"      KEY= IF ['] SAT>M H-M TOK-FLOAT EXIT THEN
  S" BSTAR"             KEY= IF ['] SAT>BSTAR 0 TOK-FLOAT EXIT THEN
  S" MEAN_MOTION_DOT"   KEY= IF ['] SAT>NDOT 0 TOK-FLOAT EXIT THEN
  S" NORAD_CAT_ID"      KEY= IF TOK-INT IF NEW SAT>NORAD ! H-NORAD HAVE+ THEN EXIT THEN
  S" REV_AT_EPOCH"      KEY= IF TOK-INT IF NEW SAT>REV ! THEN EXIT THEN
  S" TLE_LINE1"         KEY= IF TOK$ TLE1 EXIT THEN
  S" TLE_LINE2"         KEY= IF TOK$ TLE2 EXIT THEN ;

VARIABLE NEST   VARIABLE REC-DEPTH   VARIABLE WANT-VALUE
: LOAD-JSON ( -- )
  0 NEST !  -1 REC-DEPTH !  FALSE WANT-VALUE !
  BEGIN JTOKEN DUP -1 <> WHILE
    CASE
      [CHAR] { OF 1 NEST +!  REC-DEPTH @ 0< IF NEST @ REC-DEPTH ! NEW-RECORD THEN
                  FALSE WANT-VALUE ! ENDOF
      [CHAR] } OF NEST @ REC-DEPTH @ = IF END-RECORD -1 REC-DEPTH ! THEN -1 NEST +! ENDOF
      [CHAR] [ OF 1 NEST +! ENDOF
      [CHAR] ] OF -1 NEST +! ENDOF
      [CHAR] : OF TRUE WANT-VALUE ! ENDOF
      [CHAR] , OF FALSE WANT-VALUE ! ENDOF
      [CHAR] S OF WANT-VALUE @ IF JVALUE ELSE TOK$ KEY$ 32 PLACE-MAX THEN ENDOF
      [CHAR] V OF WANT-VALUE @ IF JVALUE THEN ENDOF
    ENDCASE
  REPEAT DROP ;

SET-CURRENT

\ ---------------------------------------------------------------- public words

: GP-LOAD ( c-addr u -- n )   \ load a GP file (JSON or TLE); satellites in it, 0 if none
  R/O OPEN-FILE IF DROP 0 EXIT THEN FID !
  0 TO #SATS  -1 TO SAT#  0 LEN !  0 POS !
  BEGIN GETC DUP -1 <> OVER BL 1+ < AND WHILE DROP REPEAT
  DUP [CHAR] [ = SWAP [CHAR] { = OR IF
    UNGETC LOAD-JSON
  ELSE
    0. FID @ REPOSITION-FILE DROP LOAD-TLE
  THEN
  FID @ CLOSE-FILE DROP
  SORT-SATS  #SATS ;

: GP-NEWEST ( F: -- jd )   \ the most recent epoch in the table
  0E0 #SATS 0 ?DO I SAT-REC SAT>EPOCH F@ FMAX LOOP ;

: USE-SAT ( n -- )   \ make satellite n the one SGP4 works on
  DUP TO SAT#  SAT-REC >R
  R@ SAT>EPOCH F@ TO EL-EPOCH   R@ SAT>N F@ TO EL-N   R@ SAT>E F@ TO EL-E
  R@ SAT>I F@ TO EL-I   R@ SAT>RAAN F@ TO EL-RAAN   R@ SAT>ARGP F@ TO EL-ARGP
  R@ SAT>M F@ TO EL-M   R> SAT>BSTAR F@ TO EL-BSTAR
  SGP4-INIT ;

: SAT-NAME ( -- c-addr u )   SAT# 0< IF S" -" ELSE SAT# SAT-REC SAT>NAME COUNT THEN ;
: SAT-NORAD ( -- n )         SAT# 0< IF 0 ELSE SAT# SAT-REC SAT>NORAD @ THEN ;
: SAT-AGE ( F: jd -- days )  EL-EPOCH F- ;   \ how old the elements are at jd

: NORAD>SAT ( norad -- n | -1 )
  #SATS 0 ?DO DUP I SAT-REC SAT>NORAD @ = IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;

: FIND-SAT ( c-addr u -- n | -1 )   \ by number, name, or the start of a name
  TRIM DUP 0= IF 2DROP -1 EXIT THEN
  2DUP 0 0 2SWAP >NUMBER NIP 0= IF D>S NIP NIP NORAD>SAT EXIT THEN 2DROP
  #SATS 0 ?DO 2DUP I SAT-REC SAT>NAME COUNT S=I IF 2DROP I UNLOOP EXIT THEN LOOP
  #SATS 0 ?DO
    I SAT-REC SAT>NAME COUNT DUP 3 PICK < IF 2DROP ELSE
      DROP OVER 2OVER S=I IF 2DROP I UNLOOP EXIT THEN
    THEN
  LOOP 2DROP -1 ;

[DEFINED] HTTP-GET [IF]
\ Fetch GP-URL into a file and load it. The download goes to a .tmp file
\ first; the old file stays unless the new one holds 10 satellites or more.
\ n is the number loaded, 0 if the download failed (the old data is loaded
\ again then). GP-PROGRESS is called with the bytes received so far.
DEFER GP-PROGRESS ( bytes -- )   ' DROP IS GP-PROGRESS
CREATE GP-TMP 100 ALLOT
: GP-DOWNLOAD ( c-addr u -- n )
  2DUP GP-TMP 90 PLACE-MAX  S" .tmp" GP-TMP +PLACE
  GP-URL COUNT HTTP-GET IF DROP GP-LOAD DROP 0 EXIT THEN  {: fin finlen web | out got :}
  HTTP-STATUS 200 <> IF web CLOSE-FILE DROP fin finlen GP-LOAD DROP 0 EXIT THEN
  GP-TMP COUNT W/O CREATE-FILE IF DROP web CLOSE-FILE DROP fin finlen GP-LOAD DROP 0 EXIT THEN
  TO out  0 TO got
  BEGIN BUF 512 web READ-FILE IF DROP 0 THEN ?DUP WHILE
    DUP got + TO got  BUF SWAP out WRITE-FILE DROP  got GP-PROGRESS
  REPEAT
  web CLOSE-FILE DROP  out CLOSE-FILE DROP
  GP-TMP COUNT GP-LOAD 10 < IF
    GP-TMP COUNT DELETE-FILE DROP  fin finlen GP-LOAD DROP 0 EXIT
  THEN
  fin finlen DELETE-FILE DROP  GP-TMP COUNT fin finlen RENAME-FILE DROP  #SATS ;
[THEN]

PREVIOUS
