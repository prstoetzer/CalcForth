#!/usr/bin/env python3
"""Made-up EPUB books for tests/apps/books.fs.
big.epub: EPUB 2 with many chapters, more manifest items, spine parts and
bytes of names than Books took before 1.3 (200, 300 and 8,000). Each
chapter is a short XHTML page without a heading of its own, so its heading
comes from the table of contents (toc.ncx).
nav.epub: EPUB 3 with three chapters and a nav page for its contents; the
second chapter has a heading of its own, and an id with &amp; in it.
    python3 tests/apps/make_book.py FOLDER [CHAPTERS]   -> FOLDER/big.epub, FOLDER/nav.epub"""
import os, sys, zipfile

folder = sys.argv[1]
n = int(sys.argv[2]) if len(sys.argv) > 2 else 450
path = os.path.join(folder, 'big.epub')
with zipfile.ZipFile(path, 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr(zipfile.ZipInfo('mimetype'), 'application/epub+zip', zipfile.ZIP_STORED)
    z.writestr('META-INF/container.xml',
               '<?xml version="1.0"?><container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">'
               '<rootfiles><rootfile full-path="OEBPS/content.opf" media-type="application/oebps-package+xml"/>'
               '</rootfiles></container>')
    items = ''.join('<item id="chapter-number-%04d" href="text/chapter-%04d.xhtml" media-type="application/xhtml+xml"/>\n'
                    % (i, i) for i in range(1, n + 1))
    spine = ''.join('<itemref idref="chapter-number-%04d"/>\n' % i for i in range(1, n + 1))
    z.writestr('OEBPS/content.opf',
               '<?xml version="1.0"?><package xmlns="http://www.idpf.org/2007/opf" version="2.0">'
               '<metadata xmlns:dc="http://purl.org/dc/elements/1.1/"><dc:title>A Long Made-up Book</dc:title>'
               '<dc:creator>Nobody</dc:creator></metadata><manifest>\n'
               '<item id="ncx" href="toc.ncx" media-type="application/x-dtbncx+xml"/>\n' + items +
               '</manifest><spine toc="ncx">\n' + spine + '</spine></package>')
    points = ''.join('<navPoint id="p%d" playOrder="%d"><navLabel><text>Chapter %d</text></navLabel>'
                     '<content src="text/chapter-%04d.xhtml"/></navPoint>\n' % (i, i, i, i) for i in range(1, n + 1))
    z.writestr('OEBPS/toc.ncx', '<?xml version="1.0"?><ncx xmlns="http://www.daisy.org/z3986/2005/ncx/" version="2005-1">'
               '<navMap>\n' + points + '</navMap></ncx>')
    for i in range(1, n + 1):
        z.writestr('OEBPS/text/chapter-%04d.xhtml' % i,
                   '<?xml version="1.0"?><html xmlns="http://www.w3.org/1999/xhtml"><head><title>c</title></head>'
                   '<body><p>This is the text of part %d of the book.</p></body></html>' % i)

nav = os.path.join(folder, 'nav.epub')
with zipfile.ZipFile(nav, 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr(zipfile.ZipInfo('mimetype'), 'application/epub+zip', zipfile.ZIP_STORED)
    z.writestr('META-INF/container.xml',
               '<?xml version="1.0"?><container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">'
               '<rootfiles><rootfile full-path="book.opf" media-type="application/oebps-package+xml"/></rootfiles></container>')
    z.writestr('book.opf',
               '<?xml version="1.0"?><package xmlns="http://www.idpf.org/2007/opf" version="3.0">'
               '<metadata xmlns:dc="http://purl.org/dc/elements/1.1/"><dc:title>Three Parts &amp; a Nav</dc:title></metadata>'
               '<manifest><item id="nav" href="nav.xhtml" properties="nav" media-type="application/xhtml+xml"/>'
               '<item id="c1" href="ch/one.xhtml" media-type="application/xhtml+xml"/>'
               '<item id="c&amp;2" href="ch/two%20b.xhtml" media-type="application/xhtml+xml"/>'
               '<item id="pic" href="ch/pic.png" media-type="image/png"/>'
               '<item id="c3" href="ch/three.xhtml" media-type="application/xhtml+xml"/></manifest>'
               '<spine><itemref idref="c1"/><itemref idref="c&amp;2"/><itemref idref="c3"/></spine></package>')
    z.writestr('nav.xhtml', '<html><body><nav epub:type="toc"><ol>'
               '<li><a href="ch/one.xhtml">The <b>First</b> Part</a></li>'
               '<li><a href="ch/two%20b.xhtml#top">Second</a></li>'
               '<li><a href="ch/three.xhtml">Third</a></li></ol></nav></body></html>')
    z.writestr('ch/one.xhtml', '<html><body><p>One.</p></body></html>')
    z.writestr('ch/two b.xhtml', '<html><body><h1>Its Own Heading</h1><p>Two.</p></body></html>')
    z.writestr('ch/three.xhtml', '<html><body><p>Three.</p></body></html>')
print(path, nav)
