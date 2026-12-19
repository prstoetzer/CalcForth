S" CalcLab" S" forth2012" WIFI-CONNECT THROW
.( --- tcp client ---) CR
CREATE BUF 256 ALLOT
0 VALUE FD
S" test.lan" 7007 TCP-CONNECT THROW TO FD
BUF 256 FD READ-LINE THROW DROP BUF SWAP TYPE CR
S" hello forth" FD WRITE-LINE THROW
BUF 256 FD READ-LINE THROW DROP BUF SWAP TYPE CR
S" second line" FD WRITE-LINE THROW
BUF 256 FD READ-LINE THROW DROP BUF SWAP TYPE CR
FD SOCKET-PEER . .IP CR
S" BYE" FD WRITE-LINE THROW
BUF 256 FD READ-LINE THROW DROP BUF SWAP TYPE CR
BUF 256 FD READ-LINE THROW . . CR  \ end of stream: 0 false
FD CLOSE-FILE . CR
S" test.lan" 7999 TCP-CONNECT . . CR   \ nothing listening: refused
.( --- udp ---) CR
0 UDP-OPEN THROW TO FD
S" abc123" S" test.lan" RESOLVE THROW 7008 FD UDP-SEND . CR
BUF 256 FD UDP-RECEIVE . . .IP BUF SWAP TYPE CR
FD CLOSE-FILE . CR
.( --- http ---) CR
: SHOW ( fid -- ) >R BEGIN BUF 256 R@ READ-LINE THROW WHILE BUF SWAP TYPE CR REPEAT DROP R> CLOSE-FILE THROW ;
S" http://test.lan:8080/hello.txt" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/chunked" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/redirect" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/relative/redirect" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://10.77.0.1:8080/abs-redirect" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/close" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/q?a=1&b=two" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/missing" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/loop" HTTP-GET . . CR
S" name=forth&x=1" S" application/x-www-form-urlencoded" S" http://test.lan:8080/post" HTTP-POST THROW HTTP-STATUS . CR SHOW
.( --- big download ---) CR
VARIABLE TOTAL  VARIABLE SUM
: DRAIN ( fid -- ) >R 0 TOTAL ! 0 SUM ! BEGIN BUF 256 R@ READ-FILE THROW ?DUP WHILE DUP TOTAL +! 0 DO BUF I + C@ SUM +! LOOP REPEAT R> CLOSE-FILE THROW ;
S" http://test.lan:8080/big" HTTP-GET THROW DRAIN TOTAL ? SUM ? CR
.( --- long addresses, and redirects to a query ---) CR
S" http://test.lan:8080/qredirect?x=1" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/next-redirect" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/long-redirect" HTTP-GET THROW HTTP-STATUS . CR SHOW
.( too long: ) S" http://test.lan:8080/too-long-redirect" HTTP-GET . . CR
CREATE LONGURL 700 ALLOT
S" http://test.lan:8080/q?" LONGURL SWAP MOVE  LONGURL 23 + 600 CHAR c FILL
.( long query: ) LONGURL 623 HTTP-GET THROW DRAIN TOTAL ? CR
.( longer than any: ) LONGURL 2000 HTTP-GET . . CR
