# MARL for Pirates

A short EPUB that takes the reader from zero to working knowledge of multi-agent reinforcement learning (MARL),
summarising Albrecht, Christianos and Schaefer, *Multi-Agent Reinforcement Learning: Foundations and Modern Approaches* (MIT Press, 2024),
and applying every idea to one game: artificial-pirate.

The reader wrote a master's thesis on multi-agent RL some years ago and has not touched the field since.
The book is read offline (on a Kindle, on a flight): it must stand on its own.
Where the summary leaves something out, it names the PDF page to open; the reader has the PDF.

Explain each idea once, plainly, with its formula and one example from the game.

The book is free and is never part of the app. Its licence is in [LICENSE.md](LICENSE.md).

## Files

- `chapters/NN_slug.md`: one file per chapter, built in name order. A writer touches only its own file.
- `build.py`, run through `./build` (uv supplies markdown, matplotlib and pillow; no global install).
- `source/`: the textbook PDF, not in git. Copy `Albrecht, Christianos, Schaefer - Multi-Agent Reinforcement Learning.pdf` here; the authors give it away at <https://www.marl-book.com/download/>.
  Only the figure crops need it.
- `cache/` (rendered formulas, figure crops, chapter previews) and `dist/` (the EPUB): build products, not in git.

## Building

Run from this folder:

- `./build check chapters/NN_slug.md`: renders that chapter's formulas and figures, counts words, flags dashes; must report 0 errors. It writes a preview to `cache/preview_NN_slug.html`.
- `./build figure PAGE x0,y0,x1,y1 /some/path.png`: renders a crop of a PDF page to preview it.
- `./build book`: the whole EPUB with the figure crops embedded, `dist/marl-for-pirates-<version>.epub`, and beside it an AZW3 for the Kindle when calibre's `ebook-convert` is installed (MOBI 6 cannot open a table full screen). The reading copy: on a Kindle, an embedded figure is far easier than a page reference. Needs the PDF in `source/`.
- `./build book --refs`: the same book with each figure as its caption and "(figure on book PDF p. N)", `dist/marl-for-pirates-refs-<version>.epub`. Needs no PDF, and holds nothing from the textbook but short quotations: this is the one that may be published (see [LICENSE.md](LICENSE.md)).
- `<version>` is `VERSION` in `build.py`, a plain number such as `0.0.1`. It is in the file name, the title the reader shows and the title page, so the copy on a device says which build it is. Bump it before building a copy to read.

The textbook PDF: PDF page = printed book page + 29. Always cite **PDF pages** ("PDF p. 118"), never printed page numbers.
Text: `pdftotext -layout -f N -l M "source/<pdf>" -`. Formulas come out scrambled in text, so look at the page as an image before writing a formula down:
`pdftoppm -png -singlefile -f N -l N -scale-to-x 1400 -scale-to-y -1 "source/<pdf>" <scratch>/pN` and read the PNG.

## Table of contents

