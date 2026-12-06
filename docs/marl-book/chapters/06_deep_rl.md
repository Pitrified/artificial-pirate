# 6. The deep RL toolbox

Tables cannot hold a sea: the helm's state is made of real numbers, and a captain must act well in positions it has never seen.
This chapter gives the tools the MARL methods of the next chapters are built from: neural networks and their training, deep Q-networks, and policy gradients up to PPO.
It follows the book's chapters 7 and 8 (PDF p. 190 to 247) and ends with a sketch of a brig captain's network on a phone.

## Why tables are not enough

A table grows with the number of states and updates each entry only when its state is visited, so nothing learned carries over to similar states (PDF p. 190 to 192).
In a continuous world almost no state is visited twice: the agent must generalise.

Function approximation replaces the table by a function $f(x; \theta)$ with parameters $\theta \in \mathbb{R}^d$, trained so that $f(x;\theta) \approx f^*(x)$ for the target function $f^*$.
The simplest form is linear in a fixed feature vector $x(s)$:

$$
\hat{V}(s;\theta) = \theta^\top x(s) = \sum_{k=1}^{d} \theta_k x_k(s)
$$

It generalises, but only as well as the hand-made features allow (PDF p. 192 to 193).
Deep learning learns the features too.

> **On deck.** The helm's state holds the two ships' positions, headings and speeds, the brig's health and its two batteries' reload clocks.
> Cut range into 10 m bins out to 200 m, the bearing to the sloop into 24 bins of 15 degrees, her heading relative to the brig into 24 more, and two speeds into 5 bins each: that is already 20 × 24 × 24 × 25 = 288,000 cells before health, reloads or islands.
> Worse, the table learns nothing about the sloop at 82 m on the starboard beam from a fight where she was at 88 m.
> A network sees both as nearby inputs and gives them nearby values.

## Feedforward networks

A feedforward network, or multi-layer perceptron (MLP), is a chain of layers (PDF p. 194 to 198).
Each unit computes a weighted sum of its inputs plus a bias, then applies a non-linear activation function $g$.
Stacking the units of layer $k$ gives a matrix product:

$$
f_k(x_{k-1}; \theta^k) = g_k\left(W_k^\top x_{k-1} + b_k\right)
$$

with weight matrix $W_k$ and bias vector $b_k$; the network is the composition $f(x;\theta) = f_3(f_2(f_1(x;\theta^1);\theta^2);\theta^3)$.
The non-linearity is what makes depth useful: a composition of linear maps is still linear.

The common activation functions (table and plots on PDF p. 196 and 197):

| Name | $g(x)$ | Use |
| ---- | ------ | --- |
| ReLU | $\max(0, x)$ | default for hidden layers |
| Leaky ReLU | $\max(cx, x)$, $0 < c < 1$ | ReLU with a small slope below zero |
| ELU | $x$ if $x > 0$, else $\alpha(e^x - 1)$ | a smooth ReLU |
| tanh | $(e^{2x} - 1) / (e^{2x} + 1)$ | outputs in (−1, 1) |
| sigmoid | $1 / (1 + e^{-x})$ | outputs in (0, 1) |

ReLU stays close to linear, which helps gradient descent.
tanh and sigmoid mostly bound an output, which suits a ship whose controls live in [−1, 1].

## Training a network

Training repeats one loop (figure on PDF p. 198): sample a batch of inputs and targets, run the forward pass, compute the loss, backpropagate its gradient, and step the parameters.

**Loss.** A differentiable function $\mathcal{L}(\theta)$ to minimise (PDF p. 199 to 200).
With known true values it is the mean squared error.
In RL the true values are unknown, so temporal-difference learning supplies a bootstrapped target from a batch of transitions $(s_i, r_i, s_i^{\prime})$:

$$
\mathcal{L}(\theta) = \frac{1}{B} \sum_{i=1}^{B} \left( r_i + \gamma \hat{V}(s_i^{\prime};\theta) - \hat{V}(s_i;\theta) \right)^2
$$

