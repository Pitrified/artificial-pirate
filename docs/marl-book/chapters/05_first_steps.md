# 5. First steps in MARL

This chapter turns game models and solution concepts into learning.
It defines what a multi-agent learner produces and what "converges" can mean, tries the two obvious shortcuts, names the four problems that make MARL its own field, and surveys the classic tabular algorithms built against them.
Every pirate captain you train inherits these problems.

## The learning process

The book frames learning in four parts (PDF p. 119 to 121).
The **game model** is one of chapter 3's: normal-form, repeated, stochastic or partially observable stochastic game (POSG).
The **data** are z histories, one per episode.
The **learning algorithm** $\mathbb{L}$ maps the data and the current joint policy to the next one:

$$
\pi^{z+1} = \mathbb{L}(\mathcal{D}^z, \pi^z)
$$

The **learning goal** is a joint policy π* that satisfies a chosen solution concept, such as Nash equilibrium.

The game model fixes what policies condition on: nothing in a non-repeated normal-form game, the state in a stochastic game, the agent's own observation history in a POSG.
The data may hold more than the policies see: a trainer can read every agent's observations while each policy reads only its own (centralised training, chapter 7).

## What converges means

The standard criterion is that the joint policy reaches a solution as data grows without bound:

$$
\lim_{z \to \infty} \pi^z = \pi^*
$$

It means *a* solution: games often have several.
Weaker criteria (PDF p. 121 to 123):

- **Expected return**: $\lim_{z \to \infty} U_i(\pi^z) = U_i(\pi^*)$ for every agent i; the policies need not match.
- **Empirical distribution**: $\lim_{z \to \infty} \bar{\pi}^z = \pi^*$, where $\bar{\pi}^z$ is the average of the policies played so far, equivalently the frequency of the joint actions taken.
- **Empirical distribution to a set of solutions**: $\bar{\pi}^z$ eventually stays within any ε of *some* solution, but may wander inside the set.
- **Average return**: the average of $U_i(\pi^e)$ over past episodes converges to $U_i(\pi^*)$.

Fictitious play learns deterministic policies, so it cannot play the uniform equilibrium of Rock-Paper-Scissors, but its empirical distribution can converge to it.
Gradient ascent may orbit forever while its average reward converges.
Regret matching jumps around while its empirical distribution approaches a set of correlated equilibria.
None says how good $\pi^z$ is at a finite z.

In a complex game nobody checks these properties; you plot learning curves of $U_i(\pi^z)$, and the book warns that returns can flatten while the joint policy meets none of the criteria (PDF p. 123).

> **On deck.** Train the duel, brig against sloop, and the brig's average return may settle. That proves nothing: the two captains could be cycling through three tactics, each ahead in turn. Freeze both policies and train a fresh sloop captain against the frozen brig. If it sinks the brig far more often than the trained sloop did, the brig was never near an equilibrium; it was only ahead in the cycle.

## Two single-agent reductions

The simplest way to use RL with many agents is to pretend there is one (PDF p. 124 to 130).

### Central learning

Central learning trains one policy $\pi_c$ over the joint action space $A = A_1 \times \ldots \times A_n$.
Central Q-learning (CQL) is Q-learning on joint actions, with the agents' rewards first turned into one scalar r:

$$
Q(s^t, a^t) \leftarrow Q(s^t, a^t) + \alpha \left[ r^t + \gamma \max_{a'} Q(s^{t+1}, a') - Q(s^t, a^t) \right]
$$

It avoids the multi-agent forms of non-stationarity and credit assignment, and has three limits.
The scalar reward: with a common reward, $r = r_i$ works and an optimal central policy is a Pareto-optimal correlated equilibrium; in zero-sum and general-sum games there may be no scalarisation that yields an equilibrium.
The action space: three agents with six actions give 6³ = 216 joint actions.
The controller: the agents may be unable to communicate with one.
In a fully observed stochastic game an optimal central policy can be deterministic, so each agent can run a copy and take its own part; in a POSG it may not split.

### Independent learning

In independent learning (IL) each agent runs its own single-agent algorithm and treats the others as part of the environment.
Independent Q-learning (IQL) is Q-learning per agent:

$$
Q_i(s^t, a_i^t) \leftarrow Q_i(s^t, a_i^t) + \alpha \left[ r_i^t + \gamma \max_{a_i'} Q_i(s^{t+1}, a_i') - Q_i(s^t, a_i^t) \right]
$$

