# 9. The shipyard

This chapter covers the work around the algorithms: the interface between ships and trainer, the networks in code, practical tips, how to report a result, and which environments exist.
It ends with what a pirate training environment must provide, since the game has to be wrapped before any of this can run.
The book's code is Python and PyTorch (PDF p. 334 to 342).

## The interface

The book keeps the single-agent interface and makes every quantity a list with one entry per agent (PDF p. 335 to 336).
`reset()` returns the first observation of each agent.
`step(actions)` takes the joint action and returns the next observations, a list of $n$ rewards and a termination flag.
The environment also describes one observation space and one action space per agent.
This interface can model a POSG; richer ones add restricted action sets or the full state (PDF p. 336).

For the squadron it would read like this:

```python
obs = env.reset()                        # [obs_brig1, obs_brig2]
done = False
while not done:
    actions = [pi(o) for pi, o in zip(policies, obs)]   # (throttle, steering) each
    obs, rewards, done, info = env.step(actions)        # rewards: [r1, r2]
```

> **On deck.** Each ship's action is `(throttle, steering)`, each in [-1, 1]: the `SetInput` call, so a learned captain replaces `CircleHelm` without touching the ship.
> In the squadron the two rewards are equal; in the duel they sum to zero.
> The environment decides which; the trainer only sees the list.

## Networks in code

The book builds one fully connected network per agent, two hidden layers of 64 units with ReLU, and stores them in a list (PDF p. 337 to 338).
Condensed from its Code Block 10.4:

```python
class MultiAgentFCNetwork(nn.Module):
    def __init__(self, in_sizes, out_sizes):
        super().__init__()
        self.networks = nn.ModuleList()
        for i, o in zip(in_sizes, out_sizes):          # one network per agent
            self.networks.append(nn.Sequential(
                nn.Linear(i, 64), nn.ReLU(),
                nn.Linear(64, 64), nn.ReLU(),
                nn.Linear(64, o)))

    def forward(self, inputs):                          # one tensor per agent
        return [net(x) for net, x in zip(self.networks, inputs)]
```

The book runs the networks in parallel with `torch.jit.fork`.
Parameter sharing (Chapter 8) changes only the constructor: build one network and call it on every agent's input; sizes must match, otherwise pad (PDF p. 338).
For IDQN the output is a vector of Q-values per agent; stacking them adds an agent dimension, so one `max(-1)` finds every agent's best action (PDF p. 340).

> **On deck.** Two brigs have identical observations and actions, so the squadron shares one network.
> The fleet mixes a sloop, brigs and a frigate with different gun layouts: either pad the observation to one size and add the ship type as an input, or keep separate networks per type.

## Centralised critics and VDN

A centralised critic takes the concatenation of all observations (PDF p. 341):

```python
centr_obs = torch.cat([obs1, obs2])                     # size 5 + 5 = 10
critic = MultiAgentFCNetwork([10, 10], [1, 1])
values = critic(2 * [centr_obs])
actor = MultiAgentFCNetwork([5, 5], [3, 3])             # sees only its own observation
actions = [Categorical(logits=y).sample() for y in actor([obs1, obs2])]
```

The actor sees only its own observation, so execution stays decentralised.
VDN (Code Block 10.11, PDF p. 342) builds the target from the next-step Q-values, summing each agent's best with `.sum(0)`:

```python
with torch.no_grad():
    best = torch.stack(critic(nobs)).max(-1)[1]         # best action per agent
    q_next = torch.stack(target(nobs)).gather(2, best.unsqueeze(-1)).sum(0)
y = rewards + gamma * q_next * (1 - terminal_signal)
```

The sum of the agents' chosen Q-values is trained towards `y`, the return of the one common reward.
QMIX replaces the sum with a mixing network under a monotonicity constraint.

## Practical tips

The book lists four (PDF p. 342 to 347); each is judged here for the pirates.

| Tip | What the book says | For the pirates |
| --- | ------------------ | --------------- |
| History | Stack a few observations, use an LSTM or GRU, or ignore history; recurrent nets forget the distant past | One position reading gives no enemy velocity; two or three stacked frames, or a velocity input, cover a 1.5 s ball flight |
| Standardise | Zero mean, unit deviation, over a batch or a running average; it can change the problem | With all rewards negative (cost per step, big cost for sinking), standardising makes some positive, and staying afloat longer can look good (book example, PDF p. 344) |
| One optimiser | One optimiser over all parameters, losses added, is faster than one per agent | Two brigs: one Adam over both parameter lists, `loss = loss1 + loss2` |
| Hyperparameters | Equal search effort for every algorithm compared; grid over values and seeds; tune exploration, such as the entropy coefficient | Run the grid in parallel processes; give any baseline the same budget |

## Presenting results

A learning curve plots evaluation return against environment steps (PDF p. 345 to 347).
Evaluate at regular intervals, on several seeds, and plot the mean with the standard error or deviation across seeds.
The book's hyperparameter script runs seeds 1 to 5 as an example, and gives no required number.

![Learning curves with independent A2C: single agent, and two agents in a zero-sum game (book Figure 10.2).](pdf:346:190,225,1210,640)

