#!/usr/bin/env python3
"""Drive cf-net through a pty while acting as telnet and TCP clients on
the simulated network.  Prints a transcript and PASS/FAIL lines."""
import os, pty, re, select, socket, sys, threading, time

BIN = sys.argv[1]
pid, fd = pty.fork()
if pid == 0:
    os.execv(BIN, [BIN])

out = b""
results = []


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


def send(s, t=0.3):
    os.write(fd, s.encode("latin-1"))
    pump(t)


def wait_for(pat, t=10):
    end = time.time() + t
    while time.time() < end:
        if re.search(pat, out[-4000:]):
            return True
        pump(0.1)
    return False


def check(name, ok):
    results.append((name, ok))
    print(("PASS " if ok else "FAIL ") + name, flush=True)


class Telnet:
    def __init__(self, port=23):
        self.s = socket.create_connection(("10.77.0.2", port), timeout=5)
        self.buf = b""

    def read(self, t=1.0):
        self.s.settimeout(0.1)
        end = time.time() + t
        while time.time() < end:
            try:
                d = self.s.recv(4096)
                if not d:
                    break
                self.buf += d
            except socket.timeout:
                pass
        return self.buf

    def send(self, b):
        self.s.sendall(b)

    def close(self):
        self.s.close()


pump(1.0)
send("S\" CalcLab\" S\" forth2012\" WIFI-CONNECT THROW TELNET-ON\r", 2.0)
check("wifi + telnet on", wait_for(rb"TELNET-ON\s+ok"))

# --- telnet session without a password
t = Telnet()
d = t.read(1.0)
check("telnet negotiation sent", b"\xff\xfb\x01" in d and b"\xff\xfb\x03" in d)
check("telnet banner", b"Connected to CalcForth" in d)
t.send(b"\xff\xfd\x01\xff\xfd\x03")         # DO ECHO, DO SGA
t.send(b"2 3 + .\r\x00")                     # Enter as CR NUL
d = t.read(1.5)
check("remote command echoed and run", b"2 3 + . 5  ok" in d)
pump(0.5)
check("output also on the local console", b"2 3 + . 5  ok" in out)
send("7 6 * .\r", 0.8)
d = t.read(1.0)
check("local typing mirrored to telnet", b"7 6 * . 42  ok" in d)
t.send(b".WIFI\r\n")
d = t.read(1.5)
check(".WIFI over telnet", b"connected to CalcLab" in d)
# arrow keys from the remote end drive the line editor (history)
t.send(b"\x1b[A\x1b[A\r")
d = t.read(1.5)
check("history recall over telnet", d.count(b"connected to CalcLab") >= 2 or d.count(b"42  ok") >= 2)
# typing ahead: 5 KB pasted while a line runs waits its turn (TCP holds the
# rest back), and a Ctrl+C behind waiting input still stops a running loop
paste = "".join(f": TP{i} {i} ; " + ("\r" if i % 8 == 0 else "") for i in range(1, 401))
t.buf = b""
t.send(b"1000 MS\r" + paste.encode() + b"\rTP1 TP200 TP400 + + .\r")
d = t.read(10.0)
check("5 KB pasted over telnet while a line runs", b"+ + . 601 " in d)
t.send(b": SPIN BEGIN AGAIN ;\r")
t.read(1.0)
t.buf = b""
t.send(b"SPIN\r" + b"\\ waiting\r" * 60)
t.read(0.5)  # the loop runs; 600 bytes wait behind it
t.send(b"\x03" + b"77 .\r")
d = t.read(3.0)
check("Ctrl+C over telnet behind waiting input", b"user interrupt" in d and b"77 . 77 " in d)
if b"user interrupt" not in d:
    t.send(b"\x03")  # stop the loop anyway, so the checks below can run
    t.read(1.0)
t.close()
pump(1.0)

# --- a second client while busy is refused
t1 = Telnet()
t1.read(0.5)
t2 = Telnet()
d2 = t2.read(1.0)
check("second client refused", b"another telnet session" in d2)
t2.close()
t1.close()
pump(1.0)

# --- password
send("S\" sesame\" TELNET-PASSWORD\r", 0.5)
t = Telnet()
d = t.read(1.0)
check("password prompt", b"Password:" in d)
t.send(b"wrong\r\n")
d = t.read(1.0)
check("wrong password rejected", b"Wrong password" in d)
t.send(b"sesame\r\n")
d = t.read(1.0)
check("right password accepted", b"Connected to CalcForth" in d)
t.send(b"1 2 3 .S\r")
d = t.read(1.0)
check("command after login", b"<3> 1 2 3" in d)
t.send(b"2DROP DROP\r")
t.read(0.5)
t.close()
pump(1.0)

# --- a TCP server written in Forth
def client():
    time.sleep(1.0)
    c = socket.create_connection(("10.77.0.2", 8000), timeout=5)
    c.sendall(b"ping from python\r\n")
    data = b""
    c.settimeout(5)
    try:
        while True:
            x = c.recv(1024)
            if not x:
                break
            data += x
    except socket.timeout:
        pass
    client.data = data
client.data = b""
th = threading.Thread(target=client)
th.start()
send("8000 TCP-LISTEN THROW VALUE L  L TCP-ACCEPT THROW VALUE C\r", 2.5)
send("PAD 80 C READ-LINE THROW DROP PAD SWAP TYPE\r", 1.0)
send("S\" pong from forth\" C WRITE-LINE THROW C SOCKET-PEER . .IP C CLOSE-FILE THROW L CLOSE-FILE THROW\r", 1.5)
th.join(6)
check("server read the client's line", b"ping from python" in out)
check("client got the reply", client.data == b"pong from forth\r\n")
check("SOCKET-PEER reports the client", re.search(rb"\d+ 10\.77\.0\.1", out) is not None)

# --- WGET, CURL
send("WGET http://test.lan:8080/big big.bin\r", 3.0)
check("WGET saved the file", wait_for(rb"Saved 204800 bytes in big\.bin"))
send("CURL http://test.lan:8080/utf8\r", 2.0)
check("CURL maps UTF-8 to the console's characters", b'caf\xc3\xa9 "quoted" - dash ... \xc2\xb0C ? end' in out)
send("CURL https://test.lan:8443/missing\r", 2.0)
check("CURL shows the HTTP status", b"HTTP 404" in out)
send("WGET http://test.lan:8080/missing\r", 2.0)
check("WGET refuses an error page", b"HTTP status 404" in out)
send("TELNET-OFF WIFI-OFF .WIFI\r", 1.0)
check("WIFI-OFF", b"Wi-Fi: not connected" in out)
send("BYE\r", 1.0)
pump(0.5)
txt = re.sub(rb"\x1b\[[0-9;?]*[A-Za-z]", b"", out).decode("latin-1").replace("\r", "")
open("drive.log", "w").write(txt)
print("%d passed, %d failed" % (sum(ok for _, ok in results), sum(not ok for _, ok in results)))
sys.exit(1 if any(not ok for _, ok in results) else 0)
