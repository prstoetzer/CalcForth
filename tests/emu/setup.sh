#!/bin/sh
# Install rp2040js (the version the checks were written for), fetch the
# RP2040's boot ROM from rp2040js's repository, and patch the emulator.
set -e
cd "$(dirname "$(realpath "$0")")"
[ -d node_modules/rp2040js ] || npm install --no-audit --no-fund --silent
[ -s bootrom.ts ] || curl -fsSL -o bootrom.ts https://raw.githubusercontent.com/wokwi/rp2040js/v1.4.3/demo/bootrom.ts
python3 -I patch.py .
