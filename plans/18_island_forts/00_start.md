---
status: in progress
priority: 1
description: |
  A fort that fires back: a small stone battery by some villages, firing at the player's ship in range,
  sized from the coastal forts of 1650 to 1730.
comment: |
  Builds on the settled islands and villages; follows the spec's "Next" item "more things to find on islands (beyond villages)".
---

# Island forts

## The idea

The user, 2026-11-29: "Ok now a Castle that fires back. Check online for a few fortifications of that era, both sides of the ocean, size, men, number of guns, other useful tidbits".

## Where things stand

- **Settled islands** are round, radius 120 to 180 m, peak 10 to 25 m (`SettledPeak`), up to two in a settled region; a village stands on a 100 x 60 m strip at 2 m on the lee side, with a 50 m pier out to sea and a keep-clear area around the approach (`docs/systems/world.md`).
  The fixed settled island lies upwind of the start, its pier's end 350 to 440 m from the origin.
- **Combat is per ship** (`docs/systems/combat.md`): a `Broadside` with a side (`Player`, `Pirates`) and batteries that bear off the bow; every 0.25 s a battery looks for the nearest hull of another side on the ships' layer within 90 m and its arc, fires a volley, reloads 5 s.
  Balls are pooled, aimed by `Broadside.Solve` at 60 m/s under gravity, and raycast only the ships' layer; they end on the ground (`HeightAt`) or the water.
- **Damage** is a ship's `ShipDamage`, divided by the type's `HullStrength`; a ruined hull sinks; `ShipRespawn` brings a sunk scene ship back after 60 s once the player is 300 m away. Neither brig is saved.
- **Bars** over other ships within 180 m (`ShipBars`); the maps show ships and villages as icons.
- **Streaming**: a settled island's village is pooled with its island, built when the island loads and released with it, so anything on an island lives only while its cell is loaded.
- **Budget** (`docs/performance-budget.md`): at most 80 draws and 150 k triangles on screen; a settlement is 2 draws and about 3.7 k triangles; a gun with its carriage about 390 triangles, each barrel its own object.

## Research

One pass on 2026-11-29 (Wikipedia, NPS and heritage sites, so figures are secondary).
St Mawes and Fort Louvois were checked against their pages.
Many footprints, calibres and garrisons of 1650 to 1730 were not found; some figures are later than 1730 and are marked so.

### Forts

