\ bands.fs -- the band plan: the US amateur bands, and in each the parts
\ each licence class may use, and for what (from the FCC's rules, 47 CFR
\ 97.301, 97.305 and 97.313, as they stood in 2026).
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/bands.fs  then  BANDS
\ Keys: Up/Down a band, Enter its chart; F a frequency: who may use it;
\ C your class, to show first; Esc.
\ Only the US rules, for ITU Region 2: other countries have their own.

REQUIRE apps/lib/screen.fs
DECIMAL

\ ---------------------------------------------------------------- the rules
\ A part of a band: its edges in units of 100 Hz, the classes that may use
\ it (1 Technician and Novice, 2 General, 4 Advanced, 8 Amateur Extra) and
\ what they may send there (MODE-CW ... MODE-DATA)
0 CONSTANT MODE-CW   1 CONSTANT MODE-CWD   2 CONSTANT MODE-PHONE   3 CONSTANT MODE-ALL   4 CONSTANT MODE-DATA
1 CONSTANT CL-T   2 CONSTANT CL-G   4 CONSTANT CL-A   8 CONSTANT CL-E
CL-G CL-A CL-E + + CONSTANT GAE   GAE CL-T + CONSTANT TGAE   CL-A CL-E + CONSTANT AE
: SEG ( lo hi classes mode -- )  , , , , ;
CREATE SEGS
  1357 1378 GAE MODE-ALL SEG
  4720 4790 GAE MODE-ALL SEG
  18000 20000 GAE MODE-ALL SEG
  35000 35250 CL-E MODE-CWD SEG
  35250 36000 GAE MODE-CWD SEG     35250 36000 CL-T MODE-CW SEG
  36000 37000 CL-E MODE-PHONE SEG   37000 38000 AE MODE-PHONE SEG   38000 40000 GAE MODE-PHONE SEG
  53306 53334 GAE MODE-ALL SEG   53466 53494 GAE MODE-ALL SEG
  53515 53665 GAE MODE-ALL SEG
  53716 53744 GAE MODE-ALL SEG   54036 54064 GAE MODE-ALL SEG
  70000 70250 CL-E MODE-CWD SEG
  70250 71250 GAE MODE-CWD SEG     70250 71250 CL-T MODE-CW SEG
  71250 71750 AE MODE-PHONE SEG   71750 73000 GAE MODE-PHONE SEG
  101000 101500 GAE MODE-CWD SEG
  140000 140250 CL-E MODE-CWD SEG   140250 141500 GAE MODE-CWD SEG
  141500 141750 CL-E MODE-PHONE SEG   141750 142250 AE MODE-PHONE SEG   142250 143500 GAE MODE-PHONE SEG
  180680 181100 GAE MODE-CWD SEG   181100 181680 GAE MODE-PHONE SEG
  210000 210250 CL-E MODE-CWD SEG
  210250 212000 GAE MODE-CWD SEG   210250 212000 CL-T MODE-CW SEG
  212000 212250 CL-E MODE-PHONE SEG   212250 212750 AE MODE-PHONE SEG   212750 214500 GAE MODE-PHONE SEG
  248900 249300 GAE MODE-CWD SEG   249300 249900 GAE MODE-PHONE SEG
  280000 283000 TGAE MODE-CWD SEG   283000 285000 TGAE MODE-PHONE SEG
  285000 297000 GAE MODE-PHONE SEG
  500000 501000 TGAE MODE-CW SEG   501000 540000 TGAE MODE-ALL SEG
  1440000 1441000 TGAE MODE-CW SEG   1441000 1480000 TGAE MODE-ALL SEG
  2190000 2200000 TGAE MODE-DATA SEG   2220000 2250000 TGAE MODE-ALL SEG
  4200000 4500000 TGAE MODE-ALL SEG
  9020000 9280000 TGAE MODE-ALL SEG
  12400000 13000000 TGAE MODE-ALL SEG
HERE SEGS - 4 CELLS / CONSTANT #SEGS
: SEG@ ( i -- lo hi classes mode )  4 CELLS * SEGS +  DUP 3 CELLS + @ OVER 2 CELLS + @ 2 PICK CELL+ @ 3 ROLL @ ;

