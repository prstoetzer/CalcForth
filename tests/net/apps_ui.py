#!/usr/bin/env python3
"""The AI chat, MQTT and Send mail programs, driven with keys through a
pty on the host-net build against servers.py: each asks, publishes or
sends, and the servers' log shows it came.
    python3 apps_ui.py build/host-net/calcforth   (run.sh runs it, in its work folder)"""
import os, pty, select, signal, sys, time, tty

BIN = os.path.realpath(sys.argv[1])
results = []


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


def log():
    return open('servers.log').read()


def run(word, keys):
    with open('ui.fs', 'w') as f:
        f.write('S" CalcLab" S" forth2012" WIFI-CONNECT THROW\nREQUIRE apps/lib/require.fs\n'
                'INCLUDE apps/net/%s.fs\n%s\n' % (word.lower(), word))
    pid, fd = pty.fork()
    if pid == 0:
        os.execv(BIN, [BIN, '-q', '-i', 'ui.fs'])
    tty.setraw(fd)
    out = b''

    def pump(t):
        nonlocal out
        end = time.time() + t
        while time.time() < end:
            r, _, _ = select.select([fd], [], [], 0.02)
            if r:
                try:
                    out += os.read(fd, 65536)
                except OSError:
                    return
    pump(3)
    for k, t in keys:
        os.write(fd, k)
        pump(t)
    os.write(fd, b'6 7 * .\r')
    pump(1)
    try:
        os.kill(pid, signal.SIGTERM)
    except OSError:
        pass
    return out.decode('latin-1')


with open('apps/net/chat.cfg', 'w') as f:
    f.write('http://test.lan:8080/v1/chat/completions\nmade-up-model\nsk-made-up\nBe brief.\n')
out = run('CHAT', [(b'\r', 1), (b'Hello from the app\r', 3), (b'\r', 1), (b'and again\r', 3), (b'\x1b', 1.5)])
check('AI chat: two questions, the second with the first and its answer',
      "CHAT /v1/chat/completions made-up-model 2 'Hello from the app'" in log() and
      "made-up-model 4 'and again'" in log())
check('AI chat ends, and the prompt is back', ' ? ' not in out and '42' in out[-200:])

with open('apps/net/mqtt.cfg', 'w') as f:
    f.write('test.lan|1883|picocalc-ui|lab/#|||0\n')
out = run('MQTT', [(b'p', 1), (b'lab/ui\r', 1), (b'from the app\r', 2), (b'\x1b', 1.5)])
check('MQTT: connects, hears lab/#, publishes', 'MQTT subscribe lab/#' in log() and 'MQTT publish lab/ui 12' in log())
check('MQTT ends, and the prompt is back', ' ? ' not in out and '42' in out[-200:])

with open('apps/net/mail.cfg', 'w') as f:
    f.write('test.lan|465|n0call|picocalc@test.lan|you@test.lan\n')
with open('apps/net/mail-draft.txt', 'w') as f:
    f.write('A draft, sent from the program.\n')
before = len([n for n in os.listdir('.') if n.startswith('mail-') and n.endswith('.eml')])
out = run('MAIL', [(b'd', 1), (b'made-up pw\r', 4), (b' ', 1), (b'\x1b', 1.5)])
mails = sorted((n for n in os.listdir('.') if n.startswith('mail-') and n.endswith('.eml')), key=os.path.getmtime)
check('Send mail: the draft goes', len(mails) == before + 1 and 'A draft, sent from the program.' in open(mails[-1]).read())
check('Send mail ends, and the prompt is back', ' ? ' not in out and '42' in out[-200:])
print('%d passed, %d failed' % (results.count(True), results.count(False)))
