"""Lose the access point while connected, bring it back, and check that
CalcForth rejoins by itself (host-net build only)."""
import os, pty, re, select, sys, time
BIN = sys.argv[1]
DROP = "/tmp/calcforth-drop-link"
if os.path.exists(DROP): os.remove(DROP)
pid, fd = pty.fork()
if pid == 0:
    os.execv(BIN, [BIN])
out = b""
def pump(t):
    global out
    end = time.time() + t
    while time.time() < end:
        r, _, _ = select.select([fd], [], [], 0.02)
        if r:
            try: out += os.read(fd, 65536)
            except OSError: return
def send(s, t=0.5):
    os.write(fd, s.encode()); pump(t)
pump(1)
send('S" CalcLab" S" forth2012" WIFI-CONNECT . WIFI-STATUS .\r', 1.5)
open(DROP, "w").close()
send('100 MS WIFI-STATUS .\r', 1.0)          # link lost
time.sleep(1)
send('WIFI-STATUS .\r', 0.5)
os.remove(DROP)                               # access point is back
send('30000 WIFI-WAIT . WIFI-STATUS .\r', 26)  # rejoined within REJOIN_US + join time
send('BYE\r', 0.5)
txt = re.sub(rb"\x1b\[[0-9;?]*[A-Za-z]", b"", out).decode("latin-1").replace("\r", "")
print(txt[-400:])
ok = "WIFI-STATUS . 0 3" in txt and "100 MS WIFI-STATUS . 0" in txt and "WIFI-WAIT . WIFI-STATUS . -1 3" in txt
print("rejoin " + ("PASS" if ok else "FAIL"))
