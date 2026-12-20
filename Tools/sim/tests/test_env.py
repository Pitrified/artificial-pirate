"""PirateEnv's starts, observation and reward, and the hull overlap test."""

import jax
import jax.numpy as jnp
import numpy as np
import pytest

from sim import forts, terrain
from sim.env import (
    DISTANCE_M,
    DUEL,
    FORT_START_M,
    MIXED_DUEL,
    OBSERVATION,
    SINK_BONUS,
    STATION_DUEL,
    TERRAIN_MIXED_DUEL,
    VARIED_DUEL,
    PirateEnv,
    SharesOverOne,
    hulls_overlap,
    observe_ship,
)
from sim.helms import circle
from sim.state import N_FORTS, make_state
from sim.types import BRIG, PORT, SLOOP, STARBOARD, TYPES

ENV = PirateEnv()
VARIED = PirateEnv(VARIED_DUEL)


def duel(brig, sloop):
    """A brig (side 0) and a sloop (side 1), each at (x, z, yaw degrees)."""
    return make_state([BRIG, SLOOP], [0, 1], [brig[0], sloop[0]], [brig[1], sloop[1]], [brig[2], sloop[2]])


def test_starts_on_the_circle_and_at_distance():
    obs, state = jax.vmap(ENV.reset)(jax.random.split(jax.random.key(0), 512))
    ships, helm = state.sim.ships, state.circle
    on_circle = jnp.hypot(ships.x[:, 1] - helm.centre_x[:, 1], ships.z[:, 1] - helm.centre_z[:, 1])
    assert jnp.allclose(on_circle, helm.radius[:, 1], atol=1e-3)
    assert float(helm.radius[:, 1].min()) >= DUEL.radius_m[0]
    assert float(helm.radius[:, 1].max()) <= DUEL.radius_m[1]
    apart = jnp.hypot(ships.x[:, 0] - ships.x[:, 1], ships.z[:, 0] - ships.z[:, 1])
    assert float(apart.min()) >= DISTANCE_M[0] - 1e-3
    assert float(apart.max()) <= DISTANCE_M[1] + 1e-3
    # Heading along the circle, CircleHelm's aim 20 degrees ahead on the chord is 10 degrees to
    # starboard: 1/3 of the hard-over 30.
    _, steering = jax.vmap(circle)(ships, helm)
    assert jnp.allclose(steering[:, 1], 1.0 / 3.0, atol=1e-3)
    assert obs["ship_0"].shape == (512, len(OBSERVATION))
    # DUEL's sloop: always round to starboard at the game's throttle 0.5, never straight.
    assert bool(jnp.all(helm.to_starboard[:, 1]))
    assert not bool(jnp.any(helm.straight[:, 1]))
    assert bool(jnp.all(helm.throttle[:, 1] == 0.5))


def test_varied_starts():
    _, state = jax.vmap(VARIED.reset)(jax.random.split(jax.random.key(0), 4096))
    ships, helm = state.sim.ships, state.circle
    straight = np.asarray(helm.straight[:, 1])
    starboard = np.asarray(helm.to_starboard[:, 1])
    # 0.3 straight; of the rest, half each way round: 4096 draws, about 1% standard error.
    assert np.mean(straight) == pytest.approx(0.3, abs=0.03)
    assert np.mean(starboard[~straight]) == pytest.approx(0.5, abs=0.03)
    radius = np.asarray(helm.radius[:, 1])
    throttle = np.asarray(helm.throttle[:, 1])
    assert VARIED_DUEL.radius_m[0] <= radius.min() and radius.max() <= VARIED_DUEL.radius_m[1]
    assert VARIED_DUEL.throttle[0] <= throttle.min() and throttle.max() <= VARIED_DUEL.throttle[1]
    # Spread over the ranges, not stuck at one value.
    assert radius.max() - radius.min() > 0.9 * (VARIED_DUEL.radius_m[1] - VARIED_DUEL.radius_m[0])
    assert throttle.max() - throttle.min() > 0.9 * (VARIED_DUEL.throttle[1] - VARIED_DUEL.throttle[0])
    # Heading along its circle, the helm is a third over toward the circle's side, to starboard
    # (+) or to port (-); straight on, amidships; the throttle the one drawn.
    helm_throttle, steering = jax.vmap(circle)(ships, helm)
    expected = np.where(straight, 0.0, np.where(starboard, 1.0, -1.0) / 3.0)
    np.testing.assert_allclose(np.asarray(steering[:, 1]), expected, atol=1e-3)
    np.testing.assert_allclose(np.asarray(helm_throttle[:, 1]), throttle)
    apart = jnp.hypot(ships.x[:, 0] - ships.x[:, 1], ships.z[:, 0] - ships.z[:, 1])
    assert float(apart.min()) >= DISTANCE_M[0] - 1e-3
    assert float(apart.max()) <= DISTANCE_M[1] + 1e-3


