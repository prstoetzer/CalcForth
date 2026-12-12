\ stocks.fs -- a watch list of stocks, indexes, currencies and futures, and
\ a chart of each over a day, a week, a month, half a year, a year or five.
\   INCLUDE apps/net/stocks.fs   then   STOCKS
\ The list is in apps/net/stocks.txt, a symbol a line (AAPL, ^GSPC,
\ EURUSD=X, GC=F ...); A adds one and D takes one away.
\ Prices come from Yahoo Finance's chart service: no key is needed, but it
\ is not an official service, and it can refuse to answer for a while
\ (HTTP 429). Stooq can be used instead with a free key from stooq.com: put
\ STOOQ-KEY yourkey  in apps/net/stocks.cfg, and use Stooq's symbols
\ (aapl.us, ^spx ...). Prices can be delayed; they are not for trading.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/json.fs
REQUIRE apps/lib/time.fs
DECIMAL

CREATE STOOQ$ 48 ALLOT   0 STOOQ$ C!
: STOOQ-KEY ( "key" -- )  PARSE-NAME STOOQ$ 48 PLACE-MAX ;
: STOOQ? ( -- flag )  STOOQ$ C@ 0<> ;

\ ---------------------------------------------------------------- the list

: LIST-FILE ( -- c-addr u )  S" apps/net/stocks.txt" ;
20 CONSTANT #SYMS-MAX
CREATE SYMS #SYMS-MAX 16 * ALLOT   0 VALUE #SYMS
: SYM ( i -- c-addr u )  16 * SYMS + COUNT ;
\ What was last fetched for each: its name, price, close before, and a
\ line of the day's prices (32 points, 0-255)
CREATE Q-NAME #SYMS-MAX 32 * ALLOT   CREATE Q-PRICE #SYMS-MAX FLOATS ALLOT
CREATE Q-PREV #SYMS-MAX FLOATS ALLOT  CREATE Q-SPARK #SYMS-MAX 32 * ALLOT
CREATE Q-#SPARK #SYMS-MAX CELLS ALLOT  CREATE Q-DIGITS #SYMS-MAX CELLS ALLOT
CREATE Q-OK #SYMS-MAX CELLS ALLOT     CREATE Q-CUR #SYMS-MAX 4 * ALLOT
: Q-CLEAR ( i -- )
  DUP 32 * Q-NAME + 0 SWAP C!  DUP CELLS Q-OK + 0 SWAP !  DUP CELLS Q-#SPARK + 0 SWAP !
  DUP CELLS Q-DIGITS + 2 SWAP !  4 * Q-CUR + 0 SWAP C! ;
: SYM+ ( c-addr u -- )
  #SYMS #SYMS-MAX < 0= IF 2DROP EXIT THEN
  #SYMS 16 * SYMS + 16 PLACE-MAX  #SYMS Q-CLEAR  #SYMS 1+ TO #SYMS ;
: SYM- ( i -- )   \ take one out
  DUP 1+ #SYMS < IF
    DUP 1+ 16 * SYMS + OVER 16 * SYMS + #SYMS 2 PICK - 1- 16 * MOVE
    DUP 1+ 32 * Q-NAME + OVER 32 * Q-NAME + #SYMS 2 PICK - 1- 32 * MOVE
    DUP 1+ FLOATS Q-PRICE + OVER FLOATS Q-PRICE + #SYMS 2 PICK - 1- FLOATS MOVE
    DUP 1+ FLOATS Q-PREV + OVER FLOATS Q-PREV + #SYMS 2 PICK - 1- FLOATS MOVE
    DUP 1+ 32 * Q-SPARK + OVER 32 * Q-SPARK + #SYMS 2 PICK - 1- 32 * MOVE
    DUP 1+ CELLS Q-#SPARK + OVER CELLS Q-#SPARK + #SYMS 2 PICK - 1- CELLS MOVE
    DUP 1+ CELLS Q-DIGITS + OVER CELLS Q-DIGITS + #SYMS 2 PICK - 1- CELLS MOVE
    DUP 1+ CELLS Q-OK + OVER CELLS Q-OK + #SYMS 2 PICK - 1- CELLS MOVE
    DUP 1+ 4 * Q-CUR + OVER 4 * Q-CUR + #SYMS 2 PICK - 1- 4 * MOVE
  THEN DROP  #SYMS 1- 0 MAX TO #SYMS ;
