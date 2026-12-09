\ hello-net.fs -- a small file to load over the network (Pico 2 W):
\   INCLUDE https://raw.githubusercontent.com/prstoetzer/CalcForth/main/examples/hello-net.fs
\ The self-test loads it to check INCLUDE, CURL and WGET.
\
\ SPDX-License-Identifier: MIT

CR .( Hello from the network!) CR
[DEFINED] ST-NETN [IF] 1 +TO ST-NETN [THEN]
