---
status: done
---

# Phase 8 - Name the book in the repo's docs

## Overview

The repo's docs say where things live; the book is one more thing.
Context: [`00_start.md`](00_start.md) Q1.

## Plan

- `docs/project-structure.md`: the book's folder in the tree, one line.
- `docs/README.md`: one index line to `marl-book/README.md`.
  Both are small edits: `docs/README.md` is a conflict file with the other worktree.

## Done when

- Both lines exist; the spec and plans checks pass.

## What the implementation found

- `docs/README.md` has no section for reading matter, so the book gets a new `### Reading` section before "Plans and history".
- `plans.py check --citations` finds no doc pointing at a plan.
