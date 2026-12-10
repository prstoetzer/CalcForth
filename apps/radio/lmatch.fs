\ lmatch.fs -- L networks: the two ways to match a load (resistance and
\ reactance) to a source resistance with one coil or capacitor in series
\ and one across the line.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/lmatch.fs  then  LMATCH

REQUIRE apps/lib/form.fs
DECIMAL

1 CONSTANT M-F   2 CONSTANT M-RS   3 CONSTANT M-RL   4 CONSTANT M-XL
6 CONSTANT M-H1  12 CONSTANT M-H2  18 CONSTANT M-Q
\ below each heading h: h+1 the series part, h+2 the shunt part, h+3 and h+4
\ their reactances

FVALUES W RS RL XL TT DD XX BB

: SERIES-PART ( row -- ) ( F: x -- )   \ a series reactance as a coil or capacitor
  {: r :}
  FDUP FABS 1E-9 F< IF FDROP S" No series part" r LABEL! r NO-RESULT EXIT THEN
  FDUP F0> IF W F/ S" Series inductor" r LABEL! S" H" r UNIT!
  ELSE W F* FNEGATE 1/F S" Series capacitor" r LABEL! S" F" r UNIT! THEN r RESULT ;
: SHUNT-PART ( row -- ) ( F: b -- )   \ a shunt susceptance as a coil or capacitor
  {: r :}
  FDUP FABS 1E-15 F< IF FDROP S" No shunt part" r LABEL! r NO-RESULT EXIT THEN
  FDUP F0> IF W F/ S" Shunt capacitor" r LABEL! S" F" r UNIT!
  ELSE W F* FNEGATE 1/F S" Shunt inductor" r LABEL! S" H" r UNIT! THEN r RESULT ;
: NETWORK ( h -- ) ( F: x b -- )   \ show a network below heading row h
  {: h :}  TO BB TO XX
  BB FABS 1E-15 F< IF h 4 + NO-RESULT ELSE BB 1/F FNEGATE h 4 + RESULT THEN
  BB h 2 + SHUNT-PART  XX h 3 + RESULT  XX h 1+ SERIES-PART ;

: AT-LOAD ( -- )   \ load resistance above the source's: the shunt part across the load
  S" Network 1: the shunt part across the load" M-H1 LABEL!
  S" Network 2: the shunt part across the load" M-H2 LABEL!
  RL RS F/ FSQRT  RL FSQUARE XL FSQUARE F+ RS RL F* F- FSQRT F* TO TT
  RL FSQUARE XL FSQUARE F+ TO DD
  2 0 DO
    XL TT I IF FNEGATE THEN F+ DD F/ TO BB
    BB 1/F XL RS F* RL F/ F+ RS BB RL F* F/ F-  BB
    I IF M-H2 ELSE M-H1 THEN NETWORK
  LOOP ;
: AT-SOURCE ( -- )   \ load resistance below the source's: the shunt part across the source
  S" Network 1: the shunt part across the source" M-H1 LABEL!
  S" Network 2: the shunt part across the source" M-H2 LABEL!
  RL RS RL F- F* FSQRT TO TT  RS RL F- RL F/ FSQRT RS F/ TO DD
  TT XL F- DD M-H1 NETWORK
  TT FNEGATE XL F- DD FNEGATE M-H2 NETWORK ;

: MATCH-WORK ( -- )
  M-RS SET? 0= IF 50E0 M-RS PRESET THEN
  M-XL SET? 0= IF 0E0 M-XL PRESET THEN
  S" Network 1" M-H1 LABEL!  S" Network 2" M-H2 LABEL!
  M-F SET? M-RL SET? AND 0= IF NO-RESULTS S" Type the frequency and the load" SHEET-NOTE EXIT THEN
  M-RL VAL F0> M-RS VAL F0> AND M-F VAL F0> AND 0= IF
    NO-RESULTS S" The frequency and resistances must be above 0" SHEET-NOTE EXIT THEN
  M-F VAL TWOPI F* TO W  M-RS VAL TO RS  M-RL VAL TO RL  M-XL VAL TO XL
  RL RS F- FABS RS 1E-9 F* F<  XL FABS RS 1E-9 F* F< AND IF
    NO-RESULTS S" Matched already: no network is needed" SHEET-NOTE EXIT THEN
  RL RS F> IF AT-LOAD ELSE AT-SOURCE THEN
  RL RS FMAX RL RS FMIN F/ 1E0 F- FSQRT M-Q RESULT ;

: MATCH-HELP ( -- )
  S" L networks" TEXT-PAGE
  S" Two parts match a load R + jX to a source R: one" PAGE-LINE
  S" in series, and one across the line at the end with" PAGE-LINE
  S" the higher resistance. There are two ways, one" PAGE-LINE
  S" often a low-pass filter and the other high-pass." PAGE-LINE  S" " PAGE-LINE
  S"   source --+-- series --+-- load" PAGE-LINE
  S"            |            |" PAGE-LINE
  S"     shunt here, or  shunt here (load R higher)" PAGE-LINE  S" " PAGE-LINE
  S" Load reactance: + for inductive, - for capacitive." PAGE-LINE
  S" The Q is that of the resistances alone: the" PAGE-LINE
  S" bandwidth is roughly the frequency / Q." PAGE-LINE  S" " PAGE-LINE
  S" Formulas from Pozar, Microwave Engineering, 5.1." PAGE-LINE
  WAIT-PAGE ;

: LMATCH-SHEET ( -- )   \ set up the sheet
  S" L-network matching" NEW-SHEET
  S" The load, the source and the frequency:" HEAD-ROW
  S" Frequency" S" Hz" 7 SIG IN-ROW
  S" Source resistance" OHM$ 4 SIG IN-ROW
  S" Load resistance" OHM$ 4 SIG IN-ROW
  S" Load reactance" OHM$ 4 SIG IN-ROW
  GAP-ROW
  S" Network 1" HEAD-ROW
  S" Series part" S" H" 4 SIG OUT-ROW
  S" Shunt part" S" F" 4 SIG OUT-ROW
  S" Series reactance" OHM$ 4 SIG OUT-ROW
  S" Shunt reactance" OHM$ 4 SIG OUT-ROW
  GAP-ROW
  S" Network 2" HEAD-ROW
  S" Series part" S" H" 4 SIG OUT-ROW
  S" Shunt part" S" F" 4 SIG OUT-ROW
  S" Series reactance" OHM$ 4 SIG OUT-ROW
  S" Shunt reactance" OHM$ 4 SIG OUT-ROW
  GAP-ROW
  S" Q of the network" S" " 3 PLAIN OUT-ROW
  ['] MATCH-HELP IS SHEET-HELP
;
: LMATCH ( -- )  LMATCH-SHEET  ['] MATCH-WORK RUN-SHEET ;
