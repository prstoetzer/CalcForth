\ filter.fs -- LC filters: low-pass, high-pass and band-pass ladders with
\ a Butterworth or Chebyshev response, their parts for a cutoff and an
\ impedance, and a plot of the loss.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/filter.fs  then  FILTER

REQUIRE apps/lib/form.fs
DECIMAL

1 CONSTANT F-KIND  2 CONSTANT F-RESP  3 CONSTANT F-RIP  4 CONSTANT F-ORD
5 CONSTANT F-TOP  6 CONSTANT F-F1  7 CONSTANT F-F2  8 CONSTANT F-Z
9 CONSTANT F-OCT  10 CONSTANT F-LOAD

: KIND-NAME ( i -- c-addr u )
  CASE 0 OF S" low-pass" ENDOF 1 OF S" high-pass" ENDOF S" band-pass" ROT ENDCASE ;
: RESP-NAME ( i -- c-addr u )  IF S" Chebyshev" ELSE S" Butterworth" THEN ;
: TOP-NAME ( i -- c-addr u )  IF S" in series (T)" ELSE S" across (pi)" THEN ;
: KIND ( -- 0..2 )  F-KIND CHOICE ;
: CHEBY? ( -- flag )  F-RESP CHOICE 1 = ;
: ORDER ( -- n )  F-ORD SET? IF F-ORD VAL F>S 1 MAX 9 MIN ELSE 5 THEN ;

\ ---------------------------------------------------------------- the prototype

CREATE G 11 FLOATS ALLOT       \ g0 ... g(n+1), for a 1 ohm, 1 rad/s low-pass
: G@ ( k -- ) ( F: -- g )  FLOATS G + F@ ;
: G! ( k -- ) ( F: g -- )  FLOATS G + F! ;
FVALUES BETA GAMMA
: COTH ( F: x -- y )  FDUP FCOSH FSWAP FSINH F/ ;
: AK ( k n -- ) ( F: -- a )  >R 2* 1- S>F PI F* R> 2* S>F F/ FSIN ;
: BK ( k n -- ) ( F: -- b )  >R S>F PI F* R> S>F F/ FSIN FSQUARE GAMMA FSQUARE F+ ;
: PROTOTYPE ( n -- )
  {: n :}
  1E0 0 G!
  CHEBY? 0= IF
    n 1+ 1 DO I n AK 2E0 F* I G! LOOP  1E0 n 1+ G! EXIT
  THEN
  F-RIP SET? IF F-RIP VAL ELSE 0.1E0 THEN 0.001E0 FMAX
  40E0 10E0 FLN F/ F/ COTH FLN TO BETA
  BETA 2E0 F/ n S>F F/ FSINH TO GAMMA
  1 n AK 2E0 F* GAMMA F/ 1 G!
  n 1+ 2 ?DO
    I 1- n AK I n AK F* 4E0 F*  I 1- n BK I 1- G@ F* F/ I G!
  LOOP
  n 1 AND IF 1E0 ELSE BETA 4E0 F/ COTH FSQUARE THEN n 1+ G! ;

\ ---------------------------------------------------------------- the parts

: SHUNT? ( k -- flag )   \ is part k across the line? (from 1)
  1 AND 0<>  F-TOP CHOICE 0= = ;
FVALUES W0 DW WC ZZ
: SETUP ( -- flag )   \ the frequencies in radians a second; false if they will not do
  F-Z SET? IF F-Z VAL ELSE 50E0 THEN TO ZZ
  F-F1 SET? 0= F-F1 VAL F0> 0= OR IF FALSE EXIT THEN
  F-F1 VAL TWOPI F* TO WC
  KIND 2 = IF
    F-F2 SET? 0= IF FALSE EXIT THEN  F-F2 VAL F-F1 VAL F> 0= IF FALSE EXIT THEN
    F-F1 VAL F-F2 VAL F* FSQRT TWOPI F* TO W0  F-F2 VAL F-F1 VAL F- TWOPI F* TO DW
  THEN TRUE ;
\ Part k: its inductance and capacitance (0 for none)
FVALUES GG
: PART ( k -- ) ( F: -- henries farads )
  DUP G@ TO GG  SHUNT? {: sh :}
  KIND CASE
    0 OF sh IF 0E0  GG WC F/ ZZ F/ ELSE GG ZZ F* WC F/ 0E0 THEN ENDOF
    1 OF sh IF ZZ WC F/ GG F/ 0E0 ELSE 0E0  WC GG F* ZZ F* 1/F THEN ENDOF
    DROP
    sh IF DW ZZ F* W0 FSQUARE F/ GG F/   GG DW F/ ZZ F/
    ELSE GG ZZ F* DW F/   DW W0 FSQUARE F/ GG F/ ZZ F/ THEN 0
  ENDCASE ;
