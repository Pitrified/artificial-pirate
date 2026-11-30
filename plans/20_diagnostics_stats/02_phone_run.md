---
status: done
---

# Phase 2 - Phone run

## Overview

The user's run on the Pixel 7 Pro with the phase 1 APK shows whether the statistics now read as play.
Context: [`00_start.md`](00_start.md), depends on [`01_play_only_stats.md`](01_play_only_stats.md).

## Goals

1. A report taken from the pause screen after a session with a load, a pause, time in the background and a return to the menu.

## Plan

- The user plays a few minutes, pauses, puts the app in the background for a minute or more, resumes, returns to the menu, starts again, then copies the report.
- Read it against the past reports' defects (`00_start.md`, items 1 to 5): no huge CPU or GPU max, frames over play time near 60 a second, no load-sized max, a left-out line matching what was done.
- A frame under 1 ms that is still there is taken up as its own step (`00_start.md` Q2).

## Done when

- The report reads with no caveat, or what is left is a new step.
- `docs/systems/logging.md` matches what the report shows.

## What the implementation found

- Three reports from one session: play only in the statistics (60 frames a second of play, no load-sized max, cpu max 35.6 ms), no frame under 8.4 ms (no 0.0 ms frame left), and 524 s in the background added to "left out" with the play numbers unchanged.
- Memory rose from about 156 to 188 MB when a second game started, and stayed, as in four earlier reports; not this folder's, put on the spec's Next list.
