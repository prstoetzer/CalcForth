\ ohm.fs -- Ohm's law and power: type any two of voltage, current,
\ resistance and power, and the other two are worked out.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/ohm.fs  then  OHM

REQUIRE apps/lib/form.fs
DECIMAL

0 CONSTANT O-V   1 CONSTANT O-I   2 CONSTANT O-R   3 CONSTANT O-P
FVALUES VV II RR

: OHM-WORK ( -- )
  O-V O-P NEWEST-TWO 0= IF S" Type any two of the four" SHEET-NOTE EXIT THEN
  2DUP 2>R  O-V O-P 2R> OTHERS-UNSET
  2DUP MIN 10 * -ROT MAX +                    \ the pair: 1 = V and I ... 23 = R and P
  CASE
    1 OF  O-V VAL TO VV  O-I VAL TO II  VV II F/ TO RR  ENDOF
    2 OF  O-V VAL TO VV  O-R VAL TO RR  VV RR F/ TO II  ENDOF
    3 OF  O-V VAL TO VV  O-P VAL VV F/ TO II  VV II F/ TO RR  ENDOF
    12 OF O-I VAL TO II  O-R VAL TO RR  II RR F* TO VV  ENDOF
    13 OF O-I VAL TO II  O-P VAL II F/ TO VV  VV II F/ TO RR  ENDOF
    23 OF O-R VAL TO RR  O-P VAL RR F* FSQRT TO VV  VV RR F/ TO II  ENDOF
  ENDCASE
  O-V TYPED? 0= IF VV O-V RESULT THEN
  O-I TYPED? 0= IF II O-I RESULT THEN
  O-R TYPED? 0= IF RR O-R RESULT THEN
  O-P TYPED? 0= IF VV II F* O-P RESULT THEN ;

: OHM-HELP ( -- )
  S" Ohm's law and power" TEXT-PAGE
  S" Type any two of the four values and the other two" PAGE-LINE
  S" are worked out. When you type a third, the two" PAGE-LINE
  S" typed last count and the other becomes a result." PAGE-LINE  S" " PAGE-LINE
  S"   V = I R        P = V I = I^2 R = V^2 / R" PAGE-LINE
  WAIT-PAGE ;

: OHM-SHEET ( -- )   \ set up the sheet
  S" Ohm's law and power" NEW-SHEET
  S" Voltage" S" V" 5 SIG IN-ROW
  S" Current" S" A" 5 SIG IN-ROW
  S" Resistance" OHM$ 5 SIG IN-ROW
  S" Power" S" W" 5 SIG IN-ROW
  ['] OHM-HELP IS SHEET-HELP
;
: OHM ( -- )  OHM-SHEET  ['] OHM-WORK RUN-SHEET ;
