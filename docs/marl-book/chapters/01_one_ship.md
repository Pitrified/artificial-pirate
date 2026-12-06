# 1. One ship on an empty sea

This chapter sets up single-agent reinforcement learning: one learner, one environment, one reward.
Every multi-agent idea later in the guide is this model with more agents added, so the notation and the Bellman equations introduced here are used in every chapter.
The example throughout is the helm: one learned captain steering one brig against a ship that does not learn.

## The agent and its sea

The book defines the field in one sentence (PDF p. 49):
"Reinforcement learning (RL) algorithms learn solutions for sequential decision processes via repeated interaction with an environment."

A *sequential decision process* has an agent that acts over many time steps.
At each step the agent receives an observation, chooses an action, and the environment changes its state and sends back a scalar reward.
In this chapter the agent observes the full state; partial observation comes in chapter 3.

![The basic RL loop for one agent (Figure 2.2)](pdf:50:335,222,1060,528)

A *solution* is an optimal policy: a rule that picks actions so as to maximise the expected return, the sum of rewards from now on.
*Learning by interaction* means trial and error: the agent tries actions and sees what follows.
This raises the exploration-exploitation dilemma: exploring may find better actions but earns less on the way; exploiting what looks best now may never find the best.

RL is not supervised learning: the reward does not say which action was right, and an action with a low reward now may lead to high rewards later.
An RL problem is a decision process model plus a learning objective (Figure 2.1, PDF p. 49); the next two sections give each half.

> **On deck.** In the helm, the agent is the brig's captain and the environment is the rest of the game: the sea, the islands, the sloop and its script, the guns.
> Each step the captain reads the state and makes one call, `SetInput(throttle, steering)`.
> The game moves both ships, the batteries fire on their own when a target is in arc, and the captain gets a reward.
> Since the guns aim and fire themselves, the captain's only lever is where the ship goes.

## Markov decision processes

The standard model is the *Markov decision process* (Definition 1, PDF p. 51). A finite MDP has:

- a finite set of states S, with a subset of terminal states S̄ ⊂ S;
- a finite set of actions A;
- a reward function $\mathcal{R} : S \times A \times S \rightarrow \mathbb{R}$;
- a state transition probability function $\mathcal{T} : S \times A \times S \rightarrow [0,1]$, which sums to one over next states:

$$
\forall s \in S, a \in A : \sum_{s' \in S} \mathcal{T}(s, a, s') = 1
$$

- an initial state distribution μ, which never starts in a terminal state:

$$
\sum_{s \in S} \mu(s) = 1 \quad \mathrm{and} \quad \forall s \in \bar{S} : \mu(s) = 0
$$

The process runs like this. The first state $s^0$ is drawn from μ.
At time t the agent sees $s^t$ and draws an action $a^t$ from its policy $\pi(a^t \mid s^t)$.
The MDP moves to $s^{t+1}$ with probability $\mathcal{T}(s^t, a^t, s^{t+1})$, also written $\mathcal{T}(s^{t+1} \mid s^t, a^t)$, and the agent receives $r^t = \mathcal{R}(s^t, a^t, s^{t+1})$.
Note the book's convention: the time index is a superscript, agent indices (later) are subscripts.
The loop repeats until a terminal state, or until a maximum of T steps, or forever if the MDP does not terminate.
One run is an *episode*.

The book's example is a Mars rover returning to base: a direct path down a cliff, where it is destroyed with probability 0.5, or a longer path through two sites, where it can get stuck.

![The Mars rover MDP: white circles are states, gray ones are terminal, edges carry probability p and reward r (Figure 2.3)](pdf:52:210,228,1185,1003)

The word "Markov" names the property that the next state and reward depend only on the current state and action, not on the history:

$$
\mathrm{Pr}(s^{t+1}, r^t \mid s^t, a^t, s^{t-1}, a^{t-1}, \ldots, s^0, a^0) = \mathrm{Pr}(s^{t+1}, r^t \mid s^t, a^t)
$$

So the current state holds all the agent needs to act optimally.
The usual assumption is that the agent knows S and A but not $\mathcal{T}$ or $\mathcal{R}$: it has to learn them, or learn around them, from experience.

