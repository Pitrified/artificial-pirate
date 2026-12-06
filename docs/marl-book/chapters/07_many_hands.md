# 7. Many hands on the helm

This chapter puts the deep RL toolbox of chapter 6 to work with several learners at once: who may see what during training and on the phone, independent learners, actor-critics with a centralised critic, and value decomposition.
These are the methods for the squadron, two pirate brigs hunting the sloop for one shared reward.
The source is sections 9.1 to 9.5, PDF p. 248 to 295.

## Training and execution modes

Deep MARL methods differ in two questions: what information is used to *train* the policies, and what information a policy *conditions on* when it acts (PDF p. 249).

**Centralised training and execution.** Training and acting both use shared information, such as all agents' observation histories.
Central learning (chapter 5, PDF p. 124) is the example: one policy over the joint action space, fed the joint-observation history, sends an action to every agent.
The book gives three reasons it is often impractical: the agents' rewards must be folded into one reward, which is hard in general-sum games; the joint action space usually grows exponentially with the number of agents; and agents that are physically apart may not be able to talk to a central controller (PDF p. 249 to 250).

**Decentralised training and execution.** Each agent trains and acts on its own information only.
Independent learning is the example: other agents are part of a non-stationary environment.
It scales, but agents cannot use information about each other, training suffers from non-stationarity (chapter 5, PDF p. 131), and an agent cannot tell another agent's influence from the environment's randomness (PDF p. 250 to 251).

**Centralised training with decentralised execution (CTDE).** Training may use anything the simulator knows; each trained policy conditions only on its agent's own observation history.
The typical form is an actor-critic whose critic sees joint information; the critic is needed only for training, so the actor runs alone afterwards (PDF p. 251).

> **On deck.** Every ship runs in one process on one phone, so one network could call `SetInput` on both brigs.
> The joint action space rules it out at scale.
> Discretise each brig's helm to 3 throttle settings times 3 rudder settings, 9 actions; the squadron then has 9² = 81 joint actions, and a fleet of six ships has 9⁶ = 531,441.
> CTDE keeps one small actor per ship on the phone and leaves the joint view to the training run.

## Notation

The book uses the notation of chapter 6 with an agent index (PDF p. 251 to 252).
Agent i's policy is π(·; φᵢ), its value functions are V(·; θᵢ) and Q(·; θᵢ).
All methods are written for partial observability:
$h_i^t = (o_i^0, \ldots, o_i^t)$ is agent i's observation history, $h^t$ the joint-observation history, and $s^t$ the state when a method uses it.
The letter z stands for any centralised information available in training, such as the state or the joint history.
A recurrent network carries the history in its hidden state.

## Independent learning

Each agent runs a single-agent deep RL algorithm on its own observations, actions and rewards.
It is simple and, the book notes, often competitive (PDF p. 252 to 253).

### Independent DQN

In IDQN each agent has its own Q-network, target network and replay buffer $\mathcal{D}_i$, and minimises the DQN loss (PDF p. 253):

$$
\mathcal{L}(\theta_i) = \frac{1}{B} \sum_{(h_i^t, a_i^t, r_i^t, h_i^{t+1}) \in \mathcal{B}} \left( y_i^t - Q(h_i^t, a_i^t; \theta_i) \right)^2
$$

with the target

$$
y_i^t = r_i^t + \gamma \max_{a_i \in A_i} Q(h_i^{t+1}, a_i; \bar{\theta}_i)
$$

where $\bar{\theta}_i$ are the target network's parameters. Algorithm 17 on PDF p. 254 gives the loop.

The replay buffer is where multi-agent learning hurts.
A buffer assumes its old transitions still describe the world. With other agents learning, the same observation and action can lead to very different returns, depending on what the others now do.
The book's example is chess: agent 1 keeps replaying wins with an opening that agent 2 has since learned to punish, and so keeps playing it (PDF p. 254).
Remedies (PDF p. 254 to 255): a smaller buffer; importance weights built from the other agents' action probabilities at collection time (Foerster et al. 2017); hysteretic Q-learning, with a smaller learning rate for updates that lower a value; and leniency, which ignores such updates with a probability that decays in training.

