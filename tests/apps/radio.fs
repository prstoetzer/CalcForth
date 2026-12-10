\ radio.fs -- checks of the radio programs: the country file (from a small
\ made-up file in cty.dat's form), QRZ.com lookups (made-up answers,
\ through web.fs's stand-ins for the web), the logbook's ADIF, the band
\ plan, the RF exposure limits and the EME path loss. The made-up files
\ are in tests/apps/data.
\ From the repository root:   tests/apps/run.sh build/host32/calcforth
\ run.sh names a folder for files written on the way with SCRATCH.

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
[UNDEFINED] SCRATCH [IF] CREATE SCRATCH 100 ALLOT  S" /tmp" SCRATCH PLACE [THEN]
REQUIRE apps/lib/cty.fs      \ kept for all the checks: the logbook uses it too
: SAMPLE-CTY ( -- )  S" tests/apps/data/cty-sample.dat" CTY-FILE 40 PLACE-MAX ;

\ ---------------------------------------------------------------- the country file

MARKER -CTY-
SAMPLE-CTY
: ENTITY-IS ( call u name u -- )   \ the entity a call is in, or (none)
  2OVER 2>R 2SWAP CTY-FIND IF CTY-NAME COUNT ELSE S" (none)" THEN 2SWAP 2R> CHECK$ ;
S" N8HM" S" United States" ENTITY-IS
CTY-CQ 5 = CTY-ITU 8 = AND S" the zones" CHECK  CTY-CONT COUNT S" NA" S" the continent" CHECK$
S" ja1xyz" S" Japan" ENTITY-IS
S" DL/W1ABC" S" Fed. Rep. of Germany" ENTITY-IS
S" W1ABC/VE3" S" Canada" ENTITY-IS
S" VY1AB" S" Canada" ENTITY-IS  CTY-CQ 1 = CTY-ITU 2 = AND S" zones given with a prefix" CHECK
S" KH6ABC" S" Hawaii" ENTITY-IS  CTY-LON -157.48E0 1E-9 S" west is negative" CHECK-NEAR
CTY-LAT 21.12E0 1E-9 S" the latitude" CHECK-NEAR  CTY-UTC -10E0 1E-9 S" hours from UTC" CHECK-NEAR
S" KH6ZZ" S" United States" ENTITY-IS  CTY-EXACT? S" a call listed on its own" CHECK
S" KH6ABC/1" S" United States" ENTITY-IS
S" 4U1UN" S" United Nations HQ" ENTITY-IS
S" ZL1ABC/P" S" New Zealand" ENTITY-IS
S" K1ABC/MM" S" (none)" ENTITY-IS  CTY-WHY 3 = S" at sea" CHECK
S" Q1ABC" S" (none)" ENTITY-IS  CTY-WHY 2 = S" not found" CHECK
S" tests/apps/data/none.dat" CTY-FILE 40 PLACE-MAX
S" N8HM" S" (none)" ENTITY-IS  CTY-WHY 1 = S" no file" CHECK
-CTY-

\ ---------------------------------------------------------------- QRZ.com

MARKER -QRZ-
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/qrz.fs
S" s=expired" S" tests/apps/data/qrz-expired.xml" FAKE-URL
S" callsign=NOCALL" S" tests/apps/data/qrz-none.xml" FAKE-URL
S" callsign=" S" tests/apps/data/qrz-call.xml" FAKE-URL
S" username=" S" tests/apps/data/qrz-login.xml" FAKE-URL
S" W9XYZ" QRZ-LOOKUP QRZ-FAILED = S" no login, no lookup" CHECK
QRZ-FAILED QRZ-ERROR$ S" My station" SEARCH NIP NIP S" no login: what to do" CHECK
S" testuser" 2 SETTING!  S" testpass" 3 SETTING!
S" W9XYZ" QRZ-LOOKUP 0= S" a lookup" CHECK
QRZ-KEY COUNT S" 0123456789abcdef0123456789abcdef" S" the session key" CHECK$
S" fname" QRZ-FIELD S" Pat" S" a field" CHECK$
S" qslmgr" QRZ-FIELD S" Bureau & direct" S" &amp; undone" CHECK$
S" grid" QRZ-FIELD S" EM59dt" S" the grid square" CHECK$
S" nothere" QRZ-FIELD NIP 0= S" a field not there" CHECK
S" NOCALL" QRZ-LOOKUP QRZ-FAILED = S" a call not found" CHECK
QRZ-FAILED QRZ-ERROR$ S" Not found: NOCALL" S" QRZ.com's error" CHECK$
S" expired" QRZ-KEY 64 PLACE-MAX
S" W9XYZ" QRZ-LOOKUP 0= S" logged in again when the session ran out" CHECK
QRZ-KEY COUNT S" 0123456789abcdef0123456789abcdef" S" a new key" CHECK$
-QRZ-

\ ---------------------------------------------------------------- the logbook

MARKER -LOGBOOK-
INCLUDE apps/radio/logbook.fs
SAMPLE-CTY
ALLOT-QSOS S" room for QSOs" CHECK
S" K-1234" MY-REF 20 PLACE-MAX
: ADIF ( c-addr u -- )  BOUNDS ?DO I C@ ADIF-CHAR LOOP ;
0 TO #QSOS  0 TO A-STATE  NEW-RECORD
S" Made up <ADIF_VER:5>3.1.4 <EOH> " ADIF
S" <CALL:5>W9XYZ <QSO_DATE:8>20261210 <TIME_ON:4>1921 <BAND:3>20M <MODE:3>SSB <EOR> " ADIF
S" <call:6>JA1XYZ <qso_date:8>20261209 <time_on:6>235959 <freq:6>14.074 <mode:4>MFSK " ADIF
S" <submode:3>FT4 <my_pota_ref:6>K-1234 <eor>" ADIF
#QSOS 2 = S" two QSOs read" CHECK
0 Q-CALL S" W9XYZ" S" the call" CHECK$  0 Q-MODE S" SSB" S" the mode" CHECK$
0 Q-BAND BAND-NAME S" 20m" S" the band" CHECK$
0 Q-DAYS 2026 12 10 DAYS = S" the date" CHECK  0 Q-MINS 19 60 * 21 + = S" the time" CHECK
0 Q-MINE? 0= S" not at my park" CHECK
1 Q-MODE S" FT4" S" the submode" CHECK$  1 Q-BAND BAND-NAME S" 20m" S" a band from the frequency" CHECK$
1 Q-MINE? S" at my park" CHECK  1 Q-MINS 23 60 * 59 + = S" seconds left out" CHECK
: CLEAR-FIELDS ( -- )  #FIELDS 0 DO 0 I FIELD C! LOOP ;
CLEAR-FIELDS  TRUE TO CONTEST?  2026 12 10 DAYS TO CONTEST-DAYS  0 TO CONTEST-MINS
S" W9XYZ" F-CALL F!  S" 14.250" F-FREQ F!  S" SSB" F-MODE F!
DUPE? 0= S" a dupe" CHECK
S" 7.200" F-FREQ F!  DUPE? -1 = S" another band is not a dupe" CHECK
S" 14.250" F-FREQ F!  20 60 * TO CONTEST-MINS  DUPE? -1 = S" nor one before the contest" CHECK
FALSE TO CONTEST?
\ A QSO written to a file, and read back
S" N0CALL" 0 SETTING!  S" FN31pr" 1 SETTING!
S" 14.080" F-FREQ F!  S" FT4" F-MODE F!  S" -05" F-SENT F!  S" -12" F-RCVD F!  S" Pat" F-NAME F!
S" US-0001" F-REF F!  0 F-EXCH FIELD C!  S" made up" F-NOTE F!
: TEST-ADI ( -- c-addr u )  <$ SCRATCH COUNT $+ S" /test.adi" $+ $> ;
: WRITE-TEST ( -- flag )
  TEST-ADI W/O CREATE-FILE IF DROP FALSE EXIT THEN TO OUT
  ADIF-HEADER  2026 12 10 DAYS 14 60 * 5 + WRITE-QSO  OUT CLOSE-FILE 0= ;
WRITE-TEST S" an ADIF file written" CHECK
4000 CONSTANT /TEXT   CREATE TEXT /TEXT ALLOT   0 VALUE #TEXT
: READ-TEST ( -- )
  TEST-ADI R/O OPEN-FILE IF DROP EXIT THEN >R  TEXT /TEXT R@ READ-FILE DROP TO #TEXT  R> CLOSE-FILE DROP ;
READ-TEST
: WRITTEN? ( c-addr u -- flag )  TEXT #TEXT 2SWAP SEARCH NIP NIP ;
S" <CALL:5>W9XYZ" WRITTEN? S" CALL written" CHECK
S" <QSO_DATE:8>20261210 <TIME_ON:4>1405" WRITTEN? S" date and time written" CHECK
S" <MODE:4>MFSK <SUBMODE:3>FT4" WRITTEN? S" mode and submode written" CHECK
S" <POTA_REF:7>US-0001" WRITTEN? S" a park" CHECK
S" <SOTA_REF" WRITTEN? 0= S" not a summit" CHECK
S" <COUNTRY:13>United States <CQZ:1>5 <ITUZ:1>8 <CONT:2>NA" WRITTEN? S" the entity written" CHECK
S" <STATION_CALLSIGN:6>N0CALL <MY_GRIDSQUARE:6>FN31pr" WRITTEN? S" my station" CHECK
S" <MY_POTA_REF:6>K-1234 <EOR>" WRITTEN? S" my park" CHECK
0 TO #QSOS  0 TO A-STATE  NEW-RECORD  TEXT #TEXT ADIF
#QSOS 1 = S" read back" CHECK  0 Q-MODE S" FT4" S" read back: the mode" CHECK$
0 Q-MINS 14 60 * 5 + = S" read back: the time" CHECK  0 Q-MINE? S" read back: my park" CHECK
FREE-QSOS
-LOGBOOK-

\ ---------------------------------------------------------------- the band plan

MARKER -BANDS-
INCLUDE apps/radio/bands.fs
140100 CL-E MODE-FOR MODE-CWD = S" Extra CW at 14.010" CHECK
140100 CL-G MODE-FOR -1 = S" not General at 14.010" CHECK
142000 CL-G MODE-FOR -1 = S" not General phone at 14.200" CHECK
142000 CL-A MODE-FOR MODE-PHONE = S" Advanced phone at 14.200" CHECK
142500 CL-G MODE-FOR MODE-PHONE = S" General phone at 14.250" CHECK
70500 CL-T MODE-FOR MODE-CW = S" Technician CW at 7.050" CHECK
70500 CL-G MODE-FOR MODE-CWD = S" General CW and data at 7.050" CHECK
284000 CL-T MODE-FOR MODE-PHONE = S" Technician phone at 28.400" CHECK
1465200 BAND-OF 13 = S" 146.52 is on 2 m" CHECK
1465200 CL-T MODE-FOR MODE-ALL = S" all modes at 146.52" CHECK
53320 BAND-OF 4 = S" 60 m" CHECK  53400 CL-G MODE-FOR -1 = S" between 60 m channels" CHECK
140740 FREQ$ S" 14074 kHz" S" a frequency in kHz" CHECK$
1465200 FREQ$ S" 146.520 MHz" S" a frequency in MHz" CHECK$
-BANDS-

\ ---------------------------------------------------------------- RF exposure

MARKER -RFEXP-
INCLUDE apps/radio/rfexp.fs
14E0 UNCONTROLLED 180E0 196E0 F/ 1E-12 S" the public's limit at 14 MHz" CHECK-NEAR
144E0 UNCONTROLLED 0.2E0 1E-12 S" the public's limit at 144 MHz" CHECK-NEAR
440E0 UNCONTROLLED 440E0 1500E0 F/ 1E-12 S" the public's limit at 440 MHz" CHECK-NEAR
2400E0 UNCONTROLLED 1E0 1E-12 S" the public's limit at 2.4 GHz" CHECK-NEAR
14E0 CONTROLLED 900E0 196E0 F/ 1E-12 S" the controlled limit at 14 MHz" CHECK-NEAR
50E0 CONTROLLED 1E0 1E-12 S" the controlled limit at 50 MHz" CHECK-NEAR
14E0 1E0 THRESHOLD 3450E0 196E0 F/ 1E-9 S" exempt below, 14 MHz at 1 m" CHECK-NEAR
146E0 2E0 THRESHOLD 3.83E0 4E0 F* 1E-9 S" exempt below, 146 MHz at 2 m" CHECK-NEAR
1E0 1E0 THRESHOLD 1920E0 1E-9 S" exempt below, 1 MHz at 1 m" CHECK-NEAR
-RFEXP-

\ ---------------------------------------------------------------- EME

MARKER -EME-
INCLUDE apps/radio/eme.fs
1 TO BAND#  384400E0 FDUP PATH-LOSS 252E0 1E0 S" EME path loss at 144 MHz" CHECK-NEAR
384400E0 FDUP PATH-LOSS  3 TO BAND#  384400E0 FDUP PATH-LOSS FSWAP F-
  3E0 FLOG 20E0 F* 1E-9 S" 432 MHz loses 20 log 3 more" CHECK-NEAR
1 TO BAND#  PERIGEE FDUP PATH-LOSS  384400E0 FDUP PATH-LOSS FSWAP F-
  384400E0 PERIGEE F/ FLOG 40E0 F* 1E-9 S" the loss goes as the 4th power" CHECK-NEAR
-EME-

\ ---------------------------------------------------------------- summary

CR .( radio checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
