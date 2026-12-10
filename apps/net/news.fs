\ news.fs -- headlines and stories from news feeds (RSS and Atom).
\   INCLUDE apps/net/news.fs   then   NEWS
\ The feeds are listed in apps/net/feeds.txt, a line each: a name, a bar
\ and the feed's address, as in  BBC News|https://feeds.bbci.co.uk/news/rss.xml
\ A adds a feed and D takes one away. The stories last read are kept on the
\ SD card (apps/net/news.dat), to read again without Wi-Fi.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/view.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/time.fs
DECIMAL

\ ---------------------------------------------------------------- the feeds

: FEEDS-FILE ( -- c-addr u )  S" apps/net/feeds.txt" ;
24 CONSTANT #FEEDS-MAX
CREATE FEED-NAMES #FEEDS-MAX 32 * ALLOT   CREATE FEED-URLS #FEEDS-MAX 160 * ALLOT
0 VALUE #FEEDS
: FEED-NAME ( i -- c-addr u )  32 * FEED-NAMES + COUNT ;
: FEED-URL ( i -- c-addr u )  160 * FEED-URLS + COUNT ;
: FEED+ ( name-addr u url-addr u -- )
  #FEEDS #FEEDS-MAX < 0= IF 2DROP 2DROP EXIT THEN
  #FEEDS 160 * FEED-URLS + 160 PLACE-MAX  #FEEDS 32 * FEED-NAMES + 32 PLACE-MAX
  #FEEDS 1+ TO #FEEDS ;
: FEED- ( i -- )   \ take a feed out of the list
  DUP 1+ #FEEDS < IF
    DUP 1+ 32 * FEED-NAMES + OVER 32 * FEED-NAMES + #FEEDS 2 PICK - 1- 32 * MOVE
    DUP 1+ 160 * FEED-URLS + OVER 160 * FEED-URLS + #FEEDS 2 PICK - 1- 160 * MOVE
  THEN DROP  #FEEDS 1- 0 MAX TO #FEEDS ;
: SAVE-FEEDS ( -- )
  FEEDS-FILE W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  S" \ News feeds: a name, a bar (|), and the feed's address" f WRITE-LINE DROP
  #FEEDS 0 ?DO I FEED-NAME f WRITE-FILE DROP  S" |" f WRITE-FILE DROP  I FEED-URL f WRITE-LINE DROP LOOP
  f CLOSE-FILE DROP ;
: DEFAULT-FEEDS ( -- )
  S" BBC News" S" https://feeds.bbci.co.uk/news/rss.xml" FEED+
  S" BBC World" S" https://feeds.bbci.co.uk/news/world/rss.xml" FEED+
  S" NPR News" S" https://feeds.npr.org/1001/rss.xml" FEED+
  S" Al Jazeera" S" https://www.aljazeera.com/xml/rss/all.xml" FEED+
  S" The Guardian: World" S" https://www.theguardian.com/world/rss" FEED+
  S" Ars Technica" S" https://feeds.arstechnica.com/arstechnica/index" FEED+
  S" Hacker News" S" https://hnrss.org/frontpage" FEED+
  S" NASA" S" https://www.nasa.gov/news-release/feed/" FEED+
  S" ARRL News" S" https://www.arrl.org/news/rss" FEED+
  S" AMSAT" S" https://www.amsat.org/feed/" FEED+ ;
: FEED-LINE ( c-addr u -- )   \ a line of the file: name|address
  TRIM DUP 0= IF 2DROP EXIT THEN
  OVER C@ [CHAR] \ = IF 2DROP EXIT THEN
  2DUP [CHAR] | INDEX-OF DUP 0> IF >R OVER R@ TRIM 2SWAP R> 1+ /STRING TRIM FEED+ ELSE DROP 2DROP THEN ;
