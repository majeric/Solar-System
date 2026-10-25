# World performance: measurements (2026-10-24)

Measured for Majeric's `world-performance` to-do. Measurement only: no layer code was changed. Tools: `python tools/perf-survey.py`
and `Assets/Scripts/Game/World/Editor/PerfSurvey.cs` (stand on a place, measure frame times, render counters, each layer switched off in turn,
lights, mesh memory; or watch streaming for hitches). Raw numbers: `Temp/perf/*.json`. Renders (numbers in the names) are in the session scratch
folder `scratchpad/perf/`.

**Read these first.**
- Measured in the editor (Game view, play mode, ultra quality, 4 shadow cascades to 150 m), so absolute ms are pessimistic; the ratios are what matter.
  The machine is CPU bound everywhere: CPU frame time equals frame time, GPU is 7-15 ms.
- Unity's triangle counter counts every pass (depth, 4 shadow cascades, the near and far camera of the split), so "counted" triangles are
  roughly 8x the geometry on screen. "In view" figures are the mesh triangles of renderers inside the frustum (one pass). Instanced countryside is
  the streamer's own count (main camera).
- Per-layer figures come from switching a layer off for 3 s and diffing. Triangle deltas are stable; draw-call deltas are fair; frame-ms deltas are
  noisy (+-5 ms) and shown only as a hint.
- Day and night differ: Teakside, Thwaite and the elevator base were at night (sun shadows off, lamps on); Ambersound, the Appleforth farmland and
  Sorrelcombe's neighbours in daylight. Time was not frozen.

## Per view

| View | Avg ms | p95 | Worst | Counted tris | Draw calls | SetPass | Shadow casters | Real lights |
|---|---|---|---|---|---|---|---|---|
| Humble Abode from 2.5 km up (orbit-ish, falling) | 42.5 | 71 | 85 | 29.9M | 2,119 | 1,677 | 198 | 24 |
| Ambersound, a city in Saltmere (day) | 39.4 | 73 | 97 | 60.7M | 1,006 | 909 | 257 | 30 |
| Teakside, Thwaite (night) | 23.1 | 38 | 83 | 51.0M | 2,343 | 1,837 | 476 | 37 |
| Appleforth farmland line (day) | 22.4 | 42 | 91 | 38.0M | 1,226 | 766 | 293 | 24 |
| Elevator base (night) | 23.9 | 43 | 80 | 45.4M | 1,664 | 1,227 | 407 | 35 |
| Sorrelcombe, Carrowmoor (night) | 17.6 | 32 | 81 | 36.8M | 889 | 536 | 217 | 24 |
| Dryfield farmland line (night) | 15.5 | 17 | 22 | 36.4M | 1,194 | 768 | 112 | 24 |
| Thwaite tea terraces (night) | 15.7 | 18 | 58 | 28.0M | 976 | 653 | 50 | 28 |
| Harrowmere Viaduct, ancient site | 13.0 | 16 | 55 | 25.6M | 612 | 439 | 76 | 24 |
| (baseline: every world streamer switched off, planet only) | 11.1 | | 44 | | | | | |

Lights: 24-37 enabled, of which only 2 cast shadows (the sun, one spot); the rest are 17-30 unshadowed point lamps (the lamps add ~1 pass
cost each in forward). Settled frames are the cost; the worst frames in the table are mostly the first seconds after arriving.

## Per layer (in view, one pass, plus what removing it saved)

Settlement meshes are one mesh per building. Mesh memory is the CPU+GPU copy Unity reports.

