#!/usr/bin/env python3
"""The updater (apps/lib/update.fs) over the test network: a release on the
test servers, fetched over HTTPS with GitHub's two redirects (the second to
a signed address of over 1,000 characters on another host, which answers
618 if it comes cut short), certificates checked against the card's
roots.pem, a download cut off half way and carried on with an HTTP range,
and plain GET-URL.

    python3 update_net.py build/host-net/calcforth   (run.sh runs it, in its work folder)
"""
import hashlib
import os
import re
import shutil
import subprocess
import sys

import update_check as uc

FORTH = os.path.realpath(sys.argv[1])
HERE = os.getcwd()
CARD = os.path.join(HERE, 'card')
SOURCE = 'https://test.lan:8443/release/latest/download/'
passed = failed = 0


def check(ok, what):
    global passed, failed
    if ok:
        passed += 1
    else:
        failed += 1
        print('FAIL:', what)


def forth(body):
    with open('upd.fs', 'w') as f:
        f.write('S" CalcLab" S" forth2012" WIFI-CONNECT THROW\n')
        f.write('REQUIRE apps/lib/update.fs\n')
        f.write('S" %s" U-ROOT PLACE  S" %s" U-SOURCE PLACE\n' % (CARD, SOURCE))
        f.write(body + '\nBYE\n')
    out = subprocess.run([FORTH, '-q', 'upd.fs'], stdin=subprocess.DEVNULL, capture_output=True,
                         text=True, timeout=300).stdout
    lines = [l for l in out.split('\n') if l.strip() and 'connected to' not in l and not l.startswith('Wi-Fi:')]
    print('\n'.join(lines))
    return lines


def roots(pem):
    os.makedirs(os.path.join(CARD, 'forth/apps/lib'), exist_ok=True)
    shutil.copy(pem, os.path.join(CARD, 'forth/apps/lib/roots.pem'))


def ranges():
    with open('servers.log') as f:
        return re.findall(r'RANGE (\S+) bytes=(\d+)-', f.read())


def signed():   # the release files asked for at their signed addresses: name, length, answer
    with open('servers.log') as f:
        return [(n, int(l), a) for n, l, a in re.findall(r'ASSET (\S+) (\d+) (\S+)', f.read())]


def main():
    rel = os.path.join(HERE, 'release')
    os.makedirs(rel, exist_ok=True)
    inner = uc.manifest(uc.NEW, uc.RELEASE, uc.OLD_KINDS)
    zdata = uc.make_zip(uc.NEW, inner)
    uf2 = b'a fake UF2 file\n' * 100
    big = bytes(range(256)) * 400
    files = {'calcforth-manifest.txt': uc.outer(inner, zdata, uf2).encode(), 'calcforth-apps.zip': zdata,
             'calcforth-host': uf2, 'big.bin': big}
    for name, data in files.items():
        with open(os.path.join(rel, name), 'wb') as f:
            f.write(data)
    uc.write_card(CARD)
    roots('server.pem')

    # checked over HTTPS, with the card's roots; then cut off half way, and carried on
    out = forth('TLS-CA? . UPDATE-CHECK . U-NEW# . U-KEEP# . TLS-CA? . CR\n'
                'S" https://test.lan:8443/cut/" U-SOURCE PLACE  UPDATE-INSTALL 0<> . CR')
    check(out[0].split() == ['0', '0', '5', '1', '0'], 'the check, the roots for it only: %r' % out[0])
    check(('calcforth-manifest.txt', 'ok') in [(n, a) for n, l, a in signed() if l > 1000],
          'the list came from its long signed address: %r' % signed())
    check(out[1].split() == ['-1'], 'a download cut off is an error: %r' % out[1])
    part = [n for n in os.listdir(os.path.join(CARD, 'forth/update')) if n.endswith('.zip')]
    have = os.path.getsize(os.path.join(CARD, 'forth/update', part[0])) if part else 0
    check(len(part) == 1 and 0 < have < len(zdata), 'half the zip is kept: %d of %d' % (have, len(zdata)))
    out = forth('UPDATE-CHECK . UPDATE-INSTALL . U-FAILED# . CR')
    check(out[0].split() == ['0', '0', '0'], 'the update carried on: %r' % out[0])
    check(('calcforth-apps.zip', str(have)) in ranges(), 'it asked for the rest only: %r' % ranges())
    check(uc.read(CARD, 'forth/apps/demo/a.fs') == uc.NEW['forth/apps/demo/a.fs'], 'the new file is in')
    check(uc.read(CARD, 'forth/apps/sattrack/amsat-gp.json.new') == uc.NEW['forth/apps/sattrack/amsat-gp.json'],
          'the owner\'s file kept, the new beside')

    # the firmware, and a file that is all there already (the server answers 416)
    out = forth('UPDATE-CHECK . FIRMWARE-GET . TYPE CR FIRMWARE-GET . 2DROP CR')
    check(out[0].split() == ['0', '0', CARD + '/pico1-apps/calcforth-host'], 'the UF2 file: %r' % out[0])
    check(out[1].split() == ['0'], 'fetched again: nothing to fetch: %r' % out[1])
    check(uc.read(CARD, 'pico1-apps/calcforth-host') == uf2, "the UF2 file is the release's")
    check(('calcforth-host', str(len(uf2))) in ranges(), 'the second time asked from its end: %r' % ranges())

    # certificates: roots that do not fit, none checked, the user's own
    roots('ec.pem')
    out = forth('UPDATE-CHECK . CR  FALSE TO U-VERIFY UPDATE-CHECK . TRUE TO U-VERIFY CR'
                ' TLS-CA server.pem UPDATE-CHECK . TLS-CA? . CR')
    check(out[0].split() == ['-316'], 'roots that do not fit: %r' % out[0])
    check(out[1].split() == ['0'], 'U-VERIFY false: %r' % out[1])
    check(out[-1].split() == ['0', '-1'], "the user's own certificates stay: %r" % out[-1])
    roots('server.pem')

    # no manifest there; GET-URL by itself
    want = hashlib.sha256(big).hexdigest()
    out = forth('S" https://test.lan:8443/nothing/" U-SOURCE PLACE UPDATE-CHECK . CR\n'
                'S" https://test.lan:8443/assets/big.bin" S" %s/dl/big.bin"\nS" %s" GET-URL . CR\n'
                'S" https://test.lan:8443/assets/big.bin" S" %s/dl/bad.bin"\nS" %s" GET-URL . CR\n'
                'S" https://test.lan:8443/assets/none" S" %s/dl/none" S" " GET-URL . WEB-STATUS . CR'
                % (CARD, want, CARD, '0' * 64, CARD))
    check(uc.read(CARD, 'dl/none') is None, 'nothing is left of a file not found')
    check(out[0].split() == ['-1011'], 'no manifest: %r' % out[0])
    check(out[1].split() == ['0'] and uc.read(CARD, 'dl/big.bin') == big, 'GET-URL with a SHA-256: %r' % out[1])
    check(out[2].split() == ['-1010'] and uc.read(CARD, 'dl/bad.bin') is None, 'the wrong SHA-256: %r' % out[2])
    check(out[3].split() == ['-1000', '404'], 'not found: %r' % out[3])

    cut = [a for a in signed() if a[2] != 'ok']
    check(not cut, 'no signed address came cut short (GitHub answers 618): %r' % cut)
    print('update over the air: %d passed, %d failed' % (passed, failed))


if __name__ == '__main__':
    main()
