---
status: done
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
- ruff reports nothing on the changed lines; spec and plans checks pass.

## What the implementation found

- `check` wrote its preview into `cache/` without creating it; the old folder always had a `cache/`, so the first run in the repo failed on chapter 0. Fixed at the source: `check` creates `cache/` first.
- The repo EPUB matches the old one in every file, the 410 images byte for byte; only the zip's timestamps differ.
- With `source/` moved away and the figure crops removed from `cache/`, `check` on chapter 9 reports `figures need the textbook PDF at .../source/...`; chapters 0 and 11 (no figures) pass.
- `ruff check` (default rules, and `--isolated`) reports 8 findings, all style (`re.M` for `re.MULTILINE`, two unused `noqa`), on lines the import brought in and this phase did not touch; the original file has the same 8. Left as written: restyling the imported script is not this phase.
