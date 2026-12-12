\ tutor.fs -- the Forth Tutor's lessons (apps/tools/tutor.txt): each task,
\ done with the lesson's own answer in order, as a learner would type it,
\ passes its check, and its check does not pass on an empty stack first;
\ and the text fits the screen. From the repository root:
\   tests/apps/run.sh build/host32/calcforth

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
INCLUDE apps/tools/tutor.fs
DECIMAL
S" build/tutor-test.sav" SAVE-PATH PLACE   \ not the learner's progress

INDEX 0= S" the lessons can be read" CHECK
#LESSONS 19 > S" twenty lessons" CHECK
CREATE WHAT 80 ALLOT
: PAGE-NAME ( -- c-addr u )   \ for a failure: the lesson and the page
  LESSON# L-NAME WHAT PLACE  S" : " WHAT +PLACE  PTITLE COUNT WHAT +PLACE  WHAT COUNT ;
: S-OR-E? ( -- flag )  CHK COUNT TRIM DUP IF DROP C@ >UPPER DUP [CHAR] S = SWAP [CHAR] E = OR ELSE 2DROP FALSE THEN ;
: EMPTY-FAILS ( -- )   \ a stack check must not pass before anything is typed
  CLEAR-STACKS  S-OR-E? 0= IF EXIT THEN
  CHECKED? 0=  PAGE-NAME CHECK ;
: ANSWERED ( -- )   \ the answer, typed at the prompt, passes the check
  CLEAR-STACKS  ANS COUNT DUP TO #IN IN-LINE SWAP MOVE  TRY
  PASSED  PAGE-NAME CHECK  CLEAR-STACKS ;
: EVERY-TASK ( -- )
  #PAGES 0 DO
    I P-TASK + C@ IF
      I LOAD-PAGE
      ANS C@ 0<> CHK C@ 0<> AND  PAGE-NAME CHECK
      EMPTY-FAILS  ANSWERED
    THEN
  LOOP ;
EVERY-TASK

\ every line shown fits the 53 columns (answers are wrapped when shown)
: FITS ( c-addr u -- )
  2DUP S" !!" STARTS? >R 2DUP S" \" STARTS? R> OR IF 2DROP EXIT THEN
  DUP 53 > IF ." too long: " TYPE CR 1 #FAILED +! ELSE 2DROP 1 #PASSED +! THEN ;
: ALL-FIT ( -- )
  0 0 TFID REPOSITION-FILE DROP
  BEGIN T-LINE WHILE FITS REPEAT 2DROP ;
ALL-FIT
S" hello.txt" FILE-EXISTS? 0= S" the lesson's file was deleted again" CHECK

CR .( tutor checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
