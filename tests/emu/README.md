# The firmware in an emulator

`make test-emu` (or `tests/emu/run.sh build/pico/calcforth-pico.uf2`) runs
the RP2040 firmware in [rp2040js](https://github.com/wokwi/rp2040js), the
emulator of the Raspberry Pi Pico, and types scripts into its serial
console:

- `pins.fs`: the UARTs (UART1, one-wire on a single pin, a PIO UART on two
  pins), I2C0 and I2C driven by the processor (against an emulated memory
  at $50), SPI in its four modes, PWM against `PULSE-IN`, pin edges, the
  keyboard controller's registers, the watchdog and `ENTROPY`.
- `pio.fs`: PIO programs: side-set and clock dividers timed to the
  microsecond, `.out` shift directions, `.mov_status`, `PIO-STATUS`, FIFO
  joins, and the RP2350's additions refused on an RP2040.
- the self-test (`examples/selftest.fs`), unattended, with its GPIO checks.
  Every check must pass except the processor's temperature, which the
  emulator does not model.

`run.mjs` loads the UF2 into the emulator with stand-ins for the PicoCalc's
keyboard controller (I2C1 at $1F, as its BIOS answers, including how it
refuses a request that comes too soon) and its PSRAM (on GP2, GP3, GP20 and
GP21), and the wiring the checks expect: UART1 looped back, pads with
pull-ups on GP28, GP25, GP21, GP2 and GP3, GP28 wired to GP25 and GP2 to
GP3, an I2C memory at $50 on I2C0 and the same driven bit by bit on GP28
and GP21. `vlcd.mjs` keeps a copy of the screen from the LCD's SPI bus
(`SHOT=file.png` saves it at the end). Other settings, all optional, are
described at the top of `run.mjs`.

`setup.sh` installs rp2040js 1.4.3 into `tests/emu/node_modules`, fetches
the RP2040's boot ROM from rp2040js's repository, and applies `patch.py`:
the emulator's DMA pacing timers had their period upside down, and its PIO
ran a whole instruction at each step of a JavaScript timer, ignoring delays
and clock dividers, and did not join or empty its FIFOs as the chip does.

Nothing here can stand in for a PicoCalc: the emulator has no SD card, no
Wi-Fi or Bluetooth, no USB and no second core, and its keyboard controller
is a model. `docs/HARDWARE-CHECKLIST.md` lists what only the device can show.