: SAVE-SYMS ( -- )
  LIST-FILE W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  #SYMS 0 ?DO I SYM f WRITE-LINE DROP LOOP  f CLOSE-FILE DROP ;
: DEFAULT-SYMS ( -- )
  S" ^GSPC" SYM+  S" ^DJI" SYM+  S" ^IXIC" SYM+  S" AAPL" SYM+  S" MSFT" SYM+
  S" NVDA" SYM+  S" GOOGL" SYM+  S" AMZN" SYM+  S" EURUSD=X" SYM+  S" GC=F" SYM+  S" BTC-USD" SYM+ ;
CREATE SLINE 80 ALLOT
: LOAD-SYMS ( -- )
  0 TO #SYMS
  LIST-FILE R/O OPEN-FILE IF DROP DEFAULT-SYMS SAVE-SYMS EXIT THEN {: f :}
  BEGIN SLINE 80 f READ-LINE 0= AND WHILE SLINE SWAP TRIM DUP IF SYM+ ELSE 2DROP THEN REPEAT DROP
  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- fetching

24000 CONSTANT /SJ   CREATE SJ /SJ ALLOT   0 VALUE #SJ
CREATE SWHY 54 ALLOT   0 SWHY C!
: SJ-PATH ( path-addr u -- c-addr u true | false )  SJ #SJ 2SWAP JSON-PATH ;
: SJ-F ( path-addr u -- true | false ) ( F: -- r | )  SJ-PATH IF JSON>F ELSE FALSE THEN ;
: YAHOO-URL ( sym-addr u range-addr u interval-addr u -- )
  2>R 2>R <URL S" https://query1.finance.yahoo.com/v8/finance/chart/" URL+ URL-ENC+
  S" ?range=" URL+ 2R> URL+ S" &interval=" URL+ 2R> URL+ ;
: FETCH-SJ ( -- flag )   \ the URL made, into SJ; false (with why) if it fails
  0 SWHY C!
  URL> SJ /SJ FETCH ?DUP IF NIP WEB-ERROR$ SWHY 54 PLACE-MAX  0 TO #SJ FALSE EXIT THEN
  TO #SJ
  S" chart.error.description" SJ-PATH IF 2DUP JSON-NULL? 0= IF
      PAD 60 <OUT JSON>OUT OUT> SWHY 54 PLACE-MAX FALSE EXIT THEN 2DROP THEN
  STOOQ? IF TRUE EXIT THEN
  S" chart.result.0.meta" SJ-PATH 0= IF S" No data came back" SWHY 54 PLACE-MAX FALSE EXIT THEN 2DROP
  TRUE ;

\ The points of a chart: times (seconds, UTC) and prices
400 CONSTANT #PTS-MAX
CREATE P-TIME #PTS-MAX CELLS ALLOT   CREATE P-CLOSE #PTS-MAX FLOATS ALLOT
CREATE P-OPEN #PTS-MAX FLOATS ALLOT  CREATE P-HIGH #PTS-MAX FLOATS ALLOT
CREATE P-LOW #PTS-MAX FLOATS ALLOT   CREATE P-VOL #PTS-MAX FLOATS ALLOT   0 VALUE #PTS
0 VALUE GMT-OFFSET   0 VALUE DIGITS
FVALUES M-PRICE M-PREV M-HIGH M-LOW M-52HI M-52LO M-VOL
CREATE M-NAME 40 ALLOT   CREATE M-CUR 8 ALLOT   CREATE M-EXCH 24 ALLOT   0 VALUE M-TIME
-1E0 FCONSTANT NO-PRICE
: >PTS ( path-addr u dest -- )   \ an array of numbers into floats (none for null)
  {: dest | n :}  SJ-PATH IF JSON-ITEMS
    BEGIN n #PTS-MAX < IF JSON-NEXT ELSE FALSE THEN WHILE
      JSON>F 0= IF NO-PRICE THEN dest n FLOATS + F!  n 1+ TO n REPEAT 2DROP THEN ;