MDPs can also have continuous states and actions, or random rewards (PDF p. 53).
A *multi-armed bandit* is the special case with one state and one-step episodes.
A *POMDP* gives the agent observations $o^t$ that depend on the state, instead of the state itself; it is the one-agent case of the partially observable stochastic game of chapter 3 (PDF p. 78).

> **On deck.** The helm as an MDP.
> *State:* the brig's speed, heading and current rudder; its hull health; the reload timer of each battery (5 s after a volley); the sloop's range, bearing, heading, speed and health; the distance to nearby land.
> *Actions:* throttle and steering, each in [-1, 1]. Definition 1 wants a finite A, so a first version could offer throttle in {0, 0.5, 1} times steering in {-1, -0.5, 0, 0.5, 1}: 15 actions. Continuous actions return in chapter 6.
> *Step:* one decision every 0.25 s, the rate at which batteries look for targets.
> *Transitions:* the movement is deterministic, but the scatter of the balls (up to 2.5 degrees) and the sloop's behaviour make $\mathcal{T}$ stochastic.
> *Markov check:* speed eases toward `MaxSpeed * throttle` and the steering input is smoothed. Leave speed, current rudder or reload timers out of the state and two identical-looking states have different futures: the state is no longer Markov. The wind changes no speed today, so it can stay out; a sailed wind would have to go in.

## Returns and discounting

Given a policy π and episodes that end after T steps, the *return* of an episode is the sum of its rewards:

$$
r^0 + r^1 + \ldots + r^{T-1}
$$

Transitions are random, so no policy can guarantee a given return. The agent maximises the *expected return*:

$$
\mathbb{E}_\pi \left[ r^0 + r^1 + \ldots + r^{T-1} \right]
$$

where the expectation runs over $s^0 \sim \mu$, $a^t \sim \pi(\cdot \mid s^t)$ and $s^{t+1} \sim \mathcal{T}(\cdot \mid s^t, a^t)$.

Tasks come in two kinds.
An *episodic* (terminating) task ends: the rover reaches a gray state, a fight ends when a ship sinks.
A *continuing* (non-terminating) task does not, and there the plain sum can be infinite and stops telling policies apart.
The fix is a *discount factor* γ ∈ [0, 1] and the *discounted return*:

$$
\mathbb{E}_\pi \left[ r^0 + \gamma r^1 + \gamma^2 r^2 + \ldots \right] = \mathbb{E}_\pi \left[ \sum_{t=0}^{\infty} \gamma^t r^t \right]
$$

Here $\gamma^t$ is a power and $r^t$ is the reward at time t.
With γ < 1 and rewards bounded by $r_{\max}$, the sum is finite:

$$
\sum_{t=0}^{\infty} \gamma^t r^t \leq r_{\max} \sum_{t=0}^{\infty} \gamma^t = r_{\max} \frac{1}{1 - \gamma}
$$

The book gives two readings of γ (PDF p. 54).
First, 1 - γ is the probability that the process ends after each step; γ = 0.95 models a rover whose battery fails with probability 0.05 per step.
Second, γ is a weight: the reward at time t counts $\gamma^t$. A γ near 0 makes a myopic agent, a γ near 1 a far-sighted one.
γ belongs to the objective, not to the algorithm: changing it can change which policy is optimal.

Both kinds of task fit one formula through *absorbing states*: a terminal state, or the last state of a time limit, loops on itself with probability 1 and reward 0, so the infinite sum adds nothing after the end.
The solution of the MDP is the *optimal policy* π* that maximises the expected discounted return.

> **On deck.** With one decision every 0.25 s, a battery reloads in 20 steps and a ball takes about 6 steps to fly 90 m.
> The first reading gives an expected horizon of 1/(1 - γ) steps: γ = 0.9 looks about 10 steps (2.5 s) ahead, γ = 0.99 about 100 steps (25 s).
> A hit 20 steps away weighs $0.9^{20} \approx 0.12$ under the first and $0.99^{20} \approx 0.82$ under the second.
> A captain with γ = 0.9 barely values turning now to bring a loaded broadside to bear on the next pass; with γ = 0.99 it does.
> The game itself is continuing: a sunk pirate comes back after 60 s. Training can still cut it into episodes that end at a sinking or a time limit.
> If the limit is part of the task, the steps left go into the state, or the state is not Markov (footnote 2, PDF p. 51).

