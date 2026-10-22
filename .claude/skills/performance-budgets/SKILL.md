---
name: performance-budgets
description: Keep Heliopause within its rendering budgets - draw calls and triangles in view, levels of detail, GPU instancing, the budget reports (FairWeatherBudget, WildScatter's counters, PerfProbe), and hitches from main-thread work. Use when adding many objects, scattering, building towns, or when something stutters.
---

# Budgets

## Targets

Under about **1,500 draw calls** and **3 million triangles in view**. The frame at Fair Weather's spawn measured 5.7M
triangles and about 1,760 draw calls before the far level of detail; the town alone is 689k triangles full and 182k
far. The wild on Humble Abode adds about 0.3M standing, 45 draw calls.

## Tools

- `FairWeatherBudget`: triangles per chunk, near and far, the busiest chunk, a table.
- `WildScatter.DrawnInstances / DrawCalls / DrawnTriangles`, and `settings.logBudget`.
- `PerfProbe`: frame times, hitches, GC per frame, origin shifts (in the editor log).

## Techniques in use

- **GPU instancing** for anything repeated (`Graphics.RenderMeshInstanced`, batches of 1,023): trees, rocks, props.
- **Levels of detail:** `ChunkLod` swaps whole chunks past 1 km (with hysteresis); planets swap whole meshes by screen
  size; tree stand-ins past 220 m. The flyover look of stand-ins is poor (a to-do item: impostors, cross-fades, a
  canopy layer).
- **Cull by horizon:** on a small planet most things are below it.
- **Build lazily:** near the camera, a few cells per frame within a time budget (1.5 ms), not everything at load.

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
