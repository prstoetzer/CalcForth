\ cw.fs -- Morse code: learn it by the Koch method, copy random callsigns,
\ and send what you type, at your speed and tone. The settings are kept in
\ apps/radio/cw.cfg.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/cw.fs  then  CW

REQUIRE apps/lib/form.fs
DECIMAL

\ ---------------------------------------------------------------- the code

\ For characters 32 to 95: a 1, then a bit for each element, 1 for a dah
CREATE MORSE 64 ALLOT   MORSE 64 ERASE
: CODES ( "c.- ..." -- )   \ to the end of the line: each word a character, then its code
  BEGIN PARSE-NAME DUP WHILE
    OVER C@ >UPPER BL - >R  1 /STRING  1 -ROT
    0 ?DO DUP I + C@ [CHAR] - = 1 AND ROT 2* + SWAP LOOP DROP
    R> MORSE + C!
  REPEAT 2DROP ;
CODES A.- B-... C-.-. D-.. E. F..-. G--. H.... I.. J.--- K-.- L.-.. M--
CODES N-. O--- P.--. Q--.- R.-. S... T- U..- V...- W.-- X-..- Y-.-- Z--..
CODES 0----- 1.---- 2..--- 3...-- 4....- 5..... 6-.... 7--... 8---.. 9----.
CODES ..-.-.- ,--..-- ?..--.. '.----. !-.-.-- /-..-. (-.--. )-.--.- &.-...
CODES :---... ;-.-.-. =-...- +.-.-. --....- _..--.- ".-..-. $...-..- @.--.-.

: CODE@ ( char -- bits )   \ 0 for a character with no code
  >UPPER BL - DUP 0 64 WITHIN IF MORSE + C@ ELSE DROP 0 THEN ;
: ELEMENTS ( bits -- n )  0 SWAP BEGIN DUP 1 > WHILE 2/ SWAP 1+ SWAP REPEAT DROP ;
: CODE$ ( char -- c-addr u )   \ the code as dots and dashes
  CODE@ <$ DUP ELEMENTS BEGIN DUP WHILE 1- 2DUP RSHIFT 1 AND IF [CHAR] - ELSE [CHAR] . THEN $C+ REPEAT
  2DROP $> ;

\ The Koch method's order (as LCWO teaches it)
: KOCH$ ( -- c-addr u )  S" KMURESNAPTLWI.JZ=FOY,VG5/Q92H38B?47C1D60X" ;

\ ---------------------------------------------------------------- settings

20 VALUE WPM        \ the speed of each character, words a minute
15 VALUE FWPM       \ the overall speed (Farnsworth): longer spaces when below WPM
600 VALUE PITCH     \ the tone, Hz
2 VALUE KOCH        \ how many of the Koch characters to practise
5 VALUE GROUP       \ characters in a group
10 VALUE GROUPS     \ groups in a run

: CW-FILE ( -- c-addr u )  S" apps/radio/cw.cfg" ;
: SAVE-CW ( -- )
  CW-FILE W/O CREATE-FILE IF DROP EXIT THEN >R
  $CLEAR WPM N>$ $+ BL $C+ FWPM N>$ $+ BL $C+ PITCH N>$ $+ BL $C+
  KOCH N>$ $+ BL $C+ GROUP N>$ $+ BL $C+ GROUPS N>$ $+
  $@ R@ WRITE-LINE DROP  R> CLOSE-FILE DROP ;
CREATE CFG-TEXT 82 ALLOT
: NEXT-N ( c-addr u -- c-addr' u' n true | c-addr' u' false )
  NEXT-TOKEN DUP 0= IF 2DROP FALSE EXIT THEN S>NUMBER? IF D>S TRUE ELSE 2DROP FALSE THEN ;
: CLAMP-CW ( -- )
  WPM 5 60 CLAMP TO WPM  FWPM 5 WPM CLAMP TO FWPM  PITCH 300 1500 CLAMP TO PITCH
  KOCH 2 KOCH$ NIP CLAMP TO KOCH  GROUP 1 10 CLAMP TO GROUP  GROUPS 1 50 CLAMP TO GROUPS ;
