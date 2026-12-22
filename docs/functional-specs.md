# Artificial Pirate - functional spec

What the game is now, what is in and out of its scope, and the decisions that hold across it.
How each part works is in its system page, linked from [Systems](#systems); this page does not repeat it.
A feature that changes anything here changes this page in its own branch ([Keeping this page current](#keeping-this-page-current)).

---

## The game

A 3D naval game for Android phones, played in landscape.
The player sails a sloop with one virtual stick across a sea that grows as it sails: islands generated from a seed, cell by cell, in archipelagos and stretches of open sea, villages with a pier on some islands, a minimap and a full map of what has been explored.
Ships are built from parts (hull, masts, sails, rigging, fittings, guns on their carriages) by the asset builders, so several types share one model: the sloop, a brig, a frigate, and a giant three-master with the size and look of the Amerigo Vespucci.
The day goes round in about 12 minutes of play, from a morning through midday and a golden hour to a moonlit night, under a sky with clouds that the sea reflects and fades into.
Each world has its own wind, and each ship's sails are trimmed to it as the ship turns; the wind is seen, not sailed.
Ships fight with their broadsides: a ship's guns fire on their own at a ship of another side in range on its beam, so the player fights by steering, and the barrels turn to the shot. The frigate and the giant also carry chasers firing ahead and guns firing astern.
Hulls take damage from the balls where they strike, and when they ram a ship or run aground: a damaged ship is slower, sits lower and lists, its hull shows the hits, a badly damaged one smokes, and a hard hit can bring a mast down.
A ruined hull sinks; the player's sinking ends the game. A pirate brig and the pirate giant lie at anchor near the start and another brig sails a circle, turns to fight a ship that comes near or hits it, and goes back to its circle when left alone; a sunk one comes back.
About half the villages, and always the one near the start, have a small stone fort of six guns on the shore beyond the village's end; it fires at the player from farther than a ship's guns reach, can be silenced by the player's guns, and is whole again when its island is next built.
The session is saved and continued from the menu. Three cameras follow the ship (behind it, high above it, from the helm), chosen in the settings or with a button while sailing; the maps show every ship as a small icon of its kind, and every village and fort seen.

Priorities, in order: a steady frame rate on a mid-range phone, code an agent can read and change safely, a fast loop from change to device, then looks.

---

## Scope

Something moves between these lists through a plan in `plans/`, which updates this page.

**In the game:** sailing (kinematic), the chase camera and its shake, the generated world and its maps, archipelagos and open sea, villages with a pier seen from afar and marked on both maps once explored (a pier stops a ship as a shore does), the time of day (a sun and a moon, clouds, stars, the light and the water's colours changing with it), stylized water with waves, shore foam and ripples, floating props, four ship types (the sloop, the brig, the frigate, the giant), the wind and sails trimmed to it, ship against ship and against the shore, guns that fire on their own (broadsides, bow chasers and stern guns on the bigger ships, aimed barrels on truck carriages, the balls' hits, flash, smoke, splinters, splashes), hull damage, smoke from a wreck, broken masts, sinking and game over, a ship sailing a circle on its own, a learned captain (trained in a simulator) that takes that ship's helm to fight a ship that comes near and gives it back, sunk ships coming back, forts by half the villages that fire back and are silenced, bars over other ships and forts, three cameras (chase, bird's eye, helm steady or riding), a settings screen, ships, villages and forts on both maps as icons, the choice of the player's ship and of the time of day (development builds), the app's icon, the save, the diagnostics report and the debug overlay.

**Next** (wanted, not yet planned; work toward it is not blocked): ships that choose where to sail and chase, a wind that is sailed (the speed by the point of sail, none head to wind), more ship types, more things to find on islands (beyond villages), using a village's dock (a repair or a save alongside), villages laid out house by house so no two are alike, sound, chain shot at the masts, forts in pairs across a channel, a fort that stays down (kept in the save), the helm view in a milder sea (both its motions are hard to watch in today's waves), why memory rises by about 30 MB when a second game starts in one session and stays there (seen in the diagnostics report on the phone, within the memory budget).

**Not planned** (do not build without a plan that moves it): multiplayer, an economy or progression, cloud save, in-app purchases, ads, analytics, localization, accessibility settings, controller support, tablet or foldable layouts, realistic water physics.

---

## Locked decisions

| Concern        | Decision                                  | Why                                    |
| -------------- | ----------------------------------------- | -------------------------------------- |
| Engine         | **Unity 6.4** (`6000.4.4f1`)              | Supported Update release, kept until the next LTS ships, then moved to it |
| Render         | **URP**                                   | Best mobile performance for the look   |
| Scripting      | **C# / .NET Standard 2.1**                | Unity 6's default                      |
| Backend        | **IL2CPP**, ARM64 only                    | Required for the Play Store            |
| Input          | **Unity Input System**                    | Actions abstract touch and keyboard    |
| Movement       | **Kinematic / arcade**                    | Deterministic, no physics instability  |
| Water          | **Custom URP shader (stylized)**: Gerstner waves, shore foam from a depth map, a 256x256 ripple step ([water](systems/water.md)) | Reactive in one draw; no fluid simulation |
| Models         | **Built by script**: Blender builders export FBX ([building_assets](building_assets.md)) | Repeatable, reviewable, one change for every ship type |
| Camera         | **Third-person chase**                    | Mobile-friendly, no free look          |
| Orientation    | **Landscape only**                        | One layout to design for               |
| Scenes         | **Additive scenes over a persistent root** | Clean lifetimes                       |
| Save           | **JSON file in `Application.persistentDataPath`** ([save-system](systems/save-system.md)) | Inspectable, portable |
| Settings       | **`PlayerPrefs`** (`GameSettings`, [game-manager](systems/game-manager.md)) | Kept on the phone, not in the save; as the volumes are |
| Builds         | **Local scripts** (`Tools/build-android.sh`) | No CI                               |

Anything not listed is **not decided**: raise it in a plan rather than introducing a silent default.

---

## Platform

- Reference device: a Pixel 7-class phone (mid-range Android, 2022 on); the budgets are in [performance-budget](performance-budget.md).
- Google Play: `targetSdkVersion` 35 or above, ARM64 only, AAB for releases ([build-and-release](build-and-release.md)).

---

## Lifecycle

```
App launch
  -> Boot (init systems, load Persistent additively)
  -> Loading -> Menu
  -> Game (additive over Persistent) -> Pause / Resume
  -> Back to the menu (unload Game), or the player's ship sinks -> Game over -> Menu (the save deleted)
  -> Quit
```

- [GameManager](systems/game-manager.md) owns every state change (`GameState`: Boot, Loading, Menu, Playing, Paused, GameOver).
- No scene owns global state; scenes are passive, GameManager wires them.

---

## Scenes

| Scene        | Loaded as | Lifetime              | Contents                                |
| ------------ | --------- | --------------------- | --------------------------------------- |
| `Boot`       | Single    | First frame only      | `GameBootstrap` only                    |
| `Persistent` | Additive  | Whole session         | GameManager, Input, Save, Audio, UI root |
| `Menu`       | Single    | While in the menu     | Main menu UI                            |
| `Game`       | Additive  | While playing         | The ships, water, the generated world, floating props, the HUD, the camera |

---

## Controls

| Action         | Touch                                  | Editor (keyboard) |
| -------------- | -------------------------------------- | ----------------- |
| Throttle       | Virtual stick, Y axis                  | `W` / `S`         |
| Steering       | Virtual stick, X axis                  | `A` / `D`         |
| Pause          | Pause button, top left                 | `Esc`             |
| Map            | Tap the minimap                        | Click the minimap |
| Camera         | CAM button, beside the pause button: chase, bird's eye, helm in turn | Click it |
| Debug overlay  | Three-finger tap (development builds)  | `F1`              |

---

## Screens

UI Toolkit screens, in the safe area, routed by `UISystem` by `ScreenId` ([ui-system](systems/ui-system.md)):

| Screen | `ScreenId` | What it offers |
| ------ | ---------- | -------------- |
| Main menu | `Menu` | New Game, Continue (when a save exists), Settings, Diagnostics, Quit |
| Pause | `Pause` | Resume, Main Menu, Settings, Diagnostics |
| Map | `Map` | The explored world over the paused game, with the ships on it: centre on the ship, reset zoom, close |
| Game over | `GameOver` | The ship has sunk: Main Menu |
| Diagnostics | `Diagnostics` | The diagnostics report: copy, share, the previous session's |
| Settings | `Settings` | The camera (Chase, Bird's eye, Helm), the helm camera steady or riding; in development builds the ship sailed from the next game (Sloop, Brig, Frigate, Giant) and the time of day held or running; Back |

Also: the loading screen (at least 0.5 s, so it does not flash), and the Game scene's HUD in uGUI (the stick, the pause button, the camera button, the minimap with the ships and villages near, the hull bar, bars over the other ships near the player's).

---

## Systems

Each has a page under [systems/](systems/):

| System | Page | Also in the page |
| ------ | ---- | ---------------- |
| Entry point, loads Persistent | [game-bootstrap](systems/game-bootstrap.md) | |
| State machine, scene coordination | [game-manager](systems/game-manager.md) | game over |
| Async additive load and unload | [scene-loader](systems/scene-loader.md) | |
| Input abstraction | [input-manager](systems/input-manager.md) | |
| Ships | [ship-controller](systems/ship-controller.md) | ship types, hull contact, damage, masts, hull marks, riding the waves |
| Combat | [combat](systems/combat.md) | sides, guns and barrels, the gun target, forts, balls, effects, ships at sea, coming back, bars over ships and forts |
| Chase camera | [camera-controller](systems/camera-controller.md) | |
| The world | [world](systems/world.md) | regions, islands, villages, piers and forts, streaming, the water's depth, the minimap and map |
| Water | [water](systems/water.md) | waves, floating props, ripples, shore |
| Sky | [sky](systems/sky.md) | the time of day, the sky and its clouds, the light and the water's colours |
| JSON save | [save-system](systems/save-system.md) | the save's schema |
| Music and sound | [audio-manager](systems/audio-manager.md) | |
| UI Toolkit roots, screens, safe area | [ui-system](systems/ui-system.md) | the HUD, the hull bar |
| Logging | [logging](systems/logging.md) | the diagnostics report, the debug overlay |

---

## Errors

| Failure                       | Behaviour                               |
| ----------------------------- | --------------------------------------- |
| Scene load fails              | Log an error, return to the menu        |
| Save file corrupt             | Back it up and start fresh ([save-system](systems/save-system.md)) |
| Missing component reference   | Log an error, the system stays in a safe state |
| Input device disconnected     | Neutral input until it is back          |

Never swallow an exception silently; never crash in normal play.
Logging goes through `Game.Systems.Log`; release builds keep warnings and errors ([logging](systems/logging.md)).

---

## Release checks

A build goes to testers when all of these hold on the reference phone:

- Cold start to the menu in under 5 s.
- Menu to game to menu, repeatedly, without leaks.
- New Game, sail, pause, resume; quit, relaunch, Continue restores the ship, its damage and the world.
- The ship sinks to game over and back to the menu, with no save left.
- A fight with each brig: both sides fire and hit, the sunk brig comes back.
- 60 fps held, by the diagnostics report, as [performance-budget](performance-budget.md) measures it.
- No errors or warnings in logcat in normal play.

---

## Keeping this page current

- A plan in `plans/` says in its start file what it changes on this page (scope, a decision, a screen, a control, a system).
- The change lands in the feature's own branch, by its last phase; that phase's "Done when" names this page, as it names the system pages.
- `Tools/spec_check.py`, run by `Tools/gates.sh`, fails when a system page is missing from [Systems](#systems), a `ScreenId` from [Screens](#screens), or when the save's version in [save-system](systems/save-system.md#schema) differs from the code's.
