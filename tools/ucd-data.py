#!/usr/bin/env python3
"""Make apps/lib/ucd.dat, the Unicode data the CalcForth character maps use:
character names, the blocks, and the ranges whose names are made from the
code point (CJK ideographs, Hangul syllables and a few more).

Names come from Python's unicodedata (its version of Unicode); blocks from
Blocks.txt, which Perl carries (unicore/Blocks.txt) or unicode.org gives.
Control characters get their usual names (aliases), such as NULL.

To keep the file small, names are kept for the Basic Multilingual Plane and
for the symbol, emoji and mathematical blocks of the other planes; a
character elsewhere shows its block but not its name.

usage: ucd-data.py Blocks.txt apps/lib/ucd.dat

The file, all numbers little-endian:
  0  "CFU1"
  4  u32 number of words W       8  u32 where the word offsets are (u24 each)
  12 u32 where the words are (a length byte, then the letters)
  16 u32 number of blocks        20 u32 where the blocks are
         (u24 first, u24 last, a length byte, the name)
  24 u32 number of names         28 u32 number of index entries
  32 u32 where the index is      (every 64th name: u24 code point of the
         name before it, u32 where that name's record is)
  36 u32 where the name records are: a step from the code point before
         (one byte; 255 then a u24 code point for a bigger step), a count
         of words, then each word's number (one byte below 128, else two
         bytes, the first with its top bit set)
  40 u32 number of made-up ranges  44 u32 where they are
         (u24 first, u24 last, a byte: 1 CJK unified ideograph, 2 CJK
         compatibility ideograph, 3 Hangul syllable, 4 Tangut ideograph,
         5 Khitan small script character, 6 Nushu character)
  48 u32 the Unicode version: major * 256 + minor
"""
import re
import struct
import sys
import unicodedata

CONTROLS = {
    0x00: "NULL", 0x01: "START OF HEADING", 0x02: "START OF TEXT", 0x03: "END OF TEXT",
    0x04: "END OF TRANSMISSION", 0x05: "ENQUIRY", 0x06: "ACKNOWLEDGE", 0x07: "ALERT",
    0x08: "BACKSPACE", 0x09: "CHARACTER TABULATION", 0x0A: "LINE FEED",
    0x0B: "LINE TABULATION", 0x0C: "FORM FEED", 0x0D: "CARRIAGE RETURN", 0x0E: "SHIFT OUT",
    0x0F: "SHIFT IN", 0x10: "DATA LINK ESCAPE", 0x11: "DEVICE CONTROL ONE",
    0x12: "DEVICE CONTROL TWO", 0x13: "DEVICE CONTROL THREE", 0x14: "DEVICE CONTROL FOUR",
    0x15: "NEGATIVE ACKNOWLEDGE", 0x16: "SYNCHRONOUS IDLE", 0x17: "END OF TRANSMISSION BLOCK",
    0x18: "CANCEL", 0x19: "END OF MEDIUM", 0x1A: "SUBSTITUTE", 0x1B: "ESCAPE",
    0x1C: "INFORMATION SEPARATOR FOUR", 0x1D: "INFORMATION SEPARATOR THREE",
    0x1E: "INFORMATION SEPARATOR TWO", 0x1F: "INFORMATION SEPARATOR ONE", 0x7F: "DELETE",
    0x80: "PADDING CHARACTER", 0x81: "HIGH OCTET PRESET", 0x82: "BREAK PERMITTED HERE",
    0x83: "NO BREAK HERE", 0x84: "INDEX", 0x85: "NEXT LINE", 0x86: "START OF SELECTED AREA",
    0x87: "END OF SELECTED AREA", 0x88: "CHARACTER TABULATION SET",
    0x89: "CHARACTER TABULATION WITH JUSTIFICATION", 0x8A: "LINE TABULATION SET",
    0x8B: "PARTIAL LINE FORWARD", 0x8C: "PARTIAL LINE BACKWARD", 0x8D: "REVERSE LINE FEED",
    0x8E: "SINGLE SHIFT TWO", 0x8F: "SINGLE SHIFT THREE", 0x90: "DEVICE CONTROL STRING",
    0x91: "PRIVATE USE ONE", 0x92: "PRIVATE USE TWO", 0x93: "SET TRANSMIT STATE",
    0x94: "CANCEL CHARACTER", 0x95: "MESSAGE WAITING", 0x96: "START OF GUARDED AREA",
    0x97: "END OF GUARDED AREA", 0x98: "START OF STRING",
    0x99: "SINGLE GRAPHIC CHARACTER INTRODUCER", 0x9A: "SINGLE CHARACTER INTRODUCER",
    0x9B: "CONTROL SEQUENCE INTRODUCER", 0x9C: "STRING TERMINATOR",
    0x9D: "OPERATING SYSTEM COMMAND", 0x9E: "PRIVACY MESSAGE",
    0x9F: "APPLICATION PROGRAM COMMAND",
}

