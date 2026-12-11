#!/usr/bin/env python3
"""Check CalcForth's SSH client against ssh_lab.py in each of its kinds:
the host keys, key exchanges, ciphers and MACs it offers, and logging in by
password or keyboard-interactive.  For each, ssh.fs connects, logs in (first
with a wrong password), opens a shell, sends lines, resizes the window, takes
20000 bytes through the flow control, goes through a key exchange the server
starts, and closes.   ssh_check.py build/host-net/calcforth
Prints PASS/FAIL lines and a count."""
import os, re, subprocess, sys, threading, time
import ssh_lab

BIN = sys.argv[1]
KINDS = [
    ('Ed25519, curve25519, AES-128-GCM, strict', []),
    ('ECDSA, ECDH P-256, AES-256-CTR, HMAC-SHA-256 ETM',
     ['--key', 'ecdsa', '--kex', 'ecdh-sha2-nistp256', '--cipher', 'aes256-ctr', '--mac', 'hmac-sha2-256-etm@openssh.com']),
    ('RSA SHA-512, curve25519@libssh.org, AES-128-CTR, HMAC-SHA-256, not strict',
     ['--key', 'rsa', '--kex', 'curve25519-sha256@libssh.org', '--cipher', 'aes128-ctr', '--mac', 'hmac-sha2-256', '--no-strict']),
    ('RSA SHA-256 only', ['--key', 'rsa', '--hostalg', 'rsa-sha2-256', '--cipher', 'aes128-gcm@openssh.com']),
    ('keyboard-interactive, AES-256-GCM', ['--kbd', '--cipher', 'aes256-gcm@openssh.com']),
]
results = []


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


for i, (name, args) in enumerate(KINDS):
    log = 'ssh_lab%d.log' % i
    server = threading.Thread(target=ssh_lab.serve, args=(log, ssh_lab.options(args)), daemon=True)
    server.start()
    time.sleep(0.2)
    out = subprocess.run([BIN, '-q', 'ssh.fs'], stdin=subprocess.DEVNULL, capture_output=True, timeout=120).stdout
    out = out.decode('latin-1').replace('\r', '')
    server.join(10)
    text = open(log).read()
    fp = re.search(r'fingerprint (\S+)', text)
    ok = (fp is not None and ('key: ' in out and fp.group(1) in out) and 'open: 0' in out and
          'wrong password: -341' in out and 'right password: 0' in out and 'shell: 0' in out and
          'you typed: hello' in out and 'big: 19510' in out and 'new keys' in out and
          'you typed: echo after the new keys' in out and 'at the end: -1' in out and 'close: 0' in out and
          'window change 40 20' in text and text.count('keys in use') == 2 and 'client closed the channel' in text)
    check(name, ok)
    if not ok:
        print(out[-1500:])
        print(text)
print('%d passed, %d failed' % (results.count(True), results.count(False)))
