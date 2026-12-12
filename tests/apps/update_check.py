#!/usr/bin/env python3
"""Checks of the updater, apps/lib/update.fs, with a host build: a card
with an older release on it, a newer release (its manifest, apps zip and a
UF2 file) that web.fs's FAKE-URL hands over in place of GitHub, and what
the card holds after an update, an undo, a damaged zip and an update from a
zip on the card.

    python3 tests/apps/update_check.py build/host32/calcforth

Runs from the repository root, where the apps folder is.
"""
import hashlib
import io
import os
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FORTH = os.path.realpath(sys.argv[1]) if len(sys.argv) > 1 else os.path.join(ROOT, 'build/host32/calcforth')
# the release offered: one newer than the firmware being tested, as it says
_out = subprocess.run([FORTH, '-q', '-e', 'VERSION$ TYPE CR BYE'], stdin=subprocess.DEVNULL,
                      capture_output=True, text=True, timeout=60).stdout
_v = re.findall(r'(\d+)\.(\d+)\.(\d+)', _out)[-1]
RELEASE = '%s.%s.%d' % (_v[0], _v[1], int(_v[2]) + 1)
passed = failed = 0


def check(ok, what):
    global passed, failed
    if ok:
        passed += 1
    else:
        failed += 1
        print('FAIL:', what)


def sha(data):
    return hashlib.sha256(data).hexdigest()


OLD = {   # what the card holds: the older release, one file of it changed by its owner
    'forth/apps/demo/a.fs': b'\\ old a\n',
    'forth/apps/demo/b.fs': b'\\ the same b\n',
    'forth/apps/demo/gone.fs': b'\\ only in the old release\n',
    'forth/apps/sattrack/freqs.fs': b'\\ old frequencies\n',
    'forth/apps/sattrack/amsat-gp.json': b'["old elements"]\n',
    'books/x.epub': b'old book',
}
OLD_KINDS = {'forth/apps/sattrack/freqs.fs': 'U', 'forth/apps/sattrack/amsat-gp.json': 'U', 'books/x.epub': 'D'}
CHANGED_BY_OWNER = {'forth/apps/sattrack/amsat-gp.json': b'["my own elements"]\n'}
NEW = {   # the newer release
    'forth/apps/demo/a.fs': b'\\ new a\n',
    'forth/apps/demo/b.fs': b'\\ the same b\n',
    'forth/apps/newdir/c.fs': b'\\ a new file in a new folder\n',
    'forth/apps/sattrack/freqs.fs': b'\\ new frequencies\n',
    'forth/apps/sattrack/amsat-gp.json': b'["new elements"]\n',
    'books/x.epub': b'new book',
}


def manifest(files, version, kinds):
    lines = ['CALCFORTH-MANIFEST 1', 'VERSION ' + version]
    for path in sorted(files):
        lines.append('FILE %s %s %d %s' % (kinds.get(path, 'A'), sha(files[path]), len(files[path]), path))
    return '\n'.join(lines) + '\n'


def zip_name(path):
    return path[6:] if path.startswith('forth/') else path


def make_zip(files, inner, damage=None):
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, 'w', zipfile.ZIP_DEFLATED) as z:
        for path in sorted(files):
            data = files[path]
            if damage == path:
                data = b'\\ not what the manifest says\n'
            z.writestr(zip_name(path), data)
        z.writestr('apps/MANIFEST.txt', inner)
    return buf.getvalue()


def outer(inner, zdata, uf2=None, zsum=None):
    lines = inner.rstrip('\n').split('\n')
    lines.insert(2, 'ZIP %s %d calcforth-apps.zip' % (zsum or sha(zdata), len(zdata)))
    lines.insert(3, 'UF2 %s %d calcforth-pico2w.uf2' % (sha(b'another board'), 13))
    if uf2:
        lines.insert(3, 'UF2 %s %d calcforth-host' % (sha(uf2), len(uf2)))
    return '\n'.join(lines) + '\n'


def write_card(card):
    shutil.rmtree(card, ignore_errors=True)
    for path, data in OLD.items():
        full = os.path.join(card, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, 'wb') as f:
            f.write(CHANGED_BY_OWNER.get(path, data))
    with open(os.path.join(card, 'forth/apps/MANIFEST.txt'), 'w') as f:
        f.write(manifest(OLD, '1.2.9', OLD_KINDS))


def read(card, path):
    try:
        with open(os.path.join(card, path), 'rb') as f:
            return f.read()
    except OSError:
        return None


