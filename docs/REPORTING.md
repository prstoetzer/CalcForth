# Reporting a problem

CalcForth was written largely without a PicoCalc to hand, so reports from
real hardware are the most useful thing anyone can send. Open an issue on
GitHub (the form asks for what follows), or, if you have no account, send
the same details another way.

## What to include

1. **The version and board**: the first line CalcForth prints when it
   starts, or what `.VERSION` prints. It names the version and whether the
   firmware is for the Pico, the Pico 2 or the Pico 2 W.
2. **The keyboard controller's BIOS**: `BIOS-VERSION .` prints 16 for 1.6,
   and `BIOS-TYPE .` prints 202 for JackCarterSmith's custom BIOS (0 for
   ClockworkPi's). Say if it is another.
3. **What you did and what happened**: the words you typed, or the app and
   the keys you pressed, in order, and any message exactly as it appeared.
   A photograph of the screen is fine.
4. **What the PicoCalc reports** about the part concerned:
   - the keyboard: `.KBD`
   - memory: `.FREE` and `.PSRAM`
   - the network: `.WIFI`, and `.IP` once connected
   - Bluetooth: `.BT`
   - pins and buses: `.PINS`
   - settings: `OPTION LIST`
   - background jobs: `JOBS`; the card as a USB drive: `USB-DRIVE? .`
5. **The self-test**: copy `selftest.fs` (from the release, or
   `examples/selftest.fs`) to the card and type `INCLUDE selftest.fs`. It
   ends with a line such as `CalcForth self-test: 320 passed, 0 failed, 12
   skipped`, then lists anything that failed. Its log is also in the
   variable `ST-LOG`: `ST-LOG ST-LOG# @ TYPE` prints it again.

## Copying text off the PicoCalc

Everything the console prints also goes to the PicoCalc's USB-C port and to
the Pico's own USB port as a serial line (115200 baud on the USB-C port;
the Pico's port is USB serial and needs no setting). Connect either to a
computer and open a terminal program on it (screen, minicom, PuTTY, Tera
Term, or `python3 tools/picocalc.py repl`), then type the words on the
PicoCalc: what they print appears on the computer, ready to copy.

`tools/picocalc.py get` copies a file from the card, such as a log a
program wrote, and the Files app can send one with XMODEM, YMODEM, ZMODEM
or Kermit to a terminal program that receives files.

## Before reporting

- Try the newest release: the problem may be fixed already.
- If an app misbehaves, check that the apps on the card came from the same
  release as the firmware (`apps/MANIFEST.txt` on the card names its
  version), or update them from Settings.
- `OPTION RESET` puts every setting back as it was at first; a setting
  left from experimenting is a common cause of surprises.
