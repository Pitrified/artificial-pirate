# MARL for Pirates: the plan

A 50 to 100 page EPUB that takes the reader from zero to working knowledge of multi-agent reinforcement learning (MARL),
summarising Albrecht, Christianos and Schaefer, *Multi-Agent Reinforcement Learning: Foundations and Modern Approaches* (MIT Press, 2024),
and applying every idea to one game: artificial-pirate, a naval game for Android phones.

The reader wrote a master's thesis on multi-agent RL about five years ago and has not touched the field since.
The book is read on a long flight with no internet: it must stand on its own.
Where the summary leaves something out, it names the PDF page to open; the reader has the PDF.

Keep it tight: about 22,000 words in all.
Explain each idea once, plainly, with its formula and one example from the game.

## Files

- `chapters/NN_slug.md`: one file per chapter, built in name order. A writer touches only its own file.
- `./build check chapters/NN_slug.md`: renders that chapter's formulas and figures, counts words, flags dashes; must report 0 errors.
- `./build figure PAGE x0,y0,x1,y1 /some/path.png`: renders a crop of a PDF page to preview it.
- `./build book`: the whole EPUB, into `dist/`.
- The PDF: `../Albrecht, Christianos, Schaefer - Multi-Agent Reinforcement Learning.pdf`, 395 pages.
  PDF page = printed book page + 29. Always cite **PDF pages** ("PDF p. 118"), never printed page numbers.
  Text: `pdftotext -layout -f N -l M "<pdf>" -`. Formulas come out scrambled in text, so look at the page as an image before writing a formula down:
  `pdftoppm -png -singlefile -f N -l N -scale-to-x 1400 -scale-to-y -1 "<pdf>" /tmp/.../pN` and read the PNG.

## Table of contents

