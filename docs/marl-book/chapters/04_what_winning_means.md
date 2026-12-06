# 4. What winning means

A game model says how the sea works; it does not say which captains are good.
This chapter gives the solution concepts that do, from best response to no-regret.
Every MARL algorithm later is built to reach one of them, so choosing the concept is choosing what the pirates learn (PDF p. 90 to 117).

## Joint policy and expected return

A solution is a joint policy $\pi = (\pi_1, \ldots, \pi_n)$, one policy per agent, judged by the expected return $U_i(\pi)$ it gives each agent i.
The book defines $U_i$ once, for the POSG, so every concept below applies to all the models of chapter 3.
Sum the discounted return of every full history $\hat{h}^t$, weighted by its probability under the joint policy:

$$
U_i(\pi) = \sum_{\hat{h}^t \in \hat{H}} \mathrm{Pr}(\hat{h}^t \mid \pi) \, u_i(\hat{h}^t)
$$

$$
u_i(\hat{h}^t) = \sum_{\tau=0}^{t-1} \gamma^{\tau} \mathcal{R}_i(s^{\tau}, a^{\tau}, s^{\tau+1})
$$

When the agents act independently, the joint policy is the product of the individual ones:

$$
\pi(a^{\tau} \mid h^{\tau}) = \prod_{j \in I} \pi_j(a_j^{\tau} \mid h_j^{\tau})
$$

Correlated equilibria and central learning drop this product.
The history probability and an equivalent Bellman-style recursion for $U_i$ are on PDF p. 93.

## Best response

Most concepts are built from one operator.
Given the other agents' policies $\pi_{-i}$, a best response for agent i is any policy that maximises its return against them:

$$
\mathrm{BR}_i(\pi_{-i}) = \arg\max_{\pi_i} \, U_i(\langle \pi_i, \pi_{-i} \rangle)
$$

The set can hold many policies: if two actions tie, any mixture of them is also a best response.
Computing a best response against fixed opponents is a single-agent RL problem, which is what the helm already is.

## Minimax

Minimax is for two-agent zero-sum games, where one agent's reward is the negative of the other's.
A joint policy $(\pi_i, \pi_j)$ is a minimax solution if

$$
U_i(\pi) = \max_{\pi_i'} \, \min_{\pi_j'} \, U_i(\pi_i', \pi_j')
$$

$$
U_i(\pi) = \min_{\pi_j'} \, \max_{\pi_i'} \, U_i(\pi_i', \pi_j') = -U_j(\pi)
$$

The first line is what i can guarantee against any opponent (its maxmin value); the second is the least that j can force on i (its minmax value).
In a minimax solution they are equal, and each policy is a best response to the other.

"Every two-agent zero-sum normal-form game has a minimax solution (von Neumann and Morgenstern 1944)" (PDF p. 95), and so does every such stochastic game with finite episodes or discounted returns (Shapley 1953).
All minimax solutions of a game give the same return, the value of the game.
In Rock-Paper-Scissors the unique solution is uniform play, value 0, and it still scores exactly 0 against a player who always throws Rock.
A minimax policy guarantees the value; it is not built to exploit a weak opponent.
For normal-form games a linear program finds it (PDF p. 96 to 97).

> **On deck.** The duel made zero-sum: each step the brig's reward is the sloop's hull health lost minus its own, and the sloop's reward is the negative.
> A minimax brig is the captain that concedes the least against the best possible player.
> With 9 guns a side against 6, and a hull that takes about 27 hits against the sloop's 17, the value probably favours the brig, so on average no player could do better than lose by that margin.
> That is the wrong captain for a game: the player should win most duels, against a captain that turns away a little late or offers its beam a little long.
> Minimax stays useful as a yardstick for how strong a shipped captain is.
> Chapter 8 returns to captains of chosen strength from self-play and leagues.

## Nash equilibrium

Nash equilibrium carries the mutual best response to general-sum games with any number of agents:

$$
\forall i, \pi_i' : U_i(\pi_i', \pi_{-i}) \leq U_i(\pi)
$$

No agent gains by changing its policy alone, so $\pi_i \in \mathrm{BR}_i(\pi_{-i})$ for every i.
In two-agent zero-sum games the Nash equilibria are exactly the minimax solutions.
Every finite normal-form game has at least one (Nash 1950), and stochastic games have them too.

