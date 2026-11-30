---
status: in progress
priority: 1
description: |
  The diagnostics report's statistics mix the menu, the paused game, loads and time in the background
  into the frame, CPU and GPU numbers, so every phone run needs a reading caveat; count only the game being played.
comment: |
  Raised after the shadow streaks' phone run, where a 38-minute background pause showed as a CPU time of 1083257 ms.
---

# Diagnostics statistics

## The request

The user, 2026-11-30: "fix the diagnostic, we have a bunch of small bugs recurring (long load frames skewing the results, paused game, 0ms frame, ... search old problems around docs / plans / sessions). fix them neatly."

## What the past reports show

26 reports pasted from the Pixel 7 Pro since 2026-11-18, plus the plan notes.
The recorder and report have not changed since `57c4607` (the CPU and GPU times).

1. **Time in the background as one frame.**
   - 2026-11-30, `fc929ad`: `cpu ms` mean 122.1 and max 1083257.0 over 11908 frames in 3382.9 s.
   - 2026-11-25, `d5cceb7`: mean 71.1, max 1088494.0.
   - 2026-11-23, `bdb7efc`: max 16123.4, while the frame time's max was 316.8 ms.
   - The frame time is spared: the recorder skips the first frame after the app comes back.
     The CPU and GPU times are not, likely because `FrameTimingManager` reports a frame's timing a few frames late, so the frame skipped is not the one whose timing spans the gap.
     The exact values (about 1085 s twice) are not explained.
2. **Frames of 0.0 ms.**
   - Seen at `e120aa8` (fps max 100014.2), `cd43e2e` (56606.5) and `fc929ad`.
     Noted as "a display quirk" in `13_views/05_verify.md` and left.
   - Shorter frames (0.6 to 4.3 ms, fps max 232 to 1644) in other reports.
     The cause of these is not known.
3. **Loads and screens in the statistics.**
   - The frame time max is 250 to 440 ms in nearly every report, and `gc alloc kB` max about 5.7 MB: the boot, the Game scene's load, opening a screen.
   - Building the report itself is a slow frame (133 ms at `25c95ca`).
   - In short sessions they pull the mean frame rate to about 58.7 against a median of 59.7, and make up the slow-frame count.
   - The GPU's min of 0.2 ms and its low p05 (6.3 ms) are load and pause frames too.
4. **The menu and the paused game in the statistics.**
   - Every report is taken from the menu or the paused game, so the "last 60 s" holds menu or pause frames.
   - The session's frames do not match its time (15353 frames in 415.1 s; 11908 in 3382.9 s).
   - The rule each phone run has used so far is to read the last 60 s and discount the rest.
5. **Columns run together** when a value is wider than seven characters: `fps 59.7100014.2`, `cpu ms 18.81083257.0`.
6. **Frames of 8 ms**, fps max about 120, in most reports: catch-up frames after a long one, real intervals.
   Not a defect.
7. Seen, not this folder's: memory rising from about 153 to 180 MB in some sessions and staying (`e120aa8`, `2e330fb`, `01f3eff`, `bdb7efc`), unexplained.
   It is a reading of the game, not of the report.

## The approach

Items 1 to 4 have one cause: the recorder counts every frame the app shows, whatever the game is doing.
The game already knows when it is being played (`GameState.Playing`), and the OS pausing the app while playing pauses the game, so the time in the background always falls outside it.

- The statistics count a frame only while the game is `Playing`, and not in a settling time after each entry to it (from a load, or from the paused game), so the load's own frames and the first frames after a resume, whose CPU and GPU timings may still span the time away, stay out.
- The report says what it left out, in time: menu, paused, loading, settling.
  The session block becomes "play", over the seconds counted.
- The per-second series and memory keep running in every state: they describe the session, not the play.
- Each value is written with a space before it, so columns never run together.

How the recorder learns the state: the recorder (Systems) cannot see `GameState` (Core).
`GameBootstrap`, the composition root that already finds the Persistent scene's systems, finds the recorder too and subscribes it to `GameManager.StateChanged`, telling it whether the game is now being played.
No interface changes (`IUISystem` and its test fakes stay as they are).

## Decisions

- Count only play, rather than a second block beside the session: one set of numbers to read, which is the one every phone run has wanted.
- No change to the histogram, the 0.5 ms bins or the slow-frame threshold.
- Item 7 is not taken up here.

## Open questions

- Q1: How long is the settling time after each entry to `Playing`?
  The load's long frames come in the first frame or two; a resume's stale CPU and GPU timings a few frames after.
  - a. 1 s, a constant on the recorder.
  - b. A number of frames (say 10).
  - Recommended: a, because it covers a slow device's frames too, and costs a second of each play stretch.
  - ANS: a, 1 s, as recommended.
- Q2: Frames under 1 ms (the 0.0 ms ones), if any remain inside play once the settling time is in place?
  - a. Leave them out, and count them on the "left out" line.
  - b. Keep them; the play filter may already remove all of them, and phase 2's phone run shows whether it does.
  - Recommended: b, because their cause is not known, and a floor would hide a real timing problem; if the phone run still shows one, a later step takes it up.
  - ANS: b, keep them and read the phone run, as recommended.
