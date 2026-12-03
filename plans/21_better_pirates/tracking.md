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
| 1  | References and the figure      | [`01_figure.md`](01_figure.md)               | planned |
| 2  | Pirate dress                   | [`02_dress.md`](02_dress.md)                 | planned |
| 3  | Poses by place                 | [`03_poses.md`](03_poses.md)                 | planned |
| 4  | Ships, captures and phone run  | [`04_ships_and_phone.md`](04_ships_and_phone.md) | planned |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-11-30 : bootstrapped from the user's request (first read as pirate ships' behaviour, set aside by the user); read `props.py`, the four types' crew lists and `docs/building_assets.md`; helm-view captures of the giant and the brig, seed 7, Mobile quality: the crew read as dark posts with a hat.
- 2026-12-03 : Q1-Q4 answered as recommended; Q2 with a note, more detail on the nearest figures deferred. Phases 1-4 drafted.
- 2026-12-03 : the user's go, with the usual loop; phases planned.
