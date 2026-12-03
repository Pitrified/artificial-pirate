---
status: planned
---

# Phase 2 - Pirate dress

## Overview

The figure gets a pirate's clothes, mixed per figure so a deck of them does not repeat.
Context: [`00_start.md`](00_start.md), "What better could cover" item 2; depends on [`01_figure.md`](01_figure.md).

## Goals

1. Heads: a tricorne, a bandana, a knit cap, or bare with hair; a beard on some.
2. Bodies: a loose shirt, a waistcoat over it, or a coat; a sash at the waist on some.
3. Legs: breeches with boots, or loose trousers with bare feet.
4. Colours from the palette, new swatches where the period reference asks (a faded coat, a striped or coloured bandana), each with its source in `builders/palette.py`.
5. The mix is fixed by the figure's index, as the shirt and skin are now, so a rebuild is byte-identical.
6. Each variant stays within the triangle range of phase 1.

## Plan

- Each garment a function over the joints of phase 1, so it follows any pose.
- A dress picked per figure from the index; probe a row of six figures side by side.
- Brig helm-view capture to see the mix on deck.

## Out of scope

- Poses (phase 3), weapons and props in hands (not asked for).

## Done when

- The probe row shows every garment at least once, each figure within the triangle range.
- A brig helm-view capture sent to the user.
- `Tools/gates.sh all` green.

## What the implementation found
