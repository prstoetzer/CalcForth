\ tracker.fs -- a tracker for writing MOD songs: four channels of notes in
\ patterns of 64 rows, played in the order of the song's list, with up to
\ 31 samples. A new song starts with nine made here (square, pulse, saw,
\ triangle, sine, noise, kick, snare and hi-hat); others come from WAV
\ files. It writes ProTracker MOD files (M.K.), which the Music player
\ and other trackers play, and opens four-channel MODs to change them.
\ The Media menu, or   INCLUDE apps/media/tracker.fs   then   TRACKER
\
\ In a pattern: arrows move; Z S X D C V G B H N J M are the notes from C,
\ and Q 2 W 3 E R 5 T 6 Y 7 U I the octave above; on the sample and effect
\ columns 0-9 and A-F type hex. Del clears. - and = change the octave,
\ [ and ] the sample, PgUp and PgDn the place in the song. Space plays the
\ pattern and Enter the song from here; either again stops. F2 the
\ samples, F3 the song's list, F4 the files, F1 help, Esc leaves.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
REQUIRE apps/lib/text.fs
DECIMAL

0 VALUE SONG   0 VALUE CAP   0 VALUE NPAT   FALSE VALUE CHANGED
1084 CONSTANT /HDR   1024 CONSTANT /PAT   64 CONSTANT #PAT-MAX
CREATE SONG-PATH 120 ALLOT   0 SONG-PATH C!

\ ---------------------------------------------------------------- the song in memory
\ It is kept as the MOD file itself: the header, the patterns, then the
\ samples' sounds one after another.

: ZLEN ( c-addr max -- c-addr u )  2DUP 0 INDEX-OF DUP 0< IF DROP ELSE NIP THEN ;   \ up to a 0
: BE@ ( addr -- u )  DUP C@ 8 LSHIFT SWAP 1+ C@ OR ;
: BE! ( u addr -- )  OVER 8 RSHIFT OVER C!  1+ C! ;
: SMP ( i -- addr )  1- 30 * 20 + SONG + ;            \ sample i's header, i from 1 to 31
: SMP-LEN ( i -- u )  SMP 22 + BE@ 2* ;
: SONG-LEN ( -- n )  SONG 950 + C@ ;
: ORDER ( pos -- addr )  SONG 952 + + ;
: PAT ( p -- addr )  /PAT * /HDR + SONG + ;
: SMP-DATA ( i -- addr )  NPAT PAT SWAP 1 ?DO I SMP-LEN + LOOP ;
: SIZE ( -- u )  32 SMP-DATA SONG - ;
: CELL ( p row ch -- addr )  4 * SWAP 16 * + SWAP PAT + ;

0 VALUE PLAYING                     \ 0 not, 1 the pattern, 2 the song
0 VALUE KEPT-LEN   0 VALUE KEPT-ORDER   0 VALUE PLAY-PAT
: STOP ( -- )   \ playing stops, and the song's list is as it was
  PLAYING 0= IF EXIT THEN  MOD-STOP  FALSE MOD-LOOP
  PLAYING 1 = IF KEPT-LEN SONG 950 + C!  KEPT-ORDER 0 ORDER C! THEN  0 TO PLAYING ;
: PIN ( -- )   \ the last place of the list names the last pattern, so all of them count
  SONG-LEN 128 < IF 127 SONG-LEN ?DO 0 I ORDER C! LOOP  NPAT 1- 127 ORDER C! THEN ;
: ROOM ( u -- flag )   \ room for u bytes more; the memory is made bigger if need be
  SIZE + DUP CAP > 0= IF DROP TRUE EXIT THEN
  STOP  8192 + DUP SONG SWAP RESIZE IF 2DROP FALSE EXIT THEN  TO SONG TO CAP TRUE ;
: SHIFT ( addr n -- )   \ what is from addr to the end moves n bytes, up or down
  OVER SONG SIZE + SWAP - >R  OVER + R> MOVE ;
: NEW-PAT ( -- p | -1 )   \ a new, empty pattern after the others
  NPAT #PAT-MAX < 0= IF -1 EXIT THEN  /PAT ROOM 0= IF -1 EXIT THEN  STOP
  NPAT PAT /PAT SHIFT  NPAT PAT /PAT ERASE  NPAT 1+ TO NPAT  PIN  TRUE TO CHANGED  NPAT 1- ;
: SET-SAMPLE ( i addr u -- flag )   \ sample i's sound: u bytes, 8-bit and signed
  -2 AND 131070 MIN {: i a u :}
  u i SMP-LEN - DUP 0> IF DUP ROOM 0= IF DROP FALSE EXIT THEN THEN
  STOP  i 1+ SMP-DATA SWAP SHIFT
  u 2/ i SMP 22 + BE!  a i SMP-DATA u MOVE  TRUE TO CHANGED  TRUE ;
