"""Build the MARL-for-pirates guide: markdown chapters -> EPUB 3, offline.

Run through ./build (uv supplies markdown and matplotlib):
    ./build check chapters/03_games.md    render one chapter's maths and figures, report failures
    ./build figure 118 160,300,1240,900 out.png   preview a crop of a PDF page (1400 px wide render)
    ./build book                          build dist/marl-for-pirates-<version>.epub (and .azw3 with calibre), print word counts
    ./build book --refs                   build dist/marl-for-pirates-refs-<version>.epub: figures as PDF page references, no PDF needed

Chapter syntax beyond plain markdown:
    $$ ... $$            display formula, on its own lines (matplotlib mathtext, a LaTeX subset)
    $ ... $              inline formula; prefer plain Unicode for single symbols
    ![caption](pdf:N)                    the whole PDF page N as a figure
    ![caption](pdf:N:x0,y0,x1,y1)        a crop of PDF page N, in pixels of its 1400 px wide render
"""

from __future__ import annotations

import hashlib
import html
import re
import shutil
import subprocess
import sys
import uuid
import zipfile
from pathlib import Path

import markdown
import matplotlib

matplotlib.use("Agg")
from matplotlib import mathtext  # noqa: E402
from matplotlib.font_manager import FontProperties  # noqa: E402

ROOT = Path(__file__).resolve().parent
CHAPTERS = ROOT / "chapters"
CACHE = ROOT / "cache"
DIST = ROOT / "dist"
PDF = ROOT / "source" / "Albrecht, Christianos, Schaefer - Multi-Agent Reinforcement Learning.pdf"
TITLE = "MARL for Pirates"
# Bumped by hand before building a copy to read; shown in the file name, the title and the title page.
VERSION = "0.0.2"
SUBTITLE = "A field guide to multi-agent reinforcement learning, for artificial-pirate"
AUTHOR = "Claude, from Albrecht, Christianos and Schaefer (MIT Press, 2024)"
RIGHTS = "Text: CC BY-NC-SA 4.0. Free; not part of the artificial-pirate app."
SOURCE = ("Summarises Albrecht, Christianos and Schäfer, Multi-Agent Reinforcement Learning: "
          "Foundations and Modern Approaches, MIT Press, 2024 (CC BY-NC-ND 4.0; free PDF at www.marl-book.com). "
          "Figure crops are the textbook's, not under this book's licence.")

MATH_DPI = 200
MATH_PT = 12
# Formulas are drawn this many times the text's size, at as many times the dpi: at 1x they read too small on a Kindle.
MATH_SCALE = 1.15
RENDER_WIDTH = 1400

DISPLAY_RE = re.compile(r"^\$\$\s*\n?(.+?)\n?\s*\$\$\s*$", re.M | re.S)
INLINE_RE = re.compile(r"(?<![\\$])\$(?!\$)([^$\n]+?)(?<!\\)\$")
FIG_RE = re.compile(r"!\[([^\]]*)\]\(pdf:(\d+)(?::(\d+),(\d+),(\d+),(\d+))?\)")
FENCE_RE = re.compile(r"^```.*?^```\s*$", re.M | re.S)

matplotlib.rcParams["mathtext.fontset"] = "stix"


class FormulaError(ValueError):
    """A formula that matplotlib mathtext cannot render."""


class FigureError(ValueError):
    """A figure reference whose page or crop box is invalid."""


class MissingTextbookError(FigureError):
    """The textbook PDF that figures are cropped from is not in source/."""


