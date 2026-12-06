# 10. The pirate playbook

This chapter turns the guide into a design: learned captains for artificial-pirate, and the first experiment that would show whether they are worth it.
It draws on chapters 1 to 9 and on two research reports written for the game on 2026-12-03: RL and MARL since 2021, and how naval games give enemies their logic.
Where a report marks a claim as unverified, seen only in a search summary, or its author's own estimate or inference, this chapter says so.

## Scripted or learned

Shipped games write their enemies by hand: state machines, behaviour trees, utility scores, and Reynolds' steering behaviours (1999), such as seek and arrival, for the rudder.
The naval report found almost nothing published on how enemy ships choose heading, side and range.

Players do not want the strongest captain.
World of Warships developers dropped a stronger co-op bot because it would "play for trades instead of charging forward"; players preferred bots that brawl.
Chapter 4 reached the same point from theory: a minimax captain is the wrong captain for a game.

Learned enemies have shipped in narrow roles.
GT Sophy (Wurman et al. 2022) drives throttle, brake and steering at 10 decisions a second and reached Gran Turismo 7 in 2023; not ramming had to be written into its reward.
In ARC Raiders (Embark, interview of 2026) RL drives only the locomotion of legged robot enemies; behaviour trees and utility AI decide where they go.
The RL report found no shipped game with RL ship combat, an absence in its searches, not proof.

So the pattern is a scripted decision over a learned motor skill.
Here it is the skill chapter 0 isolated: holding the target within 20 degrees of a loaded beam inside 90 m, out of the target's own arcs.

## The layered captain

Each pirate gets three layers above `SetInput`.

1. **The scripted layer** chooses the goal: approach, take a station on the beam, break off, flee. The naval report proposes a small state machine with utility scores, and a station beside the target's predicted position (its own design analysis). The side is drawn at random and held for a minimum time: chapter 3's head-on duel has only a mixed solution.
2. **The learned helm** turns the goal into throttle and rudder.
3. **The limiting layer** clamps the helm's outputs, takes the rudder when land or a friendly ship is close ahead, and holds the difficulty handicaps. Forza's Drivatar has such a layer between its learned driver and the car. It runs in training too, or the helm learns dynamics the game does not have.

The scripted helm stays, as a station-keeper with arrival steering: the fallback when an input leaves its training range, and the baseline to beat.
Only the engage goal is learned at first: approach and flee are plain seek and flee, while the close fight, where turn rate, arcs and reloads interact, is where a policy can earn its place.

> **On deck.** The sloop is 60 m away, 40 degrees off the brig's starboard bow; the starboard battery is loaded, the port one fired 2 s ago.
> The scripted layer is in engage, starboard side.
> The helm reads 22 numbers, among them range 60/90 = 0.67 and both reload timers, and outputs throttle 0.4 and full port rudder; the limiting layer finds nothing ahead and passes the call on.
> The brig turns at 20 degrees per second, so the 50 degree turn to put the sloop abeam takes about 2.5 s. The battery does not wait for it: 30 degrees in, about 1.5 s, the sloop is within 20 degrees of the beam and the next target check fires the volley.
> The sloop turns at 30 degrees per second, so it can turn away faster than the brig turns after it: holding the sloop in the arc is the hard part of the fight.

## The helm, settled

Chapters 1 to 7 illustrated with grids of 9 and 15 actions and varied observations. One design replaces them:

**Actions.** A Gaussian policy, two tanh means for throttle and steering and two learned standard deviations, clipped to [-1, 1] (chapter 6).
`SetInput` is continuous, and a 9-action grid steers in jumps a player can see; PPO and chapter 7's centralised critic take a Gaussian unchanged, while DQN, VDN and QMIX need the grid.
On the phone the helm plays the mean; variety comes from the scripted layer's draws.

**Algorithm.** PPO (chapter 6). The RL report reads the field since 2021 the same way: PPO with a centralised critic matched or beat value factorisation on the standard benchmarks (Yu et al. 2021), and independent PPO was competitive (de Witt et al. 2020).

**Observation.** Chapter 6's 20 inputs (own speed, steering, health, reload timers; the target's range, bearing, heading, speed, health; 8 land rays) plus the seconds since each enemy battery fired, which a player sees as a volley: 22 numbers, egocentric, scaled to about [-1, 1].
No wind while it changes no speed.

**Rate and horizon.** 4 decisions a second, the batteries' targeting interval, as in chapters 1 and 6 (the report suggests 5 to 10).
γ = 0.99 looks about 25 s ahead (chapter 1): a turn now for a broadside after the reload.

**Episode.** Random starts 100 to 300 m apart, random headings and islands; it ends at a sinking or after 3 minutes, 720 decisions.
The game has no clock, so a time-out is not terminal: the critic's value of the last state stands in for the rest, a common practice the book does not cover.