: SET-LOOP ( i start len -- )   \ in bytes; a length under 4 is no loop
  {: i s l :}  s 2/ i SMP 26 + BE!  l 4 < IF 0 i SMP 26 + BE!  1 ELSE l 2/ THEN i SMP 28 + BE! ;
: LOOPED? ( i -- flag )  SMP 28 + BE@ 1 > ;
: SET-NAME ( i c-addr u -- )  ROT SMP DUP 22 ERASE SWAP 22 MIN MOVE ;
: SMP-NAME ( i -- c-addr u )  SMP 22 ZLEN ;
: VOLUME ( i -- addr )  SMP 25 + ;
: FINETUNE ( i -- n )  SMP 24 + C@ 15 AND DUP 7 > IF 16 - THEN ;

\ ---------------------------------------------------------------- sounds made here

CREATE WAVE 2048 ALLOT
VARIABLE SEED   12345 SEED !
: RAND ( -- n )  SEED @ 1103515245 * 12345 + $FFFFFFFF AND DUP SEED !  16 RSHIFT 255 AND 128 - ;
: W! ( n i -- )  SWAP -127 MAX 127 MIN SWAP WAVE + C! ;
: SQUARE ( -- u )  32 0 DO I 16 < IF 96 ELSE -96 THEN I W! LOOP 32 ;
: PULSE ( -- u )  32 0 DO I 8 < IF 96 ELSE -96 THEN I W! LOOP 32 ;
: SAW ( -- u )  32 0 DO I 7 * 108 - I W! LOOP 32 ;
: TRIANGLE ( -- u )  32 0 DO I 16 < IF I ELSE 31 I - THEN 14 * 112 - I W! LOOP 32 ;
: SINE ( -- u )  32 0 DO I S>F PI F* 16E0 F/ FSIN 110E0 F* FROUND F>S I W! LOOP 32 ;
: NOISE ( -- u )  2048 0 DO RAND I W! LOOP 2048 ;
: KICK ( -- u )   \ a tone falling from 160 Hz to 45 Hz, dying away (at C-2 a sample plays at 8287 a second)
  0E0  2000 0 DO
    FDUP FSIN 120E0 F* 2000 I - S>F F* 2000E0 F/ FROUND F>S I W!
    160E0 I S>F 0.3E0 F* F- 45E0 FMAX 2E0 F* PI F* 8287E0 F/ F+
  LOOP FDROP 2000 ;
: SNARE ( -- u )  1600 0 DO RAND 1600 I - * 1600 / I W! LOOP 1600 ;
: HAT ( -- u )  600 0 DO RAND 600 I - * 1200 / I W! LOOP 600 ;
9 CONSTANT #INST
: INST-NAME ( n -- c-addr u )
  CASE 0 OF S" square" ENDOF 1 OF S" pulse" ENDOF 2 OF S" saw" ENDOF 3 OF S" triangle" ENDOF
    4 OF S" sine" ENDOF 5 OF S" noise" ENDOF 6 OF S" kick" ENDOF 7 OF S" snare" ENDOF 8 OF S" hi-hat" ENDOF
    S" ?" ROT ENDCASE ;
: MAKE ( n -- u looped? )   \ sound n into WAVE
  CASE 0 OF SQUARE TRUE ENDOF 1 OF PULSE TRUE ENDOF 2 OF SAW TRUE ENDOF 3 OF TRIANGLE TRUE ENDOF
    4 OF SINE TRUE ENDOF 5 OF NOISE TRUE ENDOF 6 OF KICK FALSE ENDOF 7 OF SNARE FALSE ENDOF 8 OF HAT FALSE ENDOF
    0 FALSE ROT ENDCASE ;
: GIVE ( i n -- )   \ sample i becomes sound n
  {: i n | u lp :}  n MAKE TO lp TO u
  i WAVE u SET-SAMPLE 0= IF EXIT THEN
  i n INST-NAME SET-NAME  64 i VOLUME C!  0 i SMP 24 + C!  i 0 lp IF u ELSE 0 THEN SET-LOOP ;

\ ---------------------------------------------------------------- new, open and save

: DROP-SONG ( -- )  STOP  SONG ?DUP IF FREE DROP THEN  0 TO SONG  0 TO CAP ;
: NEW-SONG ( -- flag )
  DROP-SONG  32768 DUP ALLOCATE IF 2DROP FALSE EXIT THEN TO SONG TO CAP
  SONG /HDR /PAT + ERASE  1 TO NPAT
  S" untitled" SONG SWAP MOVE  1 SONG 950 + C!  127 SONG 951 + C!  S" M.K." SONG 1080 + SWAP MOVE
  PIN  32 1 DO I 0 0 SET-LOOP LOOP
  #INST 0 DO I 1+ I GIVE LOOP  0 SONG-PATH C!  FALSE TO CHANGED  TRUE ;
