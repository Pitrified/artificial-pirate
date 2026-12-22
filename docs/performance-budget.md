# Performance Budget

Reference device: **Pixel 7** (mid-range Android, 2022). All numbers are
targets for v0.2 and tested on-device, not in editor.

---

## 1. Frame & timing

| Metric                          | Target            | Hard fail    |
| ------------------------------- | ----------------- | ------------ |
| Sustained FPS                   | 60                | < 30         |
| 1% low FPS over 5 min           | ≥ 30              | < 24         |
| Main-thread frame time          | ≤ 16 ms           | > 33 ms      |
| Render-thread frame time        | ≤ 16 ms           | > 33 ms      |
| GC alloc per frame in gameplay  | 0 B               | > 1 KB       |

`Application.targetFrameRate = 60`. `QualitySettings.vSyncCount = 0`. Unity
"Optimized Frame Pacing" enabled (Player Settings).

---

## 2. Rendering

The counts in this table are unmeasured starting guesses, not limits: no run on the phone set them, and none is a reason to cut detail or pass over an approach.
They only say where to look when a frame costs too much.
What decides is the frame time on the phone, section 1, and how much of it the CPU and the GPU use.
The game is capped at 60 fps, so the frame rate alone only says a frame fits in 16.7 ms; the diagnostics report's `cpu ms` and `gpu ms` rows (docs/systems/logging.md) say how much room is left.
A change that adds detail is judged by those rows on the phone against a run from before it, the p95 above all, not by its draws or triangles.
The run before must be on the same phone: GPU times on two phones say nothing about each other.
Runs are mostly made on a Pixel 10 Pro now, which has far more room than the Pixel 7 (a GPU p50 of 3.3 ms against 12.3 ms on the same scene); a change that fits there is not shown to fit on the reference device.
A Pixel 6, older than the reference, is at hand too: compare a run before and after a change to the sky or the water there.

| Metric                  | Starting guess        | Notes                    |
| ----------------------- | --------------------- | ------------------------ |
| SetPass calls           | ≤ 30                  | URP batching + SRP batcher |
| Draw calls              | ≤ 80                  |                          |
| Real-time lights        | 1 directional         | No additional realtime   |
| Real-time shadows       | Main light only, hard, one cascade, 50 m | On for the ships' detail; the cost on the phone is still to measure |
| Post-processing         | None / minimal        | Color grading at most    |
| Anti-aliasing           | MSAA 4x, render scale 0.8 | Against the rigging's sub-pixel ropes shimmering at a distance; on the phone near both giants GPU p50 stayed at 12.8 ms, as without it |

URP asset (mobile profile) lives in `Assets/Settings/`. Only one URP asset is shipped.

---

## 3. Memory

| Metric                  | Target              | Hard fail   |
| ----------------------- | ------------------- | ----------- |
| Total used (Profiler)   | ≤ 400 MB            | > 700 MB    |
| Texture memory          | ≤ 150 MB            |             |
| Mesh memory             | ≤ 50 MB             |             |
| Managed heap            | ≤ 64 MB, no growth  | growing     |

---

## 4. Disk / install size

| Metric            | Target     | Hard fail |
| ----------------- | ---------- | --------- |
| AAB size          | ≤ 80 MB    | > 150 MB  |
| Install on device | ≤ 200 MB   | > 350 MB  |

Cold start (icon tap → Menu interactive): ≤ 5 s on Pixel 7.

---

## 5. Asset import settings (defaults)

| Asset class            | Setting                          |
| ---------------------- | -------------------------------- |
| Textures (color)       | ASTC 6x6, sRGB on, max 1024      |
| Textures (UI)          | ASTC 6x6, sRGB on, max 1024, mipmaps off |
| Textures (normal)      | ASTC 6x6, sRGB off, normal map on |
| Audio (SFX, < 1 s)     | Decompress on Load, Vorbis q70   |
| Audio (music)          | Streaming, Vorbis q60            |
| Meshes                 | Read/Write off, optimize on, compress Medium |

Override only with a documented reason.

---

## 6. Profiling protocol

Run on every milestone build:

1. Connect device, build `profile` APK (IL2CPP, deep profiler off).
2. Unity Profiler → connect to device → record 60 s of normal play.
3. Capture Frame Debugger snapshot in Game scene.
4. Save Profiler `.data` and Frame Debugger summary in `Tools/profiles/<date>/`.
5. Compare against this budget. Regressions block the milestone.

Tools to standardize on:

- Unity Profiler
- Android GPU Inspector (AGI) for GPU-bound investigations
- `adb shell dumpsys gfxinfo <pkg>` for quick frame-time check

---

## 7. Optimization order (when over budget)

1. Reduce draw calls (batching, atlasing, mesh combine).
2. Reduce overdraw (water plane culling, transparent UI count).
3. Reduce texture memory (lower max size, ASTC block size).
4. Reduce shader cost (shader graph variants → keyword pruning).
5. Reduce script CPU (remove allocations, cache lookups).

Shaders and overdraw are the most common mobile bottlenecks - check them first.