"""The terrain grid, grounding as HullContact does it, starts on water, the land rays; and the export's check points."""

import json

import jax
import jax.numpy as jnp
import numpy as np
import pytest

from sim import terrain
from sim.env import DUEL, OBSERVATION, TERRAIN_DUEL, VARIED_DUEL, PirateEnv, observe_ship, physics_step
from sim.state import make_state
from sim.types import BRIG, SLOOP, TYPES

# Where the eight land rays are in the observation.
RAYS = slice(OBSERVATION.index("land_0"), OBSERVATION.index("land_0") + 8)
SEABED = -20.0
SPACING = 4.0
SAMPLES = 101  # 400 m a side, from -200 to 200 round a centre at the origin
LAND = 5.0
# A shore across the patch: the seabed up to z = 80, a ramp to LAND at z = 120 (25 m over 40 m), on
# samples, so the bilinear height is exact; the brig's draft 3.4 is reached at 80 + 16.6 / 0.625 = 106.56.
SHORE = (80.0, 120.0)
# A pier over deep water: the samples from row 75 (z = 100) on, in the columns of x = -8 to 8.
PIER_ROW = 75
PIER_COLUMNS = (48, 53)


def grid():
    """The samples' x (columns) and z (rows) of a patch centred on the origin."""
    side = np.arange(SAMPLES) * SPACING - SPACING * (SAMPLES - 1) / 2.0
    return np.meshgrid(side, side)


def shore_and_pier():
    """Patch 0: the shore; patch 1: the pier on deep water."""
    _, z = grid()
    ramp = np.clip((z - SHORE[0]) / (SHORE[1] - SHORE[0]), 0.0, 1.0)
    shore = SEABED + (LAND - SEABED) * ramp
    deep = np.full((SAMPLES, SAMPLES), SEABED)
    piers = np.zeros((2, SAMPLES, SAMPLES), dtype=bool)
    piers[1, PIER_ROW:, PIER_COLUMNS[0] : PIER_COLUMNS[1]] = True
    return terrain.make_terrain(np.stack([shore, deep]), piers, np.zeros((2, 2)), SPACING, SEABED)


TERRAIN = shore_and_pier()


def shore_z(draft):
    """Where the shore's ground reaches -draft."""
    return SHORE[0] + (-draft - SEABED) / (LAND - SEABED) * (SHORE[1] - SHORE[0])


@jax.jit
def step(key, state, throttle, steering, patch):
    return physics_step(key, state, throttle, steering, terrain=TERRAIN, patch=patch)


def sail_until_aground(state, throttle, patch, steps=600):
    """Steps with the throttle held and the rudder amidships until the ship runs aground; the state before and at it."""
    for k in range(steps):
        before = state
        state = step(jax.random.key(k), state, jnp.full(1, throttle), jnp.zeros(1), patch)
        if int(state.groundings[0]) > 0:
            return before, state
    raise AssertionError(f"not aground after {steps} steps")


def moving(ship_type, z, yaw_deg, speed):
    """One ship at (0, z) at `speed` along its bow."""
    state = make_state([ship_type], [0], [0.0], [z], [yaw_deg])
    return state._replace(ships=state.ships._replace(speed=jnp.full(1, speed)))


def blow(speed, ship_type):
    """ShipDamage.OnStruck's share of the health, share 1."""
    h = float(TYPES.harmless_speed[ship_type])
    s = float(TYPES.sinking_speed[ship_type])
    return max(0.0, (speed * speed - h * h) / (s * s))


