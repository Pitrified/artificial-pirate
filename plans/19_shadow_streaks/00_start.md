---
status: in progress
priority: 1
description: |
  Shadows of ships and houses seen on the phone stretched very long and nearly flat on the ground,
  now and then; find why from logs of a rerun, then fix it.
comment: |
  Seen on the phone during the island forts' device run, on feat/18_island_forts; this branch is cut from it.
---

# Shadow streaks

## The report

The user, 2026-11-29, after the island forts' phone run: "Then we saw some weird shadows from the ships and houses, super long almost flat on the ground. Hard to replicate, not constant."

Asked for details, the same day:

- the view was the chase or the bird's eye;
- it was on the settled island, by the village (and the fort);
- the shadows changed as the camera moved with the ship.

The user will take a screenshot when it comes back; until then a rerun with logs.

## Where things stand

Read in the code and settings, 2026-11-29:

- **One light, fixed.** The Game scene has a single directional light, `DirectionalLight`, about 50 degrees above the horizon (rotation about (50, -30, 0)), shadows hard, strength 1, bias 0.05, normal bias 0.4, near plane 0.2.
  No code moves it, and no other light is made at runtime.
  The lighting settings name no sun, so URP takes the brightest directional light as its main light.
  A low sun is not the cause: shadows that long need it near the horizon.
- **The phone's shadows** (`Mobile_RPAsset`): one cascade, 1024 map, distance 50 m, depth and normal bias 1, no soft shadows, no shadows for other lights.
  The desktop (`PC_RPAsset`) has 4 cascades over the same 50 m, soft shadows.
- **The camera** clips at 0.3 and 1000 m.
- **Casters**: the island meshes are built in code (`WorldStreamer`, a `MeshRenderer` with the default casting on); the scene and prefabs hold no renderer with casting set either way.

## Hypotheses

- H1, a caster flattened at the edge of the shadow volume.
  With one cascade, the light's shadow box is fitted around the 50 m the camera sees, and URP flattens casters in front of its near side onto it ("pancaking").
  A large island mesh that reaches outside the box can then smear its depth and give streaks along the light, which come and go with the camera's position.
  Fits: the settled island, moving with the camera, not constant.
- H2, the shadow box stretched by the view.
  The chase and the bird's eye look down at a slant; one 1024 map over that slice gives texels several times longer along the view than across it, and with a depth bias of 1 a shadow can read as drawn out along the ground.
  Fits: changes with the camera; less well "super long".
- H3, something not in the code read: a light turned or added, a quality level or render asset switched at runtime.
  The logs settle it either way.

## Decisions

- **Logs first, no fix yet**, per the user: "Add some logs in the APK then I'll rerun it and see if it happens".
  A fix chosen now would be a guess between H1 and H2.
- **Branch**: `feat/19_shadow_streaks`, cut from `feat/18_island_forts` rather than from `main`, the user's choice, so the APK has the forts the streaks were seen with.
  Merge 18 first, then 19.
- **The logger** is development-only, created in code by `GameSceneWiring`, which is given the sun by a new serialized field (`Light.GetLights` is deprecated, and its warning fails the compile gate); it finds the colliders near the camera with a physics overlap into a fixed buffer, since the repo forbids the scene-wide finds (`docs/systems/logging.md`, "Shadow samples").

## The rerun, 2026-11-30

The user: "Happens going out of helm view to the next one, very briefly".
Their report (Pixel 7 Pro, dev 6747cb2+dirty, the code of d208814, the giant, 152 s) shows:

- **The sun never moved**: 50, -30 in every sample. Quality Mobile, `Mobile_RPAsset`, one cascade, 1024, 50 m, as read. The light half of H3 is out.
- **The views cycle** BirdsEye, Helm, Chase; "the next one" after the helm is the chase.
  A sample taken on a change of view catches the camera where the previous view left it, before the ease begins, so each "Chase" sample at a change shows the helm's pose.
  On the giant the helm is about 12 m up and looks level (pitch -1 to 0.7 degrees); the chase settles about 45 m up at a pitch of 5.7; the bird's eye 120 m up at 48.