\ The bands: name, edges (100 Hz), and a note on power and the like
: BAND ( i -- lo hi c-addr u )
  CASE
    0 OF 1357 1378 S" 2200 m" ENDOF       1 OF 4720 4790 S" 630 m" ENDOF
    2 OF 18000 20000 S" 160 m" ENDOF      3 OF 35000 40000 S" 80 m" ENDOF
    4 OF 53306 54064 S" 60 m" ENDOF       5 OF 70000 73000 S" 40 m" ENDOF
    6 OF 101000 101500 S" 30 m" ENDOF     7 OF 140000 143500 S" 20 m" ENDOF
    8 OF 180680 181680 S" 17 m" ENDOF     9 OF 210000 214500 S" 15 m" ENDOF
    10 OF 248900 249900 S" 12 m" ENDOF    11 OF 280000 297000 S" 10 m" ENDOF
    12 OF 500000 540000 S" 6 m" ENDOF     13 OF 1440000 1480000 S" 2 m" ENDOF
    14 OF 2190000 2250000 S" 1.25 m" ENDOF 15 OF 4200000 4500000 S" 70 cm" ENDOF
    16 OF 9020000 9280000 S" 33 cm" ENDOF  17 OF 12400000 13000000 S" 23 cm" ENDOF
    >R 0 0 S" " R>
  ENDCASE ;
18 CONSTANT #BANDS
: BAND-NOTE ( i -- c-addr u )
  CASE
    0 OF S" 1 W EIRP; fixed stations; tell the UTC 30 days first" ENDOF
    1 OF S" 5 W EIRP (1 W near Russia); tell the UTC 30 days first" ENDOF
    4 OF S" 4 channels at 100 W ERP; 5351.5-5366.5 kHz at 9.15 W ERP; 2.8 kHz wide" ENDOF
    6 OF S" 200 W PEP; CW and data only" ENDOF
    3 OF S" Technicians: CW only, 200 W PEP; others 1500 W PEP" ENDOF
    5 OF S" Technicians: CW only, 200 W PEP; others 1500 W PEP" ENDOF
    9 OF S" Technicians: CW only, 200 W PEP; others 1500 W PEP" ENDOF
    11 OF S" Technicians to 28.5 MHz, 200 W PEP; others 1500 W PEP" ENDOF
    12 OF S" CW only below 50.1 MHz; 1500 W PEP" ENDOF
    13 OF S" CW only below 144.1 MHz; 1500 W PEP" ENDOF
    14 OF S" 219-220 MHz: data between fixed stations, 50 W PEP" ENDOF
    17 OF S" Novices: 1270-1295 MHz, 5 W PEP" ENDOF
    >R S" 1500 W PEP" R>
  ENDCASE ;

\ ---------------------------------------------------------------- words for the rules

: CLASS$ ( bit -- c-addr u )
  CASE CL-T OF S" Technician" ENDOF CL-G OF S" General" ENDOF CL-A OF S" Advanced" ENDOF
       CL-E OF S" Extra" ENDOF >R S" ?" R> ENDCASE ;
: CLASS-BIT ( row -- bit )  3 SWAP - 1 SWAP LSHIFT ;   \ the chart's rows: Extra, Advanced, General, Technician
: MODE$ ( mode -- c-addr u )
  CASE MODE-CW OF S" CW" ENDOF MODE-CWD OF S" CW, RTTY, data" ENDOF
       MODE-PHONE OF S" phone, image, CW" ENDOF MODE-ALL OF S" all modes" ENDOF
       MODE-DATA OF S" data" ENDOF >R S" ?" R> ENDCASE ;
: MODE-COLOR ( mode -- color )
  CASE MODE-CW OF CYAN ENDOF MODE-CWD OF BLUE ENDOF MODE-PHONE OF ORANGE ENDOF
       MODE-ALL OF GREEN ENDOF >R PURPLE R> ENDCASE ;
: FREQ$ ( hhz -- c-addr u )   \ a frequency (in 100 Hz) in kHz below 30 MHz, else MHz
  <$ DUP 300000 < IF DUP 10 / N>$ $+ 10 MOD ?DUP IF [CHAR] . $C+ N>$ $+ THEN S"  kHz" $+
  ELSE 10000 /MOD N>$ $+ [CHAR] . $C+ 10 / 3 N>$0 $+ S"  MHz" $+ THEN $> ;
