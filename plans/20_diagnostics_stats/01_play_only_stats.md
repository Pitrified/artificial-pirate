---
status: done
---

# Phase 1 - Statistics of play only

## Overview

The recorder counts a frame in the statistics only while the game is being played and settled, and the report says what it left out.
Context: [`00_start.md`](00_start.md), "The approach".

## Goals

1. Frame, CPU, GPU and managed allocation statistics, and the slow-frame count, hold only frames of play past the settling time.
2. A pause, the menu, a load, time in the background and building the report itself no longer reach them.
3. The report names the time left out, and its columns never run together.

## Plan

- `DiagnosticsRecorder`:
  - `SetPlaying(bool playing)`: on entering play, the settling time (`00_start.md` Q1) starts from the next frame.
  - `Update` passes a frame to `RecordFrame` only while playing and settled; other frames add their time to a "left out" total by kind (menu and loading, paused, settling).
    The kind comes from the last `SetPlaying` and the settle clock, not from `Log.GetGameState` (an enum's `ToString` allocates).
    Simpler if the line names only "not playing" and "settling": decide while writing it, by what reads best in the report.
  - The skip of the first frame after the app comes back stays, for time in the background outside play.
  - The per-second series and memory keep running in every state.
  - Played seconds counted, for the block's title.
- `GameBootstrap` finds the recorder with the other systems (a warning, not a fatal error, when missing) and subscribes it to `GameManager.StateChanged`.
- `DiagnosticsReport`:
  - "stats play: N frames over S s played", then a line "left out: ..." with the seconds of each kind.
  - "last 60 s" becomes the last 60 s of play.
  - Each value in a row is written after a space, so a wide value pushes the row out rather than joining the one before.
- Tests, failing first where they can:
  - EditMode: frames recorded while not playing or settling are left out of the histograms and the slow-frame count, and counted as left out; a frame of play after the settling time is in; the "last 60 s" holds only play; a value of 1083257.0 in a row stays apart from its neighbour.
  - PlayMode `DiagnosticsReportTests` still reads a report from a real boot.
- Docs: `docs/systems/logging.md`, "Diagnostics report" (what the statistics count, the left-out line); `docs/systems/game-manager.md` if it lists the bootstrap's wiring.

## Out of scope

- The histogram's bins, the slow-frame threshold, the per-second series' layout.
- The memory rise seen in some sessions (`00_start.md`, item 7).

## Done when

- The gates pass (spec, compile 0/0, EditMode, PlayMode).
- `REPORT_OUT` with `DiagnosticsReportTests` shows the new block and line on the box.
- A `dev` APK is built for phase 2.

## What the implementation found

- The frame's classification is `TakeFrame` (series always; statistics only while played and settled; else the left-out totals), which `Update` calls and the tests call with their own times; `RecordFrame` keeps adding a frame of play.
- A return to the app while still playing (focus lost without the game pausing) starts the settling time again, so late timings from that gap stay out too.
- The left-out line names two kinds, not playing and settling: the recorder knows only played or not, and the game state's name would allocate.
- The report from the box (`REPORT_OUT`, PlayMode `DiagnosticsReportTests`): "stats play: 125 frames over 2.1 s played", "left out 0.8 s not playing (menu, loads, paused, background), 1.4 s settling after a load or resume", "stats last 60 s of play: 125 frames"; the settling shows 1.4 s for 1 s of real time because the test runner's frame times run ahead of the wall clock.
