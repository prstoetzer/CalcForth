\ options.fs -- checks of OPTION and its words (options.c) on a host build,
\ which keeps the options in the file $CALCFORTH_OPTIONS.
\ From the repository root:   tests/apps/run.sh build/host32/calcforth
\ (run.sh points CALCFORTH_OPTIONS at a scratch file)

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
REQUIRE apps/lib/util.fs
DECIMAL

: ERRS ( xt -- code )  CATCH DUP IF NIP NIP THEN ;   \ the error a word with a string argument gives

\ ---------------------------------------------------------------- standard values
OPTION RESET
S" CPU-SPEED" OPTION@ 125 = S" CPU-SPEED is the RP2040's 125 MHz on the host" CHECK
S" LCD-SPEED" OPTION@ 62500 = S" LCD-SPEED in kHz" CHECK
S" FONT" OPTION@ 1 = S" FONT 1" CHECK
S" INK" OPTION@ 15 = S" INK 15" CHECK
S" PAPER" OPTION@ 0= S" PAPER 0" CHECK
S" BACKLIGHT" OPTION@ -1 = S" BACKLIGHT left alone" CHECK
S" SCREEN-OFF" OPTION@ 0= S" SCREEN-OFF never" CHECK
S" STATUS-BAR" OPTION@ TRUE = S" flags are TRUE or FALSE" CHECK
S" VOLUME" OPTION@ 60 = S" VOLUME 60" CHECK
S" BAUD" OPTION@ 115200 = S" BAUD 115200" CHECK
S" TZ" OPTION$@ NIP 0= S" no time zone" CHECK
S" volume" OPTION@ 60 = S" names in any case" CHECK
S" CPUSPEED" OPTION@ 125 = S" MMBasic's CPUSPEED" CHECK
S" BAUDRATE" OPTION@ 115200 = S" MMBasic's BAUDRATE" CHECK
S" VOLUME" OPTION-DEFAULT 60 = S" OPTION-DEFAULT" CHECK

\ ---------------------------------------------------------------- the OPTION command
OPTION VOLUME 30
S" VOLUME" OPTION@ 30 =  VOLUME@ 30 = AND S" OPTION VOLUME, put into effect" CHECK
OPTION CPU-SPEED 200
S" CPU-SPEED" OPTION@ 200 = S" OPTION CPU-SPEED in MHz" CHECK
OPTION CPU-SPEED 133000
S" CPU-SPEED" OPTION@ 133 = S" OPTION CPU-SPEED in kHz, as MMBasic" CHECK
OPTION LCD-SPEED 75
S" LCD-SPEED" OPTION@ 75000 = S" OPTION LCD-SPEED 75" CHECK
OPTION LCD-SPEED 62.5
S" LCD-SPEED" OPTION@ 62500 = S" OPTION LCD-SPEED 62.5" CHECK
OPTION INK bright-yellow
S" INK" OPTION@ 11 = S" a colour by name" CHECK
OPTION PAPER 4
S" PAPER" OPTION@ 4 = S" a colour by number" CHECK
OPTION SERIAL OFF  S" SERIAL" OPTION@ 0=  OPTION SERIAL ON  S" SERIAL" OPTION@ AND S" ON and OFF" CHECK
OPTION SCREEN-OFF 5
S" SCREEN-OFF" OPTION@ 5 = S" SCREEN-OFF 5" CHECK
OPTION TZ Europe/London
S" TZ" OPTION$@ S" Europe/London" COMPARE 0= S" OPTION TZ by name" CHECK
OPTION VOLUME DEFAULT
S" VOLUME" OPTION@ 60 = S" DEFAULT puts one back" CHECK
OPTION BACKLIGHT 200  OPTION BACKLIGHT DEFAULT
S" BACKLIGHT" OPTION@ -1 = S" BACKLIGHT DEFAULT" CHECK

\ ---------------------------------------------------------------- what is refused
: OPT ( c-addr u -- )  EVALUATE ;
S" OPTION VOLUME 101" ' OPT ERRS -11 = S" a value too large" CHECK
S" OPTION CPU-SPEED 251" ' OPT ERRS -11 = S" CPU-SPEED above 250" CHECK
S" OPTION CPU-SPEED 47" ' OPT ERRS -11 = S" CPU-SPEED below 48" CHECK
S" OPTION CPU-SPEED 241" ' OPT ERRS -11 = S" a speed the clock cannot make" CHECK
S" OPTION SERIAL perhaps" ' OPT ERRS -12 = S" a flag that is not ON or OFF" CHECK
S" OPTION FONT big" ' OPT ERRS -12 = S" a word where a number belongs" CHECK
S" OPTION NONSENSE 1" ' OPT ERRS -12 = S" an unknown option" CHECK
S" OPTION INK 4" ' OPT ERRS -11 = S" INK the same as PAPER" CHECK
S" OPTION BACKLIGHT 3" ' OPT ERRS -11 = S" a screen light too dim to see" CHECK
S" OPTION TZ Nowhere/Atall" ' OPT ERRS -12 = S" an unknown time zone" CHECK
S" VOLUME" OPTION@ 60 = S" a refused value changes nothing" CHECK
240 CPU-MHZ? 241 CPU-MHZ? 0= AND  47 CPU-MHZ? 0= AND  251 CPU-MHZ? 0= AND S" CPU-MHZ?" CHECK

\ ---------------------------------------------------------------- programs: OPTION! and SAVE-OPTIONS
80 S" VOLUME" OPTION!
S" VOLUME" OPTION@ 80 = VOLUME@ 80 = AND S" OPTION! sets and puts into effect" CHECK
S" America/New_York" S" TZ" OPTION$!
S" TZ" OPTION$@ S" America/New_York" COMPARE 0= S" OPTION$!" CHECK
:NONAME 1 S" FONT" OPTION$! ; CATCH -12 = S" OPTION$! is for TZ only" CHECK
SAVE-OPTIONS
0 TZ-NAME S" America/New_York" COMPARE 0= S" TZ-NAME 0" CHECK
: #ZONES ( -- n )  0 BEGIN DUP TZ-NAME NIP WHILE 1+ REPEAT ;
#ZONES 20 > S" TZ-NAME counts the zones" CHECK  #ZONES TZ-NAME NIP 0= S" TZ-NAME past the end" CHECK
STATUS? TRUE = S" STATUS?" CHECK

\ ---------------------------------------------------------------- kept in the file: a second run reads them
OPTION RESET
S" VOLUME" OPTION@ 60 = S" TZ" OPTION$@ NIP 0= AND S" INK" OPTION@ 15 = AND S" OPTION RESET" CHECK

\ ---------------------------------------------------------------- summary
CR .( options checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