| File | Title | Book source (PDF pages) | Words |
| ---- | ----- | ----------------------- | ----- |
| `00_before_you_board.md` | Before you board | the game; how to read this | 900 |
| `01_one_ship.md` | One ship on an empty sea | 2.1 to 2.4 (48 to 57): RL, MDPs, returns, policies, value functions, Bellman equations | 2000 |
| `02_learning_to_sail.md` | Learning to sail | 2.5 to 2.9 (57 to 71): dynamic programming, TD learning, Sarsa and Q-learning, learning curves | 1800 |
| `03_two_ships.md` | Two ships: games | 1.1 to 1.5 (30 to 44) briefly, then ch. 3 (72 to 89): normal-form, repeated, stochastic and partially observable stochastic games, communication, knowledge assumptions | 1800 |
| `04_what_winning_means.md` | What winning means | ch. 4 (90 to 117): joint policy and expected return, best response, minimax, Nash, epsilon-Nash, correlated equilibria, limits of equilibria, Pareto, welfare and fairness, no-regret, complexity | 2200 |
| `05_first_steps.md` | First steps in MARL | ch. 5 and 6 (118 to 187): learning process, convergence types, single-agent reductions (central and independent learning), the four challenges, joint-action learning, agent modelling, policy-based learning (WoLF), no-regret learning | 2800 |
| `06_deep_rl.md` | The deep RL toolbox | ch. 7 and 8 (190 to 247): function approximation, neural networks, gradient descent, recurrent networks; DQN, target networks, replay; policy gradient, REINFORCE, A2C, PPO; observations and histories | 2800 |
| `07_many_hands.md` | Many hands on the helm | 9.1 to 9.5 (248 to 294): training and execution modes, CTDE, independent learning, multi-agent policy gradient and centralised critics (MAPPO, MADDPG), value decomposition (VDN, QMIX and successors) | 2800 |
| `08_rivals_and_leagues.md` | Rivals, crews and leagues | 9.6 to 9.10 (295 to 333): agent modelling with networks, homogeneous agents and parameter sharing, self-play in zero-sum games, population-based training (PSRO, AlphaStar's league) | 2200 |
| `09_the_shipyard.md` | The shipyard | ch. 10 and 11 (334 to 365): the agent-environment interface, MARL networks in code, practical tips, presenting results, choosing and knowing environments | 1500 |
| `10_pirate_playbook.md` | The pirate playbook | everything before, plus the two research reports | 2500 |
| `11_cheat_sheet.md` | Cheat sheet | notation, the algorithms in one table, a glossary | 800 |

## The game

artificial-pirate is a 3D naval game for Android phones, built in Unity 6, played in landscape.
The player sails a ship with one virtual stick across a generated sea of islands, villages and forts.
These are the facts a chapter may use; do not invent other mechanics.

**Ships.** Four types: the sloop (the player's usual ship, 6 guns a side), the brig (9 a side), the frigate (13 a side, plus two bow chasers and two stern guns), the giant (31 a side on two decks, plus chasers and stern guns).
Movement is kinematic, not physical: speed eases toward `MaxSpeed * throttle` (reverse at 0.3 of that), and the ship yaws at a fixed rate at full rudder, with the steering input smoothed.
Per type, top speed, acceleration and turn rate: sloop 8 m/s, 4 m/s², 30°/s; brig 7 m/s, 2 m/s², 20°/s; frigate 7.5 m/s, 1.6 m/s², 15°/s; giant 6.5 m/s, 1 m/s², 9°/s.
(Corrected 2026-12-05: an earlier version gave every ship 8 m/s, 4 m/s² and 60°/s, the code's defaults, which every ship's settings override.)
Every ship, the player's and the AI's, is driven by one call: `SetInput(throttle, steering)`, each in [-1, 1].

**Guns fire on their own.** Each battery (port, starboard, and on the big ships bow and stern) looks for a target every 0.25 s: the nearest enemy within 90 m and within 20 degrees either side of the beam (30 degrees either side of dead ahead or astern for chasers).
A loaded battery fires a volley, gun after gun 0.12 s apart, then reloads for 5 s.
Balls fly at 60 m/s (about 1.5 s to 90 m), led on the target's velocity, scattered up to 2.5 degrees at full range: near shots mostly hit, far ones splash.
So **the only decision a captain makes is where to put the ship**: the actions are throttle and rudder, and the guns turn position into damage.

**Damage.** Hull health runs from 1 to 0. A ball takes 0.06 divided by the hull's strength (sloop 1, brig 1.6, frigate 2.4, giant 4): the brig sinks the sloop in about 17 hits, the sloop needs about 27 on the brig.
Ramming and running aground also cost health, shared by mass (the sloop ramming the brig at full speed loses about 25%, the brig about 7%).
A damaged ship is slower, lists, can lose a mast; at 0 it sinks. A sunk pirate comes back after 60 s.

**Forts.** Stone forts by about half the villages: six guns, range 120 m (outranging a ship's 90 m), always on the pirates' side, silenced after about 40 sloop hits. Scripted, they do not move.

**Wind.** Each world has a wind; today the sails are trimmed to it visibly but it does not change speed ("seen, not sailed"). A sailed wind, with no speed head to wind, is on the wish list.

**Enemies today.** One pirate brig sails a fixed circle (`CircleHelm`), another brig and the giant lie at anchor. The plan is to give them real captains, possibly learned ones. That is why this book exists.

**The phone.** A Pixel 7-class phone must hold 60 fps; no allocations per frame. A policy network would run on the phone through Unity's inference package (Sentis) or a hand-written C# forward pass; a small network costs almost nothing.

### Running examples

Use these names so the chapters read as one book:

- **The helm**: one learned captain steering one brig against a ship that does not learn. Single-agent RL.
- **The duel**: a pirate brig against the player's sloop, both as agents. Two players, zero-sum.
- **The squadron**: two pirate brigs hunting the sloop together, sharing one reward. Cooperative MARL: credit assignment, CTDE, value decomposition.
- **The fleet**: many pirate ships of mixed types, maybe with a fort. Scaling, parameter sharing, populations.

## How each chapter is written

- Markdown. Start with `# N. Title` (N = the number in the file name, the title from the table above). Use `##` for sections, `###` sparingly.
- Open with two or three sentences on what the chapter gives the reader and why it matters for the pirates.
- Follow the book's notation (its Summary of Notation, PDF p. 16 to 18), so the reader can move between this guide and the PDF.
- **Formulas.** A display formula goes on its own lines between `$$` and `$$`, one equation per block (no `aligned` environments; split a derivation into several blocks).
  The renderer is matplotlib mathtext: `\sum`, `\frac`, `\mathcal`, `\mathbb`, `\arg\max`, `\mathrm`, `\text`, `\left[ \right]`, hats and primes work.
  Inline formulas go between single `$`; use plain Unicode (π, γ, α, ∈) for a single symbol in running text.
- **Figures.** At most two or three per chapter, only where a picture explains better than words.
  Crop them from the PDF: `![caption](pdf:N:x0,y0,x1,y1)`, pixels of the 1400 by 2100 render of PDF page N. Preview every crop with `./build figure` and look at it.
  Otherwise point to the PDF: "(figure on PDF p. 152)".
- **On deck.** At least two boxes per chapter that apply the idea to the game, as a blockquote starting `> **On deck.**`. Make them concrete: a state, an action, a reward, a failure mode, with the game's numbers.
- **Further reading.** When a topic is cut short, say which PDF pages hold the rest.
- **Watch questions.** End with a section `## Watch questions`: two or three questions to think about on the flight, then `### Answers` with short answers.
- Tables are welcome for comparisons (algorithms, solution concepts).

### Style

- Plain, exact English. Short paragraphs. Every sentence carries information.
- No em dashes or en dashes, and no `--`: use a hyphen, a colon, or two sentences. `./build check` flags them.
- No hype words (bold, brutal, seamless, powerful, elegant, crucial, ...). State the fact instead.
- Headings are plain labels, with no parentheses.
- Do not rely on anything the reader would have to look up online. Cite the book's PDF pages; name a paper (authors, year) only when the book does.
- Do not invent game mechanics beyond "The game" above. Do not claim results the book does not report.

### Done when

- `./build check chapters/<your file>` reports 0 errors.
- The word count is within 15% of the budget in the table.
- Every formula has been compared with the page image it came from.
- Every figure crop has been looked at and shows the whole figure and nothing else.
