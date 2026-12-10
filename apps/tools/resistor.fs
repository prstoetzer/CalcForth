\ resistor.fs -- resistors: the nearest standard (E-series) value and its
\ colour bands, a voltage divider from standard values, and two resistors
\ in series and in parallel.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/resistor.fs  then  RESISTOR

REQUIRE apps/lib/form.fs
DECIMAL

1 CONSTANT R-WANT  2 CONSTANT R-SER  3 CONSTANT R-NEAR  4 CONSTANT R-ERR
7 CONSTANT R-VIN  8 CONSTANT R-VOUT  9 CONSTANT R-TOTAL  10 CONSTANT R-R1  11 CONSTANT R-R2
12 CONSTANT R-ACT
15 CONSTANT R-A  16 CONSTANT R-B  17 CONSTANT R-S  18 CONSTANT R-P

CREATE SERIES  3 , 6 , 12 , 24 , 48 , 96 , 192 ,
: SERIES-NAME ( i -- c-addr u )
  CASE 0 OF S" E3" ENDOF 1 OF S" E6" ENDOF 2 OF S" E12" ENDOF 3 OF S" E24" ENDOF
       4 OF S" E48" ENDOF 5 OF S" E96" ENDOF S" E192" ROT ENDCASE ;
: SERIES-N ( -- n )  R-SER CHOICE CELLS SERIES + @ ;

\ ---------------------------------------------------------------- colour bands

: BAND-NAME ( digit -- c-addr u )   \ -2 silver, -1 gold, 0 black ... 9 white
  CASE -2 OF S" silver" ENDOF -1 OF S" gold" ENDOF 0 OF S" black" ENDOF 1 OF S" brown" ENDOF
       2 OF S" red" ENDOF 3 OF S" orange" ENDOF 4 OF S" yellow" ENDOF 5 OF S" green" ENDOF
       6 OF S" blue" ENDOF 7 OF S" violet" ENDOF 8 OF S" grey" ENDOF S" white" ROT ENDCASE ;
: BAND-COLOR ( digit -- color )
  CASE -2 OF 192 192 200 RGB ENDOF -1 OF 212 175 55 RGB ENDOF 0 OF BLACK ENDOF
       1 OF 140 80 30 RGB ENDOF 2 OF RED ENDOF 3 OF ORANGE ENDOF 4 OF YELLOW ENDOF
       5 OF GREEN ENDOF 6 OF BLUE ENDOF 7 OF PURPLE ENDOF 8 OF GRAY ENDOF WHITE SWAP ENDCASE ;
: TOLERANCE ( -- band | -3 )   \ the tolerance band of the series; -3 for none (20%)
  SERIES-N CASE 3 OF -3 ENDOF 6 OF -3 ENDOF 12 OF -2 ENDOF 24 OF -1 ENDOF
    48 OF 2 ENDOF 96 OF 1 ENDOF 5 SWAP ENDCASE ;

CREATE BANDS 6 CELLS ALLOT   0 VALUE #BANDS
CREATE BAND-TEXT 54 ALLOT   0 BAND-TEXT C!
: BAND+ ( digit -- )  BANDS #BANDS CELLS + !  #BANDS 1+ TO #BANDS ;
0 VALUE DIGITS   0 VALUE MULT
: MAKE-BANDS ( F: ohms -- )   \ the bands of a standard value
  0 TO #BANDS  SERIES-N 48 < IF 2 ELSE 3 THEN TO DIGITS
  FDUP F0> 0= IF FDROP EXIT THEN
  FDUP FLOG FLOOR F>S 1+ DIGITS - TO MULT
  MULT NEGATE S>F FALOG F* FROUND F>S                       ( significant digits )
  1 DIGITS 0 DO 10 * LOOP OVER > 0= IF 10 / MULT 1+ TO MULT THEN
  DIGITS 0 DO DUP DIGITS 1- I - 0 ?DO 10 / LOOP 10 MOD BAND+ LOOP DROP
  MULT -2 MAX 9 MIN BAND+  TOLERANCE DUP -3 = IF DROP ELSE BAND+ THEN ;
: BANDS$ ( -- )   \ the band names into BAND-TEXT
  $CLEAR #BANDS 0 ?DO I IF BL $C+ THEN BANDS I CELLS + @ BAND-NAME $+ LOOP
  $@ BAND-TEXT 54 PLACE-MAX ;
: DRAW-RESISTOR ( -- )   \ below the rows
  BLACK COLOR 0 252 320 24 FILL-RECT
  #BANDS 0= IF EXIT THEN
  GRAY COLOR 40 263 280 263 LINE  40 264 280 264 LINE                 \ the leads
  SERIES-N 48 < IF 222 200 150 ELSE 120 170 220 THEN RGB COLOR 90 254 140 20 FILL-RECT
  #BANDS 0 DO
    BANDS I CELLS + @ BAND-COLOR COLOR
    I #BANDS 1- = TOLERANCE -3 <> AND IF 208 ELSE 100 I 18 * + THEN 254 8 20 FILL-RECT
  LOOP ;

\ ---------------------------------------------------------------- working

