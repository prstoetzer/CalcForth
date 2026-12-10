\ dates.fs -- dates: the days, weeks, months and weekdays between two
\ dates; a date plus years, months and days; and a date's weekday, day of
\ the year, ISO week, Julian day, Unix time and that year's Easter.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/dates.fs  then  DATES
\
\ Dates are typed as 2026-12-10, 10 Dec 2026, Dec 10 2026 or today.
\ The calendar is the Gregorian one, also for dates before it began.

REQUIRE apps/lib/form.fs
REQUIRE apps/lib/time.fs
DECIMAL

1 CONSTANT D-FROM  2 CONSTANT D-TO  3 CONSTANT D-DAYS  4 CONSTANT D-WEEKS
5 CONSTANT D-YMD  6 CONSTANT D-WORK
8 CONSTANT D-START  9 CONSTANT D-ADDY  10 CONSTANT D-ADDM  11 CONSTANT D-ADDD
12 CONSTANT D-RESULT
14 CONSTANT D-DATE  15 CONSTANT D-DOW  16 CONSTANT D-DOY  17 CONSTANT D-JD
18 CONSTANT D-UNIX  19 CONSTANT D-EASTER

\ ---------------------------------------------------------------- reading a date

: TODAY ( -- days )  CLOCK-SET? IF LOCAL-NOW SECS>DAYS ELSE 2026 1 1 DAYS THEN ;
: NUMBER? ( c-addr u -- n true | false )
  DUP 0= IF 2DROP FALSE EXIT THEN
  0 0 2SWAP >NUMBER NIP IF 2DROP FALSE ELSE D>S TRUE THEN ;
