---
status: done
---

# Phase 7 - Content tweaks

## Overview

Three small edits the user named after reading the book on the Kindle.
There is no word budget any more; each addition is as long as it needs to be and no longer.
Context: [`00_start.md`](00_start.md) Q11, Q13.

## Goals

1. **The step to a Bellman equation in Q alone** (chapter 1, line 170, "Replacing $V^\pi(s')$ by its average over actions").
   The text jumps from $Q^\pi$ written with $V^\pi(s')$ to $Q^\pi$ alone. Add a couple of lines and one formula block:
   the value of a state is the policy-weighted average of its action values, $V^\pi(s') = \sum_{a' \in A} \pi(a' \mid s') Q^\pi(s', a')$,
   because from $s'$ the agent picks $a'$ with probability $\pi(a' \mid s')$ and then earns $Q^\pi(s', a')$ in expectation; substituting it gives the equation that follows.
   Check against the textbook's page (PDF p. 54 to 56) and say there if the book derives it the same way.
2. **The symbol shown as a box with four digits.** A Kindle draws a character its font lacks as a box with the code point in hex.
   The chapters use 38 distinct non-ASCII characters (a first count said 39). The code points made of digits only, so the likeliest: subscripts and superscripts `U+2099` ₙ, `U+2081` ₁, `U+2076` ⁶, `U+2079` ⁹;
   `U+0304` (a combining macron, chapter 1 line 34, in "S̄ ⊂ S"); `U+2286` ⊆, `U+2282` ⊂, `U+2032` ′, `U+2248` ≈, `U+2208` ∈, `U+2212` −, `U+2192` →.
   (`U+1D62` ᵢ and `U+1D57` ᵗ are as rare but have letters in their codes.)
   - A one-page AZW3 lists all 38, each with its code point and name in ASCII; the user marks those drawn as boxes.
   - Each one that fails is replaced where it occurs: by an inline formula (`$\bar{S} \subset S$`, `$x_n$`), or by plain text where that reads as well.
   - The guide gets a line listing the characters to avoid.
3. **More watch questions**: 3 more in each of chapters 1 to 10, 6 each (Q13 a), each with a short answer under `### Answers`, in the chapter's style: a concrete question about the pirates or the theory, not a recall quiz.

4. **Headings kept with their paragraph** (added 2026-12-06 by the user, "if the solution is easy"): some headings fall at the bottom of a Kindle page, split from what follows. The CSS asks the reader not to break a page right after `h1` to `h3`.

## Plan

- One commit per goal; `./build check` on each chapter touched, `./build book`.
- Goal 2 waits on the user's read of the test page; goals 1 and 3 do not.

## Out of scope

- Other content changes; the 18 display formulas slightly wider than the Kindle line (Q12 c).

## Done when

- Goal 1: the new lines and block are in, checked against the page.
- Goal 2: the AZW3 rebuilt with the replacements shows no box on the user's Kindle (their read).
- Goal 3: every chapter in Q13's answer has its new questions and answers.
- Goal 4: the user sees fewer headings stranded at a page's foot, or says the Kindle ignores the rule (their read). Closed the second way.
- The book check and the spec and plans checks pass.

## What the implementation found

- Goal 1 (94ef6aa): the textbook makes the same step (PDF p. 56, from eq. 2.19 to 2.20): the inner sum of V's Bellman equation is Q's.
- Goal 3: written by two subagents in parallel (chapters 1 to 5 and 6 to 10), every new question and answer read against its chapter by the main agent; each answer rests on a statement the chapter already makes (for example chapter 10's CoastRunners and time-out answers repeat its own hedges). Chapters 1 to 10 now have 6 watch questions each; the new text adds no new non-ASCII character.
- Goal 2: the symbol test page (`dist/kindle-tests/symbol-test-AZW3.azw3`, made by a scratch script from the chapters at HEAD) showed one box of 38: `U+2099` ₙ, used once, in chapter 4's joint policy. That tuple is now an inline formula, and the guide names the character and says to check a new symbol on the Kindle first. The user read chapter 4 in the rebuilt AZW3: the joint policy reads well.
- Goal 4: `h1, h2, h3 { page-break-after: avoid; break-after: avoid; }` in the CSS. calibre keeps `page-break-after: avoid` in the AZW3 (checked by converting it back to EPUB); the earlier AZW3 had no such rule. Whether the Kindle honours it is the user's read.
- First read of goal 4: "does not work", with no way to tell whether the Kindle held the new file. So the build now stamps a version into the file name, the title the Kindle shows, the title page and the EPUB identifier (one book per version on the device). A first try used the commit hash; the user wants a readable number, so it is `VERSION = "0.0.1"` in `build.py`, bumped by hand before a copy to read. That try also showed the chapter loop in `book()` reuses the name `title`, so the book's own title variable is `book_title`. Goal 4 is read again on a stamped build.
- Second read of goal 4, on 0.0.1: headings still split from their text (chapter 4's "Minimax"). The Kindle ignores `page-break-after: avoid` on a heading.
  0.0.2 wraps each `h2`/`h3` and the block after it (a paragraph, list, box, table, figure or display formula) in a `div.keep` with `page-break-inside: avoid`; 140 of the 142 headings are wrapped, the other two are followed by another heading. calibre keeps the class and the rule in the AZW3.
  A first version of the pattern let a heading's match run past its own closing tag and wrapped whole sections; caught by counting headings per block, fixed before the build was handed over.
- Third read of goal 4, on 0.0.2: still split. The user chose to stop: `build.py` is back to its 0.0.1 state (the one-line `page-break-after: avoid` rule on headings stays; the `div.keep` wrapping is removed), `VERSION` 0.0.1, the copy on the Kindle.
  Not tried: sending the EPUB through Send to Kindle, where Amazon's own conversion may honour the rule (an untested reading of how Kindle typesetting works).
