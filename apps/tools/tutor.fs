\ tutor.fs -- the Forth Tutor: lessons in Forth-2012 and in CalcForth's own
\ words, each a few pages with examples and a prompt where you type Forth
\ and see the stack, and tasks it checks for you. Your place is kept.
\ The Forth tutor entry of the Tools menu, or
\   INCLUDE apps/tools/tutor.fs   then   TUTOR
\ The lessons are apps/tools/tutor.txt (how they are written is at its
\ top); progress goes in apps/tools/tutor.sav. At the prompt, a line of
\ its own: Enter the next page, < the one before, ? a hint, = the page
\ again, # the lessons. In the list of lessons: Up/Down, Enter, Esc.

REQUIRE apps/lib/util.fs
DECIMAL

: TUTOR-FILE$ ( -- c-addr u )  S" apps/tools/tutor.txt" ;
CREATE SAVE-PATH 100 ALLOT   S" apps/tools/tutor.sav" SAVE-PATH PLACE   \ (tests put it elsewhere)
: SAVE-FILE$ ( -- c-addr u )  SAVE-PATH COUNT ;

\ ---------------------------------------------------------------- the lessons
\ Read once to find where each lesson and page starts in the file
40 CONSTANT MAX-LESSONS   240 CONSTANT MAX-PAGES
CREATE L-TITLE MAX-LESSONS 50 * ALLOT   CREATE L-FIRST MAX-LESSONS CELLS ALLOT
CREATE P-AT MAX-PAGES CELLS ALLOT   CREATE P-LESSON MAX-PAGES ALLOT   CREATE P-DONE MAX-PAGES ALLOT
CREATE P-TASK MAX-PAGES ALLOT       \ 1 if the page has a task to check
0 VALUE #LESSONS   0 VALUE #PAGES   0 VALUE TFID   0 VALUE LINE-AT
CREATE TL 300 ALLOT                 \ a line of the file
: L-NAME ( l -- c-addr u )  50 * L-TITLE + COUNT ;
: L-PAGE ( l -- p )  CELLS L-FIRST + @ ;
: L-PAGES ( l -- n )  DUP 1+ #LESSONS < IF DUP 1+ L-PAGE ELSE #PAGES THEN SWAP L-PAGE - ;
: T-LINE ( -- c-addr u flag )   \ the next line of the lessons, without a CR at its end
  TL 298 TFID READ-LINE IF 2DROP TL 0 FALSE EXIT THEN
  >R  DUP IF TL OVER + 1- C@ 13 = IF 1- THEN THEN  TL SWAP R> ;
: T-POS ( -- n )  TFID FILE-POSITION DROP D>S ;
: STARTS? ( c-addr u c-addr2 u2 -- flag )   \ in this case only
  {: a u b v :}  v u > IF FALSE EXIT THEN  a v b v COMPARE 0= ;
: INDEX ( -- ior )   \ where the lessons and pages are
  0 TO #LESSONS  0 TO #PAGES
  TUTOR-FILE$ R/O OPEN-FILE ?DUP IF NIP EXIT THEN TO TFID
  BEGIN T-POS TO LINE-AT  T-LINE WHILE
    2DUP S" ## " STARTS? IF
      #LESSONS MAX-LESSONS < IF
        3 /STRING #LESSONS 50 * L-TITLE + 50 PLACE-MAX
        #PAGES #LESSONS CELLS L-FIRST + !  #LESSONS 1+ TO #LESSONS
      ELSE 2DROP THEN
    ELSE 2DUP S" # " STARTS? IF 2DROP
      #PAGES MAX-PAGES < #LESSONS 0> AND IF
        LINE-AT #PAGES CELLS P-AT + !  #LESSONS 1- #PAGES P-LESSON + C!  0 #PAGES P-TASK + C!
        #PAGES 1+ TO #PAGES THEN
    ELSE S" ? " STARTS? IF #PAGES IF 1 #PAGES 1- P-TASK + C! THEN THEN THEN THEN
  REPEAT 2DROP
  P-DONE MAX-PAGES ERASE  0 ;

