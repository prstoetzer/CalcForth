\ logbook.fs -- a logbook: QSOs typed in as they happen, kept as ADIF in
\ apps/radio/log.adi; the country, zones and beam heading of each call
\ (from cty.dat); dupes for the band, mode and day; your POTA or SOTA
\ reference for an activation; serial numbers for contests; QRZ.com
\ lookups; and ADIF files to upload.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/logbook.fs  then  LOGBOOK
\ Tab or Down goes to the next field, Up the one before; Enter logs the
\ QSO; Esc clears the form, or leaves when it is clear. F1 help.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/radio.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/cty.fs
REQUIRE apps/lib/qrz.fs
DECIMAL

: CHAR-AT ( c-addr u char -- n | -1 )   \ where a character first is
  {: ch :} 0 ?DO DUP I + C@ ch = IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;
: DIGITS ( c-addr u -- n )  0 0 2SWAP >NUMBER 2DROP D>S ;

\ ---------------------------------------------------------------- the QSOs in memory
\ 32 bytes each: days since 1970 (16 bits), minutes of the day (16), band
\ (255 if not known), 1 if it was made from MY-REF, the mode (counted, 8),
\ the call (counted, 14), where its record starts in log.adi (32 bits)

32 CONSTANT /QSO
0 VALUE QSOS   0 VALUE MAX-QSOS   0 VALUE #QSOS
: QSO ( i -- addr )  /QSO * QSOS + ;
: Q-DAYS ( i -- n )  QSO W@ ;
: Q-MINS ( i -- n )  QSO 2 + W@ ;
: Q-BAND ( i -- n )  QSO 4 + C@ ;
: Q-MINE? ( i -- flag )  QSO 5 + C@ 0<> ;
: Q-MODE ( i -- c-addr u )  QSO 6 + COUNT ;
: Q-CALL ( i -- c-addr u )  QSO 14 + COUNT ;
: Q-AT ( i -- n )  QSO 28 + L@ ;
: ALLOT-QSOS ( -- flag )   \ room for 1000 QSOs, or as many as there is memory for
  1000 BEGIN DUP 100 < 0= WHILE
    DUP /QSO * ALLOCATE 0= IF TO QSOS TO MAX-QSOS 0 TO #QSOS TRUE EXIT THEN DROP 2/
  REPEAT DROP FALSE ;
: FREE-QSOS ( -- )  QSOS IF QSOS FREE DROP 0 TO QSOS THEN ;
: ROOM ( -- )   \ when the table is full, the oldest QSO makes way
  #QSOS MAX-QSOS < IF EXIT THEN
  1 QSO 0 QSO #QSOS 1- /QSO * MOVE  #QSOS 1- TO #QSOS ;
\ Add a QSO: call, mode, band, days, minutes, mine?, where its record starts
: ADD-QSO ( call u mode u band days mins mine? at -- )
  ROOM #QSOS QSO {: a :}
  a 28 + L!  0<> 1 AND a 5 + C!  a 2 + W!  a W!  a 4 + C!
  7 MIN a 6 + 8 PLACE-MAX  13 MIN a 14 + 14 PLACE-MAX  #QSOS 1+ TO #QSOS ;

\ ---------------------------------------------------------------- bands and modes

: BAND-NAME ( band -- c-addr u )   \ as ADIF names it: 20m, 70cm
  DUP 0 = IF DROP S" 2190m" EXIT THEN  DUP 21 = IF DROP S" 6cm" EXIT THEN
  DUP 23 = IF DROP S" 1.25cm" EXIT THEN
  DUP #BANDS U< 0= IF DROP S" " EXIT THEN
  (BAND) 2SWAP 2DROP  <$ BOUNDS ?DO I C@ BL <> IF I C@ $C+ THEN LOOP $> ;
: NAME>BAND ( c-addr u -- band )   \ an ADIF band name (in small letters), or 255
  #BANDS 0 DO 2DUP I BAND-NAME COMPARE 0= IF 2DROP I UNLOOP EXIT THEN LOOP 2DROP 255 ;
: MHZ>BAND ( F: mhz -- ) ( -- band )
  1E3 F* F>S  #BANDS 0 DO DUP I (BAND) 2DROP 1+ WITHIN IF DROP I UNLOOP EXIT THEN LOOP DROP 255 ;
: PHONE? ( c-addr u -- flag )   \ SSB, FM or AM: reports are 59, not 599
  2DUP S" SSB" COMPARE 0= >R 2DUP S" FM" COMPARE 0= R> OR >R 2DUP S" AM" COMPARE 0= R> OR >R
  2DUP S" USB" COMPARE 0= R> OR >R S" LSB" COMPARE 0= R> OR ;
: DIGITAL? ( c-addr u -- flag )   \ FT8 and the like, with reports in dB
  2DUP S" FT" PREFIX? >R 2DUP S" JS8" COMPARE 0= R> OR >R 2DUP S" Q65" COMPARE 0= R> OR >R
  S" JT" PREFIX? R> OR ;