def render_formula(tex: str) -> tuple[str, float, float]:
    """Render `tex` to a cached PNG; return its name, height and depth in em."""
    key = hashlib.sha1(f"{MATH_SCALE}:{tex}".encode()).hexdigest()[:16]
    out = CACHE / f"m_{key}.png"
    meta = CACHE / f"m_{key}.txt"
    if not out.exists() or not meta.exists():
        CACHE.mkdir(exist_ok=True)
        try:
            depth = mathtext.math_to_image(
                f"${tex}$", out, prop=FontProperties(size=MATH_PT), dpi=MATH_DPI * MATH_SCALE, format="png"
            )
        except Exception as exc:  # mathtext raises ValueError and friends with a parse message
            out.unlink(missing_ok=True)
            raise FormulaError(f"{tex!r}: {str(exc).splitlines()[0]}") from exc
        from PIL import Image

        height_px = Image.open(out).size[1]
        px_per_em = MATH_DPI * MATH_PT / 72
        meta.write_text(f"{height_px / px_per_em:.3f} {depth * MATH_DPI * MATH_SCALE / 72 / px_per_em:.3f}")
    height_em, depth_em = (float(v) for v in meta.read_text().split())
    return out.name, height_em, depth_em


def render_figure(page: int, box: tuple[int, int, int, int] | None, out: Path) -> None:
    """Render PDF page `page` at 1400 px wide, cropped to `box` when given."""
    if not PDF.exists():
        raise MissingTextbookError(f"figures need the textbook PDF at {PDF}")
    if not 1 <= page <= 395:
        raise FigureError(f"page {page} is outside 1..395")
    cmd = ["pdftoppm", "-png", "-singlefile", "-f", str(page), "-l", str(page),
           "-scale-to-x", str(RENDER_WIDTH), "-scale-to-y", "-1"]
    if box:
        x0, y0, x1, y1 = box
        if not (0 <= x0 < x1 <= RENDER_WIDTH and 0 <= y0 < y1 <= 2100):
            raise FigureError(f"crop {box} is outside the 1400x2100 page")
        cmd += ["-x", str(x0), "-y", str(y0), "-W", str(x1 - x0), "-H", str(y1 - y0)]
    subprocess.run([*cmd, str(PDF), str(out.with_suffix(""))], check=True)


def figure_name(page: int, box) -> str:
    return f"f_{page}_{'_'.join(map(str, box))}.png" if box else f"f_{page}.png"


def to_xhtml(md_text: str, errors: list[str], refs: bool = False) -> tuple[str, list[str]]:
    """Markdown with formulas and figures -> XHTML body; returns body and image names.

    With `refs`, a figure becomes its caption and a PDF page reference instead of a crop.
    """
    images: list[str] = []
    slots: dict[str, str] = {}

    def slot(markup: str) -> str:
        key = f"SLOT{len(slots):05d}X"
        slots[key] = markup
        return key

    def display(m: re.Match) -> str:
        tex = " ".join(m.group(1).split())
        try:
            name, h, _ = render_formula(tex)
        except FormulaError as exc:
            errors.append(str(exc))
            return slot(f'<p class="err">{html.escape(tex)}</p>')
        images.append(name)
        return "\n\n" + slot(
            f'<div class="eq"><img src="img/{name}" alt="{html.escape(tex)}" style="height:{h:.2f}em"/></div>'
        ) + "\n\n"

    def inline(m: re.Match) -> str:
        tex = m.group(1)
        try:
            name, h, d = render_formula(tex)
        except FormulaError as exc:
            errors.append(str(exc))
            return slot(f"<code>{html.escape(tex)}</code>")
        images.append(name)
        return slot(
            f'<img class="im" src="img/{name}" alt="{html.escape(tex)}" '
            f'style="height:{h:.2f}em;vertical-align:-{d:.2f}em"/>'
        )

    def figure(m: re.Match) -> str:
        caption, page = m.group(1), int(m.group(2))
        if refs:
            return "\n\n" + slot(
                f"<p class=\"figref\"><i>{html.escape(caption)}</i> (figure on book PDF p. {page})</p>"
            ) + "\n\n"
        box = tuple(int(m.group(i)) for i in range(3, 7)) if m.group(3) else None
        name = figure_name(page, box)
        out = CACHE / name
        try:
            if not out.exists():
                CACHE.mkdir(exist_ok=True)
                render_figure(page, box, out)
        except (FigureError, subprocess.CalledProcessError) as exc:
            errors.append(f"figure p.{page} {box}: {exc}")
            return ""
        images.append(name)
        return "\n\n" + slot(
            f'<figure><img src="img/{name}" alt="{html.escape(caption)}"/>'
            f"<figcaption>{html.escape(caption)} (book PDF p. {page})</figcaption></figure>"
        ) + "\n\n"

    # Keep fenced code out of the formula pass.
    md_text = FENCE_RE.sub(lambda m: slot_code(m, slot), md_text)
    md_text = DISPLAY_RE.sub(display, md_text)
    md_text = FIG_RE.sub(figure, md_text)
    md_text = INLINE_RE.sub(inline, md_text)
    body = markdown.markdown(md_text, extensions=["tables", "fenced_code", "sane_lists", "toc"],
                             output_format="xhtml")
    for key, markup in slots.items():
        body = body.replace(f"<p>{key}</p>", markup).replace(key, markup)
    return body, images