def run(work, card, body):
    """Run Forth with the release's files behind FAKE-URL; the output's lines."""
    script = os.path.join(work, 'go.fs')
    with open(script, 'w') as f:
        f.write('REQUIRE apps/lib/update.fs\n')
        f.write('S" %s" U-ROOT PLACE\n' % card)
        f.write('S" calcforth-manifest.txt" S" %s/r/m" FAKE-URL\n' % work)
        f.write('S" calcforth-apps.zip" S" %s/r/z" FAKE-URL\n' % work)
        f.write('S" calcforth-host" S" %s/r/u" FAKE-URL\n' % work)
        f.write(body + '\n')
    out = subprocess.run([FORTH, '-q', script, '-e', 'BYE'], cwd=ROOT, stdin=subprocess.DEVNULL,
                         capture_output=True, text=True, timeout=120).stdout
    if '?' in out or 'rror' in out:
        print(out)
    return out


def release(work, zdata, mtext, uf2=b'a fake UF2 file\n'):
    os.makedirs(os.path.join(work, 'r'), exist_ok=True)
    for name, data in (('z', zdata), ('m', mtext.encode()), ('u', uf2)):
        with open(os.path.join(work, 'r', name), 'wb') as f:
            f.write(data)


def main():
    work = tempfile.mkdtemp(prefix='u', dir='/tmp')
    card = os.path.join(work, 'c')
    kinds = dict(OLD_KINDS)
    inner = manifest(NEW, RELEASE, kinds)
    zdata = make_zip(NEW, inner)
    uf2 = b'a fake UF2 file\n'
    release(work, zdata, outer(inner, zdata, uf2), uf2)

    # the check, then the update
    write_card(card)
    out = run(work, card, 'UPDATE-CHECK . U-NEW# . U-KEEP# . U-BYTES . U-VERSION COUNT TYPE CR\n'
                          'UPDATE-INSTALL . U-FAILED# . CR  UNDO? . CR')
    lines = out.split('\n')
    want_bytes = sum(len(NEW[p]) for p in ('forth/apps/demo/a.fs', 'forth/apps/newdir/c.fs',
                                           'forth/apps/sattrack/freqs.fs', 'forth/apps/sattrack/amsat-gp.json',
                                           'books/x.epub'))
    check(lines[0].split() == ['0', '5', '1', str(want_bytes), RELEASE], 'the check found 5 files, 1 kept: %r' % lines[0])
    check(lines[1].split() == ['0', '0'], 'the update went in: %r' % lines[1])
    check(lines[2].split() == ['-1'], 'there is an update to undo: %r' % lines[2])
    check(read(card, 'forth/apps/demo/a.fs') == NEW['forth/apps/demo/a.fs'], 'a changed file is the new one')
    check(read(card, 'forth/apps/newdir/c.fs') == NEW['forth/apps/newdir/c.fs'], 'a new file in a new folder')
    check(read(card, 'forth/apps/sattrack/freqs.fs') == NEW['forth/apps/sattrack/freqs.fs'],
          'a file its owner left alone is replaced')
    check(read(card, 'forth/apps/sattrack/amsat-gp.json') == CHANGED_BY_OWNER['forth/apps/sattrack/amsat-gp.json'],
          "the owner's changed file is kept")
    check(read(card, 'forth/apps/sattrack/amsat-gp.json.new') == NEW['forth/apps/sattrack/amsat-gp.json'],
          'the new one is beside it as .new')
    check(read(card, 'books/x.epub') == NEW['books/x.epub'], 'a book is the new one')
    check(read(card, 'forth/apps/demo/gone.fs') == OLD['forth/apps/demo/gone.fs'], 'a file the release dropped stays')
    check(read(card, 'forth/apps/MANIFEST.txt') == inner.encode(), "the release's list is installed")
    check(read(card, 'forth/update/backup/forth/apps/demo/a.fs') == OLD['forth/apps/demo/a.fs'], 'the old file is kept')
    check(not [n for n in os.listdir(os.path.join(card, 'forth/update')) if n.endswith('.zip')], 'the zip is gone')
    check(not [n for n in os.listdir(os.path.join(card, 'forth/apps/demo')) if n.endswith('.tmp')], 'no .tmp files')

    # checked again: nothing to do, not even the .new already beside; then the firmware
    out = run(work, card, 'UPDATE-CHECK . U-NEW# . U-KEEP# . CR FIRMWARE-OLD? . CR'
                          ' FIRMWARE-GET . TYPE CR')
    lines = out.split('\n')
    check(lines[0].split() == ['0', '0', '0'], 'up to date afterwards: %r' % lines[0])
    check(lines[1].split() == ['-1'], 'the firmware %s is newer than this one: %r' % (RELEASE, lines[1]))
    check(lines[2].split() == ['0', card + '/pico1-apps/calcforth-host'], 'the UF2 file: %r' % lines[2])
    check(read(card, 'pico1-apps/calcforth-host') == uf2, "the UF2 file is the release's")

    # undo, and undo again
    out = run(work, card, 'UNDO-UPDATE . UNDO-UPDATE . UNDO? . CR')
    check(out.split('\n')[0].split() == ['0', '-1013', '0'], 'undone, once: %r' % out.split('\n')[0])
    for path in OLD:
        check(read(card, path) == CHANGED_BY_OWNER.get(path, OLD[path]), 'undone: ' + path)
    check(read(card, 'forth/apps/newdir/c.fs') is None, 'undone: the new file is gone')
    check(read(card, 'forth/apps/sattrack/amsat-gp.json.new') is None, 'undone: the .new is gone')
    check(read(card, 'forth/apps/MANIFEST.txt') == manifest(OLD, '1.2.9', OLD_KINDS).encode(), 'undone: the old list')

    # a zip with a damaged file: the rest go in, that one does not
    write_card(card)
    bad = make_zip(NEW, inner, damage='forth/apps/demo/a.fs')
    release(work, bad, outer(inner, bad, uf2), uf2)
    out = run(work, card, 'UPDATE-APPS . U-FAILED# . CR')
    check(out.split('\n')[0].split() == ['-1012', '1'], 'a damaged file in the zip: %r' % out.split('\n')[0])
    check(read(card, 'forth/apps/demo/a.fs') == OLD['forth/apps/demo/a.fs'], 'the damaged file did not go in')
    check(read(card, 'forth/apps/newdir/c.fs') == NEW['forth/apps/newdir/c.fs'], 'the others did')
    check(not [n for n in os.listdir(os.path.join(card, 'forth/apps/demo')) if n.endswith('.tmp')],
          'the damaged one was thrown away')

    # a zip that is not the one the manifest names
    write_card(card)
    release(work, zdata, outer(inner, zdata, uf2, zsum='0' * 64), uf2)
    out = run(work, card, 'UPDATE-APPS . CR')
    check(out.split('\n')[0].split() == ['-1010'], 'a zip with the wrong SHA-256: %r' % out.split('\n')[0])
    check(read(card, 'forth/apps/demo/a.fs') == OLD['forth/apps/demo/a.fs'], 'nothing went in')
    check(not [n for n in os.listdir(os.path.join(card, 'forth/update')) if n.endswith('.zip')],
          'the wrong zip was thrown away')

    # from a zip on the card, with no network
    write_card(card)
    with open(os.path.join(card, 'calcforth-apps.zip'), 'wb') as f:
        f.write(zdata)
    out = run(work, card, 'S" %s/calcforth-apps.zip" UPDATE-FROM-ZIP . U-FAILED# . CR' % card)
    check(out.split('\n')[0].split() == ['0', '0'], 'an update from a zip on the card: %r' % out.split('\n')[0])
    check(read(card, 'forth/apps/demo/a.fs') == NEW['forth/apps/demo/a.fs'], 'from the zip: the new file')
    check(read(card, 'forth/apps/sattrack/amsat-gp.json.new') == NEW['forth/apps/sattrack/amsat-gp.json'],
          'from the zip: the .new beside')
    out = run(work, card, 'S" %s/r/m" UPDATE-FROM-ZIP . CR' % work)
    check(out.split('\n')[0].split() == ['-331'], 'a file that is not a zip: %r' % out.split('\n')[0])

    # stopped with Esc, and the words that say what went wrong
    out = run(work, card, "' TRUE IS U-STOP?  UPDATE-CHECK . CR  ' FALSE IS U-STOP?\n"
                          '-1010 U-ERROR$ TYPE CR  -322 U-ERROR$ TYPE CR')
    lines = out.split('\n')
    check(lines[0].split() == ['-1015'], 'stopped: %r' % lines[0])
    check(lines[1].startswith('A file came damaged'), 'U-ERROR$ for a damaged file: %r' % lines[1])
    check(lines[2].startswith('No Wi-Fi'), 'U-ERROR$ falls back to WEB-ERROR$: %r' % lines[2])

    # .UPDATES, at the prompt
    write_card(card)
    release(work, zdata, outer(inner, zdata, uf2), uf2)
    out = run(work, card, '.UPDATES')
    check(('CalcForth %s: 5 files to put in' % RELEASE) in out and 'FIRMWARE-GET' in out, '.UPDATES: %r' % out)

    shutil.rmtree(work)
    print('update checks: %d passed, %d failed' % (passed, failed))
    return failed == 0


if __name__ == '__main__':
    sys.exit(0 if main() else 1)
