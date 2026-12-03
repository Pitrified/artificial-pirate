# Building an asset from a reference

How a game object is made here: a Blender script builds it, Unity imports the FBX, and passes compare it against a photograph until it reads the same.
Everything runs headless; a session can do it unattended. The skill `.claude/skills/build-asset/` is the short form of this page.
The target is **stylized**: the same proportion, silhouette and palette, in the game's shading, not a photoreal copy.
The method is adapted from house-renderer's `match-reference`; the worked example is the barrel (`Tools/asset_builders/builders/barrel.py`).

---

## 1. Build it or take it

- **Build it** when the numbers exist: barrels, crates, planks, masts, buildings, anything made of parts with dimensions.
- **Take it** when the shape is the thing: people, animals, foliage. The ships' crews are the exception, built (below): one style with the ship they stand on, and merged into its hull at no draw call of their own. A taken asset must allow shipping in a commercial app with ads:
  - yes: CC0, public domain, CC BY 4.0 (credit author, title, link, licence, changes), MIT / BSD / Apache 2.0 / zlib (keep the notice), the Unity Asset Store EULA (in a build only, never its source files in a public repo);
  - no: CC BY-SA (share-alike's reach into a game is unclear), CC BY-NC (ads are commercial), CC BY-ND (we adapt), "personal" or "editorial" only, no licence.
- A taken model still goes through a builder script that imports, scales and exports it, so the FBX in the tree is reproducible.
- Every taken asset, and every reference photograph kept in the repo, gets a row in `Tools/asset_builders/references/CREDITS.md`. A build with a CC BY asset needs an in-app credits screen.

## 2. Before the first render

1. **Find references.** Wikimedia Commons is searchable by category with each file's licence in one API call:
   `https://commons.wikimedia.org/w/api.php?action=query&generator=categorymembers&gcmtitle=Category:<Name>&gcmtype=file&gcmlimit=100&prop=imageinfo&iiprop=url|extmetadata|size&iiurlwidth=900&format=json`
   (`extmetadata.LicenseShortName`). Download the 960 px thumbnails one at a time with a pause; Commons answers 429 to a quick burst. Use a generic User-Agent, nothing personal.
2. **Choose one** on a contact sheet: side-on, the object whole, a licence from the list above, ideally the same kind of object as the real numbers. Keep it in `Tools/asset_builders/references/<name>/` (outside `Assets/`, so Unity does not import it), and add its credit.
3. **Find the real numbers** for that kind of object (a product sheet, a standard): dimensions first is cheaper than measuring pixels, and a photograph in perspective gives ratios, not sizes.
4. **Write what right looks like**: a numbered list, from the reference, of what has to read correctly (silhouette ratios, part count and placement, widths, features, palette). Six lines for the barrel. It is the checklist and the stop condition of a loop nobody watches.

## 3. The builder

`Tools/asset_builders/builders/<name>.py`, a `uv` project with Blender's `bpy` (no Blender install):

- `PARAMS`: the defaults, each with its unit and where the number came from.
- `build(params)`: makes the model's objects in the current scene, in **metres, Z up, origin at the base centre, -Y facing the viewer**.
- **Material slots are names** (`Wood`, `Iron`); their colours are a probe preview only. Unity's materials are made in Unity: Blender materials do not survive FBX reliably.
- Parametric where the object is (heights, counts, positions), fixed where it is not.
- Hard edges are `sharp_edge` attributes on a smooth-shaded mesh: an edge left smooth rounds a flat band into a tube.

```
cd Tools/asset_builders
uv sync                                                    # once
uv run --no-sync python build.py barrel                    # FBX into ArtificialPirate/Assets/Art/Models/
uv run --no-sync python build.py barrel --no-fbx --probe out.png --view 0 5   # shape pass
uv run --no-sync python build.py barrel --set hoop_width=0.05 --no-fbx --probe out.png
```

`build.py` prints the triangles, slots and size. The probe renders the model alone with Cycles on the GPU: one sun, a uniform sky, a grey ground, framed from its bounds; `--reference` writes the photograph beside it.
The FBX is written for Unity (Y up, units applied, axis change baked) and **byte-identical on a rebuild**, so git shows only real changes.

### Families of objects: ships

Several objects of one kind share one builder, and each type is a module of numbers over it.
The package `builders/ship/` builds a ship from a dict, and `builders/sloop.py` is the sloop's `PARAMS` with `ship.build`, so `build.py sloop` writes `Sloop.fbx`.
Its modules are the parts: `hull`, `rig`, `sails`, `rigging`, `fittings`, `props`, with `mesh` for the primitives.
A ship is the hull (with its bowsprit, the masts' channels, fittings and crew), its flag, and for each mast `<Name>Mast<i>` (the mast, its tops and standing rigging, the stays it holds up from behind and its jibs' stays), its sail states (`<Name>Mast<i>Sailing<b>`, set for each of the wind's bands `sails.WIND_BANDS_DEG`, and `<Name>Mast<i>Anchored`, furled, of which the game shows one), and `<Name>Mast<i>Stump`, shown when the mast breaks; and each gun's barrel, `<Name>GunStarboard<i>` and `<Name>GunPort<i>` (stern to bow), `<Name>GunBow<i>` and `<Name>GunStern<i>` where it has them, its origin at its trunnions so the game can aim it (`make_object` takes an origin), the truck carriages of an open row staying in the hull. The flag's origin is at the masthead, which the game turns it about. The masts are numbered in the order of `PARAMS["masts"]`. `build.py` prints the triangles per object, and `--hide <object>` leaves one out of the probe.
The ship's `SO_ShipType` carries its hull's side along the length, sampled from `half_beam` at its stations, closer at the ends and moved by a bow's overhang, and its `tumblehome` (`docs/systems/ship-controller.md`); a reshaped hull samples them again.
It carries the guns' muzzles and the helmsman's eyes too, which `build.py <type> --no-fbx` prints as `guns`, `bow_guns`, `stern_guns` and `helm_eye` (a builder may define `report(params)`, more numbers for the printed JSON); moved gun ports are copied again (`docs/systems/combat.md`).
A new type is a new parameter set (`sloop.py`, `brig.py`, `frigate.py`, `giant.py`); the parts the bigger ones added are `raised_decks`, `open_rail` (between two fractions from the stern the hull's side stops at a sill `hull.SILL` above the deck and the cap rail stands on posts over it, with a middle rail; the bulwark's ends are upright, a painted band must sit under the sill, `OpenRailError` otherwise, and the channels drop to the sill; every type has one, closed at the bow and the stern where the ports, catheads, windows and galleries are), rows of `gun_ports` (open on carriages, covered with the muzzles through the ports, or painted with no guns), `chase_ports`, `stern_ports` and `stripes` (`builders/ship/fittings.py`), the hull's `tumblehome`, `stations`, `entry` (how fine the bow), `bow_overhang` and `stern_overhang` (the stem and the counter leaning out above the water, everything above the rail moving with them), `bands_follow_sheer` (stripes and covered rows of ports rising with the rail), `deckhouses` and `boats` on davits, `run` and `transom_water` (a counter stern: narrow at the waterline, round and wide at the rail), `stripe_scrolls`, `stern_gallery`, `camber` (the square sails' belly: a full bag across the chord, a fore-and-aft sail's draft forward with a flat leech and twisting off toward its head, a line of tension from each clew to the head, and each sail leaning its belly its own way from its name's hash), `lifts_under_sails` (false drops a yard's lifts under a set sail sheeted to it, for close-set yards), and the `staysail` sail kind on the stay between two masts. A `transom_slot` paints the transom from the band up in its own material (made once in the project, as `M_SternPanel` for the frigate's blue), and `stern_window_rows` stacks the stern windows. `anchors` hangs a bower anchor a side from a cathead near the bow (the brig, the frigate and the giant). `quarter_galleries` stands a windowed gallery out from each side at the stern, from the raked transom's face forward, in the transom's paint (the frigate). `manned_yards` stands sailors on footropes along each mast's lowest yards in the anchored state (the giant: its two lowest). A reshaped hull is sampled again into its type's waterline curve and gun positions (docs/systems/ship-controller.md). A ship's flag flies on a staff above its tallest masthead, clear of the sails, at most 4.5 m long. A bigger ship's rig starts best as the brig's scaled above its deck to each mast's height, lengths included: the brig's proportions are known to clear. When it needs a part the builder lacks, the part is added to the package as a parameter, never named after the type.
The crew is `builders/ship/figure.py`: a sailor is built over a skeleton of joints (a pose), smooth tubes of a few sides between them, his dress (hat, tricorne, bandana, knit cap or hair; shirt, waistcoat or coat; sash, neckerchief, beard; slops, breeches and stockings, or boots) picked from his number so a crew varies and a rebuild is the same, his proportions from Rowlandson's seaman (`references/crew/`). Poses: standing, hands on hips, arms crossed, hauling (on a line from the rail through his hands), kneeling at a gun, and forearms over a yard aloft. A type's `crew` lists `[t, x]` with a pose after them if not standing; `gun_crews` kneel at that many guns of an open row; `manned_yards` as above. Every build prints `clearance <Name>Crew`, how many sailors have something of the ship (hull, fittings, carriages, masts, barrels) inside them; a new list should leave it at 0. `build.py sailor --no-fbx --probe out.png` shows a row of them (`count`, `first`, `poses`) for the probe only.
A rope is `mesh.rope`: a smooth three-sided tube through its points, mapped by its own diameter (u in lays along it, v once round), so `T_Rope` and its normal map (`textures.py rope`: three strands with darker grooves) show the same lay on a thick rope and a thin one. The running rigging (braces, lifts, sheets, the boats' falls) is hemp, in the `Hemp` slot; the standing rigging, ratlines and footropes are tarred, `Tar`, a dark brown. A rope hangs in a parabola of `rigging.SAG_SEGMENTS` under its chord, its drop at the middle a fraction of its span across the water by kind (`rigging.SAG`): the running rigging most, the stays a little; the shrouds and ratlines are taut, and a stay carrying a sail stays straight along the sail's edge. A rope that does not sag keeps two points. Each lower shroud starts at a pair of deadeyes with their lanyard on the channel; a brace starts at a block at the yard's end. The `boats` are open (white outside, wood inside, a transom, sheer, thwarts and oars) and hang from davits of spar wood, upright from the hull's side under the rail and bending out over the boat, with a block and a two-part fall at each head.
The ropes are led as a ship's are, so they stay clear of the sails: braces forward to the mast ahead, the lee running backstay let go, the booms swung out only as far as the lee rigging lets them, a jib's stay made fast high enough above the yard behind it.
`clearance.py` checks it on every build, along every segment of a rope (the grace at a rope's ends, where a sheet meets its clew, measured along the rope): it prints, per sail state, any rope that passes through a sail or a furl (`clearance SloopSailing0: 0 ropes through sails`), for every band. A rope through a set sail eases that kind of sail toward the centreline a degree at a time (`Trim.eased`: the yards, the boom and gaff, the jib sheets) until it clears; a band that cannot clear ends with its yards square and the sails aback, so the count shows it. A new type, or a new trim, should leave it at 0. The bands live twice, in `sails.py` and `SO_SailTrim`; `BuiltModelTests` reads one against the other.

Ships break two of the props' conventions:
- The origin is on the design waterline amidships, not at the base, because a hull is placed by its waterline.
- The bow points to -Y in Blender, which the FBX export turns into Unity's +Z, the ship's forward; `BuiltModelTests` checks it. The probe's `--view 270 5` shows the starboard side, bow to the right.

Slots are named by the parts and shared by every ship (`BuiltModelTests` lists them). UVs are in metres, so a textured material tiles by metres (a 4 m tile is a tiling of 0.25); a rope's are by its diameter, at a tiling of 1. Props take their colours from one palette texture (`builders/palette.py`, `textures.py palette`): a face puts its UVs on a swatch, and many colours cost one slot. A type with its own paint gets a material override on its prefab variant.
Two more textures come from the same script: each ship type's map icon (`textures.py map_icons`: its hull from above, drawn from the builder's numbers, so a new type's comes with it) and the app's icon (`textures.py app_icon`: a flat brig at sea, the adaptive icon's background, `T_AppIconClear` its foreground).

### A settlement: the village builder

`builders/village.py` builds one FBX, `Village.fbx`, of five objects: `Village0` to `Village3`, four layouts of the same kind of village, and `Pier`.
The game shows one layout, picked by the island's seed, and the pier; each is one draw, since there is one slot, `Palette`, and every colour is a swatch of the palette texture (plaster, timber, thatch, shingle, stone, door, window, pier wood).
The frame is the settlement's, not a prop's: the origin is the pier's root at the waterline, -Y out to sea (Unity +Z, so the game turns the settlement by its bearing), +Y inland, Z up.
Every object has that same origin, so a layout and the pier line up when they are placed together; a layout can be mirrored.
A layout is a list in `PARAMS["layouts"]`: each building has a kind (`house`, `storehouse` or `tavern`, whose sizes are in `PARAMS["kinds"]`), a place, a yaw (0 puts the door toward the sea), a wall (`plaster`, `plaster_ochre` or `timber`) and a roof (`thatch` or `shingle`); a `well` or `barrels` stand beside them.
The count and the footprints are numbers, so a hamlet or a town is a new list.
`check_layout` runs on every build and raises `LayoutError` for a building off the strip (12 to 62 m inland, 45 m each side), on the pier's line (4.5 m each side of it, up to 50 m inland) or under 3 m from another.
The strip's ground is 1 to 3 m high and not flat, so each building has a stone foundation from its floor (2 m) down 3 m, and a step at its door.
The pier runs from 5 m inland of the root to 50 m out, 8 m wide, its deck 1.5 m above the waterline, on piles in two rows every 5 m down to -20 m, with curbs and bollards along both faces.
`--hide Village1 --hide Village2 --hide Village3` probes one layout; the objects overlap, so a probe without a hide shows all four at once.

`--set scale_marks=true` adds, for the probe only, 1.8 m figures at the pier and at each door of the layout `marks_layout`, a 34 x 9 m box for a brig alongside the pier, and the sea and a shore of 1 to 3 m.
`build.py` leaves any object with the custom property `probe_only` out of the triangle count and the FBX, so the marks never reach Unity; `--hide ScaleMarks` leaves them out of a probe that has them.

### A battery: the fort builder

`builders/fort.py` builds one FBX, `Fort.fbx`: a horseshoe stone battery of about 31 m across and 28 m deep, and its six guns.
The objects are `Fort` (the stonework with the guns' carriages, one draw) and `FortGun0` to `FortGun5` (the barrels, each its own object with its origin at its trunnions so the game can turn it).
There is one slot, `Palette`; the stone is three swatches (`stone`, `stone_pale` for the cordon, the parapet's top and the tower's coping, `stone_dark` for the plinth), the last two appended after the village's.
The frame is the fort's, as the village's: the origin at the waterline under the middle of the seaward face, -Y out to sea (Unity +Z), +Y inland, Z up.
Every object has that origin, so a barrel sits in its embrasure when they are placed together.
The stonework runs from 4 m below the waterline (into the beach) to a gun platform 9 m above it; the walls are battered (`batter`, 0.12 m in per metre up), with a dark plinth to 1.5 m and a cordon standing out of the wall's head.
The parapet is 1.2 m high, notched at each embrasure down to a 0.6 m sill and splayed inward (`embrasure`: 1 m wide at the outer face, 2.2 m at the inner one).
A magazine tower stands on the platform at the back, flush with the rear wall, and a stair of 16 steps runs down the rear wall to the ground; the parapet is open at the stair.
The front is a half-round of `radius` drawn as `2 x guns` flat faces; counted from the left flank, every second vertex is an embrasure, so the guns are 30 degrees apart.
`PARAMS` are the numbers; `check_guns` raises `FortError` when a muzzle is not between the parapet's inner and outer faces or the barrels sit lower than the sill.

The guns reuse the ships' shapes: `props.carriage` (cheeks, bed, axletrees and trucks, turned to any bearing) and `props.barrel` (the barrel with its rings, knob and trunnion pins) are the per-gun functions that `props.cannons` and `props.barrels` call for a ship's ports.
Each gun points level along the line from the front's centre through its embrasure, its trunnions 0.85 m above the platform, its carriage's front 0.15 m inside the parapet's inner face.
`build.py fort --no-fbx` prints `guns`, each muzzle's centre in Unity's axes (X to the right of someone in the fort facing the sea, Y up, Z to sea) in metres from the origin, in the order of the objects: `FortGun0` has the lowest X.

`--set scale_marks=true` adds, for the probe only, three 1.8 m figures (on the platform, on the shore and at the waterline), a 34 x 9 m brig's box 32 m off the front, and the sea and a shore; `build.py` leaves them out of the count and the FBX, as with the village.
`--view 0 80` looks from above, `--view 35 6 --lens 24` from out at sea at about helm height.

## 4. The Unity side

Run in batch mode, as `docs/headless-unity.md` describes (`$UNITY ... -executeMethod <method> <arguments>`):

1. **`Game.Editor.ModelSetup.SetUpFromCommandLine -modelPath Assets/Art/Models/<Name>.fbx`**: import settings for a static prop, and each slot mapped to `Assets/Art/M_<slot>.mat` (URP Lit, created if missing). The mapping lives in the `.meta`; run it again when a slot is added. Slots are shared by name across models, so two woods need two slot names.
2. **`Game.Editor.MaterialTuning.SetFromCommandLine -material Assets/Art/M_<slot>.mat -baseColor r,g,b [-metallic m] [-smoothness s]`**: the palette, sRGB 0 to 1.
3. **A prefab** `PF_<Name>` with a simple collider, and its placement in a scene, through a temporary editor method named for what it does (`docs/headless-unity.md` §4).
4. **`Game.Editor.SceneCapture.CaptureFromCommandLine -captureOut shot.png [-captureEye x,y,z -captureTarget x,y,z -captureFov f]`**: the object in the game's own scene, camera and light. This is where the look is judged.
5. **A case in `BuiltModelTests`** (EditMode), for the imported model: size from the builder's numbers, pivot at the base ring's centre, no rotation or scale on any transform, the slots mapped.

## 5. The passes

One class of change per pass, numbered `r<N>` in a scratch folder, never over a kept file. Look at the reference again every pass.

1. **Shape, in the probe**: silhouette, proportion, part placement. Measure rather than guess: `measure.py profile IMAGE X0 Y0 X1 Y1` prints brightness and chroma along a box, and bands, hoops or planks show as steps (the barrel's galvanised hoops are low chroma against the oak). Average both ends of a symmetric object to cancel perspective.
2. **Detail, in the probe**: widths, edges, small features, with `measure.py crop` putting the probe and the reference side by side.
3. **Palette, in the Unity capture**, measured:
   - pick a **neutral patch** present in both pictures and lit like the rest: something white or grey (the barrel used its steel hoop, since a cellar has no white). Ratios to it remove the photograph's white balance and exposure and the render's;
   - when the neutral is **the same object in both pictures** (a part of the model, like the hoop), the ratios carry value and hue. When it is not (a grey rock in the photograph, a grey card in the render: `SceneCapture -captureGreyCard x,y,z`), they carry **hue only**: the two greys' albedos differ. Compare chromaticity (each ratio over their mean), and set the value by what the material plausibly is. Check the "neutral" is neutral: the crate's rock measured `#bec5ad`, green with moss, so it gave brightness only (`"neutral_mode": "luminance"` in the spec) and the photograph's own white balance was trusted for hue;
   - **match the patch that stands for the face**, a median over most of it, not a corner: the crate's lower-left corner was browner than its face. Say which patch and why;
   - `measure.py measure SPEC capture.png` prints each patch's ratio to the neutral and how far it is from the reference's (the spec format is in its docstring; the barrel's is `references/barrel/spec.json`);
   - ratios fix the colours' relation only: anchor one colour by hue and a plausible value for the material, derive the rest from the ratios;
   - `measure.py correct R G B --target ... --current ...` moves a colour by the measured factor in linear light; stop when the chosen patch is within a few hundredths. Two captures did it for the barrel.
4. **Motion, in a sequence.** Anything that moves (a float bobbing, water, a flag) is judged over time: the sequence capture of `docs/headless-unity.md` §3 and `measure.py sheet / gif / motion / track`. A still of moving water says nothing about whether it moves right.
5. **Texture is a separate question.** Compare a patch's spread as well as its median; flat colours cannot carry a grain (the barrel's spread is 8 against the photograph's 30, the crate's about 1 against 87). A weathered board reads grey to the eye because of light and dark streaks around a warm median; a flat colour at that median reads browner. Say so rather than chase it; a small tiling texture is the upgrade.

## 6. Budget

A model is made to look right first; its cost is then judged on the phone, by the frame time (`docs/performance-budget.md`), against a run from before it. No triangle count is a target. Each material slot is a draw call per instance.

## 7. Pitfalls seen here

- **FBX rebuilds differ** unless the exporter's clock and Python's hash seed are fixed; `build.py` does both.
- **Bounds are not the pivot**: a feature on one side (the barrel's bung) moves the bounds' centre; test the base ring.
- **Smooth shading rounds what should be flat**: mark the ring edges of a band sharp.
- **The first editor render after opening a scene is unlit**; `SceneCapture` renders twice.
- **Emission set from a script is undone on the next import** unless the material's `globalIlluminationFlags` include an emissive mode: URP rewrites `_EMISSION` from those flags. Set `RealtimeEmissive` with the keyword.
- **Commons rate limits** quick downloads; one at a time, thumbnails.
- **A very dark colour reads blue-black** under the sky's ambient light and reflection: the tar at 0.12, 0.09, 0.06 did; at 0.24, 0.16, 0.09 it reads brown.
- **A thin tube with a strong normal map glints white against the light**: the sky's reflection at grazing angles. The rope materials have environment reflections and specular highlights off.

## 8. How a run ends

1. **The list reads correctly** in the Unity capture,
2. **or a line clearly cannot**, and the run says which and why (the barrel's grain),
3. and either way **the findings are written**: what was measured, what each pass changed, what is still off, in the plan, and anything general here.