In the games of chapter 3 (PDF p. 75), the Prisoner's Dilemma has one equilibrium, both defect.
The coordination game has three: both A, both B, and both mixing 50/50, the last paying 5 each instead of 10.
Rock-Paper-Scissors has only a mixed one.
So an algorithm that cannot represent a probabilistic policy cannot learn some equilibria, and when equilibria pay differently, learners must somehow reach the same one: equilibrium selection (PDF p. 133).

In sequential games, folk theorems say that any feasible return profile at or above each agent's minmax value can be held as an equilibrium by far-sighted agents who threaten to punish a deviator forever (PDF p. 98 to 99).
The set of equilibria can be very large.

To test whether a joint policy is a Nash equilibrium, freeze all but agent i, compute a best response for i, and see whether it earns more than $\pi_i$; repeat for every agent.

> **On deck.** Testing a trained duel.
> Freeze the sloop policy and train a fresh brig against it with single-agent RL, as in the helm.
> If the fresh brig earns more against the frozen sloop than the original brig did, the pair was not an equilibrium, and the gap measures how exploitable the sloop policy is.
> Swap the roles and repeat.
> The same test asks whether a player could find a trick that beats the captain every time.

## Epsilon-Nash equilibrium

Exact equilibria can need irrational probabilities with three or more agents, which floats cannot hold, and learning stops before exactness anyway.
An ε-Nash equilibrium allows each agent a gain of at most ε from deviating:

$$
\forall i, \pi_i' : U_i(\pi_i', \pi_{-i}) - \epsilon \leq U_i(\pi)
$$

Every Nash equilibrium sits in a region of ε-Nash equilibria, but an ε-Nash equilibrium need not be near any Nash equilibrium.
In this game (Figure 4.2, PDF p. 100) the only Nash equilibrium is (A,C), yet (B,D) is a 1-Nash equilibrium whose returns are nowhere near it:

| | C | D |
| --- | --- | --- |
| **A** | 100, 100 | 0, 0 |
| **B** | 1, 2 | 1, 1 |

Raising the (A,C) payoff does not change that, so the distance can be made arbitrarily large.

## Correlated and coarse correlated equilibria

Nash requires independent policies.
A correlated equilibrium lets a joint policy $\pi_c$ draw a joint action and tell each agent only its own part.
For every agent i and every action modifier $\xi_i : A_i \to A_i$ (a rule for disobeying the recommendation):

$$
\sum_{a \in A} \pi_c(a) \mathcal{R}_i(\langle \xi_i(a_i), a_{-i} \rangle) \leq \sum_{a \in A} \pi_c(a) \mathcal{R}_i(a)
$$

Every Nash equilibrium is a correlated one, with $\pi_c$ the product of the individual policies.
Correlation can pay more.
In Chicken two drivers stay (S) or leave (L):

| | S | L |
| --- | --- | --- |
| **S** | 0, 0 | 7, 2 |
| **L** | 2, 7 | 6, 6 |

The Nash equilibria pay (7, 2), (2, 7) and about (4.66, 4.66), the last with each staying with probability 1/3.
Now let $\pi_c$ pick (L,L), (S,L) and (L,S) with probability 1/3 each, and never (S,S).
Each driver gets $(7 + 2 + 6)/3 = 5$.
An agent told L knows the other stays or leaves with probability 1/2 each, so obeying pays $2 \cdot 0.5 + 6 \cdot 0.5 = 4$ and staying pays $0 \cdot 0.5 + 7 \cdot 0.5 = 3.5$: no reason to disobey.

A coarse correlated equilibrium only checks constant modifiers: each agent decides before seeing its recommendation whether to follow $\pi_c$ or play a fixed action.

