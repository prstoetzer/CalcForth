\ todo.fs -- a to-do list, kept in apps/office/todo.txt the todo.txt way,
\ so other programs can read it: a task a line; "x 2026-12-10 " in front
\ when it is done; "(A) " in front for a priority; "due:2026-12-24" for a
\ date it is due.
\ A CalcForth office program: OFFICE, or  INCLUDE apps/office/todo.fs  then  TODO
\ Keys: Enter or A add; Space done or not; E change; P priority; D due
\ date; Del delete; S sort; H hide the done ones; F1 help; Esc saves.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/time.fs
DECIMAL

: TODO-FILE ( -- c-addr u )  S" apps/office/todo.txt" ;
120 CONSTANT /TASK   200 CONSTANT MAX-TASKS
0 VALUE TASKS   0 VALUE #TASKS   0 VALUE HIDE?   0 VALUE CHANGED?
: TASK ( i -- c-addr )  /TASK * TASKS + ;     \ a counted line
: TASK$ ( i -- c-addr u )  TASK COUNT ;
: TASK! ( c-addr u i -- )  >R TRIM R> TASK /TASK PLACE-MAX  TRUE TO CHANGED? ;
: DONE? ( i -- flag )  TASK$ S" x " PREFIX? ;
: PRIORITY ( i -- char | 0 )   \ (A) at the start
  TASK$ DUP 4 < IF 2DROP 0 EXIT THEN
  OVER C@ [CHAR] ( <> IF 2DROP 0 EXIT THEN
  OVER 2 + C@ [CHAR] ) <> IF 2DROP 0 EXIT THEN
  DROP 1+ C@ DUP [CHAR] A [CHAR] Z 1+ WITHIN 0= IF DROP 0 THEN ;
: 2DIG ( c-addr -- n )  DUP C@ [CHAR] 0 - 10 * SWAP 1+ C@ [CHAR] 0 - + ;
: DATE? ( c-addr u -- days true | false )   \ 2026-12-24
  DUP 10 < IF 2DROP FALSE EXIT THEN DROP
  DUP 4 0 0 2SWAP >NUMBER NIP IF 2DROP DROP FALSE EXIT THEN D>S
  OVER 5 + 2DIG ROT 8 + 2DIG  OVER 1 13 WITHIN OVER 1 32 WITHIN AND 0= IF 2DROP DROP FALSE EXIT THEN
  DAYS TRUE ;
: DUE ( i -- days | 0 )   \ the date after due:
  TASK$ S" due:" SEARCH IF 4 /STRING DATE? IF EXIT THEN ELSE 2DROP THEN 0 ;
: BODY ( i -- c-addr u )   \ the text, without x and its date, or a priority
  DUP DONE? IF TASK$ 2 /STRING 2DUP DATE? IF DROP 10 /STRING THEN TRIM EXIT THEN
  DUP PRIORITY IF TASK$ 4 /STRING EXIT THEN  TASK$ ;
: TODAY# ( -- days )  LOCAL-NOW SECS>DAYS ;
: DATE$ ( days -- c-addr u )   \ 2026-12-24
  CIVIL <$ ROT N>$ $+ [CHAR] - $C+ SWAP 2 N>$0 $+ [CHAR] - $C+ 2 N>$0 $+ $> ;

\ ---------------------------------------------------------------- changing tasks
CREATE NEW$ 130 ALLOT
: N+ ( c-addr u -- )   \ add to NEW$
  126 NEW$ C@ - MIN 0 MAX  >R  NEW$ COUNT + R@ MOVE  NEW$ C@ R> + NEW$ C! ;
: TOGGLE ( i -- )   \ done, or not done
  DUP DONE? IF DUP BODY 0 NEW$ C! N+ ELSE
    0 NEW$ C! S" x " N+ TODAY# DATE$ N+ S"  " N+ DUP BODY N+ THEN
  NEW$ COUNT ROT TASK! ;
: SET-PRIORITY ( i -- )   \ none, A, B, C, none
  DUP DONE? IF DROP EXIT THEN
  DUP PRIORITY CASE 0 OF [CHAR] A ENDOF [CHAR] A OF [CHAR] B ENDOF [CHAR] B OF [CHAR] C ENDOF
    >R 0 R> ENDCASE {: ix p :}
  0 NEW$ C!  p IF S" (" N+ p PAD C! PAD 1 N+ S" ) " N+ THEN  ix BODY N+  NEW$ COUNT ix TASK! ;