-330 CONSTANT NOT-A-MOD
: FOUR? ( addr -- flag )   \ a tag of four channels and 31 samples
  DUP 4 S" M.K." COMPARE 0= OVER 4 S" M!K!" COMPARE 0= OR
  OVER 4 S" FLT4" COMPARE 0= OR SWAP 4 S" 4CHN" COMPARE 0= OR ;
: OPEN-SONG ( c-addr u -- ior )
  2DUP R/O OPEN-FILE ?DUP IF NIP NIP NIP EXIT THEN {: path n f :}
  f FILE-SIZE DROP D>S 4000000 MIN {: size :}
  size /HDR < IF f CLOSE-FILE DROP NOT-A-MOD EXIT THEN
  size 16384 + ALLOCATE ?DUP IF NIP f CLOSE-FILE DROP EXIT THEN {: buf :}
  buf size f READ-FILE  f CLOSE-FILE DROP  ?DUP IF NIP buf FREE DROP EXIT THEN DROP
  buf 1080 + FOUR? buf 950 + C@ 1 129 WITHIN AND 0= IF buf FREE DROP NOT-A-MOD EXIT THEN
  DROP-SONG  buf TO SONG  size 16384 + TO CAP
  0  128 0 DO I ORDER C@ MAX LOOP 1+ TO NPAT
  NPAT #PAT-MAX > IF DROP-SONG NOT-A-MOD EXIT THEN
  /HDR NPAT /PAT * + size > IF DROP-SONG NOT-A-MOD EXIT THEN
  SIZE size > IF SIZE size - 16384 > IF DROP-SONG NOT-A-MOD EXIT THEN
    SONG size + SIZE size - ERASE THEN                  \ a file cut short: the rest is silence
  PIN  path n SONG-PATH 120 PLACE-MAX  FALSE TO CHANGED  0 ;
: SAVE-SONG ( c-addr u -- ior )
  STOP  2DUP W/O CREATE-FILE ?DUP IF NIP NIP NIP EXIT THEN {: path n f :}
  SONG SIZE f WRITE-FILE  f CLOSE-FILE OR
  DUP 0= IF path n SONG-PATH 120 PLACE-MAX  FALSE TO CHANGED THEN ;

\ ---------------------------------------------------------------- notes and cells

CREATE PERIODS   \ C-1 to B-3, finetune 0, as ProTracker has them
  856 , 808 , 762 , 720 , 678 , 640 , 604 , 570 , 538 , 508 , 480 , 453 ,
  428 , 404 , 381 , 360 , 339 , 320 , 302 , 285 , 269 , 254 , 240 , 226 ,
  214 , 202 , 190 , 180 , 170 , 160 , 151 , 143 , 135 , 127 , 120 , 113 ,
: PERIOD ( note -- period )  CELLS PERIODS + @ ;
: NOTE-OF ( period -- note | -1 )   \ the nearest note
  ?DUP 0= IF -1 EXIT THEN  {: p | best d :}  100000 TO d
  36 0 DO p I PERIOD - ABS DUP d < IF TO d I TO best ELSE DROP THEN LOOP  best ;
: NOTE$ ( period -- c-addr u )   \ C-2, or --- for none
  NOTE-OF DUP 0< IF DROP S" ---" EXIT THEN
  12 /MOD SWAP 2* S" C-C#D-D#E-F-F#G-G#A-A#B-" DROP + 2  <$ $+ [CHAR] 1 + $C+ $> ;
: CELL@ ( addr -- period sample effect param )
  DUP C@ DUP 15 AND 8 LSHIFT  2 PICK 1+ C@ OR
  SWAP 240 AND  2 PICK 2 + C@ 4 RSHIFT OR
  ROT 2 + DUP C@ 15 AND SWAP 1+ C@ ;
: CELL! ( period sample effect param addr -- )
  {: p s e x a :}
  s 240 AND p 8 RSHIFT 15 AND OR a C!  p a 1+ C!  s 15 AND 4 LSHIFT e 15 AND OR a 2 + C!  x a 3 + C! ;
: HEXC ( n -- char )  15 AND S" 0123456789ABCDEF" DROP + C@ ;
: HEX2 ( n -- )  DUP 4 RSHIFT HEXC $C+ HEXC $C+ ;
: CELL$ ( addr -- )   \ C-2 01 C20, added to the string
  CELL@ {: p s e x :}
  p NOTE$ $+ BL $C+  s IF s HEX2 ELSE S" .." $+ THEN BL $C+
  e x OR IF e HEXC $C+ x HEX2 ELSE S" ..." $+ THEN ;

\ ---------------------------------------------------------------- the pattern on screen

