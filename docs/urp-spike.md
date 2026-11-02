# URP spike: results (2026-10-30)

For Majeric to decide. Throwaway branch `urp-spike`. URP 17.3.0 (ships with 6000.3; nothing downloaded). Machine: RTX 5060 Ti,
20 threads, D3D11, gamma, 2x MSAA, Ultra (6 pixel lights, two cascades to 90 m). The main editor stayed open throughout.

**In short:** the camera split works cleanly. The picture is close. Standalone is about 15-20% faster in frame time; the editor,
where you play, is about 13% **slower** in flight, with more hitches. Forward+ removes the lamp limit outright.

## Numbers

The flight.py route (150 m up, 60 m/s, heading 0, 15 degrees down) rewritten as `SpikeFlight`, so the same code runs in the editor
and in a player: 15 s held still, then 90 s flying, counting PlayerLoop. Both versions have the same effects: atmosphere and ocean
on; clouds, bloom, FXAA off. Day shown; night matched it within 0.2 ms. Repeat runs agreed within 1%.

| | Editor 1982x1239 (whole world) | | Standalone 1920x1080 (no lanes, no rivers: see caveats) | |
|---|---|---|---|---|
| | **Built-in** | **URP** | **Built-in** | **URP** |
| Held: frame ms mean / p95 | 11.8 / 13.2 | 12.0 / 13.3 | 6.9 / 7.0 | **5.5 / 5.7** |
| Flying: frame ms mean / p95 | 11.6 / 15.6 | **13.1 / 16.9** | 4.7 / 7.1 | **4.0 / 6.0** |
| Main thread, flying, mean / p95 | 8.3 / 11.3 | **9.7 / 12.8** | 4.7 / 7.1 * | 4.0 / 6.0 * |
| Render thread, flying | 2.1 | 1.4 | 0.8 | 0.3 |
| GPU, held | 10.3 | 10.4 | 6.7 | 5.4 |
| GPU, flying, mean / p95 | 7.8 / 11.6 | **9.3 / 13.1** | 4.7 / 6.8 | 3.4 / 5.7 |
| Frames over 30 / 50 ms (flying) | 34 / 2 | **47 / 13** | 0 / 0 | 1 / 1 |
| Draw calls, held | 1,229 | 361 | 789 | 235 |
| SetPass, held | 741 | 68 | 467 | 45 |
| Batches, held | 1,218 | 351 | 776 | 223 |
| Triangles, held | 8.3M | 2.3M | 5.9M | 1.7M ** |

\* In standalone the main thread waits on the GPU, so these show the GPU's limit, not CPU work. \*\* Unity's counter; I did not
confirm it independently. The built-in draws everything again for the depth texture; URP copies depth, which is the likely cause
of most of the fall in draws. I did not measure that split.

Standalone extras: all built-in effects on (clouds, bloom, FXAA): 8.2 ms held. URP with clouds, no bloom or FXAA: 6.8 ms held; the
two are not like for like. **GPU Resident Drawer: no gain.** Held 5.5 ms (same), flying 4.9 ms (worse than 4.0 without it), and it
drew no ground at all until Earth was kept out of it. The table's URP columns have it off in standalone; it never took effect in
the editor runs either (the setting it needs was not on yet).

**Forward+:** a square of test lamps on one ground mesh at night: all lit, per-pixel, no limit (about 100 positions, about 200
lights; a duplicated test runner doubled them). Standalone held 5.7 ms against 5.5 ms without. Pad flicker and flashlight dimming:
the per-object limit that causes them is gone by design, but **not tested in motion** (the world has only 28 lights, one near the
route). Yours to fly.

## Renders

`docs/urp-spike/side-by-side.png`: looked at, every panel. Day 150 m matches closely. Night 25 m is not the same spot: the astronaut
stood in a different place, so the pad and ship are out of frame in URP. No fixed-spot night pair exists.

## What worked

- **Camera split, cleanly, first try** (`CameraSplit.cs`, `Assets/Rendering/URP/CameraSplitFeature.cs`): two Base cameras. The far
  one draws to a texture, the near one draws it in first. Far depth is kept as `_FarEyeDepth`. Picked over camera stacking because
  each camera keeps its own depth texture.
- **Atmosphere, and for free ocean, habitat chain and clouds:** the existing shaders run unchanged in one render pass, called with
  the same material list from `PlanetEffects`.
- **Earth** rewritten vertex/fragment, maths in `EarthSurface.hlsl`, cell fold and `_DappleFill` kept. Also ported: Structure, World
  Water, Dappled. 118 Standard materials moved to URP/Lit.