def slot_code(m: re.Match, slot) -> str:
    code = m.group(0)
    lines = code.split("\n")
    inner = "\n".join(lines[1:-1]) if lines[-1].strip() == "```" else "\n".join(lines[1:])
    return "\n\n" + slot(f"<pre><code>{html.escape(inner)}</code></pre>") + "\n\n"


def heading_ids(body: str) -> tuple[str, list[tuple[int, str, str]]]:
    """Give h1/h2 stable ids; return the body and (level, id, text) for the nav."""
    heads = []

    def sub(m: re.Match) -> str:
        level, text = int(m.group(1)), m.group(3)
        hid = f"h{len(heads):03d}"
        heads.append((level, hid, re.sub("<[^>]+>", "", text)))
        return f'<h{level} id="{hid}">{text}</h{level}>'

    body = re.sub(r"<h([12])(?: id=\"[^\"]*\")?( [^>]*)?>(.*?)</h\1>", sub, body)
    return body, heads



def keep_with_next(body: str) -> str:
    """Wrap each h2/h3 and the block after it in one block that readers are asked not to split.

    The Kindle ignores page-break-after: avoid on a heading alone, so a heading could end a page.
    """
    nxt = r"<p>.*?</p>|<ol>.*?</ol>|<ul>.*?</ul>|<blockquote>.*?</blockquote>|<table>.*?</table>|<figure>.*?</figure>|<div class=\"eq\">.*?</div>"
    return re.sub(rf"(<h([23])\b[^>]*>(?:(?!</h\2>).)*</h\2>)\s*({nxt})", r'<div class="keep">\1\3</div>', body, flags=re.DOTALL)


CSS = """
body { font-family: serif; line-height: 1.45; margin: 0 0.4em; }
h1 { font-size: 1.5em; margin: 1.2em 0 0.6em; page-break-before: always; }
h2 { font-size: 1.2em; margin: 1.2em 0 0.4em; }
h3 { font-size: 1.05em; margin: 1em 0 0.3em; }
h1, h2, h3 { page-break-after: avoid; break-after: avoid; }
.keep { page-break-inside: avoid; break-inside: avoid; }
p { margin: 0.4em 0; }
.eq { text-align: center; margin: 0.6em 0; }
.eq img { max-width: 100%; }
img.im { max-width: 100%; }
figure { margin: 0.8em 0; text-align: center; }
figure img { max-width: 100%; }
figcaption { font-size: 0.85em; font-style: italic; }
blockquote { margin: 0.8em 0; padding: 0.4em 0.7em; border-left: 0.25em solid #555; background: #f2f2f2; }
table { border-collapse: collapse; margin: 0.6em 0; font-size: 0.9em; }
th, td { border: 1px solid #888; padding: 0.2em 0.4em; vertical-align: top; }
code, pre { font-family: monospace; font-size: 0.85em; }
pre { white-space: pre-wrap; }
.err { color: #a00; }
.figref { text-align: center; margin: 0.8em 0; font-size: 0.9em; }
.title { text-align: center; margin-top: 30%; }
"""


