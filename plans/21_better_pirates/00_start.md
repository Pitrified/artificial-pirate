---
status: in progress
priority: 1
description: |
  The crews on the ships' decks are blocks of boxes and six-sided poles, which read as dark posts in the
  helm view, a few metres from the eye. Give them the build, clothes and poses of a pirate crew.
comment: |
  Asset work in the ship builder (Tools/asset_builders/builders/ship); every type and every ship, the
  player's and the pirates', uses the same figure.
---

# Better pirates

## The request

The user, 2026-11-30: "Ok next folder better pirates", then: "I meant better pirates human models in the helm view".
(A first reading, pirate ships that sail and fight on their own, was set aside: "neat but useless for now".)

## Where things stand

- Every ship's crew is built by the ship builder, `Tools/asset_builders/builders/ship/props.py`:
  - `_figure`: a standing sailor of `FIGURE_HEIGHT` 1.75 m: two box legs, a six-sided tapered pole for the body, two four-sided poles for arms hanging straight, a six-sided pole for the head, a brim and crown for the hat. Shirts white, red or blue (`SHIRTS`), two skins (`SKINS`), dark trousers and hat (`builders/palette.py`). About 130 triangles.
  - `crew`: the deck figures, from each type's `crew` list (fraction from the stern, fraction of the half beam): 4 on the sloop, 6 on the brig, more on the frigate and the giant. All stand, facing alternately to port and starboard.
  - `man_yards`: at anchor, sailors along the lowest yards (the giant's two lowest).
  - They are merged into the hull's `body` mesh: no extra objects or draw calls, no motion.
- The helm view puts the eye where the helmsman stands (`helm_eye`, 1.7 m over the deck, behind the wheel or beside the tiller), so the nearest figures are 2 to 10 m away and fill a good part of the screen.
- Captures of the helm view on 2026-11-30 (seed 7, Mobile quality, the giant and the brig): the figures read as dark posts with a hat. The nearest on the brig is a box body under a flat brim; the shirts' colours barely show, partly because the sails shade the deck and the figures are seen against the light. Whether the colours land as the palette means is checked in phase 1.
- `docs/building_assets.md`: models are built in code (Blender, run headless), probed with Cycles beside a reference photograph or drawing (`--reference`), and judged by their main proportions; outside assets only under the licences it lists (CC0, CC BY).
- The budget (`docs/building_assets.md` §6) is the phone's frame time; counts are guides. A prop seen at a few metres runs to a few hundred or a couple of thousand triangles.

## What "better" could cover

1. **Build**: a figure with a shaped head, shoulders, a waist, arms bent at the elbow, hands, legs with knees and feet; still low poly, but no longer a stack of poles.
2. **Pirate dress**, mixed per figure: a tricorne, a bandana or a bare head; a loose shirt, a waistcoat or a coat; a sash; breeches and boots or bare feet; a beard. Colours from the palette.
3. **Poses by place**: standing at the rail looking out, hauling on a line, by a gun, aloft on the yards, a lookout. The helmsman is not one: the helm view's eye is where he stands.
4. **Motion**: none so far; any would need the figures out of the hull's mesh.
5. **Outside models**: CC0 low-poly characters (rigged and animated packs exist) in place of the built figure.

## Decisions

- The crew stays built in code by the ship builder, merged into the hull's mesh (Q1).
  `docs/building_assets.md` says people are taken rather than built; the crew is the exception, for one style with the ship and no draw calls, and that page says so by the last phase.
- One figure for every place, low poly, about 300 to 500 triangles (Q2).
- Deferred: more detail on the few figures nearest the helm's eye, which the helm view sees best (the user, 2026-12-03). Not in this folder; a later folder if the result asks for it.
- Poses: standing, hauling on a line, crouched by a gun, and the yards' sailors (Q3).
- References: public-domain period drawings and paintings from Wikimedia Commons (Q4).
- No motion: the figures stay still in the hull's mesh.

## Open questions

- Q1: Built in code or brought in?
  - a. Rebuilt in the ship builder, as the rest of the ship is: still meshes merged into the hull, a few poses, a mixed dress.
  - b. Outside CC0 characters, placed on deck in the game, with idle animations.
  - Recommended: a, because it keeps one style with the hull and the guns, costs no draw calls or skinning on the phone, and every type gets the new crew at once; motion can follow later if a still crew looks dead.
  - ANS: a.
- Q2: How much detail on the nearest figure, a few metres from the eye?
  - a. Low poly with a recognisable build and dress: about 300 to 500 triangles a figure.
  - b. More: faces with a nose and eyes, fingers, folds, 1500 or more.
  - Recommended: a, because the figures are small on a phone's screen even in the helm view, and the giant carries dozens of them.
  - ANS: a. The nearest figures, the ones the helm view sees best, may get more detail later: deferred, noted under Decisions.
- Q3: Which poses?
  - a. Standing (at the rail, arms on hips or at the sides), hauling on a line, crouched by a gun, and the yards' sailors as now.
  - b. Standing only, in better build and dress.
  - Recommended: a, because a deck of figures all standing the same way reads as posts, which is what the captures show.
  - ANS: a.
- Q4: References for the look?
  - a. Period drawings and paintings of sailors and pirates from Wikimedia Commons (public domain), as the builder's other references.
  - b. The user's own pick.
  - Recommended: a, unless you have a look in mind.
  - ANS: a.