**Gradient descent.** The gradient $\nabla_\theta \mathcal{L}(\theta)$ points where the loss grows fastest, so we step the other way with a learning rate α, typically between $10^{-5}$ and $10^{-2}$ (PDF p. 200 to 201).
Vanilla gradient descent uses the whole data set per step, which is slow; stochastic gradient descent (SGD) uses one sample, which is noisy.
Mini-batch gradient descent sits between them, with a batch $\mathcal{B}$ of $B$ samples drawn uniformly from the data $\mathcal{D}$:

$$
\theta \leftarrow \theta - \alpha \nabla_\theta \mathcal{L}(\theta \mid \mathcal{B})
$$

Common batch sizes run from 32 to about 1,000; in the book's toy fit, a batch of 32 was nearly as stable as the full data set (figure on PDF p. 202).

**Optimisers.** Momentum averages past gradients to speed up steps that keep pointing the same way; adaptive methods tune the learning rate as they go.
None wins everywhere, but Adam (Kingma and Ba 2015) is the usual default (PDF p. 203).

**Backpropagation.** The network is a composition, so the chain rule gives the gradient of every parameter in one backward pass from the output layer to the input (PDF p. 203 to 204).
Deep learning libraries do this automatically.

Convolutional networks, for images, are on PDF p. 205 to 207; the helm's inputs are a short vector, so this guide skips them.

## Recurrent networks

A feedforward network needs a fixed-size input, but a partially observed agent should condition on its history of observations, which grows every step.
A recurrent network (RNN) reads one input per step and carries a hidden state forward as memory (PDF p. 207 to 209):

$$
h^t = f(x^t, h^{t-1}; \theta)
$$

with $h^0$ a zero vector at the start of each sequence.
(Here $h$ is the network's hidden state; elsewhere the book uses it for the observation history.)
Training through long sequences multiplies many Jacobians, so gradients vanish or explode.
The gated cells in common use, LSTMs and GRUs, learn when to keep and when to discard what the hidden state holds.

## Deep Q-networks

Replace the Q-table by a network that takes the state and outputs one value per discrete action (PDF p. 213 to 215).
The loss is the squared error between $Q(s^t, a^t;\theta)$ and a target $y^t$.
Two details: the target is just $r^t$ when $s^{t+1}$ is terminal, since a network can output non-zero values for terminal states, and no gradient flows through the target.
This naive deep Q-learning has two problems.

**Moving targets.** The target uses the same network that is being trained, and a network generalises: one update shifts the values of every state, so the target moves faster than in a table (PDF p. 216).
Off-policy learning, function approximation and bootstrapping together form the "deadly triad" (Sutton and Barto 2018; van Hasselt et al. 2018): the max in the target can push up the value of an action the behaviour policy never takes, nothing corrects it, and the estimates can diverge.
The fix is a **target network** with parameters $\bar{\theta}$, a copy of the main network that is updated only by copying $\bar{\theta} \leftarrow \theta$ at a fixed interval:

$$
y^t = r^t + \gamma \max_{a'} Q(s^{t+1}, a'; \bar{\theta})
$$

**Correlated samples.** Consecutive transitions are not independent, and the data distribution shifts as the policy changes.
A network trained on a run of similar episodes specialises to them and forgets the rest, which is called catastrophic forgetting (PDF p. 218 to 219).
The fix is a **replay buffer** $\mathcal{D}$: a first-in-first-out store of past transitions, from which each update samples a random mini-batch.
The stored data come from older policies, so the buffer works only for off-policy methods such as Q-learning.

Deep Q-networks (DQN; Mnih et al. 2015) combine both (Algorithm 12, PDF p. 220):

$$
\mathcal{L}(\theta) = \frac{1}{B} \sum_{k=1}^{B} \left( y^k - Q(s^k, a^k; \theta) \right)^2
$$

![Figure 8.3: the single-agent foraging grid and the learning curves of deep Q-learning, with a target network, with a replay buffer, and full DQN (PDF p. 221).](pdf:221:195,230,1210,725)

In the book's 8 by 8 grid world, neither addition alone is enough: only full DQN climbs steadily to near-optimal returns within 100,000 steps (PDF p. 221 to 222).

DQN still overestimates values, because the max picks the action whose estimate happens to be too high.
Double DQN (van Hasselt, Guez and Silver 2016) lets the main network choose the next action and the target network value it; its target appears in many MARL methods.
Further extensions, combined in Rainbow, are on PDF p. 223.

> **On deck.** DQN needs a finite action set, so the helm's two continuous controls must be cut into a grid: throttle in {0, 0.5, 1} times steering in {−1, 0, 1} gives 9 actions.
> Now suppose the training sloop breaks away to port in some fights and to starboard in others.
> Without a replay buffer, each update sees only the last few seconds of one fight, so the network drifts toward whichever side it met last and forgets the other.
> A buffer of 10,000 transitions holds about 14 three-minute fights at 4 decisions a second, so both kinds of fight land in every random batch.

## Policy gradients

Policy gradient methods learn the policy itself, as a network with parameters ϕ (the book keeps θ for values and ϕ for policies).
Two gains (PDF p. 224 to 225): the policy can be any distribution, which matters when the best play is mixed, as in Rock-Paper-Scissors; and it can cover continuous actions, for example a Gaussian whose mean and standard deviation are network outputs.
The book itself sticks to discrete actions.
For discrete actions, the network outputs a preference $l(s,a;\phi)$ per action and a softmax turns them into probabilities:

$$
\pi(a \mid s; \phi) = \frac{e^{l(s,a;\phi)}}{\sum_{a' \in A} e^{l(s,a';\phi)}}
$$

