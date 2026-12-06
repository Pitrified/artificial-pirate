---
status: done
---

# Phase 5 - Bolder formulas

## Overview

The formula images are too thin to read on the Kindle.
They are rendered by matplotlib mathtext with the STIX font at 12 pt and 200 dpi, on an opaque white background, then scaled by the reader to the text's em height.
Context: [`00_start.md`](00_start.md) Q11.

## Goals

1. Formulas read clearly on the user's Kindle, at the font size they read at.

## Plan

- Build a sample page with a few formulas from chapter 1 and 4 (a sum, a fraction, an arg max, inline symbols) in three or four variants, side by side:
  the `dejavusans` and `stixsans` mathtext font sets; STIX with each glyph thickened in post (a 1 px dilation of the dark pixels); a higher point size with the same em height.
- The user picks one on the Kindle; that variant goes into `build.py` and the cache key, so old PNGs are not reused.
- Rebuild the reading copy.

## Out of scope

- Figure crops, text font.

## Done when

- The user has read the rebuilt EPUB on the Kindle and calls the formulas readable (their run, not the agent's).
- The book check and the spec and plans checks pass.

## What the implementation found

- The sample is `dist/formula-weights.epub` (ignored), built by a scratch script outside the repo that reuses `build.py`'s page and CSS: one chapter per variant, four inline and five display formulas each, at the book's 12 pt and 200 dpi.
  Variants: A today (STIX); B DejaVu Sans; C STIX sans; D STIX with strokes grown about 1 px (a 3 px minimum filter); E STIX with grey edges pushed toward black; F DejaVu Sans grown about 1 px.
  Seen side by side on the PC, D and F are clearly heavier, E slightly darker than A, B and C about A's weight in a sans face.
- The user asked for the comparison inside the book and as MOBI: a scratch script copies the built EPUB and inserts a temporary "Formula weights" page after the contents (A to F inline in one sentence, then 4 display formulas six ways each); `ebook-convert` (calibre 9.2.1, installed) makes the MOBI. Neither is committed.
- calibre's default MOBI output (MOBI 6) re-encodes every formula PNG as JPEG and fixes its size in pixels: a 33 px tall inline formula becomes `height: 16px`, and the baseline offset is lost. That halving is likely a large part of why the formulas read thin on the Kindle, separate from the font.
  With `--mobi-file-type new` (KF8) the em height and baseline offset survive (`height: 0.99em; vertical-align: -0.25em`); the images are still JPEG. Both MOBIs were sent.
- The user's read: they thought only the KF8 MOBI opened; the formulas' first problem is size; fonts do matter, and are the second step after size.
- Second sample: one page only (250 KB), titled "MARL formula sizes (KF8)", STIX at 1, 1.15, 1.3, 1.45 and 1.6 times the text's em, each rendered at that many times the dpi so it stays sharp.
- The one-page KF8-only sample did not open on the Kindle. Header check of what was sent: the field guide that worked (made 2026-12-05) and `marl-for-pirates-weights.mobi` are MOBI 6; `marl-for-pirates-weights-kf8.mobi` and `formula-sizes-kf8.mobi` are KF8-only (MOBI header version 8). The two weights files had different ids but the same title, so which one opened is not known.
  The one format known to work is MOBI 6.
- Third round, in `dist/kindle-tests/` (ignored), the format in both the file name and the title the Kindle shows:
  the sizes sample and a new font table (rows: STIX, STIX sans, DejaVu Sans, DejaVu Serif, Computer Modern, STIX thickened; columns: 1x, 1.3x, 1.6x; three symbols between letters in each cell),
  each as MOBI 6 (`--mobi-file-type old`), joint MOBI 6 + KF8 (`both`, checked: a BOUNDARY record) and AZW3.
- The user's read of the third round: all six files open (the earlier failure is not explained). MOBI 6 does not let a table be tapped open full screen, so it is dropped; AZW3 and joint read the same. The book's Kindle format is AZW3.
- Fourth round: one AZW3, "MARL STIX x sizes [AZW3]", STIX and STIX sans at 1x, 1.15x and 1.3x (A to F): a table of three symbols per cell, then each combination in a sentence and three display formulas.
- The user chose STIX at 1.15x. `build.py` has `MATH_SCALE = 1.15` (the dpi and the em height both scale; the cache key includes the scale), and `./build book` writes an AZW3 beside the EPUB when `ebook-convert` is installed (c566340).
- The user's note: at their Kindle font size, chapter 1's Bellman equation for V fills about the whole line; longer ones are shrunk to fit. A width scan against it (rendered widths): 21 of the 119 display formulas are wider, the widest 1.41 times (chapter 7's policy gradient); by chapter 1: 3, 2: 3, 3: 1, 5: 4, 6: 2, 7: 6, 8: 2. The guide now says to split a formula longer than that; the existing 21 are `00_start.md` Q12.
- The user's read (2026-12-06, up to chapter 4 and beyond): the formulas read well; the wide ones are a little squeezed, accepted.
