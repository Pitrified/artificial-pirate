"""ShipDamage.Hit and Tick, and ShipMasts' break draw.

The list, the settle and the sink pitch are left out: in the game they move the hull's
transform (WaveRider), which is visual here, as the hull box stays at the waterline.
"""

from __future__ import annotations

import jax
import jax.numpy as jnp

from .state import Ships
from .types import TYPES


def tick(ships: Ships, dt) -> Ships:
    """ShipDamage.Tick: a sinking ship goes under over its type's sink seconds, then is gone."""
    seconds = TYPES.sink_seconds[ships.type]
    going = ships.sinking & ships.alive & (ships.sink_progress < 1.0)
    progress = jnp.where(seconds > 0.0, jnp.minimum(1.0, ships.sink_progress + dt / seconds), 1.0)
    progress = jnp.where(going, progress, ships.sink_progress)
    gone = going & (progress >= 1.0)
    return ships._replace(sink_progress=progress, alive=ships.alive & ~gone)


def apply_hits(key, ships: Ships, struck, raw) -> Ships:
    """
    Every ball's hit of this step, in ball order, as ShipDamage.Hit then ShipMasts.OnDamaged.

    `struck` is the ship each ball hit (-1 for none) and `raw` the health it would take, the
    firer's ball damage over the struck hull's strength.
    Hits on one ship in one step are taken in order: each is capped by the health left before
    it (an exclusive cumulative sum), and its mast draw uses the health after it.
    A mast breaks on a draw below Lerp(ruined, whole, health) * min(1, amount / breaking hit),
    while one stands; the draws are independent, so the masts lost are capped by the count.
    """
    n = ships.x.shape[0]
    on_ship = (struck[None, :] == jnp.arange(n)[:, None]) & (raw[None, :] > 0.0)  # (ships, balls)
    amounts = jnp.where(on_ship, raw[None, :], 0.0)
    before = jnp.maximum(0.0, ships.health[:, None] - (jnp.cumsum(amounts, axis=1) - amounts))
    taken = jnp.minimum(amounts, before)
    after = before - taken
    did_harm = on_ship & (taken > 0.0)

    t = ships.type
    whole = TYPES.mast_break_whole[t][:, None]
    ruined = TYPES.mast_break_ruined[t][:, None]
    breaking = TYPES.mast_breaking_hit[t][:, None]
    chance = jnp.where(
        breaking > 0.0,
        (ruined + (whole - ruined) * after) * jnp.clip(taken / jnp.where(breaking > 0.0, breaking, 1.0), 0.0, 1.0),
        0.0,
    )
    draws = jax.random.uniform(key, amounts.shape)
    breaks = jnp.sum(did_harm & (draws < chance), axis=1)
    masts_lost = jnp.minimum(TYPES.masts[t], ships.masts_lost + breaks)

    # The health after the last hit; a hit that takes the rest leaves exactly 0, as in the game.
    health = jnp.minimum(ships.health, jnp.min(jnp.where(on_ship, after, jnp.inf), axis=1))
    sinking = ships.sinking | (jnp.any(did_harm, axis=1) & (health <= 0.0))
    return ships._replace(health=health, masts_lost=masts_lost, sinking=sinking)
