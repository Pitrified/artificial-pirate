"""The C# helm's observation fixture: its cases are the situations they are named for, as the simulator sees them."""

import json

import numpy as np
import pytest

from sim import parity, terrain
from sim.env import FORT_SEE_M, OBSERVATION

LAND = OBSERVATION.index("land_0")
FORT = OBSERVATION.index("fort_range")

pytestmark = pytest.mark.skipif(
    not (terrain.FOLDER / f"{parity.SEED}_{parity.KIND}.json").is_file(), reason="the terrain export is not there"
)


@pytest.fixture(scope="module")
def cases():
    world, patch = parity.load_patch()
    return {c["name"]: c for c in parity.build_cases(world, patch)}


def seen(case):
    return case["expected"][FORT + 3] == 1.0


def test_open_water_sees_no_land_and_no_fort(cases):
    expected = cases["open water, no fort"]["expected"]
    assert expected[LAND : LAND + 8] == [1.0] * 8
    assert expected[FORT : FORT + 4] == [1.0, 0.0, 0.0, 0.0]


def test_a_shore_has_short_rays(cases):
    rays = np.asarray(cases["near land, several rays short"]["expected"][LAND : LAND + 8])
    assert np.sum(rays < 1.0) >= parity.SHORE_RAYS


def test_a_pier_ends_the_bow_ray_that_the_ground_does_not(cases):
    world, patch = parity.load_patch()
    bare = terrain.make_terrain(
        patch.heights[None], np.zeros_like(patch.piers)[None], patch.centre[None], patch.spacing, patch.seabed
    )
    own = cases["a pier in a ray"]["ships"][0]
    yaw = np.radians(own["yawDeg"])
    with_pier = terrain.land_rays(world, 0, own["x"], own["z"], yaw, own["draft"])
    without = terrain.land_rays(bare, 0, own["x"], own["z"], yaw, own["draft"])
    assert float(with_pier[0]) < 1.0
    assert float(without[0]) > float(with_pier[0])


def test_only_a_fort_of_the_observers_side_that_can_fight_within_reach_is_seen(cases):
    assert seen(cases["a fort of its side in range"])
    assert cases["a fort of its side in range"]["expected"][FORT] == pytest.approx(
        parity.FORT_IN_RANGE_M / FORT_SEE_M, abs=1e-5
    )
    for name in ("a fort of its side out of range", "a fort of the other side in range", "a silenced fort in range"):
        assert not seen(cases[name]), name
        assert cases[name]["expected"][FORT : FORT + 4] == [1.0, 0.0, 0.0, 0.0], name


def test_the_nearest_fort_is_seen_and_a_silenced_one_is_passed_over(cases):
    near = cases["two forts, the nearer seen"]["expected"][FORT]
    far = cases["two forts, the nearer silenced, the other seen"]["expected"][FORT]
    assert near == pytest.approx(parity.FORT_IN_RANGE_M / FORT_SEE_M, abs=1e-5)
    assert far > near
    assert far < 1.0


def test_write_makes_a_fixture_of_the_whole_observation(tmp_path):
    path = tmp_path / "fixtures" / "parity.json"
    count = parity.write(path)
    document = json.loads(path.read_text())
    assert len(document["cases"]) == count
    assert document["observation"] == list(OBSERVATION)
    assert all(len(c["expected"]) == len(OBSERVATION) for c in document["cases"])
