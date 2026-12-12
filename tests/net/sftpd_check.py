#!/usr/bin/env python3
"""The PicoCalc as an SFTP server (src/net/ssh.c's server, in Share files),
against OpenSSH's own sftp and scp, on the host-net build:
    sftpd_check.py build/host-net/calcforth   (run.sh runs it, in its work folder)
Prints PASS/FAIL lines and a count."""
import hashlib, os, re, shutil, socket, subprocess, sys, time

BIN = os.path.realpath(sys.argv[1])
HERE = os.getcwd()
CARD = os.path.join(HERE, 'sftpd-card')
HOST, PORT, PIN = '10.77.0.2', 2222, '4711'
results = []


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


def ssh_env(pin):
    with open('askpass.sh', 'w') as f:
        f.write('#!/bin/sh\necho "%s"\n' % pin)
    os.chmod('askpass.sh', 0o700)
    return dict(os.environ, SSH_ASKPASS=os.path.join(HERE, 'askpass.sh'), SSH_ASKPASS_REQUIRE='force', DISPLAY=':0')


OPTS = ['-o', 'StrictHostKeyChecking=accept-new', '-o', 'UserKnownHostsFile=' + os.path.join(HERE, 'sftpd_known'),
        '-o', 'PubkeyAuthentication=no', '-o', 'PreferredAuthentications=password,keyboard-interactive',
        '-o', 'NumberOfPasswordPrompts=1', '-o', 'BatchMode=no', '-o', 'ConnectTimeout=20']


def sftp(batch, pin=PIN):
    with open('batch.txt', 'w') as f:
        f.write(batch)
    r = subprocess.run(['setsid', 'sftp'] + OPTS + ['-P', str(PORT), '-b', 'batch.txt', 'pico@' + HOST],
                       env=ssh_env(pin), capture_output=True, text=True, timeout=180, stdin=subprocess.DEVNULL)
    return r.returncode, r.stdout + r.stderr


shutil.rmtree(CARD, ignore_errors=True)
os.makedirs(os.path.join(CARD, 'forth'))
if os.path.exists('sftpd_known'):
    os.remove('sftpd_known')
small = b'made-up file\n' * 300
big = bytes((i * 13 + i // 251) & 255 for i in range(300000))
open('small.bin', 'wb').write(small)
open('big.bin', 'wb').write(big)
with open('sftpd.fs', 'w') as f:
    f.write('S" CalcLab" S" forth2012" WIFI-CONNECT THROW\nINCLUDE apps/net/share.fs\n'
            'S" %s" SHARE-ROOT PLACE  S" %s" SHARE-PIN  8091 TO SHARE-PORT  %d TO SFTP-PORT\nSHARE\n'
            % (CARD, PIN, PORT))
log = open('sftpd-forth.out', 'w')
proc = subprocess.Popen([BIN, '-q', 'sftpd.fs'], stdin=subprocess.DEVNULL, stdout=log, stderr=log)
try:
    for _ in range(100):
        try:
            socket.create_connection((HOST, PORT), timeout=1).close()
            break
        except OSError:
            time.sleep(0.2)
    time.sleep(0.5)
    rc, out = sftp('pwd\nls -la /\nmkdir /docs\nput small.bin /docs/small.bin\nput big.bin /docs/big.bin\n'
                   'get /docs/big.bin back.bin\nrename /docs/small.bin /docs/renamed.bin\nls -l /docs\n'
                   'rm /docs/renamed.bin\n-get /forth/ssh_host_key stolen.bin\n-rmdir /docs\ncd /docs\npwd\nbye\n')
    check('an sftp session ends well', rc == 0)
    check('pwd: the top of the card', 'Remote working directory: /' in out)
    check('a folder made, files sent', os.path.isdir(os.path.join(CARD, 'docs')) and
          open(os.path.join(CARD, 'docs/big.bin'), 'rb').read() == big)
    check('300 KB fetched back the same', os.path.exists('back.bin') and open('back.bin', 'rb').read() == big)
    check('renamed and deleted', not os.path.exists(os.path.join(CARD, 'docs/small.bin')) and
          not os.path.exists(os.path.join(CARD, 'docs/renamed.bin')) and 'renamed.bin' in out)
    check('ls -l shows sizes', re.search(r'-rw-r--r--.*300000.*big\.bin', out) is not None)
    check('the host key is not handed out', not os.path.exists('stolen.bin') and
          os.path.exists(os.path.join(CARD, 'forth/ssh_host_key')))
    check('a folder with a file in it stays', os.path.isdir(os.path.join(CARD, 'docs')))
    check('cd and pwd', 'Remote working directory: /docs' in out)
    if not all(results):
        print(out)
    r = subprocess.run(['setsid', 'scp'] + OPTS + ['-P', str(PORT), 'small.bin', 'pico@%s:/docs/by-scp.bin' % HOST],
                       env=ssh_env(PIN), capture_output=True, text=True, timeout=120, stdin=subprocess.DEVNULL)
    check('scp sends a file', r.returncode == 0 and open(os.path.join(CARD, 'docs/by-scp.bin'), 'rb').read() == small)
    rc, out = sftp('ls /\nbye\n', pin='wrong')
    check('the wrong password is refused', rc != 0 and 'Permission denied' in out)
    rc, out = sftp('ls /\nbye\n')
    check('and the right one works after it', rc == 0)
finally:
    proc.kill()
    proc.wait()
    log.close()
fp = subprocess.run(['ssh-keygen', '-lf', 'sftpd_known'], capture_output=True, text=True).stdout
out = subprocess.run([BIN, '-q', '-e', 'S" %s/forth/ssh_host_key" SFTPD-KEY . SFTPD-FINGERPRINT TYPE CR BYE' % CARD],
                     stdin=subprocess.DEVNULL, capture_output=True, text=True, timeout=60).stdout
mine = re.search(r'SHA256:\S+', out)
check('the fingerprint the screen shows is the one sftp kept', mine is not None and mine.group(0) in fp and
      'ecdsa-sha2-nistp256' in out)
print('%d passed, %d failed' % (results.count(True), results.count(False)))
