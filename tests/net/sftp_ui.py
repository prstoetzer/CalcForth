#!/usr/bin/env python3
"""The SFTP program (apps/net/sftp.fs), driven with keys through a pty on
the host-net build, against ssh_lab.py's SFTP server: connect, trust the
key, log in, open a folder, fetch a file, send it back under another
folder, make a folder, and leave.

    python3 sftp_ui.py build/host-net/calcforth   (run.sh runs it, in its work folder)
"""
import os, pty, select, shutil, signal, sys, threading, time, tty
import ssh_lab

BIN = os.path.realpath(sys.argv[1])
HERE = os.getcwd()
REMOTE = os.path.join(HERE, 'ui-remote')
FETCHED = os.path.join(HERE, 'ui-fetched')
results = []


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


shutil.rmtree(REMOTE, ignore_errors=True)
shutil.rmtree(FETCHED, ignore_errors=True)
os.makedirs(os.path.join(REMOTE, 'home/docs'))
data = bytes(range(256)) * 40
with open(os.path.join(REMOTE, 'home/big.bin'), 'wb') as f:
    f.write(data)
with open('apps/net/sftp.cfg', 'w') as f:
    f.write('10.77.0.1|2225|n0call|%s\n' % FETCHED)
if os.path.exists('apps/net/known_hosts'):
    os.remove('apps/net/known_hosts')
with open('sftp-ui.fs', 'w') as f:
    f.write('S" CalcLab" S" forth2012" WIFI-CONNECT THROW\nREQUIRE apps/lib/require.fs\n'
            'INCLUDE apps/net/sftp.fs\nSFTP\n')
server = threading.Thread(target=ssh_lab.serve, args=('sftp_ui_lab.log', ssh_lab.options(
    ['--port', '2225', '--sftp', REMOTE])), daemon=True)
server.start()
time.sleep(0.3)

pid, fd = pty.fork()
if pid == 0:
    os.execv(BIN, [BIN, '-q', '-i', '-s', os.path.join(HERE, 'sftp-ui.png'), 'sftp-ui.fs'])
tty.setraw(fd)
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


def send(s, t=0.6):
    os.write(fd, s)
    pump(t)


DOWN, END, ESC, ENTER = b'\x1b[B', b'\x1b[F', b'\x1b', b'\r'
pump(4)
send(ENTER)          # the computer, as kept
send(ENTER)          # the port
send(ENTER, 3)       # the user: connects, a new key
send(b'y', 2)        # trust it
send(b'made-up pw' + ENTER, 4)   # logs in, lists the top
send(ENTER, 2)       # into home
send(DOWN, 0.5)      # big.bin, after the docs folder
send(ENTER, 3)       # fetched
check('a file fetched into the card\'s folder', open(os.path.join(FETCHED, 'big.bin'), 'rb').read() == data
      if os.path.exists(os.path.join(FETCHED, 'big.bin')) else False)
send(b'\x1b[A', 0.5)  # up to docs
send(ENTER, 2)       # into docs
send(b'p', 2)        # send: the file browser, in the card's folder
send(END, 0.5)
send(ENTER, 3)       # big.bin goes to home/docs
check('a file sent into a folder there', open(os.path.join(REMOTE, 'home/docs/big.bin'), 'rb').read() == data
      if os.path.exists(os.path.join(REMOTE, 'home/docs/big.bin')) else False)
send(b'n', 1)
send(b'made' + ENTER, 2)
check('a folder made', os.path.isdir(os.path.join(REMOTE, 'home/docs/made')))
os.kill(pid, signal.SIGUSR1)
pump(0.5)
send(ESC, 2)         # ends
send(b'6 7 * .\r', 1)
text = out.decode('latin-1')
check('the key is kept in known_hosts', '[10.77.0.1]:2225 ssh-ed25519 SHA256:' in open('apps/net/known_hosts').read())
check('nothing went wrong, and the prompt is back', ' ? ' not in text and '42' in text[-300:])
server.join(10)
try:
    os.kill(pid, signal.SIGTERM)
except OSError:
    pass
if not all(results):
    print(text[-2000:])
    print(open('sftp_ui_lab.log').read())
print('%d passed, %d failed' % (results.count(True), results.count(False)))
