\ cty.fs -- the DXCC entity of a callsign, its zones and where it is, from
\ AD1C's country file, cty.dat (www.country-files.com), on the SD card.
\ CalcForth apps library.   REQUIRE apps/lib/cty.fs
\
\   S" JA1XYZ" CTY-FIND IF CTY-NAME COUNT TYPE  CTY-CQ .  CTY-LAT F. CTY-LON F. THEN
\
\ cty.dat is not part of CalcForth: copy it to apps/radio/cty.dat, or let
\ the callsign program download it on a Pico 2 W. Either version works:
\ the contest one (100 KB) or the big one, which knows more single calls.
\ Each lookup reads the file once; the searching is done by the firmware's
\ SEARCH, a line at a time, so it is quick.
\
\ A call such as DL/W1ABC or W1ABC/VE3 is taken to be where its shorter
\ part says; W1ABC/4 is taken as W4ABC; /P, /M, /QRP and the like are left
\ out; /MM and /AM (at sea and in the air) are in no entity.

REQUIRE apps/lib/util.fs
DECIMAL

CREATE CTY-FILE 40 ALLOT   S" apps/radio/cty.dat" CTY-FILE 40 PLACE-MAX
CREATE CTY-NAME 34 ALLOT   CREATE CTY-PFX 10 ALLOT   CREATE CTY-CONT 4 ALLOT
0 VALUE CTY-CQ   0 VALUE CTY-ITU   0 VALUE CTY-WAE?   0 VALUE CTY-EXACT?
FVALUES CTY-LAT CTY-LON CTY-UTC      \ degrees (north and east positive); hours ahead of UTC
0 VALUE CTY-WHY                       \ 0, or why it failed: 1 no file, 2 not found, 3 at sea

CREATE CTY-LN 260 ALLOT   CREATE CTY-HEAD 130 ALLOT   CREATE BEST-HEAD 130 ALLOT
CREATE BEST-TOK 64 ALLOT   0 VALUE BEST-LEN
CREATE CTY-KEY 34 ALLOT    CREATE CTY-EXACT 36 ALLOT   CREATE CTY-EXACT2 36 ALLOT
CREATE CTY-PART 34 ALLOT   CREATE CTY-CALL 34 ALLOT