> **On deck.** Two brigs train with IDQN against a scripted sloop.
> Early on, brig B wanders, so the sloop often escapes past it, and brig A's buffer fills with transitions in which chasing from astern earns nothing.
> Later B learns to cut across the sloop's bow; now a stern chase ends with the sloop turning into A's broadside arc, within 90 m and 20 degrees of the beam.
> A's buffer still holds the old transitions saying the chase is worthless, and they keep pulling its Q-values down until they are pushed out.

### Independent policy gradient

Each agent can also run REINFORCE, A2C or PPO alone, with the gradient (PDF p. 255)

$$
\nabla_{\phi_i} J(\phi_i) = \mathbb{E}_{\pi} \left[ u_i^t \nabla_{\phi_i} \log \pi(a_i^t | h_i^t; \phi_i) \right]
$$

where $u_i^t$ is agent i's return from step t.
These methods are on-policy: every update uses data from the current policies of all agents, so the stale-data problem is milder (PDF p. 255 to 256).
Independent A2C (IA2C) sums the advantage-weighted loss over agents and parallel environments (Algorithm 19, PDF p. 258); independent PPO needs nothing more.
On level-based foraging with about 5 × 10⁹ states, IA2C learned to collect all items (Figure 9.1, PDF p. 259).

## Multi-agent policy gradient

### The theorem

An agent's expected return depends on all agents' policies, so the policy gradient for agent i takes its expectation over all of them (PDF p. 260 to 261):

$$
\nabla_{\phi_i} J(\phi_i) \propto \mathbb{E} \left[ Q_i^{\pi}(\hat{h}, \langle a_i, a_{-i} \rangle) \nabla_{\phi_i} \log \pi_i(a_i | h_i = \sigma_i(\hat{h}); \phi_i) \right]
$$

with the expectation taken over

$$
\hat{h} \sim \mathrm{Pr}(\hat{h} | \pi), \quad a_i \sim \pi_i, \quad a_{-i} \sim \pi_{-i}
$$

Here ĥ is the full history (states, joint observations, joint rewards), σᵢ(ĥ) extracts agent i's observation history from it, and $a_{-i}$ is the actions of all agents but i.
The gradient flows only through agent i's own policy; the other agents enter through the value $Q_i^{\pi}$.
Methods differ in how they estimate that value. Independent A2C uses an advantage built from $h_i$ alone; CTDE methods add centralised information.

### Centralised critics

The actor must condition on $h_i^t$ alone, so that it can run without help.
The critic has no such constraint, since it is discarded after training.
The book calls a critic *centralised* if it conditions on anything beyond the agent's own observation and action history (PDF p. 261).
With centralised information $z^t$, the critic's loss becomes (PDF p. 262):

$$
\mathcal{L}(\theta_i) = \left( y_i - V(h_i^t, z^t; \theta_i) \right)^2 \quad \mathrm{with} \quad y_i = r_i^t + \gamma V(h_i^{t+1}, z^{t+1}; \theta_i)
$$

![Figure 9.2 of the book: a centralised critic for agent i takes its own history and the centralised information, and outputs one value.](pdf:262:290,215,1110,535)

What should the critic see? Lyu et al. (2023), as the book reports (PDF p. 262 to 264), give two rules.
First, it must see the actor's own input $h_i^t$; with less information than the actor it is biased. A critic on the last observation alone, V(oᵗ), must average histories that end in the same observation but lead to different returns.
Second, in theory any further information only adds variance to the gradient.
In practice it often helps: critics do not converge to true values anyway, and extra inputs can help agents escape a local optimum (Lowe et al. 2017; Papoudakis et al. 2021).
The book recommends the agent's own history plus the state history, $z^t = (s^0, \ldots, s^t)$ (PDF p. 264).
Centralised A2C (Algorithm 20, PDF p. 263) is IA2C with this critic; in the speaker-listener game it beats IA2C (Figure 9.3, PDF p. 264).

For the squadron, a split of brig A's inputs could be:

| Input | A's actor, on the phone | Critic, training only |
| ----- | ----------------------- | --------------------- |
| A's speed, heading, hull health, reload timers | yes | yes |
| the sloop's range, bearing, heading, speed relative to A | yes | yes |
| brig B's position relative to A | a design choice | yes |
| B's hull health and reload timers | no | yes |
| the sloop's hull health and reload timers | no | yes |
| A's own history $h_A$, through a recurrent layer | yes | yes, as Lyu et al. require |

