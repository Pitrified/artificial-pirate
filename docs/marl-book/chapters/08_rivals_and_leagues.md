# 8. Rivals, crews and leagues

This chapter covers the rest of the book's deep MARL chapter: agents that model each other with networks, alike agents sharing one network, self-play in zero-sum games, and training against populations of opponents.
For the pirates these answer three questions: how a captain reads the ship in front of it, how one network commands a fleet, and how to train captains that hold up against a human, not only against themselves.

## Modelling the other ship

The methods of chapter 7 consider other agents only indirectly: through the data they generate, or through a centralised critic that sees their actions.
Agent modelling makes the other agents explicit.
The tabular models of chapter 5 counted actions per state and could not say anything about a state never seen; a network can generalise (PDF p. 295 to 296).

### Joint-action learning with deep agent models

Each agent i keeps one model $\hat{\pi}_j^i$ per other agent j, a network with parameters $\phi_j^i$ that maps i's own observation history $h_i^t$ (all i can see when acting) to a distribution over j's actions.
It is trained on the actions j actually took, by cross-entropy (PDF p. 297):

$$
\mathcal{L}(\phi_j^i) = -\log \hat{\pi}_j^i(a_j^t \mid h_i^t; \phi_j^i)
$$

Alongside, agent i learns a centralised action-value $Q(h_i, \langle a_i, a_{-i} \rangle; \theta_i)$, trained like DQN with replay and a target network.
To act, and to build targets, it averages Q over the actions the models predict for the others:

$$
AV(h_i, a_i; \theta_i) = \sum_{a_{-i} \in A_{-i}} Q(h_i, \langle a_i, a_{-i} \rangle; \theta_i) \prod_{j \neq i} \hat{\pi}_j^i(a_j \mid h_i; \phi_j^i)
$$

The agent picks $\arg\max_{a_i} AV$; the DQN target is $r_i^t + \gamma \max_{a_i'} AV(h_i^{t+1}, a_i'; \bar{\theta}_i)$.
The sum over all joint actions of the others grows exponentially with their number, so the book also gives a sampled version with K draws from the models (PDF p. 298, Algorithm 23):

$$
AV(h_i, a_i; \theta_i) \approx \frac{1}{K} \sum_{k=1}^{K} Q(h_i, \langle a_i, a_{-i}^k \rangle; \theta_i), \quad a_j^k \sim \hat{\pi}_j^i(\cdot \mid h_i)
$$

In a two-agent level-based foraging task, IDQN failed to collect items reliably while this method (JAL-AM) learned, and the sampled version with K = 10 learned faster and more reliably than the exact sum (figure on PDF p. 299).

### Learning representations of other agents

Another policy may be too complex to condition on directly, and it keeps changing while it learns.
The alternative is a compact representation $m_i^t = f^e(h_i^t; \psi_i^e)$ from an encoder, trained with a decoder $f^d$ that predicts the other agents' current actions from it (PDF p. 300 to 301):

$$
\mathcal{L}(\psi_i^e, \psi_i^d) = \sum_{j \neq i} -\log \hat{\pi}_j^{i,t}(a_j^t) \quad \mathrm{with} \quad \hat{\pi}_j^{i,t} = f^d(f^e(h_i^t; \psi_i^e); \psi_i^d)
$$

The policy and critic take $m_i$ as an extra input, for example $\pi(\cdot \mid h_i, m_i; \phi_i)$ in centralised A2C; the decoder is only needed in training.
The book stops RL gradients at the encoder, so $m_i$ is shaped by the reconstruction loss alone (footnote on PDF p. 301).
This works with any MARL algorithm; in the book's foraging run, centralised A2C with these models learned faster and reached higher returns with lower variance (figure on PDF p. 302).
Recursive reasoning and opponent shaping go further; see PDF p. 302 to 303.

> **On deck.** In the duel, the brig's encoder reads the sloop's recent track: range, bearing, heading and speed relative to the brig.
> The decoder predicts the sloop's next steering input, binned into hard port, centre and hard starboard.
> Human players differ: one turns at once to bring 6 guns to bear inside 90 m, another stays outside 90 m and waits for the brig to turn.
> $m$ lets one brig policy tell them apart without a network per player.
> Only the encoder and the policy ship to the phone.

## Ships of one kind

A fleet of IDQN brigs needs one network per ship.
Section 9.7 first defines when agents are alike (PDF p. 303 to 305).

**Weakly homogeneous agents.** For every joint policy π and every permutation σ of the agents, swapping who runs which policy only swaps who gets which return:

