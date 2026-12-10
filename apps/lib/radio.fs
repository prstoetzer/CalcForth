\ radio.fs -- amateur radio helpers: S-meter readings and the amateur bands.
\ CalcForth apps library.   REQUIRE apps/lib/radio.fs
\
\   -97E0 S9-HF S-UNITS$ TYPE      \ S5
\   14.074E6 BAND$ TYPE            \ 20 m

REQUIRE apps/lib/eng.fs
DECIMAL

\ ---------------------------------------------------------------- S meters

\ 6 dB an S unit, with S9 at -73 dBm on HF and -93 dBm above 30 MHz, both
\ into 50 ohms (the IARU Region 1 recommendation)
-73E0 FCONSTANT S9-HF
-93E0 FCONSTANT S9-VHF
: S9-AT ( F: hz -- dbm )  30E6 F> IF S9-VHF ELSE S9-HF THEN ;   \ S9 for a frequency

\ Add a reading to the string being built: S5, S9, S9+20 dB, below S1
: (S-UNITS) ( F: dbm s9 -- )
  F-  FDUP -0.5E0 F> IF
    FROUND F>S ?DUP IF S" S9+" $+ N>$ $+ S"  dB" $+ ELSE S" S9" $+ THEN EXIT
  THEN
  6E0 F/ 9E0 F+ FROUND F>S DUP 1 < IF DROP S" below S1" $+ ELSE [CHAR] S $C+ N>$ $+ THEN ;
: S-UNITS$ ( F: dbm s9 -- ) ( -- c-addr u )  <$ (S-UNITS) $> ;

\ ---------------------------------------------------------------- bands

\ The amateur bands, lowest and highest frequency in kHz (the widest of the
\ three IARU regions' allocations), and the band's name
: (BAND) ( i -- lo hi c-addr u | 0 0 0 0 )
  CASE
    0 OF 135 138 S" 2200 m" ENDOF       1 OF 472 479 S" 630 m" ENDOF
    2 OF 1800 2000 S" 160 m" ENDOF      3 OF 3500 4000 S" 80 m" ENDOF
    4 OF 5250 5450 S" 60 m" ENDOF       5 OF 7000 7300 S" 40 m" ENDOF
    6 OF 10100 10150 S" 30 m" ENDOF     7 OF 14000 14350 S" 20 m" ENDOF
    8 OF 18068 18168 S" 17 m" ENDOF     9 OF 21000 21450 S" 15 m" ENDOF
    10 OF 24890 24990 S" 12 m" ENDOF    11 OF 28000 29700 S" 10 m" ENDOF
    12 OF 50000 54000 S" 6 m" ENDOF     13 OF 70000 71000 S" 4 m" ENDOF
    14 OF 144000 148000 S" 2 m" ENDOF   15 OF 219000 225000 S" 1.25 m" ENDOF
    16 OF 420000 450000 S" 70 cm" ENDOF 17 OF 902000 928000 S" 33 cm" ENDOF
    18 OF 1240000 1300000 S" 23 cm" ENDOF  19 OF 2300000 2450000 S" 13 cm" ENDOF
    20 OF 3300000 3500000 S" 9 cm" ENDOF   21 OF 5650000 5925000 S" 5 cm" ENDOF
    22 OF 10000000 10500000 S" 3 cm" ENDOF 23 OF 24000000 24250000 S" 1.2 cm" ENDOF
    >R 0 0 0 0 R>
  ENDCASE ;
24 CONSTANT #BANDS
\ The band a frequency is in, or an empty string
: BAND$ ( F: hz -- ) ( -- c-addr u )
  1E3 F/
  #BANDS 0 DO
    I (BAND) 2SWAP  FDUP S>F F> 0= >R  FDUP S>F F< 0= R> AND
    IF FDROP UNLOOP EXIT THEN 2DROP
  LOOP FDROP 0 0 ;