: WITHOUT-DUE ( i -- )   \ NEW$: the line without its due: date
  0 NEW$ C!  TASK$ BEGIN DUP WHILE NEXT-TOKEN 2DUP S" due:" PREFIX? IF 2DROP ELSE
    NEW$ C@ IF S"  " N+ THEN N+ THEN REPEAT 2DROP ;
: SET-DUE ( i -- )
  S" Due (2026-12-24, +3 for in 3 days, blank: none):" ASK-LINE 0= IF 2DROP DROP EXIT THEN TRIM
  ROT DUP WITHOUT-DUE {: ix :}
  DUP IF OVER C@ [CHAR] + = IF 1 /STRING 0 0 2SWAP >NUMBER 2DROP D>S TODAY# + TRUE
    ELSE DATE? THEN
    IF S"  due:" N+ DATE$ N+ ELSE S" That is not a date -- any key" NOTE-BAR GETKEY DROP EXIT THEN
  ELSE 2DROP THEN
  NEW$ COUNT ix TASK! ;
: DELETE ( i -- )
  DUP 1+ TASK OVER TASK #TASKS 3 PICK - 1- /TASK * MOVE DROP  #TASKS 1- TO #TASKS  TRUE TO CHANGED? ;
: ADD ( -- )
  #TASKS MAX-TASKS < 0= IF S" The list is full -- any key" NOTE-BAR GETKEY DROP EXIT THEN
  S" A new task:" 110 ASK-LONG IF TRIM DUP IF #TASKS DUP 1+ TO #TASKS TASK! ELSE 2DROP THEN
  ELSE 2DROP THEN ;
: KEY< ( i j -- flag )   \ should task i come before task j? not done, priority, due, text
  {: a b :}
  a DONE? b DONE? <> IF b DONE? EXIT THEN
  a PRIORITY ?DUP 0= IF 91 THEN  b PRIORITY ?DUP 0= IF 91 THEN  2DUP <> IF < EXIT THEN 2DROP
  a DUE ?DUP 0= IF 100000 THEN  b DUE ?DUP 0= IF 100000 THEN  2DUP <> IF < EXIT THEN 2DROP
  a BODY b BODY COMPARE 0< ;
: SORT ( -- )   \ an insertion sort, with the spare place after the last task
  #TASKS 1 MAX 1 ?DO   \ (none or one: nothing to sort)
    I TASK MAX-TASKS TASK /TASK MOVE  I
    BEGIN DUP 0> IF MAX-TASKS OVER 1- KEY< ELSE FALSE THEN
    WHILE DUP 1- TASK OVER TASK /TASK MOVE 1- REPEAT
    MAX-TASKS TASK SWAP TASK /TASK MOVE
  LOOP  TRUE TO CHANGED? ;

\ ---------------------------------------------------------------- the file
: LOAD ( -- )
  0 TO #TASKS  FALSE TO CHANGED?
  TODO-FILE R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN #TASKS MAX-TASKS < IF #TASKS TASK 1+ /TASK 2 - f READ-LINE 0= AND ELSE 0 FALSE THEN WHILE
    #TASKS TASK 1+ SWAP TRIM DUP IF #TASKS TASK! #TASKS 1+ TO #TASKS ELSE 2DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP  FALSE TO CHANGED? ;
: SAVE ( -- )
  CHANGED? 0= IF EXIT THEN
  TODO-FILE W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  #TASKS 0 ?DO I TASK$ f WRITE-LINE DROP LOOP  f CLOSE-FILE DROP  FALSE TO CHANGED? ;