def test_height_and_pier_on_the_grid():
    x, z = grid()
    # On a sample, its height; half way between two, the mean; off the patch or on the open sea, the seabed.
    assert float(terrain.height_at(TERRAIN, 0, 0.0, 100.0)) == pytest.approx(SEABED + 25.0 * 0.5)
    assert float(terrain.height_at(TERRAIN, 0, 3.0, 102.0)) == pytest.approx(SEABED + 25.0 * 22.0 / 40.0, abs=1e-4)
    assert float(terrain.height_at(TERRAIN, 0, 0.0, 200.0)) == LAND
    assert float(terrain.height_at(TERRAIN, 0, 0.0, 201.0)) == SEABED
    assert float(terrain.height_at(TERRAIN, terrain.NO_PATCH, 0.0, 150.0)) == SEABED
    np.testing.assert_allclose(terrain.height_at(TERRAIN, 0, x, z), np.asarray(TERRAIN.heights[0]), atol=1e-5)
    # The pier at the nearest sample: rows from z = 100 on, so from z = 98.
    assert bool(terrain.pier_at(TERRAIN, 1, 0.0, 98.1))
    assert not bool(terrain.pier_at(TERRAIN, 1, 0.0, 97.9))
    assert not bool(terrain.pier_at(TERRAIN, 1, 30.0, 150.0))
    assert not bool(terrain.pier_at(TERRAIN, 0, 0.0, 150.0))
    assert not bool(terrain.pier_at(TERRAIN, terrain.NO_PATCH, 0.0, 150.0))


def test_ship_sailing_at_a_shore_stops_before_it_with_the_games_damage_and_turns_off():
    # The brig at 7 m/s: aground the step its bow would pass shore_z; it stays where it was, stopped.
    before, at = sail_until_aground(moving(BRIG, 0.0, 0.0, 7.0), 1.0, 0)
    bow = float(at.ships.z[0]) + float(TYPES.half_length[BRIG])
    assert float(at.ships.z[0]) == float(before.ships.z[0])
    assert shore_z(float(TYPES.draft[BRIG])) - 7.0 / 30.0 < bow <= shore_z(float(TYPES.draft[BRIG]))
    assert float(at.ships.speed[0]) == 0.0
    # (49 - 2.25) / 196 = 0.2385, not divided by the brig's hull strength 1.6.
    assert float(at.ships.health[0]) == pytest.approx(1.0 - blow(7.0, BRIG), abs=1e-6)
    assert float(at.ground_damage[0]) == pytest.approx(blow(7.0, BRIG), abs=1e-6)

    # Hard over, it turns while pressed on the shore and sails off, harmed no more.
    state = at
    for k in range(300):
        state = step(jax.random.key(1000 + k), state, jnp.ones(1), jnp.ones(1), 0)
    assert float(jnp.degrees(state.ships.yaw[0])) > 90.0
    assert float(state.ships.z[0]) < float(at.ships.z[0]) - 10.0
    assert float(state.ships.health[0]) == pytest.approx(float(at.ships.health[0]))
    assert float(state.ground_damage[0]) == pytest.approx(float(at.ground_damage[0]))


def test_ship_going_astern_onto_a_shore_grounds_astern():
    # The brig with its stern to the shore (bow to -z) at full astern, 0.3 of 7 m/s.
    astern = -0.3 * 7.0
    before, at = sail_until_aground(moving(BRIG, 60.0, 180.0, astern), -1.0, 0)
    stern = float(at.ships.z[0]) + float(TYPES.half_length[BRIG])
    assert float(at.ships.z[0]) == float(before.ships.z[0])
    assert shore_z(float(TYPES.draft[BRIG])) - 2.1 / 30.0 < stern <= shore_z(float(TYPES.draft[BRIG]))
    assert float(at.ships.speed[0]) == 0.0
    assert float(at.ships.health[0]) == pytest.approx(1.0 - blow(2.1, BRIG), abs=1e-5)


def test_a_nudge_does_no_harm():
    # 1 m/s is under the harmless 1.5: aground, stopped, whole.
    _, at = sail_until_aground(moving(BRIG, 85.0, 0.0, 1.0), 1.0 / 7.0, 0)
    assert float(at.ships.speed[0]) == 0.0
    assert float(at.ships.health[0]) == 1.0
    assert int(at.groundings[0]) == 1
    assert float(at.ground_damage[0]) == 0.0


