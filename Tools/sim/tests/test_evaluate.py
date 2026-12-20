"""The evaluation's per-episode numbers: groundings, health lost to them, the fort's reach, the closest approach."""

import jax
import jax.numpy as jnp
import numpy as np
import pytest

import train
from sim import evaluate, helms, terrain
from sim.env import DISTANCE_M, MIXED_DUEL, VARIED_DUEL, PirateEnv

SEABED = -20.0
LAND = 5.0
LAGOON_M = 150.0
EPISODES = 32


def lagoon(forts=()):
    """A patch round the origin, 400 m a side: deep water within LAGOON_M of it, land beyond, and the given forts."""
    samples, spacing = 101, 4.0
    side = np.arange(samples) * spacing - spacing * (samples - 1) / 2.0
    x, z = np.meshgrid(side, side)
    heights = np.where(np.hypot(x, z) < LAGOON_M, SEABED, LAND)
    listed = [np.asarray(forts, dtype=np.float32).reshape(-1, 3)]
    piers = np.zeros((1, samples, samples), dtype=bool)
    return terrain.make_terrain(heights[None], piers, np.zeros((1, 2)), spacing, SEABED, listed)


def lagoon_env(forts=(), max_steps=300):
    """The varied sloops in the lagoon: their circles round the origin, so every start is in the water."""
    scenario = VARIED_DUEL._replace(terrain=True, centre_m=0.0)
    return PirateEnv(scenario, max_steps=max_steps, terrain=lagoon(forts))


def full_ahead(key, obs, state):
    del key, state
    return jnp.tile(jnp.asarray([1.0, 0.0]), (obs.shape[0], 1))


def test_a_brig_sailing_into_the_shore_is_counted_aground_and_the_health_lost_is_the_blows():
    results = evaluate.evaluate(lagoon_env(), full_ahead, jax.random.key(0), EPISODES)
    grounded = np.asarray(results["own_groundings"]) > 0
    # 30 s at 7 m/s is 210 m: most starts reach the shore 150 m from the origin.
    assert grounded.mean() > 0.5
    damage = np.asarray(results["own_ground_damage"])
    taken = np.asarray(results["taken"])
    assert np.all(damage[grounded] > 0.0)
    assert np.all(damage[~grounded] == 0.0)
    # The blows are part of the health the brig lost (the rest is the sloop's guns), never more.
    assert np.all(damage <= taken + 1e-6)
    summary = evaluate.summary(results)
    assert summary["own_groundings"] == pytest.approx(float(np.mean(results["own_groundings"])))
    assert summary["own_grounded"] == pytest.approx(grounded.mean())
    assert summary["own_ground_damage"] == pytest.approx(float(damage.mean()), abs=1e-6)


def test_no_groundings_on_the_open_sea():
    results = evaluate.evaluate(PirateEnv(VARIED_DUEL, max_steps=300), full_ahead, jax.random.key(0), EPISODES)
    for name in ("own_groundings", "enemy_groundings", "own_ground_damage", "enemy_ground_damage", "fort_share"):
        assert not np.any(np.asarray(results[name])), name
    assert np.all(np.asarray(results["patch"]) == terrain.NO_PATCH)


def test_the_share_of_decisions_the_sloop_is_in_a_forts_reach():
    # A fort at the origin facing +z, range 120 m and 90 degrees either side: the sloop's circle round the origin
    # (radius 30 to 120 m) lies in its arc about half the time; with no fort, never.
    with_fort = evaluate.evaluate(lagoon_env([(0.0, 0.0, 0.0)]), evaluate.hold_still, jax.random.key(0), EPISODES)
    share = np.asarray(with_fort["fort_share"])
    assert np.all((share >= 0.0) & (share <= 1.0))
    assert 0.1 < share.mean() < 0.9
    assert share.max() > 0.5
    assert evaluate.summary(with_fort)["fort_share"] == pytest.approx(
        float(np.sum(share * np.asarray(with_fort["decisions"])) / np.sum(with_fort["decisions"]))
    )
    without = evaluate.evaluate(lagoon_env(), evaluate.hold_still, jax.random.key(0), EPISODES)
    assert not np.any(np.asarray(without["fort_share"]))


def test_closest_approach_is_the_least_distance_between_the_ships_over_the_episode():
    # One decision: the start is 100 to 200 m apart, and in 0.1 s a ship moves under a metre.
    one = evaluate.evaluate(PirateEnv(VARIED_DUEL, max_steps=1), evaluate.hold_still, jax.random.key(0), EPISODES)
    closest = np.asarray(one["closest"])
    assert np.all(closest > DISTANCE_M[0] - 1.0) and np.all(closest < DISTANCE_M[1] + 1.0)
    # A longer episode only comes closer (the same starts and stream).
    longer = evaluate.evaluate(PirateEnv(VARIED_DUEL, max_steps=300), evaluate.hold_still, jax.random.key(0), EPISODES)
    assert np.all(np.asarray(longer["closest"]) <= closest + 1e-4)
    assert evaluate.summary(longer)["closest"] == pytest.approx(float(np.mean(longer["closest"])), rel=1e-5)


def test_the_baseline_station_keeper_is_the_helm_the_scenario_gives_a_sloop():
    env = PirateEnv(MIXED_DUEL, max_steps=10)
    _, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), 16))
    # The learner on the sloop's station: the throttle and steering helms.station gives ship 0, for the enemy 1.
    throttle, steering = jax.vmap(lambda ships: helms.station(ships, 1))(state.sim.ships)
    actions = evaluate.station_keeper(None, None, state)
    np.testing.assert_array_equal(np.asarray(actions[:, 0]), np.asarray(throttle[:, 0]))
    np.testing.assert_array_equal(np.asarray(actions[:, 1]), np.asarray(steering[:, 0]))


def test_the_kinds_of_enemy_and_ground_split_the_episodes():
    env = PirateEnv(MIXED_DUEL._replace(terrain=True, open_sea_share=0.5, centre_m=0.0), max_steps=5, terrain=lagoon())
    results = evaluate.evaluate(env, evaluate.hold_still, jax.random.key(0), 256)
    kinds = evaluate.enemy_kinds(results)
    assert set(kinds) == {"starboard circle", "port circle", "straight", "station-keeper"}
    assert np.all(sum(np.asarray(m, dtype=int) for m in kinds.values()) == 1)
    assert all(m.any() for m in kinds.values())
    ground = evaluate.ground_kinds(results)
    assert np.all(np.asarray(ground["open sea"]) ^ np.asarray(ground["land"]))
    assert ground["open sea"].any() and ground["land"].any()


def test_the_table_has_a_column_for_each_new_number_and_a_cell_in_each_row():
    results = evaluate.evaluate(lagoon_env(max_steps=20), full_ahead, jax.random.key(0), 8)
    lines = train.table_rows({"full ahead": evaluate.summary(results)})
    header = [cell.strip() for cell in lines[0].strip("|").split("|")]
    for column in ("brig aground", "sloop aground", "brig ground loss", "sloop ground loss", "fort share", "closest m"):
        assert column in header
    assert all(len(line.strip("|").split("|")) == len(header) for line in lines)