$$
U_i(\pi) = U_{\sigma(i)}(\langle \pi_{\sigma(1)}, \pi_{\sigma(2)}, \ldots, \pi_{\sigma(n)} \rangle), \quad \forall i \in I
$$

**Strongly homogeneous agents.** Weakly homogeneous, and the optimal joint policy consists of identical policies, $\pi_1 = \pi_2 = \cdots = \pi_n$.

![Weakly (a) and strongly (b) homogeneous agents. In (a) the two agents must reach different squares; in (b) the same one. Common reward 1 when both arrive.](pdf:305:230,225,1180,560)

In (a) swapping policies changes nothing, but the best joint policy needs one agent to go left and the other right.
In (b) both should do the same.

### Parameter sharing

Under strong homogeneity every agent can use the same parameters (PDF p. 305):

$$
\theta_{\mathrm{shared}} = \theta_1 = \theta_2 = \cdots = \theta_n
$$

and likewise for the policy parameters φ.
The parameter count is constant in the number of agents, and every agent's experience trains the one network.
In a 6 × 6 foraging task with independent A2C, sharing actor and critic converged in fewer steps than no sharing, though all variants ended at similar returns (figure on PDF p. 306).
The catch: shared parameters mean identical policies, which is wrong in a game like (a).
Adding the agent index i to each observation allows different behaviour in principle; in practice the network may lack the capacity for several distinct strategies (Christianos et al. 2021, PDF p. 307).

### Experience sharing

The other way round: separate networks, shared data.
For DQN this is one replay buffer for all agents, sampled more per step than an own buffer would be (Algorithm 24, PDF p. 307 to 309).
On-policy methods need a correction, because another agent's trajectory came from another policy.
Shared experience actor-critic (SEAC; Christianos, Schäfer and Albrecht 2020) adds the others' trajectories with an importance weight.
Writing $\Delta_k^t = r_k^t + \gamma V(h_k^{t+1}; \theta_i) - V(h_k^t; \theta_i)$ for the advantage estimate on agent k's step, agent i's policy loss is (PDF p. 309):

$$
\mathcal{L}(\phi_i) = -\Delta_i^t \log \pi(a_i^t \mid h_i^t; \phi_i) - \lambda \sum_{k \neq i} \frac{\pi(a_k^t \mid h_k^t; \phi_i)}{\pi(a_k^t \mid h_k^t; \phi_k)} \Delta_k^t \log \pi(a_k^t \mid h_k^t; \phi_i)
$$

λ = 0 is no sharing, λ = 1 weighs others' experience like one's own.
Experience sharing costs more compute per step, but it does not force identical policies, and the book reports it can reach higher final returns.
It also keeps the agents learning at a similar pace (PDF p. 310).

> **On deck.** The fleet: one network for every brig.
> The observation is egocentric (own speed and health; bearing, range and heading of the nearest enemies and of any fort), plus a one-hot ship type (sloop, brig, frigate, giant) and the agent index.
> The type tells the network what one frame cannot: 9 guns a side on the brig, 31 on the giant, hull strength 1.6 against 4.
> It is the book's index trick applied to a property; the capacity warning applies to it too.
> Two brigs hunting the sloop are weakly but not strongly homogeneous if the best play is one closing on the beam while the other cuts off the escape, so the index must be in the input.
> On the phone one set of weights serves the fleet; a new ship adds forward passes, not memory.

## The duel and self-play

Section 9.8 treats two-player zero-sum games such as chess and Go: sparse reward (+1, -1 or 0 at the end), many actions per move, long games (PDF p. 310 to 311).

### Monte Carlo tree search

MCTS plans from the current state $s^t$ by running k simulations through a search tree (Algorithm 25, PDF p. 312 to 313).
Each node keeps a visit count $N(\hat{s}, \hat{a})$ and a value $Q(\hat{s}, \hat{a})$.
A simulation walks down the tree with ExploreAction; at a state with no node, InitializeNode adds one and evaluates it, $u = f(\hat{s}^l)$; then u is passed back up the path.

![MCTS: (a) a simulation descends with ExploreAction and adds a new node; (b) its value u is propagated back to the root.](pdf:314:280,225,1110,800)

A standard ExploreAction tries each untried action first, then picks by the upper confidence bound (UCB), where $N(\hat{s}) = \sum_{\hat{a}} N(\hat{s}, \hat{a})$:

$$
\hat{a}^\tau = \arg\max_{\hat{a} \in A} \left( Q(\hat{s}^\tau, \hat{a}) + \sqrt{\frac{2 \ln N(\hat{s}^\tau)}{N(\hat{s}^\tau, \hat{a})}} \right)
$$

