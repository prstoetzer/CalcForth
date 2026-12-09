.( --- scan and join ---) CR
WIFI-SCAN
S" CalcLab" S" wrongpass" WIFI-CONNECT .
S" Nowhere" S" whatever1" WIFI-CONNECT .
S" CalcLab" S" forth2012" WIFI-CONNECT .
.WIFI
IP-ADDRESS .IP CR
.( --- dns ---) CR
S" test.lan" RESOLVE . .IP CR
S" nosuch.lan" RESOLVE . DROP CR
PING test.lan
.( --- ntp ---) CR
-300 TIMEZONE  0 0 0 1 1 2000 SET-TIME .TIME CR
NTP-SYNC . .TIME CR
