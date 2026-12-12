\ smtp.fs -- apps/lib/smtp.fs against servers.py's mail server (TLS on
\ port 465), on the host-net build:  calcforth -q smtp.fs   (run.sh runs it)
S" CalcLab" S" forth2012" WIFI-CONNECT THROW
REQUIRE apps/lib/smtp.fs
S" test.lan" 465 SMTP-SERVER  S" picocalc@test.lan" SMTP-FROM
S" n0call" S" wrong" SMTP-LOGIN
S" you@test.lan" S" Hi" S" text" SMTP-SEND DUP .( wrong login: ) . SMTP-ERROR$ TYPE CR
S" n0call" S" made-up pw" SMTP-LOGIN
CREATE MSG 2000 ALLOT  0 VALUE #MSG
: M+ ( c-addr u -- )  DUP >R MSG #MSG + SWAP MOVE  R> #MSG + TO #MSG ;
S\" Dear lab,\nA line\r\n.a line with a dot first\nCaf\xE9 au lait\n" M+
MSG #MSG 1000 MSG #MSG + SWAP CHAR w FILL  1000 + TO #MSG   \ a long line, to be broken
S\" you@test.lan" S\" Hello from the PicoCalc caf\xE9" MSG #MSG SMTP-SEND .( sent: ) . CR
S" nobody@test.lan" S" Hi" S" text" SMTP-SEND DUP .( no such person: ) . SMTP-ERROR$ TYPE CR