**Reward.** Per decision, in hull fractions, with the book's indicator:

$$
r^t = d_{\mathrm{dealt}}^t - d_{\mathrm{taken}}^t - c \, [\mathrm{collision}^t]_1 - g \, [\mathrm{aground}^t]_1
$$

plus 1 for sinking the target and -1 for being sunk; a brig hit on the sloop is worth 0.06. No shaping at first.
A reward for time on the beam is the obvious term and the obvious trap: OpenAI's CoastRunners boat (2016) circled a lagoon collecting points instead of finishing its race, and a brig paid for beam time could circle the anchored brig at 89 m, where most balls splash, for the whole episode.
If learning stalls without it, cap it below one five-hit broadside, 0.3, per fight: 0.3 / 720, about 0.0004 a step.

> **On deck.** A full-speed collision costs the sloop about 25% of its hull and the brig about 7%: the split follows mass.
> With c = 0, the brig scores 0.25 - 0.07 = +0.18 per ram, three hits' worth, with no arc or reload to manage. GT Sophy turned "notably more aggressive" when its collision penalties were removed.
> With c = 0.3 a ram nets -0.12.
> The sloop-side opponents in training get no such penalty: players ram, and the captain must learn to meet it.

## Training

**Simulator.** Unity ML-Agents (package 4.x, still released in 2026) uses the real physics and has PPO, MA-POCA, self-play, curriculum and randomisation built in; its costs are slow stepping and a trainer pinned to Python 3.10 and PyTorch up to 2.8, per the report.
The other route ports the ship model to Python or JAX: speed easing, yaw rate, steering smoothing, target checks, ball flight with lead and scatter, damage, collisions, islands.
Compiled JAX training has been reported 10 to 14 times faster than standard implementations for one run, and thousands of times faster with runs vectorised (PureJaxRL, Lu 2023, the author's blog; JaxMARL, Rutherford et al. 2023).
The report estimates that a port turns days of training into minutes or hours, and, again as an estimate, suggests it first with ML-Agents as fallback: the ship model is small, and reward iteration is where the time goes.
The cost is two simulators that must agree: replay the same inputs in both and compare tracks and hit rates.

**Domain randomisation.** Vary turn rate and speed by 10 to 20% per episode, as the report suggests, to cover the gap between port and Unity.
A sailed wind would add the wind angle to the observation and need a retrain: this helm has never met a speed that depends on heading.

**Curriculum.** The four examples are the order of work: helm, duel, squadron, fleet, each starting from the last one's weights.
Inside a stage, mix scenarios rather than order them: GT Sophy kept all its scenarios present from the start, and SMACv2 (Ellis et al. 2022) found that on many fixed SMAC maps a policy reading only the clock reached non-trivial win rates (chapter 9).

## Opponents

- **Scripted.** The anchored brig, `CircleHelm` and the station-keeper, in every stage; a helm trained against `CircleHelm` alone learns that circle.
- **Self-play.** Chapter 8's egocentric trick: one network steers brig and sloop, ship type in the input, ψ swapping own and enemy; past snapshots in a pool Π. Sophy shows the cost of a narrow pool: trained only against the built-in AI it became too aggressive.
- **A small league.** Chapter 8's main captain, a sloop exploiter free to ram and hide behind islands, a few styles, opponents drawn by PFSP with $f_{hard}$. The report judges a full AlphaStar league unnecessary here.
- **A human-like sloop.** A policy cloned from the developer's own sailing: the report proposes such cloning for style, here it serves as an opponent.

## Many ships

**The squadron.** Two brigs share one network with an agent index, since the best hunt has distinct roles (chapter 8).
Each actor reads its 22 inputs plus the ally's range and bearing; the critic reads the full state z (chapter 7).
That is MAPPO, which chapter 7 notes the book does not describe; independent PPO comes first as the baseline.
The reward is common: the sloop's hull lost, minus both brigs' losses and penalties.
Not QMIX: chapter 7's pincer is not monotonic, and QMIX needs the grid.

**The fleet.** One network for every pirate, with a one-hot ship type and battery inputs padded to four, zero where absent (chapter 9).
Ships sink and return after 60 s, which strains a fixed agent set (chapter 3); MA-POCA (Cohen et al. 2021, in ML-Agents) uses an attention critic so agents can leave and join mid-episode; with MAPPO, the simple fix is fixed critic slots with an alive flag.

**Forts** stay scripted, part of the environment (chapter 5); the observation gains the nearest fort's range, bearing and silenced flag.
A fort outranges the sloop, 120 m to 90 m, so luring the sloop under one is a goal for the scripted layer.

## Difficulty and evaluation

**Difficulty.** The report's estimate is that handicaps need no retraining: fewer decisions a second, delayed observations, action noise, a clamp on rudder or throttle, a blend with the scripted helm.
But a network handles only the handicaps it met, so randomise them in training.
Or a skill input sampled in training, as in EA's MultiGAIL personas (Ahlberg et al. 2023).
Readability belongs to the scripted layer: a break-off after each pass, a visible tell before a turn to the beam (the naval report's inference from Sunless Sea's warnings).
Otherwise the brig, turning twice as fast, could sit off the sloop's bow, where no sloop gun bears (chapter 5).

**Evaluation.** Win rate and damage ratio against each scripted opponent and frozen snapshot, over several seeds (chapter 2).
Across the pool, an Elo rating, as Unity's DodgeBall demo (2021) tracked (not in the book): captain i is expected to score

$$
E_i = \dfrac{1}{1 + 10^{(R_j - R_i)/400}}
$$

against j, and after a game moves its rating $R_i$ by K times the score minus $E_i$.
Beside them: time on the beam, engagement range, groundings, collisions; chapter 4's exploitability test; playtests on the phone, judged apart from win rate.

## On the phone

The actor is 22 → 64 → 64 → 2: about 5,800 weights, 23 KB, 5,600 multiply-adds a decision, so ten ships at 4 decisions a second cost about 225,000 a second.
At 60 fps a decision period is 15 frames, so up to 15 ships can each decide in a frame of their own.
Sentis, Unity's inference package, imports ONNX, and its docs say the CPU backend beats the GPU for small models.
A hand-written C# pass is three matrix-vector products with buffers allocated at load: nothing allocated per frame.
The report estimates both negligible but memory and battery unmeasured; the phone's frame time decides.

## The design in one table

| Part | Choice | Main reason |
| ---- | ------ | ----------- |
| Split | scripted goal, learned engage helm, limiting layer | the pattern that has shipped |
| Actions | Gaussian throttle and steering | `SetInput` is continuous |
| Algorithm | PPO; MAPPO for groups | continuous actions, report's default |
| Observation | 22 egocentric inputs | chapter 6 plus enemy reloads |
| Rate, γ | 4 a second, 0.99 | target checks, 25 s horizon |
| Reward | damage dealt minus taken, penalties, ±1 | ramming and loops |
| Simulator | Python or JAX port, parity-tested | fast reward iteration |
| Opponents | scripted ships, snapshots, small league | narrow pools bias behaviour |
| Many ships | shared network, index and type, central critic | chapters 7 and 8 |
| Difficulty | handicaps randomised in training | one network, many levels |
| Phone | MLP, CPU, staggered decisions | no allocations per frame |

## Risks and a first experiment

It could fail because the helm exploits a quirk of the port, the reward is gamed unseen, the captain is strong but unreadable, self-play narrows it, iteration costs one developer too much, or a sailed wind resets the work.

The smallest experiment that tells:

1. Write the scripted station-keeper, needed anyway as fallback and baseline.
2. Port the duel to Python or JAX without islands; pass the parity test.
3. Train the engage helm with PPO against the three scripted ships, five seeds, a compute budget fixed in advance.
4. Compare it with the station-keeper on win rate, damage ratio and time on the beam; watch replays for hacks.
5. Run the weights through a C# pass in the game, then once on the phone.

The report proposes a stop point, as its author's estimate: before any squadron work, the learned helm must beat the scripted helm and be rated more fun in playtests.
If the station-keeper alone is fun to fight, that is also an answer.

## Watch questions

1. A helm trained at 4 decisions a second ships at 2 a second as the easy setting, and zigzags. Why, and what is the fix?
2. Why a centralised critic with PPO for the squadron, rather than QMIX?
3. The learned helm beats the station-keeper 70% of the time, but playtesters prefer the station-keeper. Which result decides?
4. The helm is paid for each decision it holds the sloop on the beam. How could it collect that reward without winning fights?
5. Why is the 3-minute time-out of an episode not treated as terminal, and what stands in for the rest of the return?
6. Why does the limiting layer run in training too, and not only in the shipped game?

### Answers

1. Each output is held twice as long, so turns overshoot: these are not the dynamics it trained on. Randomise the decision interval in training, or give it as an input.
2. QMIX needs a discrete grid and a monotonic mix; the pincer's value flips sign with the partner's choice (chapter 7). A Gaussian actor with a full-state critic has neither limit.
3. The playtest: the game wants a captain players enjoy beating. Change the scripted and limiting layers first (break-offs, tells, delays): no retraining.
4. It could circle the anchored brig at 89 m, where most balls splash, for the whole episode, as OpenAI's CoastRunners boat circled for points instead of finishing its race. If such a term is needed, cap it below one five-hit broadside per fight.
5. The game has no clock, so the fight does not really end at 3 minutes. The critic's value of the last state stands in for the rest, a common practice the book does not cover.
6. Otherwise the helm learns dynamics the game does not have, since the clamps and the rudder takeover change what its outputs do.
