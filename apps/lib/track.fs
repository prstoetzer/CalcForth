\ track.fs -- where the satellite in use is: look angles, range rate and
\ Doppler, the point below it, sunlight, orbit number; and its passes.
\ CalcForth apps library.   REQUIRE apps/lib/track.fs
\
\   S" FN31pr" GRID>QTH DROP             \ (maidenhead.fs) or  lat lon m QTH!
\   S" amsat-gp.json" GP-LOAD DROP  S" ISS" FIND-SAT USE-SAT
\   NOW SAT-AT  SAT-AZ F. SAT-EL F.      \ where to point the antenna
\   145.800E6 DOPPLER F.                 \ Hz to add on the downlink
\   5 PASSES                             \ the next five passes

REQUIRE apps/lib/gpdata.fs
DECIMAL

FVALUES SAT-JD SAT-AZ SAT-EL SAT-RANGE SAT-RATE      \ set by SAT-AT
FVALUES SAT-LAT SAT-LON SAT-HEIGHT                  \ set by SAT-GEO

0E0 FVALUE HORIZON     \ elevation of AOS and LOS, degrees
0E0 FVALUE MIN-EL      \ NEXT-PASS skips passes that peak lower than this
3E0 FVALUE PASS-DAYS   \ how far ahead NEXT-PASS looks
FVALUES PASS-AOS PASS-TCA PASS-LOS PASS-MAXEL PASS-AOS-AZ PASS-TCA-AZ PASS-LOS-AZ
0 VALUE PASS-VISIBLE   \ sunlit with a dark sky at the highest point: you could see it

299792.458E0 FCONSTANT C-KM/S

: SAT-AT ( F: jd -- )   \ the satellite in use at a time: SAT-AZ SAT-EL SAT-RANGE SAT-RATE
  FDUP TO SAT-JD  SGP4-AT
  SAT-X SAT-Y SAT-Z SAT-VX SAT-VY SAT-VZ SAT-JD LOOK
  LOOK-AZ TO SAT-AZ  LOOK-EL TO SAT-EL  LOOK-RANGE TO SAT-RANGE  LOOK-RATE TO SAT-RATE ;

: SAT-GEO ( -- )   \ after SAT-AT: SAT-LAT SAT-LON (degrees) and SAT-HEIGHT (km)
  SAT-X SAT-Y SAT-Z SAT-JD SUBPOINT TO SAT-HEIGHT TO SAT-LON TO SAT-LAT ;

: SAT-SUNLIT? ( -- flag )   SAT-X SAT-Y SAT-Z SAT-JD SHADOW? 0= ;

: SAT-ALTITUDE ( F: -- km )   \ quick height above a spherical Earth
  SAT-X FSQUARE SAT-Y FSQUARE F+ SAT-Z FSQUARE F+ FSQRT 6378.135E0 F- ;

\ The footprint: the ground distance (km) from the point below the
\ satellite to the edge of the area that can see it, for its height
: FOOTPRINT ( F: height-km -- km )
  6378.135E0 FDUP FROT F+ F/ FACOS 6378.135E0 F* ;

