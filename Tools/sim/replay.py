"""
A capture's start replayed in the simulator: the brig on an exported policy against the capture's sloops, over random streams.

`LearnedHelmCaptureTests` writes a `start.json` beside each fight's frames: the world's seed, the terrain export's
patch the fight lies in (`none` for the open sea), the fight's length in seconds, and each ship's type, side, place,
yaw and helm (`learned` for the brig; `circle` with its centre, radius, direction and throttle, or `straight` with its
throttle, for a sloop).
This builds the simulator's state on that patch with its forts, runs the policy deterministically (as train.py and
sim.evaluate run an exported policy) for the fight's length over N random streams (the simulator's aim, scatter and
mast draws), and prints per stream and as a range what the capture's FightLog counts:

- when each ship started to sink;
- the brig's hits on the sloops, the forts' hits on them, and the sloops' hits on the brig, each counted while the
  ship struck still had health (the game's ShipDamage.Damaged is raised only then);
- each ship's groundings (aground steps less than GROUNDING_GAP_S apart are one) and its time aground;
- the closest approach between the brig's and an afloat sloop's origins.

Counting stops AFTER_SINKING_S after the brig or every sloop stops being afloat, as the capture's loop does.
The forts' hits are not counted by the simulator: they are the sloops' health lost to balls less the brig's hits'
share, over a fort ball's damage, per decision (exact unless a decision holds a capped hit of each).

From this folder:

    uv run python replay.py START_JSON [START_JSON ...] [--streams 20] [--weights weights/brig_helm_v3.json] [--seed 0]
"""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path
from typing import NamedTuple

import jax
import jax.numpy as jnp
import numpy as np

from sim import export, ppo
from sim import terrain as terrain_mod
from sim.env import DUEL, EnvState, PirateEnv
from sim.forts import from_patch
from sim.helms import Circle
from sim.state import DT, FORT_SIDE, PHYSICS_PER_DECISION, afloat, forward, make_state
from sim.terrain import NO_PATCH
from sim.types import FORT, TYPE_NAMES, TYPES

WEIGHTS = Path(__file__).resolve().parent / "weights" / "brig_helm_v3.json"
STREAMS = 20
OPEN_SEA = "none"
LEARNED, CIRCLE, STRAIGHT = "learned", "circle", "straight"
HELMS = (LEARNED, CIRCLE, STRAIGHT)
# The game's ShipSide by name: the forts fight on the pirates' side, the simulator's FORT_SIDE.
SIDES = {"Pirates": FORT_SIDE, "Player": 1 - FORT_SIDE}
# LearnedHelmCaptureTests.AfterSinkingSeconds: the capture runs on this long after the fight is over.
AFTER_SINKING_S = 3.0
# FightLog.GroundingGapSeconds: aground steps closer together than this are one grounding.
GROUNDING_GAP_S = 1.0
DECISION_S = DT * PHYSICS_PER_DECISION


class StartError(ValueError):
    """A start file the replay cannot use: a missing or unknown field, no learned ship or more than one, a patch of another seed."""


class ShipStart(NamedTuple):
    """One ship of a start: type and side as the simulator's indices, place, yaw in degrees, and helm."""

    type: int
    side: int
    x: float
    z: float
    yaw_deg: float
    helm: str
    circle_x: float = 0.0
    circle_z: float = 0.0
    radius: float = 0.0
    to_starboard: bool = False
    throttle: float = 0.0


class Start(NamedTuple):
    """A fight's start as the capture wrote it; `patch` None on the open sea."""

    world_seed: int
    patch: str | None
    seconds: float
    ships: tuple


def _field(record: dict, name: str, where: str):
    if name not in record:
        raise StartError(f"{where} has no '{name}'")
    return record[name]