It scales with each agent's own action set, needs no scalar reward and yields local policies.
The price: the others' policies become part of what agent i sees as the transition function,

$$
\mathcal{T}_i(s^{t+1} \mid s^t, a_i^t) \propto \sum_{a_{-i} \in A_{-i}} \mathcal{T}(s^{t+1} \mid s^t, \langle a_i^t, a_{-i} \rangle) \prod_{j \neq i} \pi_j(a_j \mid s^t)
$$

so as the $\pi_j$ learn, $\mathcal{T}_i$ drifts and IQL may never converge.
An idealised analysis of IQL in two-agent, two-action games (Wunder, Littman and Babes 2010; PDF p. 128):

| Game class | 1a | 1b | 2a | 2b | 3a | 3b |
| --- | --- | --- | --- | --- | --- | --- |
| Deterministic Nash equilibria | 0 | 0 | 2 | 2 | 1 | 1 |
| Probabilistic Nash equilibria | 1 | 1 | 1 | 1 | 0 | 0 |
| Dominant action | no | no | no | no | yes | yes |
| IQL converges | yes | no | yes | sometimes | yes | sometimes |

Independent learners remain strong baselines: Papoudakis et al. (2021) found them often competitive with state-of-the-art methods.
In the book's level-based foraging test (PDF p. 128 to 130) IQL learns faster than CQL, because each IQL agent explores 6 actions per state against CQL's 36; both end at the optimal joint policy.

> **On deck.** The squadron suits central learning: both brigs run in one game process, and one controller can see every ship and steer both through `SetInput`. The cost is the action space. If a tabular learner splits each brig's controls into 3 throttle and 5 rudder settings, one brig has 15 actions, the squadron 225, a fleet of six 15⁶, about 11.4 million. The scalar reward is easy, since the squadron shares one. For the zero-sum duel the obvious choice fails: the sum of rewards is always zero.

## The four challenges

### Non-stationarity

A process is stationary if its dynamics do not change over time.
Single-agent RL is already non-stationary: the policy changes as it learns, so TD targets move, the "moving target problem".
With several learners the environment itself moves, through $\mathcal{T}_i$ above, and is no longer Markov from each agent's view (PDF p. 131 to 133).
The usual step-size conditions of TD learning no longer guarantee convergence; known guarantees cover narrow cases, such as IGA and WoLF-IGA in two-agent, two-action games.