def test_varied_sloops_sail_their_helm():
    # 5 s with the brig still: a straight sloop holds its heading and is gone at its throttle's
    # speed, a circling one turns its own way and stays on its circle.
    n = 256
    _, state = jax.vmap(VARIED.reset)(jax.random.split(jax.random.key(1), n))
    start = state.sim.ships
    step = jax.jit(jax.vmap(VARIED.step_env))
    hold = {"ship_0": jnp.zeros((n, 2))}
    for k in range(50):
        _, state, _, _, _ = step(jax.random.split(jax.random.key(100 + k), n), state, hold)
    ships, helm = state.sim.ships, state.circle
    straight = np.asarray(helm.straight[:, 1])
    starboard = np.asarray(helm.to_starboard[:, 1])
    turned = np.degrees(np.asarray(ships.yaw[:, 1] - start.yaw[:, 1]))
    turned = (turned + 180.0) % 360.0 - 180.0
    afloat = ~np.asarray(ships.sinking[:, 1])
    np.testing.assert_allclose(turned[straight & afloat], 0.0, atol=1e-3)
    assert np.all(turned[~straight & starboard & afloat] > 5.0)
    assert np.all(turned[~straight & ~starboard & afloat] < -5.0)
    on_circle = np.hypot(ships.x[:, 1] - helm.centre_x[:, 1], ships.z[:, 1] - helm.centre_z[:, 1])
    off = np.abs(np.asarray(on_circle - helm.radius[:, 1]))
    assert np.all(off[~straight & afloat] < 5.0)
    # From rest, at least half of 5 s at its throttle's speed (the sloop's top speed 8 m/s).
    sailed = np.hypot(ships.x[:, 1] - start.x[:, 1], ships.z[:, 1] - start.z[:, 1])
    least = 0.5 * 5.0 * float(TYPES.max_speed[SLOOP]) * np.asarray(helm.throttle[:, 1])
    assert np.all(sailed[straight & afloat] > least[straight & afloat])


def test_observation_order_and_scales():
    # The brig at the origin, bow to +z; the sloop at (30, 40): 50 m away, bearing 36.87 degrees
    # to starboard (sin 0.6, cos 0.8), its bow to +x, 90 degrees clockwise of ours.
    state = duel((0.0, 0.0, 0.0), (30.0, 40.0, 90.0))
    ships = state.ships._replace(
        speed=jnp.asarray([3.5, 2.0]),
        steering=jnp.asarray([-0.25, 0.0]),
        health=jnp.asarray([0.75, 0.4]),
    )
    batteries = state.batteries._replace(
        timer=state.batteries.timer.at[0, STARBOARD].set(2.5).at[0, PORT].set(-1.0),
        firing=state.batteries.firing.at[0, PORT].set(True),
    )
    obs = observe_ship(state._replace(ships=ships, batteries=batteries), 0)
    expected = {
        "speed": 3.5 / 7.0,
        "steering": -0.25,
        "health": 0.75,
        "starboard_reload": 2.5 / 5.0,
        "starboard_firing": 0.0,
        "port_reload": 0.0,
        "port_firing": 1.0,
        "enemy_range": 50.0 / 90.0,
        "enemy_bearing_sin": 0.6,
        "enemy_bearing_cos": 0.8,
        "enemy_heading_sin": 1.0,
        "enemy_heading_cos": 0.0,
        "enemy_speed": 2.0 / 8.0,
        "enemy_health": 0.4,
    }
    # The 14 numbers of v1 and v2 come first and unchanged; the land rays after them, all clear on the open sea,
    # then the fort: none, so its range is 1 and the rest 0.
    assert list(expected) == list(OBSERVATION[:14])
    np.testing.assert_allclose(np.asarray(obs[:14]), list(expected.values()), atol=1e-5)
    expected |= {f"land_{k}": 1.0 for k in range(8)}
    expected |= {"fort_range": 1.0, "fort_bearing_sin": 0.0, "fort_bearing_cos": 0.0, "fort_seen": 0.0}
    assert list(expected) == list(OBSERVATION)
    np.testing.assert_allclose(np.asarray(obs), list(expected.values()), atol=1e-5)