CREATE FLINE 200 ALLOT
: LOAD-FEEDS ( -- )
  0 TO #FEEDS
  FEEDS-FILE R/O OPEN-FILE IF DROP DEFAULT-FEEDS SAVE-FEEDS EXIT THEN {: f :}
  BEGIN FLINE 200 f READ-LINE 0= AND WHILE FLINE SWAP FEED-LINE REPEAT DROP
  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- stories

\ A story: when (seconds since 1970, or 0), its title, address and date as
\ counted strings, then its text: two bytes of length, and the text
40 CONSTANT #ITEMS-MAX
CREATE ITEMS #ITEMS-MAX CELLS ALLOT   0 VALUE #ITEMS
40000 CONSTANT /RECS   CREATE RECS /RECS ALLOT   0 VALUE REC-END
2500 CONSTANT /STORY
CREATE NEWS-FEED 32 ALLOT   0 NEWS-FEED C!     \ the feed the stories are from
0 VALUE CUR-FEED   CREATE NEWS-HDR #ITEMS-MAX 2 + CELLS ALLOT
: ITEM ( i -- rec )  CELLS ITEMS + @ ;
: REC-SECS ( rec -- secs )  @ ;
: REC-TITLE ( rec -- c-addr u )  CELL+ COUNT ;
: REC-LINK ( rec -- c-addr u )  CELL+ COUNT + COUNT ;
: REC-DATE ( rec -- c-addr u )  CELL+ COUNT + COUNT + COUNT ;
: REC-TEXT ( rec -- c-addr u )  REC-DATE + DUP C@ OVER 1+ C@ 8 LSHIFT OR SWAP 2 + SWAP ;
: REC-ROOM ( -- u )  RECS /RECS + REC-END - ;

\ The text of the first of some elements an item has
: FIRST-OF ( c-addr u names-addr u -- text-addr text-u true | false )
  2SWAP {: a u :}
  BEGIN DUP WHILE NEXT-TOKEN a u 2SWAP ELEMENT IF 2SWAP 2DROP TRUE EXIT THEN REPEAT 2DROP FALSE ;
