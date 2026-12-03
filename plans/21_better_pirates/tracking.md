# implementation tracking

The crews on the ships' decks, now box-and-pole figures that read as dark posts in the helm view, get a pirate's build, dress and poses, still built by the ship builder and merged into the hull.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- Built in code, merged into the hull's mesh, no motion.
- One figure for every place, about 300 to 500 triangles; more detail on the figures nearest the helm is deferred.
- Poses: standing, hauling, by a gun, on the yards.
- References from Wikimedia Commons, public domain.

## Phases

| #  | Phase                          | Plan                                         | Status  |
| -- | ------------------------------ | -------------------------------------------- | ------- |
| 1  | References and the figure      | [`01_figure.md`](01_figure.md)               | done    |
| 2  | Pirate dress                   | [`02_dress.md`](02_dress.md)                 | done        |
| 3  | Poses by place                 | [`03_poses.md`](03_poses.md)                 | done        |
| 4  | Ships, captures and phone run  | [`04_ships_and_phone.md`](04_ships_and_phone.md) | done |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-11-30 : bootstrapped from the user's request (first read as pirate ships' behaviour, set aside by the user); read `props.py`, the four types' crew lists and `docs/building_assets.md`; helm-view captures of the giant and the brig, seed 7, Mobile quality: the crew read as dark posts with a hat.
- 2026-12-03 : Q1-Q4 answered as recommended; Q2 with a note, more detail on the nearest figures deferred. Phases 1-4 drafted.
- 2026-12-03 : the user's go, with the usual loop; phases planned.
- 2026-12-03 : phase 1 review: the probe needs no new export path (a probe-only builder over the ship package's figure, with the village's palette preview); the Palette material and texture are plain (URP Lit, white, point filtered, no mipmaps), so dark figures were not the material.
- 2026-12-03 : phase 1 - the sailor over a skeleton of joints, 415 triangles, from Rowlandson's seaman; the four ships rebuilt. Hull objects before -> after: sloop 8620 -> 9768, brig 12876 -> 14598, frigate 13952 -> 17970, giant 23068 -> 29669; the giant's anchored masts 6732 -> 11324 and 6632 -> 11224 (yard sailors). The triangle guide in the docs was removed on the user's word (commits 90237d5, 5a6d20e): counts are facts, the phone judges. Gates: spec PASS, compile 0/0, EditMode 369/369, PlayMode 35/35 (a first run hung in the compile step and was killed). Helm captures: frame 0 is lit wrong on every run, the cause of the 11-30 "dark posts"; at 2.5 s the crew read as people in their colours. Commit 8b0e3b4.
- 2026-12-03 : phase 2 review: the palette has 24 of 64 swatches, new ones are appended so every UV stays; T_Palette.png is rewritten by `textures.py palette`; garments are functions over the joints, so phase 3's poses carry them; the leg's widths change with the garment (slops, breeches and stockings, boots).
- 2026-12-03 : phase 2 - the crew dressed, mixed per sailor (tricorne, round hat, bandana, knit cap or hair with a queue; shirt, waistcoat or coat; sash, neckerchief, beard; slops, breeches and stockings, or boots); ten palette swatches; 434 to 571 triangles a sailor. Gates: spec PASS, compile 0/0, EditMode 369/369, PlayMode 35/35. Brig helm capture at 2.5 s reads as a pirate crew. Commit 692779f.
- 2026-12-03 : phase 3 review: carriages stand only under open, armed ports (`props.cannons`), along the ship, so a gun crew kneels beside the breech between two carriages; no registry of deck obstacles exists, so the check is geometric: nothing of the ship's other parts (hull, fittings, carriages, masts, barrels) inside a figure's body, its vertices kept apart from the figures'; the two sailors beside the brig's wheel sit at the helm view's edges.
- 2026-12-03 : phase 3 - poses (hands on hips, arms crossed, hauling with its line, kneeling at a gun, forearms over a yard), the crews posed by place on all four types, gun crews on the sloop (2) and the brig (3); the new clearance check found four sailors standing in hatches or a carriage on the old lists, moved, 0 everywhere. Helm captures of the four types; a sailor in the sloop's line of sight moved aside. Gates: spec PASS, compile 0/0, EditMode 369/369, PlayMode 35/35. Commits b3ffd23 and this one.
- 2026-12-03 : phase 4 review: the four ships were rebuilt in each phase and their counts are in this log; left are the docs page, the APK from the commit and the phone run; no triangle count is weighed (the repo's rule since 5a6d20e), the phone's frame time against the 11-30 run is.
- 2026-12-03 : phase 4 - docs/building_assets.md describes the built crew (the exception to taking people), its poses, crew entries, gun crews and clearance; dev APK built from d5ae543 on a clean tree (81 MB, sha256 db8e62e3...). Waiting on the user's phone run.
- 2026-12-03 : phase 4 - the user's phone run, Pixel 10 Pro, dev APK at d5ae543, the giant: 3352 frames over 55.9 s (helm, then chase and bird's eye), frame p95 16.8 ms, cpu p95 18.8 ms, GPU p50 3.3 ms, p95 8.8 ms, max 10.3 ms, 2 slow frames, 0 problems. Not comparable with the 11-30 run (Pixel 7 Pro, GPU 12.3 / 13.8 ms): the crew's cost on the reference phone is unmeasured. The user closed it with that misalignment, the Pixel 7 not at hand; runs will mostly be on the Pixel 10 Pro from here, and `docs/performance-budget.md` now says a run is compared only with one on the same phone. Phase 4 and the folder done.
