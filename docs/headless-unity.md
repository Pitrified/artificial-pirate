# Running Unity headless

How a session with no screen (a Claude Code session on a Linux box over SSH) opens the project, runs the tests, builds the APK and renders images.
These are the gates every change closes on; the guide's [ai-development-playbook.md](https://github.com/Pitrified/unity-setup-project/blob/main/docs/ai-development-playbook.md) says when each one applies.
A person at the Editor uses the Test Runner and Play mode instead; the results must agree.

Verified on Ubuntu 26.04 with an NVIDIA GPU, Unity `6000.4.4f1`, 2026-11-17.

---

## 1. Install, once per machine

- **Unity CLI** (`unity`), installed per user to `~/.local/bin`. Read `https://unity.com/install.sh` before running it, and run it with `UNITY_CLI_SKIP_SETUP=1`: otherwise it ends by installing Unity's agent skills into every AI client it finds.
  Then `unity analytics opt-out`.
- **Editor and Android module**, at the version in `ArtificialPirate/ProjectSettings/ProjectVersion.txt`:
  ```
  unity install 6000.4.4f1 --changeset 360f97ecca93 -m android --cm --accept-eula --non-interactive
  ```
  It lands in `~/Unity/Hub/Editor/6000.4.4f1/`, about 18 GB with the SDK, NDK and OpenJDK.
- **Xvfb** (`apt install xvfb`, needs sudo). The editor does not start without an X display, even in batch mode.
- **Licence**, Unity Personal, from the terminal with no GUI:
  ```
  unity auth login
  unity license activate --personal --accept-eula
  unity license status
  ```
  Batch runs then log `[Licensing::Module] Error: Access token is unavailable` and work regardless.

---

## 2. The command

Every run below has the same shape:

```
EDITOR=~/Unity/Hub/Editor/6000.4.4f1/Editor/Unity
xvfb-run -a -s "-screen 0 1280x1024x24" "$EDITOR" -batchmode -force-vulkan \
  -projectPath ArtificialPirate -logFile <log> <what to run>
```

- `xvfb-run` gives the editor a virtual display.
- `-force-vulkan` makes it render on the GPU. Without it, under Xvfb, it falls back to Mesa `llvmpipe`, which is the CPU.
- Do not pass `-nographics` to anything that renders (PlayMode tests, captures): frames come back black.
- The exit code is the result. The log holds the detail: `grep -E "error CS|warning CS" <log>`.
- One Unity process per project at a time; a second one fails on the project lock.

---

## 3. Gates