def test_a_pier_stops_a_ship():
    # The sloop at 8 m/s up the pier's line: its bow stops short of z = 98, where the pier's samples begin.
    before, at = sail_until_aground(moving(SLOOP, 0.0, 0.0, 8.0), 1.0, 1)
    bow = float(at.ships.z[0]) + float(TYPES.half_length[SLOOP])
    assert 98.0 - 8.0 / 30.0 < bow <= 98.0
    assert float(at.ships.z[0]) == float(before.ships.z[0])
    assert float(at.ships.health[0]) == pytest.approx(1.0 - blow(8.0, SLOOP), abs=1e-6)


def test_no_ground_on_the_open_sea():
    state = moving(BRIG, 0.0, 0.0, 7.0)
    for k in range(200):
        state = step(jax.random.key(k), state, jnp.ones(1), jnp.zeros(1), terrain.NO_PATCH)
    assert float(state.ships.z[0]) > 7.0 * 200 / 30.0 - 1e-3
    assert int(state.groundings[0]) == 0


# An island for the starts: ground above the seabed within ISLAND_M of the patch's centre, rising
# to LAND over ISLAND_SLOPE_M; the patch at (1000, -500), 2000 m a side at 8 m.
ISLAND_M = 300.0
ISLAND_SLOPE_M = 60.0
ISLAND_CENTRE = (1000.0, -500.0)


def island():
    samples, spacing = 251, 8.0
    side = np.arange(samples) * spacing - spacing * (samples - 1) / 2.0
    x, z = np.meshgrid(side, side)
    rise = np.clip((ISLAND_M - np.hypot(x, z)) / ISLAND_SLOPE_M, 0.0, 1.0)
    heights = SEABED + (LAND - SEABED) * rise
    return terrain.make_terrain(
        heights[None], np.zeros((1, samples, samples), dtype=bool), [ISLAND_CENTRE], spacing, SEABED
    )


def test_starts_on_water():
    env = PirateEnv(TERRAIN_DUEL, terrain=island())
    n = 512
    keys = jax.random.split(jax.random.key(0), n)
    # Drawn as on the open sea round the island, many first draws would be aground.
    first = jax.vmap(env.draw_start, in_axes=(0, None, None))(keys, jnp.asarray(ISLAND_CENTRE), TERRAIN_DUEL.centre_m)
    fits = jax.vmap(env.on_water, in_axes=(0, 0, 0, 0, None))(*first, 0)
    assert float(jnp.mean(fits)) < 0.8

    _, state = jax.vmap(env.reset)(keys)
    assert bool(jnp.all(state.patch == 0))
    kept = ~np.asarray(state.no_water_start)
    assert kept.mean() > 0.95
    ships, helm = state.sim.ships, state.circle

    def deep(x, z, ship_type):
        """Deeper than the draft and 2 m, from the island's shape: far enough out on its slope (1 m spared for the grid)."""
        depth = float(TYPES.draft[ship_type]) + 2.0
        reach = ISLAND_M - ISLAND_SLOPE_M * (-SEABED - depth) / (LAND - SEABED) - 1.0
        return np.hypot(np.asarray(x) - ISLAND_CENTRE[0], np.asarray(z) - ISLAND_CENTRE[1]) > reach

    around = np.arange(16) * 2.0 * np.pi / 16
    cx = np.asarray(helm.centre_x[:, 1])[:, None] + np.asarray(helm.radius[:, 1])[:, None] * np.cos(around)
    cz = np.asarray(helm.centre_z[:, 1])[:, None] + np.asarray(helm.radius[:, 1])[:, None] * np.sin(around)
    assert np.all(deep(cx, cz, SLOOP)[kept])
    assert np.all(deep(ships.x[:, 1], ships.z[:, 1], SLOOP)[kept])
    yaw = np.asarray(ships.yaw[:, 0])
    hl, hb = float(TYPES.half_length[BRIG]), float(TYPES.half_beam[BRIG])
    for along, across in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
        x = np.asarray(ships.x[:, 0]) + along * hl * np.sin(yaw) + across * hb * np.cos(yaw)
        z = np.asarray(ships.z[:, 0]) + along * hl * np.cos(yaw) - across * hb * np.sin(yaw)
        assert np.all(deep(x, z, BRIG)[kept])
    # The circles round the patch's centre, within the scenario's centre_m.
    assert np.all(np.abs(np.asarray(helm.centre_x[:, 1]) - ISLAND_CENTRE[0]) <= TERRAIN_DUEL.centre_m + 1e-3)
    assert np.all(np.abs(np.asarray(helm.centre_z[:, 1]) - ISLAND_CENTRE[1]) <= TERRAIN_DUEL.centre_m + 1e-3)


