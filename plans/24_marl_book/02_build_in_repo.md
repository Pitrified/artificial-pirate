---
status: planned
---

# Phase 2 - Build from the repo

## Overview

`build.py` looks for the textbook PDF in the folder above its own, which in the repo is `docs/`.
This phase moves that lookup to `source/` beside `cache/` and `dist/`, then shows that the repo builds the same book as the old folder.
Context: [`00_start.md`](00_start.md) Q3, depends on [`01_import.md`](01_import.md).

## Goals

1. `build.py` reads the PDF from `docs/marl-book/source/`, under the file name it has today.
2. A missing PDF is a named error that says where to put it, raised only when a figure needs rendering; formulas build without it.
3. The repo build matches the old `dist/marl-for-pirates.epub`.

## Plan

- Copy the PDF from `~/Documents/books/` into `docs/marl-book/source/` (the original stays).
- In `build.py`: `PDF = ROOT / "source" / "<name>.pdf"`; in `render_figure`, raise a `MissingTextbookError` (a new exception beside `FormulaError` and `FigureError`) when the file is absent, and report it through the existing error list.
  Match the file's style: no new dependencies, no logging library.
- `./build check chapters/*.md`: 0 errors for every chapter.
- `./build book`, then compare with the old EPUB: unzip both into the scratchpad;
  the XHTML, OPF and nav files are identical; the image file names are identical;
  image bytes may differ if uv now resolves another matplotlib, and that is reported, not fixed.
- Lint: `uv run --with ruff ruff check build.py` (the script is not a uv project; no pytest or pyright setup exists for it).
- Commit: "docs/marl-book: the build reads the textbook PDF from source/".

## Out of scope

- Figure targets (phase 4), formula weight (phase 5).

## Done when

- The comparison above holds; any image byte differences are listed in the log with the matplotlib versions.
- With `source/` moved out of the book folder (and back after), `./build book` fails with the named error, and `./build check` on a chapter without figures still passes.
- ruff passes; spec and plans checks pass.