- **"Very briefly"** fits the change of view: `CameraController` eases from the old pose to the new over `SwitchSeconds`, 0.5 s, lerping the position and slerping the turn.
  Nothing else in the code changes with the helm: no renderer, light or camera setting.
- **The settled island near the helm**: at 148 s, at the helm's pose, the island mesh `Island (1, 0)`, 347 x 31 x 332 m, reached within 50 m of the camera (its centre 190 m away).

What it does not show: the frames of the ease itself; samples come every 3 s and at the start of a change.
H2 as written is weaker than it looked: with one cascade URP fits the shadow map to a sphere around the camera's first 50 m, which does not stretch with the pitch.
Still open: what during a 0.5 s move from a low, level pose up to the chase makes shadows read long and flat; a capture of those frames is the next step.

## The capture, 2026-11-30

A sequence at 30 frames a second, random seed 7, the giant at (-380, 60) heading 215 toward the settled island, Mobile quality, the helm, then the chase after 1 s (`SequenceCaptureTests` with `CAPTURE_SWITCH=Chase@1.0` and `CAPTURE_QUALITY=Mobile`, added for this).
It shows the streaks in frames 33 to 38, 0.1 to 0.3 s into the ease, and none from frame 40.

They are the giant's own sails, yards and rigging, shadowed on the water to starboard: the shapes are the sails, with the yards and lines in them.
They are long because the masts are tall: at a sun 50 degrees up a shadow runs 0.84 times the height it falls from, so a 60 m mast throws one about 50 m long, flat on the water.

What is wrong is not their shape but that they are almost never drawn:

- the shadow distance, 50 m, is measured from the camera;
- the chase on the giant sits 45 m up and about 37 m from the ship's centre, so almost nothing within 50 m of it is below the camera: the settled chase (frames 40 to 74) draws no shadow at all, of the ship or of anything else; the bird's eye, 120 m up, never can;
- the helm is on the deck, with the shadows within reach but mostly beside or behind the view;
- during the 0.5 s ease the camera passes through the poses where the shadows are both within 50 m and in view, so they appear and vanish in a few frames.

So H1, H2 and H3 are all out: the streaks are correct shadows, seen only while the camera passes within reach of them.
On the smaller ships the same holds at a smaller scale; the user saw it on the houses too, which the logs and capture did not reach (the village was more than 50 m away).

## Open questions

- Q1: How should the shadows behave, now that the streaks turn out to be the real shadows, shown only while the camera passes within 50 m of them?
  - a. The shadow distance follows the view: each frame, set to the camera's distance from the ship plus the ship's length, so the ship's and what is near it always cast; one 1024 map spread over up to about 250 m in the bird's eye gives soft, coarse shadows there, and costs more casters drawn, to be measured on the phone (the GPU now uses about 12 of its 16.7 ms).
  - b. Shadows off on the phone: they are hardly ever seen now, so it removes a pop-in and saves the shadow pass; the helm loses its shadows on deck.
  - c. A fixed larger distance, such as 150 m, for every view: simple; still nothing in the bird's eye, and the pop-in moves further out rather than going.
  - Recommended: a, because it makes the shadows steady in every view, which is what the scene was built to show; b is the fallback if the phone's GPU time says no.
  - ANS: "a larger range, point is fixed at the stern of the boat (so it does not change by camera swaps). we try to push it 200m and see how much it impacts." And: "i do not see the shadows in the village, that's weird to see."
    Folded in: shadows reach 200 m around the ship's stern in every view.
    URP measures its shadow distance from the camera only, so each frame it is set to the camera's distance from the stern plus 200 m: everything within 200 m of the stern that is in view casts, whatever the view.
    The village had no shadows because it never came within 50 m of the camera; the phase checks it casts once in reach.
    The cost is measured on the phone before the value is kept.
