\ scope.fs -- an oscilloscope, a spectrum and a CW decoder, from the ADC on
\ GP28 (the PicoCalc's free analogue pin; 0 to 3.3 V, so a signal needs a
\ bias of 1.65 V and a capacitor to come in). The ADC fills a buffer by DMA
\ (ADC-CAPTURE) at up to 500,000 samples a second.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/scope.fs  then  SCOPE
\
\ W the wave, S the spectrum, C the CW decoder. Left and Right change the
\ rate, Up and Down the height of the wave (or, decoding CW, the tone's
\ pitch); Space holds the picture; T the trigger; Esc leaves.
\ The CW decoder listens at 8,000 samples a second for the tone (700 Hz,
\ or the strongest in the spectrum when C is pressed there), follows the
\ sender's speed, and writes what it hears.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/morse.fs
DECIMAL
[UNDEFINED] ADC-CAPTURE [IF] .( The scope needs CalcForth 1.3's firmware ) CR ABORT [THEN]

2 CONSTANT CHANNEL                  \ ADC2, GP28
640 CONSTANT #BUF   CREATE BUF #BUF 2* ALLOT
CREATE RATES  1000 , 2000 , 5000 , 10000 , 20000 , 50000 , 100000 , 200000 , 500000 ,
9 CONSTANT #RATES   3 VALUE RATE#
: RATE ( -- n )  RATES RATE# CELLS + @ ;
: SAMPLE ( i -- n )  2* BUF + W@ ;
0 VALUE MODE        \ 0 the wave, 1 the spectrum, 2 CW
1 VALUE ZOOM   TRUE VALUE TRIGGER?   FALSE VALUE HOLD?
16 CONSTANT TOP   240 CONSTANT HIGH   256 CONSTANT BOTTOM     \ the picture: 320 by 240 from y 16

: CAPTURE ( n -- ior )  BUF SWAP CHANNEL RATE ADC-CAPTURE ;
: RATE$ ( n -- c-addr u )   \ 10 kS/s
  <$ DUP 1000 < IF N>$ $+ S"  S/s" ELSE 1000 / N>$ $+ S"  kS/s" THEN $+ $> ;
: MV$ ( raw -- c-addr u )  3300 4095 */ <$ DUP 1000 / N>$ $+ [CHAR] . $C+ 1000 MOD 3 N>$0 $+ S"  V" $+ $> ;
: GRID ( -- )
  BLACK COLOR 0 TOP 320 HIGH FILL-RECT  DARK-GRAY COLOR
  9 1 DO I 40 * TOP I 40 * BOTTOM 1- LINE LOOP
  6 1 DO 0 TOP I 40 * + 319 TOP I 40 * + LINE LOOP ;
: INFO ( c-addr u -- )  BLACK TEXT-BG ! CYAN COLOR 0 22 2SWAP 53 AT-FIELD ;
: BAR ( -- )
  MODE CASE
    0 OF S" W S C  Left/Right rate  Up/Down height  T  Space  Esc" ENDOF
    1 OF S" W S C  Left/Right rate  Space hold  Esc" ENDOF
    S" W S  Up/Down pitch  Bksp clear  Space hold  Esc" ROT
  ENDCASE KEY-BAR ;
: HEAD ( -- )
  <$ S" Scope  GP28  " $+ MODE 2 = IF S" 8 kS/s  CW" $+ ELSE RATE RATE$ $+ THEN
    MODE 0= IF S"   wave" $+ TRIGGER? IF S"   trigger" $+ THEN THEN
    MODE 1 = IF S"   spectrum" $+ THEN  HOLD? IF S"   held" $+ THEN $> TITLE-BAR ;

\ ---------------------------------------------------------------- the wave
0 VALUE LO   0 VALUE HI   0 VALUE MID
: RANGE ( n -- )   \ the lowest and highest of the first n samples
  4095 TO LO  0 TO HI  0 ?DO I SAMPLE DUP LO MIN TO LO  HI MAX TO HI LOOP  LO HI + 2/ TO MID ;
: START ( -- i )   \ where the trace starts: a rising edge through the middle, if there is one
  TRIGGER? 0= IF 0 EXIT THEN
  HI LO - 16 < IF 0 EXIT THEN
  320 1 DO I 1- SAMPLE MID < I SAMPLE MID < 0= AND IF I UNLOOP EXIT THEN LOOP 0 ;
: Y ( raw -- y )   \ on the picture, ZOOM times taller round the middle
  MID - ZOOM * 2048 + HIGH 4096 */ BOTTOM 1- SWAP - TOP MAX BOTTOM 1- MIN ;
: CROSSINGS ( -- n )   \ rising edges in the whole capture
  0  #BUF 1 DO I 1- SAMPLE MID < I SAMPLE MID < 0= AND IF 1+ THEN LOOP ;
: WAVE ( -- )
  #BUF CAPTURE ?DUP IF <$ S" The ADC could not run: error " $+ N>$ $+ $> INFO EXIT THEN
  #BUF RANGE  GRID  YELLOW COLOR
  START {: s :}  319 0 DO I s + SAMPLE Y I SWAP  I 1+ s + SAMPLE Y I 1+ SWAP LINE LOOP
  <$ S" min " $+ LO MV$ $+ S"   max " $+ HI MV$ $+
    CROSSINGS ?DUP IF S"   " $+ RATE #BUF */ N>$ $+ S"  Hz" $+ THEN $> INFO ;

\ ---------------------------------------------------------------- the spectrum
256 CONSTANT #FFT
CREATE RE #FFT FLOATS ALLOT   CREATE IM #FFT FLOATS ALLOT
CREATE COSS #FFT 2/ FLOATS ALLOT   CREATE SINS #FFT 2/ FLOATS ALLOT
: RE! ( F: r -- ) ( i -- )  FLOATS RE + F! ;   : RE@ ( i -- ) ( F: -- r )  FLOATS RE + F@ ;
: IM! ( F: r -- ) ( i -- )  FLOATS IM + F! ;   : IM@ ( i -- ) ( F: -- r )  FLOATS IM + F@ ;
: TWIDDLES ( -- )
  #FFT 2/ 0 DO
    I S>F 2E0 F* PI F* #FFT S>F F/ FDUP FCOS I FLOATS COSS + F!  FSIN FNEGATE I FLOATS SINS + F!
  LOOP ;
TWIDDLES
: BITREV ( i -- j )  0 SWAP 8 0 DO DUP 1 AND ROT 2* OR SWAP 2/ LOOP DROP ;
: SWAP-RE-IM ( i j -- )   \ two places of the arrays exchanged
  2DUP 2DUP RE@ RE@ RE! RE!  2DUP IM@ IM@ IM! IM! ;
0 VALUE F-SIZE   0 VALUE F-HALF   0 VALUE F-K   0 VALUE F-A   0 VALUE F-B
: BUTTERFLY ( -- )   \ places F-A and F-B, with twiddle F-K
  F-B RE@ F-K FLOATS COSS + F@ F*  F-B IM@ F-K FLOATS SINS + F@ F*  F-     ( F: tr )
  F-B RE@ F-K FLOATS SINS + F@ F*  F-B IM@ F-K FLOATS COSS + F@ F*  F+     ( F: tr ti )
  F-A IM@ FOVER F- F-B IM!  F-A IM@ F+ F-A IM!
  F-A RE@ FOVER F- F-B RE!  F-A RE@ F+ F-A RE! ;
: FFT ( -- )   \ in place, radix 2
  #FFT 0 DO I BITREV DUP I > IF I SWAP SWAP-RE-IM ELSE DROP THEN LOOP
  2 TO F-SIZE
  BEGIN F-SIZE #FFT 1+ < WHILE
    F-SIZE 2/ TO F-HALF
    #FFT 0 DO
      F-HALF 0 DO  I #FFT F-SIZE / * TO F-K  J I + TO F-A  F-A F-HALF + TO F-B  BUTTERFLY  LOOP
    F-SIZE +LOOP
    F-SIZE 2* TO F-SIZE
  REPEAT ;
CREATE HANN #FFT FLOATS ALLOT
: WINDOW ( -- )  #FFT 0 DO I S>F 2E0 F* PI F* #FFT 1- S>F F/ FCOS 1E0 FSWAP F- 0.5E0 F* I FLOATS HANN + F! LOOP ;
WINDOW
0 VALUE PEAK   0E0 FVALUE BEST   0 VALUE BAR-H
: SPECTRUM ( -- )
  #FFT CAPTURE ?DUP IF <$ S" The ADC could not run: error " $+ N>$ $+ $> INFO EXIT THEN
  0 #FFT 0 DO I SAMPLE + LOOP #FFT /                     ( mean )
  #FFT 0 DO  I SAMPLE OVER - S>F I FLOATS HANN + F@ F*  I RE!  0E0 I IM!  LOOP DROP
  FFT  GRID  0 TO PEAK  0E0 TO BEST
  #FFT 2/ 1 DO
    I RE@ FDUP F* I IM@ FDUP F* F+ 1E0 F+ FLOG 10E0 F*         ( F: dB, 0 to about 100 )
    FDUP BEST F> IF FDUP TO BEST I TO PEAK THEN
    HIGH S>F F* 100E0 F/ F>S 0 MAX HIGH MIN TO BAR-H
    GREEN COLOR  I 2* 32 + BOTTOM BAR-H - 2 BAR-H FILL-RECT
  LOOP
  PEAK IF <$ S" peak " $+ PEAK RATE #FFT */ N>$ $+ S"  Hz  " $+ BEST F>S N>$ $+ S"  dB" $+ $> ELSE S" no tone" THEN INFO ;

\ ---------------------------------------------------------------- the CW decoder
\ Blocks of 10 ms (80 samples at 8,000 a second); the tone's strength in
\ each by Goertzel's method; marks and spaces counted in blocks; a dit is
\ the length of the short marks, followed as the sender speeds up or slows.
700 VALUE TONE   80 CONSTANT #BLOCK
0 VALUE COEFF                         \ 2 cos(2 pi f / 8000), 14 bits after the point
: TUNE ( -- )  TONE S>F 2E0 F* PI F* 8000E0 F/ FCOS 2E0 F* 16384E0 F* F>S TO COEFF ;
: GOERTZEL ( start -- power )   \ the tone's strength in the block from sample start
  0 0 {: start s1 s2 :}
  #BLOCK 0 DO
    start I + SAMPLE 2048 - 4 ARSHIFT  COEFF s1 * 14 ARSHIFT + s2 -   s1 TO s2  TO s1   \ +-128, so the sums fit 32 bits
  LOOP
  s1 DUP * s2 DUP * + s1 COEFF * 14 ARSHIFT s2 * - 0 MAX ;
0 VALUE SIG   0 VALUE NOISE   FALSE VALUE ON?   0 VALUE RUN   1 VALUE CODE
48 VALUE DIT8   FALSE VALUE ENDED       \ a dit's length in eighths of a block; the space has been dealt with
CREATE HEARD 400 ALLOT   0 VALUE #HEARD
: HEAR ( char -- )   \ a character decoded
  #HEARD 400 = IF HEARD 100 + HEARD 300 MOVE 300 TO #HEARD THEN
  HEARD #HEARD + C!  #HEARD 1+ TO #HEARD ;
: LETTER ( -- )   \ the elements so far, as a character
  CODE 1 > IF CODE CODE>CHAR ?DUP 0= IF [CHAR] * THEN HEAR THEN  1 TO CODE ;
: MARK ( blocks -- )   \ a mark has ended
  8 * DUP DIT8 2* < IF                               \ a dit
    CODE 2* TO CODE  DIT8 3 * + 4 / 4 MAX TO DIT8
  ELSE CODE 2* 1+ TO CODE  3 / DIT8 3 * + 4 / 4 MAX TO DIT8 THEN   \ a dah, three dits long
  CODE 255 > IF 1 TO CODE THEN ;
: GAP ( blocks -- )   \ a space has ended (or is still going on)
  8 * DUP DIT8 2* < 0= IF LETTER THEN
  DIT8 5 * < 0= IF #HEARD IF HEARD #HEARD + 1- C@ BL <> IF BL HEAR THEN THEN THEN ;
: LEVEL ( power -- )   \ the next block: on or off, and the lengths of marks and spaces
  NOISE 0= IF DUP 1 MAX TO NOISE THEN                   \ the first block sets the noise's level
  DUP NOISE 8 * >  OVER SIG 4 / > AND {: p on :}        \ well above the noise, and near the tone's level
  on IF p SIG 3 * + 4 / TO SIG ELSE p NOISE 7 * + 8 / 1 MAX TO NOISE THEN
  on ON? = IF RUN 1+ TO RUN
    on 0= ENDED 0= AND RUN 8 * DIT8 7 * > AND IF RUN GAP TRUE TO ENDED THEN   \ a long space ends the word at once
    EXIT THEN
  ON? IF RUN MARK ELSE ENDED 0= IF RUN GAP THEN THEN
  on TO ON?  1 TO RUN  FALSE TO ENDED ;
: LISTEN ( blocks -- )   \ that many blocks taken in and decoded
  0 ?DO
    #BLOCK 2* BUF SWAP CHANNEL 8000 ADC-CAPTURE IF UNLOOP EXIT THEN
    0 GOERTZEL LEVEL  #BLOCK GOERTZEL LEVEL
  2 +LOOP ;
: WPM ( -- n )  960 DIT8 / ;
: CW-SHOW ( -- )
  TOP 12 / 1+ 20 CLEAR-ROWS  BLACK TEXT-BG !  WHITE COLOR   \ (CLEAR-ROWS leaves the colour black)
  HEARD #HEARD  2 {: a u row :}
  BEGIN u WHILE a u 52 MIN 0 row 2SWAP 53 AT-FIELD  a u  u 52 MIN /STRING TO u TO a  row 1+ TO row REPEAT
  <$ S" tone " $+ TONE N>$ $+ S"  Hz  " $+ WPM N>$ $+ S"  wpm  " $+ ON? IF S" on" ELSE S" off" THEN $+ $> INFO ;
: CW-START ( -- )  TUNE  0 TO SIG  0 TO NOISE  FALSE TO ON?  0 TO RUN  1 TO CODE  FALSE TO ENDED ;

\ ---------------------------------------------------------------- the keys
: SCOPE-KEY ( key -- done? )
  CASE
    K-ESC OF TRUE EXIT ENDOF
    [CHAR] w OF 0 TO MODE ENDOF   [CHAR] W OF 0 TO MODE ENDOF
    [CHAR] s OF 1 TO MODE ENDOF   [CHAR] S OF 1 TO MODE ENDOF
    [CHAR] c OF MODE 1 = PEAK AND IF PEAK RATE #FFT */ 300 MAX 2000 MIN TO TONE THEN 2 TO MODE CW-START ENDOF
    [CHAR] C OF MODE 1 = PEAK AND IF PEAK RATE #FFT */ 300 MAX 2000 MIN TO TONE THEN 2 TO MODE CW-START ENDOF
    [CHAR] t OF TRIGGER? 0= TO TRIGGER? ENDOF   [CHAR] T OF TRIGGER? 0= TO TRIGGER? ENDOF
    BL OF HOLD? 0= TO HOLD? ENDOF
    K-LEFT OF RATE# 1- 0 MAX TO RATE# ENDOF
    K-RIGHT OF RATE# 1+ #RATES 1- MIN TO RATE# ENDOF
    K-UP OF MODE 2 = IF TONE 10 + 2000 MIN TO TONE TUNE ELSE ZOOM 2* 8 MIN TO ZOOM THEN ENDOF
    K-DOWN OF MODE 2 = IF TONE 10 - 300 MAX TO TONE TUNE ELSE ZOOM 2/ 1 MAX TO ZOOM THEN ENDOF
    K-BS OF 0 TO #HEARD ENDOF
  ENDCASE FALSE ;
: SCOPE ( -- )
  APP-SCREEN BLACK FILL-SCREEN
  BEGIN
    HEAD BAR
    HOLD? 0= IF MODE CASE 0 OF WAVE ENDOF 1 OF SPECTRUM ENDOF 2 OF 20 LISTEN CW-SHOW ENDOF ENDCASE THEN
    HOLD? IF 50 MS THEN
    INKEY ?DUP IF SCOPE-KEY IF END-APP-SCREEN EXIT THEN BLACK FILL-SCREEN THEN
  AGAIN ;