def test_observation_is_in_the_learners_frame():
    # The same fight turned 90 degrees clockwise about the brig and moved: the brig at (10, -5),
    # bow to +x; the sloop's offset (30, 40) turned to (40, -30), its bow to -z.
    first = observe_ship(duel((0.0, 0.0, 0.0), (30.0, 40.0, 90.0)), 0)
    turned = observe_ship(duel((10.0, -5.0, 90.0), (50.0, -35.0, 180.0)), 0)
    np.testing.assert_allclose(np.asarray(turned), np.asarray(first), atol=1e-5)


def test_reward_for_hits_dealt_and_taken():
    before = duel((0.0, 0.0, 0.0), (60.0, 0.0, 0.0)).ships
    # The sloop takes one brig ball (0.06), the brig one sloop ball (0.06 / 1.6).
    after = before._replace(health=jnp.asarray([1.0 - 0.0375, 1.0 - 0.06]))
    assert float(ENV.rewards(before, after)["ship_0"]) == pytest.approx(0.06 - 0.0375, abs=1e-6)


def test_reward_for_sinking_and_being_sunk():
    before = duel((0.0, 0.0, 0.0), (60.0, 0.0, 0.0)).ships._replace(health=jnp.asarray([0.5, 0.05]))
    sloop_sinks = before._replace(health=jnp.asarray([0.5, 0.0]), sinking=jnp.asarray([False, True]))
    assert float(ENV.rewards(before, sloop_sinks)["ship_0"]) == pytest.approx(0.05 + SINK_BONUS, abs=1e-6)
    brig_sinks = before._replace(health=jnp.asarray([0.0, 0.05]), sinking=jnp.asarray([True, False]))
    assert float(ENV.rewards(before, brig_sinks)["ship_0"]) == pytest.approx(-0.5 - SINK_BONUS, abs=1e-6)
    # A ship already sinking is not counted again.
    assert float(ENV.rewards(sloop_sinks, sloop_sinks)["ship_0"]) == 0.0


@pytest.mark.parametrize(
    ("sloop", "overlap"),
    [
        # Side by side, beam to beam: half beams 4.9 + 3.1 = 8 m.
        ((7.9, 0.0, 0.0), True),
        ((8.1, 0.0, 0.0), False),
        # Bow to stern on one line: half lengths 16.85 + 10.15 = 27 m.
        ((0.0, 26.9, 0.0), True),
        ((0.0, 27.1, 0.0), False),
        # The sloop across the brig's bow: its half beam 3.1 ahead of the brig's half length 16.85.
        ((0.0, 19.9, 90.0), True),
        ((0.0, 20.0, 90.0), False),
        # Abeam, the sloop turned 45 degrees: its reach along x is (10.15 + 3.1) / sqrt 2 = 9.37,
        # so the boxes part at 4.9 + 9.37 = 14.27 m.
        ((14.2, 0.0, 45.0), True),
        ((14.4, 0.0, 45.0), False),
    ],
)
def test_hulls_overlap(sloop, overlap):
    ships = duel((0.0, 0.0, 0.0), sloop).ships
    both = hulls_overlap(ships)
    assert bool(both[0, 1]) == overlap
    assert bool(both[1, 0]) == overlap
    assert not bool(both[0, 0])


# The scenario's helms: circles, straight on, keeping station


