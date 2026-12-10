\ swr.fs -- SWR and feed lines: SWR, reflection coefficient, return loss
\ and mismatch loss from any one of them or from a load impedance; and a
\ feed line's loss, with the extra loss the SWR brings.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/swr.fs  then  SWR

REQUIRE apps/lib/form.fs
DECIMAL

1 CONSTANT S-SWR   2 CONSTANT S-GAM   3 CONSTANT S-RL   4 CONSTANT S-ML   5 CONSTANT S-REF
6 CONSTANT S-Z0    7 CONSTANT S-R     8 CONSTANT S-X
11 CONSTANT S-CAB  12 CONSTANT S-F    13 CONSTANT S-LEN 14 CONSTANT S-LOSS
15 CONSTANT S-TOTAL 16 CONSTANT S-TXSWR 17 CONSTANT S-PTX 18 CONSTANT S-PLOAD
19 CONSTANT S-VF   20 CONSTANT S-EL

\ Coax: dB per 100 feet = k1 sqrt(f) + k2 f, f in MHz (fitted to makers'
\ tables), and the velocity factor
CREATE CABLES
  0.9078E0 F, 0.01132E0 F, 0.66E0 F,     0.7038E0 F, 0.00610E0 F, 0.695E0 F,
  0.4333E0 F, 0.00394E0 F, 0.66E0 F,     0.3182E0 F, 0.00479E0 F, 0.78E0 F,
  0.2084E0 F, 0.00104E0 F, 0.66E0 F,     0.1339E0 F, 0.00053E0 F, 0.84E0 F,
  0.24208E0 F, 0.00033E0 F, 0.84E0 F,    0.12229E0 F, 0.00026E0 F, 0.85E0 F,
  0.07555E0 F, 0.00026E0 F, 0.87E0 F,
9 CONSTANT #CABLES
: CABLE-NAME ( i -- c-addr u )
  CASE 0 OF S" RG-174" ENDOF  1 OF S" RG-316" ENDOF  2 OF S" RG-58" ENDOF
       3 OF S" RG-8X" ENDOF   4 OF S" RG-213" ENDOF  5 OF S" Belden 9913" ENDOF
       6 OF S" LMR-240" ENDOF 7 OF S" LMR-400" ENDOF 8 OF S" LMR-600" ENDOF
       >R S" ?" R>
  ENDCASE ;
: CABLE ( i -- addr )  3 * FLOATS CABLES + ;
: DB/100FT ( F: hz -- db )   \ the chosen cable's matched loss per 100 feet
  1E-6 F*  S-CAB CHOICE CABLE >R  FDUP FSQRT R@ F@ F*  FSWAP R> FLOAT+ F@ F* F+ ;
: CABLE-VF ( F: -- vf )  S-CAB CHOICE CABLE 2 FLOATS + F@ ;

FVALUES GAM AA       \ the reflection coefficient's size, and the line's loss as a ratio
-1 VALUE LAST-CABLE

\ The SWR for a reflection coefficient (a very large number for 1)
: GAMMA>SWR ( F: g -- swr )  FDUP 0.9999999E0 F< IF 1E0 FOVER F+ 1E0 FROT F- F/ ELSE FDROP 1E30 THEN ;

: FROM-IMPEDANCE ( -- flag )   \ |gamma| from R + jX, or false
  S-R SET? 0= IF S" Type the load resistance too" SHEET-NOTE FALSE EXIT THEN
  S-X SET? 0= IF 0E0 S-X PRESET THEN
  S-R VAL S-Z0 VAL F- FSQUARE S-X VAL FSQUARE F+
  S-R VAL S-Z0 VAL F+ FSQUARE S-X VAL FSQUARE F+  FDUP F0= IF FDROP FDROP FALSE EXIT THEN
  F/ FSQRT TO GAM  TRUE ;
: FROM-ONE ( n -- flag )   \ |gamma| from the SWR, the coefficient or the return loss
  CASE
    S-SWR OF S-SWR VAL FDUP 1E0 F< IF FDROP S" An SWR is 1 or more" SHEET-NOTE FALSE EXIT THEN
             FDUP 1E0 F- FSWAP 1E0 F+ F/ ENDOF
    S-GAM OF S-GAM VAL FABS FDUP 1E0 F> IF FDROP S" The coefficient is 0 to 1" SHEET-NOTE FALSE EXIT THEN ENDOF
    S-RL OF S-RL VAL FABS DBV> 1/F ENDOF
  ENDCASE
  TO GAM  S-R NO-RESULT  S-X NO-RESULT  TRUE ;
: NO-MISMATCH ( -- )   \ nothing worked out in the first group
  S-REF 1+ S-SWR DO I TYPED? 0= IF I NO-RESULT THEN LOOP ;

