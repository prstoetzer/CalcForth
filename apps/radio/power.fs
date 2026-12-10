\ power.fs -- power, voltage and decibels: watts, dBm, dBW, RMS, peak and
\ peak-to-peak volts, current and dBuV at an impedance, with S-meter
\ readings; decibels and ratios; a receiver's noise floor.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/power.fs  then  POWER

REQUIRE apps/lib/form.fs
REQUIRE apps/lib/radio.fs
DECIMAL

1 CONSTANT P-Z    2 CONSTANT P-W    3 CONSTANT P-DBM  4 CONSTANT P-DBW  5 CONSTANT P-VRMS
6 CONSTANT P-VPK  7 CONSTANT P-VPP  8 CONSTANT P-I    9 CONSTANT P-DBUV 10 CONSTANT P-SHF
11 CONSTANT P-SVHF
14 CONSTANT P-DB  15 CONSTANT P-PR  16 CONSTANT P-VR
18 CONSTANT P-BW  19 CONSTANT P-NF  20 CONSTANT P-NOISE

CREATE (DBUV) 4 C, CHAR d C, CHAR B C, CH-MICRO C, CHAR V C,
: DBUV$ ( -- c-addr u )  (DBUV) COUNT ;

: $S-HF ( F: dbm -- )   <$ S9-HF (S-UNITS) $> 12 $RIGHT ;    \ S-meter readings
: $S-VHF ( F: dbm -- )  <$ S9-VHF (S-UNITS) $> 12 $RIGHT ;

FVALUES WATTS
: (WATTS) ( n -- ) ( F: -- watts )   \ the power, from row n and the impedance
  DUP VAL CASE
    P-W OF ENDOF
    P-DBM OF DBM>W ENDOF
    P-DBW OF DB> ENDOF
    P-VRMS OF FSQUARE P-Z VAL F/ ENDOF
    P-VPK OF FSQUARE F2/ P-Z VAL F/ ENDOF
    P-VPP OF FSQUARE 8E0 F/ P-Z VAL F/ ENDOF
    P-I OF FSQUARE P-Z VAL F* ENDOF
    P-DBUV OF DBV> 1E-6 F* FSQUARE P-Z VAL F/ ENDOF
  ENDCASE ;
: OTHER ( n row -- n ) ( F: r -- )   \ give a row a value unless it is row n
  2DUP = IF DROP FDROP ELSE RESULT THEN ;

: POWER-GROUP ( -- )
  P-Z SET? 0= IF 50E0 P-Z PRESET THEN
  P-W P-DBUV NEWEST 0= IF P-SVHF 1+ P-W DO I NO-RESULT LOOP EXIT THEN
  P-Z VAL F0> 0= IF DROP S" The impedance must be above 0" SHEET-NOTE EXIT THEN
  DUP (WATTS) TO WATTS
  WATTS F0> 0= IF DROP S" The power must be above 0" SHEET-NOTE EXIT THEN
  WATTS P-W OTHER
  WATTS W>DBM P-DBM OTHER
  WATTS >DB P-DBW OTHER
  WATTS P-Z VAL F* FSQRT FDUP P-VRMS OTHER
  2E0 FSQRT F* FDUP P-VPK OTHER  F2* P-VPP OTHER
  WATTS P-Z VAL F/ FSQRT P-I OTHER
  WATTS P-Z VAL F* FSQRT 1E6 F* >DBV P-DBUV OTHER
  DROP
  WATTS W>DBM FDUP P-SHF RESULT P-SVHF RESULT ;

: RATIO-GROUP ( -- )
  P-DB P-VR NEWEST 0= IF P-VR 1+ P-DB DO I NO-RESULT LOOP EXIT THEN
  DUP P-DB <> IF DUP VAL F0> 0= IF DROP S" A ratio must be above 0" SHEET-NOTE EXIT THEN THEN
  DUP CASE
    P-DB OF P-DB VAL ENDOF
    P-PR OF P-PR VAL >DB ENDOF
    P-VR OF P-VR VAL >DBV ENDOF
  ENDCASE
  FDUP P-DB OTHER  FDUP DB> P-PR OTHER  DBV> P-VR OTHER  DROP ;

: NOISE-GROUP ( -- )
  P-BW SET? 0= IF 2.4E3 P-BW PRESET THEN
  P-NF SET? 0= IF 0E0 P-NF PRESET THEN
  P-BW VAL F0> 0= IF P-NOISE NO-RESULT EXIT THEN
  K-BOLTZ 290E0 F* P-BW VAL F* W>DBM P-NF VAL F+ P-NOISE RESULT ;

: POWER-WORK ( -- )  POWER-GROUP RATIO-GROUP NOISE-GROUP ;

: POWER-HELP ( -- )
  S" Power and decibels" TEXT-PAGE
  S" Type any one value in a group; the rest of the" PAGE-LINE
  S" group is worked out. Powers and voltages are at the" PAGE-LINE
  S" impedance given, 50 ohms to start with." PAGE-LINE  S" " PAGE-LINE
  S"   dBm = 10 log (P / 1 mW)   dBW = 10 log (P / 1 W)" PAGE-LINE
  S"   P = Vrms^2 / Z,  Vpeak = 1.414 Vrms,  Vpp = 2 Vpeak" PAGE-LINE
  S"   dBuV = 20 log (Vrms / 1 uV)" PAGE-LINE  S" " PAGE-LINE
  S" S meter: S9 is -73 dBm on HF and -93 dBm above" PAGE-LINE
  S" 30 MHz, with 6 dB for each S unit." PAGE-LINE  S" " PAGE-LINE
  S" Decibels: 10 log of a power ratio, 20 log of a" PAGE-LINE
  S" voltage ratio." PAGE-LINE  S" " PAGE-LINE
  S" Noise floor: kTB at 290 K (-174 dBm in 1 Hz) plus" PAGE-LINE
  S" the receiver's noise figure." PAGE-LINE
  WAIT-PAGE ;

: POWER-SHEET ( -- )   \ set up the sheet
  S" Power and decibels" NEW-SHEET
  S" One of these, at an impedance:" HEAD-ROW
  S" Impedance" OHM$ 4 SIG IN-ROW
  S" Power" S" W" 5 SIG IN-ROW
  S" Power" S" dBm" 2 DEC IN-ROW
  S" Power" S" dBW" 2 DEC IN-ROW
  S" Voltage, RMS" S" V" 5 SIG IN-ROW
  S" Voltage, peak" S" V" 5 SIG IN-ROW
  S" Voltage, peak to peak" S" V" 5 SIG IN-ROW
  S" Current, RMS" S" A" 5 SIG IN-ROW
  S" Voltage" DBUV$ 2 DEC IN-ROW
  S" S meter, HF" S" " ['] $S-HF OUT-ROW
  S" S meter, VHF and up" S" " ['] $S-VHF OUT-ROW
  GAP-ROW
  S" Decibels and ratios, any one:" HEAD-ROW
  S" Decibels" S" dB" 3 DEC IN-ROW
  S" Power ratio" S" " 6 PLAIN IN-ROW
  S" Voltage ratio" S" " 6 PLAIN IN-ROW
  S" A receiver's noise floor, at 290 K:" HEAD-ROW
  S" Bandwidth" S" Hz" 4 SIG IN-ROW
  S" Noise figure" S" dB" 2 DEC IN-ROW
  S" Noise floor" S" dBm" 2 DEC OUT-ROW
  ['] POWER-HELP IS SHEET-HELP ;
: POWER ( -- )  POWER-SHEET  ['] POWER-WORK RUN-SHEET ;