\ Doppler shift (Hz) of a signal of hz sent by the satellite: add it to the
\ frequency to hear it here. UPLINK gives the frequency to transmit so the
\ satellite receives hz.
: DOPPLER ( F: hz -- shift )   SAT-RATE C-KM/S F/ FNEGATE F* ;
: UPLINK ( F: hz -- hz' )      1E0 SAT-RATE C-KM/S F/ F- F/ ;

\ The orbit number and phase (0-255, the mean anomaly in 256ths) at SAT-JD
: SAT-ORBITS ( F: -- revs )   \ revolutions since the epoch, from perigee... approximately
  SAT-JD EL-EPOCH F- EL-N F*  EL-M EL-ARGP F+ WRAP360 360E0 F/ F+ ;
: ORBIT# ( -- n )  SAT# SAT-REC SAT>REV @  SAT-ORBITS FLOOR F>S + ;
: PHASE ( -- n )
  SAT-JD EL-EPOCH F- EL-N F* 360E0 F* EL-M F+ WRAP360 256E0 F* 360E0 F/ F>S ;

\ ---------------------------------------------------------------- passes

: GEOSTATIONARY? ( -- flag )  EL-N 1.0027E0 F- FABS 0.0002E0 F< ;

: CAN-RISE? ( -- flag )   \ can it ever come above the horizon here? (PREDICT's test)
  EL-I FDUP 90E0 F> IF 180E0 FSWAP F- THEN DEG2RAD F*                  ( F: inc )
  1440E0 EL-N F/ 2E0 3E0 F/ F** 331.25E0 F* 1E0 EL-E F+ F* 6378.135E0 F-   ( F: inc apogee )
  6378.135E0 FSWAP 6378.135E0 F+ F/ FACOS F+  QTH-LAT DEG2RAD F* FABS F> ;

WORDLIST CONSTANT TRACK-WORDS
GET-ORDER TRACK-WORDS SWAP 1+ SET-ORDER
GET-CURRENT TRACK-WORDS SET-CURRENT

FVALUES T T0 T-LO T-HI STEP MAXT MAXE LIMIT GA GB GC GD GFC GFD
1E0 86400E0 F/ FCONSTANT 1SEC

: EL-AT ( F: jd -- el )  SAT-AT SAT-EL ;
: UP? ( F: jd -- ) ( -- flag )  EL-AT HORIZON F< 0= ;

\ PREDICT's steps: from below the horizon, a jump that cannot miss a pass;
\ during a pass, about a minute at low elevation, less higher up
: RISE-STEP ( F: -- days )
  HORIZON SAT-EL F- SAT-ALTITUDE 8400E0 F/ 0.46E0 F+ F* 2E0 F+ 0.00035E0 F*  20E0 1SEC F* FMAX ;
: PASS-STEP ( F: -- days )
  SAT-EL 1E0 F- DEG2RAD F* FCOS SAT-ALTITUDE 0E0 FMAX FSQRT F* 25000E0 F/  5E0 1SEC F* FMAX ;

: CROSSING ( F: below above -- jd )   \ where the elevation crosses HORIZON, to a second
  TO T-HI TO T-LO
  BEGIN T-HI T-LO F- FABS 1SEC F> WHILE
    T-LO T-HI F+ F2/ FDUP UP? IF TO T-HI ELSE TO T-LO THEN
  REPEAT T-HI ;

: PEAK ( F: a b -- )   \ golden-section search for the highest point between a and b
  TO GB TO GA
  GB GB GA F- 0.618034E0 F* F- TO GC   GA GB GA F- 0.618034E0 F* F+ TO GD
  GC EL-AT TO GFC   GD EL-AT TO GFD
  BEGIN GB GA F- 1SEC F> WHILE
    GFC GFD F< IF
      GC TO GA  GD TO GC  GFD TO GFC  GA GB GA F- 0.618034E0 F* F+ TO GD  GD EL-AT TO GFD
    ELSE
      GD TO GB  GC TO GD  GFC TO GFD  GB GB GA F- 0.618034E0 F* F- TO GC  GC EL-AT TO GFC
    THEN
  REPEAT
  GA GB F+ F2/ FDUP TO MAXT EL-AT TO MAXE ;

: ONE-PASS ( F: jd -- ) ( -- flag )   \ the next horizon-to-horizon pass at or after jd, before LIMIT
  FDUP TO T  1E0 F- TO GA
  T EL-AT HORIZON F< 0= IF                    \ already up: go back to the AOS
    BEGIN T TO T0  T PASS-STEP F- TO T  T UP? 0=  T GA F< OR UNTIL
    T T0 CROSSING TO PASS-AOS
  ELSE                                        \ wait for it to rise
    BEGIN
      T TO T0  T RISE-STEP F+ TO T
      T LIMIT F> IF FALSE EXIT THEN
      T EL-AT  SGP4-ERROR IF FDROP FALSE EXIT THEN
      HORIZON F< 0=
    UNTIL
    T0 T CROSSING TO PASS-AOS
  THEN
  PASS-AOS TO T   PASS-AOS TO MAXT   HORIZON TO MAXE   0E0 TO STEP   \ on to the LOS
  PASS-AOS EL-AT FDROP
  BEGIN
    T TO T0  PASS-STEP FDUP STEP FMAX TO STEP  T F+ TO T
    T EL-AT FDUP MAXE F> IF TO MAXE T TO MAXT ELSE FDROP THEN
    SAT-EL HORIZON F<  T PASS-AOS F- 1E0 F> OR
  UNTIL
  T T0 CROSSING TO PASS-LOS
  MAXT STEP F- PASS-AOS FMAX  MAXT STEP F+ PASS-LOS FMIN PEAK
  MAXT TO PASS-TCA  MAXE TO PASS-MAXEL
  PASS-AOS EL-AT FDROP SAT-AZ TO PASS-AOS-AZ
  PASS-LOS EL-AT FDROP SAT-AZ TO PASS-LOS-AZ
  PASS-TCA EL-AT FDROP SAT-AZ TO PASS-TCA-AZ
  SAT-SUNLIT?  PASS-TCA SUN-AZEL FNIP -6E0 F< AND TO PASS-VISIBLE
  TRUE ;

SET-CURRENT

: NEXT-PASS ( F: jd -- ) ( -- flag )   \ the next pass at or after jd that peaks at MIN-EL or more
  CAN-RISE? 0=  GEOSTATIONARY? OR IF FDROP FALSE EXIT THEN
  FDUP PASS-DAYS F+ TO LIMIT
  BEGIN
    ONE-PASS 0= IF FALSE EXIT THEN
    PASS-MAXEL MIN-EL F< 0=  IF TRUE EXIT THEN
    PASS-LOS 60E0 1SEC F* F+
  AGAIN ;

: .PASS ( -- )   \ one line: date, AOS, LOS, duration, max elevation, AOS and LOS azimuths
  PASS-AOS JD>MD$ TYPE SPACE PASS-AOS JD>HMS$ TYPE SPACE PASS-LOS JD>HMS$ TYPE SPACE
  PASS-LOS PASS-AOS F- DURATION$ 6 OVER - SPACES TYPE
  PASS-MAXEL 7 1 F.R  PASS-AOS-AZ 6 0 F.R  PASS-LOS-AZ 6 0 F.R
  PASS-VISIBLE IF ."  visible" THEN CR ;

: PASSES ( n -- )   \ list the next n passes of the satellite in use, from NOW (UTC)
  CR SAT-NAME TYPE ."  passes (UTC)" CR
  ." Date  AOS      LOS      Length  MaxEl AzAOS AzLOS" CR
  NOW 0 ?DO
    NEXT-PASS 0= IF ." (no more within " PASS-DAYS F>S . ." days)" CR UNLOOP EXIT THEN
    .PASS  PASS-LOS 60E0 1SEC F* F+
  LOOP FDROP ;

PREVIOUS
