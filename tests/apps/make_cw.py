#!/usr/bin/env python3
"""A made-up signal for tests/apps/scope.fs: Morse at 20 words a minute, a
700 Hz tone keyed on and off at 8,000 samples a second, as the 12-bit
samples ADC-CAPTURE gives (16-bit little-endian, round 2048), with a
little noise. The host build reads it through CALCFORTH_ADC_FILE.
    python3 tests/apps/make_cw.py FILE "TEXT" [WPM] """
import math, random, struct, sys

MORSE = {'A': '.-', 'B': '-...', 'C': '-.-.', 'D': '-..', 'E': '.', 'F': '..-.', 'G': '--.', 'H': '....',
         'I': '..', 'J': '.---', 'K': '-.-', 'L': '.-..', 'M': '--', 'N': '-.', 'O': '---', 'P': '.--.',
         'Q': '--.-', 'R': '.-.', 'S': '...', 'T': '-', 'U': '..-', 'V': '...-', 'W': '.--', 'X': '-..-',
         'Y': '-.--', 'Z': '--..', '0': '-----', '1': '.----', '2': '..---', '3': '...--', '4': '....-',
         '5': '.....', '6': '-....', '7': '--...', '8': '---..', '9': '----.', '/': '-..-.', '?': '..--..'}
WPM = int(sys.argv[3]) if len(sys.argv) > 3 else 20
RATE, TONE, DIT = 8000, 700, int(8000 * 1.2 / WPM)         # at 20 wpm a dit is 60 ms
random.seed(7)
keyed = [0] * (DIT * 10)                                  # quiet first
for word in sys.argv[2].split():
    for ch in word:
        for el in MORSE[ch]:
            keyed += [1] * (DIT if el == '.' else 3 * DIT) + [0] * DIT
        keyed += [0] * (2 * DIT)                          # three dits after a character
    keyed += [0] * (4 * DIT)                              # seven after a word
keyed += [0] * (DIT * 20)
with open(sys.argv[1], 'wb') as f:
    for i, k in enumerate(keyed):
        v = 2048 + (900 * math.sin(2 * math.pi * TONE * i / RATE) if k else 0) + random.gauss(0, 40)
        f.write(struct.pack('<H', max(0, min(4095, int(v)))))
print(len(keyed) // (RATE // 100), 'blocks of 10 ms')
