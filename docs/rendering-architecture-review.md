# Rendering architecture review (2026-11-03)

Majeric asked for a review of rendering, geometry generation, levels of detail (LOD) and world streaming, and a
generalised architecture that "handles diverse procedural geometry through a consistent optimization pipeline, without
requiring custom rendering logic for every building or region type". This is a review only: no code was changed, and no
profiling was run for it. Everything about cost below is either a measurement with its date or marked as inferred.

## Results

1. **The base is sound, and the direction it already takes is the right one.** Repeated parts are drawn as GPU-instanced
   batches (`LayoutTiles`, `LayoutWoods`). One-off geometry is merged per cell and material (`MergedMeshes`). Copies are
   pooled (`TemplatePool`). Builders share one 4 ms frame budget (`FrameBudget`). The planet's ground swaps to fine cells
   by folding coarse triangles away on the GPU, without re-meshing. That is close to what Horizon Zero Dawn, Unreal's
   World Partition and Unity's own guidance describe. Extend it rather than replace it.
2. **Four gaps stand out in the code.** None has been measured, so their size is unknown:
   - **No LOD on tiles.** Buildings, farm buildings, crops, lane trees and signposts draw their nearest level all the
     way to 600 m (`LayoutTiles.AddMeshes`, line 128 keeps Level 0 only). Farm forms have levels graphs, but nothing
     loads them (`FarmForm.LevelsPath` has no reader). Today's manifold rebuild raised building triangles, for example
     the Timber Yard from 1,600 to 5,500, so this gap is growing.
   - **No view culling for tiles or woods.** Each instanced call's bounds is one box centred on the camera
     (`LayoutTiles.Draw`; `LayoutWoods`), so Unity can't drop calls outside the view. Every call in range goes to the
     camera and to each shadow cascade it overlaps.
   - **A per-frame CPU walk.** `LayoutTiles.Draw` loops over every placed tile every frame (matrix multiply and distance
     test), with no profiler marker on any draw-submission path.
   - **No far level for a cell.** Past the fine ground and the 600 m reach, a cell's buildings and crops simply stop.
     There's no merged proxy or impostor, only the ground's colour.
3. **The generalisation Majeric wants is one unit: a cell's batches.** Everything a streamed cell contributes becomes a
   list of (mesh, material, level, matrices) entries with the cell's bounds. Instanced where a part repeats, merged where
   it doesn't, levels chosen per cell, and a far proxy for the whole cell. Every builder hands its output to that one
   path, and the special cases inside `LayoutTiles`, `LayoutWoods` and the merges become one shared system. Both worlds
   already run through the same builder (`LayoutHost` and `StripHost`), so they'd both get it.
4. **GPU-driven rendering is a later, conditional step.** Unity's GPU Resident Drawer was tried on this project and gained
   nothing, and it hid the ground until Earth was kept out of it (`docs/urp-spike.md`); it's off now. A custom
   `BatchRendererGroup` or `RenderMeshIndirect` with compute culling is worth building only if profiling shows draw
   submission dominating after phase 1.
5. **Nanite-style virtualised geometry doesn't fit.** Unity's Virtual Mesh is a reference project, "not production-ready",
   Vulkan-only, and bakes static meshes in the editor. Unity's Mesh LOD (6.2+) works at import time and is weak on
   low-poly and disconnected meshes. Our geometry is low-poly, built at runtime, and drawn instanced. Neither is a
   candidate now.

## 1. How it works today, from the code

### Build time and runtime

