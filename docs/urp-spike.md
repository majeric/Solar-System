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