When rewards come only at the end and there is no discount, the update just averages the evaluations (PDF p. 315):

$$
Q(\hat{s}^\tau, \hat{a}^\tau) \leftarrow Q(\hat{s}^\tau, \hat{a}^\tau) + \frac{1}{N(\hat{s}^\tau, \hat{a}^\tau)} \left[ u - Q(\hat{s}^\tau, \hat{a}^\tau) \right]
$$

After the k simulations, BestAction plays, for example, the most-visited action at the root.

### Self-play

Policy self-play uses one policy for both players.
That needs symmetric roles and egocentric observations: a transformation ψ that shows the opponent's view as if it were the agent's own.
In chess ψ rotates the board 180 degrees and swaps the colours (PDF p. 315 to 316).
In the tree, states where agent 2 moves are passed through ψ, and the sign of u is flipped for them.
Exact symmetry is not required: white moves first, yet both sides have the same actions and many strategies serve either colour (footnote on PDF p. 315).
Training only against the current self can overfit to that self; keeping a set Π of past versions and sampling the opponent from it gives a more robust policy (PDF p. 317).

### AlphaZero

AlphaZero (Silver et al. 2018) adds a network that returns a value and action priors for any state (PDF p. 317 to 318):

$$
(u, p) = f(s; \theta)
$$

u predicts the game outcome z; p predicts the MCTS action distribution π computed by BestAction.
Both are learned from self-play games only, minimising

$$
\mathcal{L}(\theta) = (z - u)^2 - \pi^\top \log p + c \|\theta\|^2
$$

The priors $P(\hat{s}, \hat{a}) = p_{\hat{a}}$ steer exploration in place of plain UCB, with an exploration rate $C(\hat{s})$:

$$
\hat{a}^\tau = \arg\max_{\hat{a} \in A} \left( Q(\hat{s}^\tau, \hat{a}) + C(\hat{s}^\tau) P(\hat{s}^\tau, \hat{a}) \frac{\sqrt{N(\hat{s}^\tau)}}{1 + N(\hat{s}^\tau, \hat{a})} \right)
$$

With 800 simulations per move and nine hours of training (44 million games), AlphaZero playing white against Stockfish won 29.0%, drew 70.6% and lost 0.4%, evaluating about sixty thousand states per second to Stockfish's sixty million (PDF p. 319).

