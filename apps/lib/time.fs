\ time.fs -- dates and times: days since 1970, weekdays, the names of days
\ and months, Unix time from the clock, and the time anywhere from a POSIX
\ time-zone rule such as EST5EDT,M3.2.0,M11.1.0.
\ CalcForth apps library.   REQUIRE apps/lib/time.fs
\
\   2026 12 10 DAYS .                          \ 20797
\   20797 CIVIL . . .                          \ 10 12 2026
\   20797 WEEKDAY DAY$ TYPE                    \ Thu
\   UNIX-NOW S" CET-1CEST,M3.5.0,M10.5.0/3" TZ-LOCAL  ( local-seconds )
\   TZ-ABBR TYPE                               \ CET or CEST
\
\ Times are seconds since 1970 in a cell, so they run out in 2038 where
\ cells are 32 bits.

REQUIRE apps/lib/util.fs
DECIMAL

\ ---------------------------------------------------------------- dates

\ Days from 1 January 1970 to a date, and back (after Howard Hinnant's
\ civil-date algorithms), for years 0 on
: DAYS ( y m d -- n )
  {: y m d :}
  m 3 < IF y 1- TO y THEN
  y 400 / {: era :}
  y era 400 * - {: yoe :}
  m 2 > IF m 3 - ELSE m 9 + THEN 153 * 2 + 5 / d + 1- {: doy :}
  yoe 365 * yoe 4 / + yoe 100 / - doy +  era 146097 * +  719468 - ;
: CIVIL ( n -- y m d )
  719468 + {: z :}
  z 146097 / {: era :}
  z era 146097 * - {: doe :}
  doe doe 1460 / - doe 36524 / + doe 146096 / - 365 / {: yoe :}
  doe yoe 365 * yoe 4 / + yoe 100 / - - {: doy :}
  doy 5 * 2 + 153 / {: mp :}
  doy mp 153 * 2 + 5 / - 1+ {: d :}
  mp 10 < IF mp 3 + ELSE mp 9 - THEN {: m :}
  yoe era 400 * + m 3 < IF 1+ THEN  m d ;
: WEEKDAY ( n -- 0..6 )  4 + 7 MOD DUP 0< IF 7 + THEN ;   \ 0 is Sunday
: MONTH-DAYS ( y m -- n )   \ days in a month
  2DUP 1 DAYS >R  DUP 12 = IF DROP 1+ 1 ELSE 1+ THEN 1 DAYS R> - ;
: DAY$ ( 0..6 -- c-addr 3 )  3 * S" SunMonTueWedThuFriSat" DROP + 3 ;
: MONTH$ ( 1..12 -- c-addr 3 )  1- 3 * S" JanFebMarAprMayJunJulAugSepOctNovDec" DROP + 3 ;
\ A date written as 2026-12-10 (the start of an ISO time): its day number
: ISO>DAYS ( c-addr u -- n true | false )
  DUP 10 < IF 2DROP FALSE EXIT THEN
  DROP {: a :}
  0 0 a 4 >NUMBER NIP IF 2DROP FALSE EXIT THEN D>S
  0 0 a 5 + 2 >NUMBER NIP IF 2DROP DROP FALSE EXIT THEN D>S
  0 0 a 8 + 2 >NUMBER NIP IF 2DROP 2DROP FALSE EXIT THEN D>S
  DAYS TRUE ;

\ ---------------------------------------------------------------- times

86400 CONSTANT DAY-SECS
: ISO>SECS ( c-addr u -- secs true | false )   \ 2026-12-10T14:05 (the time can be left out)
  2DUP ISO>DAYS 0= IF 2DROP FALSE EXIT THEN DAY-SECS * -ROT
  DUP 16 < IF 2DROP TRUE EXIT THEN
  DROP 11 + {: a :}
  0 0 a 2 >NUMBER 2DROP D>S 3600 * +  0 0 a 3 + 2 >NUMBER 2DROP D>S 60 * +  TRUE ;