: META$ ( path-addr u dest size -- )   \ a string of the meta data
  {: dest size :} SJ-PATH IF dest 1+ size 1- <OUT JSON>OUT OUT-LEN dest C! ELSE 0 dest C! THEN ;
: META-F ( path-addr u -- ) ( F: -- r )  SJ-F 0= IF NO-PRICE THEN ;
: YAHOO-POINTS ( -- )   \ the chart's numbers from Yahoo's answer
  0 TO #PTS
  S" chart.result.0.timestamp" SJ-PATH IF JSON-ITEMS
    BEGIN #PTS #PTS-MAX < IF JSON-NEXT ELSE FALSE THEN WHILE
      JSON>N 0= IF 0 THEN P-TIME #PTS CELLS + !  #PTS 1+ TO #PTS REPEAT 2DROP THEN
  S" chart.result.0.indicators.quote.0.close" P-CLOSE >PTS
  S" chart.result.0.indicators.quote.0.open" P-OPEN >PTS
  S" chart.result.0.indicators.quote.0.high" P-HIGH >PTS
  S" chart.result.0.indicators.quote.0.low" P-LOW >PTS
  S" chart.result.0.indicators.quote.0.volume" P-VOL >PTS
  S" chart.result.0.meta.gmtoffset" SJ-PATH IF JSON>N 0= IF 0 THEN ELSE 0 THEN TO GMT-OFFSET
  S" chart.result.0.meta.priceHint" SJ-PATH IF JSON>N 0= IF 2 THEN ELSE 2 THEN 0 MAX 6 MIN TO DIGITS
  S" chart.result.0.meta.regularMarketPrice" META-F TO M-PRICE
  S" chart.result.0.meta.chartPreviousClose" META-F
  FDUP F0< IF FDROP S" chart.result.0.meta.previousClose" META-F THEN TO M-PREV
  S" chart.result.0.meta.regularMarketDayHigh" META-F TO M-HIGH
  S" chart.result.0.meta.regularMarketDayLow" META-F TO M-LOW
  S" chart.result.0.meta.fiftyTwoWeekHigh" META-F TO M-52HI
  S" chart.result.0.meta.fiftyTwoWeekLow" META-F TO M-52LO
  S" chart.result.0.meta.regularMarketVolume" META-F TO M-VOL
  S" chart.result.0.meta.regularMarketTime" SJ-PATH IF JSON>N 0= IF 0 THEN ELSE 0 THEN TO M-TIME
  S" chart.result.0.meta.longName" M-NAME 40 META$
  M-NAME C@ 0= IF S" chart.result.0.meta.shortName" M-NAME 40 META$ THEN
  S" chart.result.0.meta.currency" M-CUR 8 META$
  S" chart.result.0.meta.fullExchangeName" M-EXCH 24 META$ ;

\ Stooq's answer is CSV: Date,Open,High,Low,Close,Volume
: CSV-FIELD ( c-addr u -- rest-addr rest-u field-addr field-u )
  2DUP [CHAR] , INDEX-OF DUP 0< IF DROP 2DUP + 0 2SWAP EXIT THEN
  >R OVER R@ 2SWAP R> 1+ /STRING 2SWAP ;
: CSV-F ( c-addr u dest -- c-addr' u' )  >R CSV-FIELD >FLOAT 0= IF NO-PRICE THEN R> #PTS FLOATS + F! ;
: STOOQ-POINTS ( -- )
  0 TO #PTS  0 TO GMT-OFFSET  2 TO DIGITS  0 M-NAME C!  0 M-CUR C!  S" Stooq" M-EXCH PLACE
  SJ #SJ BEGIN DUP WHILE
    2DUP 10 INDEX-OF DUP 0< IF DROP DUP THEN >R OVER R@ 2SWAP R> 1+ OVER MIN /STRING 2SWAP
    TRIM DUP 10 >= IF OVER C@ DIGIT? IF DROP
        #PTS #PTS-MAX < IF
          CSV-FIELD ISO>DAYS 0= IF 0 THEN DAY-SECS * 79200 + P-TIME #PTS CELLS + !
          P-OPEN CSV-F P-HIGH CSV-F P-LOW CSV-F P-CLOSE CSV-F P-VOL CSV-F
          #PTS 1+ TO #PTS THEN
      THEN THEN 2DROP
  REPEAT 2DROP
  #PTS IF P-CLOSE #PTS 1- FLOATS + F@ ELSE NO-PRICE THEN TO M-PRICE
  #PTS 1 > IF P-CLOSE #PTS 2 - FLOATS + F@ ELSE NO-PRICE THEN TO M-PREV
  #PTS IF P-TIME #PTS 1- CELLS + @ ELSE 0 THEN TO M-TIME
  #PTS IF P-HIGH #PTS 1- FLOATS + F@ TO M-HIGH  P-LOW #PTS 1- FLOATS + F@ TO M-LOW
    P-VOL #PTS 1- FLOATS + F@ TO M-VOL THEN
  NO-PRICE TO M-52HI  NO-PRICE TO M-52LO ;