: LOAD-R ( F: -- ohms )   \ what the far end should be: Z, but not for an even Chebyshev
  ORDER 1+ G@  ORDER SHUNT? IF ZZ F* ELSE ZZ FSWAP F/ THEN ;

\ ---------------------------------------------------------------- the loss

\ The chain matrix [A B; C D] from the source to the load, as complex numbers
FVALUES MAR MAI MBR MBI MCR MCI MDR MDI XX OM RL
: SERIES ( F: x -- )   \ times [1 jx; 0 1]
  TO XX  MAI XX F* FNEGATE MBR F+ TO MBR  MAR XX F* MBI F+ TO MBI
         MCI XX F* FNEGATE MDR F+ TO MDR  MCR XX F* MDI F+ TO MDI ;
: ACROSS ( F: b -- )   \ times [1 0; jb 1]
  TO XX  MBI XX F* FNEGATE MAR F+ TO MAR  MBR XX F* MAI F+ TO MAI
         MDI XX F* FNEGATE MCR F+ TO MCR  MDR XX F* MCI F+ TO MCI ;
: LOSS ( F: hz -- db )   \ the transducer loss at a frequency, in dB
  TWOPI F* TO OM  LOAD-R TO RL
  1E0 TO MAR 0E0 TO MAI 0E0 TO MBR 0E0 TO MBI 0E0 TO MCR 0E0 TO MCI 1E0 TO MDR 0E0 TO MDI
  ORDER 1+ 1 DO
    I PART                                         ( F: L C )
    I SHUNT? IF OM F* FSWAP FDUP F0> IF OM F* 1/F F- ELSE FDROP THEN ACROSS
    ELSE FSWAP OM F* FSWAP FDUP F0> IF OM F* 1/F F- ELSE FDROP THEN SERIES THEN
  LOOP
  MAR RL F* MBR F+ MCR ZZ F* RL F* F+ MDR ZZ F* F+ FSQUARE
  MAI RL F* MBI F+ MCI ZZ F* RL F* F+ MDI ZZ F* F+ FSQUARE F+
  4E0 ZZ F* RL F* FSWAP F/ FLOG -10E0 F* ;

\ ---------------------------------------------------------------- working out

: FILTER-WORK ( -- )
  ORDER PROTOTYPE
  KIND 2 = IF S" Low edge" ELSE S" Cutoff frequency" THEN F-F1 LABEL!
  KIND 2 = IF S" High edge" ELSE S" (band-pass only)" THEN F-F2 LABEL!
  CHEBY? IF S" Ripple" ELSE S" (Chebyshev only)" THEN F-RIP LABEL!
  KIND CASE 0 OF S" Loss at 2 x cutoff" ENDOF 1 OF S" Loss at cutoff / 2" ENDOF
    S" Loss at 2 x high edge" ROT ENDCASE F-OCT LABEL!
  SETUP 0= IF
    F-OCT NO-RESULT F-LOAD NO-RESULT
    KIND 2 = IF S" Type the band's edges, the high one above" ELSE S" Type the cutoff frequency" THEN
    SHEET-NOTE EXIT
  THEN
  KIND CASE 0 OF F-F1 VAL 2E0 F* ENDOF 1 OF F-F1 VAL 2E0 F/ ENDOF F-F2 VAL 2E0 F* SWAP ENDCASE
  LOSS F-OCT RESULT
  LOAD-R F-LOAD RESULT
  CHEBY? ORDER 1 AND 0= AND IF S" An even Chebyshev needs the load shown" SHEET-NOTE THEN ;

: PART-LINE ( k row -- )
  {: k row :}
  k PART                                            ( F: L C )
  $CLEAR BL $C+ k N>$ $+ BL $C+  k SHUNT? IF S" across   " ELSE S" in series" THEN $+
  FSWAP FDUP F0> IF S"    L " $+ 4 ENG$ $+ S" H" $+ ELSE FDROP THEN
  FDUP F0> IF S"    C " $+ 4 ENG$ $+ S" F" $+ ELSE FDROP THEN
  WHITE COLOR BLACK TEXT-BG !  0 row 53 $AT-FIELD ;
: DRAW-PARTS ( -- )
  BLACK TEXT-BG !  13 22 CLEAR-ROWS
  SETUP 0= IF EXIT THEN
  YELLOW COLOR 0 13 S" The parts from the source end (P: plot)" AT-TEXT
  ORDER 1+ 1 DO I I 13 + PART-LINE LOOP ;

\ ---------------------------------------------------------------- the plot

