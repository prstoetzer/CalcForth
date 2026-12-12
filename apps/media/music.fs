\ music.fs -- Music: MOD, MIDI, MP3 and WAV files from the SD card, one
\ after another through a folder.
\ The Media tile of the menu, or  INCLUDE apps/media/music.fs  then  MUSIC
\ It starts in the card's music folder (or the top of the card). Enter
\ plays a file, and then the rest of its folder.
\ Keys while playing: Space pauses; Left and Right go back or on ten
\ seconds (in a MOD, a position in the song); Up and Down set the volume;
\ N plays the next file, P the one before (or this one again from its
\ start); S shuffles; R repeats the folder, then the one file, then
\ neither; I shows more about the file; F1 help; Esc goes back to the
\ files, where Tab comes back here and Esc stops the music and leaves.
\ MP3 files need a Pico 2 or Pico 2 W; a MOD or MIDI file has to fit in
\ memory. MIDI files are played on CalcForth's eight instruments and drums.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
DECIMAL

\ ---------------------------------------------------------------- what is playing
CREATE NOW-PATH 256 ALLOT   0 NOW-PATH C!
CREATE PLAY-DIR 200 ALLOT   0 PLAY-DIR C!
CREATE START-DIR 200 ALLOT
0 VALUE KIND          \ 0 nothing, 1 a MOD, 2 an MP3, 3 a WAV, 4 a MIDI file
0 VALUE PAUSED   0 VALUE FINISHED   0 VALUE SHUFFLE   0 VALUE REPEATS   \ 0 no, 1 the folder, 2 the file
CREATE ORDER-LIST B-MAX 2* ALLOT   0 VALUE ORDER#   0 VALUE #TRACKS
CREATE SAYING 60 ALLOT   0 SAYING C!   0 VALUE SAID-AT     \ a message, and when it was shown

: ORDER@ ( k -- i )  2* ORDER-LIST + W@ ;
: ORDER! ( i k -- )  2* ORDER-LIST + W! ;
: SAY ( c-addr u -- )  SAYING 60 PLACE-MAX  TICKS TO SAID-AT ;

\ ---------------------------------------------------------------- reading files' details
CREATE T-TITLE 80 ALLOT   CREATE T-ARTIST 80 ALLOT   CREATE T-ALBUM 80 ALLOT
CREATE TAG 256 ALLOT   CREATE HDR 12 ALLOT
0 VALUE TF   0 VALUE DEST   0 VALUE ENC   0 VALUE VER   0 VALUE TAG-END   0 VALUE POS   0 VALUE F-SIZE
: TF@ ( addr u -- n )  TF READ-FILE IF DROP 0 THEN ;   \ read bytes, giving how many came
: TF-AT ( u -- )  S>D TF REPOSITION-FILE DROP ;
: BE@ ( addr n -- u )  0 SWAP 0 ?DO 8 LSHIFT OVER I + C@ OR LOOP NIP ;   \ big-endian bytes
: LE@ ( addr n -- u )  0 SWAP 0 ?DO OVER I + C@ I 8 * LSHIFT OR LOOP NIP ;   \ little-endian
: SYNCSAFE@ ( addr -- u )  0 4 0 DO 7 LSHIFT OVER I + C@ 127 AND OR LOOP NIP ;
\ Text, as Latin-1 (what the fonts have), into DEST: up to 79 characters
: PUT ( char -- )
  DUP 256 < 0= IF DROP [CHAR] ? THEN
  DEST C@ 79 < IF DEST C@ 1+ DEST C!  DEST DUP C@ + C! ELSE DROP THEN ;
: LATIN1> ( addr u -- )  0 ?DO DUP I + C@ ?DUP 0= IF LEAVE THEN PUT LOOP DROP ;
: UTF16> ( addr u big? -- )
  {: a u big :}
  u 2/ 0 ?DO a I 2* + DUP C@ SWAP 1+ C@ big IF SWAP THEN 8 LSHIFT OR ?DUP 0= IF LEAVE THEN PUT LOOP ;
: UTF8> ( addr u -- )
  {: a u | i c :}  0 TO i
  BEGIN i u < WHILE
    a i + C@ TO c  i 1+ TO i
    c 0= IF EXIT THEN
    c $80 < IF c PUT ELSE
    c $E0 < IF c $1F AND 6 LSHIFT  i u < IF a i + C@ $3F AND OR THEN PUT  i 1+ TO i ELSE
    c $F0 < IF [CHAR] ? PUT  i 2 + TO i ELSE [CHAR] ? PUT  i 3 + TO i THEN THEN THEN
  REPEAT ;
