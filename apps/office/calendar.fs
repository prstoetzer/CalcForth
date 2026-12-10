\ calendar.fs -- a calendar: a month at a time, with the days that have
\ something on them marked, and what is on the day chosen. The events are
\ lines of apps/office/calendar.txt, which any text editor can change:
\   2026-12-24 18:00 Carols at the church
\   2026-12-25 Christmas Day
\   *-03-14 Sam's birthday          (every year)
\ A CalcForth office program: OFFICE, or  INCLUDE apps/office/calendar.fs  then  CALENDAR
\ Keys: the arrows a day or a week; PgUp/PgDn a month; T today; Enter adds
\ an event; E the day's events, to delete one; F1 help; Esc.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/time.fs
DECIMAL

: CAL-FILE ( -- c-addr u )  S" apps/office/calendar.txt" ;
0 VALUE DAY#   \ the day chosen, as days since 1970

\ ---------------------------------------------------------------- events
CREATE EV-LN 130 ALLOT
: 2DIG ( c-addr -- n | -1 )   \ two digits
  DUP C@ [CHAR] 0 - DUP 10 U< 0= IF 2DROP -1 EXIT THEN
  10 * SWAP 1+ C@ [CHAR] 0 - DUP 10 U< 0= IF 2DROP -1 EXIT THEN + ;
: EV-DATE ( c-addr u -- y m d true | false )   \ 2026-12-24, or *-03-14 (y is 0)
  DUP 7 < IF 2DROP FALSE EXIT THEN
  OVER C@ [CHAR] * = IF DROP 0 SWAP DUP 2 + 2DIG SWAP 5 + 2DIG
  ELSE DUP 10 < IF 2DROP FALSE EXIT THEN
    DROP DUP 4 0 0 2SWAP >NUMBER NIP IF DROP 2DROP FALSE EXIT THEN D>S SWAP
    DUP 5 + 2DIG SWAP 8 + 2DIG THEN
  OVER 1 13 WITHIN OVER 1 32 WITHIN AND IF TRUE ELSE 2DROP DROP FALSE THEN ;
: ON-DAY? ( c-addr u days -- flag )   \ is an event's line for this day?
  >R EV-DATE 0= IF R> DROP FALSE EXIT THEN
  R> CIVIL {: y m d yy mm dd :}  m mm = d dd = AND  y 0= y yy = OR AND ;
: EV-TEXT ( c-addr u -- c-addr' u' )   \ the line without its date
  OVER C@ [CHAR] * = IF 7 ELSE 10 THEN OVER MIN /STRING TRIM ;
\ Run xt ( c-addr u -- ) for each line of the file for a day
: EACH-EVENT ( days xt -- )
  CAL-FILE R/O OPEN-FILE IF DROP 2DROP EXIT THEN {: days xt f :}
  BEGIN EV-LN 128 f READ-LINE 0= AND WHILE
    EV-LN SWAP 2DUP days ON-DAY? IF xt EXECUTE ELSE 2DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP ;
0 VALUE #EV
: COUNT-ONE ( c-addr u -- )  2DROP #EV 1+ TO #EV ;
: EVENTS? ( days -- n )  0 TO #EV ['] COUNT-ONE EACH-EVENT #EV ;
: ADD-EVENT ( c-addr u -- )   \ a line for the day chosen
  CAL-FILE R/W OPEN-FILE IF DROP CAL-FILE W/O CREATE-FILE IF DROP 2DROP EXIT THEN THEN {: f :}
  f FILE-SIZE DROP f REPOSITION-FILE DROP
  <$ DAY# CIVIL ROT N>$ $+ [CHAR] - $C+ SWAP 2 N>$0 $+ [CHAR] - $C+ 2 N>$0 $+ BL $C+ $+ $>
  f WRITE-LINE DROP  f CLOSE-FILE DROP ;