| Stage | When | What | Where |
|---|---|---|---|
| World layout | Editor bake (`WorldLayoutBakeAll`) | Heights, cells, shore, climate, rivers, lakes, regions, settlements, railways, land use, woods, special places, corridors, lanes, ground edits, streets, cell plans, way seats | `Game/Layout/Editor/`; out to `Assets/Generated/Layout` (git-ignored), copied to StreamingAssets on build (`GameAssetsBuildStep.cs:37`) |
| Cell plans | Editor bake | One record per cell, read by seeking (`CellPack.Reader.Read`); Humble Abode's pack is 11.2 MB for 20,106 cells | `CellPack.cs:741-805` |
| Planet meshes | At load | Three LOD meshes (300, 100, 50) and a collider, heights from a compute pass, on the main thread | `CelestialBodyGenerator.cs:~105-127` |
| Fine ground | Runtime, per cell | Lattice laid on a worker, heights read back from the GPU, ground edits applied on a worker, mesh made on the main thread, collider baked in a job | `LayoutCellGround.MakeFine:1736-1850` |
| Geometry Nodes graphs | Runtime, on first use | Each kit (a building form, crop, tree or signpost variant) is evaluated once on a worker (`GraphJob`) and cached. Walls, hedges, paths and track are evaluated per stretch | `LayoutEdges.cs:1545-1565, 2300-2345` |
| Woods | Runtime | Planned on workers, no bake | `LayoutWoods.cs:11-17` |
| `.Baked` graph output | Editor only | For prefabs and scenes; nothing at runtime reads it | `Editor/GeometryBaking.cs` |

### Streaming

| Streamer | Reach | Unit | Notes |
|---|---|---|---|
| `LayoutCellGround` (fine ground) | 1,000 m (`Reach`), drop 200 m past it, none above 1,500 m | Voronoi cell, nearest first, 12 a round | Everything built before it's shown, then swapped in at once |
| `LayoutEdges` (lanes, walls, hedges, kits) | 300 m (`EdgeReach`) | Cell | Steps inside `FrameBudget` |
| `LayoutRivers` | 300 m | Cell | Steps inside `FrameBudget` |
| `LayoutWoods` | 1,700 m on the planet, the whole ring on Fair Weather | Cell; plants joined into one list per model | Plans on workers |
| `LayoutTiles` | Draws to 600 m, shadows to 150 m | Per placed tile | Kits added by `LayoutEdges` |
| `WorldStreamer`, `SettlementStreamer`, `LayoutFineGround`, `WildScatter` | | | All off (`Enabled = false`, or not installed). Their tuning in older docs describes code that doesn't run |

The four builders share 4 ms of main-thread time a frame (`FrameBudget.Milliseconds`). A step is never cut short, so each
must stay small; waiting on a worker yields `FrameBudget.Wait`.

### How geometry is drawn

| System | What | Method | Batching unit | Culling | LOD | Shadows |
|---|---|---|---|---|---|---|
| `LayoutTiles` | Buildings (TownKit, VillageKit), farm buildings, crops, lane trees, signposts, solar arrays and flowers, benches, turbines | `RenderMeshInstanced`, 1,023 a call | One call per kit mesh per 1,023 tiles, split into casting and not | Own distance test to 600 m; bounds a box around the camera (380 m for casting, 1,280 m for the rest) | None: Level 0 only | Within 150 m |
| Tiles fading in | The same, for 1.5 s | One call per mesh per tile, with a property block | Per tile | As above | Dither in | As above |
| Lanes, ways, walls, hedges, fences, track, viaduct decks | Graph output, then merged | GameObjects, merged per (material, shadow) per cell after 2 s | Cell and material | Landscape layer culled past 600 m (`ReachLayers`) | None | Landscape layer to 70 m |
| Piers, towers, portals, turnouts | Templates | Pooled GameObjects (`TemplatePool`) | Per object | As above | None | As above |
| `LayoutWoods` | Trees and shrubs | `RenderMeshInstanced` per model part, three lists (near, far, far with shadow) | Per model part across cells | Cell cone test and distance; lists rebuilt after 15 m or 12° of camera movement | Full to 150 m (shrubs 85 m), stand-ins beyond, dither cross-fade | Near casts; stand-ins within 200 m |
| River detail | Grass, gravel, rocks | `MeshRenderer` per (material, shadow) per cell | Cell and material | Detail layer culled past 250 m | None | 40 m, rocks only |
| River ribbons, beds, lake beds | Meshes | One `MeshRenderer` each, not merged | Object | Unity's frustum only | None | Off |
| Planet ground | 216 tiles of the near mesh (2.9M triangles) | `MeshRenderer`s | Tile, about 1.6 km | Tiles past the horizon switched off; coarse mesh beyond 8 km | Near, coarse, whole-planet meshes | Yes |
| Fair Weather chunks | Structure and ways | Near and far `MeshRenderer` per chunk | Chunk | 1,000 m swap with hysteresis | Two levels | |