: STOOQ-URL ( sym-addr u days char -- )   \ prices by day (d), week (w) or month (m)
  >R >R <URL S" https://stooq.com/q/d/l/?s=" URL+ URL-ENC+  S" &i=" URL+ R> R> SWAP >R URL-C
  S" &d1=" URL+ UNIX-NOW DAY-SECS / R> - CIVIL ROT 4 N>$0 URL+ SWAP 2 N>$0 URL+ 2 N>$0 URL+
  S" &apikey=" URL+ STOOQ$ COUNT URL-ENC+ ;

\ The watch list's numbers for symbol i
FVALUES SP-LO SP-HI SP-K
: SPARK ( i -- )   \ the closes, made into up to 32 points from 0 to 255
  {: s | n :}
  1E30 TO SP-LO  -1E30 TO SP-HI
  #PTS 0 ?DO P-CLOSE I FLOATS + F@ FDUP F0< IF FDROP ELSE
    FDUP SP-LO FMIN TO SP-LO  SP-HI FMAX TO SP-HI THEN LOOP
  0 s CELLS Q-#SPARK + !
  SP-HI SP-LO F> 0= IF EXIT THEN
  255E0 SP-HI SP-LO F- F/ TO SP-K
  #PTS 0 ?DO
    P-CLOSE I FLOATS + F@ FDUP F0< IF FDROP ELSE n 32 < IF
      SP-LO F- SP-K F* F>S 0 MAX 255 MIN  s 32 * Q-SPARK + n + C!  n 1+ TO n ELSE FDROP THEN THEN
  #PTS 31 + 32 / 1 MAX +LOOP
  n s CELLS Q-#SPARK + ! ;
: QUOTE ( i -- )   \ fetch the day for one symbol
  {: s :}
  STOOQ? IF s SYM 10 [CHAR] d STOOQ-URL ELSE s SYM S" 1d" S" 30m" YAHOO-URL THEN
  FETCH-SJ 0= IF FALSE s CELLS Q-OK + ! EXIT THEN
  STOOQ? IF STOOQ-POINTS ELSE YAHOO-POINTS THEN
  M-PRICE s FLOATS Q-PRICE + F!  M-PREV s FLOATS Q-PREV + F!
  M-NAME COUNT s 32 * Q-NAME + 32 PLACE-MAX  M-CUR COUNT s 4 * Q-CUR + 4 PLACE-MAX
  DIGITS s CELLS Q-DIGITS + !  s SPARK
  M-PRICE F0< 0= s CELLS Q-OK + ! ;
0 VALUE QUOTED-AT
: QUOTE-ALL ( -- )
  #SYMS 0 ?DO
    $CLEAR S" Fetching " $+ I 1+ N>$ $+ S"  of " $+ #SYMS N>$ $+ S" : " $+ I SYM $+ $@ NOTE-BAR
    I QUOTE  SWHY C@ IF STOOQ? 0= SWHY COUNT S" 429" SEARCH NIP NIP AND IF LEAVE THEN THEN
  LOOP  UNIX-NOW TO QUOTED-AT ;

\ ---------------------------------------------------------------- numbers

: $PRICE ( digits -- ) ( F: r -- )  FDUP F0< IF FDROP DROP S" --" $+ EXIT THEN F>$ $+ ;
: $CHANGE ( digits -- ) ( F: r -- )   \ +1.25 or -0.50
  FDUP F0< 0= IF [CHAR] + $C+ THEN F>$ $+ ;