| View | Layer | Renderers (unique meshes) | In-view tris | Mesh MB | Counted tris saved | Draw calls saved |
|---|---|---|---|---|---|---|
| Teakside | planet (one near mesh) | 1 | 2.88M | 231 | 31.8M | ~10 |
| | countryside (instanced) | 41,510 instances | 4.0M | | 8.9M | 423 |
| | ground patches | 13 (13) | 0.86M | 80 | 8.7M | 133 |
| | settlements | 212 (205) | 63k | 50 | 0.7M | 281 |
| | railways | 176 (145) | 24k | 36 | 0.3M | 136 |
| | ancient sites | 5 | 9k | 3 | 0.3M | 57 |
| | water | 8 | 2k | 0.2 | 0.2M | 46 |
| | space elevator | 45 | 2k | 1 | 0.1M | 39 |
| Ambersound | planet | 1 | 2.86M | 230 | 28.7M | 5 |
| | ground patches | 16 (16) | 2.71M | 254 | 26.2M | 100 |
| | countryside | 20,867 instances | 1.9M | | 4.6M | 340 |
| | settlements | 343 (328) | 78k | 85 | 0.5M | 270 |
| | railways | 102 (98) | 100k | 37 | 0.3M | 108 |
| Appleforth farmland | planet | 1 | 2.88M | 231 | 22.9M | |
| | countryside | 39,112 | 2.9M | | 6.3M | 620 |
| | ground patches | 11 (11) | 0.99M | 106 | 7.5M | |
| | settlements | 296 (281) | 43k | 70 | 0.3M | 235 |
| Dryfield farmland | countryside | 25,617 | 3.7M | | 10.3M | 612 |
| Sorrelcombe | countryside | 40,581 | 4.9M | | 10.5M | 421 |

