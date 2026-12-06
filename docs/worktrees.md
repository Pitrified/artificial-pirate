# Worktrees

A feature branch can be worked in a linked git worktree beside the main one, by its own Claude session.
The general rules (opening, the hand-off, the read-only guard, closing) are the `sibling-worktree` skill's; this page holds this repo's.

## Opening one

From the main worktree:

```sh
scripts/spin_worktree feat/NN_name
```

It makes `../artificial-pirate-NN` on `feat/NN_name` (a new branch from the local `main` when it does not exist) and starts Claude there in the zellij session `wt-artpi-NN-name`.
`NN` is the lowest number `python3 Tools/plans.py branches` shows as free.

## What a worktree has of its own

- `ArtificialPirate/Library/` is not copied: it is about 8 GB.
  The first `Tools/gates.sh` run in the worktree imports the project from scratch, which takes a while; `Tools/gates.sh` already handles the package errors of a first import by opening the project once more.
- `Tools/sim/.venv` and `Tools/asset_builders/.venv` are made by the first `uv run` in the worktree.
- Gate logs go to the worktree's own `ArtificialPirate/Logs/gates/`.

## What is shared

- The GPU: a `Tools/sim` training run takes most of it, so two sessions do not train at once.
- The CPU and memory: two headless Unity runs at once slow both; one session at a time runs the gates.
- Auto memory and `.claude/settings.local.json`, as the skill says.

## Conflict files

- `docs/functional-specs.md` and `docs/README.md`: keep edits small, bring the prose up to date on `main` after the merge.
- `plans/` folder numbers: a number is claimed by the first branch that creates the folder; check `plans.py branches` before taking one.

## After a merge

- On `main`: the gates, then the push from the box that holds the GitHub key.
- `python3 Tools/plans.py check` on `main`, since two branches' folders meet there.
