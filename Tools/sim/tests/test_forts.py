"""
Fort.Tick, a fort as a target, a fort's box, the ground ending a ball, the fort in the observation,
worked out from Fort.cs and FortTests.
"""

import math

import jax
import jax.numpy as jnp
import numpy as np
import pytest

from sim import balls, forts, guns, terrain
from sim.env import DUEL, FORT_SEE_M, OBSERVATION, TERRAIN_DUEL, PirateEnv, observe_ship, physics_step
from sim.state import DT, FORT_SIDE, N_BALLS, N_FORTS, make_forts, make_state
from sim.types import BRIG, FORT, GUNNERY, SLOOP, STARBOARD, TYPES

SEABED = -20.0
SPACING = 4.0
SAMPLES = 101  # 400 m a side round the origin
LAND = 5.0
# The first step of a fort looks at once (its look timer starts at 0), so shots can be timed from step 0.
STEP_TOLERANCE = 1.5 * DT


def sea(fort_list=(), land_from_z=None, land=LAND):
    """
    One patch round the origin of open water with the given forts (x, z, facing degrees); with
    `land_from_z`, ground at `land` m from the sample row at that z on, deep water short of it.
    """
    side = np.arange(SAMPLES) * SPACING - SPACING * (SAMPLES - 1) / 2.0
    _, z = np.meshgrid(side, side)
    heights = np.full((SAMPLES, SAMPLES), SEABED) if land_from_z is None else np.where(z >= land_from_z, land, SEABED)
    piers = np.zeros((1, SAMPLES, SAMPLES), dtype=bool)
    listed = [np.asarray(fort_list, dtype=np.float32).reshape(-1, 3)]
    return terrain.make_terrain(heights[None], piers, np.zeros((1, 2)), SPACING, SEABED, listed)


def at_bearing(bearing_deg, distance):
    """A point `distance` m from the origin at `bearing_deg` clockwise from north."""
    b = math.radians(bearing_deg)
    return distance * math.sin(b), distance * math.cos(b)


def foes(*places):
    """Sloops of the other side than the forts', each (x, z, yaw degrees), at rest."""
    return make_state([SLOOP] * len(places), [1] * len(places), *zip(*places)).ships


def one_fort(x=0.0, z=0.0, facing_deg=0.0):
    return make_forts([x], [z], [facing_deg])


tick = jax.jit(forts.tick)


def shots(fort, ships, seconds, key=0):
    """Ticks one fort over `seconds`: the times (s) and guns of each shot it takes, and the fort after."""
    log = []
    for k in range(round(seconds / DT)):
        before = np.asarray(fort.reload[0])
        fort, *_ = tick(jax.random.key(key * 10_000 + k), fort, ships, DT)
        loaded = np.asarray(fort.reload[0])
        if np.any(loaded > before):
            log.append((k * DT, int(np.argmax(loaded - before))))
    return log, fort


def test_the_six_rest_bearings_are_the_lines_from_the_front_centre_through_the_mouths():
    # Out through each embrasure: -75, -45, -15, 15, 45, 75 degrees off the facing, gun 0 on the left.
    np.testing.assert_allclose(np.degrees(forts.REST_BEARINGS), [-75, -45, -15, 15, 45, 75], atol=1e-2)


def test_the_numbers_are_read_from_the_assets():
    assert (FORT.range, FORT.arc_deg, FORT.gun_arc_deg) == (120.0, 90.0, 45.0)
    assert (FORT.gun_gap, FORT.reload_seconds, FORT.strength, FORT.ball_damage) == (1.7, 10.0, 2.4, 0.06)
    assert FORT.guns.shape == (6, 3)
    np.testing.assert_allclose(FORT.box_size, [31.2, 10.2, 28.0], rtol=1e-6)
    np.testing.assert_allclose(FORT.box_centre, [0.0, 5.1, -14.0], atol=1e-6)


