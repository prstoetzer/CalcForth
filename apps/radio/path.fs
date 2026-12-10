\ path.fs -- radio paths: free-space loss, delay and Fresnel zone; a link
\ budget; the radio horizon.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/path.fs  then  PATH

REQUIRE apps/lib/form.fs
REQUIRE apps/lib/radio.fs
DECIMAL

1 CONSTANT H-F    2 CONSTANT H-D    3 CONSTANT H-FSPL  4 CONSTANT H-DELAY  5 CONSTANT H-FRES
7 CONSTANT H-PTX  8 CONSTANT H-GT   9 CONSTANT H-GR    10 CONSTANT H-LOSS  11 CONSTANT H-PRX
12 CONSTANT H-PRXW  13 CONSTANT H-VRX  14 CONSTANT H-S
16 CONSTANT H-H1  17 CONSTANT H-H2  18 CONSTANT H-RADIO 19 CONSTANT H-OPTIC 20 CONSTANT H-SEE

\ Distances: in km from 1 km up (else in metres), and in miles
: $DISTANCE ( F: metres -- )
  FDUP FABS 1000E0 F< IF FDUP <$ 4 (PLAIN) $> 12 $RIGHT S"  m " $+
  ELSE FDUP 1E3 F/ <$ 5 (PLAIN) $> 12 $RIGHT S"  km" $+ THEN
  1609.344E0 F/ <$ 4 (PLAIN) $> 9 $RIGHT S"  mi" $+ ;
: $S-PATH ( F: dbm -- )   \ an S-meter reading, for HF or VHF by the frequency
  H-F SET? IF H-F VAL S9-AT ELSE S9-HF THEN  <$ (S-UNITS) $> 12 $RIGHT ;
: $YES-NO ( F: flag -- )  F0= IF S"           no" ELSE S"          yes" THEN $+ ;

: FREE-SPACE ( -- )
  H-F SET? H-D SET? AND  H-F VAL F0> AND  H-D VAL F0> AND 0= IF
    H-FRES 1+ H-FSPL DO I NO-RESULT LOOP EXIT THEN
  4E0 PI F* H-D VAL F* H-F VAL F* C0 F/ >DBV H-FSPL RESULT
  H-D VAL C0 F/ H-DELAY RESULT
  C0 H-F VAL F/ H-D VAL F* FSQRT F2/ H-FRES RESULT ;

: BUDGET ( -- )
  H-GT SET? 0= IF 0E0 H-GT PRESET THEN
  H-GR SET? 0= IF 0E0 H-GR PRESET THEN
  H-LOSS SET? 0= IF 0E0 H-LOSS PRESET THEN
  H-PTX SET? H-FSPL SET? AND  H-PTX VAL F0> AND 0= IF
    H-S 1+ H-PRX DO I NO-RESULT LOOP EXIT THEN
  H-PTX VAL W>DBM H-GT VAL F+ H-GR VAL F+ H-FSPL VAL F- H-LOSS VAL F-
  FDUP H-PRX RESULT  FDUP H-S RESULT
  DBM>W FDUP H-PRXW RESULT  50E0 F* FSQRT H-VRX RESULT ;

: HORIZON ( -- )
  H-H2 SET? 0= IF 0E0 H-H2 PRESET THEN
  H-H1 SET? 0= IF H-SEE 1+ H-RADIO DO I NO-RESULT LOOP EXIT THEN
  H-H1 VAL 0E0 FMAX FSQRT H-H2 VAL 0E0 FMAX FSQRT F+
  FDUP 4122E0 F* H-RADIO RESULT  3570E0 F* H-OPTIC RESULT
  H-D SET? IF H-D VAL H-RADIO VAL F> 0= S>F H-SEE RESULT ELSE H-SEE NO-RESULT THEN ;

: PATH-WORK ( -- )  FREE-SPACE BUDGET HORIZON ;

: PATH-HELP ( -- )
  S" Radio paths" TEXT-PAGE
  S" Free-space loss between two isotropic antennas:" PAGE-LINE
  S"   loss = 20 log (4 pi d f / c)" PAGE-LINE
  S" The first Fresnel zone, halfway along, should be" PAGE-LINE
  S" at least 60% clear of the ground and obstacles." PAGE-LINE  S" " PAGE-LINE
  S" The link budget adds the antennas' gains (dBi) and" PAGE-LINE
  S" takes away the path loss and other losses (feed" PAGE-LINE
  S" lines, fading margin). The S meter is for HF or VHF" PAGE-LINE
  S" by the frequency." PAGE-LINE  S" " PAGE-LINE
  S" Radio horizon: with the usual refraction (an earth" PAGE-LINE
  S" 4/3 as big), d = 4.12 (sqrt h1 + sqrt h2) km, h in" PAGE-LINE
  S" metres. The optical horizon has 3.57 for 4.12." PAGE-LINE  S" " PAGE-LINE
  S" Distances and heights: 50km, 30mi, 10m, 33ft ..." PAGE-LINE
  WAIT-PAGE ;

: PATH-SHEET ( -- )   \ set up the sheet
  S" Radio paths" NEW-SHEET
  S" Free-space path loss:" HEAD-ROW
  S" Frequency" S" Hz" 7 SIG IN-ROW
  S" Distance" S" " ['] $DISTANCE IN-ROW  ['] LEN>F H-D PARSER!
  S" Path loss" S" dB" 2 DEC OUT-ROW
  S" Delay, one way" S" s" 4 SIG OUT-ROW
  S" Fresnel zone, halfway" LENGTH-OUT
  S" Link budget:" HEAD-ROW
  S" Transmitter power" S" W" 4 SIG IN-ROW
  S" Transmit antenna gain" S" dBi" 2 DEC IN-ROW
  S" Receive antenna gain" S" dBi" 2 DEC IN-ROW
  S" Other losses" S" dB" 2 DEC IN-ROW
  S" Received power" S" dBm" 2 DEC OUT-ROW
  S" Received power" S" W" 4 SIG OUT-ROW
  S" Into 50 ohms, RMS" S" V" 4 SIG OUT-ROW
  S" S meter" S" " ['] $S-PATH OUT-ROW
  S" Radio horizon:" HEAD-ROW
  S" Antenna height" LENGTH-ROW
  S" The other's height" LENGTH-ROW
  S" Radio horizon" S" " ['] $DISTANCE OUT-ROW
  S" Optical horizon" S" " ['] $DISTANCE OUT-ROW
  S" Distance within it?" S" " ['] $YES-NO OUT-ROW
  ['] PATH-HELP IS SHEET-HELP ;
: PATH ( -- )  PATH-SHEET  ['] PATH-WORK RUN-SHEET ;
