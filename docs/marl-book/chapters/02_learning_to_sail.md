# 2. Learning to sail

Chapter 1 defined the problem: an MDP, a return, the value functions and the Bellman equations.
This chapter gives the two families of algorithms that solve it, and the way to tell whether they worked.
Everything later in the guide, from DQN to QMIX, is built from the update rules here.
The running example is the helm: one pirate brig learning to steer against a ship that does not learn.

Source: the book's sections 2.5 to 2.9, PDF pp. 57 to 71.

## Two ways to find the best policy

Chapter 1 ended with the Bellman optimality equations and with $\pi^*(s) = \arg\max_a Q^*(s,a)$: know $Q^*$ and the best policy follows.
The book offers two ways to compute it (PDF p. 57).

- **Dynamic programming (DP)** sweeps the Bellman equations over every state. It needs the whole model: the transition function $\mathcal{T}$ and the reward function $\mathcal{R}$.
- **Temporal-difference (TD) learning** needs no model. It acts, observes a reward and a next state, and corrects its estimates from that one sample.

Both use **bootstrapping**: the estimate for one state is updated from the current estimates for other states (PDF p. 59).

## Dynamic programming

DP alternates two tasks, called **policy iteration** (PDF p. 58).

- Policy evaluation: compute $V^\pi$ for the current policy $\pi$.
- Policy improvement: make a new policy that is greedy with respect to $V^\pi$.

Starting from any policy $\pi^0$, the sequence $\pi^0 \to V^{\pi^0} \to \pi^1 \to V^{\pi^1} \to \dots \to V^* \to \pi^*$ ends at the optimal pair.

### Policy evaluation

The Bellman equation for $V^\pi$ is a linear system, but solving it by Gauss elimination costs $O(m^3)$ for $m$ states.
**Iterative policy evaluation** instead starts from $V^0(s) = 0$ and sweeps all states, using the Bellman equation as an assignment:

$$
V^{k+1}(s) \leftarrow \sum_{a \in A} \pi(a \mid s) \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \left[ \mathcal{R}(s, a, s') + \gamma V^k(s') \right]
$$

Stop when a sweep changes nothing.
The sequence converges because this update is a contraction under the max-norm: each sweep shrinks the largest error by a factor $\gamma$ at least.
The proof is on PDF pp. 59 to 60.

### Policy improvement

Given $V^\pi$, the improved policy picks, in each state, the action with the best one-step lookahead:

$$
\pi'(s) = \arg\max_{a \in A} \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \left[ \mathcal{R}(s, a, s') + \gamma V^\pi(s') \right]
$$

The right-hand side is $Q^\pi(s,a)$, so this is $\arg\max_a Q^\pi(s,a)$.
The policy improvement theorem says $\pi'$ is at least as good as $\pi$ in every state.
If $\pi'$ equals $\pi$, the Bellman optimality equation holds and $\pi$ is optimal (PDF pp. 60 to 61).

### Value iteration

**Value iteration** folds one evaluation sweep and the improvement into one update, the Bellman optimality equation used as an assignment:

$$
V^{k+1}(s) \leftarrow \max_{a \in A} \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \left[ \mathcal{R}(s, a, s') + \gamma V^k(s') \right]
$$

This is also a $\gamma$-contraction and converges to $V^*$.
The optimal policy is then read off with the same expression under an $\arg\max$ (Algorithm 1, PDF p. 61).

The book checks both on its Mars Rover MDP with $\gamma = 0.95$ (PDF pp. 59 and 61).
A policy that always goes right from Start has $V^\pi(\text{Start}) = 0$;
a policy that picks both actions at random in Start, and right in the two sites, has $V^\pi(\text{Start}) = 2.05$;
value iteration gives $V^*(\text{Start}) = 4.1$, with the optimal action being left.

> **On deck.** The helm cannot use DP as it stands.
> The state is a pair of ship poses, speeds and health values on a continuous sea, and $\mathcal{T}$ is the Unity simulation: the game can be run forward, but its transition probabilities cannot be written down or summed over.
> DP applies only to a toy abstraction of the helm, for example a grid of relative bearing and range bands with hand-estimated hit probabilities.
> It is useful there as a reference: if a learner on the toy abstraction disagrees with value iteration, the learner has a bug.

## Temporal-difference learning

TD learning replaces the sums over $s'$ and $a'$ with one sampled experience.
All TD methods share one update, where $\mathcal{X}$ is the **update target** and $\alpha \in (0, 1]$ is the **learning rate** (PDF p. 62):

$$
Q(s^t, a^t) \leftarrow Q(s^t, a^t) + \alpha \left[ \mathcal{X} - Q(s^t, a^t) \right]
$$

The bracket is the TD error: how far the current estimate is from the target.
The estimate moves a fraction $\alpha$ of the way.

### Sarsa

Sarsa takes its target from the Bellman equation for $Q^\pi$.
It uses the reward received and the value of the action the policy actually chooses next, which gives the name: $(s^t, a^t, r^t, s^{t+1}, a^{t+1})$.

$$
Q(s^t, a^t) \leftarrow Q(s^t, a^t) + \alpha \left[ r^t + \gamma Q(s^{t+1}, a^{t+1}) - Q(s^t, a^t) \right]
$$

Sarsa is **on-policy**: it learns the value of the policy that generates the data, exploration included.

### Q-learning

Q-learning takes its target from the Bellman optimality equation.
It uses the best next action, whichever one was taken:

$$
Q(s^t, a^t) \leftarrow Q(s^t, a^t) + \alpha \left[ r^t + \gamma \max_{a' \in A} Q(s^{t+1}, a') - Q(s^t, a^t) \right]
$$

Q-learning is **off-policy**: it learns $Q^*$ from data produced by any policy that keeps trying every state-action pair (PDF p. 64).
The book returns to this distinction in its chapter 8.

> **On deck.** One update on the helm, with made-up numbers in hull-health units.
> A brig hit takes $0.06 / 1.6 = 0.0375$ of an enemy brig's hull, so a broadside with four hits is a reward of about $0.15$.
> Say $Q(s,a) = 0.10$, $\alpha = 0.1$, $\gamma = 0.95$, and in the next state the greedy action is worth $0.30$ but the exploring policy picked a rudder swing worth $0.05$.
> Sarsa: target $0.15 + 0.95 \times 0.05 = 0.1975$, new $Q = 0.10975$.
> Q-learning: target $0.15 + 0.95 \times 0.30 = 0.435$, new $Q = 0.1335$.
> Sarsa charges the brig for its own exploratory swing; Q-learning assumes the next move will be the best one.

### Exploration and epsilon-greedy

Both methods need every $(s,a)$ pair tried, so a fully greedy policy is not enough.
The standard fix is an **$\epsilon$-greedy** policy: with probability $\epsilon$ act at random, otherwise act greedily (PDF p. 63).
For $|A|$ actions the probability of each action is:

$$
\pi(a \mid s) = 1 - \epsilon + \frac{\epsilon}{|A|} \quad \text{if } a \in \arg\max_{a'} Q(s, a')
$$

$$
\pi(a \mid s) = \frac{\epsilon}{|A|} \quad \text{otherwise}
$$

Sarsa has to shrink $\epsilon$ toward 0 over training so that its policy approaches $\pi^*$.
Q-learning has no such requirement.

> **On deck.** Throttle and rudder are continuous in $[-1, 1]$, so a table needs a discretisation: say three rudder values (hard port, straight, hard starboard) times three throttle values, 9 actions.
> With $\epsilon = 0.1$ the greedy action has probability $0.9 + 0.1/9 \approx 0.911$ and each of the other eight about $0.011$.
> Exploration here costs hull health: a random rudder swing at 80 m puts the broadside outside the 20 degree beam window, the guns find no target, and the 5 s reload is wasted.
> That is why training happens in a simulator, with $\epsilon$ decayed over time.

### Learning rates

The convergence condition on the step size, for every $(s,a)$ (PDF p. 62):

$$
\sum_{k=1}^{\infty} \alpha_k(s,a) \to \infty \quad \text{and} \quad \sum_{k=1}^{\infty} \alpha_k(s,a)^2 < \infty
$$

The first sum keeps steps large enough to overcome the starting values, the second makes them shrink enough to settle.
$\alpha_k = 1/k$ meets both; a constant $\alpha = c$ does not.
In practice a constant rate is common, because the $1/k$ schedule can learn slowly on larger problems (PDF p. 63).

### What these tables cannot do

Sarsa and Q-learning as written keep one number per state-action pair.
The helm has continuous positions, headings and speeds, so the table must be replaced by a function that generalises.
That is the subject of Chapter 6 of this guide, and DQN there is Q-learning with a neural network.

## Evaluation with learning curves

A **learning curve** plots the quality of the learned policy against training time (PDF p. 65).
The book's Figure 2.4 applies Sarsa and Q-learning to the Mars Rover with $\gamma = 0.95$.

![Figure 2.4 (a) and (b): Sarsa and Q-learning on the Mars Rover, returns and episode length](pdf:66:190,225,1210,830)

The conventions, all from PDF pp. 65 to 68:

- The y-axis is the **evaluation return**: take the greedy policy after $T$ training steps, run it, and average its discounted return from the start state.
  The dashed line is $V^*(s_0) = 4.1$, computed by value iteration.
- The result is averaged over 100 training runs with different random seeds. The shaded band is the standard deviation across runs, not an error bar on the mean.
- The x-axis is cumulative environment steps, not episodes. Counting episodes favours an algorithm whose early episodes are long, because it has made more updates in the same number of episodes.
- Show secondary metrics beside the return, such as episode length (panel b), win rate in competitive games, or the undiscounted return when that is easier to read.
  The policy was trained on the discounted return only, so these are not what it optimised.

In panel (a) Sarsa and Q-learning give nearly the same curve and both reach 4.1 at about 300 steps.
The bottom row of Figure 2.4 shows how much the settings matter for Q-learning:

![Figure 2.4 (c) and (d): Q-learning with different learning rates and exploration rates](pdf:66:190,845,1210,1445)

In (c), $\alpha = 0.01$ is still well below the optimum at 500 steps, while $\alpha_k = 1/k$ is the fastest.
In (d), a constant $\epsilon = 1.0$ (always random) is the slowest and $\epsilon = 0.0$ the fastest.
The second result is specific to this tiny MDP: the book does not claim it holds in general, and a fully greedy learner on a harder problem can lock onto a poor action.

One more point from this section: the discount factor is part of the problem, not a tuning knob.
On the Mars Rover, $\gamma = 0.95$ makes left the best first action ($V^*(\text{Start}) = 4.1$) and $\gamma = 0.5$ makes right the best ($V^*(\text{Start}) = 0$).
Both are optimal, for different problems (PDF p. 68).

> **On deck.** Plotting the helm.
> An episode ends when a ship sinks, so a helm that gets itself sunk fast produces many short episodes: plot against total simulator steps, not against episodes.
> The y-axis is the discounted return of the greedy helm against the same opponent, here the circling pirate brig, averaged over many seeds.
> Beside it plot the win rate and the time to sink the enemy, which the reward does not directly measure.
> A return that rises while the win rate stays flat is a warning that the reward is being gamed.

> **On deck.** The discount factor changes the captain.
> A small $\gamma$ values the next broadside and little else, so the helm trades hits at close range and does not weigh the damage it will take over the rest of the fight.
> A $\gamma$ close to 1 weighs the whole fight, including being sunk.
> Choose it as part of the reward design, as the book says, and evaluate with the same $\gamma$ the helm was trained on.

## Reward as R(s,a,s') or R(s,a)

The book writes the reward as $\mathcal{R}(s, a, s')$, depending on the next state; much of the literature writes $\mathcal{R}(s, a)$.
The two are equivalent (PDF pp. 68 to 69): any MDP of the first kind becomes one of the second by taking the expected reward over next states,

$$
\mathcal{R}(s, a) = \sum_{s' \in S} \mathcal{T}(s' \mid s, a) \, \mathcal{R}(s, a, s')
$$

and all the Bellman equations hold unchanged.
The guide follows the book's $\mathcal{R}(s,a,s')$, because it shows different rewards for different outcomes of one action, and because its bracket matches the TD targets above.
The book notes that most early MARL papers used $\mathcal{R}(s,a)$ (PDF p. 69).

## Further reading

- Contraction mapping and the Banach fixed-point argument: PDF pp. 59 to 60.
- Policy improvement theorem, proof sketch of policy iteration: PDF pp. 60 to 61.
- The full pseudocode for Sarsa and Q-learning: Algorithms 2 and 3, PDF pp. 63 and 64.
- The book's chapter summary: PDF pp. 69 to 70.

## Watch questions

1. The helm's reward is hull damage dealt minus hull damage taken. Why does the book's DP not apply to it directly, and what does TD need instead?
2. In the 9-action discretisation with $\epsilon = 0.1$, what is the probability that the helm picks a particular non-greedy action? Which of Sarsa and Q-learning needs $\epsilon$ to fall toward 0 to reach $\pi^*$?
3. You compare two helm learners by plotting return per episode. One learner's curve rises faster. Give a reason the comparison could be unfair, and the fix.
4. Policy iteration on the toy helm abstraction computes $V^\pi$ and builds the greedy $\pi'$, and finds $\pi'$ equal to $\pi$. What does that show, and why can the loop stop?
5. A helm trainer sets a constant $\alpha = 0.1$ for every update. Which convergence condition does it break, and why do people use it anyway?
6. When do the Sarsa and Q-learning targets for the same step have the same value, and when do they differ?

### Answers

1. DP needs $\mathcal{T}$ and $\mathcal{R}$ as tables, and the game offers only a simulator that can be sampled. TD learning needs only sampled tuples $(s, a, r, s')$ from running the simulation.
2. $\epsilon / |A| = 0.1 / 9 \approx 0.011$. Sarsa does, because its target uses the action the exploring policy takes; Q-learning's target already takes the max.
3. If one learner's episodes are longer early on, it makes more updates per episode, so it looks faster per episode but not per step. Plot against cumulative environment steps and average over many seeds.
4. The Bellman optimality equation holds, so π is optimal (PDF pp. 60 to 61). Improvement no longer changes the policy, so the loop can stop.
5. A constant rate breaks the second condition: $\sum \alpha_k^2$ is infinite, so steps never shrink enough to settle. It is common because the $1/k$ schedule, which meets both conditions, can learn slowly on larger problems.
6. Sarsa's target uses the value of the action the policy actually takes next and Q-learning's uses the best next action, so they match when the policy takes a greedy action and differ when it takes an exploratory one, as in the rudder swing of the On deck box.