: RAW>REC ( c-addr u p max -- p' )   \ text as it is, as a counted string
  {: p max :} TRIM max MIN DUP p C! p 1+ SWAP MOVE  p DUP C@ + 1+ ;
: OUT>REC ( p -- p' )   \ what was written to p+1 by the words of text.fs
  OUT-TRIM OUT-LEN OVER C! OUT-LEN + 1+ ;
: ITEM>REC ( c-addr u -- )   \ one item's XML, made into a story
  REC-ROOM /STORY 600 + < #ITEMS #ITEMS-MAX < 0= OR IF 2DROP EXIT THEN
  {: a u | p :}
  REC-END TO p
  a u S" pubDate published updated dc:date" FIRST-OF IF 2DUP WEB-DATE>SECS 0= IF 0 THEN p !
  ELSE 0 0 0 p ! THEN  p CELL+ TO p                                   ( date-addr u )
  a u S" title" ELEMENT IF p 1+ 200 <OUT XML>OUT ELSE p 1+ 0 <OUT THEN p OUT>REC TO p
  a u S" link" ELEMENT IF DUP 0= IF 2DROP EL-ATTRS #EL-ATTRS S" href" ATTR 0= IF 0 0 THEN THEN
    CDATA DROP XML-UNESCAPE ELSE 0 0 THEN p 250 RAW>REC TO p
  p 40 RAW>REC TO p                                                   \ the date as written
  a u S" content:encoded description summary content" FIRST-OF IF
    p 2 + /STORY 3 - <OUT XML>OUT OUT-TRIM
    OUT-FULL? IF /STORY TO OUT-MAX S" ..." OUT-S THEN
  ELSE p 2 + 0 <OUT THEN
  OUT-LEN p C!  OUT-LEN 8 RSHIFT p 1+ C!  p 2 + OUT-LEN + ALIGNED TO p
  REC-END ITEMS #ITEMS CELLS + !  #ITEMS 1+ TO #ITEMS  p TO REC-END ;

\ Reading a feed as it comes, a buffer at a time: items too big for the
\ buffer are cut short
16384 CONSTANT /FEED   CREATE FEED-BUF /FEED ALLOT
0 VALUE #FB   0 VALUE FFID   0 VALUE FEOF   0 VALUE SKIPPING
CREATE ITEM-OPEN 8 ALLOT   CREATE ITEM-CLOSE 10 ALLOT
: FILL ( -- )   \ until the buffer is full or the feed ends
  BEGIN FEOF 0= #FB /FEED < AND WHILE
    FEED-BUF #FB + /FEED #FB - FFID READ-FILE IF DROP TRUE TO FEOF ELSE
      DUP 0= IF DROP TRUE TO FEOF ELSE #FB + TO #FB THEN THEN
  REPEAT ;
: SHIFT-OUT ( n -- )   \ forget the first n bytes
  #FB MIN DUP >R FEED-BUF + FEED-BUF #FB R@ - MOVE  #FB R> - TO #FB ;
: KEEP-TAIL ( -- )  #FB 16 - 0 MAX SHIFT-OUT ;   \ keep the end, where a tag may be cut
: TAG-END? ( c-addr u -- flag )   \ does a tag's name end here?
  DUP 0= IF 2DROP FALSE EXIT THEN DROP C@ DUP [CHAR] > = SWAP BL 1+ U< OR ;
: ITEM-AT ( -- offset true | false )   \ where the next item starts
  FEED-BUF #FB BEGIN ITEM-OPEN COUNT SEARCH WHILE
    2DUP ITEM-OPEN C@ /STRING TAG-END? IF DROP FEED-BUF - TRUE EXIT THEN  1 /STRING
  REPEAT 2DROP FALSE ;
: ITEM-END ( -- offset true | false )   \ just past the end of the item at the start
  FEED-BUF #FB ITEM-CLOSE COUNT SEARCH IF DROP FEED-BUF - ITEM-CLOSE C@ + TRUE ELSE 2DROP FALSE THEN ;
: FEED-KIND ( -- )   \ RSS has items, Atom has entries
  FEED-BUF #FB 2000 MIN 2DUP S" <feed" SEARCH NIP NIP >R S" <channel" SEARCH NIP NIP 0= R> AND IF
    S" <entry" ITEM-OPEN PLACE  S" </entry>" ITEM-CLOSE PLACE
  ELSE S" <item" ITEM-OPEN PLACE  S" </item>" ITEM-CLOSE PLACE THEN ;
: NOTE-COUNT ( -- )
  $CLEAR S" Reading the feed: " $+ #ITEMS N>$ $+ S"  stories" $+ $@ NOTE-BAR ;
: READ-FEED ( fileid -- )   \ the stories of a feed, from its open file
  TO FFID  0 TO #FB  FALSE TO FEOF  FALSE TO SKIPPING  0 TO #ITEMS  RECS TO REC-END
  FILL FEED-KIND
  BEGIN
    FILL
    SKIPPING IF
      ITEM-END IF SHIFT-OUT FALSE TO SKIPPING ELSE FEOF IF EXIT THEN KEEP-TAIL THEN
    ELSE
      ITEM-AT 0= IF FEOF IF EXIT THEN KEEP-TAIL ELSE
        SHIFT-OUT
        ITEM-END IF DUP FEED-BUF SWAP ITEM>REC SHIFT-OUT NOTE-COUNT
        ELSE #FB /FEED < FEOF 0= AND 0= IF          \ full, or at the end: what there is
          FEED-BUF #FB ITEM>REC NOTE-COUNT  FEOF IF EXIT THEN  TRUE TO SKIPPING  KEEP-TAIL THEN
        THEN
      THEN
    THEN
    #ITEMS #ITEMS-MAX < 0= REC-ROOM /STORY 600 + < OR IF EXIT THEN
  AGAIN ;

\ The stories last read, on the SD card
: NEWS-FILE ( -- c-addr u )  S" apps/net/news.dat" ;
: SAVE-NEWS ( -- )
  NEWS-FILE W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  NEWS-FEED 32 f WRITE-FILE DROP
  #ITEMS 0 ?DO I ITEM RECS - NEWS-HDR I CELLS + ! LOOP
  #ITEMS NEWS-HDR #ITEMS-MAX CELLS + !  REC-END RECS - NEWS-HDR #ITEMS-MAX 1+ CELLS + !
  NEWS-HDR #ITEMS-MAX 2 + CELLS f WRITE-FILE DROP
  RECS REC-END RECS - f WRITE-FILE DROP  f CLOSE-FILE DROP ;
: LOAD-NEWS ( -- flag )
  NEWS-FILE R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f :}
  NEWS-FEED 32 f READ-FILE 2DROP
  NEWS-HDR #ITEMS-MAX 2 + CELLS f READ-FILE 2DROP
  NEWS-HDR #ITEMS-MAX CELLS + @ #ITEMS-MAX MIN 0 MAX TO #ITEMS
  NEWS-HDR #ITEMS-MAX 1+ CELLS + @ /RECS MIN 0 MAX RECS + TO REC-END
  #ITEMS 0 ?DO NEWS-HDR I CELLS + @ RECS + ITEMS I CELLS + ! LOOP
  RECS REC-END RECS - f READ-FILE 2DROP  f CLOSE-FILE DROP  TRUE ;
: FETCH-FEED ( i -- flag )   \ read a feed's stories; false if it could not be had
  >R  S" Fetching the feed..." NOTE-BAR
  R@ FEED-URL WEB-OPEN ?DUP IF NIP R> DROP WEB-ERROR$ NOTE-BAR 1500 MS FALSE EXIT THEN
  DUP READ-FEED CLOSE-FILE DROP
  R> FEED-NAME NEWS-FEED 32 PLACE-MAX  SAVE-NEWS  TRUE ;

\ ---------------------------------------------------------------- the screens

: LOCAL-SHIFT ( -- secs )  LOCAL-NOW UNIX-NOW - ;   \ the clock's time zone
: WHEN$ ( rec -- c-addr u )   \ Thu 10 Dec 14:32, 3h ago -- in local time
  DUP REC-SECS ?DUP 0= IF REC-DATE EXIT THEN
  <$ DUP LOCAL-SHIFT + DUP SECS>DAYS DAY-MONTH$ $+ BL $C+ HH:MM$ $+ S" , " $+
  AGE$ 2DUP S" now" COMPARE IF $+ S"  ago" $+ ELSE $+ THEN DROP $> ;
0 VALUE SROW   0 VALUE SMORE   2VARIABLE SLINE1   2VARIABLE SLINE2
: STORY-ROW ( i row -- )   \ two rows: how old, and the title
  TO SROW ITEM DUP REC-TITLE 47 NEXT-LINE SLINE1 2! 47 NEXT-LINE SLINE2 2! NIP 0<> TO SMORE
  $CLEAR REC-SECS ?DUP IF AGE$ ELSE S" " THEN 4 $RIGHT 2 $SPACES SLINE1 2@ $+  0 SROW 53 $AT-FIELD
  $CLEAR 6 $SPACES SLINE2 2@ $+ SMORE IF S" ..." $+ THEN  0 SROW 1+ 53 $AT-FIELD ;
CREATE STORY 3200 ALLOT
: READ-STORY ( i -- )
  ITEM STORY 3200 <OUT
  1 OUT-C DUP REC-TITLE OUT-S 10 OUT-C 10 OUT-C
  DUP WHEN$ OUT-S 10 OUT-C 10 OUT-C
  DUP REC-TEXT OUT-S 10 OUT-C 10 OUT-C
  REC-LINK DUP IF S" Link: " OUT-S OUT-S ELSE 2DROP THEN
  OUT> NEWS-FEED COUNT VIEW-TEXT ;
: STORIES ( -- )   \ the list of stories; Enter reads one, R fetches them again
  0 TO LIST-TOP  0
  BEGIN
    BLACK FILL-SCREEN
    $CLEAR NEWS-FEED COUNT $+ S"  -- " $+ #ITEMS N>$ $+ S"  stories" $+ $@ TITLE-BAR
    S" Up/Down choose, Enter reads it, R again, Esc feeds" KEY-BAR
    #ITEMS 0= IF WHITE COLOR 2 3 S" No stories." AT-TEXT THEN
    2 TO LIST-H  1 TO LIST-ROW  22 TO LIST-ROWS
    #ITEMS SWAP ['] STORY-ROW LIST-PICK
    CASE
      K-ENTER OF #ITEMS IF DUP READ-STORY THEN ENDOF
      [CHAR] r OF DROP CUR-FEED FETCH-FEED DROP 0 0 TO LIST-TOP ENDOF
      [CHAR] R OF DROP CUR-FEED FETCH-FEED DROP 0 0 TO LIST-TOP ENDOF
      K-ESC OF DROP EXIT ENDOF
    ENDCASE
    #ITEMS 1- MIN 0 MAX
  AGAIN ;
: FEED-ROW ( i row -- )
  {: f row :}
  $CLEAR f FEED-NAME $+ 24 $PAD
  f FEED-URL [CHAR] / SKIP-PAST [CHAR] / SKIP-PAST 2DUP [CHAR] / INDEX-OF DUP 0< IF DROP ELSE NIP THEN
  28 MIN $+  0 row 53 $AT-FIELD ;
: OPEN-FEED ( i -- )
  DUP TO CUR-FEED  DUP FETCH-FEED IF DROP STORIES EXIT THEN
  LOAD-NEWS IF FEED-NAME NEWS-FEED COUNT COMPARE 0= IF STORIES EXIT THEN ELSE DROP THEN
  S" No stories to show -- any key" NOTE-BAR GETKEY DROP ;
: ADD-FEED ( -- )
  S" The feed's name:" ASK-LINE 0= IF 2DROP EXIT THEN TRIM DUP 0= IF 2DROP EXIT THEN
  FLINE 32 PLACE-MAX
  S" Its address (https://...):" 159 ASK-LONG 0= IF 2DROP EXIT THEN TRIM DUP 0= IF 2DROP EXIT THEN
  FLINE COUNT 2SWAP FEED+ SAVE-FEEDS ;
: DROP-FEED ( i -- )
  #FEEDS 0= IF DROP EXIT THEN
  $CLEAR S" Take " $+ DUP FEED-NAME $+ S"  off the list? Y/N" $+ $@ NOTE-BAR
  GETKEY >UPPER [CHAR] Y = IF FEED- SAVE-FEEDS ELSE DROP THEN ;
: NEWS ( -- )
  APP-SCREEN LOAD-FEEDS  0 TO LIST-TOP  0
  BEGIN
    BLACK FILL-SCREEN  S" News feeds" TITLE-BAR
    S" Enter opens a feed   A adds one   D drops one   Esc" KEY-BAR
    1 TO LIST-H  1 TO LIST-ROW  23 TO LIST-ROWS
    #FEEDS SWAP ['] FEED-ROW LIST-PICK
    CASE
      K-ENTER OF #FEEDS IF DUP OPEN-FEED THEN ENDOF
      [CHAR] a OF ADD-FEED ENDOF   [CHAR] A OF ADD-FEED ENDOF
      [CHAR] d OF DUP DROP-FEED ENDOF   [CHAR] D OF DUP DROP-FEED ENDOF
      K-ESC OF DROP END-APP-SCREEN EXIT ENDOF
    ENDCASE
    #FEEDS 1- MIN 0 MAX
  AGAIN ;