FVALUES BEST-R1 BEST-R2 BEST-ERR RATIO
: TRY ( F: r2 -- )   \ a pair: r2, and the nearest standard r1 for the ratio
  FDUP 1E0 RATIO F- F* RATIO F/ SERIES-N E-NEAREST              ( F: r2 r1 )
  FOVER FOVER F+ 2 FPICK FSWAP F/ RATIO F- FABS RATIO F/        ( F: r2 r1 err )
  R-TOTAL SET? IF FOVER 3 FPICK F+ R-TOTAL VAL F/ FLN FABS 0.001E0 F* F+ THEN
  FDUP BEST-ERR F< IF TO BEST-ERR TO BEST-R1 TO BEST-R2 ELSE FDROP FDROP FDROP THEN ;
: DIVIDER ( -- )
  R-VIN SET? R-VOUT SET? AND 0= IF R-R1 NO-RESULT R-R2 NO-RESULT R-ACT NO-RESULT EXIT THEN
  R-VOUT VAL R-VIN VAL F/ TO RATIO
  RATIO F0> RATIO 1E0 F< AND 0= IF S" Vout must be between 0 and Vin" SHEET-NOTE EXIT THEN
  1E300 TO BEST-ERR
  R-TOTAL SET? IF R-TOTAL VAL ELSE 10E3 THEN RATIO F* FLOG FLOOR 1E0 F- FALOG  ( F: decade )
  3 0 DO
    SERIES-N 0 DO I SERIES-N E-VALUE S>F 100E0 F/ FOVER F* TRY LOOP  10E0 F*
  LOOP FDROP
  BEST-R1 R-R1 RESULT  BEST-R2 R-R2 RESULT
  R-VIN VAL BEST-R2 F* BEST-R1 BEST-R2 F+ F/ R-ACT RESULT ;
: RES-WORK ( -- )
  R-WANT SET? IF
    R-WANT VAL F0> IF
      R-WANT VAL SERIES-N E-NEAREST FDUP R-NEAR RESULT
      FDUP R-WANT VAL F- R-WANT VAL F/ 100E0 F* R-ERR RESULT
      MAKE-BANDS BANDS$
    ELSE 0 TO #BANDS 0 BAND-TEXT C! R-NEAR NO-RESULT R-ERR NO-RESULT THEN
  ELSE 0 TO #BANDS 0 BAND-TEXT C! R-NEAR NO-RESULT R-ERR NO-RESULT THEN
  BAND-TEXT COUNT 5 LABEL!
  DIVIDER
  R-A SET? R-B SET? AND IF
    R-A VAL R-B VAL F+ R-S RESULT  R-A VAL R-B VAL F* R-A VAL R-B VAL F+ F/ R-P RESULT
  ELSE R-S NO-RESULT R-P NO-RESULT THEN ;

: RES-HELP ( -- )
  S" Resistors" TEXT-PAGE
  S" The value nearest to the one you want in the chosen" PAGE-LINE
  S" series (Left and Right change it), with its colour" PAGE-LINE
  S" bands: 4 bands up to E24, 5 for E48 and above." PAGE-LINE  S" " PAGE-LINE
  S" Divider: R1 from Vin to Vout, R2 from Vout to 0 V." PAGE-LINE
  S" The pair of values in the series that comes" PAGE-LINE
  S" closest to the ratio, with a total near the one" PAGE-LINE
  S" you give (10k if none)." PAGE-LINE  S" " PAGE-LINE
  S" Series: a + b    Parallel: a b / (a + b)" PAGE-LINE
  WAIT-PAGE ;

: RESISTOR-SHEET ( -- )   \ set up the sheet
  S" Resistors" NEW-SHEET
  S" Standard value and colour bands" HEAD-ROW
  S" Resistance wanted" OHM$ 5 SIG IN-ROW
  S" Series" ['] SERIES-NAME 7 CHOICE-ROW
  S" Nearest value" OHM$ 4 SIG OUT-ROW
  S" Difference" S" %" 2 DEC OUT-ROW
  S" " HEAD-ROW
  S" Voltage divider" HEAD-ROW
  S" Input voltage" S" V" 5 SIG IN-ROW
  S" Output voltage" S" V" 5 SIG IN-ROW
  S" Total about" OHM$ 3 SIG IN-ROW
  S" R1 (top)" OHM$ 4 SIG OUT-ROW
  S" R2 (bottom)" OHM$ 4 SIG OUT-ROW
  S" Output with these" S" V" 5 SIG OUT-ROW
  GAP-ROW
  S" Two resistors" HEAD-ROW
  S" Resistor a" OHM$ 5 SIG IN-ROW
  S" Resistor b" OHM$ 5 SIG IN-ROW
  S" In series" OHM$ 5 SIG OUT-ROW
  S" In parallel" OHM$ 5 SIG OUT-ROW
  3 R-SER CHOICE!
  ['] DRAW-RESISTOR IS SHEET-DRAW
  ['] RES-HELP IS SHEET-HELP
;
: RESISTOR ( -- )  RESISTOR-SHEET  ['] RES-WORK RUN-SHEET ;