Shared facts: URP with the SRP Batcher on, dynamic batching off, GPU Resident Drawer off, MSAA 2x, sun shadows two
cascades to 90 m. Materials are created once and cached; nothing makes one per draw. No `BatchRendererGroup` anywhere;
`RenderMeshIndirect` only for the asteroid belt. No static batching in a player.

## 2. What's measured, and what isn't

| Date | Where | Pipeline | Result |
|---|---|---|---|
| 2026-11-02 | Humble Abode, 150 m up, 60 s at 60 m/s, editor (Release code), 1982x1239 | URP, split | Frame 10.3 ms mean, 16.7 ms 95th percentile; 251 draws, 1.6M triangles; main thread 9.2, GPU 8.8 ms |
| 2026-11-02 | Same, built-in pipeline, editor (Debug code) | Built-in | Frame 18.9 ms; 422 draws, 3.4M triangles |
| 2026-11-02 | Fair Weather's pad, held view | URP, split | 13.4 ms; 394 draws, 1.88M triangles; main thread 11.2, GPU 8.2 ms |
| 2026-11-03 | Farm cell yards, editor (coordinator's figure; not re-measured here) | URP | 17 to 22 ms |
| 2026-11-03 | Farm cell 3849, 20 m over the yard, editor, after phase 1 (E3 before) | URP | Frame 21.5 to 18.3 ms; main 18.6 to 15.6, GPU 13.5 to 15.4 ms; draws 483 to 259; 4.28M to 2.61M triangles. The sun differed (dusk before, deep night after), so GPU isn't comparable |
| 2026-11-03 | Same, 150 m up, editor, after phase 1 | URP | Frame 20.2 to 20.1 ms; main 17.5 to 17.5, GPU 10.5 to 14.1 ms; draws 394 to 1,635 (SetPass 72 to 314); 3.74M to 3.30M triangles. `LayoutTiles.Draw` 3.3 to 1.9 ms |
| 2026-11-03 | Player build, 20 m over the yard of cell 3849, by day (sun 0.55), after phase 1 | URP | Frame 8.9 ms (95th 9.0); main 6.1, GPU 8.6 ms; 265 draws, 75 SetPass, 2.71M triangles. Flying: 10.7 ms, 211 draws, 1.57M |
| 2026-11-03 | Player build, 150 m over cell 3849, by day (sun 0.58), after phase 1 (E4 rerun before, by night) | URP | Frame 11.2 to 10.9 ms (95th 11.6); main 6.7, GPU 10.3 ms; draws 287 to 252, SetPass 65 to 66; 3.42M to 2.10M triangles. Flying: 10.7 ms, 207 draws, 1.50M |
| 2026-11-11 | Player build, cell 6776 (given as city 8's centre; the pictures show open country, not checked), by day, after the distance rule (`fa6e9261`) and the tiles' new walk (`d3d19993`); performance session | URP | `LayoutTiles.WalkMs`, old walk to new in the same views: 2.59 to 1.26 ms with 11,606 tiles in 509 calls (frame 10.6 to 9.6 ms); 1.36 to 0.75 ms with 5,497 tiles in 178 calls (frame 8.6 to 8.2 ms). The low hold drew 4.43M triangles and 684 draws by day, against 3.31M and 433 at night. What's left of the walk looks like the calls themselves (inferred). Detail: `docs/performance-plan.md`, "Measured: the same run by day" |
| 2026-10-28 | Editor, dips only (`docs/perf-findings-2026-10-28.md`) | Built-in | Draws 950, 2,370 and 9,373 at 100, 250 and 450 fine cells; CPU main over GPU in 98% of dips; 19 of 38 worst frames had a 30 to 120 ms `GC.Collect` (incremental GC was off then, on now) |
| 2026-10-24 | `docs/world-performance.md` | Built-in | Shadows 25 to 33% of triangles; planet tiles cut triangles 61% at eye level with frame time unchanged |

Not measured: the cost of `LayoutTiles.Draw`'s loop and of tile and wood submission; the share of shadows on URP;
triangles at a farm yard after the manifold change (farm cell 3849 has about 6,000 crop plants and 57 fruit trees,
about 1.3M triangles if all are in view, an estimate); any frame in a player build of the current world; the editor's own
share on URP. The built-in-era docs (`perf-tricks.md`, `world-performance.md`) predate URP and the current builders, so
their numbers don't transfer.

**Phase 1 in a player (2026-11-03):** the built game meets the 16.7 ms target at both farm-cell views, by day with the sun's
shadows: 8.9 ms over the yard and 10.9 ms at 150 m. It is GPU-bound (GPU within 0.3 ms of the frame), with the main thread
at 6 to 7 ms. The editor's jump to 1,635 draws at 150 m doesn't happen in the player (252). It is probably the editor's
own views (the scene view's camera draws the tiles too), though that isn't checked. The shadow-caster counter reads zero on URP in both, so the shadows' share is still unmeasured.
Next: the middle range (to-do `ground-painting-lod`), then phase 2's far proxies. Pictures and logs are in the session
notes folder, `render-experiments/p1yard` and `p1high`.

**Inference from these numbers:** at the Humble Abode flight the frame was within budget, and the main thread and GPU
were close. So neither draw submission nor triangles is clearly the limit there. The farm yards at 17 to 22 ms are the
case to profile, because they combine the densest instancing (crops), new heavier buildings with no LOD, and shadows.

## 3. Potential bottlenecks, ranked by how directly the code shows them

| # | What the code shows | Likely cost | Evidence needed |
|---|---|---|---|
| 1 | Tiles draw Level 0 to 600 m, and farm forms' levels are never loaded | GPU vertices and shadow-pass triangles in farm and town views | Triangles in view and GPU time at a farm yard, with and without levels |
| 2 | Tile and wood calls use a camera-centred box, so no call is culled against the view; each goes to every cascade it touches | CPU submission and wasted shadow-pass draws | Draws per pass (Frame Debugger), with and without per-cell bounds |
| 3 | `LayoutTiles.Draw` walks every tile every frame, times each shared-part copy | Main-thread milliseconds that grow with placed tiles | A profiler marker on it |
| 4 | `Appear` and fading tiles draw one call per mesh per tile, with property blocks, for 1.5 s | Draw-call spikes while a cell fills | Draws over a cell's build |
| 5 | Border cells meshed and their colliders baked on the main thread; 12 cells swapped at once | Spikes during streaming | The existing `LayoutCellGround.Swap` marker's worst frame |
| 6 | River ribbons, beds and lakes are separate renderers, never merged, with no cull distance | Draw calls near water | Draws at a river site |
| 7 | Every kit variant is its own graph run on first use | One-off stalls when new forms appear | `LayoutEdges.Report`'s slowest step |

## 4. Answers to the five questions

### Mesh batching

- **Combining different meshes and topologies:** fine. `MergedMeshes` already merges any meshes per material; topology
  doesn't matter to a draw. Merging is the right tool for geometry unique to a cell (lanes, walls, hedges, ground), and the
  wrong one for parts repeated across cells, where instancing keeps one copy of the mesh.
- **Group by material:** yes, and already done. The number of distinct (mesh, material) pairs in view sets the draw count
  for instanced parts. That's why CLAUDE.md's "batched drawing costs by distinct parts in view" holds; keep materials few.
- **Vertex colours with textures:** one material can use both, since the house shaders read vertex colour and can sample
  a texture. No need to split batches over it; avoid per-object property blocks for colour instead.
- **Draw calls against culling:** the cell is the natural unit. A call bounded by its cell can be culled by Unity, which a
  camera-centred box can't. Unity culls a whole instanced call by its bounds (`RenderMeshInstanced` docs).
- **Dense cells:** split a cell's batches into sub-squares of about 50 to 100 m, as the retired `WildScatter` did with
  100 m cells, so a partly visible cell doesn't draw all of itself.

### Spatial culling

Today's culling is a set of separate rules: the planet's horizon tiles, layer distances (`ReachLayers`), the woods' cone
test, the tiles' 600 m test, and Unity's per-renderer frustum test. A hierarchy of cell, then sub-square, then call, with
real bounds at each level, would give one rule for everything: horizon and distance per cell on the CPU, Unity's frustum
test per call. Unity's baked occlusion culling isn't usable on runtime geometry (Unity docs say so), and URP's GPU
occlusion culling needs the Resident Drawer. On a small planet the horizon already hides most of the world, so occlusion
culling is low on the list.

### Levels of detail

| Option | CPU | GPU | Memory | Build | Complexity | Fit |
|---|---|---|---|---|---|---|
| Conventional levels per kit (graphs' near, simplified, massing; already built by `LodGraphs`) | Low: chosen per cell or per call | Large saving past 120 m | Two or three meshes per kit | One-off graph runs | Low: wire what exists | Best now |
| Cell far proxy (HLOD): merge a cell's far levels into one mesh per material | Lowest beyond the near rings | Large saving at range | One mesh per far cell | A worker job per cell | Medium | Phase 2 |
| Impostors (cards) for trees and crops | Low | Lowest | Atlases | Bake or render-to-texture at runtime | Medium to high | Woods' far ladder; crops use the ground tint instead |
| Unity Mesh LOD (6.2+) | Low | Good on dense meshes | In the index buffer | Import time only | Low | No: runtime meshes, low poly |
| Nanite-style (Unity Virtual Mesh) | GPU-driven | Good on very dense meshes | Large | Editor bake into bundles | Very high, experimental | No |

Cross-fade: the instanced shader's dither (`_FadeMode`) already works for woods, so the same fade can serve tiles'
levels.

### Streaming integration

- **Granularity:** keep the cell. Batches, levels and far proxies are built when a cell's content is built, inside the
  existing `FrameBudget`.
- **Asynchronous work:** merging and simplifying a cell's far proxy is arithmetic on arrays, so it can run on a worker
  like the fine ground's arrays, with only the mesh upload on the main thread.
- **Memory:** instanced kits keep one mesh per part, so memory grows with kinds, not cells. Far proxies add one mesh per
  far cell; drop them with the cell, as fine cells are now.
- **Spikes:** spread uploads over frames, and replace the per-tile fade-in calls with a per-instance fade in the instanced
  batch, so a filling cell doesn't add a call per tile.

### GPU instancing

Already used for kit parts, woods, lane trees and signposts. Other candidates:
- **Repeated pieces inside walls, fences and track** (posts, rails, sleepers), if the graphs place them as instances
  rather than realising them into one mesh.
- **River detail** (gravel and rocks) and pooled piers and towers, which are copies of a few meshes.
- **Crops:** already instanced. They are the biggest count in a farm cell, so give them a short draw reach. Beyond it,
  the crop rows already painted into the ground's colour (`CropRows`) can carry the field, a far level that costs nothing.

## 5. Alternatives compared

| Approach | CPU | GPU | Memory | Storage | Work to build | Maintainability |
|---|---|---|---|---|---|---|
| A. Today's paths, extended: per-cell bounds, levels, one draw path (recommended) | Lower | Lower | Same | None | Small to medium | Best: one path, existing code |
| B. A MeshRenderer per part under the GPU Resident Drawer | Low if it works | Similar | Many GameObjects | None | Medium | Tried: no gain, and a ground fault |
| C. Merge everything per cell | Lowest draws | Wasted on partly seen cells | A copy per cell | None | Small | Rebuild on every change |
| D. Custom `BatchRendererGroup` or `RenderMeshIndirect` with compute culling | Lowest | Similar, with per-instance culling | Buffers | None | High | Ours to maintain |
| E. Per-cell far proxies (HLOD) | Low at range | Low at range | A mesh per far cell | None, or baked | Medium | Good, if generic |
| F. Virtualised geometry (Virtual Mesh, Nanite-style) | GPU-driven | Good only on dense meshes | High | Large bake | Very high | Experimental, Vulkan-only |

## 6. Profiling experiments to approve

Each runs in the editor at a standard site, standing still, and is under 5 minutes. None has been run.

| # | Experiment | What it settles | Estimate |
|---|---|---|---|
| E1 | `FrameProfile` with markers at farm cell 3849's yard, then 150 m above it: main, render and GPU times, draws, SetPass, triangles, shadow casters | Where a farm yard's 17 to 22 ms goes | 4 min |
| E2 | The same view with the sun's shadows off, then back on, by eval | The shadow share on URP | 3 min |
| E3 | Profiler markers on `LayoutTiles.Draw`, `LayoutWoods` submission and `Appear` (a code change, no behaviour change), then E1 again | The CPU cost of submission and of the per-tile loop | 10 min code, 4 min run |
| E4 | A player build at the same site | The game's frame without the editor | 3 min build, 3 min run |
| E5 | Frame Debugger capture at the yard: calls per pass and which go to every cascade | Whether per-cell bounds would cut shadow-pass draws | 3 min |

E1, E2 and E5 need no code. E3 adds markers only.

## 6a. Results of the experiments (2026-11-03)

Majeric approved one run of each. All ran in the editor at 1982x1239 on Debug code, each under 5 minutes. Numbers are
means over 600 frames with the profiler off, unless marked. Notes and pictures are in the session notes folder,
`render-experiments`.

| Run | Where | Sun | Frame | Main | GPU | Draws | SetPass | Triangles |
|---|---|---|---|---|---|---|---|---|
| E1 | Space Elevator Pad (the site for cell 3849 refused: no flat ground) | Day | 18.6 ms | 15.9 | 11.3 | 402 | 98 | 2.0M |
| E2, shadows on | Same | Day | 27.7 ms | 24.0 | 12.8 | 392 | 93 | 1.94M |
| E2, shadows off | Same | Day | 29.4 ms | 25.3 | 11.35 | 333 | 88 | 1.58M |
| E3 (E1 again, with markers) | Farm cell 3849, camera 20 m up | Dusk (-0.26): no sun | 21.5 ms | 18.6 | 13.5 | 483 | 80 | 4.28M |
| E3 | Farm cell 3849, 150 m up | Dusk | 20.2 ms | 17.5 | 10.5 | 394 | 72 | 3.74M |

- **E2: shadows cost GPU, not CPU.** Turning the sun's shadows off cut triangles by 19%, draws by 15% and GPU time by
  1.5 ms, and left the main thread where it was. E2's main thread ran 8 ms higher than E1's at the same place, so
  compare only within a run.
- **E3: the per-frame tile walk is a measured 3.3 ms of main thread** (`LayoutTiles.Draw`, profiler on), the largest
  single game item after physics (3.2 ms). `LayoutWoods.Draw` and `Appear.Update` didn't reach the top list. URP's own
  submission (`RenderLoop.ScheduleDraw`) was about 1.8 ms, and the editor's repaint and GUI about 10 ms.
- **E3: a farm cell puts 4.3M triangles in view**, over the 3M budget, with GPU at 13.5 ms even with no sun shadows.
- **E5 (draws per pass) failed twice.** The Frame Debugger returned no events when driven by script, with or without
  its window open. Draws per pass are still unknown.
- **E4 (player build):** the first build couldn't load the world, because it left out the layout's heights files
  (to-do `bug-build-missing-heights`, fixed in 17d321d). The rerun's numbers are below.
- **Daylight at cell 3849 wasn't reached** in either run there. The sun read -0.26 and -0.13 after a simulated day. Either
  the cell is at a latitude where the sun is low at this season, or the step that runs the clock is wrong. Not settled.

**E4 rerun (player build, 2026-11-03, after the heights fix in 17d321d):** built in 1.2 minutes under the name
"Heliopause Probe", with the name put back afterwards. The run was ended at 290 s while the flight logger was settling,
after the held and flown stretches were written. The camera was held 150 m over cell 3849, looking 15 degrees down.
The sun stayed down (-0.38) through the logger's two-minute sun wait at 20 times speed. The HUD showed an aurora and
"sunset in 10 s", so the cell seems to be far enough north that the sun barely rises at this season. These are night
numbers.

| Run | Frame mean (95th) | Draws | SetPass | Triangles |
|---|---|---|---|---|
| Player, held 150 m over cell 3849 | 11.2 ms (11.3) | 287 | 65 | 3.42M |
| Player, flying 5 s | 11.4 ms (11.5) | 258 | 61 | 3.33M |
| Editor (E3), 150 m over cell 3849, 35 degrees down | 20.2 ms | 394 | 72 | 3.74M |

The player's main-thread and GPU times read zero, because Frame Timing Stats is off in the player settings, so the
split between CPU and GPU in a player is still unknown. The player frame is about 9 ms shorter than the editor's at a
similar view: the editor's own share, and Debug code, are a large part of an editor frame.

**What this does to the recommendations:**
- Recommendation 2 (one draw path per cell) now has a measured target: the 3.3 ms walk over every tile each frame.
  Building each cell's instance lists once, when the cell changes, should remove most of it.
- Recommendation 1 (levels on tiles) is supported: 4.3M triangles at a farm cell, with no levels in use.
- Shadows are a GPU cost of about 1.5 ms at the pad by day. Per-cell bounds would cut the casters sent to each
  cascade, but that saving is unmeasured, since E5 failed.

## 7. Phased plan

| Phase | Work | Success criteria |
|---|---|---|
| 0. Measure | E1, E2, E4 and E5; E3's markers | A table per standard site (farm yard, town, wood, Humble Abode flight, Fair Weather pad) of frame, main, GPU, draws, triangles and shadow share, and which of submission, vertices or shadows leads at each |
| 1. One draw path with levels and cell bounds | Tiles and woods submit per cell (or sub-square) with real bounds. Tiles load their levels graphs and pick a level per cell, with the dither fade. Farm and town graphs get their `LevelsPath` wired. The fade-in becomes per-instance. | At the farm yard, triangles in view and draws in the shadow passes fall measurably against phase 0; frame at most 16.7 ms in a player; no pop beyond the dither; Humble Abode's layout and planning checksums unchanged |
| 2. Far proxies per cell (only if section 8's cost needs it) | Past the near rings, a cell's far levels are merged on a worker into one mesh per material, replacing its tiles | Beyond 600 m, a handful of draws per cell; each cell's build fits the frame budget, worst step under 4 ms |
| 3. Only if phase 0 or 1 shows submission leading | A custom instanced path with GPU culling per cell (`RenderMeshIndirect` with compute, or `BatchRendererGroup`) | Main thread's submission time down against phase 1, at equal pictures |

Phase 1 keeps the builders as they are and changes only how their output is drawn, so no building or region gets
special rendering code.

## 8. The distance rule (Majeric, 2026-11-05; built 2026-11-06, `fa6e9261`)

The one level-of-detail rule for everything the cells build. Majeric: "3 m and up would extend out to 1km"; between 0.3 and
3 m "a measured range distance and then just fade in and out based on that distance"; 0.3 m and under near only, "like how
most video games do grass", beyond it "just paint on the floor" (`docs/visual-targets.md`, "Distance rules"). It replaces
the 120 m cut for small things and the 600 m cut for everything else. The size is a kind's height at its first tile's scale
(`LayoutTiles.Add`). The range for a smaller kind is where it stands two pixels tall on a 1,080-line screen at a 60 degree
view: 468 m for each metre (`LayoutTiles.RangeOf`). Unreal's cull distance volumes use the same size-to-distance pairing. Every
cut dissolves over 20 m in the levels' dither.

| Band | Kinds | Drawn | Past it |
|---|---|---|---|
| 3 m and up | Buildings and their kit parts, farm buildings, greenhouses (4.2 m), wind turbines (45 m), solar flower stems (9 m), lane and orchard trees (4 to 16 m), the join tiles | Near model to its far level's distance (buildings 300 m, trees 220 m), then its far level to 1,000 m (`FarReach`) | Nothing, apart from the stand-ins below |
| 3 m and up | Bridges | Their own levels (LODGroups) to the edge of the built cells, about 1 to 1.2 km | Nothing |
| 3 m and up | City towers | Tiles to 1,000 m; the stand-in (`CitySkyline`) from 990 m to the horizon | |
| 3 m and up | Woods | Full trees to 150 m, stand-ins to 1,650 m (`LayoutWoods`, unchanged) | |
| 0.3 to 3 m | Fingerpost (2.5 m) | 1,000 m (its 1,180 m capped) | |
| 0.3 to 3 m | Hedge (1.25 m), field wall (1.15 m), fence (1 m) | 585, 538 and 468 m, each pixel by its own distance (`LayoutTiles.NearOnly`) | The ground |
| 0.3 to 3 m | Bench (0.9 m), roof or ground solar array (0.6 m) | 430 and 290 m | |
| 0.3 to 3 m | Crops (0.65 to 2.2 m), wild plants | 120 m (`PaintedReach`): thousands a cell | The fields' rows painted in the ground (`CropRows`) |
| 0.3 to 3 m | River grass, reeds and stones (0.5 to 1.8 m) | 250 m (`ReachLayers.DetailReach`, unchanged): a few hundred a cell | The river's bed and banks |
| 0.3 m and under | Lanes' strips and the join tiles' plates and kerbs | With the lanes, to 1,000 m: they are laid flat on the ground already, and Majeric kept the strips at every distance (2026-11-03) | |

Where the bands cross other plans: lanes are both "0.3 m and under" and "Keep the strips" (2026-11-03). The strips stay, as
the paint the rule asks for. Small things merged into a cell's mesh (walls, hedges, fences) dissolve per pixel, since a
merged mesh has no instance to fade.

Not yet measured: the frame cost of drawing the 3 m class to 1 km (the walk over tiles each frame grows with the tiles in
reach, and the triangles with the far levels in view). Needs a play capture at 300 m, 800 m and 1 km, with Majeric's OK.

Gaps (to-do): the painted far ground to 3 km isn't built; orchard trees have no levels graph, so they draw at full detail to
1 km; wild plants past 120 m have no paint to carry them; nothing but towers and woods shows past 1 km.

## Sources

- Unity 6000.3: [GPU Resident Drawer](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu/gpu-resident-drawer),
  [making objects compatible](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu/make-object-compatible-gpu-rendering),
  [GPU occlusion culling](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/gpu-culling),
  [SRP Batcher](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/srpbatcher/srpbatcher),
  [draw-call batching](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/reduce-draw-calls/draw-call-batching/draw-call-batching),
  [RenderMeshInstanced](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/graphics/rendermeshinstanced),
  [RenderMeshIndirect](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/graphics/rendermeshindirect),
  [occlusion culling](https://docs.unity.com/en-us/engine/6000.3/manual/cameras/occlusion-culling/occlusion-culling),
  [LOD Group cross-fade](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/lod/lod-group/lod-transitions-lod-group).
- Unity Mesh LOD: [manual](https://docs.unity3d.com/6000.2/Documentation/Manual/lod/mesh-lod-introduction.html),
  [staff answers](https://discussions.unity.com/t/mesh-lod-2025/1620503).
- Unity Virtual Mesh: [com.unity.virtualmesh](https://github.com/Unity-Technologies/com.unity.virtualmesh); HLOD:
  [roadmap](https://activation.unity3d.com/roadmap/1879-hierarchical-level-of-details-generation),
  [HLOD sample](https://github.com/unity-technologies/hlodsystem).
- Unreal: [HLOD](https://dev.epicgames.com/documentation/en-us/unreal-engine/hierarchical-level-of-detail-in-unreal-engine),
  [World Partition HLOD](https://dev.epicgames.com/documentation/en-us/unreal-engine/world-partition---hierarchical-level-of-detail-in-unreal-engine),
  [Nanite](https://dev.epicgames.com/documentation/en-us/unreal-engine/nanite-virtualized-geometry-in-unreal-engine),
  [Nanite content guidance](https://dev.epicgames.com/documentation/en-us/unreal-engine/working-with-naniteenabled-content).
- Earlier research in this project: `docs/urp-spike.md`, `docs/perf-findings-2026-10-28.md`, `docs/world-performance.md`
  and the 60 fps research (Horizon Zero Dawn's chunked visibility, Assassin's Creed Unity's cluster culling).
