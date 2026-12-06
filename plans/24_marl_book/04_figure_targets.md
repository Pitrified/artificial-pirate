---
status: planned
---

# Phase 4 - Two figure targets

## Overview

The reading copy embeds the figure crops, which on the Kindle are much easier than a page pointer.
A second target references them instead, so the book could be published without images we hold no licence for.
Context: [`00_start.md`](00_start.md) Q9; depends on [`03_guide_and_licence.md`](03_guide_and_licence.md).

## Goals

1. `./build book` embeds the figures, as today, into `dist/marl-for-pirates.epub`.
2. `./build book --refs` writes `dist/marl-for-pirates-refs.epub`, where each `pdf:` figure is its caption and "(figure on PDF p. N)", and needs no PDF.

## Plan

- One flag through `to_xhtml`; the figure handler picks the markup. No other mode.
- The README's build section names both targets and which one may be published.

## Done when

- Both EPUBs build; the refs EPUB holds no `f_*.png` (listed from the zip) and builds with `source/` moved away.
- The book check and the spec and plans checks pass.