: CLOCK>SECS ( s m h d mo y -- secs )   \ as TIME&DATE gives a time
  SWAP ROT DAYS DAY-SECS *  SWAP 3600 * +  SWAP 60 * +  + ;
: UNIX-NOW ( -- secs )  UTC-TIME&DATE CLOCK>SECS ;   \ seconds since 1970, UTC
: LOCAL-NOW ( -- secs )  TIME&DATE CLOCK>SECS ;      \ the same in the clock's time zone
: SECS>DAYS ( secs -- days )  DUP 0< IF DAY-SECS - 1+ THEN DAY-SECS / ;
: SECS>TIME ( secs -- s m h )   \ the time of day
  DAY-SECS MOD DUP 0< IF DAY-SECS + THEN  60 /MOD 60 /MOD ;
: HH:MM$ ( secs -- c-addr u )   \ 14:05
  <$ SECS>TIME 2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+ DROP $> ;
: DATE$ ( days -- c-addr u )   \ Thu 10 Dec 2026
  <$ DUP WEEKDAY DAY$ $+ BL $C+ CIVIL N>$ $+ BL $C+ MONTH$ $+ BL $C+ N>$ $+ $> ;
: DAY-MONTH$ ( days -- c-addr u )   \ Thu 10 Dec
  <$ DUP WEEKDAY DAY$ $+ BL $C+ CIVIL N>$ $+ BL $C+ MONTH$ $+ DROP $> ;

\ ---------------------------------------------------------------- time zones

\ A POSIX rule: the names of standard and summer time, how far west of
\ UTC each is (in seconds), and when summer time starts and ends: month,
\ week (5 for the last) and day (0 Sunday) at a local time
0 VALUE TZ-STD   0 VALUE TZ-DST   0 VALUE TZ-SUMMER?   0 VALUE TZ-IN-SUMMER
CREATE TZ-SNAME 12 ALLOT   CREATE TZ-DNAME 12 ALLOT
CREATE TZ-START 4 CELLS ALLOT   CREATE TZ-END 4 CELLS ALLOT

: SKIP1 ( c-addr u -- c-addr' u' )  DUP IF 1 /STRING THEN ;
: AT? ( c-addr u char -- flag )   \ does the text start with the character?
  OVER IF >R DROP C@ R> = ELSE DROP 2DROP FALSE THEN ;
: TZ-LETTERS ( c-addr u dest -- c-addr' u' )   \ a zone's name: letters, or anything in < >
  {: dest | n :}
  2DUP [CHAR] < AT? IF
    SKIP1 BEGIN n OVER < IF OVER n + C@ [CHAR] > <> ELSE FALSE THEN WHILE n 1+ TO n REPEAT
    OVER n dest 12 PLACE-MAX  n 1+ OVER MIN /STRING EXIT
  THEN
  BEGIN n OVER < IF OVER n + C@ >UPPER [CHAR] A [CHAR] Z 1+ WITHIN ELSE FALSE THEN
  WHILE n 1+ TO n REPEAT
  OVER n dest 12 PLACE-MAX  n /STRING ;
: TZ-NUM ( c-addr u -- c-addr' u' n )   \ digits
  0 >R BEGIN DUP IF OVER C@ DIGIT? ELSE FALSE THEN WHILE R> 10 * + >R 1 /STRING REPEAT R> ;
: TZ-TIME ( c-addr u -- c-addr' u' secs )   \ [+|-]h[:mm[:ss]]
  1 >R
  2DUP [CHAR] - AT? IF R> NEGATE >R SKIP1 ELSE 2DUP [CHAR] + AT? IF SKIP1 THEN THEN
  TZ-NUM 3600 * >R
  2DUP [CHAR] : AT? IF SKIP1 TZ-NUM 60 * R> + >R
    2DUP [CHAR] : AT? IF SKIP1 TZ-NUM R> + >R THEN THEN
  R> R> * ;
