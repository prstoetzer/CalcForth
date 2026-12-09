\ examples/selftest.fs on the simulated network: test.lan (10.77.0.1, see
\ servers.py) stands in for example.com.
FALSE CONSTANT ST-ASK
S" CalcLab" S" forth2012" WIFI-CONNECT THROW
: ST-HOST  ( -- c-addr u ) S" test.lan" ;
: ST-HTTP  ( -- c-addr u ) S" http://test.lan:8080/" ;
: ST-HTTPS ( -- c-addr u ) S" https://test.lan:8443/" ;
8080 CONSTANT ST-PORT  8443 CONSTANT ST-TLSPORT
: ST-SRC   ( -- c-addr u ) S" https://test.lan:8443/hello-net.fs" ;
INCLUDE selftest.fs
BYE
