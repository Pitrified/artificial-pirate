# 0. Before you board

This guide summarises one book, Albrecht, Christianos and Schaefer, *Multi-Agent Reinforcement Learning: Foundations and Modern Approaches* (MIT Press, 2024), and applies it to one game, artificial-pirate.
It starts from zero and ends with a design for learned pirate captains.
It needs no internet: where it cuts a topic short it names the page of the book's PDF to open, as "PDF p. 118".
PDF pages are the PDF's own page numbers; the printed page number is 29 less.

## Why pirates need this

The enemy ships in artificial-pirate do not think yet.
One pirate brig sails a fixed circle, another brig and the giant lie at anchor, and the forts fire at whatever comes in range.
The plan is to give them captains that choose where to sail, close in, take a station on the beam, break off and flee.

There are two ways to write such a captain.
The usual one is by hand: a small state machine for what the ship is doing, scores for choices such as which target and which side, and steering behaviours for the rudder.
The other is to let the captain learn by playing, millions of times, against scripted ships, the player's ship, or copies of itself.
That is reinforcement learning (RL), and when several captains learn at once, multi-agent reinforcement learning (MARL).
Chapter 10 weighs the two and proposes a mix.

## The game in one page

The player sails a ship with one virtual stick on an Android phone.
The world is generated: archipelagos, open sea, villages with piers, and stone forts by about half the villages.

**Ships.**
Four types: the sloop (the player's usual ship, 6 guns a side), the brig (9 a side), the frigate (13 a side, plus bow chasers and stern guns) and the giant (31 a side on two decks).
Movement is kinematic: the speed eases toward its maximum times the throttle (0.3 of the top speed astern), and the ship turns at a fixed rate at full rudder, even when stopped.
The small ships are the quick ones:

| Type | Top speed | Acceleration | Turn rate |
| ---- | --------- | ------------ | --------- |
| sloop | 8 m/s | 4 m/s² | 30°/s |
| brig | 7 m/s | 2 m/s² | 20°/s |
| frigate | 7.5 m/s | 1.6 m/s² | 15°/s |
| giant | 6.5 m/s | 1 m/s² | 9°/s |

Every ship is driven by one call, `SetInput(throttle, steering)`, each in [-1, 1]: the player's stick and any AI captain use the same door.

**Guns fire on their own.**
Every quarter second each battery looks for the nearest enemy within 90 m and within 20 degrees of its beam (30 degrees of dead ahead or astern for chasers).
A loaded battery fires a volley, gun after gun, then reloads for 5 s.
Balls fly at 60 m/s, about 1.5 s to full range, aimed ahead of a moving target and scattered more the farther they go.
So the captain never pulls a trigger.
**Its only decisions are where to put the ship and how fast**: throttle and rudder.
That makes the learning problem a continuous control problem with delayed, noisy rewards.

**Damage.**
Hull health runs from 1 to 0.
The brig sinks the sloop in about 17 hits; the sloop needs about 27 to sink the brig, 40 for the frigate, 67 for the giant.
Ramming and running aground cost health too, shared by mass.
A damaged ship is slower, lists and may lose a mast. At zero it sinks; a sunk pirate returns after a minute.

**Forts.**
Six guns, range 120 m, so a fort outranges any ship. Forts are scripted and stay that way in this guide: they are part of the environment, not agents.

**Wind.**
Each world has a wind, seen in the sails but not yet sailed: it does not change speed. A sailed wind is on the wish list, and it would change the problem a lot (chapter 10).

**The phone.**
A mid-range phone must hold 60 frames per second.
A small policy network costs a few thousand multiply-adds per decision, which the phone does not notice.

## The running examples

Four scenarios recur in every chapter:

| Name | Who learns | Kind of problem |
| ---- | ---------- | --------------- |
| **The helm** | one brig captain, against a ship that does not learn | single-agent RL |
| **The duel** | a pirate brig and the player's sloop, both as agents | two players, zero-sum |
| **The squadron** | two pirate brigs hunting the sloop, sharing one reward | cooperative MARL |
| **The fleet** | many pirate ships of mixed types, perhaps with a fort | many agents, scaling |

## The route

| Chapters | What they give you | Book |
| -------- | ------------------ | ---- |
| 1 and 2 | single-agent RL: MDPs, values, Bellman, Q-learning | ch. 2 |
| 3 and 4 | games as models, and what a solution is: Nash, minimax, Pareto, regret | ch. 1, 3, 4 |
| 5 | the first MARL algorithms and the four hard problems of MARL | ch. 5, 6 |
| 6 | neural networks and deep RL: DQN, policy gradients, PPO | ch. 7, 8 |
| 7 and 8 | deep MARL: CTDE, MAPPO, value decomposition, parameter sharing, self-play, leagues | ch. 9 |
| 9 | MARL in practice: code shape, tips, environments | ch. 10, 11 |
| 10 | the pirate playbook: a design for the game | the research reports |
| 11 | cheat sheet: notation, algorithms, glossary | |

If you remember your RL, skim chapters 1 and 2 for the notation and start properly at chapter 3.
If you remember your game theory too, chapter 5 is where the book's own view of MARL begins.

## How to read this

- Formulas follow the book's notation, so you can move between this guide and the PDF.
  The book's notation summary is on PDF p. 16 to 18.
- Boxes marked **On deck** apply an idea to the game.
- Each chapter ends with **Watch questions** and short answers, for the long stretches of the flight.
- Figures are taken from the book's PDF and keep its page number in the caption.