> **On deck.** The duel is not chess.
> Moves are simultaneous, and MCTS would step a model of the sea k times per decision; on a phone holding 60 fps, one policy forward pass is the affordable choice.
> Self-play carries over: both ships call `SetInput(throttle, steering)`, so one egocentric policy with ship type in the input can steer brig and sloop, and ψ is "swap own ship and enemy".
> The roles differ (about 17 hits sink the sloop, about 27 the brig, and the sloop turns at 30 degrees per second to the brig's 20), much as white and black differ.
> The risk is a captain trained only against itself.
> If its copies always answer a broadside with a broadside, it never sees a sloop that rams (the brig loses about 7%, the sloop 25%), hides behind an island, or never closes inside 90 m.
> Against a human it may hold a circle that worked against itself while the player does something else.
> Past versions in Π help; a population of styles helps more.

## Leagues

Population-based training generalises self-play to games with any number of agents and asymmetric roles (PDF p. 319 to 321).
It keeps one population $\Pi_i^k$ of policies per agent: initialise it (random policies, or scripted ones from domain knowledge), then each generation k evaluate every policy against the other populations and modify the populations (mutate, copy the better ones, add new ones).

### Policy space response oracles

PSRO (Lanctot et al. 2017) makes these steps game-theoretic (Algorithm 26, PDF p. 321 to 324).
In generation k it builds a meta-game $M^k$: a normal-form game whose actions are the policies in the populations and whose rewards are average returns from episodes played between them.
A meta-solver, such as a Nash solver from chapter 4, gives a distribution $\delta_i^k$ over each population.
An oracle then trains, with single-agent RL, a best response to the others' mixture:

$$
\pi_i' \in \arg\max_{\pi_i} \mathbb{E}_{\pi_{-i} \sim \delta_{-i}^k} \left[ U_i(\langle \pi_i, \pi_{-i} \rangle) \right]
$$

and adds it: $\Pi_i^{k+1} = \Pi_i^k \cup \{\pi_i'\}$.
The original method keeps every $\delta_i^k(\pi_i) > \epsilon$, so the mixture does not collapse onto a few policies.

![PSRO at generation k: (a) estimate the meta-game between the populations, (b) solve it for distributions over each population, (c) add a best response for each agent and fill in the new entries.](pdf:323:245,225,1160,1265)

With an exact Nash meta-solver and exact best responses, PSRO converges to a Nash equilibrium of the full game; it stops when every new best response is already in the populations (PDF p. 324 to 326).
In Rock-Paper-Scissors it adds all three actions before stopping at the uniform mix (table on PDF p. 326); in the Prisoner's Dilemma, starting from defect, it stops at once.
In practice both the meta-game and the best responses are approximate, the meta-game grows with the product of the population sizes, and solving it for Nash is costly (PDF p. 324).

### AlphaStar's league

AlphaStar (Vinyals et al. 2019) reached Grandmaster level in StarCraft II, above 99.8% of ranked players (PDF p. 327 to 330).
It first trains each policy by supervised learning on human matches; that alone placed it above 84% of players, and without human data performance dropped substantially.
It then trains in a league $\Pi^k$, choosing opponents by prioritised fictitious self-play (PFSP):

$$
\delta_i^k(\pi_i) \propto f(\mathrm{Pr}[\pi_i' \ \mathrm{wins\ against}\ \pi_i])
$$

with $f_{hard}(x) = (1 - x)^p$ to favour the hardest opponents, or $f_{var}(x) = x(1 - x)$ to favour opponents of similar strength.

| Agent type | Trained against | Added to league | Reset |
| ---------- | --------------- | --------------- | ----- |
| Main agent (1 per race) | 35% itself, 50% whole league by PFSP, 15% past main exploiters | every 2 × 10⁹ steps | never |
| Main exploiter (1 per race) | current main agents, and past ones by PFSP with $f_{var}$ | beats all main agents in 70% of games, or after 4 × 10⁹ steps | always |
| League exploiter (2 per race) | whole league by PFSP | beats the whole league in 70% of games, or after 2 × 10⁹ steps | with probability 0.25 |

The exploiters find holes; the main agents are what is evaluated.

> **On deck.** A league of pirate captains for the duel.
> Seed it with the scripted helms already in the game (the `CircleHelm` brig, a ship at anchor), as the book allows for initial populations.
> Main agent: the captain that ships.
> Its styles might include a broadsider holding 60 to 90 m off the beam, a rammer, a captain that draws the sloop under its fort's 120 m guns.
> A main exploiter, sailing the sloop, might find that the main captain loses to a sloop that hides behind islands.
> The meta-game is a small table of win rates between styles; PFSP with $f_{hard}$ keeps the main captain sailing against the styles it still loses to.
> Every frozen member is a policy of the same size, so the game could field several styles at the same cost on the phone.

## Watch questions

1. Two brigs hunt the sloop with a shared reward. Should they use parameter sharing, parameter sharing with an index, or experience sharing?
2. A self-play brig beats its own copies 50% of the time and a scripted `CircleHelm` brig 95% of the time. Does that show it will be a good opponent for the player?
3. Why does PSRO need all three actions in Rock-Paper-Scissors before it stops, and what does that suggest about the number of pirate styles a league needs?
4. In the duel the brig models the sloop's next steering input. Why does the model take only the brig's own observation history as input, and what does it learn from?
5. In a pirate league, what is a main exploiter for, and why is it not the captain that ships?
6. In shared experience actor-critic, why does a brig's policy loss weight the other brig's trajectories by a ratio of probabilities?

### Answers

1. If the best hunt has distinct roles (one on the beam, one cutting off), the agents are weakly but not strongly homogeneous, and plain sharing forces identical policies. Sharing with an index is the cheap first try; experience sharing (SEAC) allows different policies at more compute per step.
2. No. One opponent is itself, the other never adapts. A human reaches states neither produced. Evaluate against held-out styles, past versions and exploiters trained to beat it.
3. The equilibrium gives every action positive probability, so each must be in the populations before no best response is new. A duel whose good play mixes styles (broadside, ram, fort lure) needs all of them in the league.
4. The model must run while the brig acts, when all it has is its own observation history. It is trained by cross-entropy on the steering inputs the sloop actually took.
5. It is trained against the current main agents to find holes in them, for example a sloop that hides behind islands. The main agent is what is evaluated and shipped; the exploiters only expose where it loses.
6. The other brig's trajectory came from a different policy, and the update for this brig's policy needs data from the policy being updated. The ratio of the two policies' probabilities for the action taken corrects for that.
