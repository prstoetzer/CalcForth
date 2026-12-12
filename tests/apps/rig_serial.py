#!/usr/bin/env python3
"""Radio control over a serial port: the host build's UART on GP4/GP5 is
joined to a pty (CALCFORTH_UART4) standing in for an Icom IC-9700's CI-V
port, and apps/lib/rig.fs tunes it for a satellite pass: the sub band to the
downlink, then the main band to the uplink (UP-ON-MAIN), back to main
after each. The bytes that arrive must be those CI-V frames, in order.
    python3 tests/apps/rig_serial.py build/host/calcforth"""
import os, pty, select, subprocess, sys, tty

forth = sys.argv[1]
dev_master, dev_slave = pty.openpty()
tty.setraw(dev_master)
tty.setraw(dev_slave)
env = dict(os.environ, CALCFORTH_UART4=os.ttyname(dev_slave))
code = ('REQUIRE apps/lib/require.fs REQUIRE apps/lib/rig.fs '
        'ICOM-SAT $A2 TO CIV-ADDR TRUE TO UP-ON-MAIN 19200 4 5 RIG-UART THROW '
        '145.8123E6 RIG-DOWN THROW 435.30001E6 RIG-UP THROW RIG-CLOSE .( sent) CR BYE')
p = subprocess.run([forth, '-q', '-e', code], env=env, stdin=subprocess.DEVNULL,
                   capture_output=True, text=True, timeout=60)
got = b''
while True:
    r, _, _ = select.select([dev_master], [], [], 0.5)
    if not r:
        break
    got += os.read(dev_master, 4096)

def civ(*body):
    return bytes([0xFE, 0xFE, 0xA2, 0xE0, *body, 0xFD])

want = (civ(0x07, 0xD1) + civ(0x05, 0x00, 0x23, 0x81, 0x45, 0x01) + civ(0x07, 0xD0) +   # downlink on sub
        civ(0x07, 0xD0) + civ(0x05, 0x10, 0x00, 0x30, 0x35, 0x04) + civ(0x07, 0xD0))    # uplink on main
results = []

def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name)

check('the program ran', 'sent' in p.stdout)
check('the CI-V frames, in order (%d bytes)' % len(got), got == want)
if got != want:
    print('  got ', got.hex(' '))
    print('  want', want.hex(' '))
print('%d passed, %d failed' % (results.count(True), results.count(False)))
sys.exit(0 if all(results) else 1)
