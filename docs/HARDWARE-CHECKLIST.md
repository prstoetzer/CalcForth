# Hardware checklist

CalcForth is tested on computers: the host builds run the Forth-2012
suite, the apps' checks and the network tests, and the RP2040 firmware runs
in an emulator with stand-ins for the keyboard controller and the PSRAM.
What only a PicoCalc can show is listed here, a release at a time. Each
line says what to do and what should happen; when something else happens,
[docs/REPORTING.md](REPORTING.md) says what to send.

Copy `selftest.fs` from the release (or `examples/selftest.fs`) to the top
of the SD card first, and keep the apps on the card from the same release
as the firmware.

## Every release

- [ ] **Start-up.** The first line names the version and the board (Pico,
      Pico 2 or Pico 2 W); `.VERSION` says the same. No stray characters
      appear.
- [ ] **The self-test.** `INCLUDE selftest.fs` ends with `CalcForth
      self-test: N passed, 0 failed`. Send its log if anything fails.
- [ ] **The keyboard.** Every key types, Shift and Ctrl and Alt with them;
      the arrows recall lines; `BEGIN AGAIN` stops with Brk (Shift+Esc) and
      with Ctrl-C. `.KBD` shows the controller's BIOS.
- [ ] **The screen.** The status line shows the base, the stack, the clock
      and the battery; `FONT 0`, `FONT 2` and `PAGE` work; a picture opens
      in the Media menu's Pictures.
- [ ] **The SD card.** `LS`, `DF`, `CAT` and `EDIT` work; taking the card
      out and putting it back is noticed.
- [ ] **Sound.** `BEEP`; `S" T140 O4 L4 EEFG GFED CCDE E.D8D2" PLAY`; a MOD,
      and on an RP2350 an MP3, in the Music player, with Up and Down for the
      volume.
- [ ] **Settings kept.** `OPTION VOLUME 40`, then power off and on:
      `OPTION LIST` still shows it. On a Pico 2 or Pico 2 W this writes the
      flash through the RP2350's boot ROM, which only hardware runs.
- [ ] **The serial console.** A terminal on the USB-C port (115200 baud)
      and on the Pico's own USB port shows the console and types into it.

## New in 1.3

- [ ] **Sound on the second core.** Music plays smoothly while you type at
      the prompt, while `CP` copies a large file on the card, and while a
      program draws. `OPTION VOLUME 50` while a MOD plays (a flash write)
      pauses the music for a moment and nothing else happens.
- [ ] **The card as a USB drive.** With a cable to the Pico's own USB port,
      `USB-DRIVE` (or Settings, Files and updates, The card as a USB drive):
      the card appears as a drive on the computer; copy a file to it and
      eject it; CalcForth says the card is back and `LS` shows the file. Try
      Windows, macOS and Linux if you can, and a key on the PicoCalc to end
      it instead of ejecting. The serial console on the same cable keeps
      working meanwhile.
- [ ] **File transfers over the cable.** `python3 tools/picocalc.py put
      x.fs` and `get x.fs` on the computer; then Settings, Files and
      updates, Receive over USB serial, with a terminal program sending by
      ZMODEM (and, if it has them, YMODEM and Kermit).
- [ ] **Background jobs.** `' BEEP 3000 AFTER DROP` beeps three seconds
      later while the prompt waits, and `' BEEP 2000 EVERY DROP` beeps
      every two seconds, while you type, until `STOP-JOBS`.
- [ ] **The ADC and the Scope.** A tone into GP28 through a capacitor, with
      the pin held at half the supply by two equal resistors: the Tools
      menu's Scope shows the wave with its frequency (W), its spectrum with
      the peak (S), and reads Morse from a receiver's audio (C).
      `CREATE B 2000 ALLOT  B 1000 2 8000 ADC-CAPTURE .` prints 0.
- [ ] **The custom BIOS's clock** (only with JackCarterSmith's keyboard
      firmware). `BIOS-TYPE .` prints 202. Set the clock (`NTP-SYNC` on a
      Pico 2 W, or `SET-TIME`), then `BIOS-CLOCK! .` prints 0; power off
      and on, and `.TIME` is right at once. If it is not, send `BIOS-TYPE .`
      and the BIOS's version: its registers may have changed since the
      version CalcForth follows.
- [ ] **Tuning a radio** (Pico 2 or Pico 2 W). SatTrack with `rig.cfg` for
      your radio (its guide has examples), R on the tracking screen: the
      radio follows the satellite's Doppler shift once a second. A CI-V
      radio on one wire (GP28, through a CI-V interface), a CAT radio on two
      pins, and on a Pico 2 W a BLE CI-V adapter (such as OrbitLinkS3).

## Pico 2 W

- [ ] **Wi-Fi.** `WIFI-SETUP` joins a network and the clock is set from
      the internet; `.WIFI` shows the address; `CURL
      https://example.org/` shows the page.
- [ ] **Updates.** Settings, Files and updates, Check for updates: it
      names the newest release, and A puts any changed apps in. F fetches
      the firmware into the UF2 loader's folder.
- [ ] **Share files.** The Internet menu's Share files: the address it
      shows opens in a browser on the same network, with the PIN as the
      password; download and upload a file. `sftp picocalc@address` with
      the PIN as the password lists the card, and its key's fingerprint
      matches the one on the screen.
- [ ] **SSH, SFTP and transfers.** The Terminal logs in to a computer over
      SSH, and `sz file` there sends a file to `/downloads` by itself. The
      SFTP program fetches and sends a file.
- [ ] **Mail, MQTT and AI chat.** Send mail delivers a message through your
      mail server; MQTT hears what a broker publishes; AI chat answers from
      an Ollama computer or an OpenAI-style service.
- [ ] **Bluetooth.** `BT-ON 5000 BT-SCAN . .BT-FOUND` lists devices
      nearby; a phone's serial terminal pairs and `TRUE BT-CONSOLE` shares
      the console with it; `.BT` does not say that pairings cannot be saved.
- [ ] **A Bluetooth keyboard.** It pairs with `BT-HID-CONNECT` and types at
      the prompt. `OPTION KEYBOARD uk` (or your layout: `de` `fr` `es` `it`
      `se` `no` `dk` `dvorak`) makes its symbols right, AltGr included, and
      a dead key then a letter makes an accented letter (´ then e is é).
- [ ] **Headphones.** `BT-AUDIO-CONNECT` to Bluetooth headphones, then a
      MOD in the Music player plays through them.

## Pico 2 (without Wi-Fi)

- [ ] This build has never run anywhere: start-up, the self-test and
      `OPTION` kept across power-off are the first things to try.

## RP2350 PIO

- [ ] A PIO program that uses the RP2350's additions (`mov rxfifo[]`,
      `wait jmppin`, `irq next`) runs as the SDK's examples say; the
      emulator is an RP2040, so these have only been assembled.
