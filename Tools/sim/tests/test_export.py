"""The exported policy: a plain numpy forward pass of the JSON gives the trained policy's actions."""

from pathlib import Path

import jax
import numpy as np
import pytest

import train
from sim import evaluate, export, ppo
from sim.env import DUEL, OBSERVATION, PirateEnv, observation_scales
from sim.types import BRIG, SLOOP

WEIGHTS = Path(__file__).resolve().parents[1] / "weights"
# The observation's length when v1 and v2 were trained, before the land rays.
V2_INPUTS = 14


def test_round_trip(tmp_path):
    params = ppo.init_params(jax.random.key(0), len(OBSERVATION))
    # Larger weights than at init, so the actions are not all near 0.
    params["actor"] = [{"w": layer["w"] * 30.0, "b": layer["b"] + 0.1} for layer in params["actor"]]
    obs = jax.random.uniform(jax.random.key(1), (100, len(OBSERVATION)), minval=-1.5, maxval=1.5)
    actions = ppo.deterministic(params, obs)
    path = tmp_path / "policy.json"
    export.export(params, path, BRIG, SLOOP, obs, actions, {"seed": 0})
    document = export.load(path)
    assert float(np.abs(np.asarray(actions)).max()) > 0.5
    np.testing.assert_allclose(export.forward(document, obs), np.asarray(actions), atol=1e-5)
    np.testing.assert_allclose(ppo.deterministic(export.params_of(document), obs), np.asarray(actions), atol=1e-6)


@pytest.mark.parametrize("name", ["brig_helm_v1.json", "brig_helm_v2.json"])
def test_shipped_policy_reproduces_its_checks(name):
    # The checks are observations met in evaluation and the trained policy's actions on them,
    # written by train.py from the parameters in memory.
    # v1 and v2 read the 14 numbers the observation had then, its first 14 now.
    document = export.load(WEIGHTS / name)
    assert export.observation_length(document) == V2_INPUTS
    assert document["layer_sizes"] == [V2_INPUTS, *ppo.HIDDEN, len(ppo.ACTIONS)]
    assert [o["name"] for o in document["observation"]] == list(OBSERVATION[:V2_INPUTS])
    np.testing.assert_allclose(
        [o["scale"] for o in document["observation"]],
        np.asarray(observation_scales(BRIG, SLOOP))[:V2_INPUTS],
        rtol=1e-7,
    )
    obs = np.asarray([c["observation"] for c in document["checks"]])
    assert obs.shape == (100, V2_INPUTS)
    np.testing.assert_allclose(export.forward(document, obs), [c["action"] for c in document["checks"]], atol=1e-5)


def test_observation_length_refuses_an_observation_it_does_not_start():
    document = export.load(WEIGHTS / "brig_helm_v2.json")
    document["observation"][3]["name"] = "port_reload"
    with pytest.raises(export.ObservationMismatch):
        export.observation_length(document)


def test_earlier_exports_play_on_the_first_numbers_of_the_observation():
    # train.py's --compare evaluates v1 and v2 on today's observation: each reads its first 14 numbers.
    document = export.load(WEIGHTS / "brig_helm_v2.json")
    act = train.trained_policy(export.params_of(document), export.observation_length(document))
    env = PirateEnv(DUEL, max_steps=20)
    obs, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), 8))
    obs = obs[env.agents[0]]
    assert obs.shape == (8, len(OBSERVATION))
    np.testing.assert_allclose(act(None, obs, state), export.forward(document, obs[:, :V2_INPUTS]), atol=1e-5)
    symmetry = train.deterministic_of((export.params_of(document), V2_INPUTS))
    results = evaluate.evaluate(env, act, jax.random.key(1), 8, symmetry=symmetry)
    assert np.all(np.asarray(results["decisions"]) == 20)
    assert np.all(np.isfinite(np.asarray(results["gap_sum"])))
