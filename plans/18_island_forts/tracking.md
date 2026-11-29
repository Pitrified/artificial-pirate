# implementation tracking

A fort that fires back: a small stone battery of six guns by about half the villages, on the pirates' side, outranging the ships, silenced by about 40 balls and whole again when its island is next built.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- Silenced, not destroyed; nothing saved (`00_start.md` Q1).
- Half the villages and always the fixed one (Q2, Q3).
- Range about 120 m against the ships' 90 m (Q4).
- The platform's height from the model's base, placed at y 0 (Q5).
- About a frigate's strength (Q6).
- A bar over it, a fort icon on both maps (Q7).
- A gun target interface shared by ships and forts, and a `Fort` layer the guns and balls search beside the ships'; a fort is never a ship type.

## Phases

| #  | Phase              | Plan                                     | Status  |
| -- | ------------------ | ---------------------------------------- | ------- |
| 1  | The fort model     | [`01_fort_model.md`](01_fort_model.md)   | done |
| 2  | A fort that fights | [`02_fort_combat.md`](02_fort_combat.md) | done |
| 3  | In the world       | [`03_placement.md`](03_placement.md)     | done |
| 4  | Verify             | [`04_verify.md`](04_verify.md)           | done |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-11-29 : bootstrapped the folder from the user's request; one research pass on coastal forts of 1650 to 1730 (a subagent; St Mawes and Fort Louvois checked against their pages); Q1 to Q7 raised.
- 2026-11-29 : Q1 to Q7 answered as recommended and folded in; phases 1 to 4 written.
- 2026-11-29 : review of the phases against the code: `Broadside.Look`, `Cannonballs.StrikeHull`, `ShipBars`, the minimap and the full map all find ships by `GetComponentInParent<Broadside>` on `HullContact.Ships`, so the target interface and the `Fort` layer are the two seams; `CombatEffects.Smoke(point, times)` is public; the keep-clear area is as wide as the strip (50 m each side), so a fort 70 m along stands outside it and the village (45 m each side). Pitfall noted for phase 3: on a round island the shore's tangent at 70 m lies out at sea, but a wobbly coast can put that point on land, so the march has to start from the sea side. No other change.
- 2026-11-29 : phase 1 - the fort builder and `Fort.fbx` (a subagent): 3171 triangles, one slot, six barrels as objects; the ships' carriage and barrel factored per gun, the ships byte-identical (checked by a rebuild of the giant); gates green (EditMode 349, PlayMode 34).
- 2026-11-29 : phase 2 review: one target mask on `SO_Gunnery` (ships and forts) for the guns to look on, the balls' scene mask gaining the `Fort` layer; `HullContact.Ships` unchanged.
- 2026-11-29 : phase 2 - `IGunTarget` shared by ships and forts, `GunBarrels` shared, `Fort`, `SO_Fort`, `PF_Fort`, the `Fort` layer and the target mask (a subagent, opus); the review of the result sent back one fix, a per-gun arc so end guns do not fire through the walls; gates green on a rerun (EditMode 358, PlayMode 34).
- 2026-11-29 : phase 3 review: the streamer's settlement pool and `IslandSettlement` are as the plan reads them; added `Fort.Use(balls, effects)` with the streamer holding the scene's references, and `ShipBars` on the target mask and `IGunTarget.BarPoint`. Split for delegation: placement and streaming first, then bars, icons and captures.
- 2026-11-29 : phase 3, first part - forts placed on half the settled islands and the fixed one, pooled with their island, `Fort.Use` for the scene's balls and effects (a subagent, opus); review sent back the 1 m ground threshold (front 27 m inland) for the waterline; `FortAlong` 85 m from a sweep; gates green on a rerun (EditMode 362, PlayMode 35).
- 2026-11-29 : phase 3, second part - bars over forts and a fort icon on both maps; the subagent (sonnet, varied) was stopped by an API safeguard midway, the user asked for it to be finished in the main session; the icon redrawn from a gear-like tower to the horseshoe plan; the captures found the bars mapped as on an overlay canvas, fixed with a test; gates green (EditMode 364, PlayMode 35).
- 2026-11-29 : phase 4 - the spec gains the forts (in the game, the maps) and the two Next items; combat, world and asset docs checked current; dev APK built (81 MB); waiting on the phone run.
- 2026-11-29 : phase 4 closed - the phone run on the giant: 59.7 fps at p05, no problems; the fort hit the giant 8 times and was silenced by its broadsides; the user's read: good. Folder done.
