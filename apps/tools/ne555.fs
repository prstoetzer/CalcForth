\ ne555.fs -- the 555 timer: an astable oscillator's resistors, frequency
\ and duty cycle, with or without a diode across R2, and a monostable's
\ pulse width.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/ne555.fs  then  NE555

REQUIRE apps/lib/form.fs
DECIMAL

1 CONSTANT A-DIODE  2 CONSTANT A-C  3 CONSTANT A-R1  4 CONSTANT A-R2
5 CONSTANT A-F  6 CONSTANT A-D  7 CONSTANT A-HIGH  8 CONSTANT A-LOW  9 CONSTANT A-T
12 CONSTANT M-C  13 CONSTANT M-R  14 CONSTANT M-T

\ The capacitor charges and discharges between 1/3 and 2/3 of the supply,
\ ln 2 time constants; a monostable's pulse charges it from 0 to 2/3, ln 3
0.6931471805599453E0 FCONSTANT LN2
1.0986122886681098E0 FCONSTANT LN3

FVALUES R1 R2 DD SS
0 VALUE P1  0 VALUE P2      \ the two rows the astable was worked out from

: DIODE? ( -- flag )  A-DIODE CHOICE 1 = ;
: DIODE-NAME ( i -- c-addr u )  IF S" yes" ELSE S" no" THEN ;
: GIVE ( row -- ) ( F: r -- )   \ a result, unless the row was typed
  DUP P1 = OVER P2 = OR IF DROP FDROP ELSE RESULT THEN ;

\ R1 and R2 from the two values typed (bit 0 R1, 1 R2, 2 frequency, 3 duty)
: FROM-PAIR ( mask -- flag )
  A-D VAL 100E0 F/ TO DD
  A-F SET? IF LN2 A-F VAL F* A-C VAL F* 1/F ELSE 0E0 THEN TO SS   \ R1 + 2 R2, or R1 + R2
  CASE
    3 OF  A-R1 VAL TO R1  A-R2 VAL TO R2  ENDOF
    5 OF  A-R1 VAL TO R1  SS R1 F-  DIODE? 0= IF 2E0 F/ THEN TO R2  ENDOF
    6 OF  A-R2 VAL TO R2  SS R2 DIODE? 0= IF 2E0 F* THEN F- TO R1  ENDOF
    9 OF  A-R1 VAL TO R1
          DIODE? IF R1 1E0 DD F- F* DD F/ ELSE R1 1E0 DD F- F* 2E0 DD F* 1E0 F- F/ THEN TO R2  ENDOF
    10 OF A-R2 VAL TO R2
          DIODE? IF R2 DD F* 1E0 DD F- F/ ELSE R2 2E0 DD F* 1E0 F- F* 1E0 DD F- F/ THEN TO R1  ENDOF
    12 OF DIODE? IF SS DD F* TO R1 ELSE SS 2E0 DD F* 1E0 F- F* TO R1 THEN
          SS 1E0 DD F- F* TO R2  ENDOF
  ENDCASE
  R1 F0> R2 F0> AND  R1 1E15 F< AND  R2 1E15 F< AND ;

: ASTABLE ( -- )
  A-T 1+ A-R1 DO I TYPED? 0= IF I NO-RESULT THEN LOOP
  -1 TO P1  -1 TO P2
  A-C SET? 0= IF S" Type C, and two of R1, R2, frequency, duty" SHEET-NOTE EXIT THEN
  A-R1 A-D NEWEST-TWO 0= IF S" Type two of R1, R2, frequency and duty" SHEET-NOTE EXIT THEN
  TO P2 TO P1  A-R1 A-D P1 P2 OTHERS-UNSET
  1 P1 A-R1 - LSHIFT  1 P2 A-R1 - LSHIFT OR  FROM-PAIR 0= IF
    A-D TYPED? DIODE? 0= AND DD 0.5E0 F> 0= AND
    IF S" Under 50% needs the diode across R2" ELSE S" No resistors give that" THEN
    SHEET-NOTE  A-T 1+ A-R1 DO I TYPED? 0= IF I NO-RESULT THEN LOOP EXIT
  THEN
  R1 A-R1 GIVE  R2 A-R2 GIVE
  DIODE? IF R1 ELSE R1 R2 F+ THEN LN2 F* A-C VAL F*  FDUP A-HIGH RESULT
  R2 LN2 F* A-C VAL F*  FDUP A-LOW RESULT
  F+  FDUP A-T RESULT
  FDUP 1/F A-F GIVE
  A-HIGH VAL FSWAP F/ 100E0 F* A-D GIVE
  R1 1E3 F< IF S" R1 under 1k overloads the discharge pin" SHEET-NOTE THEN ;