: LOAD-CW ( -- )
  CW-FILE R/O OPEN-FILE IF DROP EXIT THEN >R
  CFG-TEXT 80 R@ READ-LINE 0= AND IF
    CFG-TEXT SWAP
    NEXT-N IF TO WPM THEN  NEXT-N IF TO FWPM THEN  NEXT-N IF TO PITCH THEN
    NEXT-N IF TO KOCH THEN  NEXT-N IF TO GROUP THEN  NEXT-N IF TO GROUPS THEN  2DROP
  ELSE DROP THEN
  R> CLOSE-FILE DROP  CLAMP-CW ;

\ ---------------------------------------------------------------- timing and sound

: DIT ( -- ms )  1200 WPM / ;
: SPACING ( -- ms )   \ Farnsworth: the time for the spaces (ARRL, KE3Z)
  60000 WPM * 37200 FWPM * - FWPM WPM * / ;
: CHAR-GAP ( -- ms )  FWPM WPM < IF SPACING 3 * 19 / ELSE DIT 3 * THEN ;
: WORD-GAP ( -- ms )  FWPM WPM < IF SPACING 7 * 19 / ELSE DIT 7 * THEN ;

DEFER CW-KEY ( key -- )   \ a key pressed while sending
' DROP IS CW-KEY
VARIABLE STOP-CW
: WAIT ( ms -- )   \ wait, handing on any keys
  TICKS +
  BEGIN INKEY ?DUP IF CW-KEY THEN  STOP-CW @ IF DROP EXIT THEN  DUP TICKS - 0< UNTIL DROP ;
: SEND-CHAR ( char -- )   \ one character and the space after it
  DUP BL = IF DROP WORD-GAP CHAR-GAP - WAIT EXIT THEN
  CODE@ DUP 2 < IF DROP EXIT THEN
  DUP ELEMENTS
  BEGIN DUP WHILE
    1- 2DUP RSHIFT 1 AND IF DIT 3 * ELSE DIT THEN  PITCH SOUND WAIT  0 SOUND
    STOP-CW @ IF 2DROP EXIT THEN
    DUP IF DIT ELSE CHAR-GAP THEN WAIT
    STOP-CW @ IF 2DROP EXIT THEN
  REPEAT 2DROP ;
: SEND$ ( c-addr u -- )  0 ?DO STOP-CW @ IF LEAVE THEN DUP I + C@ SEND-CHAR LOOP DROP ;

\ ---------------------------------------------------------------- screens

: AT ( col row c-addr u color -- )  COLOR AT-TEXT ;
CREATE CH1 1 ALLOT
: AT-CHAR ( col row char color -- )  COLOR CH1 C! CH1 1 AT-TEXT ;
0 VALUE KROW
: CW-TITLE ( c-addr u -- )  BLACK FILL-SCREEN BLACK TEXT-BG ! TITLE-BAR ;
: SETTINGS$ ( -- c-addr u )
  $CLEAR WPM N>$ $+ S"  wpm" $+
  FWPM WPM < IF S"  (" $+ FWPM N>$ $+ S"  overall)" $+ THEN
  S" , tone " $+ PITCH N>$ $+ S"  Hz" $+ $@ ;
: KOCH-LINE ( row -- )   \ the Koch characters in use, the newest in yellow
  TO KROW  0 KROW S" Characters:" LIGHT-GRAY AT
  KOCH 0 ?DO
    I 20 /MOD KROW + SWAP 2* 12 + SWAP  KOCH$ DROP I + 1  I KOCH 1- = IF YELLOW ELSE WHITE THEN AT
  LOOP ;

\ Typing what is heard: the text so far, shown at a place on the screen
CREATE COPY 40 ALLOT   0 VALUE #COPY   0 VALUE COPY-COL   0 VALUE COPY-ROW   20 VALUE COPY-MAX
: SHOW-COPY ( -- )
  WHITE COLOR DARK-GRAY TEXT-BG !  COPY-COL COPY-ROW COPY #COPY COPY-MAX 1+ AT-FIELD
  BLACK TEXT-BG ! ;
0 VALUE COPY-DONE
: COPY-KEY ( key -- )
  CASE
    K-ESC OF TRUE STOP-CW ! ENDOF
    K-BS OF #COPY 1- 0 MAX TO #COPY SHOW-COPY ENDOF
    127 OF #COPY 1- 0 MAX TO #COPY SHOW-COPY ENDOF
    K-ENTER OF TRUE TO COPY-DONE ENDOF
    BL OF TRUE TO COPY-DONE ENDOF
    DUP BL 127 WITHIN #COPY COPY-MAX < AND IF
      DUP >UPPER COPY #COPY + C!  #COPY 1+ TO #COPY  SHOW-COPY THEN
  ENDCASE ;