def test_terrain_duel_steps_compiled():
    # A batch of the terrain duel under jit and vmap, the brig at full throttle and hard over:
    # the observation keeps its length, the patch its value, and the episodes reset in place.
    env = PirateEnv(TERRAIN_DUEL, max_steps=30, terrain=island())
    n = 64
    obs, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), n))
    step = jax.jit(jax.vmap(env.step))
    full = {"ship_0": jnp.ones((n, 2))}
    for k in range(40):
        obs, state, _, _, infos = step(jax.random.split(jax.random.key(k), n), state, full)
    assert obs["ship_0"].shape == (n, len(OBSERVATION))
    assert bool(jnp.all(jnp.isfinite(obs["ship_0"])))
    assert bool(jnp.all(state.patch == 0))
    assert infos["no_water_start"].shape == (n,)
    assert float(state.sim.time.max()) < 30 * 0.1


@pytest.mark.parametrize("scenario", [DUEL, VARIED_DUEL])
def test_open_sea_scenarios_have_no_patch(scenario):
    _, state = jax.vmap(PirateEnv(scenario).reset)(jax.random.split(jax.random.key(0), 16))
    assert bool(jnp.all(state.patch == terrain.NO_PATCH))
    assert not bool(jnp.any(state.no_water_start))


def wall():
    """Land (LAND) from x = 40 on, the seabed short of it, on a patch centred on the origin."""
    x, _ = grid()
    heights = np.where(x >= 40.0, LAND, SEABED)
    return terrain.make_terrain(
        heights[None], np.zeros((1, SAMPLES, SAMPLES), dtype=bool), np.zeros((1, 2)), SPACING, SEABED
    )


# The brig at the origin, the wall 40 m to the east. Square on, the wall's first sample is at 40 m.
# At 45 degrees the samples fall between the grid's columns: the bilinear ground reaches -3.4 at
# x = 36 + 4 * 16.6 / 25 = 38.66, first passed by the sample at 56 m (x = 39.6).
SQUARE = 40.0 / 120.0
SLANT = 56.0 / 120.0


@pytest.mark.parametrize(
    ("yaw_deg", "expected"),
    [
        # Bow north: the wall to starboard (ray 2), and either side of it at 45 degrees.
        (0.0, (1.0, SLANT, SQUARE, SLANT, 1.0, 1.0, 1.0, 1.0)),
        # Bow east: the wall dead ahead.
        (90.0, (SQUARE, SLANT, 1.0, 1.0, 1.0, 1.0, 1.0, SLANT)),
    ],
)
def test_land_rays_beside_a_wall(yaw_deg, expected):
    state = make_state([BRIG, SLOOP], [0, 1], [0.0, -60.0], [0.0, 0.0], [yaw_deg, 0.0])
    obs = observe_ship(state, 0, wall(), 0)
    np.testing.assert_allclose(np.asarray(obs[RAYS]), expected, atol=1e-6)
    # The patch NO_PATCH: all clear.
    obs = observe_ship(state, 0, wall(), terrain.NO_PATCH)
    np.testing.assert_allclose(np.asarray(obs[RAYS]), 1.0)


def test_missing_folder_names_the_export(tmp_path):
    with pytest.raises(terrain.TerrainNotFound, match="TerrainExport.ExportFromCommandLine"):
        terrain.load(tmp_path / "absent")


