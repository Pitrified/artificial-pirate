---
status: done
---

# Phase 1 - References and the figure

## Overview

A new standing sailor in place of `_figure`, judged alone in the probe beside a period reference, before dress and poses multiply it.
Context: [`00_start.md`](00_start.md), Decisions.

## Goals

1. A reference picked from Wikimedia Commons (public domain), kept in `Tools/asset_builders/references/crew/` with its row in `CREDITS.md`, and a short numbered "what right looks like" list from it (head to height, shoulders to hips, arm and leg lengths, where the hands fall).
2. A figure built from joints rather than poles: a skeleton of points (feet, knees, hips, waist, chest, shoulders, elbows, hands, neck, head), with shaped limbs and body between them, so phase 3's poses are new joint positions, not new geometry.
3. About 300 to 500 triangles, flat-shaded with hard edges as the rest of the ship, in the `Palette` slot.
4. Whether the shirts' colours land as the palette means in the game, or read dark for another reason (the light behind the figures, the deck's shade, the material): found and, if it is the figure's, fixed.

## Plan

- Search Commons (the API in `docs/building_assets.md` §2, generic User-Agent, one thumbnail at a time) in categories of 17th and 18th century sailors and pirates; a contact sheet; pick one standing, whole and side-on or three-quarter.
- A probe entry for the figure alone: a small builder module or a `--set` on the sloop showing one figure, whichever needs less new code; the figure's code stays in the ship package.
- Build the joints and the parts between them; compare in the probe with `--reference`; a few passes on main proportions only.
- Helm-view capture of the brig and the giant with the new figure, same seed and settings as the 2026-11-30 captures, to see it in place and check the colours.

## Out of scope

- Clothes beyond shirt, trousers and a hat (phase 2), poses other than standing (phase 3), the types' crew lists.

## Done when

- The reference and its credit are in the repo, with the list.
- The probe shows a figure that matches the list's proportions, within the triangle range, and `build.py` prints the count.
- The helm-view captures, sent to the user, show the figure reading as a person, with the colour question answered.
- `Tools/gates.sh all` green (the models are rebuilt, so `BuiltModelTests` runs on them).

## What the implementation found

- References: a subagent searched Commons, 11 public-domain candidates on a contact sheet; kept Rowlandson's seaman (about 1799) for the build and Pyle's pirate captain (before 1911) for phase 2's dress, in `Tools/asset_builders/references/crew/`, with their credits.
- What right looks like, from the seaman: the legs half the height; the head about an eighth; shoulders narrow and sloped, the arms close to the body; the hands at mid-thigh; slops wider at the foot than at the knee; low small shoes.
- The figure is `builders/ship/figure.py`: a pose is a dict of joints in the sailor's frame, the body a loft of eight-sided sections through crotch, hips, waist, chest, shoulders and neck, the limbs six-sided tubes through their joints, a lofted head with a nose, box shoes and a hat; 415 triangles. `builders/sailor.py` shows a row of them in the probe (`--no-fbx`). Two passes against the reference: wider trousers, then narrower shoulders, slops and smaller shoes.
- The colours: the "dark posts" of the 11-30 captures were the capture's first frame, lit before the ambient light and the shadows settle (black sails, grey deck, figures as silhouettes, differing per run, the old models too). On a frame 2.5 s in, the shirts, faces and hats read as the palette means. `docs/headless-unity.md` has it as a pitfall; captures are judged on a later frame from here on.
- The first gates run hung: the compile step's Unity opened the project and never quit (8.5 h, no error in its log); killed, the rerun passed.
- Unity's import of the giant logs one self-intersecting polygon, discarded. Not the crew: a check of the faces' outlines finds the same degenerate quads (a corner repeated) in the giant's hull and fittings at the commit before this folder. Left as it is, outside this folder.