## Policies and value functions

A *policy* π(a | s) gives the probability of each action in each state.
A deterministic policy puts probability 1 on one action.
The scripted brig on its circle is a deterministic policy: from its position and heading it computes one rudder setting, toward a point 20 degrees ahead along the circle, at a fixed half throttle.

The discounted return from time t, $u^t$, has a recursive form:

$$
u^t = r^t + \gamma r^{t+1} + \gamma^2 r^{t+2} + \ldots
$$

$$
u^t = r^t + \gamma u^{t+1}
$$

The Markov property lets the expected return be defined per state.
The *state-value function* $V^\pi(s)$ is the expected return from s when following π:

$$
V^\pi(s) = \mathbb{E}_\pi \left[ u^t \mid s^t = s \right]
$$

Expanding one step with the recursion gives the *Bellman equation* (PDF p. 55):

$$
V^\pi(s) = \sum_{a \in A} \pi(a \mid s) \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \left[ \mathcal{R}(s, a, s') + \gamma V^\pi(s') \right]
$$

with $V^\pi(s) = 0$ for terminal states.
Read it as: the value of a state is the average, over the action π picks and the state that follows, of the reward now plus the discounted value of where you land.
With m = |S| states this is m linear equations in m unknowns, one per state, with a unique solution; if $\mathcal{T}$ and $\mathcal{R}$ are known, Gaussian elimination finds $V^\pi$ (PDF p. 56).

The *action-value function* $Q^\pi(s, a)$ fixes the first action and follows π after it:

$$
Q^\pi(s, a) = \mathbb{E}_\pi \left[ u^t \mid s^t = s, a^t = a \right]
$$

$$
Q^\pi(s, a) = \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \left[ \mathcal{R}(s, a, s') + \gamma V^\pi(s') \right]
$$

The two value functions are tied together.
In V's Bellman equation above, the inner sum over $s'$ is exactly this equation for $Q^\pi(s, a)$, so a state's value is the average of its action values, each weighted by how often π picks that action:

$$
V^\pi(s') = \sum_{a' \in A} \pi(a' \mid s') Q^\pi(s', a')
$$

From $s'$ the captain picks $a'$ with probability $\pi(a' \mid s')$ and then expects $Q^\pi(s', a')$; averaging over the picks gives what being in $s'$ is worth.
Putting this average in place of $V^\pi(s')$ gives a Bellman equation in Q alone (PDF p. 56):

$$
Q^\pi(s, a) = \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \left[ \mathcal{R}(s, a, s') + \gamma \sum_{a' \in A} \pi(a' \mid s') Q^\pi(s', a') \right]
$$

again with $Q^\pi(s, a) = 0$ for terminal s.
Comparing the V and Q equations shows that $V^\pi(s)$ is the π-weighted average of $Q^\pi(s, a)$ over actions.
Q matters because it ranks actions without a model: to choose, compare the numbers.

> **On deck.** A first reward for the helm: hull damage dealt minus damage taken, plus 1 for sinking the sloop and minus 1 for being sunk.
> A brig hit takes 0.06 of the sloop's hull, a sloop hit 0.06 / 1.6 = 0.0375 of the brig's.
> Now take two states with the brig 60 m off the sloop's beam, same speeds, same positions. In one the starboard battery is loaded; in the other it fired a second ago.
> V differs: one is a volley at the next target check, the other about 4 s of waiting.
> Q separates the actions: holding course keeps the loaded broadside in its 20 degree arc, hard rudder (20 degrees per second for the brig) swings it out within a second or two.
> The reward also pays for things nobody meant: when the sloop rams the brig at full speed the sloop loses about 25% and the brig about 7%, so a learner may find ramming worth it.

## Optimal policies and the Bellman optimality equations

A policy is optimal if its value function equals the *optimal value function*:

$$
V^*(s) = \max_{\pi'} V^{\pi'}(s), \quad \forall s \in S
$$

$$
Q^*(s, a) = \max_{\pi'} Q^{\pi'}(s, a), \quad \forall s \in S, a \in A
$$

So an optimal policy π* is at least as good as any other policy in every state at once, not only in the start state:

$$
\forall \pi' \, \forall s : V^*(s) \geq V^{\pi'}(s)
$$

