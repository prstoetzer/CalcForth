#!/usr/bin/env python3
"""Check apps/lib/sftp.fs and SSH-EXEC against ssh_lab.py's SFTP server and
exec answer, on the host-net build:  sftp_check.py build/host-net/calcforth
(run.sh runs it in its work folder). Prints PASS/FAIL lines and a count."""
import os, shutil, subprocess, sys, threading, time
import ssh_lab

BIN = sys.argv[1]
HERE = os.getcwd()
REMOTE = os.path.join(HERE, 'sftp-remote')
LOCAL = os.path.join(HERE, 'sftp-local')
results = []


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


def lab(log, args):
    t = threading.Thread(target=ssh_lab.serve, args=(log, ssh_lab.options(args)), daemon=True)
    t.start()
    time.sleep(0.3)
    return t


def forth(body):
    with open('sftp.fs', 'w') as f:
        f.write('S" CalcLab" S" forth2012" WIFI-CONNECT THROW\nREQUIRE apps/lib/sftp.fs\n' + body + '\nBYE\n')
    out = subprocess.run([BIN, '-q', 'sftp.fs'], stdin=subprocess.DEVNULL, capture_output=True, timeout=180)
    return out.stdout.decode('latin-1').replace('\r', '')


shutil.rmtree(REMOTE, ignore_errors=True)
shutil.rmtree(LOCAL, ignore_errors=True)
os.makedirs(os.path.join(REMOTE, 'home/docs'))
os.makedirs(LOCAL)
big = bytes((i * 31 + i // 97) & 255 for i in range(70000))
with open(os.path.join(REMOTE, 'home/big.bin'), 'wb') as f:
    f.write(big)
with open(os.path.join(REMOTE, 'home/docs/readme.txt'), 'w') as f:
    f.write('made-up notes\n')
for i in range(9):
    open(os.path.join(REMOTE, 'home/docs/file%d.txt' % i), 'w').write('x' * i)
with open(os.path.join(LOCAL, 'up.bin'), 'wb') as f:
    f.write(big[::-1][:50000])

server = lab('sftp_lab.log', ['--port', '2223', '--sftp', REMOTE])
out = forth('''
S" 10.77.0.1" 2223 SFTP-CONNECT .( connect: ) . CR
.( key: ) SFTP-KEY TYPE CR
S" wrong" S" n0call" SFTP-LOGIN .( wrong: ) . CR
S" made-up pw" S" n0call" SFTP-LOGIN .( login: ) . CR
S" /home" SFTP-REALPATH .( realpath: ) . TYPE CR
: SHOW ( c-addr u size dir? -- )  ." entry" IF ."  dir" THEN SPACE . TYPE CR ;
S" /home/docs" ' SHOW SFTP-LIST .( list: ) . CR
S" /home/big.bin" S" %(local)s/big.bin" SFTP-GET .( get: ) . CR
S" %(local)s/up.bin" S" /home/docs/up.bin" SFTP-PUT .( put: ) . CR
S" /home/big.bin" SFTP-STAT .( stat: ) . . . CR
S" /home/docs" SFTP-STAT .( stat dir: ) . . . CR
S" /home/new" SFTP-MKDIR .( mkdir: ) . CR
S" /home/docs/readme.txt" S" /home/new/moved.txt" SFTP-RENAME .( rename: ) . CR
S" /home/docs/file0.txt" SFTP-RM .( rm: ) . CR
S" /home/nothere" S" %(local)s/x" SFTP-GET .( missing: ) . SFTP-STATUS . SFTP-STATUS$ TYPE CR
S" /../outside" SFTP-MKDIR .( outside: ) . SFTP-STATUS . CR
S" /home/new" SFTP-RMDIR .( rmdir full: ) . SFTP-STATUS . CR
SFTP-CLOSE .( closed) CR
''' % {'local': LOCAL})
server.join(15)
log = open('sftp_lab.log').read()
check('connect and log in', 'connect: 0' in out and 'wrong: -341' in out and 'login: 0' in out)
check('the host key', 'key: ssh-ed25519 SHA256:' in out)
check('the full path', 'realpath: 0 /home' in out)
names = [l for l in out.split('\n') if l.startswith('entry')]
check('a folder of 10, three at a time', len(names) == 10 and 'entry 14 readme.txt' in out and 'entry 8 file8.txt' in out)
check('a file fetched, 70000 bytes', 'get: 0' in out and open(os.path.join(LOCAL, 'big.bin'), 'rb').read() == big)
check('a file sent, 50000 bytes', 'put: 0' in out and
      open(os.path.join(REMOTE, 'home/docs/up.bin'), 'rb').read() == big[::-1][:50000])
check('stat', 'stat: 0 0 70000' in out and 'stat dir: 0 -1 ' in out)
check('mkdir, rename, rm', 'mkdir: 0' in out and 'rename: 0' in out and 'rm: 0' in out and
      os.path.exists(os.path.join(REMOTE, 'home/new/moved.txt')) and
      not os.path.exists(os.path.join(REMOTE, 'home/docs/file0.txt')))
check('a missing file: the reason', 'missing: -1020 2 no such file' in out and not os.path.exists(os.path.join(LOCAL, 'x')))
check('outside the server\'s folder: refused', 'outside: -1020 3' in out)
check('a folder with things in it stays', 'rmdir full: -1020 4' in out)
check('closed', 'closed' in out and 'sftp done' in log)
if not all(results):
    print(out)
    print(log)

server = lab('exec_lab.log', ['--port', '2224'])
out = forth('''
CREATE BUF 200 ALLOT
S" 10.77.0.1" 2224 SSH-OPEN THROW VALUE SH
S" made-up pw" S" n0call" SH SSH-LOGIN .( login: ) . CR
S" uname -a" SH SSH-EXEC .( exec: ) . CR
BUF 200 SH READ-FILE .( read: ) . BUF SWAP TYPE
SH CLOSE-FILE DROP
''')
server.join(15)
check('SSH-EXEC: a command and its output', 'exec: 0' in out and 'ran: uname -a' in out)
if not results[-1]:
    print(out)
    print(open('exec_lab.log').read())
print('%d passed, %d failed' % (results.count(True), results.count(False)))