: START-COPY ( col row max -- )
  TO COPY-MAX TO COPY-ROW TO COPY-COL  0 TO #COPY  FALSE TO COPY-DONE  SHOW-COPY ;
\ After sending, wait for the rest of the copy: n characters, or Enter
: FINISH-COPY ( n -- )
  BEGIN #COPY OVER < COPY-DONE 0= AND STOP-CW @ 0= AND WHILE
    INKEY ?DUP IF COPY-KEY ELSE 10 MS THEN
  REPEAT DROP ;
\ Mark a copy against what was sent: col row, wrong characters in red
: MARKED ( sent-addr u col row -- right )
  {: s u col row | right c k :}
  u #COPY MAX 0 ?DO
    I #COPY < IF COPY I + C@ ELSE [CHAR] _ THEN TO c
    I u < IF c s I + C@ = ELSE FALSE THEN
    IF right 1+ TO right GREEN ELSE RED THEN TO k
    col I + row c k AT-CHAR
  LOOP right ;

\ ---------------------------------------------------------------- Koch practice

CREATE SENT 40 ALLOT   0 VALUE #SENT
0 VALUE RIGHT   0 VALUE TOTAL
: KOCH-CHAR ( -- char )   \ the newest character comes up twice as often
  KOCH 1+ RND KOCH 1- MIN KOCH$ DROP + C@ ;
: NEW-GROUP ( -- )  GROUP 0 ?DO KOCH-CHAR SENT I + C! LOOP  GROUP TO #SENT ;
: SCORE ( -- )
  $CLEAR S" Right " $+ RIGHT N>$ $+ S"  of " $+ TOTAL N>$ $+
  TOTAL IF S" , " $+ RIGHT 100 * TOTAL / N>$ $+ [CHAR] % $C+ THEN
  0 23 $@ 53 WHITE COLOR AT-FIELD ;
: KOCH-SCREEN ( -- )
  <$ S" Koch practice, level " $+ KOCH N>$ $+ $> CW-TITLE
  0 1 SETTINGS$ LIGHT-GRAY AT  2 KOCH-LINE
  0 4 S"  #   sent        copied" LIGHT-GRAY AT
  S" Type what you hear; Enter ends a group; Esc stops" KEY-BAR ;
: GROUP-ROW ( g -- row )  15 MOD 5 + ;
: KOCH-GROUP ( g -- )   \ send group g and mark the copy
  DUP GROUP-ROW 5 = OVER 0> AND IF 5 19 CLEAR-ROWS THEN
  DUP GROUP-ROW >R
  $CLEAR 1+ N>$ 3 $RIGHT  0 R@ $@ LIGHT-GRAY AT
  NEW-GROUP
  0 21 S" Copy:" LIGHT-GRAY AT  6 21 GROUP START-COPY
  ['] COPY-KEY IS CW-KEY  SENT #SENT SEND$  ['] DROP IS CW-KEY
  GROUP FINISH-COPY
  STOP-CW @ IF R> DROP EXIT THEN
  4 R@ SENT #SENT WHITE AT
  SENT #SENT 16 R@ MARKED  DUP RIGHT + TO RIGHT  GROUP TOTAL + TO TOTAL
  $CLEAR N>$ $+ [CHAR] / $C+ GROUP N>$ $+  30 R> $@ LIGHT-GRAY AT
  SCORE ;
: KOCH-RUN ( -- )
  0 TO RIGHT 0 TO TOTAL  FALSE STOP-CW !  KOCH-SCREEN  SCORE  500 MS
  GROUPS 0 ?DO I KOCH-GROUP STOP-CW @ IF LEAVE THEN 300 MS LOOP
  QUIET  20 22 CLEAR-ROWS
  TOTAL 0= IF EXIT THEN
  RIGHT 100 * TOTAL / 90 < 0= KOCH KOCH$ NIP < AND IF
    $CLEAR S" 90% or better: + adds the next character, " $+ KOCH$ DROP KOCH + 1 $+
    0 21 $@ YELLOW AT
  THEN ;
