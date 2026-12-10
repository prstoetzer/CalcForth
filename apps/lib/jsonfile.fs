\ jsonfile.fs -- JSON too big for memory, read from a file a piece at a
\ time: each object (or array) at a given depth is handed to a word of
\ yours, which reads it with json.fs.
\ CalcForth apps library.   REQUIRE apps/lib/jsonfile.fs
\
\   : SPOT ( c-addr u -- flag )   S" activator" JSON-KEY IF ... THEN TRUE ;
\   S" spots.json" 1 ' SPOT JSON-EACH-FILE      \ each object in [ {..}, {..} ]
\
\ The depth counts the brackets around a value: 1 for the items of an
\ array (or the values of an object) at the top, 2 for those one level
\ down, as the earthquakes in {"type":..,"features":[{..},{..}]}. The word
\ gives true to go on or false to stop. An item longer than JSON-ITEM-MAX
\ bytes is passed over.

REQUIRE apps/lib/json.fs
DECIMAL

2048 VALUE JSON-ITEM-MAX
0 VALUE JI-BUF   0 VALUE #JI   0 VALUE JI-DEPTH   0 VALUE JI-AT   0 VALUE JI-XT
0 VALUE JI-STR   0 VALUE JI-ESC   0 VALUE JI-KEEP   0 VALUE JI-STOP
CREATE JI-READ 256 ALLOT

: JI-C ( char -- )   \ keep a character of the item being read
  JI-KEEP 0= IF DROP EXIT THEN
  #JI JSON-ITEM-MAX < IF JI-BUF #JI + C!  #JI 1+ TO #JI ELSE DROP FALSE TO JI-KEEP THEN ;
: JI-CHAR ( char -- )   \ the next character of the file
  JI-STR IF
    DUP JI-C
    JI-ESC IF DROP FALSE TO JI-ESC EXIT THEN
    DUP 92 = IF DROP TRUE TO JI-ESC EXIT THEN
    [CHAR] " = IF FALSE TO JI-STR THEN EXIT
  THEN
  DUP [CHAR] " = IF JI-C TRUE TO JI-STR EXIT THEN
  DUP JSON-OPEN? IF
    JI-DEPTH JI-AT = IF TRUE TO JI-KEEP 0 TO #JI THEN
    JI-C  JI-DEPTH 1+ TO JI-DEPTH EXIT
  THEN
  DUP JSON-CLOSE? IF
    JI-C  JI-DEPTH 1- 0 MAX TO JI-DEPTH
    JI-DEPTH JI-AT = JI-KEEP AND IF
      FALSE TO JI-KEEP  JI-BUF #JI JI-XT EXECUTE 0= TO JI-STOP
    THEN EXIT
  THEN
  JI-C ;
\ Read an open file to its end (or until the word says stop)
: JSON-EACH ( fileid depth xt -- )
  TO JI-XT TO JI-AT  0 TO JI-DEPTH  FALSE TO JI-STR  FALSE TO JI-ESC  FALSE TO JI-KEEP  FALSE TO JI-STOP
  JSON-ITEM-MAX ALLOCATE IF 2DROP EXIT THEN TO JI-BUF  {: f :}
  BEGIN JI-READ 256 f READ-FILE IF DROP 0 THEN ?DUP JI-STOP 0= AND WHILE
    JI-READ SWAP BOUNDS ?DO I C@ JI-CHAR JI-STOP IF LEAVE THEN LOOP
  REPEAT
  JI-BUF FREE DROP ;
: JSON-EACH-FILE ( c-addr u depth xt -- ior )   \ the same, for a file by name
  2SWAP R/O OPEN-FILE ?DUP IF NIP NIP NIP EXIT THEN
  DUP >R -ROT JSON-EACH  R> CLOSE-FILE DROP 0 ;
