#!/usr/bin/env python3
"""Make EPUB editions of CalcForth's documentation, for the Books app on
the PicoCalc and any other e-book reader.

    python3 tools/make-epub.py [-o build/epub]

writes, in the output folder:

    programming-the-picocalc-in-forth.epub   the tutorial book (docs/book)
    calcforth-manual.epub                    the manual (docs/MANUAL.md)
    calcforth-apps.epub                      the apps' guides (apps/**/README.md)
    calcforth-readme.epub                    the README, the changes, and the
                                             notes on building and testing

`make epub` runs it.  The books are EPUB 3 with an EPUB 2 table of contents
as well.  They are shaped for a small screen: each table becomes a short
paragraph a row (a word and its stack effect on one line, its meaning on the
next), long documents are split into a part for each chapter, and the
contents list a document opens with is left to the reader's own.  Links to
other documents keep their text; web links stay links.  Pictures go in, with
their descriptions, which is what the Books app shows of them.

Needs Python 3 with markdown and beautifulsoup4, as the PDF of the book
does.  SOURCE_DATE_EPOCH, if set, dates the books (for reproducible files).
"""
import argparse
import datetime
import glob
import html
import os
import posixpath
import re
import time
import uuid
import zipfile

import markdown
from bs4 import BeautifulSoup, NavigableString

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPO = 'https://github.com/prstoetzer/CalcForth'
AUTHOR = 'CalcForth contributors'


def version():
    with open(os.path.join(ROOT, 'src/core/forth.h')) as f:
        m = re.search(r'CALCFORTH_VERSION\s+"([^"]+)"', f.read())
    return m.group(1) if m else ''


# --------------------------------------------------------------------------
# Markdown to XHTML parts
# --------------------------------------------------------------------------

MD_EXTENSIONS = ['tables', 'fenced_code', 'toc', 'sane_lists']


def md_to_soup(text):
    body = markdown.markdown(text, extensions=MD_EXTENSIONS, output_format='xhtml')
    # a | in a table cell is written \| (GitHub shows |, even in code), but
    # Python-Markdown keeps the backslash inside code
    body = body.replace('\\|', '|')
    return BeautifulSoup('<div id="doc">' + body + '</div>', 'html.parser')


def cell_children(soup, cell):
    """A table cell's contents, moved out of it."""
    return [c.extract() for c in list(cell.contents)]


def tables_to_rows(soup):
    """Each table becomes a paragraph a row: small screens show tables badly."""
    for table in soup.find_all('table'):
        heads = []
        thead = table.find('thead')
        if thead:
            heads = [th.get_text(' ', strip=True) for th in thead.find_all(['th', 'td'])]
            thead.extract()
        stack = len(heads) >= 3 and heads[1].lower().startswith('stack')
        out = soup.new_tag('div', attrs={'class': 'rows'})
        for tr in table.find_all('tr'):
            cells = tr.find_all(['td', 'th'])
            if not cells:
                continue
            texts = [c.get_text(' ', strip=True) for c in cells]
            # a row of pictures: each picture a paragraph of its own
            if all(c.find('img') and not t for c, t in zip(cells, texts)):
                for c in cells:
                    p = soup.new_tag('p', attrs={'class': 'picture'})
                    for x in cell_children(soup, c):
                        p.append(x)
                    out.append(p)
                continue
            p = soup.new_tag('p', attrs={'class': 'row'})

            def put(i, before=None):
                if before == 'br' and len(p.contents):
                    p.append(soup.new_tag('br'))
                elif before and len(p.contents):
                    p.append(NavigableString(before))
                for x in cell_children(soup, cells[i]):
                    p.append(x)

            if texts[0]:
                first = soup.new_tag('strong')
                for x in cell_children(soup, cells[0]):
                    first.append(x)
                p.append(first)
            if stack:                    # a word and its stack effect, then what it does
                if len(cells) > 1 and texts[1]:
                    put(1, ' ')
                for i in range(2, len(cells)):
                    if texts[i]:
                        put(i, 'br')
            elif len(cells) == 2:        # two columns: one line
                if texts[1]:
                    put(1, ': ')
            else:                        # more: a line each, with its heading
                for i in range(1, len(cells)):
                    if not texts[i]:
                        continue
                    if len(p.contents):
                        p.append(soup.new_tag('br'))
                    if i < len(heads) and heads[i]:
                        p.append(NavigableString(heads[i] + ': '))
                    put(i)
            out.append(p)
        table.replace_with(out)


