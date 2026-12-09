\ music.fs -- tunes and sound effects for the PicoCalc speakers
\ CalcForth example.   INCLUDE music.fs   then try:
\   ODE  TWINKLE  ELISE  SIREN  LASER  DOODLE
\ PLAY works in the background: the prompt comes straight back while
\ the tune plays.  QUIET stops it.  n VOLUME sets loudness (0-100).

DECIMAL

\ Music Macro Language: notes A-G (# or + sharp, - flat), a number after
\ a note is its length (4 = quarter), a dot adds half.  R = rest,
\ O = octave, < > = octave down/up, L = default length, T = tempo.
: ODE ( -- )      \ Beethoven, Symphony No. 9
  S" T140 O4 L4 EEFG GFED CCDE E.D8D2 EEFG GFED CCDE D.C8C2" PLAY ;
: TWINKLE ( -- )
  S" T120 O4 L4 CCGG AAG2 FFEE DDC2 GGFF EED2 GGFF EED2 CCGG AAG2 FFEE DDC2"
  PLAY ;
: ELISE ( -- )    \ Beethoven, Fur Elise, the opening
  S" T90 L16 O5 ED+ED+E O4B O5DC O4A8 R CEA B8 R EG+B O5C8 R O4E O5ED+ED+E O4B O5DC O4A8 R CEA B8 R E O5C O4B A4"
  PLAY ;

: WAIT-MUSIC ( -- )  BEGIN PLAYING? WHILE 20 MS REPEAT ;

\ Sound effects with SOUND ( freq -- ), which sounds until QUIET,
\ and TONE ( freq ms -- ), which waits.
: SIREN ( -- )
  3 0 DO
    1200 400 DO I SOUND 3 MS 20 +LOOP
    400 1200 DO I SOUND 3 MS -20 +LOOP
  LOOP QUIET ;
: LASER ( -- )
  5 0 DO  200 2000 DO I SOUND 1 MS -60 +LOOP  QUIET 40 MS  LOOP ;

\ Random notes from the pentatonic scale always sound pleasant.
CREATE PENTA  262 , 294 , 330 , 392 , 440 , 523 , 587 , 659 , 784 , 880 ,
: DOODLE ( -- )
  32 0 DO  10 RND CELLS PENTA + @  4 RND 1+ 90 *  TONE  LOOP ;

CR .( Tunes: ODE TWINKLE ELISE   Effects: SIREN LASER DOODLE) CR
