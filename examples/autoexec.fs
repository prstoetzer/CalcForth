\ autoexec.fs -- CalcForth runs /forth/autoexec.fs at power-up.
\ Copy this file to /forth on the SD card and edit it to taste.
\ Hold any key while the PicoCalc starts to skip it.

\ 0 FONT            \ 5x8 font: 64 columns x 39 rows
\ 2 FONT            \ 8x16 font: 40 columns x 19 rows
\ 10 INK            \ green text (16-colour palette, 0-15)
\ STATUS-OFF        \ hide the status line
\ 80 BACKLIGHT      \ screen brightness 0-255
\ 0 KBD-BACKLIGHT   \ keyboard light off

\ Pico 2 W: WIFI-SETUP has already saved your network, and the clock is
\ set from the internet when it connects; tell it your time zone:
\ -300 TIMEZONE      \ minutes from UTC: US Eastern standard time
\ 5000 WIFI-WAIT DROP  TELNET-ON   \ use the PicoCalc from a computer
\ S" secret" TELNET-PASSWORD
\ TLS-CA /forth/roots.pem          \ check HTTPS certificates

\ Load your own tools from the SD card:
\ INCLUDE /forth/turtle.fs

.( autoexec.fs done) CR
