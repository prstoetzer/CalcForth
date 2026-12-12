: T. ( flag -- ) IF ." PASS " ELSE ." FAIL " THEN ;
PIO: sq
.side_set 1
.clock_div 1250
    nop side 1 [7]
    nop side 0 [7]
;PIO
sq .PIO-CODE
sq PIO-SM VALUE S1
28 S1 PIO-SIDE-PINS
28 1 TRUE S1 PIO-PINDIRS
S1 PIO-START
TRUE 28 100000 PULSE-IN DUP . 78 83 WITHIN T. .( .clock_div 1250 gives 80 us high) CR
FALSE 28 100000 PULSE-IN DUP . 78 83 WITHIN T. .( and 80 us low) CR
S1 PIO-FREE
PIO: shl
.out 0 left
    pull
    out x, 8
    mov isr, x
    push
;PIO
shl PIO-SM VALUE S2
S2 PIO-START
$12345678 S2 PIO-PUT  S2 PIO-GET DUP HEX . DECIMAL $12 = T. .( .out left: the top byte first) CR
S2 PIO-FREE
PIO: shr
    pull
    out x, 8
    mov isr, x
    push
;PIO
shr PIO-SM VALUE S3
S3 PIO-START
$12345678 S3 PIO-PUT  S3 PIO-GET DUP HEX . DECIMAL $78 = T. .( no .out: the bottom byte first) CR
S3 PIO-FREE
PIO: st
.mov_status txfifo < 2
    mov isr, status
    push
;PIO
st .PIO-CODE
st PIO-SM VALUE S7
S7 PIO-RESUME  S7 PIO-GET -1 = T. .( .mov_status: TX FIFO below 2) CR
S7 PIO-FREE
st PIO-SM VALUE S8
1 S8 PIO-PUT 2 S8 PIO-PUT  S8 PIO-RESUME  S8 PIO-GET 0= T. .( .mov_status: TX FIFO at 2) CR
S8 PIO-FREE
PIO: st2
    mov isr, status
    push
;PIO
st2 PIO-SM VALUE S9
1 2 S9 PIO-STATUS  S9 PIO-RESUME
S9 PIO-GET S9 PIO-GET S9 PIO-GET S9 PIO-GET .S 0 = SWAP 0 = AND SWAP -1 = AND SWAP -1 = AND T. .( PIO-STATUS: RX FIFO below 2) CR
PIO: jp
    wait 1 jmppin
;PIO
jp .PIO-CODE
jp ' PIO-SM CATCH DUP ERROR$ TYPE CR -21 = T. .( a version 1 program on an RP2040) CR DROP
S" wait 1 jmppin" S9 ' PIO-EXEC CATCH DUP ERROR$ TYPE CR -21 = T. .( a version 1 instruction) CR DROP 2DROP
0 S9 ' PIO-RXF@ CATCH DUP ERROR$ TYPE CR -21 = T. .( PIO-RXF@ on an RP2040) CR 2DROP
3 S9 ' PIO-JOIN CATCH DUP ERROR$ TYPE CR -21 = T. .( PIO-JOIN 3 on an RP2040) CR 2DROP
2 3 S9 ' PIO-STATUS CATCH DUP ERROR$ TYPE CR -21 = T. .( PIO-STATUS 2 on an RP2040) CR DROP 2DROP
S9 PIO-FREE
PIO: fx
.fifo tx
    pull
;PIO
fx PIO-SM VALUE S4
: FILL ( sm -- n ) 0 BEGIN OVER PIO-PUT? WHILE 0 2 PICK PIO-PUT 1+ REPEAT NIP ;
S4 FILL DUP . 8 = T. .( .fifo tx: 8 words of room) CR
S4 PIO-FREE
PIO: fy
    pull
;PIO
fy PIO-SM VALUE S5
S5 FILL DUP . 4 = T. .( no .fifo: 4 words) CR
S5 PIO-FREE
fy PIO-SM VALUE S6
1 S6 PIO-JOIN  S6 FILL DUP . 8 = T. .( PIO-JOIN 1: 8 words) CR
S6 PIO-FREE
DEPTH . .( items left on the stack) CR
.PIO
.( done) CR