0 VALUE CUR-POS   0 VALUE CUR-ROW   0 VALUE CUR-CH   0 VALUE CUR-COL   \ col: 0 note, 1 2 sample, 3 effect, 4 5 its value
2 VALUE OCTAVE   1 VALUE CUR-SMP   1 VALUE STEP   -1 VALUE PLAY-ROW
20 CONSTANT #SHOWN   3 CONSTANT TOP-LINE
CREATE MSG 54 ALLOT   0 MSG C!
: SAY ( c-addr u -- )  MSG 54 PLACE-MAX ;
: CUR-PAT ( -- p )  CUR-POS ORDER C@ ;
: FIRST ( -- row )  CUR-ROW #SHOWN 2/ - 0 MAX 64 #SHOWN - MIN ;
: ROW$ ( row -- )   \ the row's text, as the current string
  $CLEAR  DUP 10 < IF [CHAR] 0 $C+ THEN DUP N>$ $+ BL $C+
  4 0 DO CUR-PAT OVER I CELL CELL$ BL $C+ LOOP DROP ;
: FIELD ( -- x w )   \ where the cursor's field is on its line
  CUR-CH 11 * 3 +  CUR-COL CASE 0 OF 3 ENDOF 1 OF 4 + 1 ENDOF 2 OF 5 + 1 ENDOF
    3 OF 7 + 1 ENDOF 4 OF 8 + 1 ENDOF 5 OF 9 + 1 ENDOF 1 SWAP ENDCASE ;
: DRAW-ROW ( row -- )   \ on its line, if it is shown
  DUP FIRST - DUP 0< OVER #SHOWN < 0= OR IF 2DROP EXIT THEN  TOP-LINE + {: row y :}
  row CUR-ROW = IF NAVY ELSE BLACK THEN TEXT-BG !
  row 4 MOD IF LIGHT-GRAY ELSE WHITE THEN COLOR
  row ROW$  0 y 53 $AT-FIELD
  row PLAY-ROW = IF GREEN COLOR 0 y <$ S" >>" $+ $> 2 AT-FIELD THEN
  row CUR-ROW = IF YELLOW TEXT-BG ! BLACK COLOR  FIELD {: x w :}  x y $@ DROP x + w w AT-FIELD THEN
  BLACK TEXT-BG ! ;
: STATUS-LINE ( -- )
  BLACK TEXT-BG ! CYAN COLOR
  0 1 <$ S" Octave " $+ OCTAVE N>$ $+ S"   Sample " $+ CUR-SMP 2 N>$0 $+ BL $C+ CUR-SMP SMP-NAME 14 MIN $+
    S"   Step " $+ STEP N>$ $+ $> 53 AT-FIELD
  GRAY COLOR $CLEAR S" Row" $+ 4 0 DO I 11 * 7 + $PAD [CHAR] 1 I + $C+ LOOP 0 2 53 $AT-FIELD ;
: TITLE ( -- )
  <$ S" Tracker  " $+ SONG 20 ZLEN 18 MIN $+ CHANGED IF [CHAR] * $C+ THEN 30 $PAD
    S" pos " $+ CUR-POS 1+ N>$ $+ [CHAR] / $C+ SONG-LEN N>$ $+ S"  pat " $+ CUR-PAT N>$ $+ $> TITLE-BAR ;
: KEYS-LINE ( -- )
  YELLOW COLOR BLACK TEXT-BG ! 0 23 MSG COUNT 53 AT-FIELD  0 MSG C!
  PLAYING IF S" Space/Enter stop  F1 help  F2 samples  F3 song" ELSE
    S" Space play  Enter song  F1 help  F2 F3 F4  Esc" THEN KEY-BAR ;
: DRAW ( -- )
  TITLE STATUS-LINE  FIRST #SHOWN 0 DO DUP I + DRAW-ROW LOOP DROP  KEYS-LINE ;

\ ---------------------------------------------------------------- playing

: PLAY-WHY ( ior -- )  ?DUP IF <$ S" It could not be played: error " $+ N>$ $+ $> SAY THEN ;
: PLAY-PATTERN ( -- )
  STOP  SONG-LEN TO KEPT-LEN  0 ORDER C@ TO KEPT-ORDER
  CUR-PAT DUP TO PLAY-PAT 0 ORDER C!  1 SONG 950 + C!  TRUE MOD-LOOP
  SONG SIZE MOD-PLAY ?DUP IF KEPT-LEN SONG 950 + C!  KEPT-ORDER 0 ORDER C!  PLAY-WHY EXIT THEN
  1 TO PLAYING ;
: PLAY-SONG ( -- )
  STOP  TRUE MOD-LOOP  SONG SIZE MOD-PLAY ?DUP IF PLAY-WHY EXIT THEN  2 TO PLAYING  CUR-POS MOD-JUMP ;
: FOLLOW ( -- )   \ the row playing, marked when it is in the pattern shown
  PLAYING 0= IF EXIT THEN
  MOD-PLAYING? 0= IF STOP  PLAY-ROW -1 TO PLAY-ROW DRAW-ROW  KEYS-LINE EXIT THEN
  MOD-POSITION {: o r :}  PLAYING 1 = IF PLAY-PAT ELSE o ORDER C@ THEN CUR-PAT <> IF -1 TO r THEN
  r PLAY-ROW <> IF PLAY-ROW  r TO PLAY-ROW  DRAW-ROW  r DRAW-ROW THEN ;

