\ check.fs -- checks of the apps libraries against reference values
\ From the repository root:   tests/apps/run.sh build/host32/calcforth
\ The reference values (reference.fs) and the sample data come from
\ make-reference.py: the Python sgp4 package (the same SGP4 as the library)
\ and PyEphem for the Sun, the Moon and the Earth's shadow.

REQUIRE apps/lib/require.fs
REQUIRE apps/lib/track.fs
REQUIRE apps/lib/sdp4.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/text.fs
REQUIRE apps/lib/json.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/minimuf.fs
INCLUDE tests/apps/reference.fs
DECIMAL

INCLUDE tests/apps/harness.fs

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

\ ---------------------------------------------------------------- require.fs

MARKER -RQ-
REQUIRE apps/lib/segment.fs
[DEFINED] SEG-TEXT S" REQUIRE loads a file" CHECK
UNUSED REQUIRE apps/lib/segment.fs UNUSED = S" REQUIRE loads it once" CHECK
-RQ-
[UNDEFINED] SEG-TEXT S" a MARKER forgets it" CHECK
MARKER -RQ-
REQUIRE apps/lib/segment.fs
[DEFINED] SEG-TEXT S" REQUIRE loads it again after the MARKER" CHECK
-RQ-
VARIABLE HOOKED   0 HOOKED !
MARKER -RQ-
: HOOK ( -- )  1 HOOKED +! ;
' HOOK ON-FORGET
' -RQ- FORGETTING -RQ-
HOOKED @ 1 = S" ON-FORGET hook run by FORGETTING" CHECK

\ ---------------------------------------------------------------- time

2026 12 10 DAYS 20797 = S" DAYS" CHECK
20797 CIVIL 10 = SWAP 12 = AND SWAP 2026 = AND S" CIVIL" CHECK
20797 WEEKDAY 4 = S" WEEKDAY (Thursday)" CHECK
2028 2 MONTH-DAYS 29 = S" MONTH-DAYS in a leap year" CHECK
: NY S" EST5EDT,M3.2.0,M11.1.0" ;   : LON S" GMT0BST,M3.5.0/1,M10.5.0" ;
: SYD S" AEST-10AEDT,M10.1.0,M4.1.0/3" ;
: ZONE-OFFSET ( utc c-addr u -- secs )  2 PICK -ROT TZ-LOCAL SWAP - ;
1772953140 NY ZONE-OFFSET -18000 = S" New York before summer time" CHECK
1772953200 NY ZONE-OFFSET -14400 = S" New York in summer time" CHECK  TZ-ABBR S" EDT" S" TZ-ABBR" CHECK$
1793512740 NY ZONE-OFFSET -14400 = S" New York before winter time" CHECK
1793512800 NY ZONE-OFFSET -18000 = S" New York in winter time" CHECK  TZ-ABBR S" EST" S" TZ-ABBR" CHECK$
1774745940 LON ZONE-OFFSET 0 = S" London before summer time" CHECK
1774746000 LON ZONE-OFFSET 3600 = S" London in summer time" CHECK
1775318340 SYD ZONE-OFFSET 39600 = S" Sydney in summer time" CHECK
1775318400 SYD ZONE-OFFSET 36000 = S" Sydney after summer time" CHECK
1791043200 SYD ZONE-OFFSET 39600 = S" Sydney in summer time again" CHECK
1796904000 S" <+0545>-5:45" ZONE-OFFSET 20700 = S" Kathmandu" CHECK  TZ-ABBR S" +0545" S" a name in angle brackets" CHECK$
19800 UTC-OFFSET$ S" UTC+5:30" S" UTC-OFFSET$" CHECK$
-18000 UTC-OFFSET$ S" UTC-5" S" UTC-OFFSET$ west" CHECK$
S" Thu, 10 Dec 2026 09:05:00 -0500" WEB-DATE>SECS SWAP 1796911500 = AND S" an RFC 822 date" CHECK
S" 2026-12-10T15:05:00+01:00" WEB-DATE>SECS SWAP 1796911500 = AND S" an ISO 8601 date" CHECK
S" 2026-12-10T14:05:00Z" WEB-DATE>SECS SWAP 1796911500 = AND S" an ISO 8601 date in UTC" CHECK
$CLEAR UNIX-NOW AGO+ $@ S" now" S" AGO+ now" CHECK$
$CLEAR UNIX-NOW 7200 - AGO+ $@ S" 2h ago" S" AGO+ two hours" CHECK$