def page(title: str, body: str) -> str:
    return (
        '<?xml version="1.0" encoding="utf-8"?>\n<!DOCTYPE html>\n'
        '<html xmlns="http://www.w3.org/1999/xhtml" xmlns:epub="http://www.idpf.org/2007/ops" lang="en" xml:lang="en">'
        f'<head><title>{html.escape(title)}</title><link rel="stylesheet" href="style.css"/></head>'
        f"<body>{body}</body></html>"
    )


def check(path: Path) -> int:
    errors: list[str] = []
    text = path.read_text(encoding="utf-8")
    body, images = to_xhtml(text, errors)
    words = len(re.sub(r"\$\$.+?\$\$|\$[^$\n]+\$", " ", text, flags=re.S).split())
    for bad in ("—", "–", "--"):
        for n, line in enumerate(text.splitlines(), 1):
            if bad in line and not line.lstrip("> \t").startswith("|"):
                errors.append(f"line {n}: dash {bad!r} not allowed")
    CACHE.mkdir(exist_ok=True)
    preview = CACHE / f"preview_{path.stem}.html"
    preview.write_text(page(path.stem, f"<style>{CSS}</style>" + body.replace('src="img/', 'src="')))
    print(f"{path.name}: {words} words, {len(images)} images, {len(errors)} errors; preview {preview}")
    for e in errors:
        print("  ERROR", e)
    return 1 if errors else 0