MADE_UP = [("CJK UNIFIED IDEOGRAPH-", 1), ("CJK COMPATIBILITY IDEOGRAPH-", 2),
           ("HANGUL SYLLABLE ", 3), ("TANGUT IDEOGRAPH-", 4),
           ("KHITAN SMALL SCRIPT CHARACTER-", 5), ("NUSHU CHARACTER-", 6)]

# Blocks of the other planes whose names are kept
KEEP = re.compile(r"Symbol|Emoticon|Pictograph|Transport|Mathematical|Musical|Playing Cards|"
                  r"Mahjong|Domino|Chess|Enclosed|Arrows|Geometric|Legacy Computing|"
                  r"Alchemical|Dingbat|Counting Rod|Tags|Variation Selectors")

# Blocks newer than some copies of Blocks.txt
EXTRA_BLOCKS = [(0x2EBF0, 0x2EE5F, "CJK Unified Ideographs Extension I")]


def u24(n):
    return struct.pack("<I", n)[:3]


def main(blocks_txt, out):
    blocks = []
    for line in open(blocks_txt, encoding="utf-8"):
        m = re.match(r"([0-9A-F]+)\.\.([0-9A-F]+); (.*)", line.strip())
        if m:
            blocks.append((int(m[1], 16), int(m[2], 16), m[3]))
    have = {b[0] for b in blocks}
    blocks += [b for b in EXTRA_BLOCKS if b[0] not in have]
    blocks.sort()

    def block_of(cp):
        for a, b, n in blocks:
            if a <= cp <= b:
                return n
        return None

    names = []
    ranges = []
    for cp in range(0x110000):
        nm = CONTROLS.get(cp)
        if nm is None:
            try:
                nm = unicodedata.name(chr(cp))
            except ValueError:
                continue
        kind = next((k for p, k in MADE_UP if nm.startswith(p)), 0)
        if kind:
            if ranges and ranges[-1][2] == kind and ranges[-1][1] == cp - 1:
                ranges[-1][1] = cp
            else:
                ranges.append([cp, cp, kind])
            continue
        if cp >= 0x10000 and not KEEP.search(block_of(cp) or ""):
            continue
        names.append((cp, nm))

    # words, the commonest first so that most take one byte
    count = {}
    for _, nm in names:
        for w in nm.split():
            count[w] = count.get(w, 0) + 1
    words = sorted(count, key=lambda w: (-count[w], w))
    number = {w: i for i, w in enumerate(words)}
    assert len(words) < 32768

    word_bytes = bytearray()
    word_offsets = []
    records = bytearray()
    index = []
    prev = 0
    for i, (cp, nm) in enumerate(names):
        if i % 64 == 0:
            index.append((prev, len(records)))
        step = cp - prev
        records += bytes([step]) if step < 255 else bytes([255]) + u24(cp)
        ws = nm.split()
        records.append(len(ws))
        for w in ws:
            n = number[w]
            records += bytes([n]) if n < 128 else bytes([0x80 | (n >> 8), n & 255])
        prev = cp

    head = 52
    p_offsets = head
    p_words = p_offsets + 3 * len(words)
    for w in words:
        word_offsets.append(p_words + len(word_bytes))
        b = w.encode("ascii")
        word_bytes += bytes([len(b)]) + b
    p_blocks = p_words + len(word_bytes)
    block_bytes = bytearray()
    for a, b, n in blocks:
        nb = n.encode("ascii")
        block_bytes += u24(a) + u24(b) + bytes([len(nb)]) + nb
    p_index = p_blocks + len(block_bytes)
    index_bytes = bytearray()
    p_records = p_index + 7 * len(index)
    for pc, off in index:
        index_bytes += u24(pc) + struct.pack("<I", p_records + off)
    p_ranges = p_records + len(records)
    range_bytes = bytearray()
    for a, b, k in ranges:
        range_bytes += u24(a) + u24(b) + bytes([k])
    major, minor = (int(x) for x in unicodedata.unidata_version.split(".")[:2])

    header = b"CFU1" + struct.pack("<12I", len(words), p_offsets, p_words, len(blocks), p_blocks,
                                   len(names), len(index), p_index, p_records, len(ranges),
                                   p_ranges, major * 256 + minor)
    assert len(header) == head
    data = (header + b"".join(u24(o) for o in word_offsets) + word_bytes + block_bytes
            + index_bytes + records + range_bytes)
    with open(out, "wb") as f:
        f.write(data)
    print(f"{out}: {len(data)} bytes, {len(names)} names, {len(words)} words, "
          f"{len(blocks)} blocks, {len(ranges)} made-up ranges, Unicode {unicodedata.unidata_version}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
