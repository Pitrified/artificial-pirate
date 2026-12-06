"""
PPO for one learner of PirateEnv, the environment and the update in one jitted function.

Adapted from PureJaxRL's `ppo_continuous_action.py` (https://github.com/luchris429/purejaxrl,
Apache License 2.0, Chris Lu): the same rollout, GAE, clipped losses and minibatch epochs.
Changed here: the networks are plain dicts of arrays (no flax), so the export is the parameters
as they are; the observation and the reward are not normalised (the environment scales its
observation, and the export needs no running statistics); the dict actions of PirateEnv.

The actor is a Gaussian over an unsquashed action u with a state-independent log std; the
buffer keeps u and its log-prob, and tanh(u) is applied only at the environment. The ratio is
then exact for the Gaussian, and the squash is part of the environment as the learner sees it.
The deterministic policy is tanh(mean).
With `Config.mirror` each update also trains on the left-right mirror image of its rollout, so
the batch doubles and the policy is taught to fight from either side.
"""

from __future__ import annotations

import itertools
from typing import NamedTuple

import jax
import jax.numpy as jnp
import numpy as np
import optax

from .env import PirateEnv, mirror_observation

HIDDEN = (64, 64)
ACTIONS = ("throttle", "steering")


def mirror_action(u):
    """The action of the left-right mirror image, in ACTIONS order: steering negated; right for u and for tanh(u)."""
    return u * jnp.where(jnp.arange(len(ACTIONS)) == ACTIONS.index("steering"), -1.0, 1.0)


class OneLearnerOnly(ValueError):
    """The environment has more than one learner; this trainer takes one."""


class MinibatchesDoNotDivide(ValueError):
    """The batch of one update does not split into whole minibatches."""


class Config(NamedTuple):
    """The trainer's hyperparameters; PureJaxRL's defaults for the continuous file where not noted."""

    total_steps: int = 50_000_000  # environment steps (decisions), all environments together
    num_envs: int = 2048
    num_steps: int = 16  # decisions per environment per update
    update_epochs: int = 4
    num_minibatches: int = 16
    lr: float = 3e-4
    gamma: float = 0.995  # 10 decisions a second: a horizon of about 20 s, the approach from 200 m
    gae_lambda: float = 0.95
    clip_eps: float = 0.2
    ent_coef: float = 0.0
    vf_coef: float = 0.5
    max_grad_norm: float = 0.5
    mirror: bool = False  # also train on the mirror image of each rollout (a doubled batch)
    dual_clip: float = 0.0  # if > 1, a negative advantage's term is capped at dual_clip times it (dual-clip PPO)


class Transition(NamedTuple):
    """One decision of every environment, as the rollout stores it."""

    obs: jnp.ndarray
    action: jnp.ndarray  # u, before tanh
    log_prob: jnp.ndarray
    value: jnp.ndarray
    reward: jnp.ndarray
    done: jnp.ndarray
    finished_return: jnp.ndarray  # the episode's return where it ended this step, else 0
    overlap: jnp.ndarray


def init_mlp(key, sizes, last_scale):
    """Layers of an MLP as dicts of `w` (in, out) and `b`; orthogonal weights, sqrt 2 but `last_scale` on the last."""
    layers = []
    pairs = list(itertools.pairwise(sizes))
    for i, (k, (n_in, n_out)) in enumerate(zip(jax.random.split(key, len(pairs)), pairs)):
        scale = last_scale if i == len(pairs) - 1 else np.sqrt(2.0)
        w = jax.nn.initializers.orthogonal(scale)(k, (n_in, n_out), jnp.float32)
        layers.append({"w": w, "b": jnp.zeros(n_out, dtype=jnp.float32)})
    return layers


def mlp(layers, x):
    """tanh after every layer but the last; full float32 precision, so the export reproduces it."""
    for layer in layers[:-1]:
        x = jnp.tanh(jnp.dot(x, layer["w"], precision="highest") + layer["b"])
    return jnp.dot(x, layers[-1]["w"], precision="highest") + layers[-1]["b"]