: $BIG ( F: r -- )   \ 36.9M, 1.2B, 5,300
  FDUP F0< IF FDROP S" --" $+ EXIT THEN
  FDUP 1E9 F< 0= IF 1E9 F/ 1 F>$ $+ [CHAR] B $C+ EXIT THEN
  FDUP 1E6 F< 0= IF 1E6 F/ 1 F>$ $+ [CHAR] M $C+ EXIT THEN
  FDUP 1E3 F< 0= IF 1E3 F/ 1 F>$ $+ [CHAR] K $C+ EXIT THEN  0 F>$ $+ ;
: UP? ( F: now before -- flag )  F< 0= ;

\ ---------------------------------------------------------------- the list screen

: SPARK-AT ( i x y -- )   \ the day's line, 46 x 20 pixels
  {: s x y | n :}
  s CELLS Q-#SPARK + @ TO n  n 2 < IF EXIT THEN
  s FLOATS Q-PRICE + F@ s FLOATS Q-PREV + F@ UP? IF GREEN ELSE RED THEN COLOR
  n 1 ?DO
    x I 1- 46 * n 1- / +  y 20 + s 32 * Q-SPARK + I + 1- C@ 20 255 */ -
    x I 46 * n 1- / +     y 20 + s 32 * Q-SPARK + I + C@ 20 255 */ -  LINE
  LOOP ;
: PCT ( i -- ) ( F: -- pct )   \ the change since the close before, in percent
  DUP FLOATS Q-PREV + F@ FDUP F0= IF FDROP DROP 0E0 EXIT THEN
  FLOATS Q-PRICE + F@ FOVER F- FSWAP F/ 100E0 F* ;
: SYM-ROW ( i row -- )   \ two rows: symbol, price and change; name; and a line of the day
  {: s row :}
  $CLEAR s SYM $+ 12 $PAD
  s CELLS Q-OK + @ IF
    <$ s CELLS Q-DIGITS + @ s FLOATS Q-PRICE + F@ $PRICE $> 12 $RIGHT
    s FLOATS Q-PREV + F@ F0< 0= IF
      s FLOATS Q-PRICE + F@ s FLOATS Q-PREV + F@ F-  <$ s CELLS Q-DIGITS + @ $CHANGE $> 10 $RIGHT THEN
  THEN 0 row $@ 44 AT-FIELD
  s CELLS Q-OK + @ s FLOATS Q-PREV + F@ F0< 0= AND IF
    s PCT  TEXT-BG @ CYAN <> IF FDUP F0< IF RED ELSE GREEN THEN COLOR THEN
    $CLEAR <$ FDUP F0< 0= IF [CHAR] + $C+ THEN 2 F>$ $+ [CHAR] % $C+ $> 8 $RIGHT  34 row $@ 8 AT-FIELD
  THEN
  TEXT-BG @ CYAN = IF BLACK ELSE LIGHT-GRAY THEN COLOR
  $CLEAR s CELLS Q-OK + @ 0= QUOTED-AT 0<> AND IF S" no data" $+ THEN
  s 32 * Q-NAME + COUNT 30 MIN $+  s 4 * Q-CUR + COUNT DUP IF 32 $PAD $+ ELSE 2DROP THEN
  0 row 1+ $@ 44 AT-FIELD
  TEXT-BG @ COLOR  264 row 12 * 56 24 FILL-RECT
  s CELLS Q-OK + @ IF s 268 row 12 * 2 + SPARK-AT THEN ;

\ ---------------------------------------------------------------- the chart

1 VALUE RANGE#   0 VALUE CUR   0 VALUE CHART-SYM
: RANGE$ ( n -- range-addr u interval-addr u )
  CASE 1 OF S" 1d" S" 5m" ENDOF   2 OF S" 5d" S" 30m" ENDOF   3 OF S" 1mo" S" 1d" ENDOF
    4 OF S" 6mo" S" 1d" ENDOF   5 OF S" 1y" S" 1wk" ENDOF   6 OF S" 5y" S" 1mo" ENDOF
    >R S" max" S" 3mo" R>
  ENDCASE ;
