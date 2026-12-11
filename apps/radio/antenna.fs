\ antenna.fs -- wire antennas: the lengths of dipoles, verticals and loops
\ for a frequency (or the frequency of a dipole), and lengths in a feed line.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/antenna.fs  then  ANTENNA

REQUIRE apps/lib/form.fs
REQUIRE apps/lib/radio.fs
DECIMAL

1 CONSTANT A-F    2 CONSTANT A-WL   3 CONSTANT A-K
6 CONSTANT A-DIP  7 CONSTANT A-LEG  8 CONSTANT A-QW  9 CONSTANT A-58  10 CONSTANT A-LOOP
11 CONSTANT A-3H
14 CONSTANT A-VF  15 CONSTANT A-Q   16 CONSTANT A-H

FVALUES WL      \ the wavelength in free space, metres

: ANT-WORK ( -- )
  A-K SET? 0= IF 0.95E0 A-K PRESET THEN
  A-VF SET? 0= IF 0.66E0 A-VF PRESET THEN
  A-F A-DIP LATER 0= IF NO-RESULTS S" Type a frequency, or the length of a dipole" SHEET-NOTE EXIT THEN
  A-F = IF   C0 A-F VAL F/ TO WL  WL A-K VAL F* F2/ A-DIP RESULT    \ from the frequency
        ELSE A-DIP VAL F2* A-K VAL F/ TO WL  C0 WL F/ A-F RESULT THEN  \ from a dipole
  WL A-WL RESULT
  A-DIP VAL F2/ A-LEG RESULT
  WL A-K VAL F* 4E0 F/ A-QW RESULT
  WL A-K VAL F* 0.625E0 F* A-58 RESULT
  WL 1.0217E0 F* A-LOOP RESULT                 \ 1005 / f feet
  WL A-K VAL F* 1.5E0 F* A-3H RESULT
  WL A-VF VAL F* 4E0 F/ A-Q RESULT
  WL A-VF VAL F* F2/ A-H RESULT
  A-F VAL BAND$ DUP IF <$ S" In the " $+ $+ S"  band" $+ $> SHEET-NOTE ELSE 2DROP THEN ;

: ANT-HELP ( -- )
  S" Wire antennas" TEXT-PAGE
  S" Type the frequency in MHz (or 7125k, say), or a" PAGE-LINE
  S" dipole's total length to find the frequency it is" PAGE-LINE
  S" cut for." PAGE-LINE  S" " PAGE-LINE
  S" K shortens a wire from its length in free space," PAGE-LINE
  S" for the end effect: 0.95 gives the usual 468 / f" PAGE-LINE
  S" feet for a half wave (f in MHz), 234 / f for a" PAGE-LINE
  S" quarter wave. A full-wave loop is 1005 / f feet." PAGE-LINE
  S" Cut a little long and trim: insulated wire, height" PAGE-LINE
  S" and nearby things all change the length." PAGE-LINE  S" " PAGE-LINE
  S" An end-fed half wave is cut like the dipole's" PAGE-LINE
  S" total length. Radials of a vertical are usually a" PAGE-LINE
  S" quarter wave too." PAGE-LINE  S" " PAGE-LINE
  S" In a feed line, a wavelength is shorter by the" PAGE-LINE
  S" line's velocity factor: 0.66 for solid PE coax," PAGE-LINE
  S" 0.78 to 0.85 for foam, 0.9 or so for ladder line." PAGE-LINE
  WAIT-PAGE ;

: ANTENNA-SHEET ( -- )   \ set up the sheet
  S" Wire antennas" NEW-SHEET
  S" The frequency, or a dipole's length:" HEAD-ROW
  S" Frequency" 7 RF-ROW
  S" Wavelength" LENGTH-OUT
  S" K, for the end effect" S" " 3 PLAIN IN-ROW
  GAP-ROW
  S" Lengths of wire:" HEAD-ROW
  S" Half-wave dipole" LENGTH-ROW
  S" Each leg" LENGTH-OUT
  S" Quarter-wave vertical" LENGTH-OUT
  S" 5/8-wave vertical" LENGTH-OUT
  S" Full-wave loop" LENGTH-OUT
  S" 3/2-wave dipole" LENGTH-OUT
  GAP-ROW
  S" In a feed line:" HEAD-ROW
  S" Velocity factor" S" " 3 PLAIN IN-ROW
  S" Quarter wave" LENGTH-OUT
  S" Half wave" LENGTH-OUT
  ['] ANT-HELP IS SHEET-HELP
;
: ANTENNA ( -- )  ANTENNA-SHEET  ['] ANT-WORK RUN-SHEET ;