\ ---------------------------------------------------------------- the screen
: SHOWN? ( i -- flag )  HIDE? IF DONE? 0= ELSE DROP TRUE THEN ;
: #SHOWN ( -- n )  0 #TASKS 0 ?DO I SHOWN? IF 1+ THEN LOOP ;
: NTH ( n -- i | -1 )  #TASKS 0 ?DO I SHOWN? IF DUP 0= IF DROP I UNLOOP EXIT THEN 1- THEN LOOP DROP -1 ;
: TASK-ROW ( n row -- )   \ for LIST-PICK
  SWAP NTH {: row ix :}
  $CLEAR ix DONE? IF S" [x] " ELSE S" [ ] " THEN $+
  ix PRIORITY ?DUP IF [CHAR] ( $C+ $C+ S" ) " $+ THEN
  ix BODY BEGIN DUP WHILE NEXT-TOKEN 2DUP S" due:" PREFIX? IF 2DROP ELSE $+ BL $C+ THEN REPEAT 2DROP
  ix DUE ?DUP IF 41 $PAD S"  due " $+ DATE$ 5 /STRING $+ THEN
  TEXT-BG @ BLACK = IF
    ix DONE? IF GRAY ELSE ix DUE ?DUP IF TODAY# 2DUP < IF 2DROP RED ELSE = IF YELLOW ELSE WHITE THEN THEN
    ELSE ix PRIORITY [CHAR] A = IF ORANGE ELSE WHITE THEN THEN THEN COLOR THEN
  0 row 53 $AT-FIELD ;
: TODO-HELP ( -- )
  S" To-do list" TEXT-PAGE
  S" Enter or A adds a task. Space marks the task chosen" PAGE-LINE
  S" done (or not). P gives it a priority, A, B or C (or" PAGE-LINE
  S" none again); D a date it is due: overdue tasks are" PAGE-LINE
  S" red, those due today yellow. E changes its line, Del" PAGE-LINE
  S" deletes it. S sorts: tasks not done, by priority," PAGE-LINE
  S" then date due. H hides the done ones, or shows them." PAGE-LINE
  S" " PAGE-LINE
  S" The list is apps/office/todo.txt, in the todo.txt" PAGE-LINE
  S" form other programs read: x 2026-12-10 for done," PAGE-LINE
  S" (A) for a priority, due:2026-12-24 for the date." PAGE-LINE
  S" It is saved when you leave." PAGE-LINE
  WAIT-PAGE ;
0 VALUE CUR   0 VALUE IX
: YES? ( -- flag )  GETKEY DUP [CHAR] y = SWAP [CHAR] Y = OR ;
: TODO-KEY ( key -- flag )   \ true to leave
  CUR NTH TO IX
  CASE
    K-ENTER OF ADD ENDOF  [CHAR] a OF ADD ENDOF  [CHAR] A OF ADD ENDOF
    BL OF IX 0< 0= IF IX TOGGLE THEN ENDOF
    [CHAR] p OF IX 0< 0= IF IX SET-PRIORITY THEN ENDOF  [CHAR] P OF IX 0< 0= IF IX SET-PRIORITY THEN ENDOF
    [CHAR] d OF IX 0< 0= IF IX SET-DUE THEN ENDOF  [CHAR] D OF IX 0< 0= IF IX SET-DUE THEN ENDOF
    [CHAR] e OF IX 0< 0= IF S" Change the task:" IX TASK$ 110 ASK-EDIT IF IX TASK! ELSE 2DROP THEN THEN ENDOF
    [CHAR] E OF IX 0< 0= IF S" Change the task:" IX TASK$ 110 ASK-EDIT IF IX TASK! ELSE 2DROP THEN THEN ENDOF
    K-DELETE OF IX 0< 0= IF S" Delete this task? Y deletes" NOTE-BAR YES? IF IX DELETE THEN THEN ENDOF
    [CHAR] s OF SORT 0 TO CUR ENDOF  [CHAR] S OF SORT 0 TO CUR ENDOF
    [CHAR] h OF HIDE? 0= TO HIDE? 0 TO CUR ENDOF  [CHAR] H OF HIDE? 0= TO HIDE? 0 TO CUR ENDOF
    K-F1 OF TODO-HELP ENDOF
    K-ESC OF TRUE EXIT ENDOF
  ENDCASE FALSE ;
: TODO ( -- )
  MAX-TASKS 1+ /TASK * ALLOCATE IF DROP EXIT THEN TO TASKS
  APP-SCREEN  LOAD  0 TO CUR  0 TO LIST-TOP
  BEGIN
    BLACK FILL-SCREEN
    <$ S" To do: " $+ 0 #TASKS 0 ?DO I DONE? 0= IF 1+ THEN LOOP N>$ $+ S"  left" $+
      HIDE? IF S"   (done ones hidden)" $+ THEN $> TITLE-BAR
    S" Enter add, Space done, P, D due, E, Del, S, H, Esc" KEY-BAR
    1 TO LIST-ROW 23 TO LIST-ROWS
    #SHOWN CUR ['] TASK-ROW LIST-PICK SWAP TO CUR
    TODO-KEY IF SAVE TASKS FREE DROP END-APP-SCREEN EXIT THEN
  AGAIN ;
