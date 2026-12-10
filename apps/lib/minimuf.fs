\ minimuf.fs -- MINIMUF 3.5: the maximum usable frequency (MUF) of an HF
\ path by the F2 layer, from the sunspot number, the date and the time.
\ CalcForth apps library.   REQUIRE apps/lib/minimuf.fs
\
\   41.7E0 -72.7E0 51.5E0 -0.1E0 MUF-PATH       \ from, to: latitude, longitude (east +)
\   12E0 10E0 14E0 72E0 MINIMUF F.              \ month, day, hour (UTC), sunspot number
\   121E0 FLUX>SSN F.                           \ a sunspot number from the solar flux
\
\ MINIMUF 3.5 is R. B. Rose's model for the US Navy (Naval Ocean Systems
\ Center), published for radio amateurs in QST, December 1982. It looks at
\ points about 2000 km from each end of the path (and more along a long
\ one), works out the F2 layer's critical frequency there from the time of
\ day, the season and the sunspot number, and takes the lowest MUF. It
\ knows nothing of sporadic E, the Earth's magnetic field or geomagnetic
\ storms; its MUFs are monthly medians, so on half the days the real MUF
\ is higher. The steps here follow David L. Mills's C version:
\
\   Copyright (c) David L. Mills 1994-1998
\   Permission to use, copy, modify, and distribute this software and its
\   documentation for any purpose and without fee is hereby granted,
\   provided that the above copyright notice appears in all copies and
\   that both the copyright notice and this permission notice appear in
\   supporting documentation, and that the name University of Delaware not
\   be used in advertising or publicity pertaining to distribution of the
\   software without specific, written prior permission. The University of
\   Delaware makes no representations about the suitability this software
\   for any purpose. It is provided "as is" without express or implied
\   warranty.

REQUIRE apps/lib/util.fs
DECIMAL

FVALUES MUF-LAT1 MUF-LON1 MUF-LAT2 MUF-LON2      \ radians; longitudes west +
FVALUES M-DIST M-K6 M-P M-Q M-A M-Y1 M-Y2 M-M9 M-MUF M-K1 M-STEP M-END
FVALUES M-G M-F M-Y3 M-K8 M-K9 M-T M-T4 M-C0 M-T9 M-G8 M-G0 M-HOUR M-SSN M-MONTH M-DAY