> **On deck.** The critic reads the simulator's state, so it knows that B's starboard battery fires in 0.5 s, which A cannot see; it can explain a return that A's own view cannot.
> Only the actor ships to the phone, where a small network costs almost nothing per frame.

### Action-value critics and counterfactuals

A critic can also take the actions of all agents, $Q(h_i^t, z^t, a^t; \theta_i)$, trained with a Sarsa-like target on the next joint action. The gradient becomes (PDF p. 265):

$$
\nabla_{\phi_i} J(\phi_i) = \mathbb{E}_{a^t \sim \pi} \left[ Q(h_i^t, z^t, \langle a_i^t, a_{-i}^t \rangle; \theta_i) \nabla_{\phi_i} \log \pi_i(a_i^t | h_i^t; \phi_i) \right]
$$

Two details (PDF p. 266). The critic is trained on-policy, without a replay buffer and without DQN's max, because the theorem needs the value of the *current* policies.
And the network does not output one value per joint action, which would grow exponentially; it takes $a_{-i}$ as input and outputs one value per action of agent i (Figure 9.4).

The point of action inputs is credit assignment (chapter 5, PDF p. 135).
A *difference reward* compares the reward received with the reward agent i would have received had it taken a default action $\tilde{a}_i$, all else equal (PDF p. 267):

$$
d_i = \mathcal{R}_i(s, \langle a_i, a_{-i} \rangle) - \mathcal{R}_i(s, \langle \tilde{a}_i, a_{-i} \rangle)
$$

There is no clear choice of default action, so the *aristocrat utility* subtracts the expected reward under agent i's own policy instead.
COMA (Foerster, Farquhar, et al. 2018) builds this from the centralised action-value critic as a counterfactual baseline (PDF p. 268):

$$
\mathit{Adv}_i(h_i, z, a) = Q(h_i, z, a; \theta) - b_i(h_i, z, a_{-i})
$$

where $b_i$ is the counterfactual baseline (the book writes it inline and labels it under the formula):