**The policy gradient theorem.** Changing ϕ changes both the actions and the states the agent visits, and the state distribution depends on unknown dynamics.
The theorem (Sutton and Barto 2018) gives the gradient of the expected return $J(\phi)$ without that dependence (PDF p. 226 to 228):

$$
\nabla_\phi J(\phi) \propto \mathbb{E}_{s \sim \Pr(\cdot \mid \pi),\, a \sim \pi(\cdot \mid s;\phi)} \left[ Q^\pi(s,a) \nabla_\phi \log \pi(a \mid s;\phi) \right]
$$

Read it as: make action $a$ more likely in proportion to how good it is.
The expectation is under the current policy, so the data must be **on-policy**: data from older versions of the policy, and so a replay buffer, cannot be used directly.

**REINFORCE** (Williams 1992) plays a full episode and uses the observed discounted return $u^t$ from step $t$ as a Monte Carlo sample of $Q^\pi$ (PDF p. 229 to 230).
Those returns depend on every later action and transition, so they are unbiased but noisy, and so are the gradients.
Subtracting a **baseline** $b(s)$ leaves the expected gradient unchanged, because $\sum_a \nabla_\phi \pi(a \mid s;\phi) = \nabla_\phi 1 = 0$, but lowers its variance (derivation on PDF p. 230 to 231).
A learned state value is the usual choice:

$$
\mathcal{L}(\phi) = -\frac{1}{T} \sum_{t=0}^{T-1} \left( u^t - V(s^t;\theta) \right) \log \pi(a^t \mid s^t; \phi)
$$

with $V$ trained by mean squared error against $u^t$.

## Actor-critic and A2C

Actor-critic methods train a policy, the actor, and a value function, the critic, side by side, and let the critic bootstrap the return (PDF p. 231 to 233).
The actor can then update every step, and the estimate has lower variance, at the price of bias while the critic is wrong.
N-step returns trade between the two: sum N real rewards, then bootstrap with $\gamma^N V(s^{t+N})$.
N = 1 has low variance and high bias, N = T is Monte Carlo; N = 5 or 10 is common (figure on PDF p. 233).

The **advantage** says how much better action $a$ is than the policy's average in $s$:

$$
\mathit{Adv}^\pi(s,a) = Q^\pi(s,a) - V^\pi(s)
$$

With a critic only, the one-step estimate for a non-terminal next state is

$$
\mathit{Adv}(s^t,a^t) = r^t + \gamma V(s^{t+1}) - V(s^t)
$$

and $r^t - V(s^t)$ when $s^{t+1}$ is terminal (PDF p. 234).
Advantage actor-critic (A2C; Mnih et al. 2016) minimises two losses (Algorithm 14, PDF p. 235):

$$
\mathcal{L}(\phi) = -\mathit{Adv}(s^t,a^t) \log \pi(a^t \mid s^t;\phi)
$$

$$
\mathcal{L}(\theta) = \left( y^t - V(s^t;\theta) \right)^2
$$

