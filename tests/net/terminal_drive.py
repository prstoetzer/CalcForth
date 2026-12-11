#!/usr/bin/env python3
"""Check the Terminal app (apps/net/terminal.fs) against telnet_lab.py's and
ssh_lab.py's scripted servers: drive the host-net build through a pty, then
read what the servers were sent.  Run from a folder holding apps/
(tests/net/run.sh copies it).  Prints PASS/FAIL lines and a count."""
import os, pty, re, select, sys, threading, time
import ssh_lab, telnet_lab

BIN = sys.argv[1]
LOGPATH = 'telnet_lab.log'
with open('apps/net/terminal.cfg', 'w') as f:
    f.write('Lab|10.77.0.1|2323|telnet|vt100|1|\nLab SSH|10.77.0.1|2222|ssh|vt100|1|n0call\n')
if os.path.exists('apps/net/known_hosts'):
    os.remove('apps/net/known_hosts')
server = threading.Thread(target=telnet_lab.serve, args=(LOGPATH,), daemon=True)
server.start()
ssh_server = threading.Thread(target=ssh_lab.serve, args=('ssh_app.log', ssh_lab.options([])), daemon=True)
ssh_server.start()
pid, fd = pty.fork()
if pid == 0:
    os.execv(BIN, [BIN, '-q', '-i'])
out = b''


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


def send(s, t=0.4):
    os.write(fd, s)
    pump(t)


pump(1)
send(b'S" CalcLab" S" forth2012" WIFI-CONNECT THROW\r', 4)
send(b'INCLUDE apps/net/terminal.fs\r', 2)
send(b'TERMINAL\r', 1.5)
send(b'\r', 6)                       # connect to Lab
send(b'hello', 0.5)
send(b'\x1b[D', 0.5)                 # Left
send(b'X\r', 1.5)
send(b'quit\r', 3)
send(b' ', 1)                        # past "The connection has closed"
send(b'\x1b[B', 0.5)                 # the SSH connection
send(b'\r', 6)
send(b'y', 2)                        # trust its key
send(b'made-up pw\r', 5)
send(b'hello\r', 1.5)
send(b'quit\r', 3)
send(b' ', 1)
send(b'\x1b', 1)                     # leave Terminal
server.join(5)
ssh_server.join(5)
os.kill(pid, 15)
log = open(LOGPATH).read()
if '-v' in sys.argv:
    print(out.decode('latin-1')[-3000:])
results = []


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


check('options agreed', 'options DO 3 WILL 24 WILL 31 DO 1' in log)
check('terminal type', 'ttype XTERM' in log)
check('window size', 'size (53, 26)' in log)
check('cursor position report', "cursor report b'\\x1b[22;1R'" in log)
check('keys, with an arrow key', "line b'hello\\x1b[DX'" in log)
check('the server closed', 'done' in log)
slog = open('ssh_app.log').read()
fp = re.search(r'fingerprint (\S+)', slog)
known = open('apps/net/known_hosts').read() if os.path.exists('apps/net/known_hosts') else ''
check('SSH: the key trusted and kept', fp is not None and ('[10.77.0.1]:2222 ssh-ed25519 ' + fp.group(1)) in known)
check('SSH: logged in, with a pty', 'password try 1 right' in slog and 'pty xterm 53 26' in slog)
check('SSH: a line typed, and the end', "line b'hello'" in slog and 'client closed the channel' in slog)
print('%d passed, %d failed' % (results.count(True), results.count(False)))