: MISMATCH ( -- flag )   \ work out the first group; true if |gamma| is known
  S-Z0 SET? 0= IF 50E0 S-Z0 PRESET THEN
  S-SWR S-RL NEWEST IF                           \ the row typed last: one of the three ...
    S-R S-X NEWEST IF LATER DROP THEN
  ELSE S-R S-X NEWEST 0= IF NO-MISMATCH FALSE EXIT THEN THEN   \ ... or R or X
  DUP S-R = OVER S-X = OR IF DROP FROM-IMPEDANCE -1 ELSE DUP >R FROM-ONE R> THEN
  SWAP 0= IF DROP NO-MISMATCH FALSE EXIT THEN    ( n: the row not to change, or -1 )
  DUP S-SWR <> IF GAM GAMMA>SWR S-SWR RESULT THEN
  DUP S-GAM <> IF GAM S-GAM RESULT THEN
  S-RL <> IF GAM 1E-12 FMAX >DBV FNEGATE S-RL RESULT THEN
  1E0 GAM FSQUARE F- 1E-30 FMAX 1/F >DB S-ML RESULT
  GAM FSQUARE 100E0 F* S-REF RESULT  TRUE ;

: FEEDLINE ( flag -- )   \ the second group; flag: is |gamma| known?
  0= IF 0E0 TO GAM THEN
  S-CAB CHOICE LAST-CABLE <> IF S-LOSS NO-RESULT  S-CAB CHOICE TO LAST-CABLE THEN
  CABLE-VF S-VF RESULT
  S-F SET? S-LEN SET? AND 0= IF
    S-LOSS TYPED? 0= IF S-LOSS NO-RESULT THEN
    S-EL 1+ S-TOTAL DO I KIND ROW-OUT = IF I NO-RESULT THEN LOOP
    CABLE-VF S-VF RESULT  EXIT
  THEN
  S-LOSS TYPED? 0= IF S-F VAL DB/100FT S-LEN VAL 3.28084E0 F* F* 100E0 F/ S-LOSS RESULT THEN
  S-LOSS VAL DB> TO AA
  AA FSQUARE GAM FSQUARE F-  AA 1E0 GAM FSQUARE F- F* 1E-30 FMAX F/ >DB S-TOTAL RESULT
  GAM AA F/ GAMMA>SWR S-TXSWR RESULT
  S-PTX SET? IF S-PTX VAL S-TOTAL VAL DB> F/ S-PLOAD RESULT ELSE S-PLOAD NO-RESULT THEN
  S-LEN VAL  C0 S-F VAL F/ CABLE-VF F*  F/ S-EL RESULT ;

: SWR-WORK ( -- )  MISMATCH FEEDLINE ;

: SWR-HELP ( -- )
  S" SWR and feed lines" TEXT-PAGE
  S" Type one of SWR, reflection coefficient or return" PAGE-LINE
  S" loss, or the load's resistance and reactance (+ for" PAGE-LINE
  S" inductive, - for capacitive). All are at the load:" PAGE-LINE
  S" a feed line's loss makes the SWR lower at the" PAGE-LINE
  S" transmitter." PAGE-LINE  S" " PAGE-LINE
  S"   G = (SWR-1)/(SWR+1)   RL = -20 log G" PAGE-LINE
  S"   mismatch loss = -10 log(1 - G^2)" PAGE-LINE  S" " PAGE-LINE
  S" Feed line: choose the cable with Left and Right and" PAGE-LINE
  S" give the frequency and length. The matched loss is" PAGE-LINE
  S" from the makers' tables; type your own to use it." PAGE-LINE
  S" With an SWR the line loses more (ARRL formula):" PAGE-LINE
  S"   a = 10^(ML/10)  loss = 10 log((a^2-G^2)/(a(1-G^2)))" PAGE-LINE
  S" The electrical length is in wavelengths in the line." PAGE-LINE
  WAIT-PAGE ;

: SWR-SHEET ( -- )   \ set up the sheet
  S" SWR and feed lines" NEW-SHEET
  S" At the load, one of these or an impedance:" HEAD-ROW
  S" SWR" S" " 2 DEC IN-ROW
  S" Reflection coeff." S" " 3 DEC IN-ROW
  S" Return loss" S" dB" 2 DEC IN-ROW
  S" Mismatch loss" S" dB" 3 DEC OUT-ROW
  S" Power reflected" S" %" 2 DEC OUT-ROW
  S" Line impedance" OHM$ 4 SIG IN-ROW
  S" Load resistance" OHM$ 4 SIG IN-ROW
  S" Load reactance" OHM$ 4 SIG IN-ROW
  GAP-ROW
  S" In a feed line:" HEAD-ROW
  S" Cable" ['] CABLE-NAME #CABLES CHOICE-ROW
  S" Frequency" S" Hz" 7 SIG IN-ROW
  S" Length" LENGTH-ROW
  S" Matched loss" S" dB" 2 DEC IN-ROW
  S" Loss with the SWR" S" dB" 2 DEC OUT-ROW
  S" SWR at transmitter" S" " 2 DEC OUT-ROW
  S" Transmitter power" S" W" 4 SIG IN-ROW
  S" Power at the load" S" W" 4 SIG OUT-ROW
  S" Velocity factor" S" " 3 PLAIN OUT-ROW
  S" Electrical length" S" wavelengths" 4 PLAIN OUT-ROW
  4 S-CAB CHOICE!  -1 TO LAST-CABLE
  ['] SWR-HELP IS SHEET-HELP
;
: SWR ( -- )  SWR-SHEET  ['] SWR-WORK RUN-SHEET ;