def book(refs: bool = False) -> int:
    book_title = f"{TITLE} {VERSION}"
    stem = f"marl-for-pirates{'-refs' if refs else ''}-{VERSION}"
    chapters = sorted(CHAPTERS.glob("*.md"))
    errors: list[str] = []
    parts, nav_items, all_images, total = [], [], [], 0
    for n, ch in enumerate(chapters, 1):
        text = ch.read_text(encoding="utf-8")
        body, images = to_xhtml(text, errors, refs)
        body, heads = heading_ids(body)
        body = keep_with_next(body)
        name = f"c{n:02d}.xhtml"
        title = heads[0][2] if heads else ch.stem
        parts.append((name, title, body))
        nav_items.append((name, heads))
        all_images += images
        words = len(re.sub(r"\$\$.+?\$\$|\$[^$\n]+\$", " ", text, flags=re.S).split())
        total += words
        print(f"  {ch.name:<34} {words:>6} words")
    print(f"  total {total} words, about {total // 300} pages of text")
    if errors:
        for e in errors:
            print("  ERROR", e)
        return 1

    def nav_html() -> str:
        out = []
        for name, heads in nav_items:
            if not heads:
                continue
            subs = "".join(f'<li><a href="{name}#{hid}">{html.escape(t)}</a></li>'
                           for lvl, hid, t in heads[1:] if lvl == 2)
            out.append(f'<li><a href="{name}">{html.escape(heads[0][2])}</a>'
                       + (f"<ol>{subs}</ol>" if subs else "") + "</li>")
        return f"<ol>{''.join(out)}</ol>"

    title_body = (f'<div class="title"><h1 style="page-break-before:auto">{TITLE}</h1>'
                  f"<p>{html.escape(SUBTITLE)}</p><p><i>{html.escape(AUTHOR)}</i></p>"
                  f"<p>Version {VERSION}{' (figures as page references)' if refs else ''}</p>"
                  f"<p><small>{html.escape(RIGHTS)}</small></p><p><small>{html.escape(SOURCE)}</small></p></div>")
    nav = page("Contents", f'<nav epub:type="toc" id="toc"><h1>Contents</h1>{nav_html()}</nav>')
    images = sorted(set(all_images))
    manifest = ['<item id="css" href="style.css" media-type="text/css"/>',
                '<item id="nav" href="nav.xhtml" media-type="application/xhtml+xml" properties="nav"/>',
                '<item id="title" href="title.xhtml" media-type="application/xhtml+xml"/>']
    manifest += [f'<item id="c{i:02d}" href="{name}" media-type="application/xhtml+xml"/>'
                 for i, (name, _, _) in enumerate(parts, 1)]
    manifest += [f'<item id="img{i:04d}" href="img/{im}" media-type="image/png"/>'
                 for i, im in enumerate(images)]
    spine = ['<itemref idref="title"/>', '<itemref idref="nav"/>']
    spine += [f'<itemref idref="c{i:02d}"/>' for i in range(1, len(parts) + 1)]
    book_id = f"urn:uuid:{uuid.uuid5(uuid.NAMESPACE_URL, stem)}"
    opf = (
        '<?xml version="1.0" encoding="utf-8"?>\n'
        '<package xmlns="http://www.idpf.org/2007/opf" version="3.0" unique-identifier="bid">'
        '<metadata xmlns:dc="http://purl.org/dc/elements/1.1/">'
        f'<dc:identifier id="bid">{book_id}</dc:identifier><dc:title>{html.escape(book_title)}</dc:title>'
        f"<dc:creator>{html.escape(AUTHOR)}</dc:creator><dc:language>en</dc:language>"
        f"<dc:rights>{html.escape(RIGHTS)}</dc:rights><dc:source>{html.escape(SOURCE)}</dc:source>"
        '<meta property="dcterms:modified">2026-12-05T00:00:00Z</meta>'
        f"</metadata><manifest>{''.join(manifest)}</manifest><spine>{''.join(spine)}</spine></package>"
    )
    container = (
        '<?xml version="1.0"?><container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">'
        '<rootfiles><rootfile full-path="OEBPS/content.opf" media-type="application/oebps-package+xml"/>'
        "</rootfiles></container>"
    )
    DIST.mkdir(exist_ok=True)
    out = DIST / f"{stem}.epub"
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as zf:
        # mimetype first and stored: readers find it by byte offset.
        zf.writestr("mimetype", "application/epub+zip", compress_type=zipfile.ZIP_STORED)
        zf.writestr("META-INF/container.xml", container)
        zf.writestr("OEBPS/content.opf", opf)
        zf.writestr("OEBPS/style.css", CSS)
        zf.writestr("OEBPS/nav.xhtml", nav)
        zf.writestr("OEBPS/title.xhtml", page(book_title, title_body))
        for name, title, body in parts:
            zf.writestr(f"OEBPS/{name}", page(title, body))
        for im in images:
            zf.write(CACHE / im, f"OEBPS/img/{im}")
    print(f"wrote {out} ({out.stat().st_size // 1024} KiB, {len(parts)} chapters, {len(images)} images)")
    write_azw3(out)
    return 0


def write_azw3(epub: Path) -> None:
    """Convert `epub` to AZW3 beside it for the Kindle, with calibre's ebook-convert when installed."""
    if shutil.which("ebook-convert") is None:
        print("no AZW3: ebook-convert (calibre) is not installed")
        return
    out = epub.with_suffix(".azw3")
    subprocess.run(["ebook-convert", str(epub), str(out)], check=True, capture_output=True)
    print(f"wrote {out} ({out.stat().st_size // 1024} KiB)")


def main() -> int:
    if len(sys.argv) >= 2 and sys.argv[1] == "check":
        return max(check(Path(p)) for p in sys.argv[2:])
    if len(sys.argv) == 5 and sys.argv[1] == "figure":
        box = tuple(int(v) for v in sys.argv[3].split(","))
        render_figure(int(sys.argv[2]), box, Path(sys.argv[4]).resolve())
        print(f"wrote {sys.argv[4]}")
        return 0
    if len(sys.argv) == 2 and sys.argv[1] == "book":
        return book()
    if len(sys.argv) == 3 and sys.argv[1:] == ["book", "--refs"]:
        return book(refs=True)
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main())