def parse_start(document: dict) -> Start:
    """A start from the capture's JSON document; StartError when it cannot be replayed."""
    ships = []
    for i, record in enumerate(_field(document, "ships", "the start")):
        where = f"ship {i}"
        type_name = _field(record, "type", where)
        if type_name not in TYPE_NAMES:
            raise StartError(f"{where}: type '{type_name}' is none of {TYPE_NAMES}")
        side = _field(record, "side", where)
        if side not in SIDES:
            raise StartError(f"{where}: side '{side}' is none of {tuple(SIDES)}")
        helm = _field(record, "helm", where)
        if helm not in HELMS:
            raise StartError(f"{where}: helm '{helm}' is none of {HELMS}")
        ship = ShipStart(
            type=TYPE_NAMES.index(type_name),
            side=SIDES[side],
            x=float(_field(record, "x", where)),
            z=float(_field(record, "z", where)),
            yaw_deg=float(_field(record, "yawDeg", where)),
            helm=helm,
        )
        if helm != LEARNED:
            ship = ship._replace(throttle=float(_field(record, "throttle", where)))
        if helm == CIRCLE:
            ship = ship._replace(
                circle_x=float(_field(record, "circleX", where)),
                circle_z=float(_field(record, "circleZ", where)),
                radius=float(_field(record, "radius", where)),
                to_starboard=bool(_field(record, "toStarboard", where)),
            )
        ships.append(ship)
    learned = [s for s in ships if s.helm == LEARNED]
    if len(learned) != 1 or len(ships) < 2:
        raise StartError(f"a start needs one learned ship and at least one other, not {len(learned)} of {len(ships)}")
    patch = str(_field(document, "patch", "the start"))
    return Start(
        world_seed=int(_field(document, "worldSeed", "the start")),
        patch=None if patch == OPEN_SEA else patch,
        seconds=float(_field(document, "seconds", "the start")),
        ships=tuple(ships),
    )


def read_start(path: Path) -> Start:
    """A start from a capture's `start.json`."""
    return parse_start(json.loads(Path(path).read_text()))


def terrain_of(start: Start, folder: Path = terrain_mod.FOLDER):
    """The start's patch as a one-patch Terrain and its index (0), or (None, NO_PATCH) on the open sea."""
    if start.patch is None:
        return None, NO_PATCH
    patch = terrain_mod.read_patch(folder / f"{start.patch}.json")
    if patch.seed != start.world_seed:
        raise StartError(f"patch {start.patch} is of seed {patch.seed}, the capture's world is {start.world_seed}")
    terrain = terrain_mod.make_terrain(
        patch.heights[None], patch.piers[None], patch.centre[None], patch.spacing, patch.seabed, [patch.forts]
    )
    return terrain, 0


def initial_state(start: Start, terrain, patch: int) -> EnvState:
    """The simulator's state at the start: the ships at rest where the capture placed them, the patch's forts, the helms."""
    ships = start.ships
    sim = make_state(
        [s.type for s in ships],
        [s.side for s in ships],
        [s.x for s in ships],
        [s.z for s in ships],
        [s.yaw_deg for s in ships],
        from_patch(terrain, jnp.asarray(patch, dtype=jnp.int32)) if terrain is not None else None,
    )
    circle = Circle(
        centre_x=jnp.asarray([s.circle_x for s in ships], dtype=jnp.float32),
        centre_z=jnp.asarray([s.circle_z for s in ships], dtype=jnp.float32),
        radius=jnp.asarray([s.radius for s in ships], dtype=jnp.float32),
        to_starboard=jnp.asarray([s.to_starboard for s in ships], dtype=bool),
        throttle=jnp.asarray([s.throttle for s in ships], dtype=jnp.float32),
        straight=jnp.asarray([s.helm == STRAIGHT for s in ships], dtype=bool),
        station=jnp.zeros(len(ships), dtype=bool),
    )
    return EnvState(
        sim=sim, circle=circle, patch=jnp.asarray(patch, dtype=jnp.int32), no_water_start=jnp.asarray(False)
    )


def aground_at_start(start: Start, terrain, patch: int) -> list:
    """The ships whose origin, bow or stern is over ground shallower than their draft or on a pier at the start."""
    if terrain is None:
        return []
    stuck = []
    for i, s in enumerate(start.ships):
        fx, fz = forward(math.radians(s.yaw_deg))
        half = float(TYPES.half_length[s.type])
        for along in (0.0, half, -half):
            if bool(terrain_mod.blocked(terrain, patch, s.x + fx * along, s.z + fz * along, TYPES.draft[s.type])):
                stuck.append(i)
                break
    return stuck


