\ codebreak.fs -- Code breaker: the PicoCalc hides a code of four colours
\ (from six, and a colour can come more than once). Guess it in ten tries:
\ after each guess, a white peg is a right colour in the right place, a
\ gray peg a right colour in the wrong place.
\ Keys 1 to 6 choose colours, Bksp takes one back, Enter tries the guess,
\ Esc stops.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/codebreak.fs  then  CODEBREAK

REQUIRE apps/lib/game.fs
DECIMAL

4 CONSTANT PEGS   6 CONSTANT HUES   10 CONSTANT TRIES
CREATE SECRET PEGS ALLOT   CREATE GUESS PEGS ALLOT
0 VALUE #GUESS  0 VALUE ROW  0 VALUE EXACT  0 VALUE NEAR

: HUE ( n -- color )   \ n is 1 to 6
  CASE 1 OF RED ENDOF 2 OF GREEN ENDOF 3 OF BLUE ENDOF 4 OF YELLOW ENDOF
       5 OF CYAN ENDOF >R MAGENTA R> ENDCASE ;
: ROW-Y ( row -- y )  26 * 34 + ;
: PEG ( n slot row -- )   \ a big peg, or an empty hole for n = 0
  ROW-Y 10 + SWAP 30 * 40 + SWAP ROT {: x y n :}
  BLACK COLOR x y 10 FILL-CIRCLE
  n IF n HUE COLOR x y 10 FILL-CIRCLE ELSE DARK-GRAY COLOR x y 3 FILL-CIRCLE THEN ;
: MARKS ( row -- )   \ the white and gray pegs for a guess
  ROW-Y 4 + {: y :}
  PEGS 0 DO
    I EXACT < IF WHITE ELSE I EXACT NEAR + < IF GRAY ELSE DARK-GRAY THEN THEN COLOR
    I 2 MOD 12 * 180 + I 2/ 12 * y + 4 FILL-CIRCLE
  LOOP ;
: BOARD ( -- )
  BLACK FILL-SCREEN  S" Code breaker" TITLE-BAR
  TRIES 0 DO PEGS 0 DO 0 I J PEG LOOP LOOP
  LIGHT-GRAY COLOR 220 40 S" Colours:" GTEXT
  HUES 0 DO I 1+ HUE COLOR 230 I 20 * 64 + 7 FILL-CIRCLE
    WHITE COLOR 246 I 20 * 58 + I 1+ 0 <# # #> GTEXT LOOP
  LIGHT-GRAY COLOR 214 200 S" White: right" GTEXT 214 212 S"  place" GTEXT
  214 228 S" Gray: right" GTEXT 214 240 S"  colour" GTEXT
  $CLEAR S" Best: " $+ S" codebreak" HIGH@ ?DUP IF N>$ $+ S"  tries" $+ ELSE [CHAR] - $C+ THEN
  214 270 $@ GTEXT
  S" 1-6 colours, Bksp back, Enter tries, Esc stops" KEY-BAR ;
: SCORE-GUESS ( -- )   \ EXACT and NEAR for the guess
  0 TO EXACT 0 TO NEAR
  PEGS 0 DO GUESS I + C@ SECRET I + C@ = IF EXACT 1+ TO EXACT THEN LOOP
  HUES 1+ 1 DO                                   \ each colour: as often as in both
    0 0 PEGS 0 DO GUESS I + C@ J = - SWAP SECRET I + C@ J = - SWAP LOOP MIN NEAR + TO NEAR
  LOOP
  NEAR EXACT - TO NEAR ;
: SHOW-SECRET ( -- )
  LIGHT-GRAY COLOR 214 166 S" The code:" GTEXT
  PEGS 0 DO SECRET I + C@ HUE COLOR I 22 * 222 + 186 8 FILL-CIRCLE LOOP ;

\ One game: the number of tries it took, 0 if not found, -1 if stopped
: ONE-GAME ( -- n )
  PEGS 0 DO HUES RND 1+ SECRET I + C! LOOP
  BOARD  0 TO ROW  0 TO #GUESS
  BEGIN
    YELLOW COLOR 4 ROW ROW-Y 4 + S" >" GTEXT
    GETKEY CASE
      K-ESC OF -1 EXIT ENDOF
      K-BS OF #GUESS IF #GUESS 1- TO #GUESS  0 #GUESS ROW PEG THEN ENDOF
      127 OF #GUESS IF #GUESS 1- TO #GUESS  0 #GUESS ROW PEG THEN ENDOF
      K-ENTER OF #GUESS PEGS = IF
          SCORE-GUESS ROW MARKS  BLACK COLOR 4 ROW ROW-Y 4 + 8 12 FILL-RECT
          EXACT PEGS = IF SHOW-SECRET ROW 1+ EXIT THEN
          ROW 1+ TO ROW  0 TO #GUESS
          ROW TRIES = IF SHOW-SECRET 0 EXIT THEN
        THEN ENDOF
      DUP [CHAR] 1 - HUES U< #GUESS PEGS < AND IF
        DUP [CHAR] 0 - DUP GUESS #GUESS + C!  #GUESS ROW PEG  #GUESS 1+ TO #GUESS THEN
    ENDCASE
  AGAIN ;
: AFTER ( n -- flag )   \ true to play again
  1500 MS PANEL
  DUP IF
    YELLOW COLOR 10 S" Broken!" CENTRE
    $CLEAR S" in " $+ DUP N>$ $+ S"  tries" $+ WHITE COLOR 12 $@ CENTRE
    S" codebreak" LOW! IF YELLOW COLOR 14 S" A new best!" CENTRE THEN
  ELSE DROP RED COLOR 11 S" Not this time" CENTRE THEN
  LIGHT-GRAY COLOR 16 S" Enter: again   Esc: back" CENTRE  BLACK TEXT-BG !
  WAIT-ENTER-ESC ;
: CODEBREAK ( -- )
  APP-SCREEN  BEGIN ONE-GAME DUP 0< IF DROP FALSE ELSE AFTER THEN 0= UNTIL  END-APP-SCREEN ;