@pytest.mark.parametrize(
    ("bearing_deg", "distance", "bears"),
    [
        (0.0, 100.0, True),
        (85.0, 60.0, True),
        (-85.0, 60.0, True),
        (0.0, 119.0, True),
        (0.0, 130.0, False),  # beyond the 120 m range
        (120.0, 60.0, False),  # behind: past the 90 degrees either side
        (-95.0, 60.0, False),
        (180.0, 30.0, False),
    ],
)
def test_a_fort_bears_on_a_ship_within_its_range_and_arc_not_beyond_or_behind(bearing_deg, distance, bears):
    x, z = at_bearing(bearing_deg, distance)
    ships = foes((x, z, 0.0))
    _, in_arc = forts.ranges_and_arcs(one_fort(), ships)
    assert bool(in_arc[0, 0]) == bears
    fort, _, _, _ = tick(jax.random.key(0), one_fort(), ships, DT)
    assert int(fort.target[0]) == (0 if bears else -1)


def test_a_fort_looks_for_the_nearest_ship_of_another_side_never_its_own():
    # The brig on the forts' side is nearest and is no target; of the two sloops the nearer is.
    near, far = at_bearing(20.0, 70.0), at_bearing(-30.0, 100.0)
    state = make_state(
        [BRIG, SLOOP, SLOOP], [FORT_SIDE, 1, 1], [0.0, far[0], near[0]], [40.0, far[1], near[1]], [0.0] * 3
    )
    fort, _, _, _ = tick(jax.random.key(0), one_fort(), state.ships, DT)
    assert int(fort.target[0]) == 2
    # A sinking ship cannot be fought.
    ships = state.ships._replace(sinking=jnp.asarray([False, False, True]))
    fort, _, _, _ = tick(jax.random.key(0), one_fort(), ships, DT)
    assert int(fort.target[0]) == 1


def test_a_fort_looks_every_quarter_second_and_drops_a_target_that_leaves_its_arc():
    ships = foes(at_bearing(0.0, 60.0) + (0.0,))
    fort = one_fort()
    for k in range(3):
        fort, _, _, _ = tick(jax.random.key(k), fort, ships, DT)
    assert int(fort.target[0]) == 0
    # The ship is behind it now: dropped at once, though not looked for again before the look timer is out.
    behind = foes(at_bearing(180.0, 60.0) + (0.0,))
    fort, _, _, _ = tick(jax.random.key(9), fort, behind, DT)
    assert int(fort.target[0]) == -1
    assert 0.0 < float(fort.look_timer[0]) <= GUNNERY.look_seconds


def test_its_guns_fire_one_at_a_time_a_gap_apart_each_reloading():
    # A ship 50 degrees to starboard: guns 3, 4 and 5 bear (rest bearings 15, 45, 75).
    ships = foes(at_bearing(50.0, 80.0) + (140.0,))
    log, _ = shots(one_fort(), ships, FORT.reload_seconds + FORT.gun_gap + 0.5)
    guns_fired = [gun for _, gun in log]
    times = np.asarray([t for t, _ in log])
    assert guns_fired == [3, 4, 5, 3, 4]
    np.testing.assert_allclose(np.diff(times[:3]), FORT.gun_gap, atol=STEP_TOLERANCE)
    assert times[0] == 0.0
    # Gun 3 reloads for 10 s, and fires again as soon as it is loaded.
    assert times[3] - times[0] == pytest.approx(FORT.reload_seconds, abs=STEP_TOLERANCE)
    assert times[4] - times[3] == pytest.approx(FORT.gun_gap, abs=STEP_TOLERANCE)