The *Bellman optimality equations* define the optimal values without naming a policy (PDF p. 57):

$$
V^*(s) = \max_{a \in A} \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \left[ \mathcal{R}(s, a, s') + \gamma V^*(s') \right]
$$

$$
Q^*(s, a) = \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \left[ \mathcal{R}(s, a, s') + \gamma \max_{a' \in A} Q^*(s', a') \right]
$$

The max makes these equations non-linear, but their solution is still unique.
Given Q*, an optimal policy is greedy:

$$
\pi^*(s) = \arg\max_{a \in A} Q^*(s, a)
$$

The "=" is shorthand for the deterministic policy that puts probability 1 on the argmax action.
V* is unique, but when several actions tie for the max, any split of probability between them is also optimal, so there can be infinitely many optimal policies.
A deterministic optimal policy always exists in an MDP.
Keep that in mind: with two players it fails, and chapter 4 shows games such as Rock-Paper-Scissors whose only solutions are probabilistic.

Worked on the rover with γ = 0.95, from the base backwards (terminal states are worth 0):
at Site B, *right* gives 10, so V*(Site B) = 10.
At Site A, *right* gives 0.2 × (-3) + 0.8 × (-1 + 0.95 × 10) = 6.2; *left* back to Start is worth less, so V*(Site A) = 6.2.
At Start, *right* gives 0.5 × 10 + 0.5 × (-10) = 0, while *left* gives 0.1 × (-3) + 0.9 × (-1 + 0.95 × 6.2) ≈ 4.1.
The optimal rover takes the long way: left, right, right.

The next chapter turns these equations into algorithms: dynamic programming, which needs $\mathcal{T}$ and $\mathcal{R}$, and temporal-difference learning, which learns from sampled experience.

## Watch questions

1. The helm's state includes the battery reload timers. Suppose they are dropped to make the state smaller. Which part of the MDP definition breaks, and what would the learned captain get wrong?
2. Two people train the helm, one with γ = 0.9 and one with γ = 0.99, and compare the returns of their captains. Why is that comparison not fair?
3. Why does knowing Q* give an optimal policy at once, while knowing V* does not, unless $\mathcal{T}$ and $\mathcal{R}$ are known?
4. A trainer ends every helm episode after a fixed number of steps and pays the helm for sinking the sloop before the limit. What must the state hold, and what goes wrong if it does not?
5. The helm's optimal policy can always be a deterministic one. Why does that guarantee not carry over to a game with two learners?
6. In one helm state π holds the beam with probability 0.8, where $Q^\pi = 0.30$, and swings hard with probability 0.2, where $Q^\pi = 0.05$; it picks nothing else. What is $V^\pi$ of the state, and what would it be if π always held the beam?

### Answers

1. The Markov property. Two states with the same positions and speeds would have different futures (a volley now, or up to 5 s of waiting), so $\mathcal{T}$ and $\mathcal{R}$ depend on history the state no longer carries. The captain would average the two cases and might hold the beam with empty guns, or turn away with loaded ones.
2. γ is part of the objective. The two captains optimise different returns, so each is optimal for its own task; to compare them, score both on one fixed measure, such as hits dealt and taken per fight.
3. With Q*, the greedy action is an argmax over numbers already at hand. With V*, picking an action needs the one-step lookahead of the optimality equation, a sum over next states weighted by $\mathcal{T}$ with rewards from $\mathcal{R}$: the model the agent usually does not have.
4. The number of steps left. With the limit part of the task, the same positions and speeds have different futures when 5 steps remain and when 500 remain, so the state is not Markov (footnote 2, PDF p. 51).
5. In an MDP the sloop's script is fixed, so some action is best in each state and a deterministic policy attains it. With two learners the best policy depends on the other's, and in games such as Rock-Paper-Scissors the only solutions are probabilistic (chapter 4).
6. $V^\pi$ is the π-weighted average of the action values: $0.8 \times 0.30 + 0.2 \times 0.05 = 0.25$. If π always held the beam, the average has one term and $V^\pi = Q^\pi = 0.30$.
