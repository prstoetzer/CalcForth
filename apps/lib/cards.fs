\ cards.fs -- playing cards for the patience games: piles of cards, moves
\ taken back, and cards drawn at any size.
\ CalcForth apps library.   REQUIRE apps/lib/cards.fs
\
\ A card is 0-51: its rank is n mod 13 (ace first), its suit n / 13
\ (spades, hearts, diamonds, clubs); 128 is added while it is face down.
\ A game makes room for its piles and for the moves it can take back, and
\ tells this file where they are:
\   CREATE MY-PILES 16 53 * ALLOT   MY-PILES 16 53 USE-PILES
\   CREATE MY-UNDO 30 68 * ALLOT    MY-UNDO 30 52 USE-UNDO   \ 30 moves of 52 cards

REQUIRE apps/lib/game.fs
DECIMAL

\ ---------------------------------------------------------------- piles

0 VALUE PILES   0 VALUE #PILES   0 VALUE /PILE
: USE-PILES ( addr n size -- )  TO /PILE TO #PILES TO PILES ;
: CLEAR-PILES ( -- )  PILES #PILES /PILE * ERASE ;
: PILE ( n -- addr )  /PILE * PILES + ;
: #CARDS ( n -- u )  PILE C@ ;
: CARD@ ( n i -- c )  SWAP PILE 1+ + C@ ;          \ card i of pile n, 0 at the bottom
: TOP@ ( n -- c )  DUP #CARDS 1- CARD@ ;
: PUSH ( c n -- )  PILE DUP C@ 1+ 2DUP SWAP C! + C! ;
: POP ( n -- c )  PILE DUP C@ 1- 2DUP SWAP C! + 1+ C@ ;
: SHIFT ( src dst i -- )   \ the cards from place i of pile src onto pile dst
  {: src dst at :}  src #CARDS at ?DO src I CARD@ dst PUSH LOOP  at src PILE C! ;
: RANK ( c -- 0-12 )  127 AND 13 MOD ;
: SUIT ( c -- 0-3 )  127 AND 13 / ;
: RED? ( c -- flag )  SUIT 1 3 WITHIN ;
: DOWN? ( c -- flag )  128 AND 0<> ;
: TURN-UP ( n -- )   \ the top card of pile n face up
  DUP #CARDS IF DUP POP 127 AND SWAP PUSH ELSE DROP THEN ;
: SHUFFLE ( n -- )   \ shuffle pile n
  DUP #CARDS 1 ?DO
    DUP PILE 1+ I + OVER PILE 1+ I 1+ RND + 2DUP C@ SWAP C@ ROT C! SWAP C!
  LOOP DROP ;

\ ---------------------------------------------------------------- taking moves back
\ Each snapshot is every pile's count and cards, packed

0 VALUE UNDO-BUF   0 VALUE #SNAPS-MAX   0 VALUE /SNAP   0 VALUE #SNAPS
: USE-UNDO ( addr n cards -- )  #PILES + TO /SNAP  TO #SNAPS-MAX  TO UNDO-BUF  0 TO #SNAPS ;
: SNAP ( i -- addr )  /SNAP * UNDO-BUF + ;
: SNAPSHOT ( -- )   \ keep the piles as they are, before a move
  {: | a :}
  #SNAPS #SNAPS-MAX = IF 1 SNAP 0 SNAP #SNAPS-MAX 1- /SNAP * MOVE  #SNAPS 1- TO #SNAPS THEN
  #SNAPS SNAP TO a
  #PILES 0 DO I PILE a I #CARDS 1+ MOVE  a I #CARDS 1+ + TO a LOOP
  #SNAPS 1+ TO #SNAPS ;
: UNDO ( -- flag )   \ the piles as they were before the last move; false if none
  {: | a :}
  #SNAPS 0= IF FALSE EXIT THEN
  #SNAPS 1- DUP TO #SNAPS SNAP TO a  CLEAR-PILES
  #PILES 0 DO a I PILE a C@ 1+ MOVE  a a C@ 1+ + TO a LOOP TRUE ;
: FORGET-MOVES ( -- )  0 TO #SNAPS ;

\ ---------------------------------------------------------------- drawing

36 VALUE CW   50 VALUE CH       \ the size of a card
CREATE PIP 1 ALLOT
: RANK$ ( c -- c-addr u )  RANK 2* S" A 2 3 4 5 6 7 8 9 10J Q K " DROP + 2 -TRAILING ;
: SUIT-CHAR ( c -- char )  SUIT CASE 0 OF 156 ENDOF 1 OF 153 ENDOF 2 OF 154 ENDOF >R 155 R> ENDCASE ;
: FACE ( c x y -- )   \ a card face up
  {: c x y :}
  WHITE COLOR x y CW CH FILL-RECT  GRAY COLOR x y CW CH RECT
  c RED? IF RED ELSE BLACK THEN COLOR
  x 2 + y 1+ c RANK$ GTEXT  c SUIT-CHAR PIP C!
  x 2 + c RANK 9 = IF 12 ELSE 6 THEN + y 1+ PIP 1 GTEXT
  CH 36 > IF x CW 2/ + 3 - y CH 2/ + PIP 1 GTEXT THEN ;
: BACK ( x y -- )   \ a card face down
  2DUP NAVY COLOR CW CH FILL-RECT  2DUP WHITE COLOR CW CH RECT
  BLUE COLOR SWAP 3 + SWAP 3 + CW 6 - CH 6 - FILL-RECT ;
: SPACE-AT ( x y -- )  DARK-GREEN COLOR CW CH RECT ;   \ an empty place
: CARD-AT ( c x y -- )  ROT DUP DOWN? IF DROP BACK ELSE -ROT FACE THEN ;
: FRAME-AT ( x y color -- )   \ round a card
  COLOR SWAP 1- SWAP 1- CW 2 + CH 2 + RECT ;