## What failed or differs

- **Editor flight is slower and hitchier.** Cause not found. The standalone gain suggests editor overhead, but that is a guess.
- **No stars at night; the galaxy looks dimmer.** The Star shader needs `CustomPostProcessing`'s events, not raised in URP.
- **Clouds** run but sat on the ground in one standalone shot; unverified.
- **No bloom or FXAA**, which also changes the look of the day shots.
- **Lamps will need retuning:** URP point lights fall off by the inverse square, not built-in's curve. The sun's point light gave
  nothing at 974 km, so its 10% share became a second, shadowless directional light.
- `Camera.onPreCull` never fires in URP, and 8 more scripts than listed rely on it (a small shim covers them).
- Switching pipeline reimports every model: about 25 minutes, three times.
- Cat Coat, and everything off this route, is still pink.

## Estimate of the full port

Roughly **2-3 weeks** of sessions, most of it looking and retuning, not code. A guess from one day's spike.

| Group | Work | Days |
|---|---|---|
| 14 surface shaders left (MoonA/B, Alien; Fair Weather x4; Landscape x2; Glass, Glow, Stipple, Cat Coat, Debug) | follow Earth's template | 2-3 |
| 5 lit vert/frag (Asteroid x2, AsteroidNear, Rings, Bore) | own light hand-offs | 1 |
| About 30 unlit and full-screen | mostly run as they are; check each | 1 |
| Post: bloom, FXAA, ocean and star masks, SunInterior, CabinFlood, selfie | port or use URP's own | 2-3 |
| Scripts: 26 use built-in hooks; 27 use `Camera.Render` (mostly editor sheets); `Shader.Find("Standard")` and `_Color` | mechanical | 2 |
| Look: lamps, shadows, sun, ambient, every space (Fair Weather, ship cabin, planets) | needs your eye | 3-5 |

**Risks:** the look drifts in every space at once; the port collides with shader work on the main branch; the editor slowdown may
be real and stay; lamps must be retuned everywhere; the far colour texture is an extra full-screen target.

## Caveats

- Standalone is a reduced world for both versions: lanes and rivers load through `AssetDatabase`, which a player doesn't have. It
  ran from the project folder so it could find the layout.
- `pad-tansyport` never placed: `SettlementStreamer` doesn't exist in this world, so every run started from the astronaut's start.
  Same route in both versions. The city night runs fell back the same way, so they are not a city test.
- The fly-over spent its last stretch in dusk, since a 90 s flight is a quarter of the day; both versions alike.
- URP's soft shadows, HDR texture and PBR are its own: comparable, not identical.
- One GPU, one resolution, one quiet place. Dense towns may differ, in either direction.

## Recommendation

Not for frame rate alone: the standalone gain is real but modest, the game already runs well past 60 fps here (145+ held), and you
play in the editor, which got slower. Port if you want lamps without limit. First, cheaply, try dropping the built-in's second
depth pass: it may hold much of the gain. Untested.

Your decision.

## Addendum: the URP look test (2026-10-30, evening)

**In short:** day looks right. At night the street network reads from the air and the path is lit by real lamps under real
stars, but the town is much darker and sparser than a lived-in town should be, because only 230 of its 3,007 lights can be on at
once. Lamp cost on the GPU was too small to see. The editor's main thread ran far slower than in the spike, cause not found.
There is **no built-in "before"**: those shots were dropped, so nothing here is a comparison yet.

Sheet: `docs/urp-spike/look/urp-look-sheet.png`, looked at, every panel. Shots, costs and exact spots are in the same folder.

**The test:** Teakside (settlement 0, the capital, 40 cells, centre cell 10191), with TownLights placing from the cell plans: 687
lamps (paths, edges, lanes), 2,320 window lights, 1,162 rough white blocks, each lamp with a visible fitting and each window front
emissive. No fill lights. On: SSAO, ACES tonemapping, a light grade, bloom. Stars and galaxy are back. Linear HDR was not tried: the
project is still gamma. Lamps retuned by eye: street and lane 30, range 24.

| Spot | Frame ms | Main | Render | GPU | Draws | SetPass | Tris | Town lights on |
|---|---|---|---|---|---|---|---|---|
| Night, air | 56.5 | 33.7 | 2.2 | 12.2 | 1,675 | 503 | 2.8M | 230 |
| Night, path | 55.5 | 35.5 | 3.2 | 12.1 | 1,183 | 384 | 2.3M | 230 |
| Night, approach | 46.5 | 30.7 | 1.5 | 9.5 | 2,177 | 927 | 3.1M | 230 |
| Day, air | 47.4 | 26.5 | 2.4 | 14.1 | 977 | 273 | 3.1M | 0 |
| Day, path | 58.0 | 32.2 | 4.7 | 17.7 | 981 | 297 | 2.8M | 0 |
| Day, approach | 38.1 | 20.3 | 2.0 | 12.3 | 918 | 83 | 3.3M | 0 |

