#!/usr/bin/env python3
"""Make the release's calcforth-apps.zip: the apps folder as committed (the
files git has at HEAD), and the EPUB editions of the documentation in a
books folder, to copy to the top of the SD card, where the Books app looks
first (the apps folder goes into /forth).

The zip also holds apps/MANIFEST.txt, which the updater (apps/lib/update.fs)
reads to know what is installed: the version, and each file's SHA-256, size
and place on the card. Files that people are meant to change carry the kind
U, so that an update leaves a changed copy alone.

    python3 tools/make-epub.py && python3 tools/make-apps-zip.py [-o dist/calcforth-apps.zip]
"""
import argparse
import glob
import hashlib
import io
import os
import re
import subprocess
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# files that people edit, or that an app replaces with newer data
USER_FILES = {'apps/sattrack/freqs.fs', 'apps/sattrack/amsat-gp.json'}


def version():
    with open(os.path.join(ROOT, 'src/core/forth.h'), encoding='utf-8') as f:
        return re.search(r'#define CALCFORTH_VERSION "([^"]+)"', f.read()).group(1)


def card_path(name):
    """Where a file in the zip goes on the SD card."""
    return ('forth/' + name) if name.startswith('apps/') else name


def manifest(entries):
    """apps/MANIFEST.txt: one line per file, FILE kind sha256 size path."""
    lines = ['CALCFORTH-MANIFEST 1', 'VERSION ' + version()]
    for name, data in sorted(entries):
        kind = 'U' if name in USER_FILES else 'D' if name.startswith('books/') else 'A'
        lines.append('FILE %s %s %d %s' % (kind, hashlib.sha256(data).hexdigest(), len(data), card_path(name)))
    return ('\n'.join(lines) + '\n').encode()


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('-o', '--out', default=os.path.join(ROOT, 'dist', 'calcforth-apps.zip'))
    ap.add_argument('--epub', default=os.path.join(ROOT, 'build', 'epub'))
    args = ap.parse_args()
    books = sorted(glob.glob(os.path.join(args.epub, '*.epub')))
    if not books:
        raise SystemExit('no EPUB books in %s: run tools/make-epub.py first' % args.epub)
    apps = subprocess.run(['git', '-C', ROOT, 'archive', '--format=zip', 'HEAD', 'apps'],
                          check=True, capture_output=True).stdout
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    entries = []
    with zipfile.ZipFile(io.BytesIO(apps)) as src, zipfile.ZipFile(args.out, 'w', zipfile.ZIP_DEFLATED) as out:
        for info in src.infolist():
            data = src.read(info)
            out.writestr(info, data)
            if not info.is_dir():
                entries.append((info.filename, data))
        stamp = src.infolist()[0].date_time if src.infolist() else (1980, 1, 1, 0, 0, 0)
        for path in books:
            info = zipfile.ZipInfo('books/' + os.path.basename(path), date_time=stamp)
            info.compress_type = zipfile.ZIP_STORED   # an EPUB is a ZIP already
            info.external_attr = 0o644 << 16
            with open(path, 'rb') as f:
                data = f.read()
            out.writestr(info, data)
            entries.append((info.filename, data))
        info = zipfile.ZipInfo('apps/MANIFEST.txt', date_time=stamp)
        info.compress_type = zipfile.ZIP_DEFLATED
        info.external_attr = 0o644 << 16
        out.writestr(info, manifest(entries))
    print('%s: the apps, %d books and the manifest' % (os.path.relpath(args.out, ROOT), len(books)))


if __name__ == '__main__':
    main()
