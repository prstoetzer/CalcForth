\ complex.fs -- complex numbers: impedances, reflection coefficients, phasors
\ CalcForth apps library.   REQUIRE apps/lib/complex.fs
\
\ A complex number is two floats on the float stack, the real part under
\ the imaginary part: ( F: re im ). 50 + j25 ohms is  50E0 25E0 .
\
\   50E0 25E0  50E0 0E0  Z-  50E0 25E0 50E0 0E0 Z+  Z/  ZABS F.   \ |rho| 0.2425...
\   100E0 0E0 0E0 -50E0 Z||  Z.                                    \ 20 -j40

REQUIRE apps/lib/util.fs
DECIMAL

WORDLIST CONSTANT COMPLEX-WORDS
GET-ORDER COMPLEX-WORDS SWAP 1+ SET-ORDER
GET-CURRENT COMPLEX-WORDS SET-CURRENT
FVALUES ZA ZB ZC ZD ZT ZP ZQ
SET-CURRENT

: ZDUP ( F: z -- z z )  FOVER FOVER ;
: ZDROP ( F: z -- )  FDROP FDROP ;
: ZSWAP ( F: z1 z2 -- z2 z1 )  TO ZD TO ZC TO ZB TO ZA  ZC ZD ZA ZB ;
: ZOVER ( F: z1 z2 -- z1 z2 z1 )  3 FPICK 3 FPICK ;
: Z+ ( F: a b c d -- a+c b+d )  FROT F+ FROT FROT F+ FSWAP ;
: ZNEGATE ( F: z -- -z )  FNEGATE FSWAP FNEGATE FSWAP ;
: Z- ( F: z1 z2 -- z1-z2 )  ZNEGATE Z+ ;
: ZCONJ ( F: re im -- re -im )  FNEGATE ;
: Z* ( F: z1 z2 -- z1*z2 )
  TO ZD TO ZC TO ZB TO ZA  ZA ZC F* ZB ZD F* F-  ZA ZD F* ZB ZC F* F+ ;
: ZABS2 ( F: z -- |z|^2 )  FSQUARE FSWAP FSQUARE F+ ;
: ZABS ( F: z -- |z| )  FHYPOT ;
: Z/ ( F: z1 z2 -- z1/z2 )
  TO ZD TO ZC TO ZB TO ZA  ZC FSQUARE ZD FSQUARE F+ TO ZT
  ZA ZC F* ZB ZD F* F+ ZT F/  ZB ZC F* ZA ZD F* F- ZT F/ ;
: ZINV ( F: z -- 1/z )  1E0 0E0 ZSWAP Z/ ;
: Z*R ( F: z r -- z*r )  FTUCK F* FROT FROT F* FSWAP ;
: Z|| ( F: z1 z2 -- z )   \ in parallel: z1 z2 / (z1 + z2)
  ZOVER ZOVER Z* TO ZQ TO ZP  Z+  ZP ZQ ZSWAP Z/ ;
: ZARG ( F: z -- deg )  FSWAP FATAN2 RAD>DEG ;   \ the angle, -180 to 180
: >POLAR ( F: re im -- mag deg )  ZDUP ZABS FROT FROT ZARG ;
: POLAR> ( F: mag deg -- re im )  DEG2RAD F* FSINCOS FROT FTUCK F* FROT FROT F* ;
: Z. ( F: re im -- )   \ print as 20 -j40
  FSWAP F. FDUP F0< IF ." -j" FABS ELSE ." +j" THEN F. ;

PREVIOUS