: STOOQ-RANGE ( n -- days char )   \ Stooq has days, weeks or months
  CASE 1 OF 10 [CHAR] d ENDOF   2 OF 10 [CHAR] d ENDOF   3 OF 31 [CHAR] d ENDOF
    4 OF 183 [CHAR] d ENDOF   5 OF 365 [CHAR] d ENDOF   6 OF 1826 [CHAR] w ENDOF
    >R 10950 [CHAR] m R>
  ENDCASE ;
: FETCH-CHART ( -- flag )
  S" Fetching the chart..." NOTE-BAR
  STOOQ? IF CHART-SYM SYM RANGE# STOOQ-RANGE STOOQ-URL ELSE CHART-SYM SYM RANGE# RANGE$ YAHOO-URL THEN
  FETCH-SJ 0= IF 0 TO #PTS  0 M-NAME C!  FALSE EXIT THEN
  STOOQ? IF STOOQ-POINTS ELSE YAHOO-POINTS THEN
  #PTS 1- 0 MAX TO CUR  TRUE ;

50 CONSTANT CX0   314 CONSTANT CX1   40 CONSTANT CY0   184 CONSTANT CY1
194 CONSTANT VY0   228 CONSTANT VY1
FVALUES C-LO C-HI V-HI
: PX ( i -- x )  CX1 CX0 - * #PTS 1- 1 MAX / CX0 + ;
: PY ( F: price -- ) ( -- y )  C-LO F- CY1 CY0 - S>F F* C-HI C-LO F- F/ F>S CY1 SWAP - ;
: CLOSE@ ( i -- ) ( F: -- r )  FLOATS P-CLOSE + F@ ;
: SCALE ( -- )   \ the lowest and highest prices, a little wider, and the most traded
  1E30 TO C-LO  -1E30 TO C-HI  0E0 TO V-HI
  #PTS 0 ?DO I CLOSE@ FDUP F0< IF FDROP ELSE FDUP C-LO FMIN TO C-LO C-HI FMAX TO C-HI THEN
    P-VOL I FLOATS + F@ V-HI FMAX TO V-HI LOOP
  RANGE# 1 = M-PREV F0< 0= AND IF M-PREV C-LO FMIN TO C-LO  M-PREV C-HI FMAX TO C-HI THEN
  C-HI C-LO F- FDUP F0= IF FDROP C-HI FABS 0.01E0 F* 0.01E0 FMAX THEN 0.05E0 F*
  FDUP C-LO FSWAP F- TO C-LO  C-HI F+ TO C-HI ;
: BASE-PRICE ( F: -- r )   \ what the change is from: the close before, or the first price
  RANGE# 1 = M-PREV F0< 0= AND IF M-PREV EXIT THEN
  #PTS 0 ?DO I CLOSE@ FDUP F0< 0= IF UNLOOP EXIT THEN FDROP LOOP NO-PRICE ;
: LAST-PRICE ( F: -- r )
  0 #PTS 1- ?DO I CLOSE@ FDUP F0< 0= IF UNLOOP EXIT THEN FDROP -1 +LOOP NO-PRICE ;
: SEG ( i -- )   \ the line from point i-1 to point i
  DUP 1- CLOSE@ FDUP F0< IF FDROP DROP EXIT THEN
  DUP CLOSE@ FDUP F0< IF FDROP FDROP DROP EXIT THEN
  {: i :} PY >R PY  i 1- PX SWAP  i PX R>  LINE ;
: VBAR ( i -- )   \ how much was traded
  {: i | h w :}
  P-VOL i FLOATS + F@ FDUP F0> 0= IF FDROP EXIT THEN
  V-HI F/ VY1 VY0 - S>F F* F>S 1 MAX TO h
  CX1 CX0 - #PTS / 1- 1 MAX 5 MIN TO w
  i PX w 2/ - VY1 h - w h FILL-RECT ;
: LABEL-DIGITS ( -- n )  C-HI 1000E0 F< IF DIGITS ELSE 0 THEN ;
: Y-LABEL ( y -- ) ( F: price -- )   \ a price on the left
  >R $CLEAR LABEL-DIGITS F>$ $+ 0 R> $@ XY-TEXT ;
: WHEN-SHORT$ ( t -- c-addr u )   \ a time on the axis, in the market's time
  GMT-OFFSET +  RANGE# 1 = IF HH:MM$ EXIT THEN
  RANGE# 4 <= IF SECS>DAYS DAY-MONTH$ EXIT THEN
  SECS>DAYS CIVIL DROP <$ MONTH$ $+ BL $C+ N>$ $+ $> ;
