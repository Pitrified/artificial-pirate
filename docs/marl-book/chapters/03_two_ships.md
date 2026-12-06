# 3. Two ships: games

Chapters 1 and 2 gave one ship a captain on a sea where nothing else learns.
This chapter puts a second learner on the water and gives the book's models for it: games, from one exchange of broadsides to a squadron that cannot see past an island.
Every later algorithm is stated in this notation.

## Many ships, one sea

A multi-agent system is an environment plus several decision-making agents, each with goals, actions and observations (PDF p. 31 to 32).
The agents act at the same time; their actions together form the *joint action* $a = (a_1, ..., a_n)$, which changes the state.
Each agent then gets its own reward and its own observation, and the loop repeats until a terminal state or a time limit ends the episode.

![The MARL loop: n agents, one environment, a joint action](pdf:35:260,225,1140,710)

Goals may be shared (*fully cooperative*), opposed (*competitive*, like chess with +1 and -1), or anything in between.

The book's MARL learns policies for *several* agents.
Learning one policy against scripted ships is single-agent RL in a multi-agent system (footnote on PDF p. 35): the helm.

Why split control (PDF p. 36)? To break up a large decision: one controller for the book's three foraging robots has $6^3 = 216$ joint actions, each robot alone 6.
And because central control may not exist at run time: each car or ship acts on its own observations.
The price: the agents must learn to coordinate.

*Centralised training with decentralised execution* uses shared information in simulation and yields policies that run on local information alone (PDF p. 38; chapter 7).
Figure 1.4 on PDF p. 37 lists the dimensions along which MARL problems differ: size, knowledge, observability, rewards, objective, communication.

## Four challenges, three agendas

The book names four challenges (PDF p. 41 to 42); chapter 5 returns to each.

- **Non-stationarity.** Each agent learns against others who are also changing, a moving target that can cycle.
- **Optimality and equilibrium selection.** An agent's return depends on the others' policies, so "optimal" needs new definitions (chapter 4), and there may be several equilibria with different payoffs.
- **Multi-agent credit assignment.** Not only *which past action* earned the reward, but *whose*.
- **Scaling.** Joint actions grow exponentially with the number of agents; most deep MARL work uses 2 to 10 agents.

Shoham, Powers and Grenager (2007) asked what MARL is for (PDF p. 42 to 44).
The *computational* agenda computes solutions of games, such as equilibria; the *prescriptive* agenda asks how agents should behave while learning; the *descriptive* agenda models how humans or animals learn.
The book follows the first two.

## Normal-form games

The simplest game is one simultaneous decision (PDF p. 73 to 75).
A *normal-form game* has a finite set of agents $I = \{1, ..., n\}$, and for each agent $i$ a finite set of actions $A_i$ and a reward function over joint actions:

$$
\mathcal{R}_i : A \rightarrow \mathbb{R}, \quad A = A_1 \times ... \times A_n
$$

Each agent picks a policy $\pi_i(a_i)$, a probability over its own actions, samples $a_i$, and receives $r_i = \mathcal{R}_i(a)$. Then it is over.
Games are classified by how the reward functions relate.
In a *zero-sum* game the rewards sum to zero for every joint action:

$$
\sum_{i \in I} \mathcal{R}_i(a) = 0 \quad \forall a \in A
$$

With two agents that means $\mathcal{R}_i = -\mathcal{R}_j$.
In a *common-reward* game all agents get the same reward, $\mathcal{R}_i = \mathcal{R}_j$.
A *general-sum* game has no restriction.

With two agents the reward functions fit in a matrix, hence *matrix games*: agent 1 picks the row, agent 2 the column, a cell holds $(r_1, r_2)$.
The book's three examples, Rock-Paper-Scissors (zero-sum), a coordination game (common reward) and the Prisoner's Dilemma (general-sum), are on PDF p. 75.

> **On deck.** The duel as a matrix game, a toy with made-up rewards.
> The brig and the sloop close head-on. The sloop picks the side it passes on; the brig picks the side it turns to.
> A brig has no bow chasers and batteries fire only within 20 degrees of the beam, so the ship whose broadside bears first fires first.
> If the brig guesses the sloop's side, its broadside bears first: +1 to the brig, -1 to the sloop. If not, the reverse.
>
> | brig \ sloop | pass port | pass starboard |
> | - | - | - |
> | turn port | +1, -1 | -1, +1 |
> | turn starboard | -1, +1 | +1, -1 |
>
> Each cell sums to zero. Like Rock-Paper-Scissors, any fixed choice can be exploited once the other side learns it; chapter 4 says what a solution looks like.