def test_a_ship_far_to_one_side_is_fired_at_only_by_the_guns_whose_arcs_hold_it():
    # 85 degrees to starboard: only guns 4 and 5 (45 and 75 degrees at rest) bear; the others never fire.
    ships = foes(at_bearing(85.0, 80.0) + (0.0,))
    log, _ = shots(one_fort(), ships, FORT.reload_seconds + 2.0 * FORT.gun_gap)
    assert [gun for _, gun in log] == [4, 5, 4, 5]
    # Dead ahead, the two middle guns.
    ships = foes(at_bearing(0.0, 80.0) + (90.0,))
    log, _ = shots(one_fort(), ships, 2.0 * FORT.gun_gap + 0.5)
    assert [gun for _, gun in log] == [2, 3]


def test_a_shot_is_aimed_at_the_ship_held_within_the_guns_arc_and_leaves_its_mouth():
    ships = foes(at_bearing(50.0, 80.0) + (140.0,))
    _, fire, muzzles, velocities = tick(jax.random.key(0), one_fort(), ships, DT)
    assert bool(fire[0])
    np.testing.assert_allclose(muzzles[0], FORT.guns[3], atol=1e-5)
    v = np.asarray(velocities[0])
    # Muzzle speed, and the heading of the target within the scatter (2.5 degrees at most, less at 80 m).
    assert np.linalg.norm(v) == pytest.approx(GUNNERY.muzzle_speed, rel=0.01)
    heading = math.degrees(math.atan2(v[0], v[2]))
    want = math.degrees(math.atan2(ships.x[0] - FORT.guns[3][0], ships.z[0] - FORT.guns[3][2]))
    assert (
        abs(heading - want) < GUNNERY.spread_deg * 80.0 / FORT.range * 1.5 + 4.0
    )  # the aim point is along the hull too
    # Level to within the scatter's pitch: the mouth is 8.6 m above the aim point, the arc almost flat over 80 m.
    assert abs(v[1]) < GUNNERY.muzzle_speed * math.sin(math.radians(GUNNERY.spread_deg)) + 0.5


def test_every_shot_is_held_within_its_guns_arc_up_to_the_scatter():
    rng = np.random.default_rng(0)
    rest = np.asarray(forts.REST_BEARINGS)
    fired = 0
    for k in range(200):
        x, z = at_bearing(rng.uniform(-89.0, 89.0), rng.uniform(15.0, 118.0))
        fort, fire, _, velocities = tick(jax.random.key(k), one_fort(), foes((x, z, rng.uniform(0.0, 360.0))), DT)
        if not bool(fire[0]):
            continue
        fired += 1
        v = np.asarray(velocities[0])
        gun = int(np.argmax(np.asarray(fort.reload[0])))
        off = abs((math.atan2(v[0], v[2]) - rest[gun] + math.pi) % (2.0 * math.pi) - math.pi)
        # The arc holds the aim; the scatter's yaw (at most the spread) turns it after.
        assert off <= math.radians(FORT.gun_arc_deg + GUNNERY.spread_deg) + 1e-4
    assert fired > 100


def test_forts_that_are_not_there_or_silenced_never_fire():
    ships = foes(at_bearing(50.0, 80.0) + (140.0,))
    empty = make_forts()
    log, _ = shots(empty, ships, 3.0)
    assert log == []
    silenced = one_fort()._replace(health=jnp.zeros(N_FORTS))
    log, fort = shots(silenced, ships, 12.0)
    assert log == []
    assert int(fort.target[0]) == -1


def test_a_fort_that_is_hit_enough_is_silenced_and_stops_firing():
    fort = one_fort()
    # A ball's damage over the strength: 0.06 / 2.4 = 1/40 of the health.
    # The target of a ball is the ships' count plus the slot: 1 here.
    struck = jnp.asarray([1] * 20)
    half = forts.take_hits(fort, struck, jnp.full(20, FORT.ball_damage), 1)
    assert float(half.health[0]) == pytest.approx(0.5, abs=1e-5)
    assert float(half.health[1]) == 1.0
    ended = forts.take_hits(fort, jnp.asarray([1] * 45), jnp.full(45, FORT.ball_damage), 1)
    assert float(ended.health[0]) == 0.0
    # A ball that struck a ship (index 0) or nothing does nothing to a fort.
    same = forts.take_hits(fort, jnp.asarray([0, -1]), jnp.full(2, 0.06), 1)
    np.testing.assert_array_equal(same.health, fort.health)
    ships = foes(at_bearing(50.0, 80.0) + (140.0,))
    log, _ = shots(ended, ships, 12.0)
    assert log == []