: WHEN-LONG$ ( t -- c-addr u )   \ Thu 10 Dec 2026 14:30
  GMT-OFFSET + <$ DUP SECS>DAYS DATE$ $+ RANGE# 3 < IF BL $C+ HH:MM$ $+ ELSE DROP THEN $> ;
: DRAW-CHART ( -- )
  #PTS 2 < IF WHITE COLOR 2 8 S" No chart to show." AT-TEXT EXIT THEN
  SCALE
  DARK-GRAY COLOR  CX0 CY0 CX1 CX0 - 1+ CY1 CY0 - 1+ RECT
  CX0 CY0 CY1 + 2/ CX1 CY0 CY1 + 2/ LINE
  RANGE# 1 = M-PREV F0< 0= AND IF
    GRAY COLOR  M-PREV PY CX1 CX0 DO I OVER PLOT 4 +LOOP DROP THEN
  V-HI F0> IF NAVY COLOR #PTS 0 ?DO I VBAR LOOP THEN
  CYAN COLOR  CUR PX DUP CY0 SWAP VY1 LINE
  LAST-PRICE BASE-PRICE UP? IF GREEN ELSE RED THEN COLOR
  #PTS 1 MAX 1 ?DO I SEG LOOP
  LIGHT-GRAY COLOR BLACK TEXT-BG !
  C-HI CY0 Y-LABEL  C-LO C-HI F+ 2E0 F/ CY0 CY1 + 2/ 6 - Y-LABEL  C-LO CY1 12 - Y-LABEL
  CX0 VY1 4 + P-TIME @ WHEN-SHORT$ XY-TEXT
  P-TIME #PTS 1- CELLS + @ WHEN-SHORT$ CX1 OVER 6 * - VY1 4 + 2SWAP XY-TEXT ;
: CURSOR-INFO ( -- )   \ the point under the cursor, on row 2
  $CLEAR P-TIME CUR CELLS + @ WHEN-LONG$ $+ 2 $SPACES
  S" C " $+ DIGITS CUR CLOSE@ $PRICE  S"  H " $+ DIGITS P-HIGH CUR FLOATS + F@ $PRICE
  S"  L " $+ DIGITS P-LOW CUR FLOATS + F@ $PRICE
  WHITE COLOR 0 2 $@ 53 AT-FIELD ;
: CHART-INFO ( -- )
  $CLEAR DIGITS M-PRICE $PRICE BL $C+ M-CUR COUNT $+
  WHITE COLOR 0 1 $@ AT-TEXT
  LAST-PRICE BASE-PRICE FOVER FOVER UP? IF GREEN ELSE RED THEN COLOR
  FDUP F0< IF FDROP FDROP ELSE FOVER FOVER F- $CLEAR DIGITS $CHANGE S"  (" $+
    FDUP F0= IF FDROP FDROP 0E0 ELSE FSWAP FOVER F- FSWAP F/ 100E0 F* THEN
    FDUP F0< 0= IF [CHAR] + $C+ THEN 2 F>$ $+ S" %)" $+ 22 1 $@ AT-TEXT THEN
  LIGHT-GRAY COLOR
  $CLEAR S" Day " $+ DIGITS M-LOW $PRICE S"  - " $+ DIGITS M-HIGH $PRICE
  M-52HI F0< 0= IF S"    52 weeks " $+ DIGITS M-52LO $PRICE S"  - " $+ DIGITS M-52HI $PRICE THEN
  0 21 $@ AT-TEXT
  $CLEAR M-VOL F0> IF S" Volume " $+ M-VOL $BIG 3 $SPACES THEN M-EXCH COUNT $+ 0 22 $@ AT-TEXT
  $CLEAR M-TIME IF S" As of " $+ M-TIME WHEN-LONG$ $+ S"  (market time)" $+ THEN 0 23 $@ AT-TEXT ;
: RANGE-NAME$ ( -- c-addr u )
  RANGE# CASE 1 OF S" 1 day" ENDOF   2 OF S" 5 days" ENDOF   3 OF S" 1 month" ENDOF
    4 OF S" 6 months" ENDOF   5 OF S" 1 year" ENDOF   6 OF S" 5 years" ENDOF
    >R S" all" R>
  ENDCASE ;
