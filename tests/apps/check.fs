\ check.fs -- checks of the apps libraries against reference values
\ From the repository root:   tests/apps/run.sh build/host32/calcforth
\ The reference values (reference.fs) and the sample data come from
\ make-reference.py: the Python sgp4 package (the same SGP4 as the library)
\ and PyEphem for the Sun, the Moon and the Earth's shadow.

REQUIRE apps/lib/track.fs
REQUIRE apps/lib/sdp4.fs
REQUIRE apps/lib/maidenhead.fs
INCLUDE tests/apps/reference.fs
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

\ ---------------------------------------------------------------- util

-10E0 WRAP360 350E0 1E-12 S" WRAP360" CHECK-NEAR
190E0 WRAP180 -170E0 1E-12 S" WRAP180" CHECK-NEAR
-0.5E0 1 F>$ S" -0.5" S" F>$" CHECK$
1234.5678E0 2 F>$ S" 1234.57" S" F>$ rounding" CHECK$
-72.7E0 0 F>$ S" -73" S" F>$ no places" CHECK$
5 2 N>$0 S" 05" S" N>$0" CHECK$
123 2 N>$0 S" 123" S" N>$0 wider" CHECK$
-42 N>$ S" -42" S" N>$" CHECK$
$CLEAR S" ab" $+ CHAR c $C+ 5 $PAD S" x" 3 $RIGHT $@ S" abc    x" S" string builder" CHECK$
2.5E0 FCEIL 3E0 1E-12 S" FCEIL" CHECK-NEAR

\ ---------------------------------------------------------------- astro

30 45 6 10 12 2026 UTC>JD  R-JD1 1E-9 S" UTC>JD" CHECK-NEAR
R-JD1 JD>UTC  2026 = SWAP 12 = AND SWAP 10 = AND SWAP 6 = AND SWAP 45 = AND SWAP 30 = AND
  S" JD>UTC" CHECK
R-JD1 DAY-OF-WEEK 4 = S" DAY-OF-WEEK (Thursday)" CHECK
R-JD1 GMST R-GMST1 1E-12 S" GMST" CHECK-NEAR
R-JD1 JD>$ S" 2026-12-10 06:45:30" S" JD>$" CHECK$
R-JD1 JD>HM$ S" 06:46" S" JD>HM$ rounds" CHECK$
R-JD1 JD>MD$ S" 12-10" S" JD>MD$" CHECK$
3725E0 SECONDS DURATION$ S" 1:02:05" S" DURATION$ hours" CHECK$
65E0 SECONDS DURATION$ S" 1:05" S" DURATION$ minutes" CHECK$
$CLEAR S" at " $+ R-JD1 JD>HMS$ $+ $@ S" at 06:45:30" S" text words inside $CLEAR..$@" CHECK$
90E0 COMPASS S" E" S" COMPASS E" CHECK$
202.5E0 COMPASS S" SSW" S" COMPASS SSW" CHECK$
355E0 COMPASS S" N" S" COMPASS N" CHECK$

41.729166666666664E0 -72.70833333333333E0 50E0 QTH!
R-JD1 SUN-AZEL  R-SUNEL 0.02E0 S" Sun elevation" CHECK-NEAR  R-SUNAZ 0.03E0 S" Sun azimuth" CHECK-NEAR
R-JD1 MOON-AZEL  R-MOONEL 0.3E0 S" Moon elevation" CHECK-NEAR  R-MOONAZ 0.5E0 S" Moon azimuth" CHECK-NEAR

\ ---------------------------------------------------------------- SGP4 and SDP4, elements given directly