\ ADIF puts some modes under another: FT4 is MFSK with the submode FT4
: MODE-PARENT ( c-addr u -- c-addr' u' flag )   \ the mode to write, and whether it has a submode
  2DUP S" FT4" COMPARE 0= >R 2DUP S" JS8" COMPARE 0= R> OR >R 2DUP S" FST4" COMPARE 0= R> OR
  >R 2DUP S" Q65" COMPARE 0= R> OR IF 2DROP S" MFSK" TRUE EXIT THEN
  2DUP S" PSK" PREFIX? IF 2DUP S" PSK" COMPARE IF 2DROP S" PSK" TRUE EXIT THEN THEN
  2DUP S" USB" COMPARE 0= >R 2DUP S" LSB" COMPARE 0= R> OR IF 2DROP S" SSB" TRUE EXIT THEN
  FALSE ;

\ ---------------------------------------------------------------- the form

11 CONSTANT #FIELDS   48 CONSTANT /FIELD
CREATE FIELDS #FIELDS /FIELD * ALLOT
: FIELD ( i -- c-addr )  /FIELD * FIELDS + ;
: F$ ( i -- c-addr u )  FIELD COUNT ;
: F! ( c-addr u i -- )  FIELD /FIELD PLACE-MAX ;
0 CONSTANT F-CALL  1 CONSTANT F-FREQ  2 CONSTANT F-MODE  3 CONSTANT F-SENT  4 CONSTANT F-RCVD
5 CONSTANT F-NAME  6 CONSTANT F-QTH   7 CONSTANT F-GRID  8 CONSTANT F-REF   9 CONSTANT F-EXCH
10 CONSTANT F-NOTE
\ Where each field is: column, row, width, and its label; and how long it can be
: FIELD-AT ( i -- col row width c-addr u )
  CASE
    0 OF 6 2 14 S" Call" ENDOF    1 OF 6 3 10 S" Freq" ENDOF    2 OF 31 3 9 S" Mode" ENDOF
    3 OF 6 4 7 S" Sent" ENDOF     4 OF 19 4 7 S" Rcvd" ENDOF    9 OF 40 4 12 S" Exch" ENDOF
    5 OF 6 5 17 S" Name" ENDOF    6 OF 28 5 24 S" QTH" ENDOF
    7 OF 6 6 9 S" Grid" ENDOF     8 OF 24 6 16 S" Ref" ENDOF
    10 OF 6 7 46 S" Note" ENDOF
    >R 0 0 0 S" " R>
  ENDCASE ;
: FIELD-MAX ( i -- n )
  CASE 0 OF 13 ENDOF 1 OF 10 ENDOF 2 OF 7 ENDOF 3 OF 6 ENDOF 4 OF 6 ENDOF 7 OF 8 ENDOF
       8 OF 16 ENDOF 9 OF 12 ENDOF >R 46 R> ENDCASE ;
: CAPITALS? ( i -- flag )  DUP F-CALL = OVER F-MODE = OR SWAP F-REF = OR ;
: UPPER-FIELD ( i -- )  FIELD COUNT BOUNDS ?DO I C@ >UPPER I C! LOOP ;
: MHZ ( -- flag ) ( F: -- mhz | )  F-FREQ F$ TRIM DUP 0= IF 2DROP FALSE EXIT THEN >FLOAT ;
: FORM-BAND ( -- band )  MHZ IF MHZ>BAND ELSE 255 THEN ;
: REPORT ( -- c-addr u )   \ the usual report for the mode
  F-MODE F$ 2DUP PHONE? IF 2DROP S" 59" EXIT THEN  DIGITAL? IF S" -10" ELSE S" 599" THEN ;
: NEW-QSO ( -- )   \ clear the fields of one QSO, keeping the frequency and mode
  #FIELDS 0 DO I F-FREQ <> I F-MODE <> AND IF 0 I FIELD C! THEN LOOP
  REPORT F-SENT F!  REPORT F-RCVD F! ;
: FORM-EMPTY? ( -- flag )  F-CALL F$ TRIM NIP 0= F-NAME F$ NIP 0= AND F-NOTE F$ NIP 0= AND ;

\ My settings: my reference, contest numbers, kept in apps/radio/logbook.cfg
CREATE MY-REF 20 ALLOT   0 MY-REF C!
0 VALUE CONTEST?   1 VALUE SERIAL   0 VALUE CONTEST-DAYS   0 VALUE CONTEST-MINS
: SOTA? ( c-addr u -- flag )  [CHAR] / CHAR-AT 0< 0= ;
: LOG-CFG ( -- c-addr u )  S" apps/radio/logbook.cfg" ;
CREATE CFG-LN 82 ALLOT
: NUMBER-TOKEN ( c-addr u -- c-addr' u' n )  NEXT-TOKEN DIGITS ;
: CFG-LINE ( c-addr u -- )
  NEXT-TOKEN 2SWAP TRIM 2SWAP
  2DUP S" REF" COMPARE 0= IF 2DROP MY-REF 20 PLACE-MAX EXIT THEN
  2DUP S" FREQ" COMPARE 0= IF 2DROP F-FREQ F! EXIT THEN
  2DUP S" MODE" COMPARE 0= IF 2DROP F-MODE F! EXIT THEN
  2DUP S" CONTEST" COMPARE 0= IF 2DROP
    NUMBER-TOKEN TO SERIAL  NUMBER-TOKEN TO CONTEST-DAYS  NUMBER-TOKEN TO CONTEST-MINS
    2DROP  TRUE TO CONTEST? EXIT THEN
  2DROP 2DROP ;
