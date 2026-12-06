# implementation tracking

Bring the "MARL for Pirates" study book from the untracked folder `~/Documents/books/marl-pirates` into the repo, make it build from there, and dismiss the old folder.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- The book lives in `docs/marl-book/`; `cache/`, `dist/` and `source/` (the textbook PDF) are ignored by a `.gitignore` there (`00_start.md` Q1, Q2, Q3).
- Our text is CC BY-NC-SA 4.0, stated in `LICENSE.md` in the book's folder; the book is free and never in the app; the EPUB is not published for now (Q5, Q9, Q10).
- Two build targets: figures embedded (the Kindle reading copy, default) and referenced (fit to publish) (Q9).
- Gates: spec check, plans check, the book's own check and build; no Unity gates, as nothing under `ArtificialPirate/` changes (Q6).
- The old folder is deleted last, after the repo copy is committed and verified (Q7).

## Phases

| #  | Phase                                          | Plan                                                     | Status  |
| -- | ---------------------------------------------- | -------------------------------------------------------- | ------- |
| 1  | Import the source unchanged                    | [`01_import.md`](01_import.md)                           | done    |
| 2  | Build from the repo                            | [`02_build_in_repo.md`](02_build_in_repo.md)             | done    |
| 3  | The guide and the licence                      | [`03_guide_and_licence.md`](03_guide_and_licence.md)     | done    |
| 4  | Two figure targets                             | [`04_figure_targets.md`](04_figure_targets.md)           | done    |
| 5  | Bolder formulas                                | [`05_bolder_formulas.md`](05_bolder_formulas.md)         | done |
| 6  | Split the four widest formulas                 | [`06_split_wide_formulas.md`](06_split_wide_formulas.md) | done |
| 7  | Content tweaks: V's average, the boxed symbol, more watch questions | [`07_content_tweaks.md`](07_content_tweaks.md) | done |
| 8  | Name the book in the repo's docs               | [`08_docs.md`](08_docs.md)                               | done    |
| 9  | Delete the old folder                          | [`09_dismiss_old_folder.md`](09_dismiss_old_folder.md)   | done    |


Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-12-06 : bootstrapped the folder; read the old book folder (12 chapters, 29,101 words; build.py; plan.md; cache 887 files, 6.5 MB; dist EPUB 3.2 MB), raised Q1 to Q8 in `00_start.md`.
- 2026-12-06 : folded in Q3, Q4, Q5, Q7, Q8; checked the licence stance (copyright page, a verbatim 8-word overlap scan: 17 short runs in 28,000 words), raised Q9 to Q11; Q1, Q2, Q6 still open.
- 2026-12-06 : folded in Q1, Q2, Q6 (as recommended), Q9, Q10, Q11; wrote sub-plans 01 to 05, 08 and 09; 06 and 07 wait for the small edits to be named.
- 2026-12-06 : reviewed phase 1, no change; imported the 15 source files byte for byte (diff -r clean, `build` 100755), `.gitignore` for cache, dist, source; commit 02a851e.
- 2026-12-06 : reviewed phase 2, no change; the PDF copied into `source/`, `build.py` reads it there with `MissingTextbookError`; fixed `check` not creating `cache/`; the repo EPUB is identical in content to the old one (410 images byte for byte); ruff's 8 style findings are pre-existing, left.
- 2026-12-06 : reviewed phase 3, no change; `plan.md` became `README.md` (game facts stated without stale numbers, pointing at docs/systems), `LICENSE.md`, licence on the title page and in the OPF (33005e1); the two longest verbatim runs quoted with their pages (chapter 1 p. 49, chapter 4 p. 95).
- 2026-12-06 : reviewed phase 4, no change; `./build book --refs` writes `marl-for-pirates-refs.epub` with figures as PDF page references and no crops, built without the PDF; the README names both targets.
- 2026-12-06 : reviewed phase 5, no change; built the formula-weights sample (6 variants) and sent it; the phase waits for the user's pick on the Kindle.
- 2026-12-06 : phase 5, the comparison as a temporary page in the whole book, converted to MOBI 6 and KF8 and sent; found that calibre's default MOBI 6 halves the formulas' pixel size and drops their baseline offset, KF8 keeps them.
- 2026-12-06 : phase 5, user: only KF8 opens, fonts look alike, formulas too small; sent a one-page KF8 sample of five sizes (1x to 1.6x).
- 2026-12-06 : phase 5, correction to the line above: fonts do matter, size comes first. The KF8-only sample did not open; the only proven format is MOBI 6. Sent the sizes sample and a font-by-size table, each as MOBI 6, joint MOBI 6 + KF8 and AZW3, named by format.
- 2026-12-06 : phase 5, all six test files open; MOBI 6 dropped (no full-screen tables), AZW3 is the Kindle format; sent one AZW3 with STIX and STIX sans by 1x, 1.15x, 1.3x.
- 2026-12-06 : phase 5, STIX at 1.15x in `build.py`, AZW3 written by `./build book` (c566340); 21 display formulas are wider than the line on the Kindle, raised as Q12; waiting on the user's read of the whole book.
- 2026-12-06 : Q12 answered c; phase 6 planned and started: split the four display formulas over 1.2 times the Kindle line.
- 2026-12-06 : reviewed phase 6, no change; split chapter 6's PPO loss and chapter 7's IDQN loss, policy gradient and COMA advantage, each checked against its page image; none of the 122 display formulas is now over 1.16 times the Kindle line, 18 still over it.
- 2026-12-06 : the user removed the 22,000-word budget as a rule and named three edits; phase 7 planned (V's average in chapter 1, the boxed symbol via a test page of the 39 non-ASCII characters, more watch questions), Q13 raised on how many.
- 2026-12-06 : Q13 answered a; reviewed phase 7, no change; goal 1 done: chapter 1 states $V^\pi(s') = \sum_{a'} \pi(a' \mid s') Q^\pi(s', a')$ and why, as the textbook does from eq. 2.19 to 2.20 (PDF p. 56).
- 2026-12-06 : phase 7 goal 3 done: 3 watch questions with answers added to each of chapters 1 to 10 (6 each), by two subagents, reviewed against the chapters; goal 2's symbol test page sent, waiting on the user.
- 2026-12-06 : phase 7 goal 2: the Kindle lacks only `U+2099` (subscript n) of the 38 characters; chapter 4's one use replaced by an inline formula, the guide notes it. The user has read up to chapter 4.
- 2026-12-06 : phase 5 done on the user's read (formulas read well, the wide ones slightly squeezed, accepted); phase 7 goal 2 confirmed on the Kindle; goal 4 added: headings kept with the next paragraph by CSS, waiting on the user's read.
- 2026-12-06 : phase 7 goal 4 read as not working, with the file on the Kindle unknown; the build now stamps the commit (`hash+dirty`) in the file name, title, title page and identifier; goal 4 to be read again on a stamped build.
- 2026-12-06 : correction to the line above: the version is a readable `VERSION = "0.0.1"` in `build.py`, not the commit hash (the user's call); the AZW3 is titled "MARL for Pirates 0.0.1".
- 2026-12-06 : phase 7 goal 4: 0.0.1 still split headings; 0.0.2 keeps each h2/h3 and its next block together (`div.keep`, `page-break-inside: avoid`), 140 of 142 headings; waiting on the user's read.
- 2026-12-06 : phase 7 done. 0.0.2's heading blocks did not work either on the sideloaded AZW3; on the user's call `build.py` is back to 0.0.1 (heading rule kept, wrapping removed). Headings may still end a Kindle page.
- 2026-12-06 : phase 8 done: the book in `docs/project-structure.md`'s tree and in a new Reading section of `docs/README.md`; spec, plans and citations checks pass.
- 2026-12-06 : phase 9 done: the 15 source files of `~/Documents/books/marl-pirates` matched the import commit byte for byte; on the user's word the folder is deleted (textbook and reading copies in `~/Documents/books/` kept). Both `./build book` and `./build book --refs` still build 0.0.1. The plan is done.