: KOCH-PRACTICE ( -- )
  KOCH-RUN
  BEGIN
    S" Enter: again   + -: change the level   Esc: back" KEY-BAR
    GETKEY CASE
      K-ESC OF EXIT ENDOF
      K-ENTER OF KOCH-RUN ENDOF
      [CHAR] + OF KOCH 1+ KOCH$ NIP MIN TO KOCH SAVE-CW KOCH-RUN ENDOF
      [CHAR] - OF KOCH 1- 2 MAX TO KOCH SAVE-CW KOCH-RUN ENDOF
    ENDCASE
  AGAIN ;

\ ---------------------------------------------------------------- callsigns

: PREFIXES ( -- c-addr u )
  S" K W N AA AB AC KA KB KC KD KE KF KG KI KJ KK KN KO WA WB WD VE VA G M 2E F DL DK DJ I IK EA EB JA JH JR VK ZL PY LU ON PA OH SM OZ LA SP OK OM HA YO UA RA UR 9A S5 EI GM GW VU BV HL ZS CE XE CO 4X SV YU LZ HB OE LY ES YL" ;
: NTH-WORD ( c-addr u n -- c-addr' u' )   \ word n of a string
  0 ?DO NEXT-TOKEN 2DROP LOOP NEXT-TOKEN 2SWAP 2DROP ;
: WORDS-IN ( c-addr u -- n )  0 >R BEGIN NEXT-TOKEN NIP WHILE R> 1+ >R REPEAT 2DROP R> ;
: LETTER ( -- char )  26 RND [CHAR] A + ;
: NEW-CALL ( -- )
  PREFIXES 2DUP WORDS-IN RND NTH-WORD  DUP >R SENT SWAP MOVE  R> TO #SENT
  10 RND [CHAR] 0 + SENT #SENT + C!  #SENT 1+ TO #SENT
  SENT C@ DUP [CHAR] K = OVER [CHAR] W = OR SWAP [CHAR] N = OR IF 3 RND 1+ ELSE 2 RND 2 + THEN
  0 ?DO LETTER SENT #SENT + C!  #SENT 1+ TO #SENT LOOP ;
0 VALUE CALL#
: CALL-ROUND ( -- )
  CALL# GROUP-ROW 5 = CALL# 0> AND IF 5 19 CLEAR-ROWS THEN
  CALL# GROUP-ROW >R
  NEW-CALL
  0 21 S" Copy:" LIGHT-GRAY AT  6 21 12 START-COPY
  ['] COPY-KEY IS CW-KEY  SENT #SENT SEND$  ['] DROP IS CW-KEY
  BEGIN COPY-DONE 0= STOP-CW @ 0= AND WHILE INKEY ?DUP IF COPY-KEY ELSE 10 MS THEN REPEAT
  STOP-CW @ IF R> DROP EXIT THEN
  0 R@ SENT #SENT WHITE AT
  SENT #SENT 16 R@ MARKED  #SENT = #COPY #SENT = AND IF 1 RIGHT + TO RIGHT THEN  TOTAL 1+ TO TOTAL
  CALL# 1+ TO CALL#
  $CLEAR S" Callsigns right: " $+ RIGHT N>$ $+ S"  of " $+ TOTAL N>$ $+
  0 23 $@ 53 WHITE COLOR AT-FIELD  R> DROP ;
: CALLSIGNS ( -- )
  0 TO RIGHT 0 TO TOTAL 0 TO CALL#  FALSE STOP-CW !
  S" Callsigns" CW-TITLE  0 1 SETTINGS$ LIGHT-GRAY AT
  0 3 S" Copy each callsign, then Enter. Esc stops." LIGHT-GRAY AT
  0 4 S" sent            copied" LIGHT-GRAY AT
  S" Type what you hear; Enter checks it; Esc stops" KEY-BAR  500 MS
  BEGIN CALL-ROUND STOP-CW @ 0= WHILE 400 MS REPEAT  QUIET ;

\ ---------------------------------------------------------------- sending

