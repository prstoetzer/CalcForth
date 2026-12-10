\ freqs.fs -- frequencies SatTrack shows with Doppler correction
\ One line for each:  FREQ: catalogue-number downlink uplink label
\ Frequencies in MHz, 0 for none; the label is up to 19 characters. On the
\ tracking screen D steps through a satellite's lines. For a linear
\ transponder the line gives the middle of its passband.
\
\ From AMSAT's tables of FM and linear satellites (amsat.org, 2025-2026).
\ Satellites come and go and change modes: check AMSAT's status page and
\ edit this file to suit.

\ FM repeaters (CTCSS tone on the uplink)
FREQ: 25544 437.800 145.990 FM voice, 67 Hz
FREQ: 25544 145.825 145.825 APRS packet
FREQ: 25544 145.800 0       SSTV
FREQ: 27607 436.795 145.850 FM, 67 Hz
FREQ: 43678 145.900 437.500 FM, 141.3 Hz
FREQ: 40931 435.880 145.880 FM, 88.5 Hz
FREQ: 61781 435.400 145.850 FM, 67 Hz
FREQ: 40908 437.200 144.350 FM
FREQ: 67291 436.950 145.920 FM

\ The TEVEL2 constellation: FM
FREQ: 63217 436.400 145.970 FM
FREQ: 63219 436.400 145.970 FM
FREQ: 63218 436.400 145.970 FM
FREQ: 63213 436.400 145.970 FM
FREQ: 63214 436.400 145.970 FM
FREQ: 63215 436.400 145.970 FM
FREQ: 63238 436.400 145.970 FM
FREQ: 63239 436.400 145.970 FM
FREQ: 63237 436.400 145.970 FM

\ Linear transponders: the middle of the passband
FREQ: 44909 435.640 145.965 Linear, inverting
FREQ: 24278 435.850 145.950 Linear, inverting
FREQ: 7530  145.950 432.150 Mode B, inverting
FREQ: 7530  29.450  145.900 Mode A
FREQ: 39444 145.960 435.140 Linear, inverting
FREQ: 39444 145.935 0       BPSK telemetry
FREQ: 43803 145.865 435.110 Linear, inverting
FREQ: 44881 145.925 435.280 Linear, inverting
FREQ: 43700 10489.750 2400.250 NB transponder