- **St Mawes, Cornwall**: clover leaf, a central tower 14 m across and 13 m high with 2.4 m walls, three bastions 16 to 18 m across.
  19 pieces in the 1540s, 17 in the 1730s (six 24-pounders).
  Garrison 100 under threat (1578), 13 to 14 in peace (1623, 1660). Paired across Carrick Roads with Pendennis ([Wikipedia](https://en.wikipedia.org/wiki/St_Mawes_Castle)).
- **Pendennis, Cornwall**: round keep with 3.4 m walls and a 16-sided gun platform; a nine-gun battery and 18-pounders added in the 1730s; about 1000 men in the 1646 siege of 5 months ([Wikipedia](https://en.wikipedia.org/wiki/Pendennis_Castle)).
- **Fort Louvois, France** (1691 to 1694): a horseshoe battery about 52 x 55 m on an islet 400 m offshore, the gun platform 12 m above the water, a 24 m keep; 16 embrasures, 10 from 1755; crossing fire with the Château d'Oléron ([Wikipedia](https://en.wikipedia.org/wiki/Fort_Louvois)).
- **Charles Fort, Kinsale** (1677 to 1682): five-bastion star, the two seaward bastions largest, about 5 ha; fell in 1690 after 13 days to guns on the higher ground behind it ([Wikipedia](https://en.wikipedia.org/wiki/Charles_Fort_(Ireland))).
- **Castillo de San Marcos, St Augustine**: four-bastion star of coquina, walls 4.3 to 5.5 m at the base, about 9 m high; 6- and 18-pounders; about 200 men in 1702.
  Held 7 weeks in 1702 (the attackers' 4 small guns made no impression on the coquina) and 27 days in 1740 against seven ships and land batteries ([Wikipedia](https://en.wikipedia.org/wiki/Siege_of_St._Augustine_(1702)), [NPS](https://www.nps.gov/casa/learn/historyculture/construction.htm)).
- **Fort Charles, Port Royal** (1655): brick, shaped like a ship; 36 guns by 1667 (104 and 500 men by 1765) ([Wikipedia](https://en.wikipedia.org/wiki/Fort_Charles_(Jamaica))).
- **Old Fort Nassau** (1697): stone, four-pointed star, 22 guns; at one point left without a garrison ([Wikipedia](https://en.wikipedia.org/wiki/Old_Fort_of_Nassau)).
  **Fort Montagu** (1741 to 1742, later than the period): limestone, 4 guns by one count (the article also gives 23); its men left after three warning shots in 1776 ([Wikipedia](https://en.wikipedia.org/wiki/Fort_Montagu)).
- **El Morro, San Juan**: on a headland 43 m above the shore, walls about 6 m; 8 bronze guns in 1555. Drake failed against it in 1595 (a chain across the harbour mouth); the Dutch ran past it in 1625 and sacked the town while it held.
  **El Cañuelo**, opposite on a key: about 15 m square, a handful of men; ships dodging El Morro were pushed under its guns ([Wikipedia](https://en.wikipedia.org/wiki/Castillo_San_Felipe_del_Morro), [NPS](https://www.nps.gov/saju/learn/historyculture/san-juan-de-la-cruz.htm)).
- **Morro, Havana** (1762, later than the period): 64 guns, 700 men on a rocky ridge; four ships of the line attacked it, could not reach it so high, took 192 casualties; it fell to land guns and a mine after 7 weeks ([Wikipedia](https://en.wikipedia.org/wiki/Siege_of_Havana)).
- **Fort Amsterdam, Curaçao** (1634 to 1636): four bastions built, walls 3 m, guns mainly to seaward; about 200 soldiers landed in 1634 ([Wikipedia](https://en.wikipedia.org/wiki/Fort_Amsterdam_(Cura%C3%A7ao))).
- **Cape Coast Castle, Gold Coast**: "four bulwarks, seventy guns, and two hundred and fifty men" (1728 account); De Ruyter gave up attacking it in 1665 ([Wikipedia](https://en.wikipedia.org/wiki/Cape_Coast_Castle)).
- **Cartagena, Bocachica** (1741, later than the period): St Philip 7 guns, St Jago 15, the Chamba battery 4, St Joseph 21, a boom across the channel ([fortificacionescartagena](https://fortificacionescartagena.com.co/en/destination/san-fernando-de-bocachica/)).
- **Porto Bello** (1739): 6 ships took the Castillo del Hierro in one day; 40 of its 300 men were present ([Wikipedia](https://en.wikipedia.org/wiki/Battle_of_Porto_Bello_(1739))).

### Guns and fighting

- A 24-pounder level: point blank about 270 m; about a mile at 10 degrees ([RMG](https://www.rmg.co.uk/collections/objects/rmgc-object-36823)). Ships fought each other mostly under 100 m.
- A gun fired a round every 1.5 to 2.5 minutes ([Wikipedia](https://en.wikipedia.org/wiki/Naval_artillery_in_the_Age_of_Sail)).
- Heated shot was a shore weapon (a furnace heats a 24-pound shot in about 25 minutes), mostly from the 1780s on ([Wikipedia](https://en.wikipedia.org/wiki/Heated_shot)).
- "A ship's a fool to fight a fort" (attributed to Nelson); no period source gives a ratio of shore guns to ship guns.

### What the research says, in one line each

- A fort with its men and its height beat ships; an undermanned or surprised one fell fast, and a fort could be sailed past.
- A minor harbour had a battery of 4 to 9 guns, 15 to 55 m across; a harbour castle 15 to 40 guns.
- Forts outranged ships and fired slowly, from height, through stone the balls hardly marked.
- They stood on a headland over the harbour mouth, often in pairs crossing their fire.
- Peace garrisons were a tenth of war ones.

## Analysis

### A fort, sized

- The game compresses distance, not size (`17_island_finds/00_start.md`, Decisions): a fort near true size next to a 34 m brig.
- A village battery: a horseshoe or square of about 25 to 35 m, its platform 8 to 10 m above the water on a stone base, 6 guns behind a parapet facing the sea, a small tower or magazine behind.
  At about 400 triangles a gun and a few hundred for the walls: about 3 to 4 k triangles; one draw for the stonework, the barrels one more if they share an object per gun row or 6 if each turns (as the ships' do).
- Place: at one end of the strip, on the shore beside the pier's approach, so its guns cover the water a ship sails to reach the pier.
  The ground there is about 2 m (the strip) or a beach; the model's own base gives the height (Q5).
- On a settled island's peak (10 to 25 m) it would be too far inland for its guns to reach the sea at a game range.

### Firing

- The ships' range is 90 m; real forts outranged ships about two to one in their era's terms. A fort range of about 120 m keeps that, so the player is under fire for a few seconds before answering (Q4).
- The ships' ball speed (60 m/s) reaches about 367 m on the level, so 120 m from 10 m up is within `Solve`; the shot comes down onto the deck rather than across.
- A fort's guns one at a time, a gun every 1.5 to 2 s, each reloading about 10 s: a steady fire, unlike a ship's volley.
- A battery today is tied to a ship's bow (a beam or an end); a fort's battery bears on an arc of about 180 degrees seaward, centred on its own facing.

### Being fought

- Player's balls today raycast only the ships' layer: a fort needs a collider the balls hit, and a health of its own.
- The player's guns fire at "a hull of another side": a fort of the pirates' side is then a target of the player's broadsides without a fire button, which is what "fires back" needs.
- Streaming resets anything on an island when its cell unloads; a fort's state either resets with it (as the brigs reset on load) or lives in the world's records and the save (Q1).

## Decisions

From the answers, 2026-11-29 (all as recommended):

- **Silenced, not destroyed** (Q1): a fort has a health like a hull; at none its guns stop and it smokes; it is whole again when its island is next built. Nothing is saved.
- **About half the villages** (Q2): a share `FortShare` (0.5) of settled islands, drawn from the island's seed on a stream of its own; **the fixed village always** (Q3).
- **Outranges ships** (Q4): about 120 m against the ships' 90 m.
- **Height from the model** (Q5): a stone base raising the gun platform 8 to 10 m above the water; the fort placed at y 0 beside the strip.
- **About a frigate's strength** (Q6): `Strength` 2.4, about 40 balls; its own ball damage as a ship's (0.06).
- **Bar and map icon** (Q7): a bar over it as over ships; a fort icon beside the village's on both maps once explored.
- **The pirates' side**: every fort fights on `ShipSide.Pirates`, so the player's broadsides fire at it on their own and it at the player; it does not fire at the pirate ships.
- **A fort is a gun target, not a ship**: what the guns look for, the balls strike and the bars hang over becomes a small interface that both a ship and a fort implement, instead of a fort posing as a ship type with a hull, sails and sinking.
- **Its own layer**: the fort's collider on a new `Fort` layer that the guns and balls search beside the ships'; the ships' contact (`HullContact`) and the map's ship icons keep searching the ships' layer only, so a ship never rams a fort and the fort is not drawn as a ship.
- Phases in [`tracking.md`](tracking.md).

## Phases

In [`tracking.md`](tracking.md): the fort model, a fort that fights, in the world, verify.

## Pitfalls

- The fixed fort, if any, is of the pirates' side, as are the anchored giant and the circling brig; they do not fight each other, but a fort near the start could hit the player before the first minute.
- A ball fired from 10 m up at a ship 120 m off passes over the strip's ground: the `HeightAt` test must not end it on the fort's own base.
- Ships' balls striking the fort's base or the island in front of it end as ground hits; the fort must be hittable at a reasonable share of shots.
- A fort's barrels as separate objects cost draws: 6 more a fort, with two forts in view 12.
- `ShipBars` and the full map find ships by layer or by component; a fort reuses them only if it fits their shape.

## Open questions

- Q1: Can the fort be beaten, and what happens then?
  - a. Never: it is passed, not fought; the player's guns do not fire at it.
  - b. Silenced: it has a health like a hull; at none its guns stop and it smokes, and it comes back whole when its island is next built (the cell unloaded and loaded again), as a sunk brig comes back. No save change.
  - c. Destroyed for good: kept in the world's records and the save, a ruin from then on.
  - Recommended: b, because it gives the player a target and a reward of quiet water, and it follows how ships come back without a save change; c can come later with a reason to keep it down (looting the village).
  - ANS: as recommended.
- Q2: Which villages get a fort?
  - a. Every settled island's village.
  - b. About half, drawn from the island's seed, so a village is found with or without one.
  - c. Not by villages: a fort as its own find on ordinary islands.
  - Recommended: b, because a fort beside every village makes every village a fight, and a fort tied to a village has the reason the research gives (guarding a harbour); c is a later kind of find.
  - ANS: as recommended.
- Q3: The fixed village upwind of the start: does it have a fort?
  - a. Yes, always: the fort is seen from the start and reached in under a minute, which helps testing on the phone.
  - b. No: the start stays calm, the first fort is found by sailing (the next village is about 900 m away at the median).
  - Recommended: a, because a feature that can be reached at once is the one that gets tried and judged; its range (Q4) is far short of the start clearing, so it does not fire until the player sails at it.
  - ANS: as recommended.
- Q4: The fort's range against the ships' 90 m?
  - a. Longer, about 120 m: the fort fires first, as forts outranged ships.
  - b. The same, 90 m.
  - Recommended: a, because it is the research's main point about forts and costs nothing: the player can still close to 90 m and answer.
  - ANS: as recommended.
- Q5: Where does its height come from?
  - a. The model: a stone base that raises the gun platform 8 to 10 m above the water, at one end of the strip by the shore.
  - b. The island: a raised point of the ground made for it at the strip's end, the fort on top at about 2 m of its own.
  - Recommended: a, because the island's ground near the strip is fixed at 2 m and shaping a point changes the generator, its tests and the survey; a base in the model is one builder's change.
  - ANS: as recommended.
- Q6: How strong is it?
  - a. About a frigate (`HullStrength` 2.4, about 40 of the sloop's hits).
  - b. About the giant (4, about 67 hits): a long fight that the sloop loses unless it keeps moving.
  - c. Stronger than any ship (6 or more): something to sail past, beaten only by the bigger ships.
  - Recommended: a, because the sloop already takes about 17 hits to sink, and a fort that outranges it and takes 40 needs the player to keep moving; tuned later on the phone.
  - ANS: as recommended.
- Q7: On the maps and over it?
  - a. A bar over it as over ships (within 180 m), and the village icon on the maps unchanged.
  - b. As a, and a fort icon beside the village's on the maps once explored, so the player knows which harbours are guarded.
  - Recommended: b, because knowing which villages are guarded is the map's job; the icon is one more texture and one more marker source beside the villages'.
  - ANS: as recommended.
