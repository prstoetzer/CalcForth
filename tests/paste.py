#!/usr/bin/env python3
"""Typing ahead into a busy console, through a pty as from a terminal.

A paste longer than the key queue, sent while a line is still running,
must arrive whole, and a Ctrl+C behind waiting input must still stop a
running loop at once.

    python3 tests/paste.py build/host32/calcforth
"""
import os, pty, re, select, sys, tempfile, time

BIN = os.path.realpath(sys.argv[1])
work = tempfile.mkdtemp()
os.environ["CALCFORTH_OPTIONS"] = os.path.join(work, "options")  # the standard settings
os.chdir(work)
pid, fd = pty.fork()
if pid == 0:
    os.execv(BIN, [BIN, "-q"])
out = b""
failed = 0


def pump(t):
    global out
    end = time.time() + t
    while time.time() < end:
        r, _, _ = select.select([fd], [], [], 0.02)
        if r:
            try:
                out += os.read(fd, 65536)
            except OSError:
                return


def wait_for(pat, t):
    end = time.time() + t
    while time.time() < end:
        if re.search(pat, out):
            return True
        pump(0.1)
    return False


def check(name, ok):
    global failed
    print(("PASS " if ok else "FAIL ") + name, flush=True)
    if not ok:
        failed += 1
        print(out[-800:].decode("latin-1"))


pump(1.0)

# 300 definitions (about 4 KB) behind a line that waits for a second
lines, cur = [], ""
for i in range(1, 301):
    w = f": PW{i} {i} ; "
    if len(cur) + len(w) > 70:
        lines.append(cur)
        cur = ""
    cur += w
lines.append(cur)
os.write(fd, ("1000 MS\r" + "\r".join(lines) + "\rPW1 PW150 PW300 + + .\r").encode())
check("a 4 KB paste while a line runs arrives whole", wait_for(rb"\+ \+ \. 451 ", 15))

out = b""
os.write(fd, b": SPIN BEGIN AGAIN ;\r")
wait_for(rb"SPIN BEGIN AGAIN ;\s+ok", 5)
os.write(fd, ("SPIN\r" + "\\ waiting\r" * 60).encode())
pump(0.5)  # the loop runs; 600 bytes wait behind it
os.write(fd, b"\x03" + b"88 .\r")
check("Ctrl+C behind waiting input stops the loop", wait_for(rb"user interrupt", 5) and wait_for(rb"88 \. 88 ", 5))

os.write(fd, b"BYE\r")
pump(0.5)
print("console paste checks:", "all passed" if not failed else f"{failed} failed")
sys.exit(1 if failed else 0)
