\ harness.fs -- counting checks, for check.fs and office.fs

DECIMAL
VARIABLE #PASSED   VARIABLE #FAILED
: CHECK ( flag c-addr u -- )   \ count a result; a failure is named
  ROT IF 2DROP 1 #PASSED +! ELSE ." FAIL: " TYPE CR 1 #FAILED +! THEN ;
: NEAR? ( F: a b tol -- ) ( -- flag )  FROT FROT F- FABS FSWAP F< ;
: CHECK-NEAR ( c-addr u -- ) ( F: got want tol -- )
  2 FPICK 2 FPICK 2 FPICK NEAR? IF 2DROP FDROP FDROP FDROP 1 #PASSED +! EXIT THEN
  ." FAIL: " TYPE ."  got " FROT F. ." want " FSWAP F. ." within " F. CR 1 #FAILED +! ;
: CHECK$ ( c-addr1 u1 c-addr2 u2 c-addr3 u3 -- )   \ string 1 should be string 2
  2>R 2OVER 2OVER COMPARE 0= IF 2DROP 2DROP 2R> 2DROP 1 #PASSED +! EXIT THEN
  ." FAIL: " 2R> TYPE ."  got '" 2SWAP TYPE ." ' want '" TYPE ." '" CR 1 #FAILED +! ;
: SECONDS ( F: s -- days )  86400E0 F/ ;
17 SET-PRECISION