Mesh memory in all (renderer meshes): about 385-610 MB, of which the planet's near mesh is 231 MB and ground patches 40-254 MB.
Countryside: 51-169 pieces (graphs done 39-93 of 169), 270-420 live cells, 20-46k instances, 56-190 instanced calls, 0.45M-4.9M main-camera triangles
(1.0M at Thwaite's terraces, 2.9M at eye level over farmland, the records are Sorrelcombe 4.9M and Teakside 4.0M). Wild scatter is negligible now (7 calls).

### Shadows (sun shadows and the one spot; shadows switched off with QualitySettings)

| View | Counted tris, shadows on | off | Draw calls on | off | Casters | Frame ms on / off |
|---|---|---|---|---|---|---|
| Teakside (night: only the one spot shadow) | 44.9M | 29.95M | 1,251 | 948 | 317 | 18.2 / 17.9 |
| Ambersound (day) | 49.7M | 37.0M | 915 | 780 | 234 | 15.4 / 16.1 |
| Appleforth farmland (day) | 48.2M | 33.1M | 1,030 | 859 | 252 | 17.8 / 17.7 |

So shadow casting is about **25-33% of the triangles and 15-25% of the draw calls**, and moves frame time very little here (the machine is CPU
bound by other things and the GPU has room); it will matter on weaker GPUs. Teakside's number is the night spot alone: expect the sun cascades to add
more by day. Who casts: the planet itself (the near mesh is drawn into every cascade: it is most of the shadow triangles), settlement buildings,
ancient sites and ground patches (default on); countryside only in its near band.

## Streaming (teleporting between neighbouring towns)

Ambersound to Gullness, all layers on (`s1`): over 60 s, 214 frames over 30 ms. A 2.2 s run of near-freezes at the arrival (frames of
478, 437, 366, 711, 160 ms; `Update.ScriptRunBehaviourUpdate` 315-690 ms in those frames), plus Gullness's own build: "built in 7.1 s, 324 ms on the main
thread, worst frame 120 ms (start a graph)". Repeat with the countryside off (`s2`): still bad, and later a 7.3 s freeze when the planet's collider
tiles were rebaked ("Source mesh has over 2,097,152 triangles" warning), then 800-900 ms frames for another 3 s.

Isolation (same teleport, 40 s each, worst frame / average):

| Streamers running | Worst frame | Average | Hitches over 90 ms |
|---|---|---|---|
| none (planet only) | 44 ms | 11.1 ms | 0 |
| settlements only (WorldStreamer) | 38 ms | 11.4 ms | 0 |
| countryside only | 67 ms | 19.3 ms | 0 |
| all but the countryside (settlements, rail, water, sites) | 7,345 ms | 16.4 ms | 13 (300-7,345 ms) |
| everything | 711 ms | 20.7 ms | 7 (100-711 ms) |

So the stalls come from **rail, water and ancient-site ground patches** (each cuts a hole in the planet's terrain and rebakes the collider tiles on
the main thread) arriving together at a teleport; the settlements' own build is spread well (worst 120 ms), and the countryside costs a steady
+8 ms per frame rather than hitches. The layers' own logs agree: ancient sites 2-9 ms on the main thread, settlement build 324 ms in total,
countryside worst fill step 79 ms and worst graph start 186 ms. The editor has no per-layer markers (`WorldStreamer.Update()` etc. did not show as
recorder names), so attributing within a frame needs the Unity profiler (Rider's profiler tools were not connected): the isolation runs above are the
evidence.

## Top 10 costs, ranked, with levers

1. **The planet's near mesh: 2.9M triangles, 231 MB, one renderer**, drawn in every pass (about 23-32M of the counted 30-60M triangles). Lever:
   cull and LOD it per tile (it is already cut into 24 colliders; give the render mesh the same tiles and a horizon/frustum cull), coarser tiles
   beyond the player, and do not draw it into the shadow cascades beyond the first (or draw a 5%-triangle copy).
2. **Rebaking the planet's collider tiles for holes (ground patches from water, sites, rails): up to 7.3 s and 300-900 ms frames.** Lever: bake meshes
   off the main thread (`Physics.BakeMesh` in a job, as the pilot-town fix did), re-bake one tile per frame at most, queue holes so a teleport does
   not start them all, and keep each hole's replacement collider small.
3. **Ground patches: 0.2M to 2.7M triangles in view, 40-254 MB, up to 16 unique meshes.** Ambersound's patches alone are about the planet's size
   again. Lever: build them lower resolution away from the camera, a distance LOD, and share the planet's tile for the far view.
4. **Countryside: 1-4.9M triangles, 120-190 instanced calls, +8 ms/frame average CPU** (it sorts and culls every cell each camera each frame, per
   camera including shadow and scene cameras). Lever: cull by tile (cache the per-tile visible lists between frames), cheaper far stand-ins
   (impostors; billboards for trees past a few hundred metres), fewer unique variants per piece, and drop the heaviest pieces' triangles (Tea Row
   455k, Tomato 161k each, Kale 160k, Fruit Tree 160k in a single cell).
5. **Shadow casting: 25-33% of triangles, 15-25% of draw calls.** Levers in order of payoff: (a) no casting for small props and for far stand-ins (a
   flag on the layers that default to cast); (b) a lower-triangle mesh for shadows (the planet; far countryside); (c) 2 cascades instead of 4 and a
   shorter shadow distance (150 m is a lot for a walking view). Settlement buildings, sites and ground patches should have casting chosen on purpose.
6. **Settlements: one unique mesh per building (205-409 for 212-447 renderers), 50-109 MB, 135-560 draw calls.** Lever: share building meshes
   (instance a pool of variants with a per-instance colour), or merge a settlement's static meshes into a few per-material tile meshes; far LOD stand-ins
   for the outskirts. Teakside also built 273k then 237k triangles on a build.
7. **Railways: 48-176 renderers (145 unique meshes), 36 MB, 100-275 draw calls, never fewer than 100 while a line is near.** Lever: merge per
   line segment, share the track and sleeper meshes by instancing, and cull lines beyond a distance (the far ribbon already exists).
8. **Draw-call count at spawn and from altitude: 1,000-2,350, setpass 440-1,840.** Mostly the sum of 6 and 7 plus lamps (17-30 unshadowed point lights
   as lamps). Lever: batching per above; combine lamp emitters into fewer lights or fade lights by distance (real lights stay, fewer of them near).
9. **View from altitude (42 ms avg):** everything remains alive and drawn at 2.5 km; the countryside, settlements and rail keep drawing and building
   while you are far above. Lever: a quality gate by altitude (stop countryside past 1 km, stop streaming builds, swap to the planet's far mesh).
10. **Mesh memory: 385-610 MB of renderer meshes** (231 MB planet, up to 254 MB patches), a 2.9 GB managed heap in the editor. Lever: share meshes,
    drop readable copies (`Mesh.UploadMeshData(markNoLongerReadable)`) after building, keep patches at the resolution they are seen at.

## Smaller finds

- `NetworkManager not found in any open scenes.` is logged on every frame (about 50 per second): log spam and per-frame cost; goes on the to-do list.
- Frame-time deltas per layer are within noise, so the ranking above leans on triangle and draw-call deltas; re-run once the cheap
  levers (1, 5, 8) are in, and use `Rider`'s or the Unity profiler's capture for per-streamer timings.

## After: the planet drawn in tiles (2026-10-24)

`Assets/Scripts/Celestial/PlanetRenderTiles.cs`: any body whose near mesh is over 300k triangles (every body in the scene) draws it as
216 tiles (6 x 6 per cube face, about 1.6 km on Humble Abode), each with its own bounds, so the frustum and each shadow cascade cull it piece
by piece. Per camera (`Camera.onPreCull`, so every camera and every client does its own), tiles past that camera's horizon (plus a 0.15 rad,
~900 m margin) are switched off, and tiles more than 8 km away draw the coarse mesh's (LOD1, 1/9 the triangles) triangles. Every tile hangs
a 40 m skirt under its edges so a fine tile beside a coarse one shows no crack. Holes are cut from the tiles they reach; the near mesh itself
is no longer drawn (it stays as the data the builders read) and no longer cut on the main thread. `PlanetRenderTiles.Enabled = false` brings
the old single mesh back for comparison. Renders of the same views (eye level by the elevator, 500 m and 2.5 km up, day) show no difference.

Same session, same sun, switched at runtime:

| View | Avg ms | p95 | Counted tris | Draw calls | SetPass | Casters |
|---|---|---|---|---|---|---|
| Elevator base, eye level (day), single mesh | 27.1 | 38.6 | 48.1M | 2,984 | 2,016 | 883 |
| tiles | 24.9 | 37.0 | **18.8M** | 3,146 | 2,102 | 910 |
| 2.5 km up over the elevator (falling), single mesh | 41.6 | 72.5 | 23.3M | 152 | 132 | 28 |
| tiles | 44.0 | 70.3 | **14.6M** | 575 | 361 | 116 |

- Triangles: down 61% at eye level, 37% from 2.5 km. The planet's tiles drawn for the camera at the elevator base: 1.27M triangles
  (was 2.9M, in every pass).
- Frame time did not measurably move (the differences are within this survey's +-5 ms noise): this machine is CPU bound by the streamers
  and draw calls, not by the planet's triangles. The gain is GPU and shadow-pass work, which matters on weaker GPUs.
- Draw calls went up (+5% at eye level, 152 to 575 from 2.5 km): each visible tile is drawn in depth, colour and its shadow cascades.
  Fewer, bigger tiles (Grid 4) would trade some of that back.
- Shadow cascades: an earlier (invalid) run suggested 2 instead of 4 saved little; not re-measured, left at 4.
- Memory (Unity's estimate): near mesh 231 MB (kept: every builder reads it) plus the tiles in use 204 MB, so planet mesh memory went up.
  The tiles are GPU-only (no CPU copy); the near mesh is no longer drawn, so its GPU copy may never be made, but the counter can't tell.

What went wrong on the way: the first tiles were built with `SetVertexBufferData` and their bounds came out empty, so every tile was culled as
a point at the planet's centre and only the tile under the camera drew (from height, the ocean showed over the land). Bounds are now set by
hand. Check a generated mesh's `bounds` when building it from raw vertex buffers.

**Not done: casting off for small props and ground.** A central helper was written and then withdrawn while chasing the bug above, on the
suspicion that a renderer that casts no shadow is also left out of the camera depth texture the ocean and atmosphere read (built-in pipeline).
That is unverified; test it with one prop before using casting-off as a lever.

## Re-running

```
python tools/unity.py play
python tools/perf-survey.py view NAME "<C# that stands the astronaut somewhere>" [--seconds 10] [--no-ablate]   # PERF_SHOTS=<folder> for a render
python tools/perf-survey.py watch NAME 40                                                                         # teleport right after, then read Temp/perf/NAME.json
```

## After the streaming pass (2026-10-24, later)

What moved off the main thread: ground patches (rail beds, river windows, lakes) build over several frames (`GroundPatch.Begin`/`Step`: the
height read-back in two short steps, coarse surfaces and both meshes' arrays on a worker, the collider baked on a job, one patch step a frame
between all patches; at most 90k grid nodes a patch, so a big lake is read coarser instead of a 2-million-triangle collider baked in place, the
cause of the 7.3 s freeze). The patch's collider goes in before its hole is cut, and stays after it is taken away until the planet's tiles are
back (`CelestialBodyGenerator.WhenHolesCut`). The planet's re-cut collider tiles are meshed and swapped in a 2 ms slice a frame. Settlements read
the generator's shared coarse arrays (copying them set off 300 ms garbage collections) and bake their ground collider on a job; railway chunks
are put in a 3 ms slice a frame. Switches if ground misbehaves: `World.GroundPatch.Gradual = false`, `CelestialBodyGenerator.SliceTileWork = false`.

| Ambersound to Gullness, teleport, 40 s | Worst frame | Frames over 33 ms | Time in them | Over 100 ms | Average |
|---|---|---|---|---|---|
| before (`b1-before`) | 543 ms | 213 | 11.8 s | 6 | 21.4 ms |
| patches gradual only (`a1-after`) | 427 ms | 266 | 12.5 s | 6 | 21.8 ms |
| all of the pass (`a2-after`) | 4,695 ms (one editor-wide stall, see below) | 335 | 20.8 s | 4 | 31.0 ms |

Read with care: the after runs were in an editor at 3.7 GB with another agent's planet changes in, and the frames over 33 ms are mostly the
countryside's steady cost, not streaming. The profiler (`World.ProfileHotspots`, below) is the better evidence: patch steps are now at most
2-7 ms of main thread, settlement builds' worst frames fell from 120 ms to 30-40 ms (Gullness 324 ms of main thread to 168 ms), and the 51-58 ms
railway frames are sliced. The 4.7 s stall in `a2` showed no script time in its frame (probably a full garbage collection of the editor's heap); not
reproduced. Flying the same route at 150 m/s, 60 m up (`f2-fly`, after only): average 48 ms, worst 250 ms, 10 frames over 100 ms; every frame, 9
rays round the astronaut found ground (no gaps).

Steady views after: Ambersound 18.4 ms average (p95 30 ms), Gullness 19.9 ms (p95 32 ms).

Left: the countryside's 15-30 ms a frame while moving (the biggest cost now), ancient sites and settlements loading assets synchronously
(`Loading.ReadObject` 20-40 ms frames), the near mesh's own cut (`SetTriangles` of 2.9M triangles, now the render tiles' business), and
`terrain-seam`'s site now lies under River 214's window (the seam test walks on the river's fine ground and proves nothing).

Attributing hitches: `World.ProfileHotspots.Start()` before, `Stop()` and `Report("NAME", 50f, 4f, 12)` after, from evals in play: the slow
frames' samples, nested, in `Temp/perf/NAME-hotspots.txt`.