\ ---------------------------------------------------------------- colours
VARIABLE OLD-FONT
: TEXT-INK 15 INK ;   : CODE-INK 11 INK ;   : TASK-INK 10 INK ;   : NOTE-INK 8 INK ;
: STACK-INK 14 INK ;  : GOOD-INK 10 INK ;   : BAD-INK 9 INK ;     : PROMPT-INK 7 INK ;
: PLAIN ( -- )  S" INK" OPTION@ INK  S" PAPER" OPTION@ PAPER ;
: BAR ( c-addr u -- )   \ a line of white on blue
  12 PAPER 15 INK  53 MIN DUP >R TYPE  53 R> - SPACES  S" PAPER" OPTION@ PAPER  CR ;
: WRAPPED ( c-addr u -- )   \ a line, broken at spaces to fit 53 columns
  BEGIN DUP 53 > WHILE
    OVER 53 BEGIN DUP 0> IF 2DUP + C@ BL <> ELSE FALSE THEN WHILE 1- REPEAT NIP
    DUP 0= IF DROP 52 THEN  >R OVER R@ TYPE CR  R> 1+ /STRING  4 SPACES
  REPEAT TYPE CR ;

\ ---------------------------------------------------------------- a page
0 VALUE PG   0 VALUE HINTS   0 VALUE PASSED
CREATE CHK 300 ALLOT   CREATE HINT 300 ALLOT   CREATE ANS 300 ALLOT   CREATE PTITLE 60 ALLOT
: PAGE-LINES ( xt -- )   \ xt ( c-addr u -- ) for each line of page PG after its title
  {: xt :}
  PG CELLS P-AT + @ S>D TFID REPOSITION-FILE DROP  T-LINE 2DROP DROP
  BEGIN T-LINE WHILE
    2DUP S" #" STARTS? IF 2DROP EXIT THEN
    xt EXECUTE
  REPEAT 2DROP ;
: KEEP ( c-addr u -- )   \ the page's task check, hint and answer
  2DUP S" @ " STARTS? IF 2 /STRING CHK 300 PLACE-MAX EXIT THEN
  2DUP S" !! " STARTS? IF 3 /STRING ANS 300 PLACE-MAX EXIT THEN
  2DUP S" ! " STARTS? IF 2 /STRING HINT 300 PLACE-MAX EXIT THEN  2DROP ;
