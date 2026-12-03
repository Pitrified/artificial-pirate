---
status: planned
---

# Phase 3 - Poses by place

## Overview

The crew stand, haul and crouch where those things happen on a ship, so the deck reads as worked rather than as posts.
Context: [`00_start.md`](00_start.md), Q3; depends on [`01_figure.md`](01_figure.md) and [`02_dress.md`](02_dress.md).

## Goals

1. Poses as joint positions over phase 1's skeleton:
   - standing: arms at the sides, on the hips, or one on the rail, facing out to sea or along the deck;
   - hauling: leaning back, hands forward on a line led to the rail;
   - by a gun: crouched beside a carriage of an open row;
   - on the yards: the current yard sailors, in the new figure, chests at the yard.
2. A `crew` entry may name its pose (and the facing it takes), defaulting to standing; the types' crew lists are reworked so each ship shows a mix, with gun crews only where the ship has open-row carriages on its weather deck.
3. A hauled line is a `rope` in `Hemp` from the hands to a belaying point at the rail.
4. No figure stands through a carriage, a mast, a hatch or a deckhouse: checked on the build, as `clearance.py` checks the ropes.

## Plan

- Poses as functions returning the joints; the figure takes joints and a dress.
- Extend the `crew` entry format in `props.py`'s docstring and the four types' lists.
- A clearance check of the figures against the deck's fittings, printed per type, 0 expected.
- Helm-view captures of the four types.

## Out of scope

- Motion; the helmsman (the helm eye stands where he would); more detail on the nearest figures (deferred).

## Done when

- Each type's crew shows at least two poses, gun crews on the types with open-row carriages.
- The figure clearance prints 0 on all four types.
- Helm-view captures of the four types sent to the user.
- `Tools/gates.sh all` green.

## What the implementation found
