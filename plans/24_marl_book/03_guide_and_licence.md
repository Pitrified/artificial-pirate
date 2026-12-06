---
status: done
---

# Phase 3 - The guide and the licence

## Overview

`plan.md` was the brief for the writers of each chapter; in the repo it becomes the book's `README.md`.
The licence is stated in the book's folder and in the book itself.
Context: [`00_start.md`](00_start.md) Q4, Q5, Q10, the "Licence" section; depends on [`02_build_in_repo.md`](02_build_in_repo.md).

## Goals

1. `docs/marl-book/README.md` (renamed from `plan.md` with `git mv`, so the history follows): what the book is, how to set up `source/` and build, the table of contents, how a chapter is written.
2. Numbers that will go stale soon are gone from the guide and stated in general terms; the guide keeps that as a rule for writers. It names `docs/systems/` as the reference for the game's numbers.
3. `docs/marl-book/LICENSE.md`: our text under CC BY-NC-SA 4.0; the textbook's full citation and its own licence (CC BY-NC-ND, the work in full only); figure crops, when embedded, are the textbook's and not under our licence; the EPUB is never part of the app.
4. The EPUB's title page carries the licence line and the textbook citation; the OPF has `dc:rights`.
5. The two longest verbatim runs (chapter 1's RL definition, chapter 4's minimax statement) are quoted, with their PDF page.

## Plan

- Rewrite the guide's paths (the PDF in `source/`, commands run from `docs/marl-book/`), drop the per-chapter word budgets' history and the 2026-12-05 correction note, and replace per-ship numbers in "The game" with what is stable (four ship types, the kinematic `SetInput`, guns that fire on their own, forts outrange ships) and a pointer to `docs/systems/`.
- Look up a stable public link to the authors' free PDF (the authors' site) and cite it if it holds; otherwise cite the MIT Press edition only.
- `build.py`: add `RIGHTS` beside `AUTHOR`, used by the title page and `dc:rights`.
- `./build check chapters/*.md` and `./build book` pass; read the title page in the built EPUB.
- Commit the guide and licence, then the chapter quotations, as two commits.

## Out of scope

- The chapters' own game numbers (00_start Q11, taken as a: checked in a later tweak if named).

## Done when

- The guide holds no per-ship speed, turn rate, gun count or other tuning number; grep for `m/s` and `°/s` in `README.md` finds none.
- The built EPUB's title page and OPF show the licence; the book check and the spec and plans checks pass.

## What the implementation found

- The authors' site <https://www.marl-book.com> offers the complete PDF free at `/download/` and states CC BY-NC-ND 4.0, © MIT Press; the citation uses it.
- Chapter 4's sentence said "every finite two-agent zero-sum normal-form game"; the textbook (PDF p. 95) has no "finite". The quotation now follows the textbook word for word.
- `LICENSE.md` covers the text only. A first draft put `build.py` under CC BY-NC-SA too; dropped, since CC advises against its licences for code and no one decided a code licence. The script is unlicensed (all rights reserved), as is the rest of the repo.
