# 11. Cheat sheet

Symbols, algorithms and words, for the rest of the flight.
The notation follows the book's Summary of Notation (PDF p. 16 to 18); the last rows add symbols this guide used beyond it.

## Notation

Time is a superscript, the agent a subscript: $a_i^t$ is agent i's action at time t.

| Symbol | Meaning |
| ------ | ------- |
| $[x]_1$; $\langle a, b \rangle$ | 1 if x is true, else 0; a tuple of inputs |
| $I$; $-i$ | agents; all agents but i |
| $S$, $\bar{S}$ | states, terminal states |
| $A$, $A_i$; $a$, $a_i$ | joint and own action space; joint and own action |
| $O_i$, $o_i$; $r_i$ | agent i's observations; its reward |
| $\mathcal{T}$, $\hat{\mathcal{T}}$ | transition function; simulator |
| $\mathcal{O}_i$, $\mathcal{R}_i$ | observation and reward functions |
| μ; $\Gamma_s$ | initial state distribution; normal-form game for state s |
| $\Pi_i$; π, $\pi_i$; $\pi^*$ | policy space; joint and own policy; optimal or equilibrium policy |
| $h$, $h_i$; $\hat{h}$ | joint and own observation history; full history |
| γ; $u_i$, $U_i$ | discount; return, expected return |
| α; ε | learning rate; exploration rate |
| $\bar{\pi}_i$; $\hat{\pi}_j$ | averaged policy; model of agent j |
| $\mathbb{L}$; $\mathrm{BR}_i$ | learning algorithm; best responses |
| $V^\pi$, $Q^\pi$; $V^*$, $Q^*$ | value functions; optimal ones |
| $Value_i$ | equilibrium value of a normal-form game |
| θ; $\bar{\theta}$; ϕ | value, target network and policy parameters |
| $\mathcal{L}(\theta)$; $\mathcal{B}$, $B$; $\mathcal{D}_i$ | loss; batch, its size; replay buffer |
| $\mathcal{H}$; $z$ | entropy; centralised information |
| $\mathcal{X}$ | TD update target (chapter 2) |
| $\mathit{Adv}$, ρ | advantage; PPO's importance weight (chapter 6) |
| $W$, $F$, $Regret_i^z$ | welfare, fairness, regret (chapter 4) |
| $\delta_i^k$; $m_i$; ψ | PSRO mixture; representation of others; self-play view swap (chapter 8) |

Double duty: α is also IGA's probability (chapter 5), ε also ε-Nash and PPO's clip range, h a recurrent hidden state (chapter 6), ψ encoder parameters (chapter 8).

## The algorithms in one table

Training: on-policy, off-policy or model-based for one agent; chapter 7's modes for several.
Actions: "finite" needs a discrete set, "any" also takes the continuous helm.

| Name | Ch. | Agents | Based on | Training | Actions | Idea |
| ---- | --- | ------ | -------- | -------- | ------- | ---- |
| Value, policy iteration | 2 | one | value | model | finite | sweep Bellman equations |
| Sarsa, Q-learning | 2 | one | value | on-, off-policy | finite | target: action taken, or best |
| Shapley's value iteration | 5 | two | value | model | finite | minimax value replaces max |
| Central, independent Q-learning | 5 | many | value | central, decentralised | finite | joint actions; others as environment |
| Minimax-Q, Nash-Q, Correlated-Q | 5 | many | value | central | finite | solve each state's game |
| Fictitious play, JAL-AM | 5, 8 | many | agent models, value | decentralised | finite | best response to modelled others |
| IGA, WoLF, WoLF-PHC | 5 | two; many | policy | decentralised | finite | gradient ascent, faster when losing |
| Regret matching | 5 | many | regret | decentralised | finite | play positive regrets |
| DQN | 6 | one | value | off-policy | finite | target network, replay |
| REINFORCE, A2C, PPO | 6 | one | policy, actor-critic | on-policy | any | policy gradient; critic; clipped ratio |
| IDQN, IA2C, IPPO | 7 | many | value, actor-critic | decentralised | finite, any | one learner per agent |
| Centralised A2C, PPO | 7 | many | actor-critic | CTDE | any | critic sees z |
| COMA | 7 | many | actor-critic | CTDE | finite | counterfactual baseline |
| Pareto-AC | 7 | many | actor-critic | CTDE | finite | reach the Pareto-optimal equilibrium |
| VDN, QMIX, QTRAN | 7 | many | value | CTDE | finite | team value from utilities |
| SEAC | 8 | many | actor-critic | decentralised | any | share others' experience |
| MCTS, AlphaZero | 8 | two | search | self-play | finite | tree search, learned priors |
| PSRO, AlphaStar league | 8 | many | population | population | any | grow a pool of opponents |
| MAPPO, MADDPG, MA-POCA, not in the book | 7, 10 | many | actor-critic | CTDE | any | central PPO; deterministic actors; agents come and go |

## Glossary

- **Bootstrapping**: updating an estimate from other estimates (chapter 2).
- **Best response, Nash equilibrium**: maximising return against fixed others; everyone doing so at once (chapter 4).
- **Non-stationarity**: learners change each other's environment (chapter 5).
- **Credit assignment**: which action, and whose, earned a reward (chapters 5, 7).
- **CTDE**: training uses shared information; each policy acts on its own (chapter 7).
- **Parameter sharing**: one network for alike agents (chapter 8).
- **Self-play**: training against copies of oneself (chapter 8).
- **Exploitability**: what a best response gains against a policy (chapters 4, 8).
- **Domain randomisation**: varying the simulator to tolerate mismatch (chapter 10).
- **Reward hacking**: reward without the intended behaviour (chapter 10).
