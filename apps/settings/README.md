# Settings

The PicoCalc's settings on one screen: the processor's speed, the screen
and its light, sound, the serial ports, the time zone and the clock,
starting with the menu, Wi-Fi, updates and moving files, and what the
PicoCalc has. Open it from the
Settings tile of the [menu](../README.md), or on its own:

```forth
INCLUDE apps/settings/settings.fs
SETTINGS
```

![Settings](images/settings.png)

| Key | What it does |
|---|---|
| Up, Down | choose a setting |
| Left, Right | change it |
| Enter | change it, or open it (the time zones, the clock, Wi-Fi, Files and updates, About) |
| D | put back the standard value |
| Esc | leave, keeping the changes |

Most of these are CalcForth's `OPTION` settings, kept in the Pico's flash
across power-off and put into effect each time the PicoCalc starts
(`OPTION LIST` shows them at the prompt; the
[manual](../../docs/MANUAL.md#settings-that-are-kept-option) says more).
A setting changes at once, except the font and the status line, which
change when Settings ends, and the processor's speed, which takes effect
when the PicoCalc starts again: on leaving, Settings asks whether to
restart now.

| Setting | What it is | The option |
|---|---|---|
| Processor speed | 48 to 250 MHz: faster runs programs sooner and uses more battery | `CPU-SPEED` |
| Screen bus | how fast pictures go to the screen, 20 to 75 MHz | `LCD-SPEED` |
| Font | the size of the letters at the prompt: 64, 53 or 40 columns | `FONT` |
| Text colour, Background | the colours at the prompt, from the 16 | `INK`, `PAPER` |
| Screen light, Keyboard light | how bright they are, or as the keyboard keeps them | `BACKLIGHT`, `KBD-BACKLIGHT` |
| Screen off after | turn the screen's light off after 1 to 60 minutes without a key; a key lights it again | `SCREEN-OFF` |
| Status line | the number base, the stack, the time and the battery at the top | `STATUS-BAR` |
| Volume | how loud beeps, tunes, music and games are | `VOLUME` |
| Serial port (USB-C), Serial speed | the console copied to the USB-C port, and its speed | `SERIAL`, `BAUD` |
| USB serial port | the console copied to the Pico's own USB port | `USB` |
| Time zone | Left and Right go through the places CalcForth knows; Enter lists them, with a POSIX rule of your own at the end | `TZ` |
| Date and time | Enter sets the clock, typed as `2026-12-11 14:05` (on a Pico 2 W, Wi-Fi sets it by itself) | |
| Start with the menu | whether the PicoCalc starts with the menu: the line in `autoexec.fs` | |
| Wi-Fi | Enter chooses a network, as `WIFI-SETUP` does; it is kept for next time (Pico 2 W) | |
| Files and updates | Enter opens a page of its own: updates, sharing and moving files, the card as a USB drive (below) | |
| About this PicoCalc | the firmware, the processor and its speed, memory, PSRAM, the SD card, the battery, the keyboard's firmware and Wi-Fi | |

If the PicoCalc cannot start at the speed chosen, it starts again at the
standard speed by itself, puts the setting back, and says so.

A Bluetooth keyboard's layout (Pico 2 W) has no line here: set it at the
prompt, as `OPTION KEYBOARD uk` (or `de`, `fr`, `es`, `it`, `se`, `no`,
`dk`, `dvorak`; `us` unless set). It is kept like the others.

## Files and updates

![Files and updates](images/files.png)

| Item | What it does |
|---|---|
| Check for updates | asks GitHub what the newest release changed (Pico 2 W); **A** then puts the new apps, libraries and books in, and **F** fetches the newest firmware if this one is older |
| Update from a zip on the card | the same from a release's `calcforth-apps.zip`, copied to the card (any PicoCalc) |
| Undo the last update | puts back the files the last update replaced |
| Share files over Wi-Fi | the card's files in a web browser on the same network, and over SFTP: the Share files program of the Internet menu |
| Get a file from the web | a URL into `/downloads`, carried on if it breaks off |
| Receive over USB serial | files from a computer over the console's serial link: ZMODEM, YMODEM, XMODEM or Kermit |
| Send over USB serial | a file to the computer, with ZMODEM, YMODEM or Kermit |
| The card as a USB drive | the computer sees the card as a drive while this lasts |

An update replaces only the files that changed, each checked against the
SHA-256 the release lists for it, and carries on a download that broke
off. A file of yours that the release also changed (SatTrack's frequency
list, say) stays as you left it, with the new one beside it with `.new`
added to its name. What an update replaced is kept, in `/forth/update`,
until the next one, which is what Undo puts back. The firmware fetched goes
into the folder the SD-card UF2 loader shows; restart into the loader and
choose it (or copy it to the Pico in BOOTSEL mode from a computer).

With CalcForth 1.3.0 or 1.3.1 the check fails, saying "The server answered
618": their firmware cut short the long address GitHub sends a release's
files from. Put in 1.3.2's firmware (or a later one) by hand, as the first
time, and the check works from then on.

The serial transfers use the console's serial links, the USB-C port or the
Pico's own USB port: on the computer, a terminal program that sends and
receives files (Tera Term, SyncTERM, minicom with `lrzsz`, C-Kermit), or
`python3 tools/picocalc.py`, which needs none. Files received go into
`/downloads`.

**The card as a USB drive** needs a cable to the Pico's own USB port (not
the USB-C one on the PicoCalc's side): the PicoCalc connects to the
computer again as a USB drive, as well as its serial port, and the card
shows as a drive there, to copy files to and from. CalcForth leaves the
card alone meanwhile. Eject the drive on the computer when done, or press
a key on the PicoCalc (it asks first while the computer may be writing),
and the card is CalcForth's again. `USB-DRIVE` at the prompt does the
same.