# The fort in the physics step


def stepper(ground):
    return jax.jit(
        lambda key, state, throttle, steering: physics_step(key, state, throttle, steering, terrain=ground, patch=0)
    )


def run(state, step, seconds):
    for k in range(round(seconds / DT)):
        state = step(jax.random.key(k), state, jnp.zeros(state.ships.x.shape), jnp.zeros(state.ships.x.shape))
    return state


def mute(state):
    """The ships' batteries never come due: only the forts fire."""
    return state._replace(batteries=state.batteries._replace(timer=jnp.full_like(state.batteries.timer, 1e6)))


def test_a_forts_ball_strikes_a_ship_for_the_forts_damage_over_its_hull_strength():
    # A brig beam on to the fort, 80 m off at 50 degrees; guns 3, 4 and 5 fire at 0, 1.7 and 3.4 s; the balls
    # fly 1.5 s, the next shot is at 10 s. The brig's strength is 1.6: 0.06 / 1.6 of its health a ball.
    ground = sea([(0.0, 0.0, 0.0)])
    x, z = at_bearing(50.0, 80.0)
    state = mute(make_state([BRIG], [1], [x], [z], [140.0], forts=forts.from_patch(ground, 0)))
    state = run(state, stepper(ground), 8.0)
    taken = (1.0 - float(state.ships.health[0])) * float(TYPES.hull_strength[BRIG]) / FORT.ball_damage
    assert taken == pytest.approx(3.0, abs=1e-3), "every ball of the three struck"
    assert float(state.forts.health[0]) == 1.0, "its own box, which its balls start in front of, untouched"
    assert int(state.hits[0]) == 0, "a fort's ball is not a ship's hit"


def test_a_forts_balls_pass_through_its_own_box_and_another_firers_strike_it():
    ground = sea([(0.0, 0.0, 0.0)])
    state = make_state([SLOOP], [1], [0.0], [100.0], [0.0], forts=forts.from_patch(ground, 0))

    def struck_by(firer, start_z):
        # Flat at 60 m/s out to sea from `start_z` (fort space) along the box's axis, 5 m up.
        pool, _, _ = balls.launch(
            state.balls,
            jnp.asarray([True]),
            jnp.asarray([[0.0, 5.0, start_z]]),
            jnp.asarray([[0.0, 0.0, 60.0]]),
            jnp.asarray([firer], dtype=jnp.int32),
            jnp.asarray([-1], dtype=jnp.int32),
            jnp.asarray([FORT.ball_damage]),
        )
        struck = []
        for _ in range(12):
            pool, hit = balls.fly(pool, state.ships, DT, state.forts)
            struck.append(int(hit[0]))
        return struck

    # From 40 m inland, the box (z -28 to 0) is struck from behind at step 6, by the sloop's ball (target 1 is the
    # ships' count plus slot 0); the fort's own (firer 1) passes through it.
    assert struck_by(firer=0, start_z=-40.0).index(1) == 5
    assert set(struck_by(firer=1, start_z=-40.0)) == {-1}
    # A ball that starts inside the box and leaves it does not strike it, whoever fired.
    assert set(struck_by(firer=0, start_z=-20.0)) == {-1}


