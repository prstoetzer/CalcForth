\ blackjack.fs -- Blackjack: get closer to 21 than the dealer without going
\ over. Picture cards count 10, an ace 1 or 11. The dealer draws to 16 and
\ stands on 17; a blackjack (an ace and a ten-card) pays 3 to 2. You start
\ with 100 chips; the game ends when they are gone, or when you leave.
\ Left and Right set the bet; Enter deals; H hits, S stands, D doubles
\ (on two cards); Esc leaves with your chips as the score.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/blackjack.fs  then  BLACKJACK

REQUIRE apps/lib/game.fs
DECIMAL

4 52 * CONSTANT #SHOE
CREATE SHOE #SHOE ALLOT   0 VALUE #DEALT
CREATE YOURS 12 ALLOT   0 VALUE #YOURS
CREATE DEALERS 12 ALLOT   0 VALUE #DEALERS
0 VALUE CHIPS  0 VALUE BET  0 VALUE HIDDEN

: SHUFFLE ( -- )   \ four packs, shuffled
  #SHOE 0 DO I 52 MOD SHOE I + C! LOOP
  #SHOE 1 DO I 1+ RND SHOE + DUP C@ SHOE I + C@ ROT C! SHOE I + C! LOOP
  0 TO #DEALT ;
: NEXT-CARD ( -- card )  #DEALT #SHOE 52 - > IF SHUFFLE THEN  SHOE #DEALT + C@  #DEALT 1+ TO #DEALT ;
: RANK ( card -- 0-12 )  13 MOD ;     \ ace, 2 ... 10, jack, queen, king
: SUIT ( card -- 0-3 )  13 / ;
: POINTS ( card -- n )  RANK DUP 0= IF DROP 11 EXIT THEN  1+ 10 MIN ;
: TOTAL ( addr n -- total )   \ the best total, aces as 1 where 11 would go over
  {: a n | t aces :}
  n 0 ?DO a I + C@ DUP POINTS t + TO t RANK 0= IF aces 1+ TO aces THEN LOOP
  BEGIN t 21 > aces 0> AND WHILE t 10 - TO t aces 1- TO aces REPEAT t ;
: BLACKJACK? ( addr n -- flag )  DUP 2 = IF TOTAL 21 = ELSE 2DROP FALSE THEN ;

\ ---------------------------------------------------------------- drawing

: RANK$ ( card -- c-addr u )  RANK 2* S" A 2 3 4 5 6 7 8 9 10J Q K " DROP + 2 -TRAILING ;
CREATE PIP 1 ALLOT
: SUIT-CHAR ( card -- char )  SUIT CASE 0 OF 156 ENDOF 1 OF 153 ENDOF 2 OF 154 ENDOF >R 155 R> ENDCASE ;
: CARD-AT ( card x y -- )   \ a card face up
  {: c x y :}
  WHITE COLOR x y 40 56 FILL-RECT  GRAY COLOR x y 40 56 RECT
  c SUIT 1 2 WITHIN c SUIT 2 = OR IF RED ELSE BLACK THEN COLOR
  x 3 + y 3 + c RANK$ GTEXT
  c SUIT-CHAR PIP C!  x 3 + y 15 + PIP 1 GTEXT
  x 17 + y 24 + PIP 1 GTEXT  x 31 + y 41 + PIP 1 GTEXT ;
: BACK-AT ( x y -- )   \ a card face down
  2DUP NAVY COLOR 40 56 FILL-RECT  2DUP WHITE COLOR 40 56 RECT
  BLUE COLOR SWAP 4 + SWAP 4 + 32 48 FILL-RECT ;
: SHOW-HANDS ( -- )
  BLACK COLOR 0 30 320 230 FILL-RECT
  LIGHT-GRAY COLOR 4 32 S" Dealer" GTEXT  4 162 S" You" GTEXT
  #DEALERS 0 ?DO
    I 1 = HIDDEN AND IF I 44 * 4 + 46 BACK-AT ELSE DEALERS I + C@ I 44 * 4 + 46 CARD-AT THEN
  LOOP
  #YOURS 0 ?DO YOURS I + C@ I 44 * 4 + 176 CARD-AT LOOP
  WHITE COLOR
  HIDDEN 0= #DEALERS AND IF $CLEAR DEALERS #DEALERS TOTAL N>$ $+ 60 32 $@ GTEXT THEN
  #YOURS IF $CLEAR YOURS #YOURS TOTAL N>$ $+ 60 162 $@ GTEXT THEN ;
: STATUS ( -- )
  BLACK COLOR 0 0 320 26 FILL-RECT
  WHITE COLOR $CLEAR S" Chips " $+ CHIPS N>$ $+ S"    Bet " $+ BET N>$ $+ 4 4 $@ GTEXT
  LIGHT-GRAY COLOR $CLEAR S" Best " $+ S" blackjack" HIGH@ N>$ $+ 220 4 $@ GTEXT ;
: SAY ( c-addr u -- )  BLACK COLOR 0 262 320 30 FILL-RECT  YELLOW COLOR 22 -ROT CENTRE ;
: KEYS ( c-addr u -- )  KEY-BAR ;

