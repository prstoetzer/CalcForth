\ require.fs -- REQUIRE and REQUIRED that a MARKER undoes.
\ CalcForth apps library.   REQUIRE apps/lib/require.fs   (before any other)
\
\ CalcForth's own REQUIRE remembers each file it has loaded, even after a
\ MARKER has forgotten the file's words, and then will not load it again.
\ These remember a file with a word in a word list of their own, which a
\ MARKER forgets along with the file's words; a file loaded and forgotten
\ is loaded again the next time it is required. So a menu can load a
\ program and the libraries it needs, forget them all when it ends, and
\ load them again later.
\
\ Load this before the other libraries: a file loaded before it, by the
\ built-in REQUIRE, is taken to be there still.

DECIMAL
[UNDEFINED] FILES-LOADED [IF]      \ once only

WORDLIST CONSTANT FILES-LOADED    \ a word for each file, named after it
' REQUIRED CONSTANT FIRST-REQUIRED   \ CalcForth's own

\ The files this REQUIRE has loaded since it was itself loaded, as counted
\ strings one after another: these a MARKER does not forget
1024 CONSTANT /LOADED-EVER
CREATE LOADED-EVER /LOADED-EVER ALLOT   0 VALUE #LOADED-EVER

CREATE FILE-KEY 64 ALLOT   \ a file's name in capitals, up to 63 characters
: KEY-OF ( c-addr u -- c-addr' u' )
  63 MIN  DUP FILE-KEY C!
  0 ?DO DUP I + C@  DUP [CHAR] a [CHAR] z 1+ WITHIN IF 32 - THEN  FILE-KEY 1+ I + C! LOOP DROP
  FILE-KEY COUNT ;
: LOADED? ( key u -- flag )   \ loaded, and not forgotten?
  FILES-LOADED SEARCH-WORDLIST DUP IF NIP THEN 0<> ;
CREATE MAKE-NOTE 72 ALLOT
: NOTE-LOADED ( key u -- )   \ a word named after the file
  S" CREATE " MAKE-NOTE PLACE  MAKE-NOTE COUNT + SWAP DUP >R MOVE  R> MAKE-NOTE C@ + MAKE-NOTE C!
  GET-CURRENT >R  FILES-LOADED SET-CURRENT
  MAKE-NOTE COUNT ['] EVALUATE CATCH  R> SET-CURRENT  THROW ;
: LOADED-EVER? ( key u -- flag )
  {: a u | p :}
  LOADED-EVER TO p
  BEGIN p LOADED-EVER #LOADED-EVER + < WHILE
    p COUNT a u COMPARE 0= IF TRUE EXIT THEN
    p C@ 1+ p + TO p
  REPEAT FALSE ;
: LOADED-EVER+ ( key u -- )
  {: a u :}
  #LOADED-EVER u + 1+ /LOADED-EVER > IF EXIT THEN
  u LOADED-EVER #LOADED-EVER + C!  a LOADED-EVER #LOADED-EVER + 1+ u MOVE
  #LOADED-EVER u + 1+ TO #LOADED-EVER ;

: REQUIRED ( c-addr u -- )   \ load a file unless it is there already
  2DUP KEY-OF  2DUP LOADED? IF 2DROP 2DROP EXIT THEN
  2DUP NOTE-LOADED
  2DUP LOADED-EVER? IF 2DROP INCLUDED EXIT THEN   \ loaded before and forgotten
  #LOADED-EVER >R  LOADED-EVER+  HERE >R
  FIRST-REQUIRED EXECUTE                      \ new, or loaded before this file
  HERE R> =  R> SWAP IF TO #LOADED-EVER ELSE DROP THEN ;
: REQUIRE ( "name" -- )  PARSE-NAME REQUIRED ;

\ Words to run before a MARKER forgets them: a library that keeps memory
\ from the heap in a value gives one that frees it, and the menus run the
\ hooks of what they are about to forget (FORGETTING, with the HERE from
\ just before the MARKER)
16 CONSTANT #HOOKS-MAX
CREATE HOOKS #HOOKS-MAX CELLS ALLOT   0 VALUE #HOOKS
: ON-FORGET ( xt -- )
  #HOOKS #HOOKS-MAX < IF HOOKS #HOOKS CELLS + !  #HOOKS 1+ TO #HOOKS ELSE DROP THEN ;
: FORGETTING ( addr -- )   \ run the hooks of the words from addr on, the newest first
  BEGIN #HOOKS WHILE
    HOOKS #HOOKS 1- CELLS + @  2DUP U> IF 2DROP EXIT THEN
    #HOOKS 1- TO #HOOKS  EXECUTE
  REPEAT DROP ;

\ This file is there
S" apps/lib/require.fs" KEY-OF NOTE-LOADED

[THEN]