def split_parts(soup, level):
    """The document cut at each heading of that level: [(title, id, [nodes])]."""
    doc = soup.find(id='doc')
    parts = []
    cur = None
    for node in list(doc.contents):
        if getattr(node, 'name', None) == 'h%d' % level:
            cur = [node.get_text(' ', strip=True), node.get('id', ''), []]
            parts.append(cur)
        if cur is None:
            cur = ['', '', []]
            parts.append(cur)
        cur[2].append(node.extract())
    return [p for p in parts if any(str(n).strip() for n in p[2])]


# --------------------------------------------------------------------------
# A book
# --------------------------------------------------------------------------

CSS = """\
body { font-family: serif; line-height: 1.4; margin: 0 0.5em; }
h1, h2, h3, h4 { font-family: sans-serif; line-height: 1.2; }
h1 { font-size: 1.6em; } h2 { font-size: 1.3em; } h3 { font-size: 1.1em; }
pre { font-family: monospace; font-size: 0.85em; white-space: pre-wrap; background: #f3f3f3; padding: 0.4em; }
code { font-family: monospace; }
p.row { margin: 0.4em 0; }
p.row strong { font-family: monospace; font-weight: bold; }
p.picture { text-align: center; }
p.title { font-family: sans-serif; font-size: 2em; font-weight: bold; margin-top: 2em; }
p.subtitle { font-family: sans-serif; font-size: 1.2em; }
img { max-width: 100%; }
blockquote { margin: 0.5em 1em; font-style: italic; }
"""


