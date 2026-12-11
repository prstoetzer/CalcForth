#!/usr/bin/env python3
"""Make the release's calcforth-apps.zip: the apps folder as committed (the
files git has at HEAD), and the EPUB editions of the documentation in a
books folder, to copy to the top of the SD card, where the Books app looks
first (the apps folder goes into /forth).

    python3 tools/make-epub.py && python3 tools/make-apps-zip.py [-o dist/calcforth-apps.zip]
"""
import argparse
import glob
import io
import os
import subprocess
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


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
    with zipfile.ZipFile(io.BytesIO(apps)) as src, zipfile.ZipFile(args.out, 'w', zipfile.ZIP_DEFLATED) as out:
        for info in src.infolist():
            out.writestr(info, src.read(info))
        stamp = src.infolist()[0].date_time if src.infolist() else (1980, 1, 1, 0, 0, 0)
        for path in books:
            info = zipfile.ZipInfo('books/' + os.path.basename(path), date_time=stamp)
            info.compress_type = zipfile.ZIP_STORED   # an EPUB is a ZIP already
            info.external_attr = 0o644 << 16
            with open(path, 'rb') as f:
                out.writestr(info, f.read())
    print('%s: the apps, and %d books' % (os.path.relpath(args.out, ROOT), len(books)))


if __name__ == '__main__':
    main()