> **On deck.** The squadron as a common-reward game, again a toy.
> Two brigs chase the sloop toward an island; each goes round it to the north (N) or the south (S).
> If they split, the sloop is caught between them: both get 10. If they pick the same side, it slips out the other: both get 0.
>
> | brig 1 \ brig 2 | N | S |
> | - | - | - |
> | N | 0 | 10 |
> | S | 10 | 0 |
>
> One number per cell, because both receive it. Two joint actions are equally good, and the brigs must agree on one without talking: equilibrium selection in its smallest form.
> Reward each brig only for its own hits, and the chase turns general-sum: both want the sloop caught, each wants to fire the shots.

## Repeated games

Play the same normal-form game $\Gamma$ for $T$ steps, finite or infinite, and you have a *repeated normal-form game* (PDF p. 75 to 76).
The policy can now depend on the joint-action history $h^t = (a^0, ..., a^{t-1})$, written $\pi_i(a_i^t \mid h^t)$.
Tit-for-Tat in the repeated Prisoner's Dilemma conditions only on the other agent's last action.
Finite repetition has end-game effects; an infinite game can instead end at each step with probability $1 - \gamma$, γ being the discount of chapter 1.

## Stochastic games

Normal-form games have no state. A *stochastic game*, also called a Markov game, adds one (PDF p. 76 to 78).
It has agents $I$, states $S$ with terminal states $\bar{S} \subset S$, actions $A_i$ and rewards $\mathcal{R}_i : S \times A \times S \rightarrow \mathbb{R}$ for each agent, an initial state distribution μ, and a transition function:

$$
\forall s \in S, a \in A : \sum_{s' \in S} \mathcal{T}(s, a, s') = 1
$$

At time $t$ every agent sees the state $s^t$ and picks $a_i^t$; the game moves to $s^{t+1}$ with probability $\mathcal{T}(s^{t+1} \mid s^t, a^t)$ and each agent gets $r_i^t = \mathcal{R}_i(s^t, a^t, s^{t+1})$.
All agents see the whole state-action history (*full observability*), and the Markov property holds:

$$
\mathrm{Pr}(s^{t+1}, r^t \mid s^t, a^t, s^{t-1}, a^{t-1}, ..., s^0, a^0) = \mathrm{Pr}(s^{t+1}, r^t \mid s^t, a^t)
$$

A stochastic game with one agent is an MDP; with one state and no terminal states it is a repeated normal-form game.
Each state can be read as a normal-form game (figure on PDF p. 79); states and actions may be continuous, and the three reward labels carry over.

![The hierarchy of game models](pdf:73:190,225,1215,845)

> **On deck.** The duel as a stochastic game.
> State: for both ships, position, heading, speed, hull health (1 to 0) and each battery's reload timer (5 s after a volley).
> Actions: each captain's `SetInput(throttle, steering)`, a continuous point in $[-1, 1]^2$.
> Transitions: the game's kinematics plus chance: a ball scatters up to 2.5 degrees at 90 m, so the same state and joint action can give a hit or a splash.
> Reward: hull the sloop lost minus hull the brig lost for the brig, and the negative for the sloop, so the game is zero-sum.
> Terminal: a ship reaches 0, or a time limit.
> The decision step is our choice; 0.25 s, the batteries' own targeting interval, is one candidate.

## Partially observable stochastic games

In a *POSG* agents no longer see the state; each receives an observation (PDF p. 78 to 82).
On top of a stochastic game, each agent $i$ has a finite set of observations $O_i$ and an observation function:

$$
\forall a \in A, s \in S : \sum_{o_i \in O_i} \mathcal{O}_i(a, s, o_i) = 1
$$

Agent $i$ receives $o_i^t$ with probability $\mathcal{O}_i(o_i^t \mid a^{t-1}, s^t)$, and its policy conditions on its own observation history $h_i^t = (o_i^0, ..., o_i^t)$.
A POSG with common reward is a *Dec-POMDP*; with one agent, a POMDP.
Observation functions can hide the others' actions, limit the view to a region (fog of war), or add noise.

> **On deck.** What each brig observes, if we design it so.
> Its own state exactly. The sloop's position and velocity only within some lookout range and when no island stands between them; otherwise a "not seen" flag.
> It never sees the sloop's stick, only the turn that follows, and the steering is smoothed, so it must read intent from motion: the "unobserved actions" case.
> The game computes the full state, so training can use more than the policy sees on the phone (chapter 7).