class Book:
    def __init__(self, title, name, subtitle=''):
        self.title = title
        self.name = name
        self.subtitle = subtitle
        self.parts = []      # (file, title, xhtml)
        self.images = {}     # source path -> name in the book
        self.anchors = {}    # heading id -> file
        self.docs = {}       # source .md path -> its first part's file
        self.preamble = BeautifulSoup('', 'html.parser')   # what a book's first document says before its first chapter
        self.preamble_src = None

    def add_document(self, path, split_level=None, skip_titles=(), part_title=None, drop_h1=False):
        with open(path, encoding='utf-8') as f:
            text = f.read()
        soup = md_to_soup(text)
        if drop_h1 and soup.find('h1'):   # the book's title page says it already
            soup.find('h1').extract()
        tables_to_rows(soup)
        self._images(soup, os.path.dirname(path))
        if split_level:
            parts = split_parts(soup, split_level)
        else:
            doc = soup.find(id='doc')
            h = doc.find(['h1', 'h2'])
            parts = [[part_title or (h.get_text(' ', strip=True) if h else self.title), '', [n.extract() for n in list(doc.contents)]]]
        first = None
        for title, _, nodes in parts:
            if title in skip_titles:
                continue
            if not title and split_level and not self.parts:   # words before the first chapter
                for n in nodes:
                    self.preamble.append(n)
                self.preamble_src = os.path.relpath(path, ROOT)
                continue
            fname = 'part%03d.xhtml' % (len(self.parts) + 1)
            first = first or fname
            frag = BeautifulSoup('', 'html.parser')
            for n in nodes:
                frag.append(n)
            for tag in frag.find_all(id=True):
                self.anchors[tag['id']] = fname
            self.parts.append([fname, title or self.title, frag, os.path.relpath(path, ROOT)])
        self.docs[os.path.normpath(os.path.relpath(path, ROOT))] = first

    def _images(self, soup, base):
        for img in soup.find_all('img'):
            src = img.get('src', '')
            if re.match(r'^[a-z]+:', src):
                img.replace_with(NavigableString('[%s]' % img.get('alt', 'picture')))
                continue
            full = os.path.normpath(os.path.join(base, src))
            if not os.path.exists(full):
                img.replace_with(NavigableString('[%s]' % img.get('alt', 'picture')))
                continue
            if full not in self.images:
                rel = os.path.relpath(full, ROOT)
                self.images[full] = 'images/' + re.sub(r'[^A-Za-z0-9.]+', '-', rel)
            img['src'] = self.images[full]
            if not img.get('alt'):
                img['alt'] = 'picture'

    def _links(self):
        """Links inside the book point to its parts; links to other documents keep their text."""
        frags = [(frag, src) for _, _, frag, src in self.parts]
        if self.preamble_src:   # the title page's words have links too
            frags.append((self.preamble, self.preamble_src))
        for frag, src in frags:
            for a in frag.find_all('a'):
                href = a.get('href', '')
                if re.match(r'^(https?|mailto):', href):
                    continue
                target, _, anchor = href.partition('#')
                dest = None
                if not target and anchor in self.anchors:
                    dest = self.anchors[anchor] + '#' + anchor
                elif target.endswith('.md'):
                    path = os.path.normpath(os.path.join(os.path.dirname(src), target))
                    if anchor and anchor in self.anchors and path in self.docs:
                        dest = self.anchors[anchor] + '#' + anchor
                    elif path in self.docs and self.docs[path]:
                        dest = self.docs[path]
                if dest:
                    a['href'] = dest
                else:   # somewhere outside the book: the words, without the link
                    a.unwrap()

    def write(self, out_dir, date):
        self._links()
        os.makedirs(out_dir, exist_ok=True)
        path = os.path.join(out_dir, self.name)
        ident = 'urn:uuid:' + str(uuid.uuid5(uuid.NAMESPACE_URL, REPO + '/' + self.name))
        stamp = date.strftime('%Y-%m-%dT%H:%M:%SZ')
        zt = date.timetuple()[:6]
        if zt[0] < 1980:
            zt = (1980, 1, 1, 0, 0, 0)

        def put(z, name, data, stored=False):
            info = zipfile.ZipInfo(name, date_time=zt)
            info.compress_type = zipfile.ZIP_STORED if stored else zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            z.writestr(info, data)

        def xhtml(title, body):
            return ('<?xml version="1.0" encoding="utf-8"?>\n<!DOCTYPE html>\n'
                    '<html xmlns="http://www.w3.org/1999/xhtml" xmlns:epub="http://www.idpf.org/2007/ops" '
                    'lang="en-GB" xml:lang="en-GB">\n<head>\n<meta charset="utf-8"/>\n'
                    '<title>%s</title>\n<link rel="stylesheet" type="text/css" href="style.css"/>\n</head>\n'
                    '<body>\n%s\n</body>\n</html>\n') % (html.escape(title), body)

        with zipfile.ZipFile(path, 'w') as z:
            put(z, 'mimetype', 'application/epub+zip', stored=True)
            put(z, 'META-INF/container.xml',
                '<?xml version="1.0" encoding="utf-8"?>\n'
                '<container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">\n'
                '<rootfiles><rootfile full-path="OEBPS/content.opf" media-type="application/oebps-package+xml"/>'
                '</rootfiles>\n</container>\n')
            # the title page
            # the title itself is left to the reader, which shows it already
            title_body = ''
            if self.subtitle:
                title_body += '<p class="subtitle">%s</p>\n' % html.escape(self.subtitle)
            title_body += self.preamble.decode(formatter='minimal')
            title_body += '<p>CalcForth %s, %s</p>\n<p><a href="%s">%s</a></p>\n' % (
                html.escape(version()), date.strftime('%d %B %Y').lstrip('0'), REPO, REPO)
            put(z, 'OEBPS/title.xhtml', xhtml(self.title, title_body))
            for fname, title, frag, _ in self.parts:
                put(z, 'OEBPS/' + fname, xhtml(title, frag.decode(formatter='minimal')))
            # the contents, EPUB 3 and EPUB 2
            nav = ['<nav epub:type="toc" id="toc"><h1>Contents</h1><ol>']
            ncx = []
            for i, (fname, title, _, _) in enumerate(self.parts):
                nav.append('<li><a href="%s">%s</a></li>' % (fname, html.escape(title)))
                ncx.append('<navPoint id="np%d" playOrder="%d"><navLabel><text>%s</text></navLabel>'
                           '<content src="%s"/></navPoint>' % (i + 1, i + 1, html.escape(title), fname))
            nav.append('</ol></nav>')
            put(z, 'OEBPS/nav.xhtml', xhtml('Contents', '\n'.join(nav)))
            put(z, 'OEBPS/toc.ncx',
                '<?xml version="1.0" encoding="utf-8"?>\n'
                '<ncx xmlns="http://www.daisy.org/z3986/2005/ncx/" version="2005-1">\n'
                '<head><meta name="dtb:uid" content="%s"/></head>\n<docTitle><text>%s</text></docTitle>\n'
                '<navMap>\n%s\n</navMap>\n</ncx>\n' % (ident, html.escape(self.title), '\n'.join(ncx)))
            put(z, 'OEBPS/style.css', CSS)
            for src, name in self.images.items():
                with open(src, 'rb') as f:
                    put(z, 'OEBPS/' + name, f.read(), stored=True)
            # the package: the parts first, so a reader that keeps a short list still finds them
            items = ['<item id="nav" href="nav.xhtml" media-type="application/xhtml+xml" properties="nav"/>',
                     '<item id="ncx" href="toc.ncx" media-type="application/x-dtbncx+xml"/>',
                     '<item id="title" href="title.xhtml" media-type="application/xhtml+xml"/>']
            spine = ['<itemref idref="title"/>']
            for i, (fname, _, _, _) in enumerate(self.parts):
                items.append('<item id="p%d" href="%s" media-type="application/xhtml+xml"/>' % (i + 1, fname))
                spine.append('<itemref idref="p%d"/>' % (i + 1))
            items.append('<item id="css" href="style.css" media-type="text/css"/>')
            for i, name in enumerate(self.images.values()):
                kind = 'image/png' if name.endswith('.png') else 'image/jpeg' if name.endswith(('.jpg', '.jpeg')) else 'image/gif'
                items.append('<item id="i%d" href="%s" media-type="%s"/>' % (i + 1, name, kind))
            put(z, 'OEBPS/content.opf',
                '<?xml version="1.0" encoding="utf-8"?>\n'
                '<package xmlns="http://www.idpf.org/2007/opf" version="3.0" unique-identifier="bookid" xml:lang="en-GB">\n'
                '<metadata xmlns:dc="http://purl.org/dc/elements/1.1/">\n'
                '<dc:identifier id="bookid">%s</dc:identifier>\n<dc:title>%s</dc:title>\n'
                '<dc:creator>%s</dc:creator>\n<dc:language>en-GB</dc:language>\n'
                '<dc:publisher>CalcForth</dc:publisher>\n<dc:rights>MIT licence</dc:rights>\n'
                '<meta property="dcterms:modified">%s</meta>\n</metadata>\n'
                '<manifest>\n%s\n</manifest>\n<spine toc="ncx">\n%s\n</spine>\n</package>\n'
                % (ident, html.escape(self.title), AUTHOR, stamp, '\n'.join(items), '\n'.join(spine)))
        return path