with the critic target $y^t = r^t + \gamma V(s^{t+1};\theta)$, or $r^t$ at the end.
The full A2C adds N-step returns, parallel environments and an **entropy** term in the actor loss, which keeps the policy from turning near-deterministic too early (PDF p. 236):

$$
-\mathcal{H}(\pi(\cdot \mid s;\phi)) = \sum_{a \in A} \pi(a \mid s;\phi) \log \pi(a \mid s;\phi)
$$

> **On deck.** Give the helm a reward of the hull fraction it knocks off the sloop, minus what it loses.
> A broadside of 9 hits is worth 9 × 0.06 = 0.54 of the sloop's hull, but it lands only after a long turn to bring the beam round, and reloading takes 5 s.
> Under REINFORCE, every rudder choice in a three-minute fight is credited with the same noisy return, lucky splashes and all.
> The critic answers a sharper question: was this turn better than what the brig usually does from here?
> Once the critic has learned what such positions are worth, a turn that brings the sloop inside 20 degrees of the beam at 50 m gets a positive advantage at once, before the volley lands.

## PPO

Even a small gradient step can change a policy a lot and lower its returns.
TRPO (Schulman et al. 2015) bounds each step to a trust region, at a high cost per update; proximal policy optimisation (PPO; Schulman et al. 2017) gets a similar effect cheaply (PDF p. 236 to 238).
It keeps the probabilities $\pi_\beta$ of the policy that collected the data and forms the importance sampling weight

$$
\rho(s,a) = \frac{\pi(a \mid s;\phi)}{\pi_\beta(a \mid s)}
$$