**Beliefs.** With one agent, the exact way to remember is a *belief state* $b_i^t$, a distribution over states, starting at $b_i^0 = \mu$ and updated by Bayes' rule (PDF p. 82 to 83):

$$
b_i^{t+1}(s') \propto \sum_{s \in S} b_i^t(s) \mathcal{T}(s' \mid s, a_i^t) \mathcal{O}_i(o_i^{t+1} \mid a_i^t, s')
$$

It needs $S$, $\mathcal{T}$ and $\mathcal{O}_i$, and its cost is exponential in the number of state variables.
Deep RL often uses a recurrent network that reads observations in sequence instead (chapter 6).
For the brig, that network must remember where the sloop was when it slipped behind the island.

## Communication

A message is an action that others observe but that does not change the state (PDF p. 84 to 85).
Split each agent's actions into environment actions $X_i$ and messages $M_i$:

$$
A_i = X_i \times M_i
$$

with $\mathcal{T}$ independent of the message part.
In a POSG the observation function can add noise, drop messages, or deliver them only within a range.
RL agents are not told what a message means: they learn to send and to read messages, which can produce a protocol of their own.

For the squadron, $X_i = [-1, 1]^2$ and $M_i$ could be a few symbols with no assigned meaning; the brigs might come to use one as "sloop sighted".
The game has nothing like this today.

## Knowledge assumptions

Game theory usually assumes *complete knowledge*: every agent knows all action sets, reward functions, $\mathcal{T}$ and the observation functions (PDF p. 85 to 87).
MARL starts at the other end: an agent typically knows neither $\mathcal{T}$ nor any reward function, its own included, and learns only from its own $r_i^t$ and observations.
What we usually have is a *simulator* $\hat{\mathcal{T}}$ that samples rewards and next states:

$$
\mathrm{Pr}\{\hat{\mathcal{T}}(s, a) = (r, s')\} \approx \mathcal{T}(s' \mid s, a) \prod_{i \in I} [\mathcal{R}_i(s, a, s') = r_i]_1
$$

The game is that simulator.
We wrote the reward and the physics, yet the learning brig is given neither: it only sees samples.
The book also assumes a fixed number of agents, known to all; a sunk pirate, gone for 60 s before it returns, strains it (PDF p. 87).

## A small dictionary

The book uses RL terms; game theory uses others (PDF p. 88).

| RL (this guide) | Game theory | Meaning |
| --- | --- | --- |
| environment | game | actions, observations, rewards and dynamics |
| agent | player | a decision maker, or a role such as "row player" |
| reward | payoff, utility | scalar an agent receives after acting |
| policy | strategy | probabilities over actions; "pure strategy" can also mean an action |
| deterministic X | pure X | X puts probability 1 on one option |
| probabilistic X | mixed X | X spreads probability over options |
| joint X | X profile | one element per agent, e.g. joint reward, payoff profile |

## Watch questions

1. In the duel matrix, why does any fixed choice by the brig lose once the sloop learns it?
2. The squadron's brigs each see only within lookout range. Which game model is that, and what is it called given the shared reward?
3. A learned brig hunts a brig that sails the scripted `CircleHelm`. Why is that not MARL in the book's sense?
4. In the squadron matrix, why can the two brigs not simply both pick the same side, and what is hard about picking different sides without talking?
5. The duel is a stochastic game. What model is left if the sloop becomes a script, and what is left if the state is frozen to one state that never ends?
6. We wrote the game's reward and physics. Why does a learning brig still not know its reward function?

### Answers

1. If the brig always turns port, the sloop's best answer is to pass starboard, and the brig gets -1 every time; the same holds for starboard. Only a probabilistic policy avoids being read.
2. A partially observable stochastic game with common reward: a Dec-POMDP.
3. Only one policy is learned; the script is part of the environment's dynamics. That is single-agent RL in a multi-agent system: the helm.
4. If they pick the same side the sloop slips out and both get 0. The two paying joint actions, (N,S) and (S,N), are equally good, so the brigs must agree on one without communicating: equilibrium selection.
5. A scripted sloop leaves one agent, so the model is an MDP: the helm. One state with no terminal states gives a repeated normal-form game.
6. MARL assumes an agent knows neither $\mathcal{T}$ nor any reward function, its own included. The game acts as a simulator that returns sampled rewards and next states, so the brig learns only from the $r_i^t$ and observations it receives.