\ ---------------------------------------------------------------- editing

: HERE-CELL ( -- addr )  CUR-PAT CUR-ROW CUR-CH CELL ;
: DOWN ( n -- )  CUR-ROW + 0 MAX 63 MIN TO CUR-ROW ;
: PIANO ( char -- note | -1 )   \ the note a key plays
  DUP [CHAR] A [CHAR] Z 1+ WITHIN IF 32 OR THEN
  S" zsxdcvgbhnjmq2w3er5t6y7ui" ROT INDEX-OF DUP 0< IF EXIT THEN
  OCTAVE 1- 12 * + DUP 35 > IF DROP -1 THEN ;
: HEX-DIGIT ( char -- n | -1 )
  DUP [CHAR] 0 [CHAR] 9 1+ WITHIN IF [CHAR] 0 - EXIT THEN
  32 OR DUP [CHAR] a [CHAR] f 1+ WITHIN IF [CHAR] a - 10 + EXIT THEN DROP -1 ;
: PUT-NOTE ( note -- )
  HERE-CELL CELL@ {: p s e x :}  PERIOD CUR-SMP e x HERE-CELL CELL!  TRUE TO CHANGED  STEP DOWN ;
: PUT-HEX ( n -- )
  HERE-CELL CELL@ {: p s e x :}
  CUR-COL CASE
    1 OF 4 LSHIFT s 15 AND OR 31 MIN TO s ENDOF
    2 OF s 240 AND OR 31 MIN TO s ENDOF
    3 OF TO e ENDOF
    4 OF 4 LSHIFT x 15 AND OR TO x ENDOF
    5 OF x 240 AND OR TO x ENDOF
    SWAP DROP ENDCASE
  p s e x HERE-CELL CELL!  TRUE TO CHANGED
  CUR-COL 1 = CUR-COL 3 = OR CUR-COL 4 = OR IF CUR-COL 1+ TO CUR-COL EXIT THEN   \ the next digit, then down
  STEP DOWN  CUR-COL 2 = IF 1 TO CUR-COL THEN  CUR-COL 5 = IF 3 TO CUR-COL THEN ;
: CLEAR-FIELD ( -- )
  HERE-CELL CELL@ {: p s e x :}
  CUR-COL 0= IF 0 TO p 0 TO s THEN  CUR-COL 1 3 WITHIN IF 0 TO s THEN  CUR-COL 2 > IF 0 TO e 0 TO x THEN
  p s e x HERE-CELL CELL!  TRUE TO CHANGED  STEP DOWN ;
: RIGHT ( -- )  CUR-COL 5 < IF CUR-COL 1+ TO CUR-COL EXIT THEN  CUR-CH 3 < IF 0 TO CUR-COL CUR-CH 1+ TO CUR-CH THEN ;
: LEFT ( -- )  CUR-COL IF CUR-COL 1- TO CUR-COL EXIT THEN  CUR-CH IF 5 TO CUR-COL CUR-CH 1- TO CUR-CH THEN ;
: GO-POS ( pos -- )  0 MAX SONG-LEN 1- MIN TO CUR-POS  -1 TO PLAY-ROW ;

\ ---------------------------------------------------------------- the samples

: SMP-ROW ( i row -- )   \ sample i+1 on a row of the list
  SWAP 1+ {: row i :}
  $CLEAR i 2 N>$0 $+ BL $C+ i SMP-NAME 22 MIN $+ 25 $PAD i SMP-LEN N>$ 6 $RIGHT
  S"  vol " $+ i VOLUME C@ N>$ 2 $RIGHT  S"  tune " $+ i FINETUNE N>$ 2 $RIGHT
  i LOOPED? IF S"  loop" $+ THEN  0 row 53 $AT-FIELD ;