| Gate | `<what to run>` | Pass |
| ---- | --------------- | ---- |
| Spec | `python3 Tools/spec_check.py` (no Unity) | exit 0: every system page linked from the spec, every `ScreenId` named in it, the save's version in `save-system.md` equal to the code's |
| Compile | `-quit` | exit 0, no `error CS` and no `warning CS` lines in the log |
| EditMode tests | `-runTests -testPlatform EditMode -testResults <xml>` | exit 0; the XML root has `failed="0"` |
| PlayMode tests | `-runTests -testPlatform PlayMode -testResults <xml>` | exit 0; the XML root has `failed="0"` |
| `dev` APK | `Tools/build-android.sh dev`, itself under `xvfb-run -a` | `Build SUCCEEDED`; the APK under `ArtificialPirate/Build/dev/` |
| Capture | `-executeMethod Game.Editor.SceneCapture.CaptureFromCommandLine -captureOut shot.png [-captureEye x,y,z -captureTarget x,y,z] [-captureBudget]` | the PNG looks right, and measures right where the change is visual; `-captureBudget` logs triangles and material slots in view |
| World survey | `-executeMethod Game.Editor.WorldSurvey.RenderFromCommandLine -surveySeed N -surveyOut map.png [-surveySize 8000] [-surveyPixel 8]`, or `...MeasureFromCommandLine -surveySeeds 1,2,3 -surveyOut report.json [-surveySize 10000] [-surveyPixel 10] [-surveyLoadRadius 2]`; either takes `-surveySet _field=value,_field=x:y` to try settings without changing the asset | the map PNG shows the ground, the settled strips and piers, the region borders and the start clearing; the JSON holds the gaps, the villages' spacing and the cost of a loaded square per seed and in total |
| Terrain export | `-executeMethod Game.Editor.TerrainExport.ExportFromCommandLine -terrainOut Tools/sim/terrain [-terrainSeeds 1,2,3]` (default seeds 1 to 16) | exit 0; per seed two 2000 m patches sampled every 4 m, `origin` (centred on the start) and `away` (centred on a drawn point with land in it), each as `<seed>_<kind>.heights` (501 x 501 float32, `HeightAt`), `.piers` (501 x 501 bytes) and `.json` (header, seabed, the forts in the patch, 512 check points); a seed with no fitting away patch is skipped with an error and the exit is 1 |
| Sequence | `-runTests -testPlatform PlayMode -testFilter Game.Tests.PlayMode.SequenceCaptureTests` with `CAPTURE_SEQUENCE_DIR=<dir>` (and `CAPTURE_SECONDS`, `CAPTURE_FPS`, `CAPTURE_EYE`, `CAPTURE_TARGET`; `CAPTURE_THROTTLE` and `CAPTURE_STEERING` sail the ship, from `CAPTURE_START` "x,z,yaw" if given; `CAPTURE_HUD` draws the HUD; `CAPTURE_MAP` writes the full map's picture to a PNG at the end; `CAPTURE_DAMAGE` takes that share of the hull's health, struck on starboard; `CAPTURE_BREAK_MAST` brings down that mast on every ship that has it; `CAPTURE_CAMERA` shows a view, `Chase`, `BirdsEye`, `Helm` or `HelmRiding`; `CAPTURE_SHIP` sails `Sloop`, `Brig`, `Frigate` or `Giant`; `CAPTURE_RANDOM_SEED` sets Unity's random state first, so a new game's world seed is the same every run; `CAPTURE_TIME_OF_DAY` pins the time, a `HeldTime` such as `Night` or `Dusk` or a share of the day, or sweeps `from>to` over the frames, midday if not given) | frames over time in Play mode, read with `measure.py sheet / gif / motion / track` |

`Tools/gates.sh [spec|compile|edit|play|all]` runs the first four gates and exits non-zero on a spec finding, any `error CS`, `warning CS` or failed test, naming the failed tests; logs and results go to `ArtificialPirate/Logs/gates/`.