def test_mixed_sloops_are_circles_straight_and_station_keepers_in_the_shares_asked():
    # Circles 0.4, straight 0.2, station-keeper 0.4, never two at once: 8192 draws, about 0.5% standard error.
    env = PirateEnv(MIXED_DUEL)
    _, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), 8192))
    straight = np.asarray(state.circle.straight[:, 1])
    station = np.asarray(state.circle.station[:, 1])
    assert not np.any(straight & station)
    assert np.mean(station) == pytest.approx(0.4, abs=0.025)
    assert np.mean(straight) == pytest.approx(0.2, abs=0.025)
    assert np.mean(~straight & ~station) == pytest.approx(0.4, abs=0.025)
    # The circles still turn either way round, whichever way the others sail.
    starboard = np.asarray(state.circle.to_starboard[:, 1])
    assert np.mean(starboard[~straight & ~station]) == pytest.approx(0.5, abs=0.04)


def test_station_duel_every_sloop_keeps_station_and_older_scenarios_none():
    _, state = jax.vmap(PirateEnv(STATION_DUEL).reset)(jax.random.split(jax.random.key(0), 256))
    assert bool(jnp.all(state.circle.station[:, 1]))
    assert not bool(jnp.any(state.circle.straight[:, 1]))
    for scenario in (DUEL, VARIED_DUEL):
        _, state = jax.vmap(PirateEnv(scenario).reset)(jax.random.split(jax.random.key(0), 256))
        assert not bool(jnp.any(state.circle.station))


def test_the_station_share_leaves_the_other_draws_of_a_start_alone():
    # The station draw has a key of its own: the places, circles, throttles and headings of VARIED_DUEL
    # come out the same whatever the share, so DUEL and VARIED_DUEL are the starts v1 and v2 were judged on.
    keys = jax.random.split(jax.random.key(5), 64)
    plain = jax.vmap(PirateEnv(VARIED_DUEL).reset)(keys)[1]
    mixed = jax.vmap(PirateEnv(VARIED_DUEL._replace(station_share=0.4)).reset)(keys)[1]
    assert np.any(np.asarray(mixed.circle.station[:, 1]))
    for field in ("centre_x", "centre_z", "radius", "to_starboard", "throttle"):
        np.testing.assert_array_equal(getattr(plain.circle, field), getattr(mixed.circle, field))
    np.testing.assert_array_equal(np.asarray(plain.sim.ships.x), np.asarray(mixed.sim.ships.x))
    np.testing.assert_array_equal(np.asarray(plain.sim.ships.yaw), np.asarray(mixed.sim.ships.yaw))


def test_shares_over_one_are_refused():
    with pytest.raises(SharesOverOne):
        PirateEnv(VARIED_DUEL._replace(station_share=0.8, straight_share=0.3))


# The terrain scenario: patches uniform over the export, the open sea a share of them


def three_patches():
    """Three patches round the origin, 400 m a side: open water with 1, 2 and 4 forts."""
    samples, spacing = 101, 4.0
    heights = np.full((3, samples, samples), -20.0)
    forts = [
        np.asarray([(10.0, 10.0, 0.0)], dtype=np.float32),
        np.asarray([(10.0, 10.0, 0.0), (-50.0, 20.0, 90.0)], dtype=np.float32),
        np.asarray([(float(k), 0.0, 0.0) for k in range(N_FORTS)], dtype=np.float32),
    ]
    centres = [(0.0, 0.0), (3000.0, 0.0), (0.0, -3000.0)]
    return terrain.make_terrain(heights, np.zeros((3, samples, samples), dtype=bool), centres, spacing, -20.0, forts)


def test_open_sea_share_of_the_terrain_scenario_plays_on_no_patch_without_forts():
    env = PirateEnv(TERRAIN_MIXED_DUEL, terrain=three_patches())
    n = 4096
    _, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), n))
    patch = np.asarray(state.patch)
    open_sea = patch == terrain.NO_PATCH
    # 0.2 of the episodes, 0.5% standard error aside; the others uniform over the three patches.
    assert np.mean(open_sea) == pytest.approx(0.2, abs=0.025)
    counts = np.bincount(patch[~open_sea], minlength=3) / (~open_sea).sum()
    np.testing.assert_allclose(counts, 1.0 / 3.0, atol=0.03)
    # No forts on the open sea; the patch's own forts elsewhere (1, 2 and 4 of them).
    present = np.asarray(state.sim.forts.present)
    assert not present[open_sea].any()
    np.testing.assert_array_equal(present[~open_sea].sum(axis=1), np.asarray([1, 2, 4])[patch[~open_sea]])
    # The starts of an open-sea episode are round the origin, not the last patch's centre; all on water.
    helm = state.circle
    assert np.all(np.abs(np.asarray(helm.centre_x[:, 1])[open_sea]) <= TERRAIN_MIXED_DUEL.centre_m + 1e-3)
    assert np.all(np.abs(np.asarray(helm.centre_z[:, 1])[open_sea]) <= TERRAIN_MIXED_DUEL.centre_m + 1e-3)
    assert not bool(jnp.any(state.no_water_start))


