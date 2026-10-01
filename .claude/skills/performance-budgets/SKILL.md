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