class Trace(NamedTuple):
    """Each decision's end: (decisions, ships) per field."""

    afloat: jnp.ndarray
    health: jnp.ndarray
    hits: jnp.ndarray
    groundings: jnp.ndarray
    ground_damage: jnp.ndarray
    x: jnp.ndarray
    z: jnp.ndarray


def replay(start: Start, document: dict, streams: int = STREAMS, seed: int = 0, folder: Path = terrain_mod.FOLDER):
    """
    The start played over `streams` random streams of the simulator, the learned ship on the exported policy
    `document`; per stream the numbers of `measure`, and the ships that started aground.
    """
    terrain, patch = terrain_of(start, folder)
    ships = start.ships
    helmed = tuple(s.helm != LEARNED for s in ships)
    scenario = DUEL._replace(
        types=tuple(s.type for s in ships),
        sides=tuple(s.side for s in ships),
        helmed=helmed,
        terrain=terrain is not None,
    )
    decisions = round(start.seconds / DECISION_S)
    env = PirateEnv(scenario, max_steps=decisions, terrain=terrain)
    agent = env.agents[0]
    params = export.params_of(document)
    inputs = export.observation_length(document)
    state = initial_state(start, terrain, patch)

    def one(key):
        def body(carry, k):
            state, obs = carry
            action = ppo.deterministic(params, obs[:inputs])
            obs, state, _, _, _ = env.step_env(k, state, {agent: action})
            sim = state.sim
            trace = Trace(
                afloat=afloat(sim.ships),
                health=sim.ships.health,
                hits=sim.hits,
                groundings=sim.groundings,
                ground_damage=sim.ground_damage,
                x=sim.ships.x,
                z=sim.ships.z,
            )
            return (state, obs[agent]), trace

        first = env.observe(state.sim, state.patch)[agent]
        _, trace = jax.lax.scan(body, (state, first), jax.random.split(key, decisions))
        return trace

    traces = jax.jit(jax.vmap(one))(jax.random.split(jax.random.PRNGKey(seed), streams))
    traces = jax.tree.map(np.asarray, traces)
    learner = env.agent_ships[0]
    results = [measure(jax.tree.map(lambda a, s=s: a[s], traces), start, learner) for s in range(streams)]
    return results, aground_at_start(start, terrain, patch)


def measure(trace: Trace, start: Start, learner: int) -> dict:
    """One stream's numbers, as the capture's FightLog counts them; times in seconds at the end of a decision, None for never."""
    ships = start.ships
    n = len(ships)
    steps = trace.afloat.shape[0]
    times = DECISION_S * np.arange(1, steps + 1)
    sloops = [i for i in range(n) if i != learner]

    sunk = [None] * n
    for i in range(n):
        gone = np.flatnonzero(~trace.afloat[:, i])
        sunk[i] = float(times[gone[0]]) if gone.size else None
    over_flags = ~trace.afloat[:, learner] | np.all(~trace.afloat[:, sloops], axis=1)
    over = np.flatnonzero(over_flags)
    end = float(times[over[0]]) + AFTER_SINKING_S if over.size else math.inf
    counted = times <= end + 1e-6

    # The state at each decision's start: the start itself before the first.
    start_afloat = np.vstack([np.ones((1, n), dtype=bool), trace.afloat[:-1]])
    new_hits = np.diff(np.vstack([np.zeros((1, n)), trace.hits]), axis=0)
    any_sloop = np.any(start_afloat[:, sloops], axis=1)
    dealt = int(np.sum(new_hits[:, learner] * (counted & any_sloop)))
    taken = int(np.sum(np.sum(new_hits[:, sloops], axis=1) * (counted & start_afloat[:, learner])))

    # The forts' hits on the sloops, from the health the sloops lost to balls.
    sloop_type = ships[sloops[0]].type
    brig_ball = float(TYPES.ball_damage[ships[learner].type] / TYPES.hull_strength[sloop_type])
    fort_ball = float(FORT.ball_damage / TYPES.hull_strength[sloop_type])
    lost = np.diff(np.vstack([np.zeros((1, n)), (1.0 - trace.health) - trace.ground_damage]), axis=0)
    fort_share = np.sum(lost[:, sloops], axis=1) - new_hits[:, learner] * brig_ball
    fort_hits = int(np.sum(np.maximum(0.0, np.ceil(fort_share / fort_ball - 1e-3)) * counted))

    new_ground = np.diff(np.vstack([np.zeros((1, n)), trace.groundings]), axis=0) * counted[:, None]
    groundings, aground_s = [], []
    for i in range(n):
        at = times[new_ground[:, i] > 0]
        starts = 1 + np.sum(np.diff(at) >= GROUNDING_GAP_S - 1e-6) if at.size else 0
        groundings.append(int(starts))
        aground_s.append(float(np.sum(new_ground[:, i]) * DT))

    apart = np.hypot(trace.x[:, sloops] - trace.x[:, [learner]], trace.z[:, sloops] - trace.z[:, [learner]])
    apart = np.where(trace.afloat[:, sloops] & counted[:, None], apart, np.inf)
    return {
        "sunk": sunk,
        "dealt": dealt + fort_hits,
        "fort_hits": fort_hits,
        "taken": taken,
        "groundings": groundings,
        "aground_s": aground_s,
        "closest": float(np.min(apart)),
    }