| File | Title | Book source (PDF pages) |
| ---- | ----- | ----------------------- |
| `00_before_you_board.md` | Before you board | the game; how to read this |
| `01_one_ship.md` | One ship on an empty sea | 2.1 to 2.4 (48 to 57): RL, MDPs, returns, policies, value functions, Bellman equations |
| `02_learning_to_sail.md` | Learning to sail | 2.5 to 2.9 (57 to 71): dynamic programming, TD learning, Sarsa and Q-learning, learning curves |
| `03_two_ships.md` | Two ships: games | 1.1 to 1.5 (30 to 44) briefly, then ch. 3 (72 to 89): normal-form, repeated, stochastic and partially observable stochastic games, communication, knowledge assumptions |
| `04_what_winning_means.md` | What winning means | ch. 4 (90 to 117): joint policy and expected return, best response, minimax, Nash, epsilon-Nash, correlated equilibria, limits of equilibria, Pareto, welfare and fairness, no-regret, complexity |
| `05_first_steps.md` | First steps in MARL | ch. 5 and 6 (118 to 187): learning process, convergence types, single-agent reductions (central and independent learning), the four challenges, joint-action learning, agent modelling, policy-based learning (WoLF), no-regret learning |
| `06_deep_rl.md` | The deep RL toolbox | ch. 7 and 8 (190 to 247): function approximation, neural networks, gradient descent, recurrent networks; DQN, target networks, replay; policy gradient, REINFORCE, A2C, PPO; observations and histories |
| `07_many_hands.md` | Many hands on the helm | 9.1 to 9.5 (248 to 294): training and execution modes, CTDE, independent learning, multi-agent policy gradient and centralised critics (MAPPO, MADDPG), value decomposition (VDN, QMIX and successors) |
| `08_rivals_and_leagues.md` | Rivals, crews and leagues | 9.6 to 9.10 (295 to 333): agent modelling with networks, homogeneous agents and parameter sharing, self-play in zero-sum games, population-based training (PSRO, AlphaStar's league) |
| `09_the_shipyard.md` | The shipyard | ch. 10 and 11 (334 to 365): the agent-environment interface, MARL networks in code, practical tips, presenting results, choosing and knowing environments |
| `10_pirate_playbook.md` | The pirate playbook | everything before, plus the two research reports written for the game's RL work |
| `11_cheat_sheet.md` | Cheat sheet | notation, the algorithms in one table, a glossary |

## The game

artificial-pirate is a 3D naval game for Android phones, built in Unity 6, played in landscape.
The player sails a ship with one virtual stick across a generated sea of islands, villages and forts.
This section holds what changes slowly; the numbers (speeds, turn rates, guns, ranges, damage) live in the system pages,
[ship-controller.md](../systems/ship-controller.md), [combat.md](../systems/combat.md) and [world.md](../systems/world.md), and are read there when a chapter needs one.
Do not invent mechanics the game does not have.

**Ships.** Several types, from the player's small, quick sloop to large, slow ships with many guns on two decks.
Movement is kinematic, not physical: speed eases toward a top speed set by the throttle, and the ship yaws at a fixed rate at full rudder.
Every ship, the player's and the AI's, is driven by one call: `SetInput(throttle, steering)`, each in [-1, 1].

**Guns fire on their own.** Each battery (port and starboard, and on the big ships bow and stern) fires at the nearest enemy within its range and arc, then reloads.
Balls fly in a time the target can move in, aimed ahead of it and scattered: near shots mostly hit, far ones splash.
So **the only decision a captain makes is where to put the ship**: the actions are throttle and rudder, and the guns turn position into damage.

**Damage.** Hull health runs from 1 to 0; bigger hulls take more hits. Ramming and running aground also cost health, shared by mass.
A damaged ship is slower; at 0 it sinks. A sunk pirate comes back after a while.

**Forts.** Stone forts by some villages, on the pirates' side: scripted, they do not move, and they outrange a ship.

**Wind.** Each world has a wind that the sails show but that does not change speed today.

**Enemies.** Scripted today; giving them learned captains is the game's RL work, and the reason this book exists.

**The phone.** A policy network runs on the phone, in Unity's inference package or a hand-written C# forward pass.
No allocations per frame; the phone's frame time decides what a network may cost.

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
  The Kindle's font lacks the subscript n (`U+2099`, shown as a box with its code): write an index as an inline formula, `$\pi_n$`. A symbol not yet in the book is checked on the Kindle before it is relied on.
  Formulas are drawn 1.15 times the text's size (`MATH_SCALE` in `build.py`): at the text's own size they read too small on a Kindle.
  Width: on a Kindle at reading size, chapter 1's Bellman equation for $V^{\pi}(s)$ fills about the whole line. A longer display formula is shrunk to fit; split it into several blocks rather than write a longer one.
- **Figures.** At most two or three per chapter, only where a picture explains better than words.
  Crop them from the PDF: `![caption](pdf:N:x0,y0,x1,y1)`, pixels of the 1400 by 2100 render of PDF page N. Preview every crop with `./build figure` and look at it.
  Otherwise point to the PDF: "(figure on PDF p. 152)".
- **On deck.** At least two boxes per chapter that apply the idea to the game, as a blockquote starting `> **On deck.**`. Make them concrete: a state, an action, a reward, a failure mode, with the game's numbers taken from the system pages when the box is written.
- **Further reading.** When a topic is cut short, say which PDF pages hold the rest.
- **Watch questions.** End with a section `## Watch questions`: two or three questions to think about, then `### Answers` with short answers.
- Tables are welcome for comparisons (algorithms, solution concepts).

### Style

- Plain, exact English. Short paragraphs. Every sentence carries information.
- No em dashes or en dashes, and no `--`: use a hyphen, a colon, or two sentences. `./build check` flags them.
- No hype words (bold, brutal, seamless, powerful, elegant, crucial, ...). State the fact instead.
- Headings are plain labels, with no parentheses.
- Do not rely on anything the reader would have to look up online. Cite the book's PDF pages; name a paper (authors, year) only when the book does.
- Write in your own words. A sentence taken from the textbook word for word goes in quotation marks with its PDF page.
- Do not invent game mechanics beyond "The game" above and the system pages. Do not claim results the book does not report.
- Keep numbers that will soon go stale out of this guide: state the stable fact here and leave the number to the system pages.

### Done when

- `./build check chapters/<your file>` reports 0 errors.
- Every formula has been compared with the page image it came from.
- Every figure crop has been looked at and shows the whole figure and nothing else.