: INST-ROW ( n row -- )  >R $CLEAR INST-NAME $+ 0 R> 53 $AT-FIELD ;
: ASK-N ( c-addr u n -- n' )   \ a number, the old one if nothing sensible is typed
  >R R@ N>$ 6 ASK-EDIT 0= IF 2DROP R> EXIT THEN  TRIM
  DUP IF OVER C@ [CHAR] - = ELSE FALSE THEN DUP >R IF 1 /STRING THEN
  DUP 0= IF 2DROP R> DROP R> EXIT THEN
  0 0 2SWAP >NUMBER NIP IF 2DROP R> DROP R> EXIT THEN D>S R> IF NEGATE THEN R> DROP ;
CREATE WAV-HDR 44 ALLOT
: LE@ ( addr -- u )  DUP C@ SWAP 1+ C@ 8 LSHIFT OR ;
: LE32@ ( addr -- u )  DUP LE@ SWAP 2 + LE@ 16 LSHIFT OR ;
: CHUNK ( fid id-addr -- size flag )   \ go to a RIFF chunk: its size, and true if found
  {: f id :}
  BEGIN WAV-HDR 8 f READ-FILE 0= SWAP 8 = AND WHILE
    WAV-HDR 4 id 4 COMPARE 0= IF WAV-HDR 4 + LE32@ TRUE EXIT THEN
    f FILE-POSITION DROP WAV-HDR 4 + LE32@ 1+ -2 AND 0 D+ f REPOSITION-FILE DROP
  REPEAT 0 FALSE ;
: WAV>SAMPLE ( i c-addr u -- ior )   \ a WAV file (8 or 16-bit) as sample i: the first channel, 24 kHz at most
  R/O OPEN-FILE ?DUP IF NIP NIP EXIT THEN {: sn f | ch bits rate step n buf done k :}
  WAV-HDR 12 f READ-FILE 2DROP
  WAV-HDR 4 S" RIFF" COMPARE WAV-HDR 8 + 4 S" WAVE" COMPARE OR IF f CLOSE-FILE DROP NOT-A-MOD EXIT THEN
  f S" fmt " DROP CHUNK 0= IF DROP f CLOSE-FILE DROP NOT-A-MOD EXIT THEN
  WAV-HDR 16 f READ-FILE 2DROP  16 - 1+ -2 AND 0 MAX f FILE-POSITION DROP ROT 0 D+ f REPOSITION-FILE DROP
  WAV-HDR LE@ 1 <> IF f CLOSE-FILE DROP NOT-A-MOD EXIT THEN
  WAV-HDR 2 + LE@ TO ch  WAV-HDR 4 + LE32@ TO rate  WAV-HDR 14 + LE@ TO bits
  bits 8 <> bits 16 <> AND ch 1 < OR IF f CLOSE-FILE DROP NOT-A-MOD EXIT THEN
  f S" data" DROP CHUNK 0= IF DROP f CLOSE-FILE DROP NOT-A-MOD EXIT THEN  TO n
  1 TO step  BEGIN rate step / 24000 > WHILE step 2* TO step REPEAT
  ch bits 8 / * step * TO step                      \ bytes from one frame taken to the next
  n step / 65534 MIN TO n
  n 0= IF f CLOSE-FILE DROP NOT-A-MOD EXIT THEN
  n ALLOCATE ?DUP IF NIP f CLOSE-FILE DROP EXIT THEN TO buf  0 TO done
  BEGIN done n < WHILE                                \ frames in blocks, read into WAVE
    2048 step / 1 MAX n done - MIN TO k
    WAVE k step * f READ-FILE IF DROP 0 THEN step / k MIN TO k
    k 0= IF done TO n ELSE
      k 0 DO WAVE I step * +  bits 8 = IF C@ 128 - ELSE 1+ C@ DUP 127 > IF 256 - THEN THEN  buf done + I + C! LOOP
      done k + TO done THEN
  REPEAT  f CLOSE-FILE DROP
  sn buf n SET-SAMPLE  buf FREE DROP  0= IF -59 EXIT THEN
  64 sn VOLUME C!  0 sn SMP 24 + C!  sn 0 0 SET-LOOP  0 ;
: SAMPLE-KEY ( i key -- )   \ a key on sample i+1
  SWAP 1+ {: i :}
  CASE
    K-ENTER OF S" Make it: Enter chooses a sound" SAY  #INST 0 ['] INST-ROW LIST-PICK
      K-ENTER = IF i SWAP GIVE ELSE DROP THEN ENDOF
    [CHAR] w OF S" A WAV file for the sample" S" /music" S" WAV" BROWSE
      IF 2DUP i -ROT WAV>SAMPLE ?DUP IF <$ S" It could not be read: error " $+ N>$ $+ $> SAY 2DROP
        ELSE BASE-NAME i -ROT SET-NAME THEN ELSE 2DROP THEN ENDOF
    [CHAR] v OF S" Its volume, 0 to 64:" i VOLUME C@ ASK-N 0 MAX 64 MIN i VOLUME C!  TRUE TO CHANGED ENDOF
    [CHAR] t OF S" Its tuning, -8 to 7:" i FINETUNE ASK-N -8 MAX 7 MIN 15 AND i SMP 24 + C!  TRUE TO CHANGED ENDOF
    [CHAR] n OF S" Its name:" i SMP-NAME 22 ASK-EDIT IF i -ROT SET-NAME TRUE TO CHANGED ELSE 2DROP THEN ENDOF
    [CHAR] l OF i LOOPED? IF i 0 0 ELSE i 0 i SMP-LEN THEN SET-LOOP  TRUE TO CHANGED ENDOF
    K-DELETE OF i WAVE 0 SET-SAMPLE DROP  i 0 0 SET-LOOP  i S" " SET-NAME ENDOF
    [CHAR] u OF i TO CUR-SMP ENDOF
  ENDCASE ;
: SAMPLES-PAGE ( -- )
  CUR-SMP 1-
  BEGIN
    BLACK FILL-SCREEN BLACK TEXT-BG !  S" Samples" TITLE-BAR
    YELLOW COLOR 0 23 MSG COUNT 53 AT-FIELD  0 MSG C!
    S" Enter make  W wav  V vol  T tune  N name  L loop  U use" KEY-BAR
    1 TO LIST-H  1 TO LIST-ROW  22 TO LIST-ROWS
    31 SWAP ['] SMP-ROW LIST-PICK
    DUP K-ESC = IF 2DROP EXIT THEN
    DUP [CHAR] A [CHAR] Z 1+ WITHIN IF 32 OR THEN  OVER SWAP SAMPLE-KEY
  AGAIN ;

\ ---------------------------------------------------------------- the song's list

: POS-ROW ( pos row -- )  >R $CLEAR DUP 1+ N>$ 3 $RIGHT S"   pattern " $+ ORDER C@ N>$ $+ 0 R> 53 $AT-FIELD ;
: SET-PAT ( pos p -- )   \ pattern p at a place; one past the last makes a new one
  DUP NPAT = IF DROP NEW-PAT DUP 0< IF 2DROP S" No room for another pattern" SAY EXIT THEN THEN
  0 MAX NPAT 1- MIN SWAP ORDER C!  PIN  TRUE TO CHANGED ;
: SONG-KEY ( pos key -- pos' )
  STOP
  CASE
    [CHAR] + OF DUP DUP ORDER C@ 1+ SET-PAT ENDOF
    [CHAR] = OF DUP DUP ORDER C@ 1+ SET-PAT ENDOF
    [CHAR] - OF DUP DUP ORDER C@ 1- SET-PAT ENDOF
    K-INSERT OF SONG-LEN 127 < IF DUP ORDER DUP 1+ SONG-LEN 3 PICK - MOVE  SONG-LEN 1+ SONG 950 + C!  PIN  TRUE TO CHANGED THEN ENDOF
    [CHAR] i OF SONG-LEN 127 < IF DUP ORDER DUP 1+ SONG-LEN 3 PICK - MOVE  SONG-LEN 1+ SONG 950 + C!  PIN  TRUE TO CHANGED THEN ENDOF
    K-DELETE OF SONG-LEN 1 > IF DUP 1+ ORDER OVER ORDER SONG-LEN 3 PICK - 1- MOVE  SONG-LEN 1- SONG 950 + C!  PIN  TRUE TO CHANGED
      SONG-LEN 1- MIN THEN ENDOF
  ENDCASE ;
: SONG-PAGE ( -- )
  STOP  CUR-POS
  BEGIN
    BLACK FILL-SCREEN BLACK TEXT-BG !  <$ S" The song: " $+ SONG-LEN N>$ $+ S"  places, " $+ NPAT N>$ $+ S"  patterns" $+ $> TITLE-BAR
    YELLOW COLOR 0 23 MSG COUNT 53 AT-FIELD  0 MSG C!
    S" Enter edit  + - pattern  Ins add  Del drop  Esc" KEY-BAR
    1 TO LIST-H  1 TO LIST-ROW  22 TO LIST-ROWS
    SONG-LEN SWAP ['] POS-ROW LIST-PICK
    DUP K-ESC = IF 2DROP EXIT THEN
    DUP K-ENTER = IF DROP GO-POS 0 TO CUR-ROW EXIT THEN
    DUP [CHAR] A [CHAR] Z 1+ WITHIN IF 32 OR THEN  SONG-KEY
  AGAIN ;

\ ---------------------------------------------------------------- files

: SONG-NAME ( -- c-addr u )  SONG 20 ZLEN ;
: SAVE-AS ( -- )
  SONG-PATH C@ IF SONG-PATH COUNT ELSE <$ S" /music/" $+ SONG-NAME $+ S" .mod" $+ $> THEN
  S" Save as:" 2SWAP 100 ASK-EDIT 0= IF 2DROP EXIT THEN
  [DEFINED] MAKE-DIR [IF] S" /music" MAKE-DIR DROP [THEN]
  SAVE-SONG ?DUP IF <$ S" It could not be saved: error " $+ N>$ $+ $> SAY ELSE S" Saved" SAY THEN ;
: KEEP? ( -- flag )   \ true to go on; changes are offered to be saved first
  CHANGED 0= IF TRUE EXIT THEN
  S" The song has changed: S saves it, Y goes on without" NOTE-BAR
  GETKEY 32 OR DUP [CHAR] s = IF DROP SAVE-AS CHANGED 0= EXIT THEN [CHAR] y = ;
: FILES-PAGE ( -- )
  S" S save  O open  N new  T title  Esc back" NOTE-BAR
  GETKEY 32 OR CASE
    [CHAR] s OF SAVE-AS ENDOF
    [CHAR] o OF KEEP? IF S" A MOD to change" S" /music" S" MOD" BROWSE
        IF OPEN-SONG ?DUP IF <$ S" It could not be opened: error " $+ N>$ $+ $> SAY SONG 0= IF NEW-SONG DROP THEN THEN
          0 GO-POS 0 TO CUR-ROW ELSE 2DROP THEN THEN ENDOF
    [CHAR] n OF KEEP? IF NEW-SONG DROP 0 GO-POS 0 TO CUR-ROW THEN ENDOF
    [CHAR] t OF S" The song's title:" SONG-NAME 20 ASK-EDIT IF SONG 20 ERASE 20 MIN SONG SWAP MOVE TRUE TO CHANGED
        ELSE 2DROP THEN ENDOF
  ENDCASE ;

\ ---------------------------------------------------------------- the keys

: HELP ( -- )
  S" Tracker" TEXT-PAGE
  S" Notes: Z S X D C V G B H N J M from C; Q 2 W 3 E R" PAGE-LINE
  S" 5 T 6 Y 7 U I the octave above, with the sample" PAGE-LINE
  S" chosen. On the sample and effect columns, 0-9 A-F." PAGE-LINE
  S" Del clears; arrows move; Tab the next channel." PAGE-LINE  S" " PAGE-LINE
  S" - =        the octave, 1 to 3" PAGE-LINE
  S" [ ]        the sample to write with" PAGE-LINE
  S" < >        rows to step after a note (0 to 8)" PAGE-LINE
  S" PgUp PgDn  the place in the song before and after" PAGE-LINE
  S" Space      play the pattern, or stop" PAGE-LINE
  S" Enter      play the song from here, or stop" PAGE-LINE
  S" F2 F3 F4   the samples, the song's list, files" PAGE-LINE  S" " PAGE-LINE
  S" Effects: 0 arpeggio  1 2 slide  3 slide to note" PAGE-LINE
  S" 4 vibrato  A volume slide  B jump  C volume" PAGE-LINE
  S" D next pattern  E special  F speed (or tempo)" PAGE-LINE
  WAIT-PAGE ;
: EDIT-KEY ( key -- done? )
  CASE
    K-UP OF -1 DOWN ENDOF   K-DOWN OF 1 DOWN ENDOF
    K-LEFT OF LEFT ENDOF   K-RIGHT OF RIGHT ENDOF
    K-TAB OF CUR-CH 1+ 3 AND TO CUR-CH  0 TO CUR-COL ENDOF
    K-HOME OF 0 TO CUR-ROW ENDOF   K-END OF 63 TO CUR-ROW ENDOF
    K-PRIOR OF CUR-POS 1- GO-POS ENDOF   K-NEXT OF CUR-POS 1+ GO-POS ENDOF
    K-DELETE OF CLEAR-FIELD ENDOF   K-BS OF CLEAR-FIELD ENDOF   127 OF CLEAR-FIELD ENDOF
    BL OF PLAYING IF STOP ELSE PLAY-PATTERN THEN ENDOF
    K-ENTER OF PLAYING IF STOP ELSE PLAY-SONG THEN ENDOF
    [CHAR] - OF OCTAVE 1- 1 MAX TO OCTAVE ENDOF   [CHAR] = OF OCTAVE 1+ 3 MIN TO OCTAVE ENDOF
    [CHAR] [ OF CUR-SMP 1- 1 MAX TO CUR-SMP ENDOF   [CHAR] ] OF CUR-SMP 1+ 31 MIN TO CUR-SMP ENDOF
    [CHAR] < OF STEP 1- 0 MAX TO STEP ENDOF   [CHAR] > OF STEP 1+ 8 MIN TO STEP ENDOF
    K-F1 OF HELP ENDOF
    K-F2 OF SAMPLES-PAGE ENDOF
    K-F3 OF SONG-PAGE ENDOF
    K-F4 OF FILES-PAGE ENDOF
    K-ESC OF KEEP? IF TRUE EXIT THEN ENDOF
    CUR-COL 0= IF DUP PIANO DUP 0< 0= IF PUT-NOTE ELSE DROP THEN
    ELSE DUP HEX-DIGIT DUP 0< 0= IF PUT-HEX ELSE DROP THEN THEN
  ENDCASE FALSE ;
: TRACKER ( -- )
  SONG 0= IF NEW-SONG 0= IF S" No memory for a song" TYPE CR EXIT THEN THEN
  APP-SCREEN  BLACK FILL-SCREEN  -1 TO PLAY-ROW
  BEGIN
    DRAW
    BEGIN INKEY ?DUP 0= WHILE FOLLOW 20 MS REPEAT
    EDIT-KEY
  UNTIL
  DROP-SONG  END-APP-SCREEN ;