: CTY-END? ( char -- flag )   \ does a character end an alias?
  DUP [CHAR] , = OVER [CHAR] ; = OR OVER [CHAR] ( = OR OVER [CHAR] [ = OR OVER [CHAR] < = OR
  OVER [CHAR] { = OR OVER [CHAR] ~ = OR SWAP BL 1+ U< OR ;
: CTY-START? ( addr -- flag )   \ does an alias start here (in CTY-LN)?
  DUP CTY-LN = IF DROP TRUE EXIT THEN  1- C@ DUP [CHAR] , = SWAP BL 1+ U< OR ;
\ Is the text at addr a whole alias of n characters? (addr is in a line of u characters at CTY-LN)
: WHOLE? ( addr n u -- flag )
  >R OVER CTY-START? 0= IF R> DROP 2DROP FALSE EXIT THEN
  + DUP CTY-LN R> + U< IF C@ CTY-END? ELSE DROP TRUE THEN ;
: TOKEN-AT ( addr lu -- )   \ keep the alias that starts at addr, with its zones and so on
  CTY-LN + OVER -
  DUP 0 ?DO OVER I + C@ DUP [CHAR] , = SWAP [CHAR] ; = OR IF DROP I LEAVE THEN LOOP
  BEST-TOK 64 PLACE-MAX ;
\ Find the text c-addr n as a whole alias in the line of lu characters
: IN-LINE? ( c-addr n lu -- addr true | false )
  {: k n lu | a r :}
  CTY-LN TO a  lu TO r
  BEGIN a r k n SEARCH WHILE TO r TO a
    a n lu WHOLE? IF a TRUE EXIT THEN
    a 1+ TO a  r 1- TO r
  REPEAT 2DROP FALSE ;
: KEEP-BEST ( addr len lu -- )   \ the alias at addr matched len characters
  ROT SWAP TOKEN-AT  TO BEST-LEN  CTY-HEAD COUNT BEST-HEAD 130 PLACE-MAX ;
: ALIAS-LINE ( lu -- )   \ look in a line of aliases
  {: lu :}
  BEST-LEN 99 = IF EXIT THEN
  CTY-EXACT COUNT lu IN-LINE? IF 99 lu KEEP-BEST EXIT THEN
  CTY-EXACT2 C@ IF CTY-EXACT2 COUNT lu IN-LINE? IF 99 lu KEEP-BEST EXIT THEN THEN
  CTY-KEY C@ 0 ?DO
    CTY-KEY C@ I -  DUP BEST-LEN > 0= IF DROP LEAVE THEN   ( len )
    CTY-KEY 1+ OVER lu IN-LINE? IF SWAP lu KEEP-BEST LEAVE ELSE DROP THEN
  LOOP ;

\ ---------------------------------------------------------------- the call

: UPPER-PLACE ( c-addr u dest -- )   \ a counted copy, in capitals
  >R 32 MIN DUP R@ C!  R> 1+ SWAP 0 ?DO OVER I + C@ >UPPER OVER I + C! LOOP 2DROP ;
: +EQ ( c-addr u dest -- )   \ "=" and the text
  >R [CHAR] = R@ 1+ C!  32 MIN DUP 1+ R@ C!  R> 2 + SWAP MOVE ;
: SUFFIX? ( c-addr u -- flag )   \ a part of a call that does not change where it is
  2DUP S" P" COMPARE 0= >R 2DUP S" M" COMPARE 0= R> OR >R 2DUP S" QRP" COMPARE 0= R> OR >R
  2DUP S" QRPP" COMPARE 0= R> OR >R 2DUP S" A" COMPARE 0= R> OR >R 2DUP S" B" COMPARE 0= R> OR >R
  2DUP S" LH" COMPARE 0= R> OR >R 2DUP S" J" COMPARE 0= R> OR >R S" R" COMPARE 0= R> OR ;
: AT-SEA? ( c-addr u -- flag )  2DUP S" MM" COMPARE 0= >R S" AM" COMPARE 0= R> OR ;
: SLASH-AT ( c-addr u -- n | -1 )
  0 ?DO DUP I + C@ [CHAR] / = IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;
\ The call's parts: the first part, and the rest after a slash
: SPLIT ( c-addr u -- c-addr1 u1 c-addr2 u2 )   \ the part before a slash, and the rest
  2DUP SLASH-AT DUP 0< IF DROP 2DUP + 0 EXIT THEN
  >R OVER R@ 2SWAP R> 1+ /STRING ;
: DIGIT-INTO ( char -- )   \ the call in CTY-KEY, with its first digit made char
  CTY-KEY COUNT 0 ?DO DUP I + C@ [CHAR] 0 [CHAR] 9 1+ WITHIN IF
    I + C! UNLOOP EXIT THEN LOOP 2DROP ;
\ Work out what to look for: CTY-EXACT (=CALL), CTY-EXACT2 (=CALL without
\ its suffixes) and CTY-KEY (the text whose prefix decides); false at sea
: CTY-KEYS ( c-addr u -- flag )
  TRIM CTY-CALL UPPER-PLACE
  CTY-CALL COUNT CTY-EXACT +EQ   0 CTY-EXACT2 C!
  0 0 FALSE {: pa pu sfx :}
  CTY-CALL COUNT SPLIT
  BEGIN DUP WHILE                               \ each part after a slash
    SPLIT 2SWAP                                 ( first u rest u part u )
    2DUP AT-SEA? IF 2DROP 2DROP 2DROP FALSE EXIT THEN
    2DUP SUFFIX? IF 2DROP TRUE TO sfx ELSE TO pu TO pa THEN
  REPEAT 2DROP                                  ( first u )
  pu 0= IF sfx IF 2DUP CTY-EXACT2 +EQ THEN  CTY-KEY UPPER-PLACE TRUE EXIT THEN
  pu 1 = IF pa C@ [CHAR] 0 [CHAR] 9 1+ WITHIN IF                \ W1ABC/4 is W4ABC
    CTY-KEY UPPER-PLACE  pa C@ DIGIT-INTO  TRUE EXIT THEN THEN
  DUP pu > IF 2DROP pa pu THEN  CTY-KEY UPPER-PLACE TRUE ;      \ the shorter part

\ ---------------------------------------------------------------- the result

: UPTO ( c-addr u char -- c-addr u' )   \ the text up to a character
  {: ch :} DUP 0 ?DO OVER I + C@ ch = IF DROP I LEAVE THEN LOOP ;
: FIELD-AT ( c-addr u n -- c-addr' u' )   \ the nth field (from 0) of a line with colons between
  0 ?DO BEGIN DUP WHILE OVER C@ [CHAR] : <> WHILE 1 /STRING REPEAT 1 /STRING THEN LOOP
  [CHAR] : UPTO TRIM ;
: NUM-FIELD ( c-addr u -- n )  TRIM 0 0 2SWAP >NUMBER 2DROP D>S ;
: FLOAT-FIELD ( c-addr u -- ) ( F: -- r )  TRIM >FLOAT 0= IF 0E0 THEN ;
: AFTER ( char -- c-addr u flag )   \ the text after char in the alias found
  BEST-TOK COUNT ROT {: ch :}
  BEGIN DUP WHILE OVER C@ ch = IF 1 /STRING TRUE EXIT THEN 1 /STRING REPEAT FALSE ;
: OVERRIDES ( -- )   \ zones and places given with the alias
  [CHAR] ( AFTER IF [CHAR] ) UPTO NUM-FIELD TO CTY-CQ ELSE 2DROP THEN
  [CHAR] [ AFTER IF [CHAR] ] UPTO NUM-FIELD TO CTY-ITU ELSE 2DROP THEN
  [CHAR] { AFTER IF [CHAR] } UPTO 3 MIN CTY-CONT 4 PLACE-MAX ELSE 2DROP THEN
  [CHAR] ~ AFTER IF [CHAR] ~ UPTO FLOAT-FIELD FNEGATE TO CTY-UTC ELSE 2DROP THEN
  [CHAR] < AFTER IF [CHAR] > UPTO 2DUP [CHAR] / UPTO FLOAT-FIELD TO CTY-LAT
    2DUP [CHAR] / UPTO NIP 1+ /STRING FLOAT-FIELD FNEGATE TO CTY-LON ELSE 2DROP THEN ;
: FROM-HEAD ( -- )   \ the entity's own fields
  BEST-HEAD COUNT 0 FIELD-AT 32 MIN CTY-NAME 34 PLACE-MAX
  BEST-HEAD COUNT 1 FIELD-AT NUM-FIELD TO CTY-CQ
  BEST-HEAD COUNT 2 FIELD-AT NUM-FIELD TO CTY-ITU
  BEST-HEAD COUNT 3 FIELD-AT 3 MIN CTY-CONT 4 PLACE-MAX
  BEST-HEAD COUNT 4 FIELD-AT FLOAT-FIELD TO CTY-LAT
  BEST-HEAD COUNT 5 FIELD-AT FLOAT-FIELD FNEGATE TO CTY-LON
  BEST-HEAD COUNT 6 FIELD-AT FLOAT-FIELD FNEGATE 0E0 F+ TO CTY-UTC
  BEST-HEAD COUNT 7 FIELD-AT  DUP IF OVER C@ [CHAR] * = ELSE FALSE THEN DUP TO CTY-WAE?
  IF 1 /STRING THEN  8 MIN CTY-PFX 10 PLACE-MAX ;

\ ---------------------------------------------------------------- looking up

: CTY? ( -- flag )   \ is cty.dat on the card?
  CTY-FILE COUNT R/O OPEN-FILE IF DROP FALSE ELSE CLOSE-FILE DROP TRUE THEN ;
: CTY-FIND ( c-addr u -- flag )   \ the entity of a callsign, into CTY-NAME and the rest
  0 TO BEST-LEN  FALSE TO CTY-EXACT?
  CTY-KEYS 0= IF 3 TO CTY-WHY FALSE EXIT THEN
  CTY-FILE COUNT R/O OPEN-FILE IF DROP 1 TO CTY-WHY FALSE EXIT THEN {: f :}
  BEGIN CTY-LN 256 f READ-LINE 0= AND WHILE           ( lu )
    ?DUP IF CTY-LN C@ BL 1+ U< IF ALIAS-LINE ELSE CTY-LN SWAP CTY-HEAD 130 PLACE-MAX THEN THEN
  REPEAT DROP  f CLOSE-FILE DROP
  BEST-LEN 0= IF 2 TO CTY-WHY FALSE EXIT THEN
  BEST-LEN 99 = TO CTY-EXACT?  FROM-HEAD OVERRIDES  0 TO CTY-WHY TRUE ;