$$
\sum_{a \in A} \pi_c(a) \mathcal{R}_i(a) \geq \sum_{a \in A} \pi_c(a) \mathcal{R}_i(\langle a_i', a_{-i} \rangle)
$$

for every agent i and every action $a_i'$.
So Nash ⊆ correlated ⊆ coarse correlated.
Both are linear programs over joint actions, whose number grows exponentially with the number of agents (PDF p. 103 to 104, which also covers sequential games).

## Limits of equilibria

Three conceptual problems remain (PDF p. 104 to 105).

- **Sub-optimality.** An equilibrium only says no one gains alone. Both defecting in the Prisoner's Dilemma pays -3 each where both cooperating pays -1; in Chicken, (L,L) pays 6 each and is not even a correlated equilibrium.
- **Non-uniqueness.** Many equilibria with different payoffs, and learners must somehow land on the same one.
- **Incompleteness.** An equilibrium says nothing about histories it never produces. After a disturbance, nothing in it steers play back. Refinements such as subgame perfect equilibrium address this.

> **On deck.** Incompleteness on the water.
> A duel trained to equilibrium may never contain a brig run aground or crippled by a lost mast, because neither captain ever let it happen.
> On the phone a player gets there, and the captain's policy in those states was never shaped by the equilibrium.
> Training with random starts, random damage and occasional random actions keeps those states in the data.

## Pareto optimality

Pareto optimality narrows the set.
A joint policy π is Pareto-dominated by π′ if

$$
\forall i : U_i(\pi') \geq U_i(\pi) \;\; \text{and} \;\; \exists i : U_i(\pi') > U_i(\pi)
$$

and Pareto-optimal if nothing dominates it: no one can be made better off without making someone worse off.
In common-reward games all Pareto-optimal joint policies reach the maximum return.
In zero-sum games every joint policy is Pareto-optimal, so the idea says nothing there.

![Feasible expected joint returns in Chicken, Pareto frontier in red, Nash equilibria marked (Figure 4.4, PDF p. 106).](pdf:106:405,230,985,810)

The frontier runs from (7, 2) through (6, 6) to (2, 7).
The mixed Nash equilibrium near (4.66, 4.66) lies inside it, dominated.
A useful target is an equilibrium that is also Pareto-optimal.

## Social welfare and fairness

Pareto says nothing about the total or its split.
Welfare is the sum of returns, fairness the product:

$$
W(\pi) = \sum_{i \in I} \, U_i(\pi)
$$

$$
F(\pi) = \prod_{i \in I} \, U_i(\pi)
$$

A joint policy is welfare-optimal or fairness-optimal if it maximises the corresponding quantity.
Among policies of equal welfare, the product is largest when returns are equal: (1, 5), (2, 4) and (3, 3) all have welfare 6 and fairness 5, 8 and 9.
In Chicken only (6, 6) is both welfare-optimal and fairness-optimal.
Welfare-optimal implies Pareto-optimal; Pareto-optimal does not imply welfare-optimal, and fairness and Pareto are independent.
The product misbehaves when a return is 0 or negative (PDF p. 108).

> **On deck.** The squadron.
> With one shared reward, the hull health the sloop loses, the game is common-reward: every Pareto-optimal joint policy gives the maximum, and welfare and fairness add nothing.
> The hard part is credit assignment (chapter 7).
> Give each brig its own reward instead, the damage its guns deal minus the health it loses, and the game turns general-sum.
> The sloop needs about 17 brig hits to sink, so the splits (17, 0) and (9, 8) have the same welfare, 17 hits, but fairness 0 and 72.
> A joint policy where both brigs race for the same firing position and ram each other is Pareto-dominated by the same policy without the collision: both lose health for nothing.
> For the player only the welfare matters, the sloop sinking; fairness matters in training, where a selfish reward can pull both brigs to the same side of the sloop instead of covering both.

## No-regret

No-regret judges the learning run, not a single joint policy.
After episodes e = 1, ..., z with joint actions $a^e$, agent i's regret is what the best fixed action would have earned against what the others actually did:

$$
Regret_i^z = \max_{a_i \in A_i} \; \sum_{e=1}^{z} \left[ \mathcal{R}_i(\langle a_i, a_{-i}^e \rangle) - \mathcal{R}_i(a^e) \right]
$$

The agents have no-regret if

$$
\forall i : \lim_{z \to \infty} \frac{1}{z} \, Regret_i^z \leq 0
$$

In the book's ten Prisoner's Dilemma episodes (PDF p. 111), agent 1 earned -21; always defecting would have earned -15, so its regret is 6, or 0.6 per episode.
The same page extends the definition from actions to policies, for stochastic games and POSGs.
The weakness is the counterfactual: regret assumes the others would have played the same, which fails when they adapt, as a human player does.
No-regret also does not mean high return: in the Prisoner's Dilemma only constant defection has no regret.
Links to equilibria: with no external regret, the empirical play converges to the minimax solutions in zero-sum games and to the coarse correlated equilibria in general-sum games; with no internal regret, to the correlated equilibria (PDF p. 112, and PDF p. 180 for the algorithms).

## Complexity of computing equilibria

Minimax in two-agent zero-sum games and correlated equilibria in general-sum games are linear programs, solvable in polynomial time.
Finding a Nash equilibrium is not a linear program, because the policies must be independent.
It is a total search problem, since one always exists, and it is complete for the class PPAD, first for three or more agents (Daskalakis, Goldberg and Papadimitriou 2006, 2009), then for two (Chen and Deng 2006); the result covers ε-Nash for some bounds on ε.
No polynomial algorithm is known for any PPAD-complete problem.
Asking for an equilibrium with an extra property, such as Pareto optimality or a minimum welfare, is NP-hard.
So no MARL algorithm should be expected to find Nash equilibria efficiently in general; practical methods rely on the structure of particular games (PDF p. 112 to 116).

## The concepts side by side

| Concept | Games | Condition | Computing it | For the pirates |
| --- | --- | --- | --- | --- |
| Best response | any | maximise $U_i$ against fixed $\pi_{-i}$ | single-agent RL | the helm; exploitability test |
| Minimax | two-agent zero-sum | each maximises its worst case | linear program | the duel's yardstick, too strong to ship |
| Nash | general-sum | no gain from deviating alone | PPAD-complete | target of self-play |
| ε-Nash | general-sum | gain at most ε | PPAD-complete | what training actually reaches |
| Correlated | general-sum | no gain from disobeying a recommendation | linear program | a squadron run by one central policy |
| Coarse correlated | general-sum | no gain from a fixed action chosen in advance | linear program | where no-external-regret play ends up |
| Pareto-optimal | any | no one better off without someone worse off | NP-hard together with Nash | rule out brigs ramming each other |
| Welfare-optimal | general-sum | maximise the sum of returns | NP-hard together with Nash | the squadron sinks the sloop |
| Fairness-optimal | general-sum | maximise the product of returns | a refinement | balance per-brig rewards |
| No-regret | any, over many episodes | average regret goes to at most 0 | learning rule | judging a captain that adapts |

## Watch questions

1. The zero-sum duel has two minimax solutions with different brig policies. Can one give the brig a higher expected return than the other?
2. Why does a shared squadron reward make Pareto optimality, welfare and fairness say the same thing?
3. A captain learns online against the player and reaches no-regret. Why is that weaker evidence of a good captain than it sounds?
4. A fresh brig trained against a frozen sloop earns no more than the original brig did. Is the duel pair a Nash equilibrium?
5. A trained duel pair is a 1-Nash equilibrium. Does that mean its returns are close to those of a Nash equilibrium?
6. Why can the duel's minimax value be computed in polynomial time while no one expects MARL to find Nash equilibria efficiently in general?

### Answers

1. No. All minimax solutions of a two-agent zero-sum game give the same value; the policies can differ, the returns cannot.
2. With one reward every agent has the same return, so maximising the sum, the product or any agent's return is the same thing, and every Pareto-optimal policy reaches that maximum.
3. Regret compares against fixed actions replayed against the player's observed moves, but the player adapts to the captain, so the counterfactual is wrong; and no-regret can hold at a poor outcome, as constant defection in the Prisoner's Dilemma shows.
4. Not yet. The test must be repeated for every agent: freeze the brig, train a fresh sloop against it, and only if that sloop also gains nothing is the pair a Nash equilibrium.
5. No. In the book's Figure 4.2 game the only Nash equilibrium pays (100, 100), yet (B,D) is a 1-Nash equilibrium paying (1, 1), and the gap can be made arbitrarily large.
6. Minimax in a two-agent zero-sum game is a linear program. Finding a Nash equilibrium is not, because the policies must be independent; it is PPAD-complete and no polynomial algorithm is known for such problems.
