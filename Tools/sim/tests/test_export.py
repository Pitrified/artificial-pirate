"""The exported policy: a plain numpy forward pass of the JSON gives the trained policy's actions."""

from pathlib import Path

import jax
import numpy as np
import pytest

from sim import export, ppo
from sim.env import OBSERVATION, observation_scales
from sim.types import BRIG, SLOOP

WEIGHTS = Path(__file__).resolve().parents[1] / "weights"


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
    document = export.load(WEIGHTS / name)
    assert document["layer_sizes"] == [len(OBSERVATION), *ppo.HIDDEN, len(ppo.ACTIONS)]
    assert [o["name"] for o in document["observation"]] == list(OBSERVATION)
    np.testing.assert_allclose(
        [o["scale"] for o in document["observation"]], np.asarray(observation_scales(BRIG, SLOOP)), rtol=1e-7
    )
    obs = np.asarray([c["observation"] for c in document["checks"]])
    assert obs.shape == (100, len(OBSERVATION))
    np.testing.assert_allclose(export.forward(document, obs), [c["action"] for c in document["checks"]], atol=1e-5)