![Two WoLF-PHC agents learning Rock-Paper-Scissors: each policy spirals as it adapts to the other, then settles at the uniform Nash equilibrium (star). The dashed diagonal separates the two agents' probability simplexes. Book Figure 5.5, PDF p. 132.](pdf:132:315,225,1075,955)

> **On deck.** Train both duel captains with IQL. The brig learns to hold the sloop within 20 degrees of its beam and inside 90 m, where its 9-gun broadside fires. The sloop learns to sit off the brig's bow or stern, where a brig has no guns. The brig learns to slow down and turn hard to swing a broadside on, even though the sloop turns at 30 degrees per second against its 20. The sloop's values for "hold off the bow" are now wrong, and it learns again. Each Q-table chases a target the other keeps moving.

### Equilibrium selection

With several equilibria of different payoffs, the agents must reach the same one (PDF p. 133 to 135).
In Stag Hunt, both hunting stag pays 4 each, both hunting hare 2 each, a lone stag hunter 0 against the hare hunter's 3.
(S,S) is reward-dominant; (H,H) is risk-dominant, since H guarantees at least 2.
Early in learning, against near-random partners, H looks better, and IQL can be drawn into a loop towards (H,H).
Remedies: refine the solution set with Pareto optimality or welfare, exploit the unique minimax value of zero-sum games, model the other agents, or communicate.

> **On deck.** The squadron faces a Stag Hunt. A pincer, one brig on each side so the sloop cannot turn away from both broadsides, pays only if both commit; a brig that commits alone has sailed to the far side while the sloop slips out the open one. Shadowing from astern pays a little whatever the partner does. Two independent learners exploring at random will mostly meet failed pincers early and can settle on shadowing: a safe, slow squadron.

### Multi-agent credit assignment

Temporal credit assignment asks which past actions earned a reward; multi-agent credit assignment asks *whose* (PDF p. 135 to 137).
With a common reward an agent can be reinforced for actions that contributed nothing.
Joint-action values help: if agent 1's rock beats scissors once and loses to paper once, a value over its own action averages to 0, while a joint-action value separates (R,S) from (R,P).
Difference rewards ask "what if agent j had done a default action instead?", but a sensible default is often unclear.
Value decomposition, chapter 7 of this guide, learns each agent's share of a common value.

> **On deck.** Give the squadron a shared reward for every ball that hits the sloop. Brig A lands 12 of the 17 hits that sink it; brig B sits 150 m off and lands none, yet collects the reward for each of A's hits, so its "stay at 150 m" values rise. Time compounds it: a ball flies about 1.5 s to 90 m and the battery reloads for 5 s, so the helm order that set up a volley came several steps before the reward.

### Scaling to many agents

The joint action space is a product (PDF p. 137 to 138):

$$
|A| = |A_1| \cdot \ldots \cdot |A_n|
$$

Going from three to five foraging agents takes 216 joint actions to 7,776, and with agent positions in the state the state space grows exponentially too.
Joint-action methods pay in table size and data; independent learners in more non-stationarity and harder credit assignment.
Chapters 6 and 7 of this guide answer with function approximation.

> **On deck.** The fleet, say two brigs, a frigate and the giant, at 15 actions each has 50,625 joint actions, and each ship's position, heading, speed and health enter the state. A fort adds no actions: it is scripted, so to the learners it is part of the environment, a fixed 120 m zone where the sloop takes fire.

The book closes chapter 5 on self-play and mixed-play (PDF p. 138 to 141); chapter 8 of this guide returns to self-play.

## Foundational algorithms

Chapter 6 of the book introduces four families that model the interaction explicitly (PDF p. 144 to 187).
They are tabular and mostly analysed in small matrix games.
The pirate game's state is continuous and its actions are two real numbers, so none of these will steer a brig as written.
Read them for the ideas the deep methods reuse.

### Value iteration for games

Shapley (1953) gave value iteration for two-agent zero-sum stochastic games (PDF p. 145 to 147).
For each state and agent, build a matrix over joint actions:

$$
M_{s,i}(a) \leftarrow \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \left[ \mathcal{R}_i(s, a, s') + \gamma V_i(s') \right]
$$

Then replace MDP value iteration's max with the minimax value of that matrix game, a linear program:

$$
V_i(s) \leftarrow \mathit{Value}_i(M_{s,1}, \ldots, M_{s,n})
$$

The update is a contraction and converges to the unique minimax values.
It needs the model $\mathcal{T}$ and $\mathcal{R}_i$, which a learner lacks.

### Joint-action learning

Joint-action learning with game theory (JAL-GT) does the same from samples (PDF p. 147 to 156).
The learner keeps joint-action values $Q_j(s, a)$ for *every* agent j, observes all actions and rewards, and treats the values in a state as a normal-form game $\Gamma_s$.
It acts by solving $\Gamma_s$ and sampling its own action, and bootstraps on the value of the next state's game:

$$
Q_j(s^t, a^t) \leftarrow Q_j(s^t, a^t) + \alpha \left[ r_j^t + \gamma \mathit{Value}_j(\Gamma_{s^{t+1}}) - Q_j(s^t, a^t) \right]
$$

$$
\mathit{Value}_i(\Gamma_{s'}) = \sum_{a \in A} \Gamma_{s',i}(a) \, \pi^*_{s'}(a)
$$

The variants differ in how they solve $\Gamma_s$:

| Algorithm | Solves $\Gamma_s$ with | Games | Convergence, per the book |
| --- | --- | --- | --- |
| Minimax-Q (Littman 1994) | minimax, a linear program | two-agent zero-sum | the unique minimax value, with infinite exploration and the usual learning rates |
| Nash-Q (Hu and Wellman 2003) | a Nash equilibrium | general-sum, n agents | only if every $\Gamma_s$ met has a global optimum, or every one a saddle point |
| Correlated-Q (Greenwald and Hall 2003) | a correlated equilibrium, a linear program, plus a selection rule such as maximum total reward | general-sum, n agents | no known conditions |

Littman's grid soccer compares minimax-Q with IQL (PDF p. 151):

| Opponent | Minimax-Q, % won | IQL, % won |
| --- | --- | --- |
| Random | 99.3 | 99.5 |
| Hand-built | 53.7 | 76.3 |
| Optimal, trained against the fixed policy | 37.5 | 0 |

IQL exploited the hand-built opponent, but its deterministic policy lost every game to an opponent trained against it.
Minimax-Q won 53.7% against the hand-built opponent, close to the theoretical 50%, and 37.5% against its optimal opponent, which the book puts down to incomplete training.
A hard limit: in some turn-taking games the only stationary equilibrium is probabilistic, and joint-action values cannot encode it (NoSDE games, PDF p. 154 to 156).

> **On deck.** A game is a friendly place for JAL-GT: in training, the simulation knows both captains' `SetInput` and both rewards at every step. A minimax policy for the duel, if one could be learned at this scale, would be hard for a skilled player to exploit, and would also not punish a beginner's habits. Which the game wants is a design question, not an RL one.

### Agent modelling

Equilibrium methods assume how the others *should* play; agent modelling learns how they *do* play and best-responds (PDF p. 156 to 169).

**Fictitious play** (Brown 1951; Robinson 1951), for normal-form games, models each other agent by its action frequencies,

$$
\hat{\pi}_j(a_j) = \dfrac{C(a_j)}{\sum_{a_j' \in A_j} C(a_j')}
$$

and plays a best-response *action* against the models:

$$
\mathrm{BR}_i(\hat{\pi}_{-i}) = \arg\max_{a_i \in A_i} \; \sum_{a_{-i} \in A_{-i}} \mathcal{R}_i(\langle a_i, a_{-i} \rangle) \prod_{j \neq i} \hat{\pi}_j(a_j)
$$

If the actions converge, they form a Nash equilibrium; if the empirical distributions converge, they converge to one, as they do in two-agent zero-sum games (figure on PDF p. 158).

**Joint-action learning with agent modelling** (JAL-AM) extends this to stochastic games.
Agent i learns its own joint-action values $Q_i$ and state-conditioned counts $\hat{\pi}_j(a_j \mid s)$, and values its actions by averaging over the models:

$$
AV_i(s, a_i) = \sum_{a_{-i} \in A_{-i}} Q_i(s, \langle a_i, a_{-i} \rangle) \prod_{j \neq i} \hat{\pi}_j(a_j \mid s)
$$

It acts greedily on $AV_i$ and bootstraps on its maximum in the next state; unlike JAL-GT it needs only its own reward.
In the foraging task it reached the optimal policy after about 500,000 steps against IQL's 600,000 (PDF p. 162).
**Bayesian** modelling keeps a belief over candidate models and values actions for what they reveal (PDF p. 163 to 169).

> **On deck.** Against the `CircleHelm` brig, which sails a fixed circle, a count-based model converges exactly. Against the player it will not, since people learn too. The book suggests counting only recent actions, say the last ten in each state; a brig that learns "the player turns away inside 60 m" can put its broadside where the sloop will be.

### Policy-based learning

Methods that act greedily on values cannot play mixed equilibria; policy-based methods adjust probabilities directly (PDF p. 169 to 180).

**Infinitesimal gradient ascent** (IGA; Singh, Kearns and Mansour 2000) works in two-agent, two-action games.
Agent i plays its first action with probability α, agent j with β, and each climbs its expected reward with step κ:

$$
\alpha^{k+1} = \alpha^k + \kappa \dfrac{\partial U_i(\alpha^k, \beta^k)}{\partial \alpha^k}
$$

$$
\dfrac{\partial U_i(\alpha, \beta)}{\partial \alpha} = \beta u + (r_{1,2} - r_{2,2})
$$

with $u = r_{1,1} - r_{1,2} - r_{2,1} + r_{2,2}$ from agent i's reward matrix.
As κ → 0 the joint policy may orbit an ellipse forever; if it converges, it is a Nash equilibrium, and if it orbits, the average reward still converges to an equilibrium's (PDF p. 171 to 173).

**Win or learn fast** (WoLF; Bowling and Veloso 2002) learns slowly when winning and fast when losing:

$$
\alpha^{k+1} = \alpha^k + l_i^k \kappa \dfrac{\partial U_i(\alpha^k, \beta^k)}{\partial \alpha^k}
$$

with $l_i^k = l_{\min}$ if $U_i(\alpha^k, \beta^k) > U_i(\alpha^e, \beta^k)$ for an equilibrium policy $\alpha^e$, else $l_{\max}$.
The orbit tightens in each quadrant, and WoLF-IGA converges to a Nash equilibrium in every two-agent, two-action game.

**WoLF-PHC** needs neither the reward matrix nor the other's policy.
It runs Q-learning on its own actions, moves probability mass step by step towards the greedy action, and calls itself winning when its current policy scores higher on its Q-values than its running average policy, which stands in for the unknown equilibrium:

$$
\bar{\pi}_i(a_i \mid s^t) \leftarrow \bar{\pi}_i(a_i \mid s^t) + \dfrac{1}{C(s^t)} \left( \pi_i(a_i \mid s^t) - \bar{\pi}_i(a_i \mid s^t) \right)
$$

It applies to general-sum stochastic games with any number of agents; the spiral figure above is WoLF-PHC.

> **On deck.** The soccer table shows why a captain should randomise: an opponent trained against a deterministic policy can exploit it. A brig that always turns to port to present its starboard battery teaches the player where to stand; turning to port with probability 0.6 makes the habit harder to read. WoLF's idea is worth keeping for the duel: slow the updates of whichever captain is ahead.

### No-regret learning

No-regret learners favour actions they regret not having played (PDF p. 180 to 185).
Agent i's unconditional regret for action $a_i$ compares what it would have earned against the joint actions actually played:

$$
\mathit{Regret}_i^z(a_i) = \sum_{e=1}^{z} \left[ \mathcal{R}_i(\langle a_i, a_{-i}^e \rangle) - \mathcal{R}_i(a^e) \right]
$$

**Regret matching** (Hart and Mas-Colell 2000) plays each action in proportion to its positive average regret $\bar{R}_i^z(a_i) = \mathit{Regret}_i^z(a_i) / z$:

$$
\pi_i^{z+1}(a_i) = \dfrac{[\bar{R}_i^z(a_i)]_+}{\sum_{a_i' \in A_i} [\bar{R}_i^z(a_i')]_+}
$$

where $[x]_+ = \max(x, 0)$; a conditional variant uses the regret for having played $a_i'$ instead of $a_i$.
Average regrets shrink like 1/√z whatever the others do, and the empirical distribution approaches the set of coarse correlated equilibria (unconditional) or correlated equilibria (conditional).
The policies themselves need not settle.

![Unconditional regret matching in Rock-Paper-Scissors: (a) the policies jump across the simplexes for 10,000 episodes; (b) their empirical distributions converge to the uniform equilibrium. Book Figure 6.14, PDF p. 184.](pdf:184:185,225,1215,755)

> **On deck.** Regret matching suits a choice made once per fight. Let the duel brig pick one of three plans: close to 40 m and trade broadsides, stand off near 90 m, or lure the sloop under a fort's 120 m guns. The regret for "lure" needs what luring would have earned against what the player actually did. A matrix game gives that for free; a sailing game does not, and you would have to estimate it.

## Watch questions

1. Your two IQL duel captains give a flat return curve. Why does that not show an equilibrium, and what test would?
2. Why does central learning sidestep non-stationarity and credit assignment for the squadron, and what does it cost?
3. Minimax-Q and WoLF-PHC could both play the duel. Which can end with a mixed policy, and which must observe the sloop's actions?
4. The pincer pays more than shadowing, yet two independent squadron learners can settle on shadowing. Why?
5. With a shared reward for every hit, brig B sits at 150 m and lands none, yet its value for staying there rises. Why, and what question does a difference reward ask to repair it?
6. A regret-matching duel brig changes the plan it plays from one fight to the next. Is that a sign that it has failed to learn?

### Answers

1. Returns can flatten while the policies cycle, or match a solution's returns without the policies matching. Freeze both and train a fresh best response against each; a large gain means no equilibrium.
2. One learner sees the joint action, so no other learner moves its environment, and joint-action values say which combination of helm orders earned the reward. It costs a product action space (225 with 15 actions per brig), a single controller and a scalar reward, which the shared squadron reward supplies.
3. Both can play mixed policies: minimax-Q samples from each state game's minimax solution, WoLF-PHC learns probabilities directly. Only minimax-Q needs the sloop's actions, for its joint-action values.
4. It is a Stag Hunt: the pincer pays only if both commit, while shadowing pays a little whatever the partner does. Early on, against near-random partners, pincers mostly fail and shadowing looks better, so independent Q-learners can be drawn towards it.
5. B collects the reward for each of A's hits, so it is reinforced for actions that contributed nothing. A difference reward asks what would have happened had B done a default action instead; the difficulty is that a sensible default is often unclear.
6. No. Regret matching's policies need not settle; its average regret shrinks like $1/\sqrt{z}$ and the empirical distribution of the joint actions played approaches the set of coarse correlated equilibria.
