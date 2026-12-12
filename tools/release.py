#!/usr/bin/env python3
"""Checks and files for a release (make release runs them).

    release.py check              the version is the same everywhere it is written
    release.py manifest DIST      DIST/calcforth-manifest.txt, for updates over the air
    release.py sums DIST          DIST/SHA256SUMS

The manifest is the one inside calcforth-apps.zip (apps/MANIFEST.txt) with
the zip's own SHA-256 and size added, and the UF2 files'. The updater
fetches it first, from the latest release, to see whether anything changed.
"""
import hashlib
import os
import re
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def read(path):
    with open(os.path.join(ROOT, path), encoding='utf-8') as f:
        return f.read()


def check():
    v = re.search(r'#define CALCFORTH_VERSION "([^"]+)"', read('src/core/forth.h')).group(1)
    found = {
        'src/core/forth.h': [v],
        'CMakeLists.txt': re.findall(r'pico_set_program_version\(calcforth "([^"]+)"\)', read('CMakeLists.txt')),
        'docs/book/README.md': re.findall(r'(?:A tutorial for \[CalcForth\]\([^)]*\)|A PicoCalc running CalcForth) (\d+\.\d+\.\d+)',
                                          read('docs/book/README.md')),
        'CHANGELOG.md': re.findall(r'^## (\d+\.\d+\.\d+)', read('CHANGELOG.md'), re.M)[:1],
    }
    bad = [(f, vs) for f, vs in found.items() if not vs or any(x != v for x in vs)]
    for f, vs in bad:
        print('%s says %s, not %s' % (f, ', '.join(vs) or 'nothing', v))
    if len(found['docs/book/README.md']) < 2:
        print('docs/book/README.md should name the version twice')
        bad.append(('docs/book/README.md', []))
    if bad:
        sys.exit(1)
    print(v)


def sha(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for block in iter(lambda: f.read(1 << 16), b''):
            h.update(block)
    return h.hexdigest()


def manifest(dist):
    zpath = os.path.join(dist, 'calcforth-apps.zip')
    with zipfile.ZipFile(zpath) as z:
        inner = z.read('apps/MANIFEST.txt').decode()
    lines = inner.rstrip('\n').split('\n')
    lines.insert(2, 'ZIP %s %d calcforth-apps.zip' % (sha(zpath), os.path.getsize(zpath)))
    for uf2 in ('calcforth-pico.uf2', 'calcforth-pico2.uf2', 'calcforth-pico2w.uf2'):
        p = os.path.join(dist, uf2)
        if os.path.exists(p):
            lines.insert(3, 'UF2 %s %d %s' % (sha(p), os.path.getsize(p), uf2))
    out = os.path.join(dist, 'calcforth-manifest.txt')
    with open(out, 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')
    print(out)


def sums(dist):
    names = sorted(n for n in os.listdir(dist) if n != 'SHA256SUMS' and os.path.isfile(os.path.join(dist, n)))
    with open(os.path.join(dist, 'SHA256SUMS'), 'w', encoding='utf-8', newline='\n') as f:
        for n in names:
            f.write('%s  %s\n' % (sha(os.path.join(dist, n)), n))
    print(os.path.join(dist, 'SHA256SUMS'))


if __name__ == '__main__':
    cmd = sys.argv[1] if len(sys.argv) > 1 else ''
    if cmd == 'check':
        check()
    elif cmd == 'manifest':
        manifest(sys.argv[2])
    elif cmd == 'sums':
        sums(sys.argv[2])
    else:
        sys.exit(__doc__)
