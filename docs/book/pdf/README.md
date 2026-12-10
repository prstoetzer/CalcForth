# The book as a PDF

`build.py` typesets [Programming the PicoCalc in Forth](../README.md) as a PDF:
a cover, contents with page numbers, part and chapter openers, highlighted
listings, numbered figures, and page references between the exercises and
their answers. From the top of the repository:

```sh
make book
```

writes `build/book/programming-the-picocalc-in-forth.pdf`. The first run
downloads the fonts into `build/book/fonts`.

## What it needs

- Python 3 with `markdown`, `beautifulsoup4`, `weasyprint` and `pypdf`
  (`pip install markdown beautifulsoup4 weasyprint pypdf`). WeasyPrint needs
  Pango: on a Mac, `brew install pango`.
- The fonts Charis SIL, Fira Sans and JetBrains Mono NL, all under the SIL
  Open Font License. `make book` downloads them from Google Fonts and the
  JetBrains Mono release on GitHub. To use installed copies instead, run
  `python3 docs/book/pdf/build.py` without `--fetch-fonts`.

`python3 docs/book/pdf/build.py -o other.pdf` writes the PDF somewhere else,
and `--html book.html` also saves the HTML that is typeset.

## Layout

`book.css` sets the page: 7 × 9.25 in, mirrored margins, chapters starting on
right-hand pages. Code is set in 7.8 pt JetBrains Mono, and `build.py` wraps
listing lines longer than 78 characters, marking the continuation with ↪.
If the code font, its size or the margins change, change `CODE_COLS` in
`build.py` to match.

The parts come from the book's contents list, the chapter and section titles
from its headings, and the figure captions from the images' alt text.
