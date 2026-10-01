---
name: fair-weather-generator
description: Work on Fair Weather's procedural generator (land use, terrain, networks, parcels, buildings, ecology, props, validation) - its node graph and layers, regenerating from the CLI, and proving a refactor changes nothing (byte-identical output). Use when editing anything under Assets/Scripts/Game/FairWeather/ or its generated data in Assets/Generated/FairWeather/.
---

# Fair Weather's generator

Read `docs/fair-weather/generator-structure.md` first: the nodes (GenGraph, each declaring its inputs and going
stale per chunk), the layer tables inside the big nodes (each layer names the layers it needs), and the building
grammar split by family. `docs/fair-weather/procedural-plan.md` is the plan of record and the look.

## Coordinates

`RingSpace` (a facade over `StripSpace.Current`): s is arc length round the ring (wraps at the circumference), a is
across the floor (+-200 m, 0 at the canal's centre), h is up. 96 chunks of about 98 m. Grids are `RingGrid`s (2 m
cells). `TownGrammar` builds each building in its own frame and meets the ring only in `Build()`/`Build(prop)`.

## Regenerating

From the CLI (a long job: use the update-callback pattern from the `unity-editor-ops` skill):

```csharp
FairWeather.Generation.GenGraph.Run(
    FairWeather.Generation.GenGraph.Get("Networks.Routes"),   // or "Macro.LandUse" for everything
    FairWeather.Generation.GenScope.All, true,                // true: everything downstream too
    FairWeather.Generation.GenContext.Load());
```

A full run from land use takes about 80 s. Output: `Assets/Generated/FairWeather/*.json`, `*.bytes` grids,
`trees.bytes`/`undergrowth.bytes`, `validation.txt`, `state.json` (stamps), and the Fair Weather prefab.

## The layers' order is fixed

A node's layers share one random stream, so their order decides every number drawn. Never reorder layers (even ones
that don't depend on each other), never add a random draw in the middle of an existing layer, and never sort layers
from their needs: the needs are checked against the written order, not used to produce it. New work goes in a new
layer at the end, or draws from its own seeded stream (`GenContext.Seed(nodeId, item)`).

## Proving a refactor changes nothing

1. Start from committed, current output (`git status Assets/Generated` clean, and generated after the last change to
   the generator code, or make a fresh baseline with the old code).
2. Regenerate from the highest node the change could affect (usually `Macro.LandUse`).
3. `git status Assets/Generated Assets/Prefabs`: only `state.json` (stamps), `validation.txt` (its date) and at most
   prefab serialisation noise should change. Compare grids numerically if they differ (a float32 array after an
   8-byte header); last-digit rounding from constants moved from compile time to run time is the one accepted
   difference so far.

## Ecology and the plant library

Species are in the Generation Settings asset (`ecology.species`); `PrototypeBaker.Bake` appends new prototypes to
`Assets/Generated/FairWeather/Prototypes.asset` without reordering the old ones (trees.bytes store prototype indices,
so never reorder or remove). Species added for Humble Abode (palms, cacti) aren't used by Fair Weather's communities.