\ Delete the nth event of the day chosen, through calendar.new
: DELETE-EVENT ( n -- )
  CAL-FILE R/O OPEN-FILE IF 2DROP EXIT THEN
  S" apps/office/calendar.new" W/O CREATE-FILE IF DROP CLOSE-FILE DROP DROP EXIT THEN
  {: n src dst | k :}
  BEGIN EV-LN 128 src READ-LINE 0= AND WHILE
    EV-LN SWAP 2DUP DAY# ON-DAY? IF k n = IF 2DROP ELSE dst WRITE-LINE DROP THEN k 1+ TO k
    ELSE dst WRITE-LINE DROP THEN
  REPEAT DROP  src CLOSE-FILE DROP  dst CLOSE-FILE DROP
  CAL-FILE DELETE-FILE DROP  S" apps/office/calendar.new" CAL-FILE RENAME-FILE DROP ;

\ ---------------------------------------------------------------- the month
: TODAY# ( -- days )  LOCAL-NOW SECS>DAYS ;
: FIRST-OF ( days -- days' )  CIVIL DROP 1 DAYS ;   \ the 1st of its month
: NEXT-FIRST ( days -- days' )   \ the 1st of the month after
  CIVIL DROP 1+ DUP 13 = IF DROP 1+ 1 THEN 1 DAYS ;
: MONTH-DAYS ( days -- n )  DUP NEXT-FIRST SWAP FIRST-OF - ;
0 VALUE MASK   0 VALUE MY   0 VALUE MM
: MASK-LINE ( c-addr u -- )   \ a line of the file: its day's bit, if it is in the month shown
  EV-DATE 0= IF EXIT THEN  {: y m d :}
  m MM = y 0= y MY = OR AND IF 1 d LSHIFT MASK OR TO MASK THEN ;
: MONTH-MASK ( days -- mask )
  CIVIL DROP TO MM TO MY  0 TO MASK
  CAL-FILE R/O OPEN-FILE IF DROP 0 EXIT THEN {: f :}
  BEGIN EV-LN 128 f READ-LINE 0= AND WHILE EV-LN SWAP MASK-LINE REPEAT DROP
  f CLOSE-FILE DROP MASK ;
: MONTH-NAME ( m -- c-addr u )
  CASE 1 OF S" January" ENDOF 2 OF S" February" ENDOF 3 OF S" March" ENDOF 4 OF S" April" ENDOF
    5 OF S" May" ENDOF 6 OF S" June" ENDOF 7 OF S" July" ENDOF 8 OF S" August" ENDOF
    9 OF S" September" ENDOF 10 OF S" October" ENDOF 11 OF S" November" ENDOF
    >R S" December" R> ENDCASE ;
: CELL-XY ( n -- x y )   \ the box for the nth cell of the grid
  DUP 7 MOD 45 * 4 +  SWAP 7 / 26 * 36 + ;
: DRAW-DAY ( day first wd mask -- )   \ day is 1 to 31
  {: d first wd mask | x y :}
  d 1- wd + CELL-XY TO y TO x
  first d + 1- DAY# = IF CYAN ELSE DARK-GRAY THEN COLOR  x y 43 24 FILL-RECT
  first d + 1- DAY# = IF CYAN ELSE DARK-GRAY THEN TEXT-BG !
  first d + 1- TODAY# = IF first d + 1- DAY# = IF RED ELSE YELLOW THEN
  ELSE first d + 1- DAY# = IF BLACK ELSE WHITE THEN THEN COLOR
  x 3 + y 2 + d N>$ XY-TEXT
  mask 1 d LSHIFT AND IF GREEN COLOR x 34 + y 16 + 3 FILL-CIRCLE THEN
  BLACK TEXT-BG ! ;
0 VALUE ROW#
: SHOW-EVENT ( c-addr u -- )
  ROW# 23 < IF WHITE COLOR 1 ROW# 2SWAP EV-TEXT 52 MIN AT-TEXT THEN ROW# 1+ TO ROW# ;
: DAY-EVENTS ( -- )   \ under the month: what is on the day chosen
  17 23 CLEAR-ROWS  BLACK TEXT-BG !
  LIGHT-GRAY COLOR 0 17 <$ DAY# DATE$ $+ $> AT-TEXT
  18 TO ROW#  DAY# ['] SHOW-EVENT EACH-EVENT
  ROW# 18 = IF GRAY COLOR 1 18 S" Nothing on (Enter adds an event)" AT-TEXT THEN ;
: DRAW-CAL ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  DAY# CIVIL DROP <$ MONTH-NAME $+ BL $C+ N>$ $+ $> TITLE-BAR
  7 0 DO LIGHT-GRAY COLOR I CELL-XY DROP 12 + 22 I DAY$ XY-TEXT LOOP
  DAY# FIRST-OF DUP WEEKDAY DAY# MONTH-MASK {: first wd mask :}
  DAY# MONTH-DAYS 1+ 1 DO I first wd mask DRAW-DAY LOOP
  DAY-EVENTS
  S" Arrows, PgUp/PgDn month, T today, Enter add, E, Esc" KEY-BAR ;
: MOVE-MONTH ( dir -- )   \ the same day of the month before or after
  DAY# CIVIL {: dir y m d :}
  m dir + DUP 1 < IF 12 + y 1- TO y THEN DUP 12 > IF 12 - y 1+ TO y THEN TO m
  y m 1 DAYS DUP MONTH-DAYS d MIN + 1- TO DAY# ;
: ADD ( -- )
  S" Event (start with a time like 18:00 if it has one):" 100 ASK-LONG
  IF TRIM DUP IF ADD-EVENT ELSE 2DROP THEN ELSE 2DROP THEN ;
CREATE PICKED 130 ALLOT   0 VALUE PICK-N
: NTH-EVENT ( c-addr u -- )   \ for EACH-EVENT: keep the PICK-N th
  PICK-N 0= IF 128 MIN PICKED 130 PLACE-MAX ELSE 2DROP THEN  PICK-N 1- TO PICK-N ;
: EVENT-ROW ( n row -- )   \ for LIST-PICK
  SWAP TO PICK-N  0 PICKED C!  DAY# ['] NTH-EVENT EACH-EVENT
  PICKED COUNT EV-TEXT ROT >R 1 R> 2SWAP 52 AT-FIELD ;
: EDIT-DAY ( -- )   \ choose one of the day's events; Del deletes it
  DAY# EVENTS? DUP 0= IF DROP EXIT THEN
  18 TO LIST-ROW  5 TO LIST-ROWS
  S" Up/Down choose, Del deletes, Esc back" KEY-BAR
  0 ['] EVENT-ROW LIST-PICK  1 TO LIST-ROW 23 TO LIST-ROWS
  K-DELETE = IF S" Delete this event? Y deletes" NOTE-BAR
    GETKEY DUP [CHAR] y = SWAP [CHAR] Y = OR IF DELETE-EVENT ELSE DROP THEN
  ELSE DROP THEN ;
: CAL-HELP ( -- )
  S" Calendar" TEXT-PAGE
  S" The arrows move a day (Left, Right) or a week (Up," PAGE-LINE
  S" Down); PgUp and PgDn a month; T goes to today. Days" PAGE-LINE
  S" with something on them have a green dot." PAGE-LINE
  S" " PAGE-LINE
  S" Enter adds an event to the day chosen. Begin it with" PAGE-LINE
  S" a time if it has one. E lists the day's events: Del" PAGE-LINE
  S" deletes the one chosen." PAGE-LINE
  S" " PAGE-LINE
  S" The events are kept in apps/office/calendar.txt, one" PAGE-LINE
  S" a line: 2026-12-24 18:00 Carols. A line that starts" PAGE-LINE
  S" *-03-14 comes every year, as a birthday does. The" PAGE-LINE
  S" text editor can change the file too." PAGE-LINE
  WAIT-PAGE ;
: CALENDAR ( -- )
  APP-SCREEN  TODAY# TO DAY#
  BEGIN
    DRAW-CAL
    GETKEY CASE
      K-LEFT OF DAY# 1- TO DAY# ENDOF   K-RIGHT OF DAY# 1+ TO DAY# ENDOF
      K-UP OF DAY# 7 - TO DAY# ENDOF    K-DOWN OF DAY# 7 + TO DAY# ENDOF
      K-PRIOR OF -1 MOVE-MONTH ENDOF    K-NEXT OF 1 MOVE-MONTH ENDOF
      [CHAR] t OF TODAY# TO DAY# ENDOF  [CHAR] T OF TODAY# TO DAY# ENDOF
      K-ENTER OF ADD ENDOF
      [CHAR] e OF EDIT-DAY ENDOF  [CHAR] E OF EDIT-DAY ENDOF
      K-F1 OF CAL-HELP ENDOF
      K-ESC OF END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
