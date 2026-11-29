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

## Open questions

None yet; the rerun's report and a screenshot come first.
