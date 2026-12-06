---
status: in progress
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
- Waiting on the user's pick on the Kindle.