def test_terrain_scenario_without_the_open_sea_share_never_leaves_its_patches():
    env = PirateEnv(TERRAIN_MIXED_DUEL._replace(open_sea_share=0.0), terrain=three_patches())
    _, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), 1024))
    assert bool(jnp.all(state.patch >= 0))


def test_terrain_mixed_duel_steps_compiled_on_and_off_the_ground():
    env = PirateEnv(TERRAIN_MIXED_DUEL, max_steps=30, terrain=three_patches())
    n = 64
    obs, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), n))
    step = jax.jit(jax.vmap(env.step))
    patch = np.asarray(state.patch)
    assert (patch < 0).any() and (patch >= 0).any()
    for k in range(40):
        obs, state, _, _, _ = step(jax.random.split(jax.random.key(k), n), state, {"ship_0": jnp.ones((n, 2)) * 0.5})
    assert obs["ship_0"].shape == (n, len(OBSERVATION))
    assert bool(jnp.all(jnp.isfinite(obs["ship_0"])))


def test_fort_share_starts_in_front_of_a_fort_of_the_patch():
    env = PirateEnv(TERRAIN_MIXED_DUEL._replace(open_sea_share=0.0), terrain=three_patches())
    n = 4096
    _, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), n))
    helm = state.circle
    cx, cz = np.asarray(helm.centre_x[:, 1]), np.asarray(helm.centre_z[:, 1])
    fx, fz = np.asarray(state.sim.forts.x), np.asarray(state.sim.forts.z)
    yaw, present = np.asarray(state.sim.forts.yaw), np.asarray(state.sim.forts.present)
    dx, dz = cx[:, None] - fx, cz[:, None] - fz
    distance = np.hypot(dx, dz)
    off = np.abs((np.arctan2(dx, dz) - yaw + np.pi) % (2.0 * np.pi) - np.pi)
    lo, hi = FORT_START_M
    in_front = present & (distance >= lo - 1e-2) & (distance <= hi + 1e-2) & (off <= float(forts.ARC) + 1e-4)
    # A fort start has no further spread: every ship's circle shares the drawn point, which no other start does.
    fort_start = (np.asarray(helm.centre_x[:, 0]) == cx) & (np.asarray(helm.centre_z[:, 0]) == cz)
    # A quarter of the episodes, every patch here having forts; each in front of one of its patch's forts.
    assert np.mean(fort_start) == pytest.approx(0.25, abs=0.03)
    assert in_front.any(axis=1)[fort_start].all()
    assert not bool(jnp.any(state.no_water_start))


def test_fort_share_leaves_patches_without_forts_and_the_open_sea_alone():
    env = PirateEnv(TERRAIN_MIXED_DUEL._replace(fort_share=1.0), terrain=three_patches())
    no_forts = terrain.make_terrain(
        np.full((1, 101, 101), -20.0), np.zeros((1, 101, 101), dtype=bool), [(0.0, 0.0)], 4.0, -20.0
    )
    bare = PirateEnv(TERRAIN_MIXED_DUEL._replace(fort_share=1.0, open_sea_share=0.0), terrain=no_forts)
    keys = jax.random.split(jax.random.key(1), 1024)
    _, state = jax.vmap(env.reset)(keys)
    open_sea = np.asarray(state.patch) == terrain.NO_PATCH
    # The open sea's starts stay spread round the origin, as without the share.
    assert np.abs(np.asarray(state.circle.centre_x[:, 1])[open_sea]).max() > 2 * FORT_START_M[1]
    _, state = jax.vmap(bare.reset)(keys)
    assert np.abs(np.asarray(state.circle.centre_x[:, 1])).max() > 2 * FORT_START_M[1]