\ ---------------------------------------------------------------- a hand

: HIT ( -- )   YOURS #YOURS + NEXT-CARD SWAP C!  #YOURS 1+ TO #YOURS ;
: DEAL-DEALER ( -- )  DEALERS #DEALERS + NEXT-CARD SWAP C!  #DEALERS 1+ TO #DEALERS ;
: YOUR-TOTAL ( -- n )  YOURS #YOURS TOTAL ;
: DEALER-TOTAL ( -- n )  DEALERS #DEALERS TOTAL ;
: SETTLE ( won -- )   \ chips: won is 2 for a blackjack, 1 a win, 0 a push, -1 a loss
  CASE 2 OF BET 3 * 2/ ENDOF 1 OF BET ENDOF 0 OF 0 ENDOF >R BET NEGATE R> ENDCASE
  CHIPS + TO CHIPS  STATUS ;
: DEALER-PLAYS ( -- )
  FALSE TO HIDDEN SHOW-HANDS 600 MS
  BEGIN DEALER-TOTAL 17 < WHILE DEAL-DEALER SHOW-HANDS 600 MS REPEAT ;
: RESULT ( -- )   \ compare the hands, pay, and say how it went
  YOUR-TOTAL 21 > IF -1 SETTLE S" Bust: you lose" SAY EXIT THEN
  DEALER-TOTAL 21 > IF 1 SETTLE S" The dealer busts: you win" SAY EXIT THEN
  YOUR-TOTAL DEALER-TOTAL 2DUP > IF 2DROP 1 SETTLE S" You win" SAY EXIT THEN
  < IF -1 SETTLE S" The dealer wins" SAY ELSE 0 SETTLE S" A push: your bet back" SAY THEN ;
: YOUR-TURN ( -- flag )   \ false if you leave
  BEGIN
    YOUR-TOTAL 21 < 0= IF TRUE EXIT THEN
    #YOURS 2 = BET 2* CHIPS <= AND IF S" H: hit   S: stand   D: double   Esc: leave"
    ELSE S" H: hit   S: stand   Esc: leave" THEN KEYS
    GETKEY >UPPER CASE
      K-ESC OF FALSE EXIT ENDOF
      [CHAR] H OF HIT SHOW-HANDS ENDOF
      [CHAR] S OF TRUE EXIT ENDOF
      [CHAR] D OF #YOURS 2 = BET 2* CHIPS <= AND IF
          BET 2* TO BET STATUS HIT SHOW-HANDS TRUE EXIT THEN ENDOF
    ENDCASE
  AGAIN ;
: ONE-HAND ( -- flag )   \ false if you leave
  0 TO #YOURS 0 TO #DEALERS TRUE TO HIDDEN
  HIT DEAL-DEALER HIT DEAL-DEALER  SHOW-HANDS S" " SAY
  YOURS #YOURS BLACKJACK? DEALERS #DEALERS BLACKJACK? OR IF
    FALSE TO HIDDEN SHOW-HANDS
    YOURS #YOURS BLACKJACK? DEALERS #DEALERS BLACKJACK? 2DUP AND IF 2DROP 0 SETTLE S" Two blackjacks: a push" SAY
    ELSE IF DROP -1 SETTLE S" The dealer has blackjack" SAY ELSE DROP 2 SETTLE S" Blackjack! 3 to 2" SAY THEN THEN
    TRUE EXIT
  THEN
  YOUR-TURN 0= IF FALSE EXIT THEN
  YOUR-TOTAL 21 > 0= IF DEALER-PLAYS THEN  FALSE TO HIDDEN SHOW-HANDS  RESULT TRUE ;
: BETTING ( -- flag )   \ choose the bet; false to leave
  BET CHIPS MIN 5 MAX TO BET  STATUS
  BEGIN
    S" Left/Right: bet   Enter: deal   Esc: leave" KEYS
    GETKEY CASE
      K-ESC OF FALSE EXIT ENDOF
      K-ENTER OF TRUE EXIT ENDOF
      K-LEFT OF BET 5 - 5 MAX TO BET STATUS ENDOF
      K-RIGHT OF BET 5 + CHIPS MIN 100 MIN TO BET STATUS ENDOF
    ENDCASE
  AGAIN ;
: ONE-GAME ( -- flag )   \ true to play again
  100 TO CHIPS 10 TO BET  SHUFFLE  BLACK FILL-SCREEN STATUS  0 TO #YOURS 0 TO #DEALERS
  S" Place your bet" SAY
  BEGIN CHIPS 5 < 0= WHILE
    BETTING 0= IF CHIPS S" blackjack" GAME-OVER EXIT THEN
    ONE-HAND 0= IF CHIPS S" blackjack" GAME-OVER EXIT THEN
  REPEAT
  S" Out of chips" SAY 1500 MS  0 S" blackjack" GAME-OVER ;
: BLACKJACK ( -- )  APP-SCREEN  BEGIN ONE-GAME 0= UNTIL  END-APP-SCREEN ;
