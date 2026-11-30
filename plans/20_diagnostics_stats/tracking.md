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
| 2  | Phone run                 | [`02_phone_run.md`](02_phone_run.md)             | done    |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-11-30 : bootstrapped from the user's request; searched the 26 reports pasted since 2026-11-18, the plans and the docs (a subagent): background time as one CPU frame (max 1083257 ms), 0.0 ms frames, loads and screens in max and mean, menu and pause in every report, columns running together; read the recorder, the report and the histogram; one cause for most, every frame counted whatever the game is doing.
- 2026-11-30 : Q1 (1 s settling) and Q2 (keep sub-ms frames, read the phone run) answered as recommended; phase 1 started. Review before code: the claim that an OS pause during play pauses the game holds (the 11-30 log, "OS pause received while playing; auto-saving and pausing"); the late CPU and GPU timings stay a likely cause, covered by the settling time either way; pitfall found: a wall-clock "last 60 s" would be empty after a long pause, so the recorder keeps a clock of played time and the window runs on it; the frame classification goes in a method the tests call with their own times.
- 2026-11-30 : phase 1 - DiagnosticsRecorder counts frames of play only, past 1 s of settling after each entry to play or return to the app, keeps a clock of played time for the last minute, and totals the time left out; GameBootstrap subscribes it to GameManager.StateChanged; the report's block is "stats play", with a "left out" line, and every value is written after a space; tests for the left-out frames, the last minute of play after ten minutes paused, and a 1083257.0 value kept apart; docs/systems/logging.md updated. Gates: spec PASS, compile 0 errors 0 warnings, EditMode 369/369, PlayMode 35/35; the box's report reads as intended; dev APK built for phase 2.
- 2026-11-30 : phase 2 - the user's phone run (dev APK at 0b96bfb+dirty, content of 88385bd), two reports: the first after 124.6 s of play, "7473 frames over 124.6 s played" (60 a second), frame max 51.7 ms (1 slow frame, 0.01%), cpu max 35.6 ms, gpu p50 12.3 p95 13.8 max 24.6, gc alloc max 131 kB (was 5.7 MB), no frame under 8.4 ms (Q2: no 0.0 ms frame left), left out 5.3 s not playing and 1.2 s settling, which with the 2.1 s of boot before the recorder add up to the session's 133.6 s; the second after a return to the menu and a new game: 128.7 s played, 61.4 s not playing, 2.2 s settling, the play statistics unchanged; memory rose from 156.5 to 187.9 MB with the second game and stayed (the rise seen before, 00_start.md item 7). The app was not put in the background for a minute, so that case is covered by the EditMode test only.
- 2026-11-30 : phase 2 - a third report, copied after the app sat in the background and was opened again: session 719.1 s (524.2 s after the second), not playing 585.6 s (524.2 s more), play statistics unchanged (128.7 s, cpu max 35.6 ms, no huge frame): time in the background now lands in "left out", the case behind the 1083257 ms CPU max, seen on the phone.
- 2026-11-30 : phase 2 done and the folder done: the reports read with no caveat; the memory rise with a second game goes to docs/functional-specs.md's Next list, as the user asked (an open next step, not a folder).