: TZ-DATE ( c-addr u dest -- c-addr' u' )   \ Mmonth.week.day[/time]
  {: dest :}
  0 dest !  7200 dest 3 CELLS + !
  2DUP [CHAR] M AT? 0= IF EXIT THEN
  SKIP1 TZ-NUM dest !  SKIP1 TZ-NUM dest CELL+ !  SKIP1 TZ-NUM dest 2 CELLS + !
  2DUP [CHAR] / AT? IF SKIP1 TZ-TIME dest 3 CELLS + ! THEN ;
: TZ-RULE ( c-addr u -- )   \ take a rule to work with
  TRIM  TZ-SNAME TZ-LETTERS  TZ-TIME TO TZ-STD
  0 TZ-DNAME C!  FALSE TO TZ-SUMMER?  TZ-STD TO TZ-DST
  2DUP [CHAR] , AT? 0= OVER 0<> AND IF
    TZ-DNAME TZ-LETTERS
    TZ-DNAME C@ IF
      TZ-STD 3600 - TO TZ-DST
      DUP IF 2DUP [CHAR] , AT? 0= IF TZ-TIME TO TZ-DST THEN THEN
      2DUP [CHAR] , AT? IF SKIP1 TZ-START TZ-DATE SKIP1 TZ-END TZ-DATE
      ELSE S" M3.2.0,M11.1.0" TZ-START TZ-DATE SKIP1 TZ-END TZ-DATE 2DROP THEN
      TZ-START @ 0<> TZ-END @ 0<> AND TO TZ-SUMMER?
    THEN
  THEN 2DROP ;
: TZ-MDAY ( y m week day -- d )   \ the day of the month a rule means
  {: y m w d :}
  d  y m 1 DAYS WEEKDAY -  7 + 7 MOD 1+  w 1- 7 * +
  BEGIN DUP y m MONTH-DAYS > WHILE 7 - REPEAT ;
: TZ-WHEN ( y rule west -- secs )   \ when, in UTC, a change happens in a year
  {: y r west :}
  y  r @  y r @ r CELL+ @ r 2 CELLS + @ TZ-MDAY  DAYS DAY-SECS *  r 3 CELLS + @ +  west + ;
\ The local time for a UTC time under a rule; TZ-ABBR then gives its name
: TZ-LOCAL ( utc c-addr u -- local )
  TZ-RULE {: t | y s e :}
  FALSE TO TZ-IN-SUMMER
  TZ-SUMMER? IF
    t TZ-STD - SECS>DAYS CIVIL 2DROP TO y
    y TZ-START TZ-STD TZ-WHEN TO s  y TZ-END TZ-DST TZ-WHEN TO e
    s e < IF t s < 0= t e < AND ELSE t e < t s < 0= OR THEN TO TZ-IN-SUMMER
  THEN
  t TZ-IN-SUMMER IF TZ-DST ELSE TZ-STD THEN - ;
: TZ-ABBR ( -- c-addr u )  TZ-IN-SUMMER IF TZ-DNAME ELSE TZ-SNAME THEN COUNT ;
: TZ-EAST ( -- secs )  TZ-IN-SUMMER IF TZ-DST ELSE TZ-STD THEN NEGATE ;   \ ahead of UTC
: UTC-OFFSET$ ( secs -- c-addr u )   \ UTC+5:30, UTC-4, UTC
  <$ S" UTC" $+ DUP IF DUP 0< IF [CHAR] - ELSE [CHAR] + THEN $C+
    ABS 60 / 60 /MOD N>$ $+ ?DUP IF [CHAR] : $C+ 2 N>$0 $+ THEN
  ELSE DROP THEN $> ;

\ ---------------------------------------------------------------- dates on the web

: MONTH# ( c-addr u -- 1..12 | 0 )   \ Jan, feb, MARCH ...
  DUP 3 < IF 2DROP 0 EXIT THEN DROP
  13 1 DO DUP 3 I MONTH$ PREFIX? IF DROP I UNLOOP EXIT THEN LOOP DROP 0 ;
