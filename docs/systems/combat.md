# 📄 `docs/systems/combat.md`

## Overview

Ships fight with their broadsides, on their own: a ship's guns fire when a ship or a fort of another side is in range on its beam.
There is no fire button; the player fights by steering, putting the enemy on the beam and keeping it there.
Everything is per ship and per type, so any ship can fight, on any side.
A fort (`Fort`) is a shore battery that fires on its own in the same way and can be silenced.
Other ships sail on their own through a helm, and a sunk one comes back.

---

## Sides and targets (`Broadside`, `ShipSide`)

- Every `PF_Ship` carries a `Broadside`, with its side (`ShipSide`: `Player`, `Pirates`). A ship fires at ships and forts of another side, never its own; an ally is a ship given the player's side.
- A ship's guns are in batteries (`Battery`): the broadsides, `Starboard` and `Port`, and on a type that carries them the bow chasers, `Bow`, and the stern guns, `Stern`. Each bears one way off the bow (90, 270, 0, 180 degrees). Every `LookSeconds` (0.25 s) each battery with guns looks for the nearest target of another side that can still fight (a ship afloat, a fort not silenced), by `Physics.OverlapSphereNonAlloc` on the gunnery's `Targets` layers (the ships' and `Fort`), whose root is within `Range` (90 m) and within its arc: `ArcDeg` (20 degrees) either side of the beam for a broadside, `ChaseArcDeg` (30 degrees) either side of dead ahead or astern for the chasers and stern guns.
- A loaded battery with a target fires a volley: its guns one after another, `VolleyGap` (0.12 s) apart, stern to bow, then reloads for `ReloadSeconds` (5 s).
  A type with two rows of guns (the giant) lists them row after row; each step fires the next gun of every row at once. A target lost mid volley ends it, and the battery reloads.
- A sinking ship does not fire. `VolleyFired` (the battery) is raised as a volley starts; `TargetOf(battery)` is its target.
- The numbers every ship shares are in `SO_Gunnery` (`Assets/Settings/SO_Gunnery.asset`); the fort reads its `Targets`, `LookSeconds`, `MuzzleSpeed`, `SpreadDeg` and `AimAlongLength`.

## The gun target (`IGunTarget`)

- What a gun looks for, a ball strikes and a bar stands over is an `IGunTarget`, implemented by a ship's `Broadside` and by a `Fort`, so a fort is not a ship type with a hull, sails and sinking.
- Its members: `Side`; `CanFight` (`Afloat` for a ship, not silenced for a fort); `Root` (where it is, for range and arc, and what a ball it fires passes through); `Velocity` (a fort's is zero); `Centre`, where the barrels aim; `AimPoint(along, gun, arrival)`, a ball's aim, `along` of its half length (a ship) or half width (a fort) off the middle, for a ball fired from `gun` that arrives `arrival` seconds on (a fort ignores both); `BarPoint`, what a bar stands over (a ship's rail amidships, a fort's `BarHeight`); `BallDamage`, what one of its own balls takes off a target of strength 1; `TakeBall(point, damage)`, a ball's damage divided by its own strength; `Health`, from 1 (whole) to 0, for the bars.
- A ship takes a ball through its `ShipDamage`, over its type's `HullStrength`, as before.
- Forts are on their own layer, `Fort` (7). `HullContact`, the minimap and the full map search the ships' layer only, so a ship never rams a fort and a fort is not drawn as a ship.

## Forts (`Fort`, `SO_Fort`)

- `PF_Fort` (`Assets/Prefabs`): the `Fort.fbx` model (`docs/building_assets.md`), a `BoxCollider` on its root on the `Fort` layer over the stonework above the water (31.2 x 10.2 x 28 m, from the front's tip at z 0 inland, up to the parapet's top), and the `Fort` component with its six barrels, `FortGun0` to `FortGun5`. The prefab leaves the scene's `Cannonballs` and `CombatEffects` unset, as a prefab cannot hold a scene's objects; `Use(balls, effects)` gives them where a fort is placed: the world streamer, which builds a fort with its settled island (`docs/systems/world.md`), hands each fort it makes the scene's two.
- Every fort fights on `Pirates`. Every `LookSeconds` it looks for the nearest target of another side that can still fight within `Range` (120 m, the ships' 90 m outranged) of its root and within `ArcDeg` (90 degrees) either side of its +Z, out to sea.
- **Each gun its own arc.** A gun bears `GunArcDeg` (45 degrees) either side of the way its barrel points at rest (out through its embrasure; the fort's facing for a fort with no barrels set), seen from its mouth; the six guns are 30 degrees apart, so neighbours overlap. The fort's whole arc chooses the target; a gun's own arc says whether it can fire at it, so no gun fires or turns across the fort.
- While it has a target, it fires every `GunGap` (1.7 s) its next loaded gun whose arc holds the target, left flank to right, skipping guns that do not bear without using their reload; each gun reloads for `ReloadSeconds` (10 s): a steady fire, one gun at a time, not a volley. A shot is a ship's: `Broadside.Solve` at the gunnery's speed onto the target's aim point, led, held within the gun's arc, scattered up to `SpreadDeg` at full range (the fort's), from the barrel's mouth. The barrels that bear turn toward the target, the others ease back to rest, and they recoil as a ship's (`GunBarrels`, shared with `Broadside`).
- Health 1; each ball takes its firer's ball damage over `Strength` (2.4, a frigate's: about 40 of the sloop's balls). At none it is **silenced**: it stops firing, cannot be fought (the ships' guns stop on it), its barrels ease back and it sends smoke up through `CombatEffects.Smoke` from its guns' places in turn, every 0.3 s. `Restore()` makes it whole, firing again with every gun loaded.
- Its own balls do `BallDamage` (0.06, a ship's) and pass through its own collider. Balls are aimed across its body at `AimHeight` (5 m); its bar stands over `BarHeight` (15.5 m, the tower's top).
- Its numbers are in `SO_Fort` (`Assets/Settings/SO_Fort.asset`), with `Guns`, the six mouths in the fort's space from `build.py fort --no-fbx`, in the barrels' order.

## Aim

- Each ball is aimed at the target's `AimPoint`, picked at random within `AimAlongLength` (0.6) either side of the middle: along a ship's hull, across a fort's body at its aim height.
- On a ship the point's height is the middle of the hull that shows: between its rail and the higher of its waterline and the water at its side toward the gun, the water read where and when the ball arrives; at the rail when that water stands above it, and the wave shields the ship.
  A whole ship on a flat sea is aimed at half its freeboard. The hull heaves with the waves and a damaged one settles (`docs/systems/ship-controller.md`), so aimed at half its freeboard a damaged ship in a trough lost balls to the crest in front of it.
  The ship reads the water through the `WaveRider` on its own object; without one it is aimed at half its freeboard. The barrels turn toward `Centre`, half the freeboard amidships, which is only shown.
- `Broadside.AimAndSolve`, for ships and forts alike: the aim for an arrival now, `Broadside.Solve` for its flight time, the aim again for that arrival, and `Solve` again.
- `Broadside.Solve` gives the velocity at `MuzzleSpeed` (60 m/s) that carries the ball onto that point on the low arc under gravity, led by the target's velocity over the flight time (each ship keeps its own velocity from its root's movement, which covers a sailing ship and a drifting one).
- The heading is held within the arc, then scattered up to `SpreadDeg` (2.5 degrees) each way at full range, less nearer, across and up: near shots mostly hit, far ones splash around the target.
- The ball's speed is a game's, not a cannon's (about 490 m/s): slow enough to watch, about 1.5 s to 90 m.

## The guns (`SO_ShipType`)

- `Guns`: the starboard muzzles in the hull's space, stern to bow; the port guns mirror them. `BowGuns` and `SternGuns`: the chasers' and stern guns' muzzles, each listed (only the frigate and the giant have them). `Gun(battery, i)` and `GunCount(battery)` read them. They come from the ship builder (`build.py <type> --no-fbx` prints `guns`, `bow_guns`, `stern_guns`), and `BuiltModelTests` checks that a barrel's mouth is at each.
- `BallDamage` (0.06): the health one of the type's balls takes off a hull of strength 1. `HullStrength` (sloop 1, brig 1.6, frigate 2.4, giant 4): what a ball's damage is divided by on this hull. The brig sinks the sloop in about 17 hits, the sloop the brig in about 27; the frigate takes about 40, the giant about 67.
- **Barrels that aim.** Each barrel is its own object, turning about its trunnions (`<Name>GunStarboard<i>`, `<Name>GunPort<i>`, `<Name>GunBow<i>`, `<Name>GunStern<i>`, `docs/building_assets.md`), set on the variant's `Broadside` battery by battery (starboard stern to bow, port, bow, stern). A barrel at rest points from its trunnions to its mouth. While a battery has a target its barrels turn toward it at `_barrelTurnDeg` (30 degrees a second), held within the arc and raised to the solved arc; each ball leaves from its barrel's mouth; a barrel that fires runs in by `_recoil` (0.5 m) and out over `_runOutShare` (0.6) of the reload. With no target they ease back. A ship with no barrels set fires from the type's muzzles.

## Balls (`Cannonballs`)

- One pool of 96 in the Game scene (two giants' broadsides, 31 balls each, with room for the rest), which every ship's `Broadside` and every `Fort` fires through. A ball has no physics body: its position is its start, velocity and gravity over its age. It carries its firer's root and `BallDamage` from the launch.
- Each step a ray from where it was to where it is (`Physics.RaycastNonAlloc` on its own mask, the ships' layer and `Fort` in the Game scene) finds the nearest collider that is not its firer's own; a muzzle can sit inside its own hull's box or fort's body.
- **A target struck**: its `IGunTarget.TakeBall` at the point, for the firer's `BallDamage`. A ship's is its `ShipDamage.Hit`, over its type's `HullStrength`. The point is what the damage already uses: the mark on that side and at that height, the list toward that side, the end that goes down first, the nearest mast's chance to break (`docs/systems/ship-controller.md`).
- **The ground** (the world's `HeightAt` above the sea and above the ball) ends a ball too.
- **The water** (under `WaterSurface.HeightAt`) splashes it once, with a ripple ring and foam, and hides it. It goes on along its arc for `_underwaterReach` (2 m) and can still strike a hull below the surface, as a ball short of a hull's side did; then it ends. `HitWater` is the splash, not the ball's end: a ball can splash and then strike. A ball still flying after `_maxSeconds` (6 s) is dropped; with every ball flying a shot is dropped and logged once.
- Each is an event (`Launched`, `HitHull`, `HitWater`, `HitGround`) for the effects.

## Effects (`CombatEffects`, `DamageSmoke`)

- One world-space particle system per kind in the Game scene, under `CombatEffects`: flash, smoke, splinters, splash, dirt. All five use `M_Particles` (URP Particles Unlit, `T_Particles` from `textures.py particles`: a puff, a flash, a splinter, a drop) and always simulate.
- Each burst is emitted particle by particle, each in its own direction within a cone at its own speed (one `Emit` call gives a whole burst one velocity). A burst may set its particles' colour and life over the system's.
  - a ball fired: a flash (3, 0.1 s) and smoke (8 puffs that grow and slow, 2 to 3 s); a broadside leaves a bank of smoke along the side;
  - a hull struck: splinters (16, falling) and wood-coloured dust;
  - the water: a splash (20 drops), with the ripple ring and foam;
  - the ground: dirt.
- **A wreck smokes.** `DamageSmoke` on `PF_Ship`: below a quarter of its health a ship sends dark smoke up from the rail above its heaviest kept hit every 0.3 s, living 6 s, more while it sinks.
- **The day tints them.** They are drawn unlit, so `CombatEffects` multiplies all but the flash by `TimeOfDay.UnlitTint` each frame, the ones in the air too; otherwise smoke glows white at night (`docs/systems/sky.md`).
- `M_Particles` is queued after the water (3010): both are transparent and neither writes depth, so whichever sorted later would cover the other. A particle that falls below the surface shows through until it fades.

## Ships at sea (`CircleHelm`, `ShipRespawn`)

- **A helm.** A ship other than the player's moves through the same `ShipController.SetInput` the stick uses. `CircleHelm` sails a circle: each step it heads for a point `_lookAheadDeg` (20 degrees) ahead along the circle from where the ship is, steering by the bearing off the bow (hard over at 30 degrees), so a ram or a drift puts it back on. A sinking ship no longer answers the helm.
- The Game scene's second brig sails a circle 90 m across, centred at (70, -70), at half throttle, turning to starboard, its sails set. The circle is inside the start clearing (340 m round the origin, `docs/systems/world.md`), the only water clear of islands in every world. Its sails follow the world's wind round the circle (`docs/systems/ship-controller.md`).
- **Coming back.** `ShipRespawn` keeps a ship in the scene: the scene's ship is its template, kept inactive, copied at its place when the scene starts. When the copy sinks, after `_delay` (60 s) and once the player's ship is more than `_clearance` (300 m) from that place, the sunk copy is removed and a new one made. A new copy is the only way back to a whole ship: fallen masts are destroyed as they sink. Copies keep the template's references to the scene; `GameSceneWiring` gives each respawn the world (`UseWorld`): its ground, so a moving ship stops at a shore, and its wind, for the sails.
- **The giant at anchor.** The pirate giant lies at anchor at (-150, 0, 200), inside the start clearing, which was widened for it so its whole hull floats in open water in every world; its own `ShipRespawn` brings it back.
- **The circling brig fights.** The template of the second brig carries a `LearnedHelm` beside its `CircleHelm`: it sails its circle until a ship of another side comes near, then fights as the learned captain, and returns to its circle when left alone (the switch is in "The learned helm"). A copy made by `ShipRespawn` has both.
- Neither brig is saved: both start whole on every load.

## The learned helm (`LearnedHelm`, `MlpPolicy`)

- **In the game.** `LearnedHelm` steers a ship as the brig trained in the simulator (`Tools/sim`) does.
  The Game scene's circling brig has one beside its `CircleHelm`, on `brig_helm_v3.json`; no other ship does.
  Other ship types, as its own ship or as the enemy it fights, are not tested beyond the sloop it was trained against.
  On a ship with no `CircleHelm`, as in `LearnedHelmCaptureTests`, it is always engaged and steers by the network whenever an enemy is within its search radius.
- **The weights.** `Assets/Settings/brig_helm_v3.json`, a copy of `Tools/sim/weights/brig_helm_v3.json` (its format is in `Tools/sim/README.md`, "The exported policy"), set on the helm as a `TextAsset`.
  It was trained among the game's islands and forts, and on the open sea one time in five, against a sloop that circles either way round, sails straight on, or keeps station abeam of the brig (`TERRAIN_MIXED_DUEL` in `Tools/sim/sim/env.py`).
  The earlier exports, `brig_helm_v1.json` and `brig_helm_v2.json`, stay in `Tools/sim/weights` only; they observe 14 numbers, and the helm refuses them.
  `MlpPolicy` reads it with `JsonUtility` and runs it by hand: dense layers of 26, 64, 64 and 2, tanh after each, no allocation per decision.
  It reads dense layers and tanh only; a network that needs more goes through Unity's Inference Engine instead.
- **A decision** every 0.1 s of game time (the file's `decision_seconds`), summed from the frame steps: it observes, runs the network, and holds the throttle and steering it gives through `SetInput` until the next.
- **The observation**, 26 numbers in the simulator's order (`OBSERVATION` in `Tools/sim/sim/env.py`).
  Its own ship: speed over the type's top speed, smoothed steering, health; for starboard then port, the reload left over the reload time (0 when ready) and 1 while a volley fires.
  The enemy: the range between the ships' origins over the gun range; the sine and cosine of its bearing off the bow (`atan2(dx, dz)` less the own yaw, clockwise from above, positive to starboard); the sine and cosine of its yaw less the own yaw; its speed over its type's top speed; its health.
  The land: eight rays, the first along the bow, then every 45 degrees clockwise, each sampled every 4 m out to 120 m on the world's ground (`UseGround`, given with `HullContact`'s by `GameSceneWiring` and `ShipRespawn`); the distance to the first sample shallower than the ship's draft or on a pier, over 120 m, 1 when clear or with no ground.
  The simulator reads a pier at the nearest sample of its 4 m grid and the game exactly, so a pier ray can differ by up to one sample.
  The fort: the nearest fort of the ship's own side that can fight within 240 m of the ship, measured to the fort's root (found on the `Fort` layer); its range over 240 m, the sine and cosine of its bearing off the bow, and 1; with none, 1, 0, 0 and 0.
  `LearnedHelmTests` checks the 26 numbers against the simulator's for the same places, from the fixture `Tools/sim/fixtures/helm_parity.json` that `Tools/sim/sim/parity.py` writes.
- **The enemy** is the nearest afloat ship of another side, of any type, found on the gunnery's target layers within `_searchRadius` (400 m).
  With no enemy the helm holds throttle 0 and the rudder amidships; a sinking ship no longer answers it.
- **The switch**, with a `CircleHelm` beside it:
  idle, the circle sails the ship and the helm only looks for an enemy at each decision; it engages, switching the circle off and steering by the network, when the nearest enemy is within `_engageRange` (150 m), or when the ship's `ShipDamage.Damaged` has fired since the last decision and an enemy is within the search radius.
  `Damaged` cannot tell a ball from a ram or a grounding, so a blow with no enemy within the search radius changes nothing and is forgotten at the next decision.
  Engaged, it hands the ship back, switching the circle on, once `_leaveSeconds` (10 s) have passed with no enemy within `_leaveRange` (300 m); an enemy within it, seen at any decision, restarts the count.
  Engaged with no enemy at all it holds throttle 0 until then.
  The circle steers the ship back onto its circle from wherever it is, as after a push.
  It subscribes to `Damaged` in `OnEnable` and unsubscribes in `OnDisable`; a `ShipRespawn` copy is made inactive and switched on, so each copy subscribes on its own.
  The three numbers are serialized fields with tooltips.
- It observes through internal reads: `ShipController.Speed` and `Steering`, `Broadside.ReloadLeft`, `IsFiring` and `Gunnery`.

## In the player's view

- **Bars over other ships and forts** (`ShipBars`, on the HUD under `HullBar`, `docs/systems/ui-system.md`): each gun target that can fight within 180 m of the player's ship, found on the player's gunnery's `Targets` layers, gets a bar `_overRail` (6 m) over its `BarPoint` (a ship's rail amidships, its freeboard: 9 m over the water on the brig, 16 m on the giant; a fort's `BarHeight`, 15.5 m, over its tower), its fill the health, red for another side and green for the player's. A sunk ship or a silenced fort has none.
- **Shake** (`CameraController.Shake`, `docs/systems/camera-controller.md`): small on the player's volleys (`VolleyShake`, 0.12 m), larger on the hits it takes (`HitShakePerHealth`, 10 m per share of health, at most `ShakeMost`, 0.8 m).
- The chase camera looks ahead of the ship, and a broadside fight puts the enemy on the beam, at the edge of the screen or beyond; its bar shows only when it is on the screen.

## Cost

- Balls: up to 32 renderers, one material, only while flying. Particles: five systems, five draws while any of their particles live; the smoke is the overdraw.
- Barrels: 12 objects on the sloop, 18 on the brig, 30 on the frigate and 66 on the giant (both its rows armed), 6 on a fort, one material each. Each gun is about 390 triangles with its truck carriage (the carriages are in the hull; a covered row has none, and its barrels keep only the muzzle's ring, the rest hidden behind the port).
- No allocation per frame: fixed pools and buffers, non-allocating queries.

## Tests

- `BroadsideTests` (EditMode): a side bears on a ship within range and within the arc both ways, never on its own side, on the nearest; a volley's guns a gap apart then the reload, two rows firing together; the solved arc through a still target and, led, onto a moving one; a ball's damage over the target's strength at the point struck, passing through its own hull; a ball that hits nothing dropped; barrels turning toward the target within the arc, raised, running in and out; chasers bearing ahead and stern guns astern and not on the beam, a type without them bearing on nothing ahead or astern, a chaser volley hitting the ship ahead; a ball meeting the water 1 m short of a hull striking it after its splash, 5 m short only splashing; a ship on the water aimed at half its freeboard whole on a flat sea, at the middle between the water and the rail when settled below it, at its rail when under it, the water read at its side toward the gun and at the arrival.
- `AimAboveWaterTests` (EditMode): the game's brig, sloop, gunnery and water; one volley from the brig at a sloop whole and at health 0.3, over 16 sea states at 40 and 80 m; the damaged sloop takes at least 90% of the whole one's hits and no volley at it loses more than half its balls; the table of each volley in the test output.
- `FortTests` (EditMode): a fort bears on a ship of another side within its range and its arc, not beyond the range or behind it, never on its own side, on the nearest; its guns one at a time a gap apart, each reloading, each from its mouth; a target far to one side fired at only by the guns on that side, the others at rest; its balls striking a ship for its damage over the ship's strength; a ship's broadside bearing on a fort, its balls taking their damage over the fort's strength; silenced at no health (no more shots, barrels at rest, smoke, not fought), restored whole and firing; a fort's ball passing through its own body.
- `CombatEffectsTests` (EditMode): a launch flashes and smokes, a hull hit throws splinters and dust, a wreck smokes from above its heaviest hit only below the threshold.
- `CircleHelmTests` (EditMode): onto the circle from inside and outside, round the way it is told, back after a push.
- `LearnedHelmTests` (EditMode): the C# forward pass gives the simulator's actions on the 100 checks exported with the weights; a file with another activation refused; the game's copy of the weights the simulator's; two hand-placed ships observed, at rest and under way with the port side firing, as the simulator's `observe_ship` does; the helm steering by the network, and holding still with no enemy; the switch: idle with no enemy or one just beyond 150 m, engaged within 150 m, engaged by a hit from farther with an enemy in the search radius, not by a hit with none, given back after 10 s with the enemy beyond 300 m or gone, not while one is within 300 m (shorter spells away do not add up), and always engaged with no `CircleHelm`.
- `LearnedHelmCaptureTests` (PlayMode): the learned brig against one sloop and against two on `CircleHelm` circles to starboard, against one circling to port, and against one sailing straight on past it, in open water; with `CAPTURE_SEQUENCE_DIR`, a folder per fight with frames from above, `fight.csv` (a line per second) and `summary.txt`.
- `ShipBarsTests` (EditMode): a bar for each other ship in reach, none for the player's, beyond reach or behind the camera, coloured by side, filled to health; a red bar over a fort in reach at its bar point, filled to its health, none beyond reach or once silenced; the shake dying away.
- `ShipsAtSeaTests` (PlayMode): a sunk ship back after the delay only when the player is clear; the Game scene's circling brig on its circle for a minute without running aground and not engaged while the player is far; it turns to fight and fires a volley when the player's sloop is 120 m off; a hit from farther engages it only while its helm is on (so a respawned copy hears its hull's hits); the anchored giant in water deeper than its draft along its whole hull in three new worlds.
- `FightTests` (PlayMode): the sloop abeam of the anchored brig; both fire and both are hit, a bar over the brig, the sunk brig back.
- `BuiltModelTests`: a barrel's mouth at each of the type's guns, every battery; a barrel object per gun of each battery, a broadside's on its side.
