\ rfexp.fs -- RF exposure: the FCC's limits for a frequency (47 CFR
\ 1.1310), the power density at a distance from your antenna, how far
\ people must be for it to be within the limits, and whether the station is
\ exempt from an evaluation (1.1307(b)(3)). A far-field estimate, as in the
\ FCC's OET Bulletin 65: closer than a wavelength or so it is only a guide.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/rfexp.fs  then  RFEXP

REQUIRE apps/lib/form.fs
DECIMAL

1 CONSTANT X-P   2 CONSTANT X-G   3 CONSTANT X-F   4 CONSTANT X-MODE   5 CONSTANT X-ON
6 CONSTANT X-GND  7 CONSTANT X-AVG  8 CONSTANT X-EIRP
10 CONSTANT X-LC  11 CONSTANT X-LU  12 CONSTANT X-DC  13 CONSTANT X-DU
15 CONSTANT X-R   16 CONSTANT X-S   17 CONSTANT X-PCT  18 CONSTANT X-ERP  19 CONSTANT X-THR

: MODE-NAME ( i -- c-addr u )
  CASE 0 OF S" SSB, no speech processing" ENDOF 1 OF S" SSB, heavy processing" ENDOF
       2 OF S" CW" ENDOF 3 OF S" FM, RTTY, FT8, data" ENDOF 4 OF S" AM, full carrier" ENDOF
       >R S" ?" R> ENDCASE ;
: DUTY ( -- r )  \ OET-65's duty factors for the modes
  X-MODE CHOICE CASE 0 OF 0.2E0 ENDOF 1 OF 0.5E0 ENDOF 2 OF 0.4E0 ENDOF >R 1E0 R> ENDCASE ;
: GROUND-NAME ( i -- c-addr u )  IF S" no (antenna well up)" ELSE S" yes (OET-65's 2.56)" THEN ;

\ The limits, in mW per square centimetre, for f in MHz
: CONTROLLED ( F: mhz -- mw/cm2 )
  FDUP 3E0 F< IF FDROP 100E0 EXIT THEN  FDUP 30E0 F< IF FSQUARE 900E0 FSWAP F/ EXIT THEN
  FDUP 300E0 F< IF FDROP 1E0 EXIT THEN  FDUP 1500E0 F< IF 300E0 F/ EXIT THEN  FDROP 5E0 ;
: UNCONTROLLED ( F: mhz -- mw/cm2 )
  FDUP 1.34E0 F< IF FDROP 100E0 EXIT THEN  FDUP 30E0 F< IF FSQUARE 180E0 FSWAP F/ EXIT THEN
  FDUP 300E0 F< IF FDROP 0.2E0 EXIT THEN  FDUP 1500E0 F< IF 1500E0 F/ EXIT THEN  FDROP 1E0 ;
\ The ERP below which a station is exempt, at R metres
: THRESHOLD ( F: mhz r -- w )
  FSQUARE FSWAP
  FDUP 1.34E0 F< IF FDROP 1920E0 F* EXIT THEN
  FDUP 30E0 F< IF FSQUARE F/ 3450E0 F* EXIT THEN
  FDUP 300E0 F< IF FDROP 3.83E0 F* EXIT THEN
  FDUP 1500E0 F< IF F* 0.0128E0 F* EXIT THEN  FDROP 19.2E0 F* ;

: K-GROUND ( F: -- k )  X-GND CHOICE IF 1E0 ELSE 2.56E0 THEN ;
: DENSITY ( F: metres -- mw/cm2 )   \ at a distance, from the EIRP worked out
  100E0 F* FSQUARE 4E0 F* PI F*  X-EIRP VAL 1E3 F* K-GROUND F*  FSWAP F/ ;
: SAFE-AT ( F: limit -- metres )   \ the distance at which the density is the limit
  4E0 F* PI F*  X-EIRP VAL 1E3 F* K-GROUND F*  FSWAP F/ FSQRT 100E0 F/ ;