30 CONSTANT GX   16 CONSTANT GY   288 CONSTANT GW   256 CONSTANT GH   80 CONSTANT DB-RANGE
FVALUES FLO FHI
: F>GX ( F: hz -- ) ( -- x )  FHI FLO F/ FLN FSWAP FLO F/ FLN FSWAP F/ GW S>F F* F>S GX + ;
: LOSS-PLOT ( -- )
  {: | ox oy :}
  BLACK FILL-SCREEN BLACK TEXT-BG !
  $CLEAR ORDER N>$ $+ S" -part " $+ F-RESP CHOICE RESP-NAME $+ BL $C+ KIND KIND-NAME $+ $@ TITLE-BAR
  KIND 2 = IF F-F1 VAL 2E0 F/ TO FLO  F-F2 VAL 2E0 F* TO FHI
  ELSE F-F1 VAL 10E0 F/ TO FLO  F-F1 VAL 10E0 F* TO FHI THEN
  DB-RANGE 1+ 0 DO                                  \ every 10 dB
    DARK-GRAY COLOR  GX GY GH I * DB-RANGE / + GX GW + OVER LINE
    LIGHT-GRAY COLOR  0 GY GH I * DB-RANGE / + 6 - <$ I N>$ $+ $> XY-TEXT
  10 +LOOP
  CYAN COLOR
  F-F1 VAL F>GX DUP GY SWAP GY GH + LINE
  KIND 2 = IF F-F2 VAL F>GX DUP GY SWAP GY GH + LINE THEN
  YELLOW COLOR
  GW 1+ 0 DO
    FHI FLO F/ FLN I S>F F* GW S>F F/ FEXP FLO F* LOSS
    DB-RANGE S>F FMIN 0E0 FMAX GH S>F F* DB-RANGE S>F F/ F>S GY +   ( y )
    I GX + SWAP  I IF 2DUP ox oy LINE THEN  TO oy TO ox
  LOOP
  LIGHT-GRAY COLOR
  GX GY GH + 2 + <$ FLO 3 ENG$ $+ S" Hz" $+ $> XY-TEXT
  <$ FHI 3 ENG$ $+ S" Hz" $+ $> DUP 6 * GX GW + SWAP - GY GH + 2 + 2SWAP XY-TEXT
  GX 2 + GY 2 + S" dB" XY-TEXT
  S" Loss in dB; cyan: the cutoff. Any key: back" KEY-BAR  GETKEY DROP ;

: FILTER-KEY ( key -- key | 0 )
  DUP [CHAR] p = OVER [CHAR] P = OR IF DROP SETUP IF LOSS-PLOT THEN DRAW-SHEET 0 THEN ;

: FILTER-HELP ( -- )
  S" LC filters" TEXT-PAGE
  S" Ladders of coils and capacitors between equal" PAGE-LINE
  S" source and load impedances (an even-order" PAGE-LINE
  S" Chebyshev wants the load shown)." PAGE-LINE  S" " PAGE-LINE
  S" Butterworth: flat, 3 dB down at the cutoff." PAGE-LINE
  S" Chebyshev: steeper, with ripple in the pass band;" PAGE-LINE
  S" the cutoff is where the loss leaves the ripple." PAGE-LINE
  S" The first part can be across the line (pi) or in" PAGE-LINE
  S" series (T); pi needs fewer coils in a low-pass." PAGE-LINE  S" " PAGE-LINE
  S" A band-pass turns each part into a tuned pair:" PAGE-LINE
  S" across, L and C in parallel; in series, L and C" PAGE-LINE
  S" in series. Edges far apart give odd values." PAGE-LINE  S" " PAGE-LINE
  S" P plots the loss. Use the nearest standard" PAGE-LINE
  S" values; the plot shows the design, not the parts." PAGE-LINE
  WAIT-PAGE ;

: FILTER-SHEET ( -- )   \ the sheet, with its first values
  S" LC filters" NEW-SHEET
  S" The filter" HEAD-ROW
  S" Kind" ['] KIND-NAME 3 CHOICE-ROW
  S" Response" ['] RESP-NAME 2 CHOICE-ROW
  S" Ripple" S" dB" 3 PLAIN IN-ROW
  S" Parts, 1 to 9" 0 0 0 DEC IN-ROW
  S" First part" ['] TOP-NAME 2 CHOICE-ROW
  S" Cutoff frequency" S" Hz" 5 SIG IN-ROW
  S" High edge" S" Hz" 5 SIG IN-ROW
  S" Impedance" OHM$ 4 SIG IN-ROW
  S" Loss at 2 x cutoff" S" dB" 1 DEC OUT-ROW
  S" Load" OHM$ 4 SIG OUT-ROW
  1 F-RESP CHOICE!  0.1E0 F-RIP PRESET  5E0 F-ORD PRESET
  7.3E6 F-F1 PRESET  7.4E6 F-F2 PRESET  50E0 F-Z PRESET ;
: FILTER ( -- )
  FILTER-SHEET
  ['] DRAW-PARTS IS SHEET-DRAW
  ['] FILTER-KEY IS SHEET-KEY
  ['] FILTER-HELP IS SHEET-HELP
  ['] FILTER-WORK RUN-SHEET ;