def _cell(value) -> str:
    """A number of the table: seconds and metres to a tenth, counts whole, never as '-'."""
    if value is None:
        return "-"
    return f"{value:.1f}" if isinstance(value, float) else str(value)


def columns(start: Start, learner: int) -> list:
    """The table's columns: a name and a function of a stream's results to its number (None for never)."""
    names = ["brig" if i == learner else f"sloop{i - (i > learner)}" for i in range(len(start.ships))]
    cols = [(f"{names[i]} sunk s", lambda r, i=i: r["sunk"][i]) for i in range(len(start.ships))]
    cols += [
        ("dealt", lambda r: r["dealt"]),
        ("of which forts", lambda r: r["fort_hits"]),
        ("taken", lambda r: r["taken"]),
    ]
    for i in range(len(start.ships)):
        cols += [(f"{names[i]} groundings", lambda r, i=i: r["groundings"][i])]
        cols += [(f"{names[i]} aground s", lambda r, i=i: r["aground_s"][i])]
    cols += [("closest m", lambda r: r["closest"])]
    return cols


def report(path: Path, start: Start, results: list, stuck: list) -> str:
    """The table of a replay: a row per stream, then the range of each column over the streams."""
    learner = [s.helm for s in start.ships].index(LEARNED)
    cols = columns(start, learner)
    lines = [
        f"{path}: world {start.world_seed}, patch {start.patch or OPEN_SEA}, {start.seconds:.0f} s, {len(results)} streams"
    ]
    if stuck:
        lines.append(f"  warning: ships {stuck} start over ground or a pier")
    lines.append("  " + " | ".join(["stream"] + [name for name, _ in cols]))
    for s, r in enumerate(results):
        cells = [str(s)] + [_cell(f(r)) for _, f in cols]
        lines.append("  " + " | ".join(cells))
    ranges = []
    for name, f in cols:
        values = [f(r) for r in results]
        known = [v for v in values if v is not None]
        if not known:
            ranges.append("never")
            continue
        text = f"{_cell(min(known))} to {_cell(max(known))}"
        if len(known) < len(values):
            text += f" ({len(known)} of {len(values)})"
        ranges.append(text)
    lines.append("  " + " | ".join(["range"] + ranges))
    return "\n".join(lines)


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("starts", type=Path, nargs="+", help="start.json files of LearnedHelmCaptureTests")
    parser.add_argument("--streams", type=int, default=STREAMS)
    parser.add_argument("--weights", type=Path, default=WEIGHTS)
    parser.add_argument("--seed", type=int, default=0, help="the key the streams are split from")
    args = parser.parse_args()
    document = export.load(args.weights)
    for path in args.starts:
        start = read_start(path)
        results, stuck = replay(start, document, args.streams, args.seed)
        print(report(path, start, results, stuck))


if __name__ == "__main__":
    main()