def write_patch(folder, seed, kind, heights, piers, centre, checks=()):
    """A patch in the export's format."""
    samples = heights.shape[0]
    header = {
        "seed": seed,
        "kind": kind,
        "centreX": centre[0],
        "centreZ": centre[1],
        "size": SPACING * (samples - 1),
        "spacing": SPACING,
        "samples": samples,
        "seabed": SEABED,
        "forts": [{"x": 1.0, "z": 2.0, "facingDeg": 90.0}] if kind == "origin" else [],
        "checks": [{"x": x, "z": z, "height": h, "pier": int(p)} for x, z, h, p in checks],
    }
    (folder / f"{seed}_{kind}.json").write_text(json.dumps(header))
    heights.astype("<f4").tofile(folder / f"{seed}_{kind}.heights")
    piers.astype(np.uint8).tofile(folder / f"{seed}_{kind}.piers")


def test_reads_the_exports_format(tmp_path):
    rng = np.random.default_rng(0)
    heights = rng.uniform(-20.0, 5.0, (2, SAMPLES, SAMPLES)).astype(np.float32)
    piers = rng.uniform(size=(2, SAMPLES, SAMPLES)) < 0.1
    write_patch(tmp_path, 1, "away", heights[0], piers[0], (500.0, -300.0))
    write_patch(tmp_path, 1, "origin", heights[1], piers[1], (0.0, 0.0), [(4.0, 8.0, 1.5, True)])
    loaded = terrain.load(tmp_path)
    np.testing.assert_array_equal(loaded.heights, heights)
    np.testing.assert_array_equal(loaded.piers, piers)
    np.testing.assert_allclose(loaded.origin, [[300.0, -500.0], [-200.0, -200.0]])
    np.testing.assert_allclose(loaded.forts[1], [[1.0, 2.0, 90.0]])
    np.testing.assert_array_equal(loaded.fort_mask, [[False], [True]])
    # Sample (ix, iz) at (centreX - 200 + 4 ix, centreZ - 200 + 4 iz).
    assert float(terrain.height_at(loaded, 0, 300.0 + 4 * 7, -500.0 + 4 * 3)) == pytest.approx(heights[0, 3, 7])
    patch = terrain.read_patch(tmp_path / "1_origin.json")
    np.testing.assert_allclose(patch.check_points, [[4.0, 8.0]])
    assert patch.check_piers.tolist() == [True]

    heights[0, :10].astype("<f4").tofile(tmp_path / "1_away.heights")
    with pytest.raises(terrain.PatchMismatch):
        terrain.load(tmp_path)


try:
    EXPORTED = terrain.patch_files()
except terrain.TerrainNotFound as missing:
    EXPORTED = [pytest.param(None, marks=pytest.mark.skip(reason=str(missing)))]


@pytest.mark.parametrize("path", EXPORTED, ids=lambda p: p.stem if p is not None else "none")
def test_grid_matches_the_games_check_points(path):
    # At the export's check points, off the grid: the same aground verdict from the grid as from
    # HeightAt for the brig's and the sloop's drafts, and the same pier verdict, at 99% or more.
    patch = terrain.read_patch(path)
    one = terrain.make_terrain(patch.heights[None], patch.piers[None], patch.centre[None], patch.spacing, patch.seabed)
    x, z = patch.check_points[:, 0], patch.check_points[:, 1]
    assert len(x) > 0
    assert bool(jnp.all(terrain.grid_place(one, 0, x, z)[3]))
    heights = np.asarray(terrain.height_at(one, 0, x, z))
    for ship_type in (BRIG, SLOOP):
        draft = float(TYPES.draft[ship_type])
        same = np.mean((heights > -draft) == (patch.check_heights > -draft))
        assert same >= 0.99, f"{path.stem}: draft {draft}: {same:.3f} of the points agree"
    same = np.mean(np.asarray(terrain.pier_at(one, 0, x, z)) == patch.check_piers)
    assert same >= 0.99, f"{path.stem}: piers: {same:.3f} of the points agree"