: MONOSTABLE ( -- )
  M-C M-T NEWEST-TWO IF
    2DUP 2>R M-C M-T 2R> OTHERS-UNSET  + CASE
      M-C M-R + OF  M-R VAL M-C VAL F* LN3 F* M-T RESULT  ENDOF
      M-C M-T + OF  M-T VAL LN3 F/ M-C VAL F/ M-R RESULT  ENDOF
      M-R M-T + OF  M-T VAL LN3 F/ M-R VAL F/ M-C RESULT  ENDOF
    ENDCASE
  ELSE M-T 1+ M-C DO I TYPED? 0= IF I NO-RESULT THEN LOOP THEN ;

: TIMER-WORK ( -- )  MONOSTABLE ASTABLE ;

: TIMER-HELP ( -- )
  S" The 555 timer" TEXT-PAGE
  S" Astable: R1 from the supply to pin 7, R2 from" PAGE-LINE
  S" pin 7 to pins 2 and 6, C from there to ground." PAGE-LINE
  S"   high = 0.693 (R1 + R2) C     low = 0.693 R2 C" PAGE-LINE
  S"   f = 1.44 / ((R1 + 2 R2) C)" PAGE-LINE
  S" With a diode across R2 (anode at pin 7) C charges" PAGE-LINE
  S" through R1 alone, so the duty cycle can be under" PAGE-LINE
  S" 50%:  high = 0.693 R1 C,  f = 1.44 / ((R1 + R2) C)" PAGE-LINE
  S" Type C, then any two of R1, R2, frequency and" PAGE-LINE
  S" duty cycle; the other two are worked out." PAGE-LINE  S" " PAGE-LINE
  S" Monostable: R from the supply to pins 6 and 7, C" PAGE-LINE
  S" to ground; a low pulse on pin 2 starts a pulse" PAGE-LINE
  S" of  t = 1.1 R C.  Two of R, C and t give the third." PAGE-LINE  S" " PAGE-LINE
  S" Keep R1 and R above 1k; electrolytic capacitors" PAGE-LINE
  S" leak, so long times come out longer." PAGE-LINE
  WAIT-PAGE ;

: NE555-SHEET ( -- )   \ the sheet, with its first values
  S" 555 timer" NEW-SHEET
  S" Astable: a free-running oscillator" HEAD-ROW
  S" Diode across R2" ['] DIODE-NAME 2 CHOICE-ROW
  S" C" S" F" 4 SIG IN-ROW
  S" R1" OHM$ 4 SIG IN-ROW
  S" R2" OHM$ 4 SIG IN-ROW
  S" Frequency" S" Hz" 5 SIG IN-ROW
  S" Duty cycle (high)" S" %" 3 PLAIN IN-ROW
  S" High time" S" s" 4 SIG OUT-ROW
  S" Low time" S" s" 4 SIG OUT-ROW
  S" Period" S" s" 4 SIG OUT-ROW
  GAP-ROW
  S" Monostable: one pulse when triggered" HEAD-ROW
  S" C" S" F" 4 SIG IN-ROW
  S" R" OHM$ 4 SIG IN-ROW
  S" Pulse width" S" s" 4 SIG IN-ROW
  10E-9 A-C PRESET  10E3 A-R1 PRESET  4.7E3 A-R2 PRESET
  100E-6 M-C PRESET  10E3 M-R PRESET ;
: NE555 ( -- )
  NE555-SHEET
  ['] TIMER-HELP IS SHEET-HELP
  ['] TIMER-WORK RUN-SHEET ;
