\ infix.fs -- the formula reader of apps/lib/infix.fs: formulas as on paper
\ made into the calculator's RPN, bad ones refused, and worked out.
\ From the repository root:   build/host32/calcforth -q tests/apps/infix.fs
REQUIRE apps/lib/require.fs
REQUIRE apps/lib/rpn.fs
REQUIRE apps/lib/infix.fs
0 VALUE FAILS  0 VALUE PASSES
: SAME ( c-addr u c-addr2 u2 -- )   \ the formula gives this RPN
  2>R 2DUP INFIX>RPN IF 2DROP 2DROP 2R> 2DROP ." FAIL (bad) " ELSE
    2DUP 2R> COMPARE IF ." FAIL got " TYPE ."  for " TYPE CR FAILS 1+ TO FAILS EXIT THEN 2DROP 2DROP THEN
  PASSES 1+ TO PASSES ;
: BAD? ( c-addr u -- )  INFIX>RPN NIP NIP INFIX-BAD = IF PASSES 1+ TO PASSES ELSE ." FAIL not bad" CR FAILS 1+ TO FAILS THEN ;
: VAL ( c-addr u F: r -- )   \ the formula works out to r
  INFIX>RPN THROW RPN-LINE F- FABS 1E-9 F< IF PASSES 1+ TO PASSES ELSE ." FAIL value" CR FAILS 1+ TO FAILS THEN ;
S" 2*(3+4)^2" S" 2 3 4 + 2 ^ *" SAME
S" sin(x)/x" S" x sin x /" SAME
S" -x^2" S" x 2 ^ neg" SAME
S" 2^3^2" S" 2 3 2 ^ ^" SAME
S" 2^-1" S" 2 1 neg ^" SAME
S" 4k7 + 2k2" S" 4k7 2k2 +" SAME
S" atan2(y, x)" S" y x atan2" SAME
S" 5!" S" 5 !" SAME
S" 1.5e-3*2" S" 1.5e-3 2 *" SAME
S" 1E+3" S" 1E+3" SAME
S" 1/(x^2 + 1)" S" 1 x 2 ^ 1 + /" SAME
S" a-b-c" S" a b - c -" SAME
S" a/b*c" S" a b / c *" SAME
S" sin(cos(x))" S" x cos sin" SAME
S" hyp(3,4)+par(4k7,2k2)" S" 3 4 hyp 4k7 2k2 par +" SAME
S" pi" S" pi" SAME
S" +3" S" 3" SAME
S" --3" S" 3 neg neg" SAME
S" ans*2" S" ans 2 *" SAME
S" f()" S" f" SAME
S" (1+2" BAD?
S" 1+" BAD?
S" 1 2" BAD?
S" )" BAD?
S" (1,2)" BAD?
S" " BAD?
S" sin(1,)" BAD?
S" 2*(3+4)^2" 98E0 VAL
S" 2^3^2" 512E0 VAL
S" -2^2" -4E0 VAL
S" 4k7 + 2k2" 6900E0 VAL
S" 10-4-3" 3E0 VAL
S" 8/4/2" 1E0 VAL
S" 5!" 120E0 VAL
S" hyp(3, 4)" 5E0 VAL
TRUE TO DEGREES?
S" sin(30)+1" 1.5E0 VAL
.( infix checks: ) PASSES . .( passed, ) FAILS . .( failed) CR
