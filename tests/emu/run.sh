#!/bin/sh
# The RP2040 firmware in the rp2040js emulator, with stand-ins for the
# PicoCalc's keyboard controller and PSRAM: the hardware words (UARTs, I2C,
# SPI, PWM, pin edges), PIO programs, and the self-test.
#   tests/emu/run.sh build/pico/calcforth-pico.uf2     (make test-emu)
# Needs node and npm, and the network the first time (setup.sh).
set -e
UF2=$(realpath "$1")
HERE=$(dirname "$(realpath "$0")")
ROOT=$(realpath "$HERE/../..")
"$HERE/setup.sh"
cd "$HERE"
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
# the wiring the checks expect: UART1 looped back; GP28, GP25, GP21, GP2 and GP3
# on pads with pull-ups; GP28 wired to GP25 and GP2 to GP3; an I2C memory at $50
# on I2C0 (GP4, GP5) and the same driven bit by bit on GP28 (SDA) and GP21 (SCL)
WIRING="LOOP_UART1=1 PADS=28,25,21,2,3 WIRES=28:25,2:3 SI2C=28,21"
failed=0

# run SCRIPT for at most SECONDS of real time; print its result lines
emulate() {
    name=$1 script=$2 secs=$3
    shift 3
    echo "== $name"
    if ! env $WIRING "$@" node run.mjs "$HERE" "$HERE/bootrom.ts" "$UF2" "$script" "$secs" > "$WORK/$name.out" 2>&1; then
        tail -5 "$WORK/$name.out"
        echo "FAILED: $name did not finish"
        failed=$((failed + 1))
        return 1
    fi
    return 0
}

# PASS and FAIL lines, as T. prints them (not its own definition)
tally() {
    pass=$(grep -v ': T\.' "$WORK/$1.out" | grep -o 'PASS ' | wc -l)
    fail=$(grep -v ': T\.' "$WORK/$1.out" | grep -o 'FAIL ' | wc -l)
    grep -v ': T\.' "$WORK/$1.out" | grep 'FAIL ' || true
    echo "$1: $pass passed, $fail failed"
    if [ "$fail" -ne 0 ] || [ "$pass" -lt "$2" ]; then failed=$((failed + 1)); fi
}

emulate pins pins.fs 600 && tally pins 20
emulate pio pio.fs 900 IDLE=300 && tally pio 15

# the self-test, unattended, with its GPIO checks (GP4, GP5 and GP28 on pads too)
{ echo "FALSE CONSTANT ST-ASK"; echo "TRUE CONSTANT ST-GPIO"; cat "$ROOT/examples/selftest.fs"; } > "$WORK/selftest.fs"
if emulate selftest "$WORK/selftest.fs" 2400 IDLE=300 PADS=4,5,28,25,21,2,3; then
    grep -E "self-test: .* passed" "$WORK/selftest.out" | tail -1
    # the emulator does not model the processor's temperature sensor
    grep -E "^FAIL " "$WORK/selftest.out" | grep -v "CPU-TEMP" > "$WORK/st-fails" || true
    cat "$WORK/st-fails"
    if ! grep -Eq "self-test: [0-9]+ passed" "$WORK/selftest.out" || [ -s "$WORK/st-fails" ]; then
        failed=$((failed + 1))
    fi
fi

if [ "$failed" -ne 0 ]; then
    echo "emulator checks: $failed FAILED"
    exit 1
fi
echo "emulator checks: all passed"
