\ editor.fs -- a text editor for files on the SD card.
\   INCLUDE apps/office/editor.fs   then   EDITOR
\ or, from a program or the prompt:  S" notes.txt" EDIT-FILE
\ Keys: the arrows; Home and End of the line; PgUp and PgDn; Enter (keeping
\ the line's indent); Backspace; Del; Tab (two spaces).
\   Ctrl+S save    Ctrl+O open      Ctrl+N new      Esc  leave
\   Ctrl+F find    Ctrl+G again     Ctrl+R replace  Ctrl+L go to a line
\   Ctrl+K cut the line   Ctrl+P copy the line   Ctrl+U put the lines back
\   Ctrl+T the top        Ctrl+B the bottom      F1 these keys
\ F2 to F7 are the same as Ctrl+S, O, F, G, R and L. Text is kept in the
\ PicoCalc's characters (Latin-1); tabs become spaces and Windows line ends
\ become plain ones when a file is opened. The files opened last are
\ listed in apps/office/recent.txt.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/files.fs
DECIMAL

\ ---------------------------------------------------------------- the text

\ The text is kept in one buffer with a gap at the cursor: the text before
\ the cursor is at the start, the text after it at the end
0 VALUE TB   0 VALUE TSIZE   0 VALUE GS   0 VALUE GE
: TLEN ( -- n )  GS TSIZE GE - + ;
: T@ ( pos -- char )  DUP GS < IF TB + C@ ELSE GE GS - + TB + C@ THEN ;
: GAP-TO ( pos -- )   \ move the cursor (and the gap) to a place in the text
  {: p | n :}
  p GS < IF GS p - TO n  TB p + TB GE + n - n MOVE  p TO GS  GE n - TO GE EXIT THEN
  p GS > IF p GS - TO n  TB GE + TB GS + n MOVE  GS n + TO GS  GE n + TO GE THEN ;
: CUR ( -- pos )  GS ;
: INS ( char -- flag )  GS GE = IF DROP FALSE EXIT THEN  TB GS + C!  GS 1+ TO GS  TRUE ;
: DEL> ( -- )  GE TSIZE < IF GE 1+ TO GE THEN ;   \ the character after the cursor
: <DEL ( -- )  GS IF GS 1- TO GS THEN ;            \ and the one before it
: SOL ( pos -- pos' )  BEGIN DUP IF DUP 1- T@ 10 <> ELSE FALSE THEN WHILE 1- REPEAT ;   \ start of line
: EOL ( pos -- pos' )  BEGIN DUP TLEN < IF DUP T@ 10 <> ELSE FALSE THEN WHILE 1+ REPEAT ;   \ end
: LINE-AFTER ( pos -- pos' | -1 )  EOL DUP TLEN < IF 1+ ELSE DROP -1 THEN ;
: LINE-BEFORE ( pos -- pos' | -1 )  SOL DUP IF 1- SOL ELSE DROP -1 THEN ;
: LINES-TO ( pos -- n )   \ how many line ends come before a place
  0 SWAP 0 ?DO I T@ 10 = - LOOP ;

\ ---------------------------------------------------------------- the screen

23 CONSTANT EROWS   53 CONSTANT ECOLS
0 VALUE TOP   1 VALUE TOP-LINE   0 VALUE LEFT   0 VALUE WANT   0 VALUE CHANGED
0 VALUE HL   0 VALUE #HL                        \ found text, shown in yellow
CREATE FNAME 80 ALLOT   0 FNAME C!
CREATE ROW-BUF ECOLS ALLOT
: COL ( -- n )  CUR DUP SOL - ;
: CUR-LINE ( -- n )   \ the cursor's line, counted from the top of the screen
  TOP-LINE  CUR TOP MAX TOP ?DO I T@ 10 = - LOOP ;
: TOP-UP ( -- )   \ the screen starts at the cursor's line, above where it did
  CUR SOL  TOP-LINE TOP 2 PICK ?DO I T@ 10 = + LOOP  TO TOP-LINE  TO TOP ;
: SCROLL ( -- )   \ keep the cursor on the screen
  CUR TOP < IF TOP-UP THEN
  BEGIN CUR-LINE TOP-LINE - EROWS < 0= WHILE TOP LINE-AFTER TO TOP  TOP-LINE 1+ TO TOP-LINE REPEAT
  COL LEFT < IF COL 8 - 0 MAX TO LEFT THEN
  COL LEFT ECOLS + 1- < 0= IF COL ECOLS - 8 + TO LEFT THEN ;
: E-TITLE ( -- )
  $CLEAR FNAME C@ IF FNAME COUNT 30 MIN ELSE S" (new text)" THEN $+ CHANGED IF [CHAR] * $C+ THEN
  36 $PAD S" Ln " $+ CUR-LINE N>$ $+ S"  Col " $+ COL 1+ N>$ $+ $@ TITLE-BAR ;
: E-KEYS ( -- )  S" F1 keys  ^S save  ^O open  ^F find  ^K cut  Esc" KEY-BAR ;
: DRAW-ROW ( pos row -- pos' )   \ one line of text from pos; pos' is the next line, or -1
  {: p row | n c :}
  ROW-BUF ECOLS BLANK
  p LEFT + TO n
  BEGIN n TLEN < IF n T@ 10 <> ELSE FALSE THEN n p - LEFT - ECOLS < AND WHILE
    n T@ ROW-BUF n p - LEFT - + C!  n 1+ TO n REPEAT
  WHITE COLOR BLACK TEXT-BG !  0 row ROW-BUF ECOLS AT-TEXT
  #HL IF HL p - LEFT - TO c  HL SOL p = c 0 ECOLS WITHIN AND IF
      YELLOW TEXT-BG ! BLACK COLOR  c row ROW-BUF c + #HL ECOLS c - MIN AT-TEXT  BLACK TEXT-BG ! THEN THEN
  p LINE-AFTER ;
: DRAW-CURSOR ( -- )
  COL LEFT -  CUR-LINE TOP-LINE - 1+
  CUR TLEN < IF CUR T@ DUP 10 = IF DROP BL THEN ELSE BL THEN ROW-BUF C!
  WHITE TEXT-BG ! BLACK COLOR  ROW-BUF 1 AT-TEXT  BLACK TEXT-BG ! ;
: EDRAW ( -- )
  SCROLL  E-TITLE
  TOP EROWS 0 DO DUP 0< IF DROP 1 I + DUP CLEAR-ROWS -1 ELSE I 1+ DRAW-ROW THEN LOOP DROP
  DRAW-CURSOR ;

\ ---------------------------------------------------------------- moving

: GO-TOP ( -- )  0 GAP-TO  0 TO TOP  1 TO TOP-LINE  0 TO WANT ;
: GO-POS ( pos -- )   \ a jump to anywhere: its line a third of the way down
  DUP GAP-TO  SOL  EROWS 3 / 0 ?DO DUP LINE-BEFORE DUP 0< IF DROP LEAVE THEN NIP LOOP
  DUP TO TOP  LINES-TO 1+ TO TOP-LINE  COL TO WANT ;
: TO-COL ( line-start -- )   \ the wanted column on a line, or its end
  DUP EOL OVER - WANT MIN + GAP-TO ;
: E-UP ( -- )  CUR LINE-BEFORE DUP 0< IF DROP ELSE TO-COL THEN ;
: E-DOWN ( -- )  CUR LINE-AFTER DUP 0< IF DROP ELSE TO-COL THEN ;
: E-LEFT ( -- )  CUR IF CUR 1- GAP-TO THEN  COL TO WANT ;
: E-RIGHT ( -- )  CUR TLEN < IF CUR 1+ GAP-TO THEN  COL TO WANT ;
: E-PGUP ( -- )  EROWS 1- 0 DO E-UP LOOP ;
: E-PGDN ( -- )  EROWS 1- 0 DO E-DOWN LOOP ;

\ ---------------------------------------------------------------- typing

: FULL ( -- )  S" The text is full -- any key" NOTE-BAR GETKEY DROP ;
: TYPE-CHAR ( char -- )  INS 0= IF FULL THEN  TRUE TO CHANGED  COL TO WANT ;
: E-ENTER ( -- )   \ a new line, as far in as the one before
  CUR SOL  0 BEGIN 2DUP + CUR < IF 2DUP + T@ BL = ELSE FALSE THEN WHILE 1+ REPEAT NIP
  10 TYPE-CHAR  0 ?DO BL TYPE-CHAR LOOP ;
: E-BS ( -- )  CUR IF <DEL TRUE TO CHANGED THEN  COL TO WANT ;
: E-DEL ( -- )  CUR TLEN < IF DEL> TRUE TO CHANGED THEN ;
: E-TAB ( -- )  BL TYPE-CHAR  COL 1 AND IF BL TYPE-CHAR THEN ;

\ Cut and copy whole lines; lines cut or copied one after another are kept together
4096 CONSTANT /CLIP   CREATE CLIP /CLIP ALLOT   0 VALUE #CLIP   0 VALUE LAST-KEY   0 VALUE THIS-KEY
: CLIP+ ( from to -- )   \ text to the end of the clipboard
  SWAP ?DO #CLIP /CLIP < IF I T@ CLIP #CLIP + C!  #CLIP 1+ TO #CLIP THEN LOOP ;
: LINE-SPAN ( -- from to )  CUR SOL  CUR LINE-AFTER DUP 0< IF DROP TLEN THEN ;
: E-CUT ( -- )
  LAST-KEY 11 <> IF 0 TO #CLIP THEN
  LINE-SPAN 2DUP CLIP+  OVER GAP-TO  SWAP - 0 ?DO DEL> LOOP
  TLEN 0> #CLIP AND IF CLIP #CLIP + 1- C@ 10 <> IF 10 CLIP #CLIP + C!  #CLIP 1+ TO #CLIP THEN THEN
  TRUE TO CHANGED  0 TO WANT ;
: E-COPY ( -- )
  LAST-KEY 16 <> IF 0 TO #CLIP THEN
  LINE-SPAN CLIP+  #CLIP IF CLIP #CLIP + 1- C@ 10 <> IF 10 CLIP #CLIP + C!  #CLIP 1+ TO #CLIP THEN THEN
  E-DOWN ;
: E-PASTE ( -- )  CUR SOL GAP-TO  #CLIP 0 ?DO CLIP I + C@ INS 0= IF FULL LEAVE THEN LOOP  TRUE TO CHANGED ;

\ ---------------------------------------------------------------- finding

CREATE FIND$ 54 ALLOT   0 FIND$ C!
: MATCH? ( pos -- flag )   \ does the text found start here (in either case)?
  FIND$ C@ 0 ?DO DUP I + T@ >UPPER FIND$ 1+ I + C@ >UPPER <> IF DROP FALSE UNLOOP EXIT THEN LOOP DROP TRUE ;
: FIND-FROM ( pos -- pos' true | false )   \ from a place, round to the start again
  FIND$ C@ 0= IF DROP FALSE EXIT THEN
  TLEN FIND$ C@ - 1+ 0 MAX {: last :}
  last OVER ?DO I MATCH? IF DROP I TRUE UNLOOP EXIT THEN LOOP
  last MIN 0 ?DO I MATCH? IF I TRUE UNLOOP EXIT THEN LOOP FALSE ;
: SHOW-FOUND ( pos -- )  DUP TO HL  FIND$ C@ TO #HL  GO-POS ;
: FIND-AGAIN ( -- )
  CUR 1+ TLEN MIN FIND-FROM IF SHOW-FOUND ELSE 0 TO #HL S" Not found -- any key" NOTE-BAR GETKEY DROP THEN ;
: E-FIND ( -- )
  S" Find:" ASK-LINE IF DUP IF FIND$ 54 PLACE-MAX  CUR FIND-FROM IF SHOW-FOUND ELSE 0 TO #HL
    S" Not found -- any key" NOTE-BAR GETKEY DROP THEN EXIT THEN THEN 2DROP ;
CREATE WITH$ 54 ALLOT
: REPLACE-HERE ( -- )   \ the text found at the cursor, replaced
  FIND$ C@ 0 ?DO DEL> LOOP  WITH$ COUNT 0 ?DO DUP I + C@ INS DROP LOOP DROP  TRUE TO CHANGED ;
: E-REPLACE ( -- )   \ from the cursor on, asking at each
  S" Replace:" ASK-LINE 0= IF 2DROP EXIT THEN  DUP 0= IF 2DROP EXIT THEN  FIND$ 54 PLACE-MAX
  S" With:" ASK-LINE 0= IF 2DROP EXIT THEN  WITH$ 54 PLACE-MAX
  CUR FALSE {: from all :}
  BEGIN from FIND-FROM WHILE
    DUP from < IF DROP 0 TO #HL EXIT THEN              \ round past the end: done
    DUP SHOW-FOUND
    all IF TRUE ELSE
      EDRAW S" Replace it? Y yes, N no, A all, Esc stop" NOTE-BAR
      GETKEY >UPPER DUP K-ESC = IF 2DROP 0 TO #HL EXIT THEN
      DUP [CHAR] A = IF TRUE TO all THEN
      DUP [CHAR] Y = SWAP [CHAR] A = OR THEN
    IF DROP REPLACE-HERE CUR ELSE 1+ THEN TO from
  REPEAT 0 TO #HL ;
: E-GOTO ( -- )
  S" Go to line:" ASK-LINE 0= IF 2DROP EXIT THEN
  0 0 2SWAP >NUMBER 2DROP D>S 1 MAX
  0 SWAP 1 ?DO LINE-AFTER DUP 0< IF DROP TLEN SOL LEAVE THEN LOOP GO-POS ;

\ ---------------------------------------------------------------- files

: E-WRITE ( fileid -- )  >R  TB GS R@ WRITE-FILE DROP  TB GE + TSIZE GE - R> WRITE-FILE DROP ;
: E-SAVE-TO ( c-addr u -- flag )
  2DUP ['] E-WRITE SAVE-SAFELY IF 2DROP S" Could not save it -- any key" NOTE-BAR GETKEY DROP FALSE EXIT THEN
  2DUP FNAME 80 PLACE-MAX  RECENT+  FALSE TO CHANGED  TRUE ;
: E-SAVE-AS ( -- flag )
  S" Save as (a name on the SD card):" FNAME COUNT 79 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN  E-SAVE-TO ;
: E-SAVE ( -- flag )  FNAME C@ IF FNAME COUNT E-SAVE-TO ELSE E-SAVE-AS THEN ;
: KEEP? ( -- flag )   \ before the text goes: saved if wanted; false to stay with it
  CHANGED 0= IF TRUE EXIT THEN
  S" Save the changes? Y yes, N no, Esc stay" NOTE-BAR GETKEY >UPPER
  DUP [CHAR] Y = IF DROP E-SAVE EXIT THEN  [CHAR] N = ;
: E-NEW ( -- )  0 TO GS  TSIZE TO GE  0 FNAME C!  FALSE TO CHANGED  GO-TOP  0 TO LEFT  0 TO #HL ;
: E-LOAD ( c-addr u -- flag )   \ a file into the text: tabs as spaces, no CRs
  R/O OPEN-FILE IF DROP S" There is no such file -- any key" NOTE-BAR GETKEY DROP FALSE EXIT THEN {: f :}
  f FILE-SIZE 2DROP {: n :}
  n TSIZE 1024 - > IF f CLOSE-FILE DROP S" The file is too big for memory -- any key" NOTE-BAR
    GETKEY DROP FALSE EXIT THEN
  E-NEW
  TB TSIZE + n - n f READ-FILE 2DROP  f CLOSE-FILE DROP
  0 TSIZE n - {: col i :}
  BEGIN i TSIZE < WHILE
    TB i + C@  i 1+ TO i
    DUP 13 = IF DROP ELSE
    DUP 9 = IF DROP BEGIN BL TB GS + C! GS 1+ TO GS  col 1+ TO col  col 8 MOD 0= UNTIL ELSE
      DUP 10 = IF 0 TO col ELSE col 1+ TO col THEN  TB GS + C!  GS 1+ TO GS THEN THEN
    GS i > IF TSIZE TO i S" Too many tabs: the end was lost -- any key" NOTE-BAR GETKEY DROP THEN
  REPEAT
  0 GAP-TO  GO-TOP  TRUE ;
: E-OPEN ( -- )
  KEEP? 0= IF EXIT THEN
  S" Open a file" S" " PICK-FILE IF 2DUP E-LOAD IF FNAME 80 PLACE-MAX  FNAME COUNT RECENT+ ELSE 2DROP THEN
  ELSE 2DROP THEN ;
: E-HELP ( -- )
  S" The editor's keys" TEXT-PAGE
  S" Arrows, Home, End, PgUp, PgDn   move" PAGE-LINE
  S" Ctrl+T, Ctrl+B                  the top, the bottom" PAGE-LINE
  S" Ctrl+L or F7                    go to a line" PAGE-LINE
  S" Enter, Backspace, Del, Tab      type" PAGE-LINE
  S" Ctrl+K                          cut the line" PAGE-LINE
  S" Ctrl+P                          copy the line" PAGE-LINE
  S" Ctrl+U                          put the lines back" PAGE-LINE
  S"       (lines cut or copied one after another go together)" PAGE-LINE
  S" Ctrl+F or F4                    find" PAGE-LINE
  S" Ctrl+G or F5                    find again" PAGE-LINE
  S" Ctrl+R or F6                    replace" PAGE-LINE
  S" Ctrl+S or F2                    save" PAGE-LINE
  S" Ctrl+O or F3                    open a file" PAGE-LINE
  S" Ctrl+N                          a new text" PAGE-LINE
  S" Esc                             leave" PAGE-LINE
  WAIT-PAGE ;

\ ---------------------------------------------------------------- the editor

: EDIT-LOOP ( -- )
  BEGIN
    EDRAW E-KEYS
    GETKEY DUP TO THIS-KEY  0 TO #HL
    CASE
      K-UP OF E-UP ENDOF            K-DOWN OF E-DOWN ENDOF
      K-LEFT OF E-LEFT ENDOF        K-RIGHT OF E-RIGHT ENDOF
      K-HOME OF CUR SOL GAP-TO 0 TO WANT ENDOF
      K-END OF CUR EOL GAP-TO COL TO WANT ENDOF
      K-PRIOR OF E-PGUP ENDOF       K-NEXT OF E-PGDN ENDOF
      K-ENTER OF E-ENTER ENDOF      K-BS OF E-BS ENDOF       127 OF E-BS ENDOF
      K-DELETE OF E-DEL ENDOF       K-TAB OF E-TAB ENDOF
      19 OF E-SAVE DROP ENDOF       K-F2 OF E-SAVE DROP ENDOF
      15 OF E-OPEN ENDOF            K-F3 OF E-OPEN ENDOF
      14 OF KEEP? IF E-NEW THEN ENDOF
      6 OF E-FIND ENDOF             K-F4 OF E-FIND ENDOF
      7 OF FIND-AGAIN ENDOF         K-F5 OF FIND-AGAIN ENDOF
      18 OF E-REPLACE ENDOF         K-F6 OF E-REPLACE ENDOF
      12 OF E-GOTO ENDOF            K-F7 OF E-GOTO ENDOF
      11 OF E-CUT ENDOF             16 OF E-COPY ENDOF       21 OF E-PASTE ENDOF
      20 OF GO-TOP ENDOF            2 OF TLEN GO-POS ENDOF
      K-F1 OF E-HELP ENDOF
      K-ESC OF KEEP? IF EXIT THEN ENDOF
      DUP BL 127 WITHIN OVER 160 256 WITHIN OR IF DUP TYPE-CHAR THEN
    ENDCASE
    THIS-KEY TO LAST-KEY
  AGAIN ;
: EDIT-START ( -- flag )   \ memory for the text
  HEAP-UNUSED 16384 - 102400 MIN  DUP 4096 < IF DROP FALSE EXIT THEN
  DUP ALLOCATE IF 2DROP FALSE EXIT THEN TO TB TO TSIZE
  S" apps/office/recent-text.txt" LOAD-RECENT  0 TO #CLIP  E-NEW  TRUE ;
: EDIT-FILE ( c-addr u -- )   \ edit a file
  EDIT-START 0= IF 2DROP ." Not enough memory" CR EXIT THEN
  APP-SCREEN  2DUP E-LOAD IF 2DUP FNAME 80 PLACE-MAX RECENT+ ELSE 2DROP THEN
  EDIT-LOOP  END-APP-SCREEN  TB FREE DROP ;
: EDITOR ( -- )   \ choose a file to edit, or Esc for a new text
  EDIT-START 0= IF ." Not enough memory" CR EXIT THEN
  APP-SCREEN
  S" Open a file (Esc: a new text)" S" " PICK-FILE IF 2DUP E-LOAD IF FNAME 80 PLACE-MAX  FNAME COUNT RECENT+
    ELSE 2DROP THEN ELSE 2DROP THEN
  EDIT-LOOP  END-APP-SCREEN  TB FREE DROP ;
