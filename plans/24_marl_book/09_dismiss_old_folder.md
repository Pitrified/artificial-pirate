---
status: draft
---

# Phase 9 - Delete the old folder

## Overview

The last step, on the user's word, after everything above is committed and verified (`00_start.md` Q7).
Context: [`00_start.md`](00_start.md).

## Plan

- Show `git status` clean and `diff -r` of the old `chapters/` against the repo's import commit (so no late edit in the old folder is lost).
- On the user's word, `rm -r ~/Documents/books/marl-pirates`. The textbook files and the reading copies in `~/Documents/books/` stay.

## Done when

- The folder is gone and the repo builds the book without it.