: LOAD-CFG ( -- )
  LOG-CFG R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN CFG-LN 80 f READ-LINE 0= AND WHILE CFG-LN SWAP CFG-LINE REPEAT DROP  f CLOSE-FILE DROP ;
: SAVE-CFG ( -- )
  LOG-CFG W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  MY-REF C@ IF $CLEAR S" REF " $+ MY-REF COUNT $+ f $WRITE THEN
  $CLEAR S" FREQ " $+ F-FREQ F$ $+ f $WRITE
  $CLEAR S" MODE " $+ F-MODE F$ $+ f $WRITE
  CONTEST? IF $CLEAR S" CONTEST " $+ SERIAL N>$ $+ BL $C+ CONTEST-DAYS N>$ $+ BL $C+
    CONTEST-MINS N>$ $+ f $WRITE THEN
  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- reading log.adi

: LOG-FILE ( -- c-addr u )  S" apps/radio/log.adi" ;
CREATE TAG 34 ALLOT   0 VALUE #TAG   CREATE VAL 66 ALLOT   0 VALUE #VAL
0 VALUE A-STATE   0 VALUE A-LEFT   0 VALUE A-POS   0 VALUE REC-AT
CREATE R-CALL 16 ALLOT   CREATE R-MODE 10 ALLOT   CREATE R-SUB 10 ALLOT   CREATE R-MYREF 20 ALLOT
0 VALUE R-DAYS   0 VALUE R-MINS   0 VALUE R-BAND
FVALUES R-FREQ
: NEW-RECORD ( -- )
  0 R-CALL C!  0 R-MODE C!  0 R-SUB C!  0 R-MYREF C!  0 TO R-DAYS  0 TO R-MINS  255 TO R-BAND
  0E0 TO R-FREQ ;
: MINE? ( c-addr u -- flag )  MY-REF C@ IF MY-REF COUNT COMPARE 0= ELSE 2DROP FALSE THEN ;
: END-RECORD ( -- )
  R-CALL C@ IF
    R-BAND 255 = R-FREQ F0> AND IF R-FREQ MHZ>BAND TO R-BAND THEN
    R-CALL COUNT  R-SUB C@ IF R-SUB ELSE R-MODE THEN COUNT  R-BAND R-DAYS R-MINS
    R-MYREF COUNT MINE?  REC-AT ADD-QSO
  THEN NEW-RECORD ;
: TAG-IS? ( c-addr u -- flag )  TAG #TAG COMPARE 0= ;
CREATE LOW-BUF 34 ALLOT
: LOWER$ ( c-addr u -- c-addr' u' )   \ a copy in small letters
  32 MIN TUCK LOW-BUF SWAP MOVE  LOW-BUF SWAP
  2DUP BOUNDS ?DO I C@ DUP [CHAR] A [CHAR] Z 1+ WITHIN IF 32 + THEN I C! LOOP ;
: END-VALUE ( -- )   \ a field's value has been read
  VAL #VAL TRIM
  S" CALL" TAG-IS? IF 2DUP 14 MIN R-CALL 16 PLACE-MAX THEN
  S" MODE" TAG-IS? IF 2DUP 8 MIN R-MODE 10 PLACE-MAX THEN
  S" SUBMODE" TAG-IS? IF 2DUP 8 MIN R-SUB 10 PLACE-MAX THEN
  S" MY_POTA_REF" TAG-IS? S" MY_SOTA_REF" TAG-IS? OR IF 2DUP R-MYREF 20 PLACE-MAX THEN
  S" BAND" TAG-IS? IF 2DUP LOWER$ NAME>BAND TO R-BAND THEN
  S" FREQ" TAG-IS? IF 2DUP >FLOAT IF TO R-FREQ THEN THEN
  S" QSO_DATE" TAG-IS? IF DUP 8 = IF
    OVER 4 DIGITS  2 PICK 4 + 2 DIGITS  3 PICK 6 + 2 DIGITS  DAYS TO R-DAYS THEN THEN
  S" TIME_ON" TAG-IS? IF DUP 4 < 0= IF OVER 2 DIGITS 60 *  2 PICK 2 + 2 DIGITS + TO R-MINS THEN THEN
  2DROP ;
