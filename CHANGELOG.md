# Changes

## 1.1

- Networking on the Pico 2 W (`calcforth-pico2w.uf2`): `WIFI-SETUP` and the
  other Wi-Fi words, joining the saved network at start-up, TCP and UDP
  connections as file ids, listeners, DNS, `PING`, HTTP and HTTPS (`HTTP-GET`,
  `HTTP-POST`, `CURL`, `WGET`, `INCLUDE` of a URL), TLS with optional
  certificate checking (`TLS-CA`), NTP time, and a telnet console (`TELNET-ON`).
  A network that has worked is rejoined automatically after it is lost.
  See section 12 of the manual.
- New examples: `weather.fs`, `webserver.fs`, `term.fs`.
- The clock runs in UTC: `TIMEZONE` and `TIMEZONE@` set and read the local
  offset, and the clock now stays accurate across `REBOOT`.
- File ids can stand for network streams; on them `READ-FILE` returns as soon
  as data has arrived and `WRITE-LINE` ends lines with CR LF.
- Four transient buffers for interpreted `S"`, `S\"` and `C"` (was two).
- On the RP2350 the C stack can grow to 24 KB.
- `make host-net` and `make test-net`: the network code on Linux over a TAP
  interface, with its tests.

## 1.0

- First release: Forth-2012 system for the PicoCalc with the Pico and Pico 2.