def test_a_sloops_broadside_takes_a_forts_health_over_its_strength():
    # The fort faces away (south), so only the sloop fires: 60 m north of it, its starboard side to it.
    ground = sea([(0.0, 0.0, 180.0)])
    state = make_state([SLOOP], [1], [0.0], [60.0], [90.0], forts=forts.from_patch(ground, 0))
    step = stepper(ground)
    state = step(jax.random.key(0), state, jnp.zeros(1), jnp.zeros(1))
    assert int(state.batteries.target[0, STARBOARD]) == 1, "the fort is the ship's target: ships + slot 0"
    state = run(state, step, 5.0)
    guns_on_the_side = int(TYPES.gun_mask[SLOOP, STARBOARD].sum())
    taken = (1.0 - float(state.forts.health[0])) * FORT.strength / float(TYPES.ball_damage[SLOOP])
    assert taken == pytest.approx(round(float(taken)), abs=1e-3)
    assert round(float(taken)) == guns_on_the_side, "every ball of the volley struck the box"
    assert int(state.hits[0]) == 0
    assert float(state.ships.health[0]) == 1.0


def test_a_ships_guns_look_at_a_fort_by_its_root_within_their_range_and_arc():
    ground = sea([(0.0, 0.0, 180.0)])

    def target_at(z, yaw_deg=90.0, side=1, ship=SLOOP):
        state = make_state([ship], [side], [0.0], [z], [yaw_deg], forts=forts.from_patch(ground, 0))
        ranges, in_arc = guns.ranges_and_arcs(state.ships, state.forts)
        return int(guns.look(state.ships, ranges, in_arc, state.forts)[0, STARBOARD])

    assert target_at(85.0) == 1
    assert target_at(95.0) == -1, "past the 90 m, to the root (its box reaches 28 m nearer)"
    assert target_at(60.0, yaw_deg=0.0) == -1, "dead ahead is outside the beam arc"
    assert target_at(60.0, side=FORT_SIDE, ship=BRIG) == -1, "a ship on the forts' side does not fight them"


def test_a_silenced_fort_is_no_target():
    ground = sea([(0.0, 0.0, 180.0)])
    state = make_state([SLOOP], [1], [0.0], [60.0], [90.0], forts=forts.from_patch(ground, 0))
    state = state._replace(forts=state.forts._replace(health=jnp.zeros(N_FORTS)))
    ranges, in_arc = guns.ranges_and_arcs(state.ships, state.forts)
    assert int(guns.look(state.ships, ranges, in_arc, state.forts)[0, STARBOARD]) == -1


def test_the_aim_point_on_a_fort_is_across_its_box_at_the_aim_height():
    # The aim point across the box at its aim height, a share of the half width off its middle, 14 m inland.
    ground = sea([(10.0, 20.0, 90.0)])
    fort = forts.from_patch(ground, 0)
    index = jnp.asarray(0)
    # u = 0.5 is the middle; u = 1.0 is AimAlongLength of the half width to the fort's right.
    x, y, z = guns.fort_aim(fort, index, jnp.asarray(0.5))
    # Facing east: forward (1, 0), right (0, -1); 14 m inland is 14 m west.
    assert (float(x), float(z)) == pytest.approx((10.0 - 14.0, 20.0), abs=1e-4)
    assert float(y) == FORT.aim_height
    x, _, z = guns.fort_aim(fort, index, jnp.asarray(1.0))
    assert float(z) == pytest.approx(20.0 - GUNNERY.aim_along_length * 15.6, abs=1e-3)


# Balls end at the ground