: END-TAG ( -- )   \ <NAME:length> has been read, in TAG
  TAG #TAG [CHAR] : CHAR-AT  DUP 0< IF DROP #TAG THEN  {: n :}   ( the name's length )
  TAG #TAG  #TAG n 1+ MIN /STRING  2DUP [CHAR] : CHAR-AT DUP 0< IF DROP ELSE NIP THEN DIGITS
  n TO #TAG                                                  ( length )
  S" EOR" TAG-IS? IF DROP END-RECORD  A-POS 1+ TO REC-AT  0 TO A-STATE EXIT THEN
  S" EOH" TAG-IS? IF DROP NEW-RECORD  A-POS 1+ TO REC-AT  0 TO A-STATE EXIT THEN
  DUP 0> IF TO A-LEFT 0 TO #VAL 2 TO A-STATE ELSE DROP 0 TO A-STATE THEN ;
: ADIF-CHAR ( char -- )
  A-STATE CASE
    0 OF [CHAR] < = IF 0 TO #TAG 1 TO A-STATE THEN ENDOF
    1 OF DUP [CHAR] > = IF DROP END-TAG ELSE
           #TAG 32 < IF >UPPER TAG #TAG + C! #TAG 1+ TO #TAG ELSE DROP THEN THEN ENDOF
    2 OF #VAL 64 < IF VAL #VAL + C! #VAL 1+ TO #VAL ELSE DROP THEN
         A-LEFT 1- DUP TO A-LEFT 0= IF END-VALUE 0 TO A-STATE THEN ENDOF
    NIP
  ENDCASE ;
CREATE ADIF-READ 256 ALLOT
: LOAD-LOG ( -- )   \ the QSOs of log.adi into memory
  0 TO #QSOS  0 TO A-STATE  0 TO A-POS  0 TO REC-AT  NEW-RECORD
  LOG-FILE R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN ADIF-READ 256 f READ-FILE IF DROP 0 THEN ?DUP WHILE
    ADIF-READ SWAP BOUNDS ?DO I C@ ADIF-CHAR  A-POS 1+ TO A-POS LOOP
  REPEAT f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- writing log.adi

0 VALUE OUT
: W ( c-addr u -- )  OUT WRITE-FILE DROP ;
CREATE AF-BUF 66 ALLOT
: AF ( value u name u -- )   \ an ADIF field, if it has a value
  2OVER NIP 0= IF 2DROP 2DROP EXIT THEN
  2SWAP 64 MIN TUCK AF-BUF SWAP MOVE  >R            \ (the value may be in the number buffer)
  S" <" W W S" :" W R@ N>$ W S" >" W AF-BUF R> W S"  " W ;
: ADIF-HEADER ( -- )
  S" CalcForth logbook" W 10 PAD C! PAD 1 W
  S" <ADIF_VER:5>3.1.4 <PROGRAMID:9>CalcForth <EOH>" W 10 PAD C! PAD 1 W ;
: OPEN-END ( c-addr u -- at flag )   \ open a file to add to its end, making it if need be
  2DUP R/W OPEN-FILE IF DROP W/O CREATE-FILE IF DROP 0 FALSE EXIT THEN TO OUT ADIF-HEADER
  ELSE NIP NIP TO OUT THEN
  OUT FILE-SIZE DROP 2DUP OUT REPOSITION-FILE DROP D>S TRUE ;
: TODAY ( -- days mins )   \ the date and time now, UTC
  UTC-TIME&DATE {: s m h d mo y :}  y mo d DAYS  h 60 * m + ;
: DATE$ ( days -- c-addr u )   \ 20261210
  CIVIL {: y m d :}  <$ y N>$ $+ m 2 N>$0 $+ d 2 N>$0 $+ $> ;
: TIME$ ( mins -- c-addr u )  60 /MOD <$ 2 N>$0 $+ 2 N>$0 $+ $> ;   \ 1405
: CLOCK$ ( mins -- c-addr u )  60 /MOD <$ 2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+ $> ;   \ 14:05
: WRITE-QSO ( days mins -- )   \ the form as an ADIF record, at the end of OUT
  {: days mins :}
  10 PAD C! PAD 1 W
  F-CALL F$ S" CALL" AF
  days DATE$ S" QSO_DATE" AF  mins TIME$ S" TIME_ON" AF
  FORM-BAND BAND-NAME S" BAND" AF  F-FREQ F$ TRIM S" FREQ" AF
  F-MODE F$ MODE-PARENT IF S" MODE" AF F-MODE F$ S" SUBMODE" AF ELSE S" MODE" AF THEN
  F-SENT F$ S" RST_SENT" AF  F-RCVD F$ S" RST_RCVD" AF
  F-NAME F$ S" NAME" AF  F-QTH F$ S" QTH" AF  F-GRID F$ S" GRIDSQUARE" AF
  F-REF F$ DUP IF 2DUP SOTA? IF S" SOTA_REF" ELSE S" POTA_REF" THEN AF ELSE 2DROP THEN
  CONTEST? IF SERIAL N>$ S" STX" AF  F-EXCH F$ S" SRX_STRING" AF THEN
  F-NOTE F$ S" COMMENT" AF
  F-CALL F$ CTY-FIND IF
    CTY-NAME COUNT S" COUNTRY" AF  CTY-CQ N>$ S" CQZ" AF  CTY-ITU N>$ S" ITUZ" AF
    CTY-CONT COUNT S" CONT" AF THEN
  MY-CALL S" STATION_CALLSIGN" AF  MY-GRID S" MY_GRIDSQUARE" AF
  MY-REF C@ IF MY-REF COUNT 2DUP SOTA? IF S" MY_SOTA_REF" ELSE S" MY_POTA_REF" THEN AF THEN
  S" <EOR>" W ;