In a zero-sum game, as in panel (b), the curve says nothing: the two agents improve together and their returns stay near zero.
The book's remedies: evaluate against a fixed heuristic or pretrained opponent, or against a pool of saved earlier versions, as AlphaStar does; comparisons are easy only if all algorithms share the pool.
A curve can be reduced to one number: the maximum shows the behaviour was reached, the average shows speed and stability.

> **On deck.** The duel's own curve will look like panel (b).
> Evaluate the learned brig against the `CircleHelm` brig and the anchored one, so the curve rises when the captain improves.
> Earlier snapshots of the brig make a second pool, kept fixed across runs.

## Choosing environments

The book asks what to test: convergence to a solution concept, scaling in the number of agents, large state and action spaces, partial observability, sparse rewards, and the skills needed (PDF p. 349).
Normal-form games suit the first, since exact solutions can be computed and compared.
The book lists all 78 structurally distinct strictly ordinal 2x2 games (Rapoport and Guyer 1966), including Prisoner's Dilemma, Chicken and Stag Hunt (PDF p. 350 to 352).
Stochastic games and POSGs test the rest, but exact equilibria are out of reach there.

| Name | Cooperative or competitive | What it tests | PDF p. |
| ---- | -------------------------- | ------------- | ------ |
| LBF, level-based foraging | Mixed: cooperate to lift high-level items, compete for easy ones | Deciding when to cooperate; exploration with forced cooperation | 353 |
| MPE, particle worlds | Competitive, cooperative, common reward | Coordination, communicating observations | 355 |
| SMAC | Cooperative team against built-in AI | Credit assignment under a common reward; value decomposition | 356 |
| RWARE, warehouse | Individual rewards in a shared grid | Very sparse reward; shared parameters and experience | 357 |
| Google Research Football | Cooperative team against built-in AI, or two-player competitive | Complex 3D physics, selectable reward and observation modes | 358 |
| Hanabi | Cooperative, imperfect information | Conventions and implicit communication | 359 |
| Overcooked | Cooperative | Generalising to new tasks (Cooking Zoo); a human-play dataset (Carroll et al.) | 360 |
| Melting Pot | Zero-sum, common-reward and mixed tasks | Generalising to new tasks and new co-players | 362 |
| OpenSpiel | Turn-based games, from Chess to Hanabi | Long play before any reward | 363 |
| Petting Zoo | Many, in one interface | Full or partial observation, discrete or continuous actions | 364 |

The last three rows are collections of many games behind one interface.
Two lessons bear on the pirates.
SMAC runs on a commercial game that keeps changing and is costly to run, so results do not reproduce across versions; SMAClite re-implements it cheaply (PDF p. 357).
VMAS moves the particle tasks to the GPU for speed (PDF p. 356).

> **On deck.** SMAC is the squadron's nearest relative: a team with one shared reward fighting a scripted enemy.
> Its fixed start positions let agents learn one script (PDF p. 356); the pirates should randomise starts.

## What a pirate environment needs

The book gives no recipe for wrapping a Unity game; this list follows from its criteria.

- The reset and step interface above, with per-ship observation and action spaces.
- Task parameters: ship types and numbers, a fort or none, world size, observation radius: the ladder from the helm to the fleet.
- Scripted opponents for evaluation: the circling brig, the anchored brig, the fort.
- Selectable rewards, dense (hull damage) or sparse (sinking), as GRF offers two reward functions.
- An optional full-state output, for centralised critics.
- Seeded random starts and a recorded game version, so a run can be repeated.
- Speed: many copies running faster than real time. VMAS (GPU) and SMAClite (no heavy engine) are the book's two routes to cheap simulation.

> **On deck.** The trained policy leaves the trainer and runs on a Pixel 7-class phone at 60 fps with no per-frame allocations.
> The observation it was trained on must therefore be computable in C# from the ship's own state in one frame.

## Watch questions

1. The duel's learning curve for the learned brig stays flat near zero. Does that show the brig is not learning?
2. Why would a single optimiser over both brigs' parameters not couple their learning?
3. The squadron rewards are all negative: -damage taken per step. What can go wrong if you standardise them?
4. A pirate environment starts every episode with the two ships at the same positions. What goes wrong, and what should it do instead?
5. SMAC results do not reproduce across versions of its game. What does that suggest for a Unity-based pirate environment?
6. The squadron shares one network between two brigs. Why does the same code not work for a fleet of a sloop, brigs and a frigate with different gun layouts, and what are the two fixes?

### Answers

1. No. If the opponent improves as fast as the brig, returns stay near zero. Evaluate against the fixed `CircleHelm` brig (PDF p. 346).
2. The losses are summed, and each network's gradient depends only on its own parameters, so the agents stay independent (PDF p. 344 to 345).
3. The mean becomes zero, so some rewards turn positive, and the agent can prefer to stay in the episode longer (PDF p. 344).
4. Agents can learn one script for that start, as on SMAC's fixed start positions, and it will not hold elsewhere. Use seeded random starts, so a run can still be repeated.
5. Record the game version with every run, and prefer a cheap simulator that does not change under the experiment, such as a port of the ship model, as SMAClite and VMAS do for SMAC and the particle tasks.
6. Parameter sharing calls one network on every agent's input, so the input sizes must match. Either pad the observation to one size and add the ship type as an input, or keep separate networks per type.
