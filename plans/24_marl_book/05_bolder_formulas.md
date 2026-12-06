---
status: planned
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