which is 1 while the policy has not moved.
The weight lets PPO reuse one batch for several epochs, and clipping it bounds how far each batch can move the policy.
The clipped actor loss, in full, writing $\rho^t$ for $\rho(s^t,a^t)$ and $\mathit{Adv}^t$ for $\mathit{Adv}(s^t,a^t)$ (the book's equation 8.43 spells both out):

$$
\mathcal{L}(\phi) = -\min\left( \rho^t\,\mathit{Adv}^t,\; \mathrm{clip}\left(\rho^t, 1-\epsilon, 1+\epsilon\right) \mathit{Adv}^t \right)
$$

Here ε is the clip range, not the exploration rate (the book uses the same letter).
With a positive advantage, the gain stops once the action's probability has risen by a factor $1+\epsilon$; with a negative one, once it has fallen by a factor $1-\epsilon$.
The critic loss is the same as in A2C, and in practice PPO is run with N-step returns, entropy and parallel environments (Algorithm 15, PDF p. 237).

![Figure 8.6: REINFORCE, A2C and PPO on the foraging grid (PDF p. 239).](pdf:239:345,230,1060,700)

On the book's grid, with networks of two hidden layers of 32 ReLU units, A2C and PPO reached optimal returns in every run within 60,000 steps, and PPO, with ε = 0.2 and 4 epochs per batch, learned slightly faster.
REINFORCE without a baseline stayed noisy throughout (PDF p. 238 to 239).

| Method | Learns | Data | Return estimate |
| ------ | ------ | ---- | --------------- |
| DQN | Q-network, discrete actions | off-policy, replay buffer | one-step, target network |
| REINFORCE | policy (with optional baseline) | on-policy, whole episodes | Monte Carlo |
| A2C | actor and critic | on-policy, each step | N-step bootstrap |
| PPO | actor and critic | on-policy batch, several epochs | N-step bootstrap, clipped ratio |

On-policy methods cannot use a replay buffer, so they get large, varied batches from K copies of the environment run in parallel, synchronously or asynchronously (PDF p. 239 to 244).

## Observations, states and histories

Everything above assumed the agent sees the full state.
When it sees only an observation, its value and policy should depend on the history $h^t = (o^0, \dots, o^t)$ (PDF p. 244 to 245).
Concatenating the history gives an input that grows every step; padding it to the longest episode gives a huge, mostly empty vector.
The practical answer is a recurrent network: feed one observation per step and let the hidden state, zeroed at the start of each episode, summarise the rest.
With that change, every algorithm in this chapter applies to partially observable problems; GRUs and LSTMs are the usual cells.

> **On deck.** A single snapshot of the sloop does not say whether her guns are loaded.
> If the brig saw her fire her port broadside 2 s ago, it knows that side is empty for 3 s more and can cross her beam safely; a snapshot captain cannot know this.
> There are two fixes: add the fact to the observation (seconds since each enemy battery fired), or give the captain a GRU and let it remember.
> The first is cheaper when the missing fact can be named.

## The helm: a captain on a phone

What would a learned brig captain look like in the game?
The whole action is one call, `SetInput(throttle, steering)`, so the policy outputs two numbers in [−1, 1].
A plausible observation, all relative to the brig and scaled to about [−1, 1]:

| Group | Inputs | Count |
| ----- | ------ | ----- |
| Own ship | speed / 8 m/s, current steering, hull health, port and starboard reload left / 5 s | 5 |
| Target | range / 90 m, sine and cosine of its bearing from the bow, sine and cosine of its heading relative to ours, speed, health | 7 |
| Land | distance along 8 rays around the hull, capped at 100 m | 8 |

Bearings go in as sine and cosine so that 359 and 1 degrees are close inputs.
The wind is seen, not sailed, so it stays out until it changes speed.

The actor is a small MLP: 20 inputs, two hidden layers of 64 ReLU units, and 2 tanh outputs that are the means of a Gaussian for throttle and steering, with two learned standard deviations.
That is 20 × 64 + 64 + 64 × 64 + 64 + 64 × 2 + 2 = 5,634 weights and biases, plus the two deviations.
The critic has the same shape with one linear output; it is used only in training, so it never ships.
PPO is a natural first choice: the book's grid results favour it, and with a Gaussian policy (PDF p. 225) its losses keep their form, with π(a | s) read as a density.

> **On deck.** The batteries look for a target every 0.25 s, so let the captain decide at the same rate: 4 forward passes a second.
> One pass is about 5,600 multiply-adds, and the weights take 5,634 × 4 bytes, about 22 KB.
> A fleet of 10 learned captains costs about 225,000 multiply-adds a second, under 4,000 per frame at 60 fps.
> In C# with buffers allocated once at load, the pass allocates nothing per frame, as the game requires.
> Those are the arithmetic counts, through Sentis or a hand-written loop; whether they show in the frame time is for a run on the phone to say.
> Training is the expensive part, and it runs off the phone, in many parallel copies of the sea.

## Watch questions

1. The helm is trained with DQN on 9 discrete actions and no target network. Its Q-values keep growing past anything the reward could produce. What is happening, and which two changes from this chapter should fix it?
2. Why can PPO reuse each batch for several epochs while REINFORCE must throw its data away after one update?
3. The brig's observation has the sloop's position and heading but not her velocity. Would an MLP captain still work? What would you change?
4. The helm's network has two hidden layers of 64 units, but every activation function is removed. What can it represent compared with a single linear layer, and why?
5. After many updates the helm picks the same one of its 9 actions almost every time, and its returns have stopped rising. Which term of the A2C and PPO losses is meant to prevent this, and how?
6. A broadside lands a few seconds after the rudder choices that set it up. For the helm's critic, what does a one-step return trade against a 10-step return?

### Answers

1. The deadly triad: off-policy data, function approximation and bootstrapping push up the values of actions the behaviour policy rarely takes, and the max in the target spreads the error. A target network steadies the target and a replay buffer breaks the correlation between samples; the book's grid needed both (PDF p. 216 to 222).
2. The policy gradient theorem needs on-policy data. PPO corrects for the drift with the importance weight ρ and clips it, which removes any gain from moving an action's probability by more than a factor 1 ± ε per batch. REINFORCE has no such correction, so data from an older policy would bias its gradient.
3. Not well: speed and turn rate cannot be read from one snapshot, so the state is only partially observed. Add the velocity (or the previous observation) to the input, or use a recurrent network.
4. Nothing more: a composition of linear maps is still linear, so the extra layers add no depth. The non-linear activation is what makes depth useful.
5. The entropy term in the actor loss. It is the negative entropy of the policy, so minimising it favours spread-out action probabilities and keeps the policy from turning near-deterministic too early, while other actions can still be tried.
6. The one-step return has low variance but high bias, since it leans on the critic's value of the next state, which is wrong early in training. The 10-step return sums 10 real rewards (2.5 s at 4 decisions a second), so it is less biased and reaches closer to the broadside, but it is noisier.
