\ coil.fs -- coils: turns on a toroid core for an inductance (or the
\ inductance of some turns), and single-layer air-core coils.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/coil.fs  then  COIL

REQUIRE apps/lib/form.fs
DECIMAL

1 CONSTANT C-CORE  2 CONSTANT C-AL  3 CONSTANT C-L  4 CONSTANT C-N  5 CONSTANT C-LN
8 CONSTANT C-DIA  9 CONSTANT C-LEN  10 CONSTANT C-AL2  11 CONSTANT C-L2  12 CONSTANT C-N2
13 CONSTANT C-LN2

\ Cores and their AL, nH per turn squared (Amidon's tables: iron powder
\ µH per 100 turns / 10; ferrite mH per 1000 turns)
: CORE ( i -- c-addr u al-x10 )   \ name, and AL times 10
  CASE
    0 OF S" T-37-2" 40 ENDOF     1 OF S" T-37-6" 30 ENDOF     2 OF S" T-50-2" 49 ENDOF
    3 OF S" T-50-6" 40 ENDOF     4 OF S" T-68-2" 57 ENDOF     5 OF S" T-68-6" 47 ENDOF
    6 OF S" T-80-2" 55 ENDOF     7 OF S" T-80-6" 45 ENDOF     8 OF S" T-94-2" 84 ENDOF
    9 OF S" T-106-2" 135 ENDOF   10 OF S" T-130-2" 110 ENDOF  11 OF S" T-200-2" 120 ENDOF
    12 OF S" FT-37-43" 4200 ENDOF   13 OF S" FT-50-43" 5230 ENDOF   14 OF S" FT-82-43" 5570 ENDOF
    15 OF S" FT-114-43" 6030 ENDOF  16 OF S" FT-140-43" 8850 ENDOF  17 OF S" FT-240-43" 10750 ENDOF
    18 OF S" FT-37-61" 553 ENDOF    19 OF S" FT-50-61" 680 ENDOF    20 OF S" FT-82-61" 733 ENDOF
    21 OF S" FT-114-61" 793 ENDOF   22 OF S" FT-240-61" 1710 ENDOF
    >R S" ?" 0 R>
  ENDCASE ;
23 CONSTANT #CORES
: CORE-NAME ( i -- c-addr u )  CORE DROP ;
: AL ( -- ) ( F: -- henries/turn^2 )  C-CORE CHOICE CORE NIP NIP S>F 1E-10 F* ;

\ Wheeler's formula for a single-layer coil, in inches: L(uH) = d^2 n^2 / (18 d + 40 l)
: AIR-K ( F: -- henries/turn^2 )
  C-DIA VAL 39.3701E0 F*  FDUP FSQUARE FSWAP 18E0 F* C-LEN VAL 39.3701E0 F* 40E0 F* F+ F/ 1E-6 F* ;

\ Turns for an inductance or the other way round, for henries per turn squared k
FVALUES KK
: TURNS ( l-row n-row whole-row -- ) ( F: k -- )
  TO KK {: rl rn rw :}
  rl rn NEWEST IF
    rl = IF rl VAL KK F/ FSQRT rn RESULT ELSE rn VAL FSQUARE KK F* rl RESULT THEN
    rn VAL FROUND FDUP F0> IF FSQUARE KK F* rw RESULT ELSE FDROP rw NO-RESULT THEN
  ELSE rl NO-RESULT rn NO-RESULT rw NO-RESULT THEN ;

: COIL-WORK ( -- )
  AL C-AL RESULT  AL C-L C-N C-LN TURNS
  C-DIA SET? C-LEN SET? AND IF
    C-DIA VAL F0> C-LEN VAL F0> AND IF AIR-K FDUP C-AL2 RESULT C-L2 C-N2 C-LN2 TURNS EXIT THEN
  THEN
  C-AL2 NO-RESULT C-LN2 NO-RESULT
  S" Give the air-core coil's diameter and length" SHEET-NOTE ;

: COIL-HELP ( -- )
  S" Coils" TEXT-PAGE
  S" Toroids: L = AL N^2. Choose the core with Left and" PAGE-LINE
  S" Right, then type the inductance or the turns. AL" PAGE-LINE
  S" comes from Amidon's tables; check your core's data." PAGE-LINE
  S" Iron powder: -2 (red) 0.5-30 MHz, -6 (yellow) 2-50" PAGE-LINE
  S" MHz. Ferrite 43 and 61: chokes and transformers." PAGE-LINE  S" " PAGE-LINE
  S" Air core: Wheeler's formula for one layer," PAGE-LINE
  S"   L(uH) = d^2 n^2 / (18 d + 40 l)   (inches)" PAGE-LINE
  S" d to the middle of the wire, l the coil's length;" PAGE-LINE
  S" within about 1% when l is more than 0.4 d." PAGE-LINE  S" " PAGE-LINE
  S" Lengths in mm, cm, m or in: 25mm, 1.5in." PAGE-LINE
  WAIT-PAGE ;

: COIL-SHEET ( -- )   \ set up the sheet
  S" Coils" NEW-SHEET
  S" Toroid" HEAD-ROW
  S" Core" ['] CORE-NAME #CORES CHOICE-ROW
  S" AL, per turn squared" S" H" 4 SIG OUT-ROW
  S" Inductance" S" H" 5 SIG IN-ROW
  S" Turns" S" " 1 DEC IN-ROW
  S" With whole turns" S" H" 5 SIG OUT-ROW
  GAP-ROW
  S" Air core, one layer" HEAD-ROW
  S" Diameter" LENGTH-ROW
  S" Length" LENGTH-ROW
  S" L per turn squared" S" H" 4 SIG OUT-ROW
  S" Inductance" S" H" 5 SIG IN-ROW
  S" Turns" S" " 1 DEC IN-ROW
  S" With whole turns" S" H" 5 SIG OUT-ROW
  2 C-CORE CHOICE!
  ['] COIL-HELP IS SHEET-HELP
;
: COIL ( -- )  COIL-SHEET  ['] COIL-WORK RUN-SHEET ;
