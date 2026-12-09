S" CalcLab" S" forth2012" WIFI-CONNECT THROW
CREATE BUF 256 ALLOT
: SHOW ( fid -- ) >R BEGIN BUF 256 R@ READ-LINE THROW WHILE BUF SWAP TYPE CR REPEAT DROP R> CLOSE-FILE THROW ;
.( --- post, relative redirect ---) CR
S" name=forth&x=1" S" application/x-www-form-urlencoded" S" http://test.lan:8080/post" HTTP-POST THROW HTTP-STATUS . CR SHOW
S" http://test.lan:8080/relative/redirect" HTTP-GET THROW HTTP-STATUS . CR SHOW
.( --- https, no CA: encrypted, not verified ---) CR
S" https://test.lan:8443/hello.txt" HTTP-GET THROW HTTP-STATUS . CR SHOW
S" https://test.lan:8444/chunked" HTTP-GET THROW HTTP-STATUS . CR DROP
.( --- big download over TLS ---) CR
VARIABLE TOTAL  VARIABLE SUM
: DRAIN ( fid -- ) >R 0 TOTAL ! 0 SUM ! BEGIN BUF 256 R@ READ-FILE THROW ?DUP WHILE DUP TOTAL +! 0 DO BUF I + C@ SUM +! LOOP REPEAT R> CLOSE-FILE THROW ;
S" https://test.lan:8443/big" HTTP-GET THROW DRAIN TOTAL ? SUM ? CR
.( --- certificate checking ---) CR
: TRY ( c-addr u -- ) HTTP-GET DUP . ?DUP IF DUP H. CR 2DROP ELSE CLOSE-FILE DROP .( ok) CR THEN ;
TLS-CA server.pem
S" https://test.lan:8443/hello.txt" TRY
S" https://test.lan:8444/hello.txt" TRY
S" https://10.77.0.1:8443/hello.txt" TRY
TLS-CA ec.pem
S" https://test.lan:8444/hello.txt" TRY
S" https://test.lan:8443/hello.txt" TRY
TLS-CA-OFF
S" https://test.lan:8443/hello.txt" TRY
.( --- tls-connect by hand ---) CR
0 VALUE FD
S" test.lan" 8443 TLS-CONNECT THROW TO FD
S" GET /hello.txt HTTP/1.0" FD WRITE-LINE THROW S" Host: test.lan" FD WRITE-LINE THROW S" " FD WRITE-LINE THROW
FD SHOW
.( --- include from the web ---) CR
INCLUDE http://test.lan:8080/prog.fs
NET-HELLO 12 NET-SQUARE . CR
S" https://test.lan:8443/prog.fs" INCLUDED
INCLUDE http://test.lan:8080/nothere.fs
