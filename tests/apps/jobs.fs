\ jobs.fs -- background jobs (EVERY, AFTER, STOP-JOB, STOP-JOBS, PAUSE, JOB?):
\ they run while MS waits and when a program calls PAUSE, once or again and
\ again, and one that fails or upsets the stacks is stopped.
\ From the repository root:   build/host32/calcforth -q tests/apps/jobs.fs
0 VALUE FAILS  0 VALUE PASSES
: CHECK ( flag c-addr u -- )
  ROT IF 2DROP PASSES 1+ TO PASSES ELSE ." FAIL " TYPE CR FAILS 1+ TO FAILS THEN ;
VARIABLE N
: TICK  1 N +! ;
: BAD  1 0 / DROP ;
: LEAK  7 ;
: SLOW  1 N +! 30 MS ;            \ waits itself: jobs do not start inside jobs
: JOB-ON? ( id -- flag )  JOB? DUP IF NIP THEN 0<> ;
0 VALUE ID

: CHECK-EVERY
  0 N !  ['] TICK 50 EVERY TO ID
  ID 0 16 WITHIN S" EVERY gives a job number" CHECK
  520 MS  N @ 6 13 WITHIN S" EVERY 50 ran about ten times in 520 ms" CHECK
  ID STOP-JOB  N @  200 MS  N @ = S" STOP-JOB stops it" CHECK
  ID JOB-ON? 0= S" and frees its place" CHECK ;
CHECK-EVERY

: CHECK-AFTER
  0 N !  ['] TICK 100 AFTER TO ID
  50 MS  N @ 0= S" AFTER waits" CHECK
  300 MS  N @ 1 = S" AFTER runs once" CHECK
  ID JOB-ON? 0= S" and is gone after" CHECK ;
CHECK-AFTER

: CHECK-PAUSE
  0 N !  ['] TICK 0 EVERY TO ID
  PAUSE  N @ 1 = S" PAUSE runs a job that is due" CHECK
  PAUSE PAUSE  N @ 3 = S" EVERY 0 is due at each PAUSE" CHECK
  STOP-JOBS  PAUSE  N @ 3 = S" STOP-JOBS stops them all" CHECK ;
CHECK-PAUSE

: CHECK-FAILING
  ['] BAD 0 EVERY TO ID  50 MS
  ID JOB-ON? 0= S" a job that fails is stopped" CHECK
  DEPTH  ['] LEAK 0 EVERY TO ID  50 MS  DEPTH 1- =  S" a job's leftovers are dropped" CHECK
  ID JOB-ON? 0= S" and the job stopped" CHECK ;
CHECK-FAILING

: CHECK-NESTING
  0 N !  ['] SLOW 0 EVERY TO ID  200 MS  ID STOP-JOB
  N @ 2 9 WITHIN S" a job that waits is not started again inside itself" CHECK ;
CHECK-NESTING

: CHECK-FULL
  16 0 DO ['] TICK 100000 EVERY DROP LOOP
  ['] TICK 100000 EVERY -1 = S" a 17th job is refused" CHECK
  STOP-JOBS  ['] TICK 100000 EVERY 0= S" and the places are free again" CHECK
  STOP-JOBS ;
CHECK-FULL

: CHECK-STACKS
  0 N !  1 2 3  ['] TICK 0 EVERY DROP  100 MS  STOP-JOBS
  3 = SWAP 2 = AND SWAP 1 = AND S" a job leaves the waiting program's stack alone" CHECK
  N @ 0> S" while it ran" CHECK ;
CHECK-STACKS
: CHECK-LIST
  ['] TICK 250 EVERY TO ID  ID JOB? ['] TICK = SWAP 250 = AND S" JOB? gives the word and its period" CHECK
  ['] TICK 300 AFTER TO ID  ID JOB? DROP -300 = S" and a negative one for once" CHECK
  STOP-JOBS  ID JOB? 0= S" and 0 for none" CHECK ;
CHECK-LIST
.( jobs checks: ) PASSES . .( passed, ) FAILS . .( failed) CR
