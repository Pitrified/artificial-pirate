---
status: done
---

# Phase 6 - Split the four widest formulas

## Overview

On the Kindle, a display formula wider than chapter 1's Bellman equation for V is shrunk to fit the line.
The four widest lose a sixth or more of their size; this phase splits them, without changing their maths.
Context: [`00_start.md`](00_start.md) Q12, found in [`05_bolder_formulas.md`](05_bolder_formulas.md).

## Goals

1. Chapter 6's clipped PPO loss (1.34 times the line): shorthand for the ratio and the advantage, stated in the text, so the formula keeps the book's shape.
2. Chapter 7's IDQN loss (1.24): the target $y_i^t$ in its own block, as chapter 7 already writes $y_i$ for a target.
3. Chapter 7's multi-agent policy gradient (1.41): the sampling distributions of the expectation moved to their own block.
4. Chapter 7's COMA advantage (1.24): the counterfactual baseline, which the book labels under the formula (PDF p. 268), in its own block as $b_i$.

## Plan

- Edit the four blocks and the sentence around each; compare each with its page image (PDF p. 253, 260 to 261, 268, and the PPO page cited in chapter 6).
- Rerun the width scan: each new block at or under the reference width.
- `./build check` on chapters 6 and 7, `./build book`.

## Out of scope

- The other 17 wider formulas (Q12 c).

## Done when

- The four are split, every new block is at or about the reference width, the maths matches the page images, and the book check and the spec and plans checks pass.

## What the implementation found

- Each of the four matched its page image before the split (PDF p. 238 eq. 8.43, p. 253 eq. 9.1, p. 261 eq. 9.9, p. 268 eq. 9.16). The textbook itself sets 8.43 on two lines.
- New widths against chapter 1's own Bellman equation for V: the PPO loss 0.91; the IDQN loss at or under 1.02, its target 0.55; the policy gradient 1.03 (the book's form kept, effectively the line), its sampling 0.62; the COMA advantage 0.77, the baseline 0.94.
- Phase 5's scan used a sample formula (with $\mathcal{T}(s, a, s')$) as the reference, not chapter 1's own; against chapter 1's, 18 display formulas of 122 are still wider than the line, none over 1.16 (Q12 c leaves them).
- `./build book --refs` also writes an AZW3 (it goes through the same `write_azw3`).