: DECODE ( addr u -- )   \ text in the encoding ENC (ID3's numbers)
  ENC CASE
    0 OF LATIN1> ENDOF
    3 OF UTF8> ENDOF
    1 OF OVER C@ $FE = IF 2 /STRING TRUE ELSE OVER C@ $FF = IF 2 /STRING THEN FALSE THEN UTF16> ENDOF
    2 OF TRUE UTF16> ENDOF
    >R 2DROP R>
  ENDCASE ;
: TIDY ( dest -- )   \ no spaces at the end
  DUP COUNT -TRAILING NIP SWAP C! ;

\ ID3 version 2 tags, at the start of an MP3: the frames TIT2, TPE1 and TALB
\ (TT2, TP1 and TAL in version 2.2)
: DEST-FOR ( c-addr u -- dest | 0 )
  2DUP S" TIT2" COMPARE 0= >R 2DUP S" TT2" COMPARE 0= R> OR IF 2DROP T-TITLE EXIT THEN
  2DUP S" TPE1" COMPARE 0= >R 2DUP S" TP1" COMPARE 0= R> OR IF 2DROP T-ARTIST EXIT THEN
  2DUP S" TALB" COMPARE 0= >R S" TAL" COMPARE 0= R> OR IF T-ALBUM EXIT THEN  0 ;
: TEXT-FRAME ( size dest -- )   \ a frame's text; its body is next in the file
  TO DEST  0 DEST C!  255 MIN DUP 1 < IF DROP EXIT THEN
  TAG SWAP TF@ DUP 1 < IF DROP EXIT THEN
  TAG C@ TO ENC  TAG 1+ SWAP 1- DECODE  DEST TIDY ;
: NEXT-FRAME ( -- flag )   \ the frame at POS, read if wanted; false after the last
  POS TAG-END 6 - < 0= IF FALSE EXIT THEN
  POS TF-AT
  VER 2 = IF
    HDR 6 TF@ 6 < IF FALSE EXIT THEN  HDR 3 + 3 BE@ TO F-SIZE  POS 6 + TO POS  HDR 3
  ELSE
    HDR 10 TF@ 10 < IF FALSE EXIT THEN
    VER 4 = IF HDR 4 + SYNCSAFE@ ELSE HDR 4 + 4 BE@ THEN TO F-SIZE  POS 10 + TO POS  HDR 4
  THEN
  OVER C@ 0= IF 2DROP FALSE EXIT THEN          \ padding: no more frames
  DEST-FOR ?DUP IF F-SIZE SWAP TEXT-FRAME THEN
  POS F-SIZE + TO POS  F-SIZE 0> ;
: ID3V2 ( -- )
  0 TF-AT  HDR 10 TF@ 10 < IF EXIT THEN
  HDR 3 S" ID3" COMPARE IF EXIT THEN
  HDR 3 + C@ TO VER  HDR 6 + SYNCSAFE@ 10 + TO TAG-END  10 TO POS
  VER 2 5 WITHIN 0= IF EXIT THEN
  HDR 5 + C@ $40 AND VER 2 > AND IF              \ an extended header to step over
    HDR 4 TF@ DROP  VER 4 = IF HDR SYNCSAFE@ ELSE HDR 4 BE@ 4 + THEN POS + TO POS THEN
  BEGIN NEXT-FRAME 0= UNTIL ;
: ID3V1 ( -- )   \ the old tag, in the last 128 bytes
  TF FILE-SIZE DROP D>S 128 - DUP 0< IF DROP EXIT THEN TF-AT
  TAG 128 TF@ 128 < IF EXIT THEN
  TAG 3 S" TAG" COMPARE IF EXIT THEN
  T-TITLE C@ 0= IF T-TITLE TO DEST TAG 3 + 30 LATIN1> T-TITLE TIDY THEN
  T-ARTIST C@ 0= IF T-ARTIST TO DEST TAG 33 + 30 LATIN1> T-ARTIST TIDY THEN
  T-ALBUM C@ 0= IF T-ALBUM TO DEST TAG 63 + 30 LATIN1> T-ALBUM TIDY THEN ;
\ A WAV file's LIST INFO chunk: INAM, IART and IPRD
: INFO-TEXT ( size dest -- )  TO DEST  0 DEST C!  TAG SWAP 255 MIN TF@ TAG SWAP LATIN1>  DEST TIDY ;
: INFO-CHUNK ( end pos -- )
  BEGIN 2DUP 8 + > WHILE
    DUP TF-AT  HDR 8 TF@ 8 < IF 2DROP EXIT THEN
    HDR 4 + 4 LE@ TO F-SIZE
    HDR 4 S" INAM" COMPARE 0= IF F-SIZE T-TITLE INFO-TEXT THEN
    HDR 4 S" IART" COMPARE 0= IF F-SIZE T-ARTIST INFO-TEXT THEN
    HDR 4 S" IPRD" COMPARE 0= IF F-SIZE T-ALBUM INFO-TEXT THEN
    F-SIZE 1+ -2 AND + 8 +
  REPEAT 2DROP ;
: WAV-TAGS ( -- )
  TF FILE-SIZE DROP D>S {: end :}
  12 BEGIN DUP 8 + end < WHILE
    DUP TF-AT  HDR 12 TF@ 8 < IF DROP EXIT THEN
    DUP 8 + HDR 4 + 4 LE@ 1+ -2 AND + >R                    \ where the next chunk is
    HDR 4 S" LIST" COMPARE 0= HDR 8 + 4 S" INFO" COMPARE 0= AND IF
      R@ end MIN OVER 12 + INFO-CHUNK THEN
    DROP R>
  REPEAT DROP ;

\ ---------------------------------------------------------------- MOD and MIDI files, in memory
0 VALUE MOD-MEM   0 VALUE MOD-LEN   0 VALUE MOD-WHERE   \ 1 the heap, 2 the dictionary
: FREE-SONG ( -- )
  MOD-STOP MIDI-STOP
  MOD-WHERE 1 = IF MOD-MEM FREE DROP THEN
  MOD-WHERE 2 = IF MOD-LEN NEGATE ALLOT THEN
  0 TO MOD-WHERE  0 TO MOD-MEM  0 TO MOD-LEN ;
: SONG-ROOM ( u -- addr where | 0 0 )   \ the heap if it fits, else the dictionary
  DUP ALLOCATE 0= IF NIP 1 EXIT THEN DROP
  DUP UNUSED 8192 - < IF HERE SWAP ALLOT 2 EXIT THEN DROP 0 0 ;
: LOAD-SONG ( c-addr u -- ior )   \ a whole file into memory, at MOD-MEM
  FREE-SONG
  R/O BIN OPEN-FILE ?DUP IF NIP EXIT THEN TO TF
  TF FILE-SIZE DROP D>S DUP TO MOD-LEN
  SONG-ROOM ?DUP 0= IF DROP TF CLOSE-FILE DROP 0 TO MOD-LEN -59 EXIT THEN
  TO MOD-WHERE TO MOD-MEM
  MOD-MEM MOD-LEN TF READ-FILE NIP  TF CLOSE-FILE DROP  DUP IF FREE-SONG THEN ;
: LOAD-MOD ( c-addr u -- ior )
  LOAD-SONG ?DUP IF EXIT THEN  MOD-MEM MOD-LEN MOD-PLAY  DUP IF FREE-SONG THEN ;
: LOAD-MIDI ( c-addr u -- ior )
  LOAD-SONG ?DUP IF EXIT THEN  MOD-MEM MOD-LEN MIDI-PLAY  DUP IF FREE-SONG THEN ;
: MOD-TITLE ( -- )   \ the song's name, in its first 20 bytes
  T-TITLE TO DEST  0 DEST C!  MOD-MEM 20 LATIN1>  DEST TIDY ;
\ A MIDI file's name and copyright: meta events 3 and 2 in its first track
: META-TEXT ( type dest -- )   \ the first meta event of a type, near the start
  TO DEST  0 DEST C!  {: type :}
  MOD-LEN 22 < IF EXIT THEN
  MOD-LEN 2048 MIN 4 - 22 ?DO
    MOD-MEM I + C@ $FF = MOD-MEM I + 1+ C@ type = AND MOD-MEM I + 2 + C@ 128 < AND IF
      MOD-MEM I + 3 +  MOD-MEM I + 2 + C@  MOD-LEN I - 3 - MIN  LATIN1>  DEST TIDY  LEAVE THEN
  LOOP ;
: MIDI-TITLE ( -- )  3 T-TITLE META-TEXT  2 T-ARTIST META-TEXT ;

\ A note's name from its period: C-1 is 856 in ProTracker
CREATE PERIODS
  1712 , 1616 , 1525 , 1440 , 1357 , 1281 , 1209 , 1141 , 1077 , 1017 ,  961 ,  907 ,
   856 ,  808 ,  762 ,  720 ,  678 ,  640 ,  604 ,  570 ,  538 ,  508 ,  480 ,  453 ,
   428 ,  404 ,  381 ,  360 ,  339 ,  320 ,  302 ,  285 ,  269 ,  254 ,  240 ,  226 ,
   214 ,  202 ,  190 ,  180 ,  170 ,  160 ,  151 ,  143 ,  135 ,  127 ,  120 ,  113 ,
   107 ,  101 ,   95 ,   90 ,   85 ,   80 ,   76 ,   71 ,   67 ,   64 ,   60 ,   57 ,
: NOTE# ( period -- n )   \ the nearest note; 0 is C-0
  {: p | best d :}  0 TO best  100000 TO d
  60 0 DO I CELLS PERIODS + @ p - ABS DUP d < IF TO d I TO best ELSE DROP THEN LOOP best ;
CREATE NOTE-BUF 3 ALLOT
: NOTE$ ( period -- c-addr u )   \ C-2, F#3 ...
  NOTE# 12 /MOD [CHAR] 0 + NOTE-BUF 2 + C!
  2* S" C-C#D-D#E-F-F#G-G#A-A#B-" DROP + NOTE-BUF 2 MOVE  NOTE-BUF 3 ;
: HEX1 ( n -- )  15 AND S" 0123456789ABCDEF" DROP + C@ $C+ ;
: CELL$ ( x width -- )   \ a channel's note, sample and effect, as the width allows
  {: x w :}
  x 16 RSHIFT $FFF AND ?DUP IF NOTE$ $+ ELSE S" ..." $+ THEN
  w 3 > IF BL $C+  x 24 RSHIFT $F0 AND  x 12 RSHIFT 15 AND OR
    ?DUP IF DUP 4 RSHIFT HEX1 HEX1 ELSE S" .." $+ THEN THEN
  w 6 > IF BL $C+  x 8 RSHIFT 15 AND  x 255 AND  2DUP OR
    IF SWAP HEX1 DUP 4 RSHIFT HEX1 HEX1 ELSE 2DROP S" ..." $+ THEN THEN ;

\ ---------------------------------------------------------------- the list of files
: ENSURE-LIST ( -- )   \ the browser's list is the folder playing
  PLAY-DIR COUNT BROWSE-DIR COUNT COMPARE IF PLAY-DIR COUNT BROWSE-DIR PLACE B-OPEN THEN ;
: MAKE-ORDER ( first -- )   \ the order of the folder's files, starting from one
  #FOUND TO #TRACKS  #TRACKS 0 ?DO I I ORDER! LOOP
  SHUFFLE 0= IF TO ORDER# EXIT THEN
  DUP 0 ORDER!  0 SWAP ORDER!  0 TO ORDER#
  #TRACKS 1 MAX 1 ?DO  I #TRACKS I - RND +  I ORDER@ OVER ORDER@ I ORDER! SWAP ORDER!  LOOP ;
: TRACK ( -- i )  ORDER# ORDER@ ;

\ ---------------------------------------------------------------- starting a file
: KIND-OF ( c-addr u -- n )
  EXTENSION 2DUP S" MOD" S=I IF 2DROP 1 EXIT THEN
  2DUP S" MP3" S=I IF 2DROP 2 EXIT THEN  2DUP S" WAV" S=I IF 2DROP 3 EXIT THEN
  2DUP S" MID" S=I >R S" MIDI" S=I R> OR IF 4 EXIT THEN  0 ;
: STOP-ALL ( -- )  FREE-SONG STREAM-STOP  0 TO KIND ;
: WHY$ ( ior -- c-addr u )   \ why a file did not play
  CASE
    -21 OF S" MP3 files need a Pico 2 or Pico 2 W" ENDOF
    -59 OF S" Too big for the memory left" ENDOF
    -330 OF S" Not a kind of file that can be played" ENDOF
    -38 OF S" The file is not there" ENDOF
    -300 OF S" No SD card" ENDOF
    >R <$ S" It did not play: error " $+ R@ N>$ $+ $> R>
  ENDCASE ;
: READ-TAGS ( -- )
  0 T-TITLE C!  0 T-ARTIST C!  0 T-ALBUM C!
  KIND 1 = KIND 4 = OR IF EXIT THEN
  NOW-PATH COUNT R/O BIN OPEN-FILE IF DROP EXIT THEN TO TF
  KIND 2 = IF ID3V2 ID3V1 THEN  KIND 3 = IF WAV-TAGS THEN
  TF CLOSE-FILE DROP ;
: START-TRACK ( -- )   \ play the file at ORDER#
  STOP-ALL  ENSURE-LIST  0 TO PAUSED  0 TO FINISHED
  TRACK FOUND NOW-PATH PLACE
  NOW-PATH COUNT KIND-OF TO KIND  READ-TAGS
  REPEATS 2 = DUP MOD-LOOP MIDI-LOOP
  KIND CASE
    1 OF NOW-PATH COUNT LOAD-MOD  DUP 0= IF MOD-TITLE THEN ENDOF
    4 OF NOW-PATH COUNT LOAD-MIDI  DUP 0= IF MIDI-TITLE THEN ENDOF
    2 OF NOW-PATH COUNT MP3-PLAY ENDOF
    3 OF NOW-PATH COUNT WAV-PLAY ENDOF
    -330 SWAP
  ENDCASE
  ?DUP IF WHY$ SAY  0 TO KIND  TRUE TO FINISHED THEN
  T-TITLE C@ 0= IF NOW-PATH COUNT BASE-NAME 79 MIN T-TITLE PLACE THEN ;
: PLAYING? ( -- flag )
  KIND 1 = IF MOD-PLAYING? EXIT THEN  KIND 4 = IF MIDI-PLAYING? EXIT THEN
  KIND IF STREAM-PLAYING? EXIT THEN  FALSE ;
: SONG-TIME ( -- ms total )  KIND 4 = IF MIDI-TIME ELSE STREAM-TIME THEN ;   \ not a MOD
: GO-NEXT ( -- )   \ the next file, if there is one
  ORDER# 1+ #TRACKS < IF ORDER# 1+ TO ORDER# START-TRACK EXIT THEN
  REPEATS IF 0 TO ORDER# START-TRACK EXIT THEN
  STOP-ALL  TRUE TO FINISHED  S" The end of the folder" SAY ;
: GO-BACK ( -- )   \ this file from the start, or the one before
  KIND 1 > IF SONG-TIME DROP 3000 > IF
    KIND 4 = IF 0 MIDI-SEEK ELSE 0 STREAM-SEEK THEN  0 TO PAUSED FALSE SOUND-PAUSE EXIT THEN THEN
  ORDER# IF ORDER# 1- TO ORDER# ELSE REPEATS IF #TRACKS 1- TO ORDER# THEN THEN START-TRACK ;
: AT-END ( -- )   \ the file has finished
  REPEATS 2 = IF START-TRACK ELSE GO-NEXT THEN ;

\ ---------------------------------------------------------------- the screen
: TIME$ ( ms -- c-addr u )  1000 / 60 /MOD <$ N>$ $+ [CHAR] : $C+ 2 N>$0 $+ $> ;
: KHZ$ ( hz -- c-addr u )
  1000 /MOD <$ N>$ $+  ?DUP IF [CHAR] . $C+ 3 N>$0
    BEGIN 2DUP + 1- C@ [CHAR] 0 = WHILE 1- REPEAT $+ THEN  S"  kHz" $+ $> ;
: STREAM-FORMAT$ ( rate channels kbps -- c-addr u )
  {: r c k :}
  <$ KIND 2 = IF S" MP3   " ELSE S" WAV   " THEN $+  r KHZ$ $+ S"    " $+
  c 1 = IF S" mono" ELSE S" stereo" THEN $+  k IF S"    " $+ k N>$ $+ S"  kbit/s" $+ THEN $> ;
: FORMAT$ ( -- c-addr u )
  KIND 1 = IF <$ S" MOD   " $+ MOD-INFO N>$ $+ S"  channels   " $+ MOD-SAMPLES N>$ $+
    S"  samples   " $+ N>$ $+ S"  positions" $+ $> EXIT THEN
  KIND 0= IF S" " EXIT THEN
  KIND 4 = IF <$ S" MIDI   format " $+ MOD-MEM 8 + 2 BE@ N>$ $+ S"    " $+
    MOD-MEM 10 + 2 BE@ DUP N>$ $+ 1 = IF S"  track" ELSE S"  tracks" THEN $+ $> EXIT THEN
  STREAM-INFO STREAM-FORMAT$ ;
: MODES$ ( -- c-addr u )   \ for the title bar
  <$ SHUFFLE IF S" shuffle  " $+ THEN
  REPEATS 1 = IF S" repeat  " $+ THEN  REPEATS 2 = IF S" repeat one  " $+ THEN
  #TRACKS IF ORDER# 1+ N>$ $+ [CHAR] / $C+ #TRACKS N>$ $+ THEN $> ;
: DRAW-TITLE ( -- )
  S" Music" TITLE-BAR  NAVY TEXT-BG ! LIGHT-GRAY COLOR  MODES$ 53 OVER - 0 2SWAP AT-TEXT  BLACK TEXT-BG ! ;
: DRAW-DETAILS ( -- )
  BLACK TEXT-BG !
  YELLOW COLOR  0 2 T-TITLE COUNT 53 AT-FIELD
  WHITE COLOR  0 3 T-ARTIST COUNT 53 AT-FIELD
  LIGHT-GRAY COLOR  0 4 T-ALBUM COUNT 53 AT-FIELD
  CYAN COLOR  0 6 FORMAT$ 53 AT-FIELD ;

\ The bar and the times
0 VALUE SHOWN-SEC   0 VALUE BAR-W
: WHERE ( -- done total sec )   \ how far through: a stream in ms, a MOD in rows; and a second to show
  KIND 1 = IF MOD-POSITION SWAP DUP >R 64 * + MOD-INFO DROP 64 * R> EXIT THEN
  KIND IF SONG-TIME OVER 1000 / EXIT THEN  0 0 0 ;
: BAR-TEXT ( done total -- )
  {: ms total :}
  BLACK TEXT-BG ! WHITE COLOR
  KIND 1 = IF 0 9 <$ S" Position " $+ MOD-POSITION DROP 1+ N>$ $+ S"  of " $+ MOD-INFO DROP N>$ $+ $>
    53 AT-FIELD EXIT THEN
  0 9 KIND IF ms TIME$ ELSE S" " THEN 30 AT-FIELD
  total IF total TIME$ 53 OVER - 9 2SWAP AT-TEXT THEN ;
: DRAW-BAR ( -- )
  WHERE {: ms total sec :}
  total IF ms 304 total */ 304 MIN ELSE 0 THEN
  DUP BAR-W < IF DARK-GRAY COLOR  DUP 8 + 92 BAR-W 3 PICK - 8 FILL-RECT THEN
  DUP BAR-W > IF CYAN COLOR  BAR-W 8 + 92 2 PICK BAR-W - 8 FILL-RECT THEN
  TO BAR-W
  sec SHOWN-SEC = IF EXIT THEN  sec TO SHOWN-SEC
  ms total BAR-TEXT ;
: CLEAR-BAR ( -- )  DARK-GRAY COLOR 8 92 304 8 FILL-RECT  0 TO BAR-W  -1 TO SHOWN-SEC ;

\ Level meters: 37 blocks for each side
CREATE VU-WAS 0 , 0 ,
: VU-BLOCK ( i lit? y -- )
  {: i lit y :}
  lit IF i 26 < IF GREEN ELSE i 32 < IF YELLOW ELSE RED THEN THEN ELSE DARK-GRAY THEN COLOR
  i 8 * 14 + y 7 9 FILL-RECT ;
: VU ( level side -- )
  {: lv side | n was y :}
  lv 37 * 255 / 37 MIN TO n  side CELLS VU-WAS + @ TO was  side 14 * 130 + TO y
  n was = IF EXIT THEN
  n was MAX  n was MIN  ?DO  I  I n <  y VU-BLOCK  LOOP
  n side CELLS VU-WAS + ! ;
: DRAW-VU ( -- )
  BLACK TEXT-BG ! LIGHT-GRAY COLOR  0 130 S" L" XY-TEXT  0 144 S" R" XY-TEXT
  2 0 DO 37 0 DO I FALSE J 14 * 130 + VU-BLOCK LOOP  0 I CELLS VU-WAS + ! LOOP ;

\ The MOD's notes around the row playing, or the files to come
-1 VALUE SHOWN-ROW   -1 VALUE SHOWN-ORDER
: CELL-WIDTH ( -- n )  MOD-INFO NIP DUP 5 < IF DROP 10 EXIT THEN 8 < IF 6 ELSE 3 THEN ;
: PATTERN-ROW ( order row screen-row -- )   \ a row of the pattern, on a row of the screen
  {: o rr sr :}
  sr 19 = HILITE  sr 19 <> IF LIGHT-GRAY COLOR THEN
  rr 0 64 WITHIN 0= IF 0 sr S" " 53 AT-FIELD EXIT THEN
  $CLEAR rr 2 N>$0 $+ BL $C+
  MOD-INFO NIP 0 ?DO BL $C+ o rr I MOD-CELL CELL-WIDTH CELL$ LOOP
  0 sr 53 $AT-FIELD ;
: DRAW-PATTERN ( -- )
  MOD-POSITION {: o r :}
  o SHOWN-ORDER = r SHOWN-ROW = AND IF EXIT THEN  o TO SHOWN-ORDER  r TO SHOWN-ROW
  BLACK TEXT-BG ! LIGHT-GRAY COLOR
  0 14 <$ S" Pattern " $+ o MOD-PATTERN N>$ $+ $> 53 AT-FIELD
  24 15 DO o r I 19 - + I PATTERN-ROW LOOP  BLACK TEXT-BG ! ;
: DRAW-NEXT ( -- )   \ the files to come
  BLACK TEXT-BG ! LIGHT-GRAY COLOR  0 14 S" Next" 53 AT-FIELD
  ENSURE-LIST
  9 0 DO
    ORDER# I + 1+ DUP #TRACKS < 0= IF REPEATS 1 = IF #TRACKS MOD ELSE DROP -1 THEN THEN
    DUP 0< IF DROP 0 I 15 + S" " 53 AT-FIELD ELSE
      ORDER@ FOUND BASE-NAME WHITE COLOR 2 I 15 + 2SWAP 51 AT-FIELD THEN
  LOOP ;
: DRAW-LOWER ( -- )
  KIND 1 = IF -1 TO SHOWN-ROW DRAW-PATTERN ELSE DRAW-NEXT THEN ;
: DRAW-SAYING ( -- )
  BLACK TEXT-BG !
  PAUSED IF YELLOW COLOR 0 24 S" Paused" 53 AT-FIELD EXIT THEN
  SAYING C@ IF ORANGE COLOR 0 24 SAYING COUNT 53 AT-FIELD EXIT THEN
  FINISHED IF LIGHT-GRAY COLOR 0 24 S" Finished" 53 AT-FIELD EXIT THEN
  0 24 S" " 53 AT-FIELD ;
: DRAW-NOW ( -- )
  BLACK FILL-SCREEN  DRAW-TITLE DRAW-DETAILS CLEAR-BAR DRAW-BAR DRAW-VU DRAW-LOWER DRAW-SAYING
  S" Space pause  arrows seek, volume  N P S R I  F1 Esc" KEY-BAR ;

\ ---------------------------------------------------------------- pages
: HELP ( -- )
  S" Music: keys" TEXT-PAGE
  S" Space      pause, and go on" PAGE-LINE
  S" Left Right back or on ten seconds; a MOD: a position" PAGE-LINE
  S" Up Down    louder, quieter" PAGE-LINE
  S" N          the next file" PAGE-LINE
  S" P          this file from its start, or the one before" PAGE-LINE
  S" S          shuffle the folder, or not" PAGE-LINE
  S" R          repeat the folder, the one file, or neither" PAGE-LINE
  S" I          about the file: a MOD's sample names" PAGE-LINE
  S" Esc        the files (Tab there comes back here)" PAGE-LINE
  S" " PAGE-LINE
  S" MOD files (4 to 8 channels) and MIDI files are read" PAGE-LINE
  S" into memory and played from it; MP3 and WAV files play" PAGE-LINE
  S" from the card. MIDI files play on the eight instruments" PAGE-LINE
  S" and the drums that NOTE-ON has." PAGE-LINE
  S" MP3 files need a Pico 2 or Pico 2 W. WAV files can be" PAGE-LINE
  S" 8, 16 or 24-bit, mono or stereo, at any rate." PAGE-LINE
  WAIT-PAGE ;
: SAMPLE$ ( i -- )   \ a sample's number and name, added to the string being built
  DUP 1+ 2 N>$0 $+ BL $C+  30 * 20 + MOD-MEM + TAG 22 MOVE
  22 0 DO TAG I + C@ BL < IF BL TAG I + C! THEN LOOP   \ a 0 or a control character: a space
  TAG 22 -TRAILING $+ ;
: ABOUT ( -- )
  S" About this file" TEXT-PAGE
  NOW-PATH COUNT PAGE-LINE  T-TITLE COUNT PAGE-LINE
  KIND 1 = IF
    <$ MOD-LEN N>$ $+ S"  bytes, held in " $+ MOD-WHERE 1 = IF S" the heap" ELSE S" the dictionary" THEN $+ $> PAGE-LINE
    S" Samples:" PAGE-LINE
    MOD-SAMPLES 1+ 2/ DUP 0 ?DO $CLEAR I SAMPLE$ 27 $PAD  I OVER + DUP MOD-SAMPLES < IF SAMPLE$ ELSE DROP THEN
      $@ PAGE-LINE LOOP DROP
  ELSE
    T-ARTIST COUNT PAGE-LINE  T-ALBUM COUNT PAGE-LINE  FORMAT$ PAGE-LINE
    KIND IF <$ S" Length " $+ SONG-TIME NIP TIME$ $+ $> PAGE-LINE THEN
  THEN
  WAIT-PAGE ;

\ ---------------------------------------------------------------- playing
: TOGGLE-PAUSE ( -- )  KIND 0= IF EXIT THEN  PAUSED 0= TO PAUSED  PAUSED SOUND-PAUSE ;
: SEEK ( dir -- )
  KIND 1 = IF MOD-POSITION DROP + 0 MAX MOD-JUMP EXIT THEN
  KIND 0= IF DROP EXIT THEN
  10000 * SONG-TIME DROP + 0 MAX  KIND 4 = IF MIDI-SEEK ELSE STREAM-SEEK THEN ;
: LOUDER ( n -- )  VOLUME@ + 0 MAX 100 MIN DUP VOLUME  <$ S" Volume " $+ N>$ $+ [CHAR] % $C+ $> SAY ;
: TOGGLE-SHUFFLE ( -- )
  SHUFFLE 0= TO SHUFFLE  TRACK ENSURE-LIST MAKE-ORDER
  SHUFFLE IF S" Shuffled" ELSE S" In order" THEN SAY ;
: NEXT-REPEAT ( -- )
  REPEATS 1+ 3 MOD TO REPEATS  REPEATS 2 = DUP MOD-LOOP MIDI-LOOP
  REPEATS CASE 0 OF S" Not repeating" ENDOF 1 OF S" Repeating the folder" ENDOF
    2 OF S" Repeating this file" ENDOF ENDCASE SAY ;
: NOW-KEY ( key -- done? )   \ true to leave the screen
  CASE
    BL OF TOGGLE-PAUSE DRAW-SAYING FALSE ENDOF
    K-LEFT OF -1 SEEK FALSE ENDOF
    K-RIGHT OF 1 SEEK FALSE ENDOF
    K-UP OF 5 LOUDER FALSE ENDOF
    K-DOWN OF -5 LOUDER FALSE ENDOF
    [CHAR] n OF GO-NEXT DRAW-NOW FALSE ENDOF   [CHAR] N OF GO-NEXT DRAW-NOW FALSE ENDOF
    [CHAR] p OF GO-BACK DRAW-NOW FALSE ENDOF   [CHAR] P OF GO-BACK DRAW-NOW FALSE ENDOF
    [CHAR] s OF TOGGLE-SHUFFLE DRAW-NOW FALSE ENDOF   [CHAR] S OF TOGGLE-SHUFFLE DRAW-NOW FALSE ENDOF
    [CHAR] r OF NEXT-REPEAT DRAW-NOW FALSE ENDOF   [CHAR] R OF NEXT-REPEAT DRAW-NOW FALSE ENDOF
    [CHAR] i OF ABOUT DRAW-NOW FALSE ENDOF   [CHAR] I OF ABOUT DRAW-NOW FALSE ENDOF
    K-F1 OF HELP DRAW-NOW FALSE ENDOF
    K-ESC OF TRUE ENDOF
    FALSE SWAP
  ENDCASE ;
: TICK ( -- )   \ what changes while playing
  SAYING C@ IF TICKS SAID-AT - 2500 > IF 0 SAYING C! DRAW-SAYING THEN THEN
  KIND 0= IF EXIT THEN
  PLAYING? 0= PAUSED 0= AND IF AT-END DRAW-NOW EXIT THEN
  DRAW-BAR  SOUND-LEVEL 1 VU 0 VU
  KIND 1 = IF DRAW-PATTERN THEN ;
: NOW-PLAYING ( -- )   \ until Esc
  DRAW-NOW
  BEGIN
    INKEY ?DUP IF NOW-KEY IF EXIT THEN THEN
    TICK  30 MS
  AGAIN ;

: MUSIC ( -- )
  APP-SCREEN  0 TO KIND  0 TO #TRACKS  S" /music" START-DIR PLACE
  BEGIN
    S" Music: choose a file to play" START-DIR COUNT S" MOD MID MIDI MP3 WAV" BROWSE
    BROWSE-DIR COUNT START-DIR 200 PLACE-MAX
    IF 2DROP  BROWSE-DIR COUNT PLAY-DIR PLACE  FOUND# MAKE-ORDER  START-TRACK  NOW-PLAYING
    ELSE 2DROP
      BROWSE-KEY K-TAB = KIND 0<> AND IF NOW-PLAYING ELSE
      BROWSE-KEY K-ESC = IF STOP-ALL QUIET END-APP-SCREEN EXIT THEN THEN
    THEN
  AGAIN ;
