---
name: performance-budgets
description: Keep Heliopause within its rendering budgets - draw calls and triangles in view, levels of detail, GPU instancing, the budget reports (FairWeatherBudget, WildScatter's counters, PerfProbe), and hitches from main-thread work. Use when adding many objects, scattering, building towns, or when something stutters.
---

# Budgets

**A repeatable fly-over:** `python tools/unity.py --who perf-flight locked "flight" -- python tools/perf-flight/flight.py <label> [seconds] [site]`
flies 60 m/s at 150 m with the Profiler on and records every frame; `tools/perf-flight/analyze.py before after` compares two runs, `compare.py old new`
compares what was built, mesh by mesh. Results are in Temp/perf-flight/. Count only PlayerLoop: its own commands add 10-20 ms of EditorLoop.

**Ultra quality** (`ProjectSettings/QualitySettings.asset`): 6 pixel lights, 2 shadow cascades to 90 m.

## Targets

**60 fps** (Majeric, 2026-10-26: "My target is 60fps"): a frame of **16.7 ms**, on the CPU's main thread as much as the
GPU. Judge it in a build, or in the editor with the editor's own share known: the Scene view, gizmos and the editor's
windows cost 8-10 ms of an editor frame (profile of 2026-10-26), so editor play at 45-50 fps is the game at about 90.

Under about **1,500 draw calls** and **3 million triangles in view**. The frame at Fair Weather's spawn measured 5.7M
triangles and about 1,760 draw calls before the far level of detail; the town alone is 689k triangles full and 182k
far. The wild on Humble Abode adds about 0.3M standing, 45 draw calls.

## Tools

- `FairWeatherBudget`: triangles per chunk, near and far, the busiest chunk, a table.
- `WildScatter.DrawnInstances / DrawCalls / DrawnTriangles`, and `settings.logBudget`.
- `PerfProbe`: frame times, hitches, GC per frame, origin shifts (in the editor log).
- `FrameProfile` (`Assets/Scripts/Game/Debug/FrameProfile.cs`, editor only): records a stretch of play and writes
  where the frame goes. In play: `FrameProfile.Begin("label", 200)`, then read `Temp/frameprofile-label.txt` (main,
  render and job threads by marker, self and inclusive ms a frame, main-thread call paths) and open
  `Temp/frameprofile-label.data` in the Profiler window. Set `FrameProfile.profile = false` first for clean fps,
  CPU and GPU times and counters without the profiler's own 4-5 ms. Measure at a standard site (`python
  tools/unity.py site ...`), standing still, and say which views were open.
- `Temp/refresh.log` (`RefreshLog`, reset each play): one line each for the fine ground, edges, rivers, generator and
  tiles (time, frame, metres moved, who, what). Fly the test camera over a stretch (`tools/unity.py --mine cam fly`)
  and look for the same cell built twice: it found the rebuilds that building each cell once (own fine ground only)
  removed, and the render-tile re-meshing that GPU cell hiding removed (350 to 0 on a 1.5 km fly-over; cut time
  548 to 67 ms).
- A streamer's own report: `Layout.LayoutEdges.Report` gives a cell's build cost over frames, its slowest single
  step and what it was.

## Techniques in use

- **GPU instancing** for anything repeated (`Graphics.RenderMeshInstanced`, batches of 1,023): trees, rocks, props.
- **Levels of detail:** `ChunkLod` swaps whole chunks past 1 km (with hysteresis); planets swap whole meshes by screen
  size; tree stand-ins past 220 m. The flyover look of stand-ins is poor (a to-do item: impostors, cross-fades, a
  canopy layer).
- **Cull by horizon:** on a small planet most things are below it.
- **Build lazily:** near the camera, a few cells per frame, not everything at load.
- **One frame budget for all the builders** (`Layout.FrameBudget`, 4 ms a frame together, settable in play): each builder
  asks `Has` before its next step and shares time fairly. A step waiting on a worker, a job or the GPU yields
  `FrameBudget.Wait`, which ends its turn: yielding null there spins and spends the whole budget on nothing (it did:
  about 2 ms a frame). Long loops inside a step ask `Has` and yield null. Don't add a builder with its own stopwatch.
- **Build in steps, the heavy parts off the main thread** (`LayoutEdges`, 2026-10-26: a cell from 57 ms in one frame
  to 4.6 ms over several): the build is an iterator of small steps run until the frame's budget is spent; plan
  reading on a worker; Geometry Nodes graphs evaluated on workers with `GraphJob.Start(..., realise: true)` and their
  meshes made after (`GeometryOutput.From`); repeated things built once as an inactive template and copied with
  `Instantiate`; long runs in short stretches; graph assets loaded and graphs warmed while the game loads (a big
  tree graph's first load is 120 ms). Report the slowest single step, not only the average: one-off warm-ups hide
  there.

## Hitches

Main-thread work over a few ms shows. Bake colliders on a job (`Physics.BakeMesh` off the main thread; the terrain
hole's collider went from 1.1 s to 134 ms), spread building over frames, avoid per-frame allocations (the GC log).
Measure before and after with the tools above and give Majeric the numbers.

## Memory

- **Big colliders go in tiles.** One MeshCollider of Humble Abode's whole near mesh (2.9M triangles) needed a 277 MB
  tree, and each hole re-baked a second whole copy: the editor died allocating it. `CelestialBodyGenerator` now
  splits any collider over 300k triangles into 24 tiles ("Terrain Colliders" > "Terrain Collider N", by cube face
  and a 2x2 grid) and a hole re-bakes only the tiles it reaches. Bake tiles one after another, not all at once on
  jobs (that kept about 300 MB more reserved). Find the planet's ground with `IsTerrain`/`IsTerrainTile`,
  `RaycastTerrain` or `TerrainColliderAt`, never by the name "Terrain Mesh" or "the largest MeshCollider".
- **Seams between colliders catch walkers:** separate meshes share no edges, so a contact or a sphere cast at the
  next tile's edge gets the edge's tilted normal (the astronaut lost 1 m/s and was thrown 3.5 m/s up). The fix: a
  `Physics.ContactModifyEvent` giving walkers' contacts on seam faces the face's normal (`GetFaceIndex` counts
  into the Mesh's own triangles), and the feet's ground normal from a ray. In the generator's unit-sphere space a
  triangle's cross product is about 1e-5 long, and `Vector3.normalized` returns zero below 1e-5: normalise by hand.
  Test: "Park across a seam..." at the `terrain-seam` site.
- **Large managed arrays never come back:** the Mono heap (Boehm) keeps every peak, so a session's big temporary
  arrays ratchet the editor up session after session. Read a mesh's arrays once and share them (the generator's
  `NearVertices`, `ColliderVertices`, `UncutNearTriangles`, `UncutColliderTriangles`: read only), reuse buffers
  for repeated work (`SetTriangles(buffer, 0, count, 0)`), and never call `mesh.vertices` or `.triangles` just for
  a length. Measure a session with `Profiler.GetMonoHeapSizeLong` (reserve), `GetTotalReservedMemoryLong` and the
  Unity process's commit, before play and after stop.
