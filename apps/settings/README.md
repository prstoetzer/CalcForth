# Settings

The PicoCalc's settings on one screen: the processor's speed, the screen
and its light, sound, the serial ports, the time zone and the clock,
starting with the menu, Wi-Fi, and what the PicoCalc has. Open it from the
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
| Enter | change it, or open it (the time zones, the clock, Wi-Fi, About) |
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
| About this PicoCalc | the firmware, the processor and its speed, memory, PSRAM, the SD card, the battery, the keyboard's firmware and Wi-Fi | |

If the PicoCalc cannot start at the speed chosen, it starts again at the
standard speed by itself, puts the setting back, and says so.