\ ---------------------------------------------------------------- text and JSON

CREATE OBUF 300 ALLOT
: H1 S" <p>Hello <b>world</b> &amp; you</p><script>x</script><ul><li>one</li></ul>" ;
OBUF 300 <OUT H1 HTML>OUT OUT> S" Hello world & you" PREFIX? S" HTML>OUT" CHECK
OUT> S" script" SEARCH NIP NIP 0= S" HTML>OUT leaves scripts out" CHECK
S" amp" ENTITY SWAP 38 = AND S" ENTITY by name" CHECK
S" #x41" ENTITY SWAP 65 = AND S" ENTITY by number" CHECK
S" eacute" ENTITY SWAP 233 = AND S" ENTITY of Latin-1" CHECK
233 UTF8 2 = SWAP DUP C@ 195 = SWAP 1+ C@ 169 = AND AND S" UTF8" CHECK
S\" \xC3\xA9z" UTF8@ 2 = SWAP 233 = AND S" UTF8@" CHECK
: QB S" the quick brown fox" ;
QB 10 NEXT-LINE S" the quick" S" NEXT-LINE" CHECK$
10 NEXT-LINE S" brown fox" S" NEXT-LINE again" CHECK$ NIP 0= S" NEXT-LINE to the end" CHECK
: J1 S\" {\"a\":{\"b\":[1,2.5,\"x\\u0041y\"]},\"n\":null,\"t\":true}" ;
J1 S" a.b.1" JSON-PATH S" JSON-PATH" CHECK  JSON>F S" JSON>F" CHECK  2.5E0 1E-12 S" a number" CHECK-NEAR
J1 S" a.b.2" JSON-PATH DROP OBUF 100 JSON$ S" xAy" S" JSON$ with an escape" CHECK$
J1 S" n" JSON-PATH DROP JSON-NULL? S" JSON-NULL?" CHECK
J1 S" t" JSON-PATH DROP JSON-TRUE? S" JSON-TRUE?" CHECK
J1 S" a.b" JSON-PATH DROP JSON-COUNT 3 = S" JSON-COUNT" CHECK
J1 S" a.c" JSON-PATH 0= S" JSON-PATH, not there" CHECK

\ ---------------------------------------------------------------- MINIMUF
\ against an independent transcription of MINIMUF 3.5 (Python)

38.88E0 -77.03E0 51.51E0 -0.13E0 MUF-PATH 12E0 10E0 14E0 72E0 MINIMUF 20.957075E0 1E-3 S" MUF Washington-London" CHECK-NEAR
38.88E0 -77.03E0 39.0E0 -77.0E0 MUF-PATH 6E0 21E0 18E0 120E0 MINIMUF 10.346159E0 1E-3 S" MUF, a short path" CHECK-NEAR
-33.87E0 151.21E0 35.65E0 139.74E0 MUF-PATH 3E0 15E0 2E0 150E0 MINIMUF 43.989686E0 1E-3 S" MUF Sydney-Tokyo" CHECK-NEAR
51.51E0 -0.13E0 -22.91E0 -43.17E0 MUF-PATH 9E0 1E0 20.5E0 30E0 MINIMUF 30.419336E0 1E-3 S" MUF London-Rio" CHECK-NEAR
121E0 FLUX>SSN 72.315538E0 1E-4 S" FLUX>SSN" CHECK-NEAR
65E0 FLUX>SSN 1.781833E0 1E-4 S" FLUX>SSN low" CHECK-NEAR

\ ---------------------------------------------------------------- summary

CR .( apps library checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