: NUM ( c-addr u -- n )  0 0 2SWAP >NUMBER 2DROP D>S ;   \ the digits at the start
: ZONE-SECS ( c-addr u -- secs )   \ how far ahead of UTC a zone is: +0100, -05:00, GMT, EST ...
  DUP 0= IF 2DROP 0 EXIT THEN
  OVER C@ DUP [CHAR] + = SWAP [CHAR] - = OR IF
    OVER C@ [CHAR] - = >R 1 /STRING
    OVER 2 NUM 3600 *  >R 2 /STRING DUP IF OVER C@ [CHAR] : = IF 1 /STRING THEN THEN
    2 MIN NUM 60 * R> +  R> IF NEGATE THEN EXIT THEN
  2DUP S" EDT" COMPARE 0= IF 2DROP -14400 EXIT THEN
  2DUP S" EST" COMPARE 0= OVER 3 = AND IF 2DROP -18000 EXIT THEN
  2DUP S" CDT" COMPARE 0= IF 2DROP -18000 EXIT THEN
  2DUP S" CST" COMPARE 0= IF 2DROP -21600 EXIT THEN
  2DUP S" MDT" COMPARE 0= IF 2DROP -21600 EXIT THEN
  2DUP S" MST" COMPARE 0= IF 2DROP -25200 EXIT THEN
  2DUP S" PDT" COMPARE 0= IF 2DROP -25200 EXIT THEN
  2DUP S" PST" COMPARE 0= IF 2DROP -28800 EXIT THEN
  2DROP 0 ;                                                      \ GMT, UT, UTC, Z
\ "Thu, 10 Dec 2026 13:12:27 GMT" (RSS) to seconds since 1970, UTC
: RFC822>SECS ( c-addr u -- secs true | false )
  TRIM NEXT-TOKEN 2DUP + 1- C@ [CHAR] , = IF 2DROP NEXT-TOKEN THEN   \ past the day's name
  DUP 0= IF 2DROP 2DROP FALSE EXIT THEN NUM {: d :}
  NEXT-TOKEN MONTH# {: m :}
  NEXT-TOKEN NUM DUP 100 < IF 2000 + THEN {: y :}
  m 0= y 1970 < OR IF 2DROP FALSE EXIT THEN
  NEXT-TOKEN {: ta tu :}
  NEXT-TOKEN ZONE-SECS {: z :} 2DROP
  y m d DAYS DAY-SECS *
  tu 2 >= IF ta 2 NUM 3600 * + THEN  tu 5 >= IF ta 3 + 2 NUM 60 * + THEN
  tu 8 >= IF ta 6 + 2 NUM + THEN  z - TRUE ;
\ "2026-12-10T10:00:25-05:00" or "2026-12-10T15:00:25Z" (Atom) to seconds, UTC
: ISO8601>SECS ( c-addr u -- secs true | false )
  TRIM 2DUP ISO>SECS 0= IF 2DROP FALSE EXIT THEN {: a u t :}
  u 19 >= IF a 17 + 2 NUM t + TO t THEN
  u 16 > IF a 16 + u 16 - 0 ?DO DUP I + C@ DUP [CHAR] + = OVER [CHAR] - = OR SWAP [CHAR] Z = OR
      IF I + u 16 - I - ZONE-SECS t SWAP - TO t UNLOOP t TRUE EXIT THEN LOOP DROP THEN
  t TRUE ;
: WEB-DATE>SECS ( c-addr u -- secs true | false )   \ either kind
  TRIM DUP 10 >= IF OVER 4 + C@ [CHAR] - = IF ISO8601>SECS EXIT THEN THEN RFC822>SECS ;
: AGE$ ( secs -- c-addr u )   \ how long ago: now, 5m, 3h, 2d
  UNIX-NOW SWAP - <$ DUP 60 < IF DROP S" now" $+ ELSE
    DUP 3600 < IF 60 / N>$ $+ [CHAR] m $C+ ELSE
    DUP DAY-SECS < IF 3600 / N>$ $+ [CHAR] h $C+ ELSE
    DAY-SECS / N>$ $+ [CHAR] d $C+ THEN THEN THEN $> ;
: AGO+ ( secs -- )   \ add how long ago to the string: now, or 5m ago
  AGE$ 2DUP S" now" COMPARE >R $+ R> IF S"  ago" $+ THEN ;
