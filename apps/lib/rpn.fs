\ rpn.fs -- a calculator language for the float stack: numbers with SI
\ prefixes and short names, as typed into the calculator and the plotter.
\ CalcForth apps library.   REQUIRE apps/lib/rpn.fs
\
\   S" 4k7 2k2 par" RPN-LINE F.         \ 1498.55...  (4.7k and 2.2k in parallel)
\   S" x sin x /" RPN-COMPILE  1E0 TO X  EXECUTE F.    \ sin(x)/x as a word
\
\ The names (RPN-WORDS) work on the float stack; any other CalcForth word
\ can be used as well. Trigonometry is in degrees while DEGREES? is true.

REQUIRE apps/lib/eng.fs
DECIMAL

TRUE VALUE DEGREES?        \ angles in degrees, else radians
0E0 FVALUE X               \ the variable of a formula
0E0 FVALUE MEMORY          \ sto and rcl
0E0 FVALUE ANSWER          \ ans: the calculator's X when a line began
: >RAD ( F: angle -- rad )  DEGREES? IF DEG2RAD F* THEN ;
: RAD> ( F: rad -- angle )  DEGREES? IF RAD>DEG THEN ;

WORDLIST CONSTANT RPN-WORDS
GET-CURRENT RPN-WORDS SET-CURRENT
: + F+ ;   : - F- ;   : * F* ;   : / F/ ;   : ^ F** ;
: neg FNEGATE ;   : abs FABS ;   : inv 1E0 FSWAP F/ ;   : sq FSQUARE ;   : sqrt FSQRT ;
: cbrt FCBRT ;   : exp FEXP ;   : ln FLN ;   : log FLOG ;   : alog FALOG ;
: sin >RAD FSIN ;   : cos >RAD FCOS ;   : tan >RAD FTAN ;
: asin FASIN RAD> ;   : acos FACOS RAD> ;   : atan FATAN RAD> ;   : atan2 FATAN2 RAD> ;
: sinh FSINH ;   : cosh FCOSH ;   : tanh FTANH ;
: pi PI ;   : e 1E0 FEXP ;   : c C0 ;   : x X ;
: dup FDUP ;   : drop FDROP ;   : swap FSWAP ;   : over FOVER ;   : rot FROT ;
: clr FDEPTH 0 ?DO FDROP LOOP ;
: min FMIN ;   : max FMAX ;   : floor FLOOR ;   : ceil FCEIL ;   : round FROUND ;
: int FTRUNC ;   : frac FFRAC ;   : mod FMOD ;   : % F* 100E0 F/ ;   : hyp FHYPOT ;
: ! ( F: n -- n! )  FROUND F>S 1E0 1+ 1 ?DO I S>F F* LOOP ;
: deg TRUE TO DEGREES? ;   : rad FALSE TO DEGREES? ;
: >deg RAD>DEG ;   : >rad DEG2RAD F* ;
: sto FDUP TO MEMORY ;   : rcl MEMORY ;   : ans ANSWER ;
: par ( F: a b -- a*b/[a+b] )  FOVER FOVER F* FROT FROT F+ F/ ;
: ser F+ ;
: db >DB ;   : dbv >DBV ;   : undb DB> ;   : undbv DBV> ;   : dbm W>DBM ;   : w DBM>W ;
: res ( F: L C -- f )  F* FSQRT TWOPI F* 1/F ;          \ LC resonance
: xl ( F: f L -- ohms )  F* TWOPI F* ;
: xc ( F: f C -- ohms )  F* TWOPI F* 1/F ;
: wl ( F: f -- metres )  C0 FSWAP F/ ;                   \ wavelength
: r>p ( F: x y -- r angle )  FOVER FOVER FHYPOT FROT FROT FSWAP FATAN2 RAD> ;
: p>r ( F: r angle -- x y )  >RAD FSINCOS FROT FTUCK F* FROT FROT F* ;
SET-CURRENT

CREATE TOKEN-BUF 34 ALLOT
: RPN-FIND ( c-addr u -- xt true | false )   \ a calculator name, then any word
  2DUP RPN-WORDS SEARCH-WORDLIST IF NIP NIP TRUE EXIT THEN
  32 MIN TOKEN-BUF PLACE  TOKEN-BUF FIND ?DUP IF DROP TRUE ELSE DROP FALSE THEN ;
: RPN-TOKEN ( c-addr u -- )   \ a number goes on the float stack, a word runs
  2DUP SI>F IF 2DROP EXIT THEN
  2DUP RPN-FIND IF NIP NIP EXECUTE EXIT THEN  2DROP -13 THROW ;
: RPN-LINE ( c-addr u -- )   \ each word of a line in turn
  BEGIN NEXT-TOKEN DUP WHILE RPN-TOKEN REPEAT 2DROP 2DROP ;

\ Formulas made into words: numbers are kept in a table, the rest is
\ compiled with the calculator's names first
32 CONSTANT #LITS
CREATE LITS #LITS FLOATS ALLOT   VARIABLE LITS-USED   0 LITS-USED !
: LIT@ ( i -- ) ( F: -- r )  FLOATS LITS + F@ ;
CREATE FORMULA 200 ALLOT   VARIABLE #FORMULA
: F+$ ( c-addr u -- )  DUP #FORMULA @ + 196 > IF 2DROP EXIT THEN
  FORMULA #FORMULA @ + SWAP DUP #FORMULA +! MOVE  BL FORMULA #FORMULA @ + C!  1 #FORMULA +! ;
\ The formula's xt ( F: -- r ), which reads X; it throws if a word is unknown
: RPN-COMPILE ( c-addr u -- xt )
  0 #FORMULA !  S" :NONAME" F+$
  BEGIN NEXT-TOKEN DUP WHILE
    2DUP SI>F IF
      2DROP LITS-USED @ #LITS < 0= IF -24 THROW THEN
      LITS-USED @ FLOATS LITS + F!  LITS-USED @ N>$ F+$ S" LIT@" F+$  1 LITS-USED +!
    ELSE F+$ THEN
  REPEAT 2DROP 2DROP  S" ;" F+$
  GET-ORDER RPN-WORDS SWAP 1+ SET-ORDER
  FORMULA #FORMULA @ ['] EVALUATE CATCH  PREVIOUS
  DUP IF ['] [ EXECUTE THEN  THROW ;     \ after an error, stop compiling
: RPN-FORGET-LITS ( -- )  0 LITS-USED ! ;   \ before compiling a new set of formulas