: NO-COMMA ( c-addr u -- c-addr u' )  DUP IF 2DUP + 1- C@ [CHAR] , = IF 1- THEN THEN ;
\ 2026-12-10, 10 Dec 2026, Thu 10 Dec 2026, Dec 10, 2026 or today
: DATE? ( c-addr u -- flag ) ( F: -- days | )
  TRIM {: | y m d :}
  DUP 0= IF 2DROP FALSE EXIT THEN
  OVER C@ >UPPER [CHAR] T = IF                                     \ t, today
    DUP 1 = IF 2DROP TODAY S>F TRUE EXIT THEN
    OVER 1+ C@ >UPPER [CHAR] O = IF 2DROP TODAY S>F TRUE EXIT THEN
  THEN
  2DUP ISO>DAYS IF NIP NIP S>F TRUE EXIT THEN
  0 TO y  0 TO m  0 TO d
  BEGIN NEXT-TOKEN DUP WHILE
    NO-COMMA 2DUP NUMBER? IF NIP NIP
      DUP 31 > d OR IF TO y ELSE TO d THEN
    ELSE MONTH# ?DUP IF TO m THEN THEN       \ a month; a weekday's name is passed over
  REPEAT 2DROP 2DROP
  m 0= d 0= OR y 0= OR IF FALSE EXIT THEN
  d y m MONTH-DAYS > IF FALSE EXIT THEN
  y m d DAYS S>F TRUE ;

\ ---------------------------------------------------------------- showing

: $DATE ( F: days -- )  F>S DATE$ $+ ;
CREATE WEEKS$ 32 ALLOT   CREATE YMD$ 40 ALLOT   CREATE DOY$ 32 ALLOT
: $WEEKS ( F: r -- )  FDROP WEEKS$ COUNT $+ ;
: $YMD ( F: r -- )    FDROP YMD$ COUNT $+ ;
: $DOY ( F: r -- )    FDROP DOY$ COUNT $+ ;
: DAY-NAME ( 0..6 -- c-addr u )
  CASE 0 OF S" Sunday" ENDOF 1 OF S" Monday" ENDOF 2 OF S" Tuesday" ENDOF
       3 OF S" Wednesday" ENDOF 4 OF S" Thursday" ENDOF 5 OF S" Friday" ENDOF
       S" Saturday" ROT ENDCASE ;
: $DOW ( F: days -- )  F>S WEEKDAY DAY-NAME $+ ;
: $COUNT ( n c-addr u -- )   \ 3 days, 1 day
  2>R DUP N>$ $+ BL $C+ 2R> $+ 1 <> IF [CHAR] s $C+ THEN ;

\ ---------------------------------------------------------------- working out

\ A date plus years and months (keeping the day of the month where it can)
\ and then days
: ADD-TO ( days years months extra -- days' )
  {: s yy mm dd | y m d :}
  s CIVIL TO d TO m TO y
  m 1- mm + S>D 12 FM/MOD  y yy + + TO y  1+ TO m
  y m d  y m MONTH-DAYS MIN  DAYS dd + ;
\ Years, months and days from one date to the other: whole months first
: YMD-BETWEEN ( from to -- )
  {: f t | m y2 m2 d2 y1 m1 d1 :}
  <$ t f < IF [CHAR] - $C+ t f TO t TO f THEN
  t CIVIL TO d2 TO m2 TO y2  f CIVIL TO d1 TO m1 TO y1
  y2 y1 - 12 * m2 + m1 -  d2 d1 < IF 1- THEN TO m
  t  f 0 m 0 ADD-TO -  m 12 /MOD                     ( days months years )
  ?DUP IF S" year" $COUNT S" , " $+ THEN
  ?DUP IF S" month" $COUNT S" , " $+ THEN
  S" day" $COUNT  $> YMD$ 40 PLACE-MAX ;
: WEEKDAYS ( from to -- n )   \ Monday to Friday, from the first date up to the second
  2DUP > IF SWAP RECURSE NEGATE EXIT THEN
  OVER - 7 /MOD 5 * SWAP ( from n left )
  ROT SWAP 0 ?DO DUP I + WEEKDAY 1 6 WITHIN IF SWAP 1+ SWAP THEN LOOP DROP ;
: ISO-WEEK ( days -- week year )
  DUP WEEKDAY ?DUP 0= IF 7 THEN 1- - 3 +       \ the Thursday of its week
  DUP CIVIL 2DROP  TUCK 1 1 DAYS - 7 / 1+ SWAP ;
: EASTER ( year -- days )   \ the Gregorian Easter Sunday (the anonymous algorithm)
  {: y | a b c dd e f g h ii k l mm :}
  y 19 MOD TO a  y 100 / TO b  y 100 MOD TO c  b 4 / TO dd  b 4 MOD TO e
  b 8 + 25 / TO f  b f - 1+ 3 / TO g  a 19 * b + dd - g - 15 + 30 MOD TO h
  c 4 / TO ii  c 4 MOD TO k  32 e 2* + ii 2* + h - k - 7 MOD TO l
  a 11 h * + 22 l * + 451 / TO mm
  y  h l + 7 mm * - 114 + 31 /MOD SWAP 1+ DAYS ;

: VAL-OR-0 ( row -- n )  DUP SET? IF VAL F>S ELSE DROP 0 THEN ;
: BETWEEN ( -- )
  D-FROM SET? D-TO SET? AND 0= IF D-WORK 1+ D-DAYS DO I NO-RESULT LOOP EXIT THEN
  D-FROM VAL F>S D-TO VAL F>S {: f t | n :}
  t f - TO n  n S>F D-DAYS RESULT
  <$ n 0< IF [CHAR] - $C+ THEN
  n ABS 7 /MOD ?DUP IF S" week" $COUNT S"  " $+ THEN S" day" $COUNT
  $> WEEKS$ 32 PLACE-MAX  0E0 D-WEEKS RESULT
  f t YMD-BETWEEN  0E0 D-YMD RESULT
  f t WEEKDAYS S>F D-WORK RESULT ;
: ADDING ( -- )
  D-START SET? 0= IF D-RESULT NO-RESULT EXIT THEN
  D-START VAL F>S D-ADDY VAL-OR-0 D-ADDM VAL-OR-0 D-ADDD VAL-OR-0 ADD-TO S>F D-RESULT RESULT ;
: ABOUT ( -- )
  D-DATE SET? 0= IF D-EASTER 1+ D-DOW DO I NO-RESULT LOOP EXIT THEN
  D-DATE VAL F>S {: n :}
  n S>F D-DOW RESULT
  <$ S" day " $+  n n CIVIL 2DROP 1 1 DAYS - 1+ N>$ $+
  S" , ISO week " $+ n ISO-WEEK SWAP N>$ $+  DUP n CIVIL 2DROP <> IF S"  of " $+ N>$ $+ ELSE DROP THEN
  $> DOY$ 32 PLACE-MAX  0E0 D-DOY RESULT
  n S>F 2440587.5E0 F+ D-JD RESULT
  n S>F 86400E0 F* D-UNIX RESULT
  n CIVIL 2DROP EASTER S>F D-EASTER RESULT ;
: DATES-WORK ( -- )  BETWEEN ADDING ABOUT ;

: DATES-HELP ( -- )
  S" Dates" TEXT-PAGE
  S" Type dates as 2026-12-10, 10 Dec 2026, Dec 10" PAGE-LINE
  S" 2026 or today; Enter changes the one shown." PAGE-LINE  S" " PAGE-LINE
  S" Days and weekdays count from the first date up to" PAGE-LINE
  S" the second, not counting the second; they are" PAGE-LINE
  S" negative if the second is earlier." PAGE-LINE  S" " PAGE-LINE
  S" Adding months keeps the day of the month where it" PAGE-LINE
  S" can: 31 Jan and a month is 28 or 29 Feb. Years," PAGE-LINE
  S" months and days can be negative." PAGE-LINE  S" " PAGE-LINE
  S" ISO weeks start on Monday; week 1 has the year's" PAGE-LINE
  S" first Thursday. The Julian day is at 0h UT, the" PAGE-LINE
  S" Unix time at midnight UTC. Easter is the Western" PAGE-LINE
  S" (Gregorian) one." PAGE-LINE
  WAIT-PAGE ;

: DATE-ROW ( c-addr u -- )  0 0 ['] $DATE IN-ROW  ['] DATE? #ROWS 1- PARSER!  #ROWS 1- AS-SHOWN ;
: DATES ( -- )
  S" Dates" NEW-SHEET
  S" Between two dates" HEAD-ROW
  S" From" DATE-ROW
  S" To" DATE-ROW
  S" Days" 0 0 0 DEC OUT-ROW
  S" Weeks" 0 0 ['] $WEEKS OUT-ROW
  S" Years, months, days" 0 0 ['] $YMD OUT-ROW
  S" Weekdays, Mon-Fri" 0 0 0 DEC OUT-ROW
  S" Add to a date" HEAD-ROW
  S" Start" DATE-ROW
  S" Years" 0 0 0 DEC IN-ROW
  S" Months" 0 0 0 DEC IN-ROW
  S" Days" 0 0 0 DEC IN-ROW
  S" Gives" 0 0 ['] $DATE OUT-ROW
  S" About a date" HEAD-ROW
  S" Date" DATE-ROW
  S" Day of the week" 0 0 ['] $DOW OUT-ROW
  S" Day of the year" 0 0 ['] $DOY OUT-ROW
  S" Julian day" 0 0 1 DEC OUT-ROW
  S" Unix time" S" s" 0 DEC OUT-ROW
  S" Easter that year" 0 0 ['] $DATE OUT-ROW
  TODAY {: t :}
  t S>F D-FROM PRESET
  t CIVIL 2DROP 12 25 DAYS DUP t < IF DROP t CIVIL 2DROP 1+ 12 25 DAYS THEN S>F D-TO PRESET
  t S>F D-START PRESET  0E0 D-ADDY PRESET  0E0 D-ADDM PRESET  100E0 D-ADDD PRESET
  t S>F D-DATE PRESET
  ['] DATES-HELP IS SHEET-HELP
  ['] DATES-WORK RUN-SHEET ;