**A still is not enough for anything that moves** (water, animation, physics, particles): the sequence capture plays the Game scene in fixed 1/30 s steps, real physics included, and writes `frame_NNN.png` from a pose, so the same frames come out however slow the machine is.
In `Tools/asset_builders`: `measure.py sheet DIR out.png` (all frames on one image, to look at), `gif DIR out.gif` (to watch), `motion DIR` (change between frames, overall and per grid cell: is it moving, and where; a still scene measures about 0.02, the control), `track DIR X0 Y0 X1 Y1 [--colour R G B]` (a box's brightness and the centroid of its brightest pixels, or of pixels near a colour, over time: something bobbing, a wave passing).
Without `CAPTURE_SEQUENCE_DIR` the same test only checks that the scene plays through, so the gates run it at no cost.

`-runTests` must not be combined with `-quit`. A failing test's message is in the XML's `failure/message`.

`build-android.sh` finds the editor under `~/Unity/Hub/Editor/` by itself; `UNITY_PATH` overrides it.
Build the APK from a committed tree: the build stamps the commit into the diagnostics report's header, with `+dirty` when the tree has changes, so a report from a phone names the code it ran only when the commit came first.
To read the APK's id, label and ABI: `aapt2 dump badging <apk>`, with `aapt2` from the editor's `AndroidPlayer/SDK/build-tools/`.

---

## 4. Changing assets without the Editor

Scenes, prefabs, ScriptableObjects and project settings are YAML that Unity writes; edit them through Unity, not by hand.

- Write an editor method (`EditorSceneManager`, `AssetDatabase`, `SerializedObject`, `PlayerSettings`) and run it with `-executeMethod`.
- A one-off migration lives in an `Editor` folder while it runs and is deleted before the commit; the plan log records what it did.
- Read the YAML diff before committing: a change should touch what it meant to and nothing else.
- After deleting an asset, check that nothing references its GUID: `git grep <guid>` over the project, excluding `.meta` files.

---

## 5. Pitfalls seen here

- **First import of a fresh `Library/`** fails once inside the Shader Graph package (`error CS0246: 'GUID' could not be found`); Unity's API updater fixes it and the next run compiles. Expect it once per new clone.
- **Do not copy `Library/` between clones, and delete it after moving the project folder.** A copied or moved one compiled and passed EditMode, then scene components came up as "referenced script is missing" in PlayMode. Delete it and let Unity import (a few minutes).
- **An interrupted build** leaves `Assets/Resources/PerformanceTestRun*.json` behind (the performance test package's build step). Delete it; a finished build removes it itself.
- **PlayMode tests that boot the game** must destroy the `DontDestroyOnLoad` `GameManager` in teardown (`PlayModeTestReset`), or the next test waits on the old instance.
- **Animated shaders** (anything using `_Time`, such as a water shader) make two captures differ even with no change. Compare a change against a control pair of captures, not against zero.
- **The Editor's render counters (`UnityStats`) stay at 0** for a render made from a script in batch mode; `SceneCapture -captureBudget` counts from the scene instead.
- **A CustomRenderTexture's updates run during rendering**, at a point a script or a test does not control (a test saw it never step). Ping-pong two render textures with `Graphics.Blit` when the steps must happen on call, as `WaterRipples` does.
- **Tests that build objects in code share the world with scenes an earlier test left loaded**: build them far from the scene's content (the water tests use 1 km out).
- **Measuring managed allocation**: `GC.GetAllocatedBytesForCurrentThread` reads 0 in Unity's runtime and `GC.GetTotalMemory` only moves in blocks; the Profiler's "GC Allocated In Frame" (`ProfilerRecorder`) counts, per frame (`AllocationTests` checks it against a known allocation). And measure in a player, not the Editor: play mode allocates about 150 kB a frame by itself.
- **A sequence's first frames are not yet lit as the game is**: the ambient light and the shadows settle over the first second or two, so frame 0 can show the sails black, the deck grey and people as dark shapes, differently on each run. Judge colours and light on a frame two seconds or more in (`CAPTURE_SECONDS=3 CAPTURE_FPS=2`, the last frame).
- **A desktop player measures the wrong renderer**: it starts on the PC quality level, whose renderer has SSAO, and this project strips shaders for Android, so URP logs "Couldn't find the required resources for the ScreenSpaceAmbientOcclusion render feature" with a stack trace every frame, which allocates and slows the run. Switch to the Mobile quality level for a measurement (the allocation scan does).
- **A desktop player pauses without focus**, which a headless run never has: set `Application.runInBackground` for such runs (the allocation scan does).
- **Building for another platform rewrites settings** (URP shader prefiltering, batching entries, a Connect flag); restore them with `git checkout` before committing.
- **`WaitForEndOfFrame` never fires in batch mode**: a PlayMode test that yields it fails. Yield `null` and render the camera into a texture yourself.
- **The first `Camera.Render()` after opening a scene** in an editor method comes out without its realtime light: surfaces show ambient only and look near black. Render twice and keep the second frame.
- **`DISPLAY` set but not usable**: a session over SSH can inherit `DISPLAY=:0` from a desktop it cannot open, and Unity then fails with "Error opening default X display". Run under `xvfb-run` regardless, as `gates.sh` does.
- **A RAM-backed `/tmp`**: Ubuntu 25.10 and later mount `/tmp` as a tmpfs with a per-user quota. A project clone there fills RAM, and Unity's package import fails with error -122 (`EDQUOT`). Keep projects and their `Library/` on disk.