Editor, 1236x772, 6 s a spot. Same spots at night, GPU ms: effects off 9.8 / 11.7 / one bad reading; town lights off too 10.5 / 12.5
/ 11.2. So neither the 230 lights nor the effects showed a cost above the noise. Run to run the same day spot moved by 10 ms or
more on the main thread, so these are rough. Main-thread time did not fall with lights or effects off. The test's lamp choice took
4.3 ms four times a second, about 1 ms a frame. The rest is unexplained: 20-35 ms against 9.7 ms in the spike's flight.

**Found on the way**

- **Clouds are broken on URP close to the ground:** a grey or white sheet over most of the frame. Off for every shot here.
- **The sun shone through the planet at night.** Past the 90 m shadow distance the main sun has no shadow, and the Sun Share light
  never has one, so blocks stayed lit. Both now fade as the sun sets at the camera (`SunShadowCaster`). A spike patch, not a design:
  the built-in may have the same fault on these blocks. Untested.
- **Forward+'s 256 lights a camera is a real limit here.** With more lights than that, a chooser has to pick. Street lamps now
  come first, windows last, and from the air the far town is dark. So "no lamp limit" holds per object, not per camera.
- Grass under a lamp goes a strong yellow-green. Still there after retuning.
- A few magenta flecks in the path shots: a shader not yet ported.

**Caveats:** another agent was porting shaders and compiling in this same worktree and editor during at least part of the final run,
so the timings may be inflated and shaders may have changed between shots. The approach spot is a free camera, not from inside the
ship. The blocks are rough stand-ins, so draw counts are not a real town's. Standalone not run.

**For the main-project shots:** `docs/urp-spike/look/spots.tsv` gives each shot's camera position, target and rotation in Humble
Abode's own frame, field of view, screen size, sun height and sun direction. Sun height: night -0.74, day 0.71 (going down). FOV 60,
1236x772, clouds off. The cameras, in body-local metres:

| Spot | Camera | Looks at |
|---|---|---|
| Air | -4651.83252, -427.261169, -4385.82422 | -4599.375, -152.35463, -4158.50391 |
| Path | -4587.19482, -187.719955, -4172.83057 | -4594.3584, -135.25, -4142.81348 |
| Approach | -4452.67578, -1273.71887, -4767.5249 | -4594.04443, -188.503113, -4177.60547 |

`TownLights` and `LookRun` are needed there for a like-for-like town, or the main shots will show an empty Teakside. Both compiled
on the built-in but have never run on it, including its lamp conversion. The spots hold only if the layout bake matches.

## Addendum: clouds, gas giants and the atmosphere (2026-10-30, night)

**Clouds.** `CloudEffect.Render` drew straight away, inside `GetMaterials()`, and URP calls that from `RecordRenderGraph`: the frame is
only being written down then, not run. So the march read the last camera's depth and matrices (the far camera's), the ground stopped
no ray, and rays went on through the planet to the clouds on the far side: the grey sheet. Now Render only sets the material, and
`CloudEffect.Draw(cmd)` runs at the head of the Planet Effects pass. The shader builds its own full-screen triangle, so nothing has to
save and restore the matrices. Gas giants share this and came right with it. No other URP cause turned up: depth, view rays, UV flip and
colour space were all as they should be. Anything that renders for a pass must run in the render function, never while recording.

**Atmosphere missing.** `AtmosphereSettings` kept "up to date" on the shared asset. That flag survives a script reload, so a new play
session's new material was skipped and left empty (radius 0: seen on the live material). It depended on the session, not the view or
the sun, so it looked intermittent. An empty material is now always filled. The same code is on the main branch, untested there.

**Cost.** The march on the GPU (`CloudEffect.Sampler`), half resolution of 1236x772, milliseconds, median of 8 readings:

| View | Before | Sun march every 3rd sample (kept) | Divisor 3 | Divisor 4 |
|---|---|---|---|---|
| Humble Abode, ground | 0.76 | 0.43 | 0.35 | 0.35 |
| In the cloud | 1.06 | 1.04 | 0.78 | 0.61 |
| Above it | 0.99 | 0.88 | 0.69 | 0.60 |
| Orbit | 0.97 | 0.85 | 0.69 | 0.48 |
| Sleeping Giant, whole | 1.99 | 1.06 | 1.51 | 1.21 |
| Just above | 2.44 | 1.26 | 1.54 | 1.23 |
| Inside | 4.43 | 2.47 | 2.39 | 1.93 |

