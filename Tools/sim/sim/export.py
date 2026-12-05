"""
The trained actor as JSON for the game, and a plain numpy forward pass of that JSON.

The file holds what a C# helm needs to act as the trained policy: the observation in order
with each divisor, the layers, the activation, the squash, the decision rate; and `checks`,
observations seen in evaluation with the trained policy's deterministic actions, for a test
of any reimplementation. The README's "The exported policy" describes the format.
"""

from __future__ import annotations

import json
from pathlib import Path

import numpy as np

from .env import OBSERVATION, observation_scales
from .ppo import ACTIONS
from .state import DT, PHYSICS_PER_DECISION
from .types import TYPE_NAMES

FORMAT = "mlp-policy-v1"


def as_floats(a) -> list:
    """An array as nested lists of floats, at the 9 significant digits that keep a float32 exact."""
    return np.vectorize(lambda v: float(f"{v:.9g}"), otypes=[object])(np.asarray(a, dtype=np.float32)).tolist()


def export(params, path: Path, own_type: int, enemy_type: int, checks_obs, checks_actions, trained: dict) -> int:
    """Writes the actor of `params` to `path`; returns the file's size in bytes."""
    scales = np.asarray(observation_scales(own_type, enemy_type))
    layers = params["actor"]
    document = {
        "format": FORMAT,
        "ship_type": TYPE_NAMES[own_type],
        "enemy_type": TYPE_NAMES[enemy_type],
        "decision_seconds": float(f"{DT * PHYSICS_PER_DECISION:.9g}"),
        "observation": [{"name": name, "scale": float(scale)} for name, scale in zip(OBSERVATION, scales)],
        "actions": list(ACTIONS),
        "activation": "tanh",
        "action_squash": "tanh",
        "layer_sizes": [int(layers[0]["w"].shape[0])] + [int(layer["w"].shape[1]) for layer in layers],
        "layers": [{"weights": as_floats(layer["w"]), "biases": as_floats(layer["b"])} for layer in layers],
        "trained": trained,
        "checks": {"observations": as_floats(checks_obs), "actions": as_floats(checks_actions)},
    }
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(document, separators=(",", ":")) + "\n")
    return path.stat().st_size


def load(path: Path) -> dict:
    """The exported document."""
    return json.loads(path.read_text())


def forward(document: dict, obs) -> np.ndarray:
    """The deterministic action of a batch of scaled observations, from the document alone, in float64."""
    x = np.asarray(obs, dtype=np.float64)
    layers = document["layers"]
    for i, layer in enumerate(layers):
        x = x @ np.asarray(layer["weights"], dtype=np.float64) + np.asarray(layer["biases"], dtype=np.float64)
        if i < len(layers) - 1:
            x = np.tanh(x)
    return np.tanh(x)


def params_of(document: dict) -> dict:
    """The actor's layers as the trainer holds them, for its own forward pass."""
    return {
        "actor": [
            {"w": np.asarray(layer["weights"], dtype=np.float32), "b": np.asarray(layer["biases"], dtype=np.float32)}
            for layer in document["layers"]
        ]
    }