: CHART-DRAW ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  $CLEAR CHART-SYM SYM $+ S"   " $+ M-NAME COUNT 24 MIN $+ 43 $PAD RANGE-NAME$ 10 $RIGHT $@ TITLE-BAR
  SWHY C@ IF YELLOW COLOR 0 3 SWHY COUNT AT-TEXT ELSE CHART-INFO CURSOR-INFO DRAW-CHART THEN
  S" 1-7: 1d 5d 1m 6m 1y 5y all   Left/Right   Esc" KEY-BAR ;
: CHART ( i -- )   \ the chart of a symbol, until Esc
  TO CHART-SYM  1 TO RANGE#  FETCH-CHART DROP
  BEGIN
    CHART-DRAW
    GETKEY CASE
      K-LEFT OF CUR 1- 0 MAX TO CUR ENDOF
      K-RIGHT OF CUR 1+ #PTS 1- MIN 0 MAX TO CUR ENDOF
      K-HOME OF 0 TO CUR ENDOF
      K-END OF #PTS 1- 0 MAX TO CUR ENDOF
      K-ESC OF EXIT ENDOF
      DUP [CHAR] 1 [CHAR] 8 WITHIN IF DUP [CHAR] 0 - TO RANGE# FETCH-CHART DROP THEN
    ENDCASE
  AGAIN ;

\ ---------------------------------------------------------------- the app

: ADD-SYM ( -- )
  S" A symbol to add (AAPL, ^GSPC, EURUSD=X, GC=F):" ASK-LINE 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP EXIT THEN
  STOOQ? 0= IF 2DUP BOUNDS ?DO I C@ >UPPER I C! LOOP THEN
  SYM+ SAVE-SYMS  #SYMS 1- QUOTE ;
: DROP-SYM ( i -- )
  #SYMS 0= IF DROP EXIT THEN
  $CLEAR S" Take " $+ DUP SYM $+ S"  off the list? Y/N" $+ $@ NOTE-BAR
  GETKEY >UPPER [CHAR] Y = IF SYM- SAVE-SYMS ELSE DROP THEN ;
: LIST-TITLE ( -- )
  $CLEAR S" Stocks" $+
  QUOTED-AT IF 30 $PAD S" as of " $+ QUOTED-AT LOCAL-NOW UNIX-NOW - +
    DUP SECS>DAYS DAY-MONTH$ $+ BL $C+ HH:MM$ $+ THEN  $@ TITLE-BAR ;
: UPDATE-ALL ( -- )
  NET-READY? 0= IF -322 WEB-ERROR$ SWHY 54 PLACE-MAX EXIT THEN  QUOTE-ALL ;
: STOCKS ( -- )
  APP-SCREEN  0 STOOQ$ C!  S" apps/net/stocks.cfg" ?INCLUDE DROP  LOAD-SYMS
  0 TO QUOTED-AT  0 SWHY C!  0 TO LIST-TOP
  BLACK FILL-SCREEN S" Stocks" TITLE-BAR  UPDATE-ALL
  0 BEGIN
    BLACK FILL-SCREEN BLACK TEXT-BG !  LIST-TITLE
    S" Enter chart  R update  A add  D drop  Esc" KEY-BAR
    SWHY C@ IF YELLOW COLOR 0 23 SWHY COUNT 53 AT-FIELD THEN
    2 TO LIST-H  1 TO LIST-ROW  22 TO LIST-ROWS
    #SYMS SWAP ['] SYM-ROW LIST-PICK
    CASE
      K-ENTER OF #SYMS IF DUP CHART THEN ENDOF
      [CHAR] r OF UPDATE-ALL ENDOF   [CHAR] R OF UPDATE-ALL ENDOF
      [CHAR] a OF ADD-SYM ENDOF   [CHAR] A OF ADD-SYM ENDOF
      [CHAR] d OF DUP DROP-SYM ENDOF   [CHAR] D OF DUP DROP-SYM ENDOF
      K-ESC OF DROP END-APP-SCREEN EXIT ENDOF
    ENDCASE
    #SYMS 1- MIN 0 MAX
  AGAIN ;
