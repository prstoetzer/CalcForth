\ ssh.fs -- checks of the SSH words against tests/net/ssh_lab.py, on the
\ host-net build:  calcforth -q ssh.fs   (ssh_check.py runs it)
S" CalcLab" S" forth2012" WIFI-CONNECT THROW
CREATE BUF 30000 ALLOT   VARIABLE FID
: COLLECT ( ms -- u )   \ what comes in so long, into BUF
  0 SWAP TICKS + >R
  BEGIN TICKS R@ - 0< WHILE
    FID @ SOCKET-AVAILABLE DUP 0< IF DROP R> DROP EXIT THEN
    ?DUP IF 2000 MIN  30000 2 PICK - MIN  >R BUF OVER + R> FID @ READ-FILE THROW +
    ELSE 5 MS THEN
  REPEAT R> DROP ;
S" 10.77.0.1" 2222 SSH-OPEN .( open: ) DUP . CR THROW FID !
.( key: ) FID @ SSH-HOST-KEY TYPE CR
S" wrong" S" n0call" FID @ SSH-LOGIN .( wrong password: ) . CR
S" made-up pw" S" n0call" FID @ SSH-LOGIN .( right password: ) . CR
53 26 S" XTERM" FID @ SSH-SHELL .( shell: ) . CR
2000 COLLECT BUF SWAP TYPE CR
S\" hello\r" FID @ WRITE-FILE THROW
1000 COLLECT BUF SWAP TYPE CR
40 20 FID @ SSH-RESIZE
S\" big\r" FID @ WRITE-FILE THROW
6000 COLLECT .( big: ) . CR
S\" rekey\r" FID @ WRITE-FILE THROW
3000 COLLECT BUF SWAP TYPE CR
S\" echo after the new keys\r" FID @ WRITE-FILE THROW
1000 COLLECT BUF SWAP TYPE CR
S\" quit\r" FID @ WRITE-FILE THROW
2000 COLLECT DROP
.( at the end: ) FID @ SOCKET-AVAILABLE . CR
.( close: ) FID @ CLOSE-FILE . CR
BYE
