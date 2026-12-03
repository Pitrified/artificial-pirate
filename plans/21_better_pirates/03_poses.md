---
status: done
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

- Poses are functions over the standing joints: hands on hips, arms crossed, hauling (feet apart, the upper body turned back 18 degrees about the pelvis), kneeling (dropped 0.36 m onto the left knee, leaning in 22 degrees, hands low ahead) and on a yard (forearms over it). `figure()` returns the joints where they ended up, so the haul line runs through the hands without a second build.
- Facing: a hauler faces his side; a sailor out past 0.3 of the half beam faces the sea on every other place, the rest face aft toward the helm, so the helm view sees faces and profiles.
- Gun crews: only the sloop and the brig have open rows (rows with `above_deck`); the frigate's and the giant's guns are covered below, so no `gun_crews` key there. The sloop has 2, the brig 3, kneeling 0.65 m beside the carriage's middle and 0.55 m inboard of the trunnions.
- The clearance check (`props.crew_clearance`, printed on every build) found four sailors standing in the ship on the old lists: on the forward hatch of the sloop, the brig and the frigate, and inside the sloop's aft carriage; all moved, 0 on every type. It tests the ship's other vertices (hull, fittings, carriages, masts, barrels) within 0.2 m of the feet, 0.2 to 1.5 m up; a part with no vertex inside that cylinder (a long flat face) would pass it, which no fitting on deck has.
- The helm captures showed a sailor moved to the sloop's t 0.26 standing nearly on the centreline, square in the tiller's view; moved out to the side (0.36, -0.45).
- Hull objects: sloop 11119, brig 16547, frigate 19128, giant 31693 (the giant's anchored masts 12718 and 12554).