def test_a_ball_ends_at_the_ground_over_land_and_flies_on_over_water():
    ground = sea(land_from_z=100.0)
    state = make_state([SLOOP], [1], [0.0], [-150.0], [0.0])

    def flight(over):
        # From 10 m up at z = 50, 60 m/s toward +z: water to the ramp at z = 99.2 (the ground passes 0 there),
        # then land at 5 m, which the ball (6.6 m up at z 100) clears and meets at t = 1.01 s, z 110.6.
        pool, _, _ = balls.launch(
            state.balls,
            jnp.asarray([True]),
            jnp.asarray([[0.0, 10.0, 50.0]]),
            jnp.asarray([[0.0, 0.0, 60.0]]),
            jnp.asarray([-1], dtype=jnp.int32),
            jnp.asarray([-1], dtype=jnp.int32),
            jnp.asarray([0.06]),
        )
        track = []
        for _ in range(60):
            pool, _ = balls.fly(pool, state.ships, DT, terrain=over, patch=0)
            track.append((bool(pool.live[0]), float(pool.last[0, 1]), float(pool.last[0, 2])))
        return track

    with_ground = flight(ground)
    without = flight(None)
    ended = next(k for k, (live, _, _) in enumerate(with_ground) if not live)
    assert ended in (29, 30, 31), "t = 1.01 s: the 31st step"
    assert with_ground[ended - 1][2] > 100.0, "over land the ball flew on above the ground, 6 m up"
    assert with_ground[ended - 1][1] > LAND
    # Without ground it flies on to the water: y = 10 - 4.9 t^2 = 0 at t = 1.43 s, step 43.
    assert all(live for live, _, _ in without[:41])
    assert next(k for k, (live, _, _) in enumerate(without) if not live) in (41, 42, 43)


def test_a_sloops_shot_at_a_fort_behind_a_high_shore_ends_in_the_ground_not_in_the_box():
    # The fort stands 130 m north behind a shore 12 m high (from z = 100) and faces the sloop, which sits on the
    # water 70 m off. The balls are aimed 5 m up on the box and are 6 m up at the shore: they meet it.
    # Without the shore they strike.
    def fort_health(land_from_z):
        ground = sea([(0.0, 130.0, 180.0)], land_from_z=land_from_z, land=12.0)
        state = make_state([SLOOP], [1], [0.0], [60.0], [90.0], forts=forts.from_patch(ground, 0))
        return float(run(state, stepper(ground), 5.0).forts.health[0])

    assert fort_health(land_from_z=None) < 1.0
    assert fort_health(land_from_z=100.0) == 1.0


# The fort in the observation


def observed(brig=(0.0, 0.0, 0.0), fort_list=((30.0, 40.0, 0.0),), side=FORT_SIDE, **replace):
    x, z, facing = zip(*fort_list)
    state = make_state(
        [BRIG, SLOOP], [side, 1], [brig[0], 500.0], [brig[1], 0.0], [brig[2], 0.0], forts=make_forts(x, z, facing)
    )
    if replace:
        state = state._replace(forts=state.forts._replace(**replace))
    return dict(zip(OBSERVATION, np.asarray(observe_ship(state, 0))))


def test_the_fort_in_the_observation_is_the_nearest_that_can_fight_within_240_m():
    # 50 m away at 36.87 degrees to starboard (sin 0.6, cos 0.8).
    seen = observed()
    assert seen["fort_range"] == pytest.approx(50.0 / FORT_SEE_M, abs=1e-6)
    assert seen["fort_bearing_sin"] == pytest.approx(0.6, abs=1e-5)
    assert seen["fort_bearing_cos"] == pytest.approx(0.8, abs=1e-5)
    assert seen["fort_seen"] == 1.0
    # The brig's bow to +x: the same fort is 53.13 degrees to port of it... bearing 36.87 - 90 = -53.13.
    turned = observed(brig=(0.0, 0.0, 90.0))
    assert turned["fort_bearing_sin"] == pytest.approx(math.sin(math.radians(36.87 - 90.0)), abs=1e-4)
    # The nearer of two.
    two = observed(fort_list=((30.0, 40.0, 0.0), (0.0, -20.0, 0.0)))
    assert two["fort_range"] == pytest.approx(20.0 / FORT_SEE_M, abs=1e-6)
    assert two["fort_bearing_cos"] == pytest.approx(-1.0, abs=1e-5)


