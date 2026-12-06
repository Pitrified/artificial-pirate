---
status: planned
---

# Phase 1 - Import the source unchanged

## Overview

The book's source comes into the repo exactly as written, in one commit, so every later change shows as a diff against it.
Context: [`00_start.md`](00_start.md) Q1, Q2.

## Goals

1. `docs/marl-book/` holds `chapters/` (12 files), `build.py`, `build` (executable) and `plan.md`, byte for byte as in `~/Documents/books/marl-pirates`.
2. `docs/marl-book/.gitignore` ignores `cache/`, `dist/` and `source/`.

## Plan

- Copy with `cp -p` (keeps the executable bit on `build`); do not copy `cache/` or `dist/`.
- `diff -r` the copied files against the old folder: no difference.
- Commit the source and the `.gitignore`: "docs/marl-book: the MARL study book, imported as written".
  The message names the gates run (spec check, plans check) and why the Unity gates are not (Q6).

## Out of scope

- Any edit to the copied files: the path to the PDF is phase 2, `plan.md` is phase 3.

## Done when

- `diff -r` shows the 15 files identical; `git ls-files docs/marl-book` lists 16 files (with the `.gitignore`), and `build` is mode 100755.
- `python3 Tools/spec_check.py` and `python3 Tools/plans.py check` pass.