def init_params(key, n_obs: int):
    """Separate actor and critic, HIDDEN wide; the log std starts at 0."""
    k_actor, k_critic = jax.random.split(key)
    return {
        "actor": init_mlp(k_actor, (n_obs, *HIDDEN, len(ACTIONS)), 0.01),
        "critic": init_mlp(k_critic, (n_obs, *HIDDEN, 1), 1.0),
        "log_std": jnp.zeros(len(ACTIONS), dtype=jnp.float32),
    }


def deterministic(params, obs):
    """The policy's action without noise: tanh of the mean."""
    return jnp.tanh(mlp(params["actor"], obs))


def log_prob(mean, log_std, u):
    """The diagonal Gaussian's log density of u, summed over the action."""
    z = (u - mean) * jnp.exp(-log_std)
    return jnp.sum(-0.5 * z * z - log_std - 0.5 * jnp.log(2.0 * jnp.pi), axis=-1)


def entropy(log_std):
    """The diagonal Gaussian's entropy, summed over the action."""
    return jnp.sum(log_std + 0.5 * jnp.log(2.0 * jnp.pi * jnp.e))


def make_train(config: Config, env: PirateEnv):
    """A jitted `train(key) -> (params, metrics)`; metrics are per update, stacked."""
    if len(env.agents) != 1:
        raise OneLearnerOnly(f"PPO here trains one learner, the environment has {len(env.agents)}")
    agent = env.agents[0]
    num_updates = config.total_steps // (config.num_envs * config.num_steps)
    batch = config.num_envs * config.num_steps
    rows = batch * (2 if config.mirror else 1)  # what the epochs see: the rollout and, if asked, its mirror image
    if batch % config.num_minibatches:
        raise MinibatchesDoNotDivide(f"{config.num_minibatches} minibatches do not divide a batch of {batch}")
    optimiser = optax.chain(optax.clip_by_global_norm(config.max_grad_norm), optax.adam(config.lr, eps=1e-5))
    reset = jax.vmap(env.reset)
    step = jax.vmap(env.step)

    def env_step(runner, _):
        params, opt_state, env_state, obs, episode_return, key = runner
        key, k_act, k_step = jax.random.split(key, 3)
        mean = mlp(params["actor"], obs)
        u = mean + jnp.exp(params["log_std"]) * jax.random.normal(k_act, mean.shape)
        value = mlp(params["critic"], obs)[:, 0]
        next_obs, env_state, rewards, dones, infos = step(
            jax.random.split(k_step, config.num_envs), env_state, {agent: jnp.tanh(u)}
        )
        reward, done = rewards[agent], dones["__all__"]
        episode_return = episode_return + reward
        transition = Transition(
            obs=obs,
            action=u,
            log_prob=log_prob(mean, params["log_std"], u),
            value=value,
            reward=reward,
            done=done,
            finished_return=jnp.where(done, episode_return, 0.0),
            overlap=infos["overlap"],
        )
        episode_return = jnp.where(done, 0.0, episode_return)
        return (params, opt_state, env_state, next_obs[agent], episode_return, key), transition

    def advantages_of(traj: Transition, last_value):
        """GAE, from the last step back; a done step does not bootstrap from the next."""

        def back(carry, t: Transition):
            gae, next_value = carry
            delta = t.reward + config.gamma * next_value * (1.0 - t.done) - t.value
            gae = delta + config.gamma * config.gae_lambda * (1.0 - t.done) * gae
            return (gae, t.value), gae

        _, advantages = jax.lax.scan(back, (jnp.zeros_like(last_value), last_value), traj, reverse=True)
        return advantages, advantages + traj.value

    def loss(params, t: Transition, advantages, targets):
        mean = mlp(params["actor"], t.obs)
        value = mlp(params["critic"], t.obs)[:, 0]
        clipped = t.value + jnp.clip(value - t.value, -config.clip_eps, config.clip_eps)
        value_loss = 0.5 * jnp.mean(jnp.maximum((value - targets) ** 2, (clipped - targets) ** 2))
        ratio = jnp.exp(log_prob(mean, params["log_std"], t.action) - t.log_prob)
        a = (advantages - advantages.mean()) / (advantages.std() + 1e-8)
        objective = jnp.minimum(ratio * a, jnp.clip(ratio, 1.0 - config.clip_eps, 1.0 + config.clip_eps) * a)
        if config.dual_clip > 1.0:
            objective = jnp.where(a < 0, jnp.maximum(objective, config.dual_clip * a), objective)
        actor_loss = -jnp.mean(objective)
        total = actor_loss + config.vf_coef * value_loss - config.ent_coef * entropy(params["log_std"])
        return total, (value_loss, actor_loss)

    def mirrored(params, data):
        """
        The mirror image of a rollout: the same rewards, advantages and targets, the observations
        and actions mirrored, the value those `params` give at the mirrored observations.
        The log-prob stays the original sample's: the mirrored action was drawn by the mirror image
        of the acting policy with that density, so the ratio is the true importance weight. Recomputed
        at the mirrored observation it would start at 1 whatever the policy's asymmetry, and the
        update blew up once the std was small.
        """
        t, advantages, targets = data
        obs = mirror_observation(t.obs)
        t = t._replace(obs=obs, action=mirror_action(t.action), value=mlp(params["critic"], obs)[..., 0])
        return t, advantages, targets

    def minibatch_step(carry, minibatch):
        params, opt_state = carry
        t, advantages, targets = minibatch
        (total, (value_loss, actor_loss)), grads = jax.value_and_grad(loss, has_aux=True)(
            params, t, advantages, targets
        )
        updates, opt_state = optimiser.update(grads, opt_state)
        return (optax.apply_updates(params, updates), opt_state), (total, value_loss, actor_loss)

    def epoch(carry, _):
        params, opt_state, data, key = carry
        key, k_perm = jax.random.split(key)
        flat = jax.tree.map(lambda x: x.reshape(rows, *x.shape[2:]), data)
        order = jax.random.permutation(k_perm, rows)
        minibatches = jax.tree.map(
            lambda x: jnp.take(x, order, axis=0).reshape(config.num_minibatches, -1, *x.shape[1:]), flat
        )
        (params, opt_state), losses = jax.lax.scan(minibatch_step, (params, opt_state), minibatches)
        return (params, opt_state, data, key), losses

    def update(runner, _):
        runner, traj = jax.lax.scan(env_step, runner, None, config.num_steps)
        params, opt_state, env_state, obs, episode_return, key = runner
        advantages, targets = advantages_of(traj, mlp(params["critic"], obs)[:, 0])
        data = (traj, advantages, targets)
        if config.mirror:
            data = jax.tree.map(lambda a, b: jnp.concatenate([a, b], axis=1), data, mirrored(params, data))
        key, k_epochs = jax.random.split(key)
        (params, opt_state, _, _), (_, value_loss, actor_loss) = jax.lax.scan(
            epoch, (params, opt_state, data, k_epochs), None, config.update_epochs
        )
        episodes = jnp.sum(traj.done)
        metrics = {
            # NaN in an update where no episode ended (the first ones: every episode starts together).
            "return": jnp.where(episodes > 0, jnp.sum(traj.finished_return) / jnp.maximum(episodes, 1), jnp.nan),
            "episodes": episodes,
            "overlap": jnp.mean(traj.overlap),
            "value_loss": jnp.mean(value_loss),
            "actor_loss": jnp.mean(actor_loss),
            "std": jnp.exp(params["log_std"]),
        }
        return (params, opt_state, env_state, obs, episode_return, key), metrics

    @jax.jit
    def train(key):
        key, k_params, k_reset = jax.random.split(key, 3)
        obs, env_state = reset(jax.random.split(k_reset, config.num_envs))
        obs = obs[agent]
        params = init_params(k_params, obs.shape[-1])
        runner = (params, optimiser.init(params), env_state, obs, jnp.zeros(config.num_envs), key)
        runner, metrics = jax.lax.scan(update, runner, None, num_updates)
        return runner[0], metrics

    return train, num_updates * batch