The Before column is the mean of two runs; the others are one run. Tried and dropped: longer strides through empty air (no gain, slower in places), and leaving the erosion noise out of the sun's
rays (under 10% on giants, and it darkened them visibly). Light reuse adds a little grain deep in the haze. Not built: temporal reprojection.

Renders: `docs/urp-spike/clouds/`. The review camera differs from the Game view: a copy gets no star fade, so stars show by day in shots only.

## Addendum: glass on URP (glass-agent)

The elevator's glass was opaque because `SpaceElevator` set Standard's `_Mode`, blend and `_ALPHAPREMULTIPLY_ON` on a
URP/Lit material, which reads `_Surface`, `_Blend` and `_SURFACE_TYPE_TRANSPARENT`. `UrpMaterials.MakeTransparent` (Assets/Scripts/Game)
now sets a URP material up for glass in one place (premultiplied or plain alpha, no depth write, no shadow, Transparent queue);
the elevator uses it, and `SetSmoothness` for URP's `_Smoothness`. `Heliopause/Vertex Glass` already worked (the shuttle canopy
reads clear from the seat). The two saved ship window materials (Fade on main) lost their state in the move: `UrpGlassFix.Fix`
(Heliopause/URP menu) restores them, `UrpGlassFix.Report` lists every transparent material. Renders: docs/urp-spike/glass/.
Planet effects run after the skybox and before transparents, so glass is not hazed by the atmosphere at long range.

## Addendum: the full port (2026-11-01)

Majeric: "DO the URP conversion." `urp-spike` now holds the main line to 6b3fbbe on 6000.3.27f2, with these decisions:

- **The sun.** The point sun can't work on URP (inverse square at millions of metres), so its share is a shadowless directional light,
  Sun Share, made by `SunShadowCaster`. The night gate works as on the main line, except that the bodies a near camera sees at night are
  drawn on rendering layer 2 and the share is masked to that layer, because Forward+ ignores a light's culling mask. Light layers are a
  define in `UrpLitKeywords.hlsl`, not a keyword, so they don't double every variant. `RenderSettings.sun` keeps the pipeline's main
  light on the shadowed sun when the share outshines it at dusk.
- **Lamps.** `LampFalloff` brings every point and spot light up by range^2 / 25, which is the old curve past a fifth of the lamp's range.
  It works through the light's colour, so scripts that set intensity every frame keep working. Under a lamp it's brighter than before.
- **The 256-light cap.** The chooser already existed: `WorldStreamer.NearLamps` picks the nearest lamps. It went from 12 to 200.
- **Bloom and FXAA** are URP's own. Bloom is set from the old effect's asset (threshold 2, intensity 0.21). Tonemapping, the grade and
  SSAO are off, so the picture stays the game's.
- **HDR buffer** 64 bit: the default 32 bit format has fewer steps than 8 bit near mid grey in gamma, and the built-in's was 64 bit.
- **Lamp shadows** are on (additional light shadows): the flashlight and the ship's floodlight cast them.
- **CabinFlood and SunInterior** draw after transparents, in `CameraSplitFeature`.
- **The ocean mask** is no longer drawn: no shader reads it.

**Why editor flight was slower (not measured yet):** the editor compiles C# in Debug. Built-in's render loop is native; URP's is C#, so it
runs unoptimised in the editor and not in a player. The worktree's editor is now set to Release.

**Measured (2026-11-01), one run each, editor, 1982x1239, vsync off, the same start, 150 m up, 60 s at 60 m/s:**

| | Built-in, Debug code | URP, Release code |
|---|---|---|
| Held: frame ms | 15.0 | 11.2 |
| Flying: frame ms mean / p95 / worst | 18.9 / 35.5 / 1,982 | 10.3 / 16.7 / 133 |
| Frames over 33 ms / 100 ms | 177 / 19 | 26 / 10 |
| Main thread, flying | 15.2 | 9.2 |
| GPU, flying | 7.3 | 8.8 |
| Draws / SetPass / triangles, flying | 422 / 223 / 3.4M | 251 / 78 / 1.6M |

Not like for like: the two differ in code optimisation. Part of the spike's slower editor flight was URP's own warning, logged with a stack
trace every frame because the far camera's picture had no depth buffer: gone. Debug against Release on URP alone wasn't measured.