: MODE-FOR ( hhz bit -- mode | -1 )   \ what a class may send at a frequency
  {: f bit :}
  #SEGS 0 DO I SEG@ >R >R  f -ROT WITHIN  R> bit AND 0<> AND IF R> UNLOOP EXIT THEN R> DROP LOOP -1 ;
: BAND-OF ( hhz -- i | -1 )
  #BANDS 0 DO DUP I BAND 2DROP 1+ WITHIN IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;
: OVERLAP? ( lo hi a b -- flag )  {: lo hi a b :} a hi < b lo > AND ;
: WHO$ ( i -- c-addr u )   \ the classes that may use any of a band
  BAND 2DROP 0 {: lo hi bits :}
  #SEGS 0 DO lo hi I SEG@ DROP >R OVERLAP? IF bits R@ OR TO bits THEN R> DROP LOOP
  <$ bits CL-T AND IF S" T " $+ THEN bits CL-G AND IF S" G " $+ THEN bits CL-A AND IF S" A " $+ THEN
  bits CL-E AND IF S" E" $+ THEN $> ;

\ ---------------------------------------------------------------- the screens

CL-E VALUE MY-CLASS
: SAVE-CLASS ( -- )
  S" apps/radio/bands.cfg" W/O CREATE-FILE IF DROP EXIT THEN
  MY-CLASS N>$ 2 PICK WRITE-LINE DROP CLOSE-FILE DROP ;
CREATE CLASS-LN 20 ALLOT
: LOAD-CLASS ( -- )
  S" apps/radio/bands.cfg" R/O OPEN-FILE IF DROP EXIT THEN
  CLASS-LN 16 2 PICK READ-LINE 2DROP CLASS-LN SWAP 0 0 2SWAP >NUMBER 2DROP D>S
  DUP 1 9 WITHIN IF TO MY-CLASS ELSE DROP THEN CLOSE-FILE DROP ;
: BAND-ROW ( ix row -- )
  {: ix row :}
  $CLEAR ix BAND 2SWAP 2>R $+ 8 $PAD 2R> SWAP FREQ$ $+ S"  - " $+ FREQ$ $+ 38 $PAD ix WHO$ $+
  0 row 53 $AT-FIELD ;
FVALUES X0 XS
0 VALUE MARK
: X-OF ( hhz -- x )  S>F X0 F- XS F* F>S 10 + ;
: DRAW-SEG ( lo hi row i -- )   \ part i of the plan on a class's bar, if it is in the band
  SEG@ {: lo hi row a b c m :}
  c row CLASS-BIT AND 0=  a hi < 0= OR  b lo > 0= OR IF EXIT THEN
  m MODE-COLOR COLOR  a lo MAX X-OF row 36 * 38 +  b hi MIN X-OF a lo MAX X-OF - 1 MAX 20 FILL-RECT
  BLACK COLOR  a lo MAX X-OF row 36 * 38 + 1 20 FILL-RECT ;
: CHART ( ix -- )   \ a band: a bar for each class, coloured by mode
  DUP BAND 2>R {: ix lo hi :}
  BLACK FILL-SCREEN  $CLEAR 2R> $+ S" : " $+ lo FREQ$ $+ S"  to " $+ hi FREQ$ $+ $@ TITLE-BAR
  lo S>F TO X0  300E0 hi lo - S>F F/ TO XS
  4 0 DO
    I CLASS-BIT MY-CLASS = IF YELLOW ELSE LIGHT-GRAY THEN COLOR
    0 I 3 * 2 + I CLASS-BIT CLASS$ AT-TEXT
    DARK-GRAY COLOR  10 I 36 * 38 + 300 20 FILL-RECT
    #SEGS 0 DO lo hi J I DRAW-SEG LOOP
  LOOP
  MARK lo hi 1+ WITHIN IF RED COLOR MARK X-OF 34 2 146 FILL-RECT THEN
  WHITE COLOR  10 182 lo FREQ$ XY-TEXT  hi FREQ$ 310 OVER 6 * - 182 2SWAP XY-TEXT
  CYAN COLOR 0 17 S" CW" AT-TEXT  BLUE COLOR 4 17 S" CW, data" AT-TEXT
  ORANGE COLOR 14 17 S" phone" AT-TEXT  GREEN COLOR 21 17 S" all modes" AT-TEXT
  PURPLE COLOR 32 17 S" data" AT-TEXT
  LIGHT-GRAY COLOR 0 19 ix BAND-NOTE 53 MIN AT-TEXT
  0 20 S" CW may be sent anywhere a class may transmit." AT-TEXT
  MARK lo hi 1+ WITHIN IF
    WHITE COLOR 0 22 <$ MARK FREQ$ $+ S" : " $+ MY-CLASS CLASS$ $+ S"  may use " $+
      MARK MY-CLASS MODE-FOR DUP 0< IF DROP S" nothing" ELSE MODE$ THEN $+ $> 53 MIN AT-TEXT
  THEN
  S" Left/Right another band, C class, Esc back" KEY-BAR ;