\ ---------------------------------------------------------------- dupes and counts

: SAME-QSO? ( ix days mins -- flag )   \ the form's call, band and mode, since then?
  {: ix days mins :}
  ix Q-CALL F-CALL F$ COMPARE IF FALSE EXIT THEN
  ix Q-BAND FORM-BAND <> IF FALSE EXIT THEN
  ix Q-MODE F-MODE F$ COMPARE IF FALSE EXIT THEN
  ix Q-DAYS days > IF TRUE EXIT THEN  ix Q-DAYS days = ix Q-MINS mins < 0= AND ;
: DUPE? ( -- i | -1 )   \ worked already: today (POTA's rule), or in the contest
  CONTEST? IF CONTEST-DAYS CONTEST-MINS ELSE TODAY DROP 0 THEN {: days mins :}
  #QSOS 0 ?DO #QSOS 1- I - DUP days mins SAME-QSO? IF UNLOOP EXIT THEN DROP LOOP -1 ;
: #TODAY ( -- n )  TODAY DROP 0 SWAP #QSOS 0 ?DO I Q-DAYS OVER = IF SWAP 1+ SWAP THEN LOOP DROP ;

\ ---------------------------------------------------------------- the screen

0 VALUE CUR   CREATE INFO 82 ALLOT   0 INFO C!   WHITE VALUE INFO-COLOR
: INFO! ( c-addr u color -- )  TO INFO-COLOR INFO 82 PLACE-MAX ;
: QSO-ROW ( ix row -- )   \ a QSO in the list
  {: ix row :}
  $CLEAR ix Q-DAYS CIVIL ROT DROP SWAP 2 N>$0 $+ [CHAR] - $C+ 2 N>$0 $+ BL $C+
  ix Q-MINS TIME$ $+ S"   " $+ ix Q-CALL $+ 25 $PAD
  ix Q-BAND BAND-NAME $+ 32 $PAD ix Q-MODE $+  ix Q-MINE? IF 40 $PAD MY-REF COUNT $+ THEN
  0 row 53 $AT-FIELD ;
: DRAW-LIST ( -- )
  9 23 CLEAR-ROWS  BLACK TEXT-BG !  GRAY COLOR  0 9 S" Date  UTC   Call              Band   Mode" AT-TEXT
  #QSOS 14 MIN 0 ?DO WHITE COLOR #QSOS 1- I - 10 I + QSO-ROW LOOP
  #QSOS 0= IF GRAY COLOR 0 11 S" No QSOs yet. Type a call and press Enter." AT-TEXT THEN ;
: DRAW-FIELD ( ix -- )
  DUP FIELD-AT {: ix col row w la lu :}
  BLACK TEXT-BG !  LIGHT-GRAY COLOR  col lu - 1- row la lu AT-TEXT
  ix CUR = IF DARK-GRAY ELSE NAVY THEN TEXT-BG !  WHITE COLOR  col row ix F$ w AT-FIELD
  BLACK TEXT-BG ! ;
: DRAW-BAND ( -- )
  BLACK TEXT-BG ! YELLOW COLOR  17 3 FORM-BAND BAND-NAME 7 AT-FIELD ;
: DRAW-TOP ( -- )
  0 1 CLEAR-ROWS  $CLEAR S" Logbook  " $+ MY-CALL $+
  MY-REF C@ IF MY-REF COUNT 2DUP SOTA? IF S"   SOTA " ELSE S"   POTA " THEN $+ $+ THEN
  CONTEST? IF S"   contest" $+ THEN  $@ TITLE-BAR
  NAVY TEXT-BG ! WHITE COLOR
  $CLEAR #QSOS N>$ $+ S"  QSOs, " $+ #TODAY N>$ $+ S"  today" $+
  CLOCK-SET? IF S"   " $+ TODAY NIP CLOCK$ $+ [CHAR] z $C+ THEN  $@ NIP 53 SWAP - 0 $@ AT-TEXT
  BLACK TEXT-BG ! ;
: DRAW-FORM ( -- )
  2 8 CLEAR-ROWS  #FIELDS 0 DO CONTEST? 0= I F-EXCH = AND 0= IF I DRAW-FIELD THEN LOOP
  DRAW-BAND
  CONTEST? IF BLACK TEXT-BG ! LIGHT-GRAY COLOR  27 4 S" Nr" AT-TEXT
    WHITE COLOR 30 4 SERIAL 3 N>$0 AT-TEXT THEN
  INFO C@ IF INFO-COLOR COLOR BLACK TEXT-BG ! 1 8 INFO COUNT 52 MIN AT-TEXT THEN ;
: DRAW-LOG ( -- )
  DRAW-TOP DRAW-FORM DRAW-LIST
  S" Tab, Enter log, F1 help, F2 ref, F4 ADIF, F5 list" KEY-BAR ;

\ ---------------------------------------------------------------- what the keys do

: DUPE-NOTE ( i -- )
  <$ S" DUPE: worked " $+ DUP Q-DAYS CIVIL ROT DROP SWAP 2 N>$0 $+ [CHAR] - $C+ 2 N>$0 $+
  S"  at " $+ Q-MINS TIME$ $+ $> RED INFO! ;
: CHECK-CALL ( -- )   \ after the call is typed: a dupe? where is it?
  F-CALL UPPER-FIELD  0 INFO C!
  F-CALL F$ TRIM NIP 0= IF EXIT THEN
  DUPE? DUP 0< 0= IF DUPE-NOTE EXIT THEN DROP
  F-CALL F$ CTY-FIND IF
    <$ CTY-NAME COUNT $+ S"   " $+ CTY-CONT COUNT $+ S"   CQ " $+ CTY-CQ N>$ $+
    S"   ITU " $+ CTY-ITU N>$ $+
    MY-QTH IF CTY-LAT CTY-LON GC-BEARING  S"   " $+ 0 F>$ $+ S"  deg" $+ THEN $>
    CYAN INFO!
  THEN ;
: NEXT-FIELD ( i dir -- i' )   \ in the order the fields are typed
  {: dir :}
  CASE  \ the order: call sent rcvd [exch] name qth grid ref note freq mode
    F-CALL OF dir 0> IF F-SENT ELSE F-MODE THEN ENDOF
    F-SENT OF dir 0> IF F-RCVD ELSE F-CALL THEN ENDOF
    F-RCVD OF dir 0> IF CONTEST? IF F-EXCH ELSE F-NAME THEN ELSE F-SENT THEN ENDOF
    F-EXCH OF dir 0> IF F-NAME ELSE F-RCVD THEN ENDOF
    F-NAME OF dir 0> IF F-QTH ELSE CONTEST? IF F-EXCH ELSE F-RCVD THEN THEN ENDOF
    F-QTH OF dir 0> IF F-GRID ELSE F-NAME THEN ENDOF
    F-GRID OF dir 0> IF F-REF ELSE F-QTH THEN ENDOF
    F-REF OF dir 0> IF F-NOTE ELSE F-GRID THEN ENDOF
    F-NOTE OF dir 0> IF F-FREQ ELSE F-REF THEN ENDOF
    F-FREQ OF dir 0> IF F-MODE ELSE F-NOTE THEN ENDOF
    F-MODE OF dir 0> IF F-CALL ELSE F-FREQ THEN ENDOF
    >R F-CALL R>
  ENDCASE ;
: LOG-QSO ( -- )
  {: | days mins at :}
  F-CALL UPPER-FIELD  F-CALL F$ TRIM NIP 0= IF S" Type a callsign first" ORANGE INFO! EXIT THEN
  FORM-BAND 255 = IF S" Type the frequency in MHz, such as 14.074" ORANGE INFO!  F-FREQ TO CUR EXIT THEN
  F-MODE F$ TRIM NIP 0= IF S" Type the mode, such as SSB, CW or FT8" ORANGE INFO! F-MODE TO CUR EXIT THEN
  CLOCK-SET? 0= IF S" Set the clock first: the QSO needs the time" ORANGE INFO! EXIT THEN
  TODAY TO mins TO days
  LOG-FILE OPEN-END 0= IF DROP S" Could not write log.adi" RED INFO! EXIT THEN TO at
  days mins WRITE-QSO  OUT CLOSE-FILE DROP
  F-CALL F$ F-MODE F$ FORM-BAND days mins MY-REF C@ 0<> at ADD-QSO
  <$ S" Logged " $+ F-CALL F$ $+ CONTEST? IF S"  nr " $+ SERIAL N>$ $+ THEN $> GREEN INFO!
  CONTEST? IF SERIAL 1+ TO SERIAL THEN
  NEW-QSO SAVE-CFG  F-CALL TO CUR ;
: SET-REF ( -- )
  S" Your POTA or SOTA reference (blank: none):" MY-REF COUNT 18 ASK-EDIT IF
    TRIM MY-REF 20 PLACE-MAX  MY-REF COUNT BOUNDS ?DO I C@ >UPPER I C! LOOP
    SAVE-CFG LOAD-LOG  S" Your reference is set" GREEN INFO!
  ELSE 2DROP THEN ;
: SET-CONTEST ( -- )
  CONTEST? IF FALSE TO CONTEST?  SAVE-CFG  S" Contest numbers are off" GREEN INFO! EXIT THEN
  S" Start sending numbers at:" S" 1" 6 ASK-EDIT IF
    DIGITS 1 MAX TO SERIAL  TODAY TO CONTEST-MINS TO CONTEST-DAYS  TRUE TO CONTEST?
    SAVE-CFG  S" Contest: numbers sent, dupes since now" GREEN INFO!
  ELSE 2DROP THEN ;
: ASK-QRZ ( -- )   \ fill in the name, QTH and grid from QRZ.com
  F-CALL F$ TRIM DUP 0= IF 2DROP EXIT THEN
  S" Asking QRZ.com..." NOTE-BAR
  QRZ-LOOKUP ?DUP IF QRZ-ERROR$ ORANGE INFO! EXIT THEN
  <$ S" fname" QRZ-FIELD $+ $> F-NAME F!
  <$ S" addr2" QRZ-FIELD $+  S" state" QRZ-FIELD DUP IF S" , " $+ $+ ELSE 2DROP THEN $> F-QTH F!
  S" grid" QRZ-FIELD F-GRID F!
  S" From QRZ.com" GREEN INFO! ;

\ ---------------------------------------------------------------- ADIF files and the list

: COPY-QSO ( ix src dst -- )   \ copy a QSO's record from log.adi to another file
  {: ix src dst | from n :}
  ix Q-AT TO from
  ix 1+ #QSOS < IF ix 1+ Q-AT ELSE src FILE-SIZE DROP D>S THEN from - TO n
  from S>D src REPOSITION-FILE DROP
  BEGIN n 0> WHILE
    ADIF-READ n 256 MIN src READ-FILE IF DROP 0 THEN DUP 0= IF DROP EXIT THEN
    ADIF-READ OVER dst WRITE-FILE DROP  n SWAP - TO n
  REPEAT ;
: FILE-NAME$ ( which -- c-addr u )   \ apps/radio/N8HM@US-1234-20261210.adi
  <$ S" apps/radio/" $+
  DUP 1 = IF MY-CALL BOUNDS ?DO I C@ DUP [CHAR] / = IF DROP [CHAR] _ THEN $C+ LOOP
    [CHAR] @ $C+ MY-REF COUNT BOUNDS ?DO I C@ DUP [CHAR] / = IF DROP [CHAR] _ THEN $C+ LOOP
    [CHAR] - $C+ THEN
  DUP 2 = IF S" log-" $+ THEN  DUP 3 = IF S" log-all" $+ ELSE TODAY DROP DATE$ $+ THEN
  DROP S" .adi" $+ $> ;
: WANTED? ( i which -- flag )
  CASE 1 OF DUP Q-MINE? SWAP Q-DAYS TODAY DROP = AND ENDOF
       2 OF Q-DAYS TODAY DROP = ENDOF
       >R DROP TRUE R> ENDCASE ;
: EXPORT ( which -- )   \ 1 this activation, 2 today, 3 everything
  DUP 1 = MY-REF C@ 0= AND IF DROP S" Set your reference first (F2)" ORANGE INFO! EXIT THEN
  {: which | src dst n :}
  LOG-FILE R/O OPEN-FILE IF DROP S" There is no log yet" ORANGE INFO! EXIT THEN TO src
  which FILE-NAME$ W/O CREATE-FILE IF DROP src CLOSE-FILE DROP S" Could not make the file" RED INFO! EXIT THEN
  TO dst  dst TO OUT  ADIF-HEADER
  #QSOS 0 ?DO I which WANTED? IF I src dst COPY-QSO n 1+ TO n THEN LOOP
  10 PAD C! PAD 1 dst WRITE-FILE DROP
  src CLOSE-FILE DROP  dst CLOSE-FILE DROP
  <$ n N>$ $+ S"  QSOs in " $+ which FILE-NAME$ 11 /STRING $+ $> GREEN INFO! ;
: ASK-EXPORT ( -- )
  S" ADIF: 1 this activation, 2 today, 3 all -- Esc" NOTE-BAR
  GETKEY DUP [CHAR] 1 [CHAR] 4 WITHIN IF [CHAR] 0 - EXPORT ELSE DROP THEN ;
: DELETE-QSO ( ix -- )   \ take a QSO out of log.adi, through log.new
  {: ix | src dst from n :}
  LOG-FILE R/O OPEN-FILE IF DROP EXIT THEN TO src
  S" apps/radio/log.new" W/O CREATE-FILE IF DROP src CLOSE-FILE DROP EXIT THEN TO dst
  ix Q-AT TO from  ix 1+ #QSOS < IF ix 1+ Q-AT ELSE src FILE-SIZE DROP D>S THEN from - TO n
  0 BEGIN DUP from < WHILE                                   \ before it
    ADIF-READ from 2 PICK - 256 MIN src READ-FILE IF DROP 0 THEN
    ?DUP 0= IF DROP from ELSE ADIF-READ OVER dst WRITE-FILE DROP + THEN
  REPEAT DROP
  from n + S>D src REPOSITION-FILE DROP                         \ after it
  BEGIN ADIF-READ 256 src READ-FILE IF DROP 0 THEN ?DUP WHILE ADIF-READ SWAP dst WRITE-FILE DROP REPEAT
  src CLOSE-FILE DROP  dst CLOSE-FILE DROP
  LOG-FILE DELETE-FILE DROP  S" apps/radio/log.new" LOG-FILE RENAME-FILE DROP
  LOAD-LOG ;
: LIST-QSO ( n row -- )  SWAP #QSOS 1- SWAP - SWAP QSO-ROW ;
: BROWSE ( -- )   \ the whole log, newest first; Del takes a QSO out
  0 {: cur :}
  BEGIN
    DRAW-TOP DRAW-FORM 9 23 CLEAR-ROWS  BLACK TEXT-BG ! GRAY COLOR
    0 9 S" Date  UTC   Call              Band   Mode" AT-TEXT
    #QSOS 0= IF 0 11 S" The log is empty." AT-TEXT THEN
    S" Up/Down, Del deletes the QSO, Esc back" KEY-BAR
    10 TO LIST-ROW  14 TO LIST-ROWS  0 TO LIST-TOP
    #QSOS cur ['] LIST-QSO LIST-PICK  SWAP TO cur
    1 TO LIST-ROW  23 TO LIST-ROWS
    CASE
      K-DELETE OF #QSOS IF
        <$ S" Delete " $+ #QSOS 1- cur - Q-CALL $+ S" ? Y deletes, any other key keeps" $+ $> NOTE-BAR
        GETKEY DUP [CHAR] y = SWAP [CHAR] Y = OR IF #QSOS 1- cur - DELETE-QSO  cur #QSOS 1- MIN 0 MAX TO cur
          S" Deleted" GREEN INFO! THEN THEN ENDOF
      K-ESC OF EXIT ENDOF
    ENDCASE
  AGAIN ;

: LOG-HELP ( -- )
  S" Logbook" TEXT-PAGE
  S" Type a QSO into the fields; Tab or Down goes to the" PAGE-LINE
  S" next, Up back. Enter logs it, with the time (UTC)," PAGE-LINE
  S" into apps/radio/log.adi (ADIF). The frequency (MHz)" PAGE-LINE
  S" and mode stay for the next QSO. Leaving the call" PAGE-LINE
  S" shows its country and beam heading (cty.dat), or" PAGE-LINE
  S" DUPE if it was worked on that band and mode today" PAGE-LINE
  S" (or since a contest began). Esc clears the form." PAGE-LINE
  S" " PAGE-LINE
  S" F2  your POTA park or SOTA summit, for activations" PAGE-LINE
  S" F3  contest numbers on or off (sent from a number)" PAGE-LINE
  S" F4  an ADIF file of this activation (named the way" PAGE-LINE
  S"     POTA likes: CALL@PARK-DATE.adi), today, or all" PAGE-LINE
  S" F5  the whole log; Del deletes a QSO" PAGE-LINE
  S" F6  QRZ.com fills in the name, QTH and grid" PAGE-LINE
  S" " PAGE-LINE
  S" Ref is the other station's park or summit, if any." PAGE-LINE
  S" Your callsign and grid come from My station." PAGE-LINE
  WAIT-PAGE ;
: EDIT-CUR ( -- )   \ type into the field the cursor is in
  CUR FIELD-AT 2DROP {: col row w :}
  NAVY TEXT-BG !  WHITE COLOR  CUR FIELD-MAX TO LINE-MAX  TRUE TO LINE-MOVES
  CUR F$ col row w EDIT-LINE DROP  CUR F!
  0 TO LINE-MAX  FALSE TO LINE-MOVES  BLACK TEXT-BG !
  CUR CAPITALS? IF CUR UPPER-FIELD THEN ;
: LOGBOOK ( -- )
  APP-SCREEN  STATION-LOAD
  ALLOT-QSOS 0= IF S" Not enough memory -- any key" NOTE-BAR GETKEY DROP END-APP-SCREEN EXIT THEN
  #FIELDS 0 DO 0 I FIELD C! LOOP  0 MY-REF C!  FALSE TO CONTEST?
  LOAD-CFG LOAD-LOG
  F-MODE F$ NIP 0= IF S" SSB" F-MODE F! THEN  NEW-QSO
  F-CALL TO CUR  0 INFO C!
  BEGIN
    DRAW-LOG  EDIT-CUR
    CUR F-MODE = IF F-SENT F$ NIP 0= IF REPORT F-SENT F! REPORT F-RCVD F! THEN THEN
    LINE-KEY CASE
      K-TAB OF CUR F-CALL = IF CHECK-CALL THEN CUR 1 NEXT-FIELD TO CUR ENDOF
      K-DOWN OF CUR F-CALL = IF CHECK-CALL THEN CUR 1 NEXT-FIELD TO CUR ENDOF
      K-UP OF CUR -1 NEXT-FIELD TO CUR ENDOF
      K-ENTER OF LOG-QSO ENDOF
      K-ESC OF FORM-EMPTY? IF FREE-QSOS SAVE-CFG END-APP-SCREEN EXIT THEN
        NEW-QSO 0 INFO C! F-CALL TO CUR ENDOF
      K-F1 OF LOG-HELP ENDOF
      K-F2 OF SET-REF ENDOF
      K-F3 OF SET-CONTEST ENDOF
      K-F4 OF ASK-EXPORT ENDOF
      K-F5 OF BROWSE ENDOF
      K-F6 OF ASK-QRZ ENDOF
    ENDCASE
  AGAIN ;