$$
b_i(h_i, z, a_{-i}) = \sum_{a'_i \in A_i} \pi(a'_i | h_i; \phi_i) Q(h_i, z, \langle a'_i, a_{-i} \rangle; \theta)
$$

The others' actions stay fixed; only agent i's own action is swapped out and averaged over.
With the critic of Figure 9.4, one forward pass gives all the terms of the sum.
The baseline does not change the expected gradient. In practice, the book reports, COMA suffers from a high-variance baseline and inconsistent value estimates, and trains unstably (PDF p. 268).

> **On deck.** Brig A has the sloop on its starboard beam at 60 m; brig B turns across the sloop's bow.
> The sloop turns away from B, into A's arc, and A's battery fires 9 guns, 0.12 s apart. Five balls hit, each taking 0.06 of the sloop's hull.
> The shared reward of +0.30 reaches both brigs about a second later.
> A fired, but B's turn sent the sloop into A's arc. With one shared number, an independent learner on B may credit whatever rudder it happened to hold.
> COMA asks, for each brig, with the other's order fixed: how much better was my order than my policy's average? If holding course would have let the sloop escape, B's turn earns a positive advantage though B never fired.

### Two names outside the book

Two algorithms you will meet in libraries are not described in the book.
MAPPO is the centralised-critic recipe above applied to PPO instead of A2C; the book only says PPO extends the same way A2C does (PDF p. 256).
MADDPG comes from Lowe et al. (2017), the paper the book cites for the multi-agent policy gradient and centralised critics; it pairs centralised action-value critics with deterministic actors for continuous actions.
Treat these two lines as pointers, not summary.
Within the book, a policy-gradient actor handles continuous actions by outputting, for example, a Gaussian (PDF p. 224 to 225), so independent and centralised A2C or PPO with a V critic apply to `SetInput(throttle, steering)` directly.
The action-value critics above, COMA and the value-based methods below sum or maximise over a finite action set.

### Pareto actor-critic

In no-conflict games, where all agents prefer the same outcome, learners tend to settle on the safer equilibrium, such as (B, B) in the Stag Hunt.
Pareto-AC (Christianos, Papoudakis, and Albrecht 2023) trains each agent as if the others played the best response for it, taken by a max over their actions in the centralised action-value critic, and so tends to reach the Pareto-optimal equilibrium. That max scales badly with the number of agents (PDF p. 268 to 271).

## Value decomposition

Section 9.5 (PDF p. 271 to 295) handles common-reward games without a separate actor.
The goal is a centralised action-value function $Q(h, z, a; \theta)$ over the shared reward that is cheap to learn and lets each agent choose its action alone.
Each agent gets a *utility* $Q(h_i, a_i; \theta_i)$ on its own history and action. It is called a utility, not a value, because it is not trained to predict agent i's return: all utilities are trained together so that their combination predicts the team's (PDF p. 273).

### Individual-global-max

The greedy actions of the two sides are (PDF p. 274)

$$
A^*(h, z; \theta) = \arg\max_{a \in A} Q(h, z, a; \theta)
$$

$$
A_i^*(h_i; \theta_i) = \arg\max_{a_i \in A_i} Q(h_i, a_i; \theta_i)
$$

and the decomposition has the IGM property if, for every history,

$$
\forall a = (a_1, \ldots, a_n) \in A : a \in A^*(h, z; \theta) \Leftrightarrow \forall i \in I : a_i \in A_i^*(h_i; \theta_i)
$$

IGM gives two things. Each agent acting greedily on its own utility produces the greedy joint action, so execution is decentralised.
And the max over joint actions in the training target is computed agent by agent, so it is cheap.
The utilities also estimate each agent's contribution to the common reward, another handle on credit assignment (PDF p. 274 to 275).
Under partial observability no decomposition may satisfy IGM: an agent's own history may not tell apart joint histories with different values (PDF p. 275).

### VDN: a sum

Value decomposition networks (Sunehag et al. 2018) assume the common reward splits into a sum of per-agent parts, which gives (PDF p. 275)

$$
Q(h^t, z^t, a^t; \theta) = \sum_{i \in I} Q(h_i^t, a_i^t; \theta_i)
$$

A sum satisfies IGM; the proof is on PDF p. 275 to 277.
VDN trains with the DQN loss on this sum, from one shared replay buffer, using only the shared reward. The max in the target splits as (PDF p. 277)

$$
\max_{a \in A} Q(h^{t+1}, a; \bar{\theta}) = \sum_{i \in I} \max_{a_i \in A_i} Q(h_i^{t+1}, a_i; \bar{\theta}_i)
$$

Algorithm 21 (PDF p. 278) is IDQN with this joint loss.

### QMIX: a monotonic mixer

A sum cannot express contributions that interact. QMIX (Rashid et al. 2018) only requires that raising any agent's utility never lowers the team value (PDF p. 278 to 279):

$$
\forall i \in I, \forall a \in A : \frac{\partial Q(h, z, a; \theta)}{\partial Q(h_i, a_i; \theta_i)} > 0
$$

The utilities are combined by a mixing network:

$$
Q(h, z, a; \theta) = f_{\mathrm{mix}}(Q(h_1, a_1; \theta_1), \ldots, Q(h_n, a_n; \theta_n); \theta_{\mathrm{mix}})
$$

The mixer's weights must be positive, its biases need not be.
A hypernetwork reads the centralised information z and outputs $\theta_{\mathrm{mix}}$, with an absolute value on the weights (PDF p. 282), so the replay buffer stores $z^t$ too.
Strict monotonicity is needed for both directions of IGM (footnote 9, PDF p. 281).
Every sum is monotonic, so QMIX represents everything VDN does and more.

![Figure 9.8 of the book: VDN sums the agents' utilities; QMIX mixes them with a network whose weights come from a hypernetwork fed with z.](pdf:279:195,230,1215,685)

### What the experiments show

On small matrix games (PDF p. 284 to 290), both methods learn a linear game exactly.
On a game paying +10 for (B, B) and 0 elsewhere, QMIX learns the true values; VDN does not, though it still picks (B, B).
Those wrong values matter one step earlier: in a two-step game, VDN steers to the linear game and earns +9, where QMIX earns +10.
On the Climbing game, whose best joint action pays +11 but -30 if one agent deviates, VDN converges to +5 and QMIX to +6.
On level-based foraging with a shared reward, QMIX beat VDN, which beat IDQN (Figure 9.16, PDF p. 289).

### Beyond monotonic

QTRAN (Son et al. 2019) learns an unrestricted centralised Q beside the summed utilities and a correction term, with penalty losses toward conditions necessary and sufficient for IGM (PDF p. 290 to 293). It solves all three matrix games, but the joint Q is hard to learn with many agents, and IGM holds only at convergence (PDF p. 294).
Weighted QMIX (Rashid et al. 2020) weights the loss toward potentially optimal joint actions.
QPLEX (Wang et al. 2021) keeps an advantage-based IGM throughout training.
FACMAC (Peng et al. 2021) uses a mixer, not necessarily monotonic, as the critic of an actor-critic (PDF p. 294 to 295).

> **On deck.** Give each brig the 9 discretised helm orders and a utility network; train QMIX with z = the full state of both brigs and the sloop.
> Suppose the best plan is a pincer: A takes the sloop's port side while B takes its starboard side, so whichever way it turns it meets a broadside.
> If both brigs pick the same side, they can collide, and ramming costs both of them hull.
> The value of A's choice then flips sign with B's choice, the same pattern as the Climbing game's -30 next to +11.
> A's utility sees only A's own history and order, so no monotonic mix of utilities can represent it; as in the Climbing game, QMIX may settle on a safe joint plan, such as both brigs trailing the sloop.
> Two ways out: an actor-critic with a centralised critic, which needs no IGM, or QTRAN-style methods, at the cost of a joint Q.

## The methods in one table

| Method | Training and execution | Action space | Reward setting |
| ------ | ---------------------- | ------------ | -------------- |
| Central learning | centralised, centralised | discrete, joint | one reward for all |
| IDQN | decentralised, decentralised | discrete | any |
| Independent A2C or PPO | decentralised, decentralised | discrete or continuous | any |
| Centralised A2C or PPO, V critic | CTDE | discrete or continuous | any |
| Centralised action-value critic | CTDE | discrete, one output per own action | any |
| COMA | CTDE | discrete | common reward |
| Pareto-AC | CTDE | discrete | no-conflict games |
| VDN, QMIX | CTDE | discrete | common reward |
| QTRAN, weighted QMIX, QPLEX | CTDE | discrete | common reward |
| MADDPG, not in the book | CTDE | continuous | any |

"Any" means each agent learns its own value from its own reward rᵢ; COMA and value decomposition are built for one shared reward.

## Watch questions

1. The squadron is trained with a centralised critic that sees the sloop's reload timers. After training, the human player's sloop on the phone behaves differently from the scripted one used in training. Does the critic's extra information make the shipped actors worse?
2. Why can VDN pick the right action in the monotonic game while learning wrong values, and why does that still cost it in the two-step game?
3. You keep the continuous `SetInput` helm and want centralised training. Which methods in the table remain?
4. Brig A learns by IDQN while brig B is still learning. Why does A's replay buffer cause more trouble than it would against a scripted ship, and what is one remedy?
5. When COMA computes the counterfactual baseline for brig B, which actions are held fixed and which is varied?
6. What does the IGM property let each brig do at execution time, and what else does it make cheap in training?

### Answers

1. No: the actors never see the critic's inputs, and the critic is not shipped. The risk is the usual one of a training opponent unlike the real one; the critic's inputs only shaped the gradient during training.
2. Greedy action choice needs only the order of values to be right, and VDN keeps (B, B) on top. The two-step game compares a value across two different games, so VDN's underestimate of the +10 game makes it choose the +9 one.
3. The actor-critic methods: centralised A2C or PPO with a V critic, and, outside the book, MADDPG. The value-based methods need a discretised helm.
4. The buffer assumes its old transitions still describe the world. While B changes, the same observation and action of A lead to different returns, so old transitions mislead A's Q-values. Remedies: a smaller buffer, importance weights from B's action probabilities, hysteretic Q-learning, or leniency.
5. A's action (every other agent's action) is held fixed. B's own action is swapped for each of its possible actions and averaged under B's policy, so the advantage says how much better B's order was than its policy's average, given what A did.
6. Each brig can act greedily on its own utility and the result is the greedy joint action, so no brig needs the other's information when acting. It also lets the max over joint actions in the training target be computed brig by brig.