FVARIABLE T-MIN
: CASE-ELEMENTS ( addr -- addr' )   \ set the EL- values from a reference case
  DUP F@ TO EL-EPOCH FLOAT+ DUP F@ TO EL-N FLOAT+ DUP F@ TO EL-E FLOAT+ DUP F@ TO EL-I FLOAT+
  DUP F@ TO EL-RAAN FLOAT+ DUP F@ TO EL-ARGP FLOAT+ DUP F@ TO EL-M FLOAT+ DUP F@ TO EL-BSTAR FLOAT+ ;
: VEC ( addr c-addr u -- addr' ) ( F: tol -- )   \ propagate to a reference time and compare
  2>R  DUP F@ SGP4  SGP4-ERROR 0= 2R@ CHECK
  FLOAT+ SAT-X DUP F@ 2 FPICK 2R@ CHECK-NEAR  FLOAT+ SAT-Y DUP F@ 2 FPICK 2R@ CHECK-NEAR
  FLOAT+ SAT-Z DUP F@ 2 FPICK 2R@ CHECK-NEAR  1E-3 F*
  FLOAT+ SAT-VX DUP F@ 2 FPICK 2R@ CHECK-NEAR  FLOAT+ SAT-VY DUP F@ 2 FPICK 2R@ CHECK-NEAR
  FLOAT+ SAT-VZ DUP F@ 2 FPICK 2R@ CHECK-NEAR  FDROP FLOAT+  2R> 2DROP ;
: CASES ( -- )
  #CASES 0 DO
    CASE-LIST I CELLS + @  CASE-ELEMENTS SGP4-INIT
    #TIMES 0 DO 1E-8 S" SGP4 on given elements" VEC LOOP DROP
  LOOP ;
CASES

\ ---------------------------------------------------------------- GP data

S" tests/apps/sample.json" GP-LOAD 6 = S" GP-LOAD of JSON, skipping null elements" CHECK
S" ISS" FIND-SAT DUP 0< 0= S" FIND-SAT by name" CHECK  USE-SAT
SAT-NORAD 25544 = S" SAT-NORAD" CHECK
EL-EPOCH R-ISS-EPOCH 1E-9 S" epoch from JSON" CHECK-NEAR
S" 25544" FIND-SAT  S" iss" FIND-SAT = S" FIND-SAT by number and in either case" CHECK
S" qo" FIND-SAT SAT-REC SAT>NAME COUNT S" QO-100" S" FIND-SAT by the start of a name" CHECK$
S" nosuch" FIND-SAT -1 = S" FIND-SAT of nothing" CHECK
S" ISS" FIND-SAT USE-SAT
ISS-POS0 1E-3 S" ISS from JSON, epoch" VEC  DROP
ISS-POS1 1E-3 S" ISS from JSON, +1 day" VEC  DROP
ISS-POS2 1E-3 S" ISS from JSON, -12 h" VEC  DROP
ISS-POS3 1E-3 S" ISS from JSON, +3 days" VEC  DROP
S" QO-100" FIND-SAT USE-SAT  SGP4-DEEP? S" QO-100 is deep space" CHECK
QO-POS0 1E-3 S" QO-100, epoch" VEC  DROP
QO-POS1 1E-3 S" QO-100, +2 days" VEC  DROP
S" AO-07" FIND-SAT USE-SAT  AO7-POS0 1E-3 S" AO-7, +10000 min" VEC  DROP

S" tests/apps/sample.tle" GP-LOAD 6 = S" GP-LOAD of TLEs" CHECK
S" ISS" FIND-SAT USE-SAT
EL-EPOCH R-ISS-EPOCH 1E-8 S" epoch from a TLE" CHECK-NEAR
ISS-POS1 1E-2 S" ISS from a TLE, +1 day" VEC  DROP
S" QO-100" FIND-SAT USE-SAT  QO-POS1 1E-2 S" QO-100 from a TLE" VEC  DROP

\ ---------------------------------------------------------------- tracking

S" tests/apps/sample.json" GP-LOAD DROP  S" ISS" FIND-SAT USE-SAT
R-ISS-EPOCH 1E0 F+ SAT-AT  SAT-GEO
SAT-AZ R-AZ 1E-4 S" azimuth" CHECK-NEAR
SAT-EL R-EL 1E-4 S" elevation" CHECK-NEAR
SAT-RANGE R-RANGE 1E-3 S" range" CHECK-NEAR
SAT-RATE R-RATE 1E-6 S" range rate" CHECK-NEAR
SAT-LAT R-LAT 1E-5 S" latitude below" CHECK-NEAR
SAT-LON R-LON 1E-5 S" longitude below" CHECK-NEAR
SAT-HEIGHT R-HEIGHT 1E-3 S" height" CHECK-NEAR
R-LIT SAT-AT SAT-SUNLIT? S" in sunlight" CHECK
R-DARK SAT-AT SAT-SUNLIT? 0= S" in the Earth's shadow" CHECK
5E0 TO SAT-RATE  145.8E6 DOPPLER R-DOPP 1E-6 S" DOPPLER going away" CHECK-NEAR
145.8E6 UPLINK 145.8E6 F> S" UPLINK going away is higher" CHECK
400E0 FOOTPRINT R-FOOT400 1E-6 S" FOOTPRINT" CHECK-NEAR

R-ISS-EPOCH NEXT-PASS S" NEXT-PASS found one" CHECK
PASS-AOS R-AOS 2E0 SECONDS S" AOS" CHECK-NEAR
PASS-LOS R-LOS 2E0 SECONDS S" LOS" CHECK-NEAR
PASS-TCA R-TCA 3E0 SECONDS S" time of the highest point" CHECK-NEAR
PASS-MAXEL R-MAXEL 0.01E0 S" highest elevation" CHECK-NEAR
PASS-AOS-AZ R-AOSAZ 0.05E0 S" azimuth at AOS" CHECK-NEAR
PASS-LOS-AZ R-LOSAZ 0.05E0 S" azimuth at LOS" CHECK-NEAR
S" QO-100" FIND-SAT USE-SAT  GEOSTATIONARY? S" GEOSTATIONARY?" CHECK
R-ISS-EPOCH NEXT-PASS 0= S" no passes for a geostationary satellite" CHECK

\ ---------------------------------------------------------------- Maidenhead

S" FN31pr" GRID>LATLON S" GRID>LATLON" CHECK
-72.708333333333333E0 1E-9 S" grid longitude" CHECK-NEAR  41.729166666666667E0 1E-9 S" grid latitude" CHECK-NEAR
S" fn31PR" GRID>LATLON S" grid in either case" CHECK  FDROP FDROP
S" FN3" GRID>LATLON 0= S" odd length refused" CHECK
S" FN31py" GRID>LATLON 0= S" bad subsquare refused" CHECK
S" ZZ00" GRID>LATLON 0= S" bad field refused" CHECK
-33.86E0 151.21E0 6 LATLON>GRID R-GRID1 S" LATLON>GRID" CHECK$
41.729166666666664E0 -72.70833333333333E0 8 LATLON>GRID R-GRID2 S" LATLON>GRID, 8 characters" CHECK$
S" FN31pr" S" JO01ab" GRID-DIST S" GRID-DIST" CHECK
R-GCBRG 1E-6 S" bearing" CHECK-NEAR  R-GCDIST 1E-6 S" distance" CHECK-NEAR
S" FN31pr" GRID>QTH S" GRID>QTH" CHECK  6 QTH>GRID S" FN31pr" S" QTH>GRID" CHECK$

\ ---------------------------------------------------------------- summary

CR .( apps library checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
