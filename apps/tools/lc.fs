\ lc.fs -- reactance and resonance: give two of frequency, inductance and
\ capacitance and the third is worked out; with a resistance, the RC and
\ L/R time constants and corner frequencies, and the coil's Q.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/lc.fs  then  LC

REQUIRE apps/lib/form.fs
DECIMAL

1 CONSTANT L-F   2 CONSTANT L-L   3 CONSTANT L-C
4 CONSTANT L-XL  5 CONSTANT L-XC  6 CONSTANT L-WL
9 CONSTANT L-R   10 CONSTANT L-RCT  11 CONSTANT L-RCF  12 CONSTANT L-LRT  13 CONSTANT L-LRF
14 CONSTANT L-Q

: TWOPIF ( F: -- w )  L-F VAL TWOPI F* ;     \ angular frequency
: LC-WORK ( -- )
  L-F L-C NEWEST-TWO IF                       \ two of f, L and C: the third
    2DUP 2>R L-F L-C 2R> OTHERS-UNSET  + CASE
      3 OF  L-F VAL TWOPI F* FSQUARE L-L VAL F* 1/F L-C RESULT ENDOF   \ f and L
      4 OF  L-F VAL TWOPI F* FSQUARE L-C VAL F* 1/F L-L RESULT ENDOF   \ f and C
      5 OF  L-L VAL L-C VAL F* FSQRT TWOPI F* 1/F L-F RESULT ENDOF     \ L and C
    ENDCASE
  ELSE S" Type two of frequency, inductance, capacitance" SHEET-NOTE THEN
  L-F SET? L-L SET? AND IF TWOPIF L-L VAL F* L-XL RESULT ELSE L-XL NO-RESULT THEN
  L-F SET? L-C SET? AND IF TWOPIF L-C VAL F* 1/F L-XC RESULT ELSE L-XC NO-RESULT THEN
  L-F SET? IF C0 L-F VAL F/ L-WL RESULT ELSE L-WL NO-RESULT THEN
  L-R SET? L-C SET? AND IF
    L-R VAL L-C VAL F* FDUP L-RCT RESULT TWOPI F* 1/F L-RCF RESULT
  ELSE L-RCT NO-RESULT L-RCF NO-RESULT THEN
  L-R SET? L-L SET? AND IF
    L-L VAL L-R VAL F/ FDUP L-LRT RESULT TWOPI F* 1/F L-LRF RESULT
  ELSE L-LRT NO-RESULT L-LRF NO-RESULT THEN
  L-XL SET? L-R SET? AND IF L-XL VAL L-R VAL F/ L-Q RESULT ELSE L-Q NO-RESULT THEN ;

: LC-HELP ( -- )
  S" Reactance and resonance" TEXT-PAGE
  S" Type two of frequency, inductance and capacitance;" PAGE-LINE
  S" the third is the one that resonates with them." PAGE-LINE
  S" The reactances are at the frequency shown." PAGE-LINE  S" " PAGE-LINE
  S"   f = 1 / (2 pi sqrt(L C))" PAGE-LINE
  S"   XL = 2 pi f L        XC = 1 / (2 pi f C)" PAGE-LINE  S" " PAGE-LINE
  S" With a resistance R:" PAGE-LINE
  S"   RC = R C, corner 1 / (2 pi R C)" PAGE-LINE
  S"   L/R time constant, corner R / (2 pi L)" PAGE-LINE
  S"   Q of the coil with R in series = XL / R" PAGE-LINE  S" " PAGE-LINE
  S" Values: 100n, 4.7u, 14.2M, 2k2 ..." PAGE-LINE
  WAIT-PAGE ;

: LC-SHEET ( -- )   \ set up the sheet
  S" Reactance and resonance" NEW-SHEET
  S" Two of these three give the third:" HEAD-ROW
  S" Frequency" S" Hz" 7 SIG IN-ROW
  S" Inductance" S" H" 5 SIG IN-ROW
  S" Capacitance" S" F" 5 SIG IN-ROW
  S" Inductive reactance" OHM$ 5 SIG OUT-ROW
  S" Capacitive reactance" OHM$ 5 SIG OUT-ROW
  S" Wavelength" S" m" 5 SIG OUT-ROW
  GAP-ROW
  S" With a resistance:" HEAD-ROW
  S" Resistance" OHM$ 5 SIG IN-ROW
  S" RC time constant" S" s" 5 SIG OUT-ROW
  S" RC corner frequency" S" Hz" 5 SIG OUT-ROW
  S" L/R time constant" S" s" 5 SIG OUT-ROW
  S" L/R corner frequency" S" Hz" 5 SIG OUT-ROW
  S" Coil Q, XL / R" S" " 4 SIG OUT-ROW
  ['] LC-HELP IS SHEET-HELP
;
: LC ( -- )  LC-SHEET  ['] LC-WORK RUN-SHEET ;
