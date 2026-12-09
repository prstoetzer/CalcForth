#!/bin/sh
# Build CalcForth UF2 images for the Pico (RP2040), Pico 2 (RP2350) and
# Pico 2 W (RP2350 with Wi-Fi).  Requires the Raspberry Pi Pico SDK (2.x)
# with its tinyusb, cyw43-driver, lwip and mbedtls submodules, and an
# arm-none-eabi GCC toolchain.  Set PICO_SDK_PATH.
set -e
: "${PICO_SDK_PATH:?set PICO_SDK_PATH to your pico-sdk checkout}"
for board in pico pico2 pico2_w; do
    dir=build/$(echo $board | tr -d _)
    cmake -S . -B $dir -DPICO_BOARD=$board -DCMAKE_BUILD_TYPE=Release
    cmake --build $dir -j"$(nproc 2>/dev/null || echo 4)"
done
mkdir -p dist
cp build/pico/calcforth-pico.uf2 build/pico2/calcforth-pico2.uf2 build/pico2w/calcforth-pico2w.uf2 dist/
ls -l dist