\ What you type is sent in turn; letters waiting are gray, sent ones white
1024 CONSTANT /TEXT
CREATE TEXT /TEXT ALLOT   0 VALUE #TEXT   0 VALUE #DONE   0 VALUE SEND-OUT   0 VALUE SHOWN-ROW
3 CONSTANT TOP-ROW   18 CONSTANT TEXT-ROWS
: FIRST-ROW ( -- n )  #TEXT 53 / TEXT-ROWS 1- - 0 MAX ;   \ the first line shown
: TEXT-AT ( i -- col row )  53 /MOD FIRST-ROW - TOP-ROW + ;   \ where character i is drawn
: DRAW-TEXT ( -- )
  FIRST-ROW TO SHOWN-ROW  TOP-ROW DUP TEXT-ROWS + 1- CLEAR-ROWS
  #TEXT SHOWN-ROW 53 * ?DO I TEXT-AT TEXT I + 1  I #DONE < IF WHITE ELSE GRAY THEN AT LOOP ;
: SENT-ONE ( -- )   \ show the character just sent in white
  #DONE 1- DUP TEXT-AT ROT TEXT + 1 WHITE AT ;
: ADD-CHAR ( char -- )
  #TEXT /TEXT = IF                                \ full: forget the first half
    TEXT 512 + TEXT /TEXT 512 - MOVE  #TEXT 512 - TO #TEXT  #DONE 512 - 0 MAX TO #DONE
  THEN
  >UPPER TEXT #TEXT + C!  #TEXT 1+ TO #TEXT
  FIRST-ROW SHOWN-ROW <> IF DRAW-TEXT ELSE #TEXT 1- DUP TEXT-AT ROT TEXT + 1 GRAY AT THEN ;
: SEND-KEY ( key -- )
  CASE
    K-ESC OF #TEXT #DONE > IF #DONE TO #TEXT DRAW-TEXT ELSE TRUE TO SEND-OUT THEN
             TRUE STOP-CW ! ENDOF
    K-BS OF #TEXT #DONE > IF #TEXT 1- TO #TEXT DRAW-TEXT THEN ENDOF
    127 OF #TEXT #DONE > IF #TEXT 1- TO #TEXT DRAW-TEXT THEN ENDOF
    K-ENTER OF BL ADD-CHAR ENDOF
    DUP BL 127 WITHIN IF DUP DUP BL = SWAP CODE@ 1 > OR IF DUP ADD-CHAR THEN THEN
  ENDCASE ;