: FSGN ( F: x -- -1|0|1 )  FDUP F0= IF EXIT THEN F0< IF -1E0 ELSE 1E0 THEN ;
: FCLAMP1 ( F: x -- x' )  -1E0 FMAX 1E0 FMIN ;

\ The path, from one place to another: latitudes north, longitudes east, in degrees
: MUF-PATH ( F: lat1 lon1 lat2 lon2 -- )
  FNEGATE DEG2RAD F* TO MUF-LON2  DEG2RAD F* TO MUF-LAT2
  FNEGATE DEG2RAD F* TO MUF-LON1  DEG2RAD F* TO MUF-LAT1 ;

\ A sunspot number from the 10.7 cm solar flux, by the usual relation
\ (Stewart and Leftin): flux = 63.7 + 0.728 R + 0.00089 R^2
: FLUX>SSN ( F: flux -- ssn )
  63.7E0 F- 0E0 FMAX  0.00356E0 F*  0.529984E0 F+ FSQRT 0.728E0 F-  0.00178E0 F/ ;

: NIGHT? ( -- flag )   \ is it night at the control point?
  M-T4 M-T F< IF M-HOUR M-T4 F- M-T M-HOUR F- F* F0>
  ELSE M-HOUR M-T F- M-T4 M-HOUR F- F* F0> 0= THEN ;
: M-CONST ( F: -- r )   \ c0 g8 (exp(-k9/t9) + 1) / (1 + g8^2), used three times
  M-K9 FNEGATE M-T9 F/ FEXP 1E0 F+ M-G8 F* M-C0 F*  1E0 M-G8 FSQUARE F+ F/ ;
: F2-NOW ( -- )   \ M-G0: the F2 layer's state at the control point, now
  M-Y3 M-Y2 F+ FCOS -0.26E0 F> 0= IF 0E0 TO M-K9  0E0 TO M-G0 EXIT THEN
  -0.26E0 M-Y2 FSIN M-Y3 FSIN F* F+   M-Y2 FCOS M-Y3 FCOS F* 0.001E0 F+ F/
  FDUP FSQUARE 1E0 FSWAP F- FABS FSQRT 1E-12 FMAX F/ FATAN 7.639437E0 F*
  12E0 FSWAP F- 0.01E0 FMAX TO M-K9                       \ hours of daylight
  M-K8 M-K9 F2/ F- FDUP F0< IF 24E0 F+ THEN TO M-T        \ sunrise (UTC)
  M-K8 M-K9 F2/ F+ FDUP 24E0 F> IF 24E0 F- THEN TO M-T4   \ sunset
  M-Y3 M-Y2 F+ FCOS FABS TO M-C0
  M-C0 1E-6 F< IF 0.1E0 ELSE M-C0 9.6E0 F** 9.7E0 F* 0.1E0 FMAX THEN TO M-T9
  PI M-T9 F* M-K9 F/ TO M-G8
  NIGHT? IF
    M-HOUR M-T4 M-HOUR F> IF 24E0 F+ THEN  M-T4 FSWAP F- F2/ FEXP  M-CONST F* TO M-G0
  ELSE
    M-HOUR M-T M-HOUR F> IF 24E0 F+ THEN TO M-F
    PI M-F M-T F- F* M-K9 F/ TO M-G
    M-T M-F F- M-T9 F/ FEXP M-G FCOS F- M-G8 F*  M-G FSIN F+  M-C0 F*  1E0 M-G8 FSQUARE F+ F/
    M-CONST M-K9 24E0 F- F2/ FEXP F*  FMAX TO M-G0
  THEN ;
: CONTROL-POINT ( -- )   \ the MUF at a point a fraction M-K1 along the path; the lowest is kept
  M-DIST M-K1 F* TO M-G
  M-P M-G FCOS F*  M-Q M-G FSIN F* M-A F* F+ FCLAMP1 TO M-F
  PI F2/ M-F FACOS F- TO M-Y3                                \ its latitude
  M-G FCOS M-F M-P F* F-  M-Q 1E0 M-F FSQUARE F- FSQRT F* 1E-12 FMAX F/ FCLAMP1
  FACOS  MUF-LON1 MUF-LON2 F- FSIN FSGN F*  MUF-LON2 F+        \ its longitude
  FDUP F0< IF TWOPI F+ THEN  FDUP TWOPI F< 0= IF TWOPI F- THEN
  3.82E0 F* 12E0 F+  M-Y1 FSIN M-Y1 F2* FSIN 1.2E0 F* F+ 0.13E0 F* F+
  FDUP 24E0 F> IF 24E0 F- THEN TO M-K8                         \ local noon (UTC)
  F2-NOW
  M-SSN 250E0 F/ 1E0 F+ M-M9 F*  M-G0 0E0 FMAX FSQRT 58E0 F* 6E0 F+ FSQRT F*
  1E0 M-K9 24E0 F- 3E0 F/ FEXP 0.1E0 F* F- F*                  \ short days
  MUF-LAT1 FSGN MUF-LAT2 FSGN F* 1E0 FSWAP F- 0.1E0 F* 1E0 F+ F*   \ across the equator
  1E0 M-Y3 FSIN FABS M-Y3 FCOS F- FSGN 1E0 F+ 0.1E0 F* F- F*   \ high latitudes
  M-MUF FMIN TO M-MUF ;
: MINIMUF ( F: month day hour ssn -- muf )   \ in MHz, for the path set by MUF-PATH
  TO M-SSN TO M-HOUR TO M-DAY TO M-MONTH
  MUF-LAT1 FSIN MUF-LAT2 FSIN F*  MUF-LAT1 FCOS MUF-LAT2 FCOS F* MUF-LON2 MUF-LON1 F- FCOS F* F+
  FCLAMP1 FACOS 0.001E0 FMAX TO M-DIST
  M-DIST 1.59E0 F* 1E0 FMAX TO M-K6
  MUF-LAT2 FSIN TO M-P  MUF-LAT2 FCOS TO M-Q
  MUF-LAT1 FSIN M-P M-DIST FCOS F* F-  M-Q M-DIST FSIN F* F/ TO M-A
  M-MONTH 1E0 F- 30.4E0 F* 10E0 F+ M-DAY F+ 0.0172E0 F* TO M-Y1
  M-Y1 FCOS 0.409E0 F* TO M-Y2
  M-DIST 2.5E0 F* M-K6 F/ PI F2/ FMIN FSIN FDUP FSQRT F* 2.5E0 F* 1E0 F+ TO M-M9
  100E0 TO M-MUF
  1E0 M-K6 F2* F/ TO M-K1   1E0 M-K1 F- TO M-END
  0.9999E0 1E0 M-K6 F/ F- FABS 0.01E0 FMAX TO M-STEP          \ not too small a step
  BEGIN M-K1 M-END F> 0= WHILE  CONTROL-POINT  M-K1 M-STEP F+ TO M-K1  REPEAT
  M-MUF ;
: MUF-KM ( F: -- km )  M-DIST 6371E0 F* ;   \ the path's length (after MINIMUF)
