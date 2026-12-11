\ videos.fs -- Videos: AVI files with Motion-JPEG pictures and PCM sound,
\ from the SD card.
\ The Media tile of the menu, or  INCLUDE apps/media/videos.fs  then  VIDEOS
\ It starts in the card's videos folder (or the top of the card).
\ Keys while playing: Space pauses; Left and Right go back or on ten
\ seconds; Up and Down set the volume; I keeps the time showing; F1 help;
\ Esc goes back to the list.
\ Make videos for it on a computer with ffmpeg, for example:
\   ffmpeg -i film.mp4 -vf "scale=320:-2,fps=15" -c:v mjpeg -q:v 5
\          -c:a pcm_s16le -ar 22050 -ac 1 film.avi
\ (a Pico 2 keeps up with 320 x 240 at 15 frames a second; a Pico with
\ 240 x 180 at 12; frames that are late are left out, so the sound plays
\ on at its pace).

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
DECIMAL

[UNDEFINED] VIDEO-OPEN [IF] .( Videos needs CalcForth 1.2.5 or later ) CR ABORT [THEN]

CREATE NOW-PATH 256 ALLOT
0 VALUE PAUSED   0 VALUE KEEP-TIME   0 VALUE SHOW-UNTIL   0 VALUE SHOWN-SEC
CREATE SAYING 60 ALLOT   0 SAYING C!

: TIME$ ( ms -- c-addr u )  1000 / 60 /MOD <$ N>$ $+ [CHAR] : $C+ 2 N>$0 $+ $> ;
: WHY$ ( ior -- c-addr u )
  CASE
    -331 OF S" Not an AVI file this can play, or a damaged one." ENDOF
    -332 OF S" Its pictures are not Motion JPEG: see F1." ENDOF
    -59 OF S" Not enough memory for it." ENDOF
    -38 OF S" The file is not there." ENDOF
    >R <$ S" It would not play: error " $+ R@ N>$ $+ $> R>
  ENDCASE ;

\ ---------------------------------------------------------------- the time, at the bottom
: BAR ( -- )   \ the time played, over the bottom of the screen
  VIDEO-TIME {: ms total :}
  BLACK COLOR 0 296 320 24 FILL-RECT
  total IF DARK-GRAY COLOR 4 298 312 4 FILL-RECT  CYAN COLOR 4 298 ms 312 total */ 312 MIN 4 FILL-RECT THEN
  BLACK TEXT-BG ! WHITE COLOR
  0 306 <$ ms TIME$ $+ S"  / " $+ total TIME$ $+ PAUSED IF S"    paused" $+ THEN $> XY-TEXT
  SAYING C@ IF YELLOW COLOR 160 306 SAYING COUNT 26 MIN XY-TEXT THEN
  LIGHT-GRAY COLOR 0 0 NOW-PATH COUNT BASE-NAME 53 AT-FIELD ;
: CLEAR-BAR ( -- )  BLACK COLOR 0 0 320 12 FILL-RECT  0 296 320 24 FILL-RECT  0 SAYING C! ;
: POKE ( -- )  TICKS 3000 + TO SHOW-UNTIL  BAR ;   \ show the time for a while

\ ---------------------------------------------------------------- playing
: HELP ( -- )
  S" Videos: keys" TEXT-PAGE
  S" Space        pause, and go on" PAGE-LINE
  S" Left Right   back or on ten seconds" PAGE-LINE
  S" Up Down      louder, quieter" PAGE-LINE
  S" I            keep the time showing, or not" PAGE-LINE
  S" Esc          back to the list" PAGE-LINE
  S" " PAGE-LINE
  S" It plays AVI files with Motion JPEG pictures and PCM" PAGE-LINE
  S" sound (8 or 16-bit, any rate). To make one from any" PAGE-LINE
  S" video, on a computer with ffmpeg:" PAGE-LINE
  S"   ffmpeg -i film.mp4 -vf scale=320:-2,fps=15" PAGE-LINE
  S"     -c:v mjpeg -q:v 5 -c:a pcm_s16le -ar 22050" PAGE-LINE
  S"     -ac 1 film.avi" PAGE-LINE
  S" (on a Pico rather than a Pico 2: scale=240:-2,fps=12)." PAGE-LINE
  S" Pictures bigger than the screen are shown at half, a" PAGE-LINE
  S" quarter or an eighth of their size." PAGE-LINE
  WAIT-PAGE ;
: SAY ( c-addr u -- )  SAYING 60 PLACE-MAX POKE ;
: JUMP ( ms -- )   \ back or on
  VIDEO-TIME DROP + 0 MAX VIDEO-SEEK
  ?DUP IF -21 = IF S" It cannot jump: no index" ELSE S" It could not jump" THEN SAY EXIT THEN
  BLACK FILL-SCREEN POKE ;
: LOUDER ( n -- )  VOLUME@ + 0 MAX 100 MIN DUP VOLUME  <$ S" Volume " $+ N>$ $+ [CHAR] % $C+ $> SAY ;
: PLAY-KEY ( key -- done? )
  DUP [CHAR] a [CHAR] z 1+ WITHIN IF 32 - THEN
  CASE
    BL OF PAUSED 0= TO PAUSED  PAUSED VIDEO-PAUSE POKE FALSE ENDOF
    K-LEFT OF -10000 JUMP FALSE ENDOF
    K-RIGHT OF 10000 JUMP FALSE ENDOF
    K-UP OF 5 LOUDER FALSE ENDOF
    K-DOWN OF -5 LOUDER FALSE ENDOF
    [CHAR] I OF KEEP-TIME 0= TO KEEP-TIME  KEEP-TIME IF POKE ELSE CLEAR-BAR THEN FALSE ENDOF
    K-F1 OF TRUE VIDEO-PAUSE HELP BLACK FILL-SCREEN PAUSED VIDEO-PAUSE POKE FALSE ENDOF
    K-ESC OF TRUE ENDOF
    POKE FALSE SWAP
  ENDCASE ;
: PLAY ( c-addr u -- )   \ a video, until it ends or Esc
  2DUP NOW-PATH PLACE
  BLACK FILL-SCREEN  FALSE TO PAUSED
  VIDEO-OPEN ?DUP IF WHY$ NOTE-BAR GETKEY DROP EXIT THEN
  POKE
  BEGIN
    VIDEO-FRAME 0= IF VIDEO-CLOSE EXIT THEN
    INKEY ?DUP IF PLAY-KEY IF VIDEO-CLOSE EXIT THEN THEN
    KEEP-TIME TICKS SHOW-UNTIL - 0< OR IF
      VIDEO-TIME DROP 1000 / DUP SHOWN-SEC <> IF TO SHOWN-SEC BAR ELSE DROP THEN
    ELSE SHOW-UNTIL IF CLEAR-BAR 0 TO SHOW-UNTIL THEN THEN
    1 MS
  AGAIN ;

: VIDEOS ( -- )
  APP-SCREEN  0 0 320 320 VIDEO-BOX
  S" /videos"
  BEGIN
    S" Videos: choose one to play" 2SWAP S" AVI" BROWSE
    IF PLAY ELSE 2DROP BROWSE-KEY K-ESC = IF VIDEO-CLOSE END-APP-SCREEN EXIT THEN THEN
    BROWSE-DIR COUNT
  AGAIN ;