: SENDER ( -- )
  S" Send" CW-TITLE  0 1 SETTINGS$ LIGHT-GRAY AT
  S" Type to send; Bksp takes back a letter not sent; Esc" KEY-BAR
  0 TO #TEXT 0 TO #DONE  FALSE TO SEND-OUT  DRAW-TEXT
  ['] SEND-KEY IS CW-KEY
  BEGIN SEND-OUT 0= WHILE
    FALSE STOP-CW !
    #DONE #TEXT < IF
      TEXT #DONE + C@  #DONE 1+ TO #DONE  SENT-ONE  SEND-CHAR
    ELSE INKEY ?DUP IF SEND-KEY ELSE 10 MS THEN THEN
  REPEAT
  ['] DROP IS CW-KEY  QUIET ;

\ ---------------------------------------------------------------- the code as a table

: CODE-TABLE ( -- )
  S" The Morse code" CW-TITLE
  S" ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,?'!/()&:;=+-_"
  0 ?DO
    DUP I + C@  I 13 /MOD 13 * SWAP 2 +        ( addr char col row )
    2DUP 4 PICK YELLOW AT-CHAR  SWAP 2 + SWAP ROT CODE$ WHITE AT
  LOOP DROP
  0 18 S" Characters are 3 dits apart, words 7; a dah is 3" LIGHT-GRAY AT
  0 19 S" dits. At w words a minute, a dit is 1200/w ms." LIGHT-GRAY AT
  S" Any key: back" KEY-BAR  GETKEY DROP ;

\ ---------------------------------------------------------------- options

1 CONSTANT O-WPM  2 CONSTANT O-FWPM  3 CONSTANT O-PITCH
6 CONSTANT O-KOCH 7 CONSTANT O-GROUP 8 CONSTANT O-GROUPS
11 CONSTANT O-DIT 12 CONSTANT O-CGAP 13 CONSTANT O-WGAP
: KEEP ( row lo hi -- n )   \ a row's value as a whole number, kept in a range
  ROT >R  R@ VAL FROUND F>S -ROT CLAMP  DUP S>F R> ROW ROW>VAL F! ;
: OPT-WORK ( -- )
  O-WPM 5 60 KEEP TO WPM  O-FWPM 5 WPM KEEP TO FWPM  O-PITCH 300 1500 KEEP TO PITCH
  O-KOCH 2 KOCH$ NIP KEEP TO KOCH  O-GROUP 1 10 KEEP TO GROUP  O-GROUPS 1 50 KEEP TO GROUPS
  DIT S>F O-DIT RESULT  CHAR-GAP S>F O-CGAP RESULT  WORD-GAP S>F O-WGAP RESULT ;
: OPT-HELP ( -- )
  S" Morse options" TEXT-PAGE
  S" Speed: each character is sent at this many words" PAGE-LINE
  S" a minute (PARIS is the standard word)." PAGE-LINE
  S" Overall speed: below the character speed, the" PAGE-LINE
  S" spaces get longer (Farnsworth timing), so letters" PAGE-LINE
  S" are learnt by their sound at full speed." PAGE-LINE  S" " PAGE-LINE
  S" Koch level: how many characters to practise, in" PAGE-LINE
  S" the Koch order K M U R E S N A P T L W I . J Z ..." PAGE-LINE
  S" Start with 2 at 20 wpm or more; add a character" PAGE-LINE
  S" when you copy 90% right." PAGE-LINE
  WAIT-PAGE ;
: OPTIONS ( -- )
  S" Morse options" NEW-SHEET
  S" Speed and tone:" HEAD-ROW
  S" Character speed" S" wpm" 0 DEC IN-ROW
  S" Overall speed" S" wpm" 0 DEC IN-ROW
  S" Tone" S" Hz" 0 DEC IN-ROW
  GAP-ROW
  S" Practice:" HEAD-ROW
  S" Koch level" S" characters" 0 DEC IN-ROW
  S" Characters in a group" S" " 0 DEC IN-ROW
  S" Groups in a run" S" " 0 DEC IN-ROW
  GAP-ROW
  S" Timing:" HEAD-ROW
  S" Dit" S" ms" 0 DEC OUT-ROW
  S" Space between letters" S" ms" 0 DEC OUT-ROW
  S" Space between words" S" ms" 0 DEC OUT-ROW
  WPM S>F O-WPM PRESET  FWPM S>F O-FWPM PRESET  PITCH S>F O-PITCH PRESET
  KOCH S>F O-KOCH PRESET  GROUP S>F O-GROUP PRESET  GROUPS S>F O-GROUPS PRESET
  ['] OPT-HELP IS SHEET-HELP
  ['] OPT-WORK RUN-SHEET  SAVE-CW ;

\ ---------------------------------------------------------------- the menu

: MENU-LINE ( key-addr u text-addr u row -- )
  >R 2SWAP 2 R@ 2SWAP YELLOW AT  8 R> 2SWAP WHITE AT ;
: CW-MENU ( -- )
  S" Morse code" CW-TITLE
  0 2 SETTINGS$ LIGHT-GRAY AT  4 KOCH-LINE
  S" K" S" Koch practice: copy groups of those characters" 7 MENU-LINE
  S" C" S" Callsigns: copy random callsigns" 9 MENU-LINE
  S" S" S" Send: what you type is sent" 11 MENU-LINE
  S" T" S" The code: a table" 13 MENU-LINE
  S" O" S" Options: speed, tone, Koch level, groups" 15 MENU-LINE
  S" Esc" S" Leave" 17 MENU-LINE
  S" K C S T O, or Esc" KEY-BAR ;
: CW ( -- )
  LOAD-CW  APP-SCREEN
  BEGIN
    CW-MENU
    GETKEY >UPPER CASE
      K-ESC OF QUIET END-APP-SCREEN EXIT ENDOF
      [CHAR] K OF ['] KOCH-PRACTICE CATCH QUIET THROW ENDOF
      [CHAR] C OF ['] CALLSIGNS CATCH QUIET THROW ENDOF
      [CHAR] S OF ['] SENDER CATCH QUIET THROW ENDOF
      [CHAR] T OF CODE-TABLE ENDOF
      [CHAR] O OF OPTIONS ENDOF
    ENDCASE
  AGAIN ;