# --------------------------------------------------------------------------
# CalcForth's books
# --------------------------------------------------------------------------

def app_guides():
    """apps/README.md, then each folder's guide, in the order the README lists them."""
    order = []
    with open(os.path.join(ROOT, 'apps/README.md'), encoding='utf-8') as f:
        for m in re.finditer(r'\]\(([a-z]+)/README\.md\)', f.read()):
            if m.group(1) not in order:
                order.append(m.group(1))
    for path in sorted(glob.glob(os.path.join(ROOT, 'apps/*/README.md'))):
        name = os.path.basename(os.path.dirname(path))
        if name not in order:
            order.append(name)
    return [os.path.join(ROOT, 'apps', n, 'README.md') for n in order
            if os.path.exists(os.path.join(ROOT, 'apps', n, 'README.md'))]


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('-o', '--out', default=os.path.join(ROOT, 'build', 'epub'))
    args = ap.parse_args()
    epoch = os.environ.get('SOURCE_DATE_EPOCH')
    date = datetime.datetime.fromtimestamp(int(epoch) if epoch else time.time(), datetime.timezone.utc)
    v = version()

    book = Book('Programming the PicoCalc in Forth', 'programming-the-picocalc-in-forth.epub')
    book.add_document(os.path.join(ROOT, 'docs/book/README.md'), split_level=2, skip_titles=('Contents',), drop_h1=True)

    manual = Book('CalcForth manual', 'calcforth-manual.epub', 'Every word, and how the PicoCalc does things')
    manual.add_document(os.path.join(ROOT, 'docs/MANUAL.md'), split_level=2, drop_h1=True)

    apps = Book('CalcForth apps', 'calcforth-apps.epub', 'The menu and its programs')
    apps.add_document(os.path.join(ROOT, 'apps/README.md'), part_title='Overview', drop_h1=True)
    for path in app_guides():
        apps.add_document(path)
    apps.add_document(os.path.join(ROOT, 'apps/lib/README.md'), part_title='The apps library')

    readme = Book('CalcForth: read me', 'calcforth-readme.epub', 'What it is, what has changed, and how it is made')
    readme.add_document(os.path.join(ROOT, 'README.md'), split_level=2, drop_h1=True)
    readme.add_document(os.path.join(ROOT, 'CHANGELOG.md'), part_title='Changes')
    for extra, title in (('docs/book/pdf/README.md', 'Making the book'),):
        if os.path.exists(os.path.join(ROOT, extra)):
            readme.add_document(os.path.join(ROOT, extra), part_title=title)

    for b in (book, manual, apps, readme):
        path = b.write(args.out, date)
        print('%s: %d parts, %d pictures, %d KB' % (os.path.relpath(path, ROOT), len(b.parts), len(b.images),
                                                     (os.path.getsize(path) + 1023) // 1024))


if __name__ == '__main__':
    main()
