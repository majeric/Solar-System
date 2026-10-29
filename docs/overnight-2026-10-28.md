# Overnight, 27-28 October 2026

Majeric went to bed with three things open: the regular bumps and divots in the fine ground, the noise layer to put
back, and "find every performance trick in the book" (knowledge, not building every trick). Nothing is committed.

## The bumps and divots: found and fixed

**Cause.** The planet's vertices were nudged sideways by Lague's perturb pass (up to about 6.5 m on Humble Abode)
*after* their heights were taken. On a slope each vertex kept the height of a spot metres away. The coarse 19 m
triangles hid it; the fine ground's own points, 2 m apart at their true heights, showed a bump or a dip at every
vertex, every 19 m: regular.

**Fix.** Nudge first, then take each height where the vertex ends up (`CelestialBodyGenerator.GenerateTerrainMesh`,
and the same order in `WorldHeightsBaker.Bake` so the layout plans on the same ground). The finest noise layer is back
(ridge noise 5 layers). The whole layout was baked again in 1.6 minutes with the new `WorldLayoutBakeAll.All` (every
World Layout step in order; it clears the last bake's lanes and edits first, which otherwise break the claims step).

**Checked** from above the elevator base: the ground is smooth between its points. Please look in a low sun.

## Performance: what we know

The research is in four documents:

| Document | What it covers |
|---|---|
| `docs/perf-findings-2026-10-28.md` | Your captures analysed: CPU-bound; at 2000 m, 8-9k draw calls and Camera.Render 26 ms |
| `docs/perf-tricks.md` | 17 techniques ranked for this code, with gains, effort and risks |
| `docs/perf-research/cell-objects.md` | What every cell creates (renderers, materials, colliders, shadows) |
| `docs/perf-research/allocations.md` | Where the builders allocate (GC hitches), ranked with fixes |
| `docs/perf-research/settings.md` | Quality, camera and project settings, and what stops a standalone build |

**The headline facts**

- Each renderer is drawn 4.5-6.5 times: the forward pass, up to 4 shadow cascades, a depth-texture pass on *both*
  cameras (`CameraSplit`), and the far camera. Cutting renderers or passes pays several times over.
- At 2000 m about 2,000 renderers are shown: ground tiles, path strips, every hedge/wall run's parts, and a full copy of
  every tree (with colliders).
- Incremental GC is off; the live heap grows with the cells kept (the fine ground's point dictionaries), so each
  collection pauses longer.
- A standalone build can't run the world yet (layout read from the gitignored `Assets/Generated`, graphs loaded through
  `AssetDatabase`), so we can't yet measure without the editor's share.

**Recommended order** (biggest gain for the effort, keeping your 2 km):

1. **Paint the layout into the ground far away** (your idea; to-do 77): lanes, hedge and wall lines and field tints in
   the Earth shader from a baked map. Almost free on the CPU; gives the patchwork to the horizon.
2. **Each layer its own reach:** ground to 2000 m; lanes, hedges and trees to about 800-1000 m; rivers' detail to 600 m;
   river grass and stones to 300 m; past that the paint carries it. Hide river and edge detail from high up.
3. **Cheaper passes:** depth texture only where an effect needs it, 2 shadow cascades over a shorter distance, colliders
   only near the player.
4. **Incremental GC on** (one setting), then the cheap allocation fixes (weld buckets, lattice lists, `GroundAt`).
5. **Merge far cells per area (HLOD)** and draw repeated trees and posts instanced, as `WildScatter` and
   `FairWeatherInstances` already do.
6. **A development build** to measure without the editor (needs the layout in StreamingAssets and a graph catalogue).

## Also changed tonight

- Option 2 (smoothing the fine ground) removed, as you asked.
- Built earlier, waiting for your look: the 2000 m reach with a 200 m margin, batches of 12 nearest first, cells kept
  rather than rebuilt when they leave, the morning start, the start in the shuttle.