: SHOW-BAND ( i -- )
  BEGIN DUP CHART
    GETKEY CASE
      K-LEFT OF 1- 0 MAX ENDOF   K-RIGHT OF 1+ #BANDS 1- MIN ENDOF
      [CHAR] c OF MY-CLASS 2* DUP 16 = IF DROP 1 THEN TO MY-CLASS ENDOF
      [CHAR] C OF MY-CLASS 2* DUP 16 = IF DROP 1 THEN TO MY-CLASS ENDOF
      K-ESC OF DROP EXIT ENDOF
    ENDCASE
  AGAIN ;
: FIND-FREQ ( -- i | -1 )   \ a frequency typed in MHz: its band, marked
  S" A frequency, in MHz (such as 14.074):" ASK-LINE 0= IF 2DROP -1 EXIT THEN
  TRIM >FLOAT 0= IF -1 EXIT THEN  1E4 F* FROUND F>S DUP TO MARK
  BAND-OF DUP 0< IF S" That is in no amateur band -- any key" NOTE-BAR GETKEY DROP THEN ;
: BANDS-HELP ( -- )
  S" Band plan" TEXT-PAGE
  S" The US amateur bands (ITU Region 2), with what each" PAGE-LINE
  S" licence class may do in each part of them, from the" PAGE-LINE
  S" FCC's rules (47 CFR 97.301, 97.305 and 97.313) as" PAGE-LINE
  S" they stood in 2026. Rules change: check the FCC's" PAGE-LINE
  S" own text before you rely on an edge." PAGE-LINE  S" " PAGE-LINE
  S" T  Technician (and Novice)    G  General" PAGE-LINE
  S" A  Advanced                   E  Amateur Extra" PAGE-LINE  S" " PAGE-LINE
  S" Enter shows a band's chart: a bar for each class," PAGE-LINE
  S" coloured by what may be sent. F finds a frequency" PAGE-LINE
  S" and marks it. C chooses your class, saved for next" PAGE-LINE
  S" time. The bands above 23 cm are open to all classes." PAGE-LINE
  WAIT-PAGE ;
: BANDS ( -- )
  APP-SCREEN  LOAD-CLASS  -1 TO MARK  0 {: cur :}
  BEGIN
    BLACK FILL-SCREEN  S" Band plan (US)" TITLE-BAR
    LIGHT-GRAY COLOR  0 1 S" Band    From - to                       Who may use it" AT-TEXT
    GRAY COLOR 0 21 <$ S" Your class: " $+ MY-CLASS CLASS$ $+ S"  (C changes it)" $+ $> AT-TEXT
    S" Enter chart, F frequency, C class, F1 help, Esc" KEY-BAR
    2 TO LIST-ROW 18 TO LIST-ROWS
    #BANDS cur ['] BAND-ROW LIST-PICK SWAP TO cur
    1 TO LIST-ROW 23 TO LIST-ROWS
    CASE
      K-ENTER OF -1 TO MARK cur SHOW-BAND ENDOF
      [CHAR] f OF FIND-FREQ DUP 0< 0= IF DUP TO cur SHOW-BAND ELSE DROP THEN ENDOF
      [CHAR] F OF FIND-FREQ DUP 0< 0= IF DUP TO cur SHOW-BAND ELSE DROP THEN ENDOF
      [CHAR] c OF MY-CLASS 2* DUP 16 = IF DROP 1 THEN TO MY-CLASS SAVE-CLASS ENDOF
      [CHAR] C OF MY-CLASS 2* DUP 16 = IF DROP 1 THEN TO MY-CLASS SAVE-CLASS ENDOF
      K-F1 OF BANDS-HELP ENDOF
      K-ESC OF SAVE-CLASS END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