: LOAD-PAGE ( p -- )   \ its title, check, hint and answer
  TO PG  0 CHK C!  0 HINT C!  0 ANS C!  0 TO HINTS  FALSE TO PASSED
  PG CELLS P-AT + @ S>D TFID REPOSITION-FILE DROP
  T-LINE IF 2 /STRING PTITLE 60 PLACE-MAX ELSE 2DROP 0 PTITLE C! THEN
  ['] KEEP PAGE-LINES ;
: SHOW-LINE ( c-addr u -- )   \ a line of the page, as its kind is shown
  2DUP S" @ " STARTS? >R 2DUP S" !" STARTS? R> OR >R 2DUP S" \" STARTS? R> OR IF 2DROP EXIT THEN
  2DUP S" ? " STARTS? IF TASK-INK 2 /STRING WRAPPED EXIT THEN
  2DUP S"     " STARTS? IF CODE-INK WRAPPED EXIT THEN
  TEXT-INK WRAPPED ;
: LESSON# ( -- l )  PG P-LESSON + C@ ;
: PAGE-IN-LESSON ( -- n )  PG LESSON# L-PAGE - 1+ ;
: SHOW-PAGE ( -- )
  PAGE
  <$ LESSON# 1+ N>$ $+ S" . " $+ LESSON# L-NAME $+ S"  -- " $+ PTITLE COUNT $+ $> BAR
  ['] SHOW-LINE PAGE-LINES
  NOTE-INK <$ S" Page " $+ PAGE-IN-LESSON N>$ $+ S"  of " $+ LESSON# L-PAGES N>$ $+
  S" .  Enter: next  <: back  ?: hint  =: again  #: lessons" $+ $> WRAPPED  TEXT-INK ;

\ ---------------------------------------------------------------- checking a task
\ The check runs on top of what you left, and takes away what it adds
CREATE WANT 32 CELLS ALLOT   0 VALUE #WANT
: WANTED ( c-addr u -- )   \ the numbers to compare with, in decimal
  0 TO #WANT  BASE @ >R DECIMAL
  BEGIN NEXT-TOKEN DUP WHILE
    S>NUMBER? IF D>S #WANT 32 < IF WANT #WANT CELLS + !  #WANT 1+ TO #WANT ELSE DROP THEN ELSE 2DROP THEN
  REPEAT 2DROP 2DROP  R> BASE ! ;
: SPLIT-BAR ( c-addr u -- code u want u )   \ around the |
  2DUP S" |" SEARCH IF 2SWAP 2 PICK - 2SWAP 1 /STRING ELSE 2DROP 0 0 THEN ;
: STACK-IS? ( -- flag )   \ is the whole stack the numbers wanted?
  DEPTH #WANT <> IF FALSE EXIT THEN
  #WANT 0 ?DO  DEPTH 1- I - PICK  WANT I CELLS + @ <> IF FALSE UNLOOP EXIT THEN  LOOP TRUE ;
0 VALUE D0   0 VALUE F0
: DROP-NEW ( -- )  BEGIN DEPTH D0 > WHILE DROP REPEAT  BEGIN FDEPTH F0 > WHILE FDROP REPEAT ;
: RUN-CHECK ( c-addr u -- flag )   \ run code on top: false if it fails
  DEPTH 2 - TO D0  FDEPTH TO F0  ['] EVALUATE CATCH IF 2DROP FALSE ELSE TRUE THEN ;
: NEW-ARE? ( -- flag )   \ are the numbers the check left the ones wanted?
  DEPTH D0 - #WANT <> IF FALSE EXIT THEN
  #WANT 0 ?DO  #WANT 1- I - PICK  WANT I CELLS + @ <> IF FALSE UNLOOP EXIT THEN  LOOP TRUE ;
: SAME-AS-MINE? ( -- flag )   \ did the check leave just what you left?
  DEPTH D0 - D0 <> IF FALSE EXIT THEN
  D0 0 ?DO  D0 1- I - PICK  D0 2* I - PICK  <> IF FALSE UNLOOP EXIT THEN  LOOP TRUE ;
: NEAR? ( F: a b -- ) ( -- flag )  F- FABS 1E-6 F< ;
0 VALUE RESULT   CREATE WANT$ 80 ALLOT
: FINISH ( flag -- flag )  TO RESULT  DROP-NEW  RESULT ;   \ what the check added goes
: CHECK-S ( c-addr u -- flag )  WANTED STACK-IS? ;
: CHECK-R ( c-addr u -- flag )
  SPLIT-BAR WANTED  RUN-CHECK IF NEW-ARE? ELSE FALSE THEN  FINISH ;
: CHECK-E ( c-addr u -- flag )  RUN-CHECK IF SAME-AS-MINE? ELSE FALSE THEN  FINISH ;
: CHECK-F ( c-addr u -- flag )
  SPLIT-BAR 2SWAP TRIM
  DUP 0= IF 2DROP   \ no code: your float stack is the number
    FDEPTH 1 = IF TRIM >FLOAT IF FOVER NEAR? EXIT THEN FALSE EXIT THEN  2DROP FALSE EXIT THEN
  2SWAP WANT$ 80 PLACE-MAX
  RUN-CHECK 0= IF FALSE FINISH EXIT THEN
  FDEPTH F0 - 1 = IF WANT$ COUNT TRIM >FLOAT IF NEAR? ELSE FALSE THEN ELSE FALSE THEN  FINISH ;
CREATE WORD$ 40 ALLOT
: CHECK-D ( c-addr u -- flag )  TRIM WORD$ 40 PLACE-MAX  WORD$ FIND NIP 0<> ;
: CHECKED? ( -- flag )   \ does what you have done pass this page's check?
  CHK C@ 0= IF FALSE EXIT THEN
  CHK COUNT TRIM OVER C@ >UPPER >R 1 /STRING TRIM R>
  CASE
    [CHAR] S OF CHECK-S ENDOF  [CHAR] R OF CHECK-R ENDOF  [CHAR] E OF CHECK-E ENDOF
    [CHAR] F OF CHECK-F ENDOF  [CHAR] D OF CHECK-D ENDOF
    >R 2DROP FALSE R>
  ENDCASE ;

\ ---------------------------------------------------------------- progress
: SAVE ( -- )
  SAVE-FILE$ W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  #PAGES 0 ?DO I P-DONE + C@ IF [CHAR] 1 ELSE [CHAR] 0 THEN TL I + C! LOOP
  TL #PAGES f WRITE-LINE DROP  PG N>$ f WRITE-LINE DROP  f CLOSE-FILE DROP ;
: LOAD-SAVE ( -- )
  0 TO PG  SAVE-FILE$ R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  TL 298 f READ-LINE NIP 0= IF #PAGES MIN 0 ?DO TL I + C@ [CHAR] 1 = 1 AND P-DONE I + C! LOOP ELSE DROP THEN
  TL 298 f READ-LINE NIP 0= IF TL SWAP S>NUMBER? IF D>S 0 MAX #PAGES 1- MIN TO PG ELSE 2DROP THEN ELSE DROP THEN
  f CLOSE-FILE DROP ;
: LESSON-DONE? ( l -- flag )   \ each task in it passed, and each other page seen
  DUP L-PAGE SWAP L-PAGES BOUNDS ?DO I P-DONE + C@ 0= IF FALSE UNLOOP EXIT THEN LOOP TRUE ;

\ ---------------------------------------------------------------- the prompt
\ What you type runs as at Forth's own prompt; the stack you build stays
\ (the tutor keeps nothing of its own on it) until the page changes
CREATE IN-LINE 256 ALLOT   0 VALUE #IN   0 VALUE NEXT-STEP   \ 1 next, -1 back, 2 lessons
: CLEAR-STACKS ( -- )  BEGIN DEPTH WHILE DROP REPEAT  BEGIN FDEPTH WHILE FDROP REPEAT ;
: .STACKS ( -- )   \ both stacks, bottom first, in the base in use
  AT-XY? DROP IF CR THEN   \ on a line of its own, after what the line printed
  STACK-INK ." Stack: " DEPTH 0= IF ." empty" ELSE DEPTH 0 DO DEPTH 1- I - PICK . LOOP THEN
  FDEPTH IF ."   Floats: " FDEPTH 0 DO FDEPTH 1- I - FPICK F. LOOP THEN  CR TEXT-INK ;
: SHOW-HINT ( -- )
  HINTS 1+ TO HINTS
  HINT C@ 0= ANS C@ 0= AND IF NOTE-INK ." Nothing to hint at here: try the examples." CR EXIT THEN
  HINTS 1 = HINT C@ 0<> AND IF TASK-INK ." Hint: " HINT COUNT WRAPPED EXIT THEN
  ANS C@ IF TASK-INK ." One answer: " CODE-INK ANS COUNT WRAPPED THEN ;
: TRY ( -- )   \ run the line typed
  IN-LINE #IN ['] EVALUATE CATCH ?DUP IF
    >R 2DROP  BAD-INK ." Error " R@ . ." : " R> ERROR$ TYPE CR
    STATE @ IF ['] [ EXECUTE  NOTE-INK ." (the definition was left unfinished)" CR THEN  TEXT-INK
  THEN
  STATE @ IF NOTE-INK ." (compiling: go on, and end with ;)" CR TEXT-INK EXIT THEN
  .STACKS
  PASSED 0= IF CHECKED? IF
    TRUE TO PASSED  1 PG P-DONE + C!  SAVE
    GOOD-INK ." Well done! Enter goes on to the next page." CR TEXT-INK THEN THEN ;
: COMMAND? ( -- flag )   \ a line of its own that the tutor takes
  #IN 0= IF 1 TO NEXT-STEP TRUE EXIT THEN
  IN-LINE #IN TRIM {: a u :}
  u 1 <> IF FALSE EXIT THEN
  a C@ CASE
    [CHAR] < OF -1 TO NEXT-STEP TRUE ENDOF
    [CHAR] # OF 2 TO NEXT-STEP TRUE ENDOF
    [CHAR] = OF SHOW-PAGE TRUE ENDOF
    [CHAR] ? OF SHOW-HINT TRUE ENDOF
    FALSE SWAP
  ENDCASE ;
: ON-PAGE ( -- )   \ show page PG and take lines until one leaves it
  CLEAR-STACKS  DECIMAL  PG LOAD-PAGE  SHOW-PAGE  0 TO NEXT-STEP  SAVE
  PG P-TASK + C@ 0= IF 1 PG P-DONE + C! THEN
  BEGIN
    CURSOR-ON PROMPT-INK ." > " TEXT-INK  IN-LINE 255 ACCEPT TO #IN  CR
    COMMAND? 0= IF TRY THEN
    NEXT-STEP
  UNTIL
  STATE @ IF ['] [ EXECUTE THEN  CLEAR-STACKS  DECIMAL ;

\ ---------------------------------------------------------------- the lessons' list
0 VALUE PICK-L
: L-ROW ( l -- )   \ a lesson in the list
  DUP 2 + 0 SWAP AT-XY
  DUP PICK-L = IF 12 PAPER 15 INK ELSE S" PAPER" OPTION@ PAPER DUP LESSON-DONE? IF 10 ELSE 15 THEN INK THEN
  DUP LESSON-DONE? IF ." * " ELSE ."   " THEN
  DUP 1+ 2 .R ." . " L-NAME 45 MIN DUP >R TYPE 45 R> - SPACES
  S" PAPER" OPTION@ PAPER ;
: DRAW-LIST ( -- )
  PAGE  S" The Forth Tutor: lessons (* done)" BAR
  #LESSONS 0 ?DO I L-ROW LOOP
  0 23 AT-XY NOTE-INK ." Up/Down choose, Enter starts it, Esc leaves" CR
  ." (Enter on the lesson you are in carries on there)" TEXT-INK ;
: LIST-KEYS ( -- l | -1 )   \ the lesson chosen, or -1 for Esc
  DRAW-LIST
  BEGIN EKEY 255 AND
    CASE
      K-UP OF PICK-L DUP 1- 0 MAX TO PICK-L  L-ROW PICK-L L-ROW ENDOF
      K-DOWN OF PICK-L DUP 1+ #LESSONS 1- MIN TO PICK-L  L-ROW PICK-L L-ROW ENDOF
      K-ENTER OF PICK-L EXIT ENDOF
      K-ESC OF -1 EXIT ENDOF
    ENDCASE
  AGAIN ;

\ ---------------------------------------------------------------- the tutor
: STEP ( -- flag )   \ after a page: true to show the list
  NEXT-STEP CASE
    1 OF PG 1+ #PAGES < IF PG 1+ TO PG FALSE ELSE 0 TO PG TRUE THEN ENDOF
    -1 OF PG 1- 0 MAX TO PG FALSE ENDOF
    TRUE SWAP
  ENDCASE ;
: TUTOR ( -- )
  INDEX ?DUP IF ." The lessons, apps/tools/tutor.txt, are not there: " ERROR$ TYPE CR EXIT THEN
  #PAGES 0= IF ." There are no lessons in apps/tools/tutor.txt" CR TFID CLOSE-FILE DROP EXIT THEN
  FONT@ OLD-FONT !  1 FONT  LOAD-SAVE  PG P-LESSON + C@ TO PICK-L
  BEGIN
    LIST-KEYS DUP 0< IF DROP SAVE TFID CLOSE-FILE DROP PLAIN PAGE OLD-FONT @ FONT EXIT THEN
    DUP PG P-LESSON + C@ <> IF L-PAGE TO PG ELSE DROP THEN
    BEGIN ON-PAGE STEP UNTIL
    PG P-LESSON + C@ TO PICK-L
  AGAIN ;