@pytest.mark.parametrize(
    "case",
    [
        {"fort_list": ((FORT_SEE_M + 1.0, 0.0, 0.0),)},  # beyond 240 m
        {"health": jnp.zeros(N_FORTS)},  # silenced
        {"side": 1},  # a learner of the other side sees no fort of the brig's
    ],
)
def test_no_fort_in_the_observation_when_none_can_fight_within_reach(case):
    none = observed(**case)
    assert (none["fort_range"], none["fort_bearing_sin"], none["fort_bearing_cos"], none["fort_seen"]) == (
        1.0,
        0.0,
        0.0,
        0.0,
    )


def test_a_fort_at_the_edge_of_240_m_is_seen():
    assert observed(fort_list=((FORT_SEE_M - 0.5, 0.0, 0.0),))["fort_seen"] == 1.0


def test_the_observation_has_the_fort_after_the_land_rays_and_the_older_inputs_first():
    names = list(OBSERVATION)
    assert names[:14] == [n for n in names[:14] if not n.startswith(("land_", "fort_"))]
    assert names[14:22] == [f"land_{k}" for k in range(8)]
    assert names[22:] == ["fort_range", "fort_bearing_sin", "fort_bearing_cos", "fort_seen"]


# The environment


def test_reset_stands_the_patchs_forts_in_the_slots():
    ground = sea([(30.0, 40.0, 90.0), (-60.0, 10.0, -45.0)])
    env = PirateEnv(TERRAIN_DUEL, terrain=ground)
    _, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), 8))
    fort = jax.tree.map(lambda a: a[0], state.sim.forts)
    assert fort.present.tolist() == [True, True, False, False]
    np.testing.assert_allclose(fort.x[:2], [30.0, -60.0])
    np.testing.assert_allclose(fort.z[:2], [40.0, 10.0])
    np.testing.assert_allclose(fort.yaw[:2], np.radians([90.0, -45.0]), atol=1e-6)
    assert bool(jnp.all(fort.health == 1.0))
    assert bool(jnp.all(fort.reload == 0.0))
    assert bool(jnp.all(state.sim.forts.present == fort.present))


@pytest.mark.parametrize("scenario", [DUEL])
def test_open_sea_has_no_forts(scenario):
    _, state = jax.vmap(PirateEnv(scenario).reset)(jax.random.split(jax.random.key(0), 8))
    assert not bool(jnp.any(state.sim.forts.present))


def test_a_patch_with_more_forts_than_slots_is_refused():
    ground = sea([(float(k), 0.0, 0.0) for k in range(N_FORTS + 1)])
    with pytest.raises(forts.TooManyForts):
        forts.from_patch(ground, 0)


def test_terrain_duel_with_forts_steps_compiled():
    # Forts fire at the sloop wherever it is within their reach; the batch steps, resets, and stays finite.
    ground = sea([(0.0, 0.0, 0.0), (80.0, 80.0, 270.0)])
    env = PirateEnv(TERRAIN_DUEL._replace(centre_m=60.0), max_steps=40, terrain=ground)
    n = 32
    obs, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), n))
    step = jax.jit(jax.vmap(env.step))
    for k in range(60):
        obs, state, _, _, _ = step(jax.random.split(jax.random.key(k), n), state, {"ship_0": jnp.ones((n, 2)) * 0.3})
    assert obs["ship_0"].shape == (n, len(OBSERVATION))
    assert bool(jnp.all(jnp.isfinite(obs["ship_0"])))
    assert bool(jnp.all((state.sim.forts.health >= 0.0) & (state.sim.forts.health <= 1.0)))
    assert bool(jnp.all(state.sim.balls.live.sum(axis=-1) <= N_BALLS))


try:
    EXPORTED = terrain.patch_files()
except terrain.TerrainNotFound as missing:
    EXPORTED = [pytest.param(None, marks=pytest.mark.skip(reason=str(missing)))]


@pytest.mark.parametrize("path", EXPORTED, ids=lambda p: p.stem if p is not None else "none")
def test_every_exported_patch_fits_the_fort_slots(path):
    patch = terrain.read_patch(path)
    assert len(patch.forts) <= N_FORTS