: RF-WORK ( -- )
  X-P SET? X-G SET? AND X-F SET? AND 0= IF
    X-THR 1+ X-AVG DO I KIND ROW-OUT = IF I NO-RESULT THEN LOOP EXIT THEN
  X-F VAL 1E-6 F* FDUP CONTROLLED X-LC RESULT  UNCONTROLLED X-LU RESULT
  X-P VAL DUTY F* X-ON VAL 100E0 F/ F* X-AVG RESULT
  X-AVG VAL X-G VAL 10E0 F/ FALOG F* X-EIRP RESULT
  X-LC VAL SAFE-AT X-DC RESULT  X-LU VAL SAFE-AT X-DU RESULT
  X-EIRP VAL 1.64E0 F/ X-ERP RESULT
  X-R SET? 0= IF X-S NO-RESULT X-PCT NO-RESULT X-THR NO-RESULT EXIT THEN
  X-R VAL DENSITY X-S RESULT
  X-S VAL X-LU VAL F/ 100E0 F* X-PCT RESULT
  X-F VAL 1E-6 F* X-R VAL THRESHOLD X-THR RESULT
  X-R VAL  299.792458E0 X-F VAL 1E-6 F* F/ TWOPI F/  F< IF
    S" Closer than wavelength/2pi: no exemption test" SHEET-NOTE EXIT THEN
  X-ERP VAL X-THR VAL F< IF S" Exempt: the ERP is below the threshold at this distance"
  ELSE S" Not exempt: an evaluation is needed at this distance" THEN SHEET-NOTE ;

: RF-HELP ( -- )
  S" RF exposure" TEXT-PAGE
  S" The FCC's limits on exposure to RF (47 CFR 1.1310)" PAGE-LINE
  S" are averaged over 6 minutes where people know of it" PAGE-LINE
  S" and can control it (you, at your station), and over" PAGE-LINE
  S" 30 minutes for everyone else (neighbours)." PAGE-LINE
  S" " PAGE-LINE
  S" The average power is the power at the antenna (after" PAGE-LINE
  S" the feed line's loss) times the mode's duty factor" PAGE-LINE
  S" times the share of the time you transmit. With the" PAGE-LINE
  S" antenna's gain it gives the EIRP; the density at R" PAGE-LINE
  S" is EIRP k / 4 pi R^2, where k is 2.56 for a strong" PAGE-LINE
  S" reflection from the ground (OET Bulletin 65)." PAGE-LINE
  S" " PAGE-LINE
  S" A station is exempt from an evaluation when its ERP" PAGE-LINE
  S" (EIRP / 1.64) is under the threshold for the nearest" PAGE-LINE
  S" distance to a person (1.1307(b)(3)). These are far-" PAGE-LINE
  S" field estimates: near an antenna, measure or model." PAGE-LINE
  WAIT-PAGE ;

: RFEXP ( -- )
  S" RF exposure" NEW-SHEET
  S" Your station:" HEAD-ROW
  S" Power at the antenna" S" W" 4 SIG IN-ROW
  S" Antenna gain" S" dBi" 2 DEC IN-ROW
  S" Frequency" S" Hz" 6 SIG IN-ROW
  S" Mode" ['] MODE-NAME 5 CHOICE-ROW
  S" Time transmitting" S" %" 1 DEC IN-ROW
  S" Ground reflection" ['] GROUND-NAME 2 CHOICE-ROW
  S" Average power" S" W" 4 SIG OUT-ROW
  S" EIRP, average" S" W" 4 SIG OUT-ROW
  S" Limits, mW/cm2:" HEAD-ROW
  S" Controlled (6 min)" S" mW/cm2" 3 PLAIN OUT-ROW
  S" Uncontrolled (30 min)" S" mW/cm2" 3 PLAIN OUT-ROW
  S" Safe distance, ctl" LENGTH-OUT
  S" Safe distance, unctl" LENGTH-OUT
  S" At a distance:" HEAD-ROW
  S" Distance" LENGTH-ROW
  S" Power density" S" mW/cm2" 3 PLAIN OUT-ROW
  S" Of the uncontrolled" S" %" 3 PLAIN OUT-ROW
  S" ERP, average" S" W" 4 SIG OUT-ROW
  S" Exemption threshold" S" W" 4 SIG OUT-ROW
  100E0 X-P PRESET  2.15E0 X-G PRESET  14.2E6 X-F PRESET  50E0 X-ON PRESET  3E0 X-R PRESET
  ['] RF-HELP IS SHEET-HELP
  ['] RF-WORK RUN-SHEET ;
