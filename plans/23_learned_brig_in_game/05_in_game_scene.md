---
status: in progress
---

# Phase 5 - The brig in `Game.unity`

## Overview

The sailing brig sails its circle until the player comes near or hits it, then fights with the learned helm, and goes back to its circle when left alone.
This changes what the game is, so the spec and `combat.md` change with it.
Context: [`00_start.md`](00_start.md) Q1, Q2, Q11; depends on [`04_helm_in_game.md`](04_helm_in_game.md).

## Goals

1. The sailing brig (and every respawned copy) with `CircleHelm` and `LearnedHelm`, switching as Q2 says.
2. Tests of the switch, and of the brig in the scene.
3. `docs/functional-specs.md` and `docs/systems/combat.md` say it; a `dev` APK for a fight on the phone.

## Plan

- **The switch**, in `LearnedHelm` (no new component unless the review finds it cleaner): idle, it leaves the `CircleHelm` beside it enabled; it engages when an enemy is within `_engageRange` (150 m) or its `ShipDamage.Damaged` fires while an enemy is within its search radius (400 m), disabling `CircleHelm`;
  `Damaged(point, amount)` cannot tell a ball from a ram or a grounding, so a blow with no enemy near changes nothing: an engaged helm with no enemy would hold throttle 0; engaged, it returns to idle after `_leaveSeconds` (10 s) with no enemy within `_leaveRange` (300 m), enabling `CircleHelm`, which heads back onto its circle as it does after a push.
  The numbers as serialized fields with tooltips.
- **The scene**, through a one-off editor method run in batch mode and deleted before the commit (`docs/headless-unity.md` section 4), the YAML diff read: `LearnedHelm` added to the sailing brig's template with v3 and its references; the respawn copies it.
- **Tests**:
  - EditMode: idle with no enemy, engaged at 150 m, engaged when hit from farther, back to idle after 10 s beyond 300 m, not back while an enemy is within it.
  - PlayMode: `ShipsAtSeaTests`' circling brig still on its circle for a minute with the player far; a new case with the player's sloop placed 120 m off, the brig engaging and firing; `FightTests` unchanged.
- **Docs**: `docs/functional-specs.md`: the pirates' line ("another brig sails a circle" becomes it turns to fight a ship that comes near), "In the game" gains the learned captain, "Next"'s "ships that choose where to sail and chase" stays (one ship chasing near its circle is not that). `docs/systems/combat.md` "Ships at sea" and "The learned helm" (no longer "Not in the game yet"; the rays, the fort, the switch, v3; other enemy types untested). `Tools/spec_check.py` in the gates.
- **The gates**, then commit, then the `dev` APK (the build stamps the commit).

## Out of scope

- The anchored brig and the giant; other ship types for the player; difficulty settings.

## Done when

- The gates pass; the scene's brig engages and returns in the tests.
- `docs/functional-specs.md` and `docs/systems/combat.md` updated.
- The `dev` APK is built; the fight on the phone is yours, and the phase stays `in progress` until you have played it.
