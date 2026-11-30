# implementation tracking

The diagnostics report's statistics count only the game being played, past a settling time after each load or resume, and say what they left out.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- Count only play, one block, instead of a play block beside the session.
- `GameBootstrap` tells the recorder the state; no interface changes.

## Phases

| #  | Phase                     | Plan                                             | Status  |
| -- | ------------------------- | ------------------------------------------------ | ------- |
| 1  | Statistics of play only   | [`01_play_only_stats.md`](01_play_only_stats.md) | done    |
| 2  | Phone run                 | [`02_phone_run.md`](02_phone_run.md)             | in progress |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-11-30 : bootstrapped from the user's request; searched the 26 reports pasted since 2026-11-18, the plans and the docs (a subagent): background time as one CPU frame (max 1083257 ms), 0.0 ms frames, loads and screens in max and mean, menu and pause in every report, columns running together; read the recorder, the report and the histogram; one cause for most, every frame counted whatever the game is doing.
- 2026-11-30 : Q1 (1 s settling) and Q2 (keep sub-ms frames, read the phone run) answered as recommended; phase 1 started. Review before code: the claim that an OS pause during play pauses the game holds (the 11-30 log, "OS pause received while playing; auto-saving and pausing"); the late CPU and GPU timings stay a likely cause, covered by the settling time either way; pitfall found: a wall-clock "last 60 s" would be empty after a long pause, so the recorder keeps a clock of played time and the window runs on it; the frame classification goes in a method the tests call with their own times.
- 2026-11-30 : phase 1 - DiagnosticsRecorder counts frames of play only, past 1 s of settling after each entry to play or return to the app, keeps a clock of played time for the last minute, and totals the time left out; GameBootstrap subscribes it to GameManager.StateChanged; the report's block is "stats play", with a "left out" line, and every value is written after a space; tests for the left-out frames, the last minute of play after ten minutes paused, and a 1083257.0 value kept apart; docs/systems/logging.md updated. Gates: spec PASS, compile 0 errors 0 warnings, EditMode 369/369, PlayMode 35/35; the box's report reads as intended; dev APK built for phase 2.
