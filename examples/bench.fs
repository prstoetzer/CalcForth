\ bench.fs -- a few classic benchmarks
\ CalcForth example.   INCLUDE bench.fs   then  BENCH

DECIMAL

\ The Byte magazine sieve: primes below 16384, ten times.
8190 CONSTANT SIZE
CREATE FLAGS SIZE ALLOT
: SIEVE ( -- count )
  FLAGS SIZE 1 FILL  0
  SIZE 0 DO
    FLAGS I + C@ IF
      I 2* 3 +  DUP I +
      BEGIN DUP SIZE < WHILE  0 OVER FLAGS + C!  OVER +  REPEAT
      2DROP 1+
    THEN
  LOOP ;
: SIEVES ( -- )  10 0 DO SIEVE DROP LOOP ;

\ Doubly recursive Fibonacci: lots of calls and returns.
: FIB ( n -- fib )  DUP 2 < IF EXIT THEN  DUP 1- RECURSE  SWAP 2 - RECURSE + ;

\ Floating point: sum of 1/n^2, which approaches pi^2/6.
: BASEL ( n -- ) ( F: -- r )
  0E0  1+ 1 DO  1E0 I S>F FDUP F* F/ F+  LOOP ;

\ Graphics: 500 random coloured lines.
: LINES ( -- )
  500 0 DO
    RANDOM COLOR  320 RND 8 312 RND +  320 RND 8 312 RND +  LINE
  LOOP ;

: BENCH ( -- )
  CR ." Sieve x10  " ['] SIEVES TIME-IT
  CR ." Fib(24)    " 24 ['] FIB TIME-IT  DROP
  CR ." Basel 10k  " 10000 ['] BASEL TIME-IT  FDROP
  PAGE ." Lines x500 " ['] LINES TIME-IT CR ;

CR .( Type BENCH to run the benchmarks.) CR
