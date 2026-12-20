"""replay.py: a capture's start.json read, and a hand-made open-sea start replayed under the exported policy."""

import pytest

import replay
from sim import export
from sim.state import FORT_SIDE
from sim.types import BRIG, SLOOP


def open_sea_start(seconds=3.0, sloop_helm="circle"):
    """A brig 150 m south-west of a sloop circling at the origin to starboard, as the capture's JSON has it."""
    sloop = {
        "type": "Sloop",
        "side": "Player",
        "x": 45.0,
        "z": 0.0,
        "yawDeg": 180.0,
        "helm": sloop_helm,
        "throttle": 0.5,
    }
    if sloop_helm == "circle":
        sloop |= {"circleX": 0.0, "circleZ": 0.0, "radius": 45.0, "toStarboard": True}
    return {
        "worldSeed": 123,
        "patch": "none",
        "seconds": seconds,
        "ships": [
            {"type": "Brig", "side": "Pirates", "x": -61.1, "z": -106.1, "yawDeg": 30.0, "helm": "learned"},
            sloop,
        ],
    }


def test_a_start_is_read_with_types_sides_and_helms():
    start = replay.parse_start(open_sea_start())
    assert start.world_seed == 123 and start.patch is None and start.seconds == 3.0
    brig, sloop = start.ships
    assert (brig.type, brig.side, brig.helm) == (BRIG, FORT_SIDE, "learned")
    assert (sloop.type, sloop.side, sloop.helm) == (SLOOP, 1 - FORT_SIDE, "circle")
    assert (sloop.circle_x, sloop.circle_z, sloop.radius, sloop.to_starboard, sloop.throttle) == (
        0.0,
        0.0,
        45.0,
        True,
        0.5,
    )
    assert (brig.x, brig.z, brig.yaw_deg) == (-61.1, -106.1, 30.0)


def test_a_straight_sloop_needs_no_circle():
    sloop = replay.parse_start(open_sea_start(sloop_helm="straight")).ships[1]
    assert sloop.helm == "straight" and sloop.throttle == 0.5 and sloop.radius == 0.0


def test_a_patch_is_named_as_the_export_names_it():
    assert replay.parse_start(open_sea_start() | {"patch": "7_origin"}).patch == "7_origin"


@pytest.mark.parametrize(
    "change",
    [
        lambda d: d["ships"][0].update(type="Frigate"),
        lambda d: d["ships"][0].update(side="Navy"),
        lambda d: d["ships"][1].update(helm="learned"),
        lambda d: d["ships"][1].pop("radius"),
        lambda d: d.pop("seconds"),
        lambda d: d["ships"].pop(),
    ],
)
def test_a_start_that_cannot_be_replayed_is_refused(change):
    document = open_sea_start()
    change(document)
    with pytest.raises(replay.StartError):
        replay.parse_start(document)


def test_a_replay_of_an_open_sea_start_runs_on_every_stream():
    start = replay.parse_start(open_sea_start(seconds=3.0))
    results, stuck = replay.replay(start, export.load(replay.WEIGHTS), streams=2)
    assert stuck == []
    assert len(results) == 2
    for r in results:
        # Nobody sinks or grounds in 3 s of open sea, and the ships start 150 m apart.
        assert r["sunk"] == [None, None]
        assert r["groundings"] == [0, 0] and r["aground_s"] == [0.0, 0.0]
        assert r["fort_hits"] == 0
        assert 0.0 < r["closest"] <= 151.0
    assert "range" in replay.report("start.json", start, results, stuck)
