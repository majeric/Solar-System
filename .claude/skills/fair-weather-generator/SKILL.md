---
name: fair-weather-generator
description: Work on what's left of Fair Weather's procedural generator (terrain, the tram's networks, the plant library) - its node graph and layers, regenerating from the CLI, and proving a refactor changes nothing (byte-identical output). Use when editing anything under Assets/Scripts/Game/FairWeather/ or its generated data in Assets/Generated/FairWeather/.
---

# Fair Weather's generator

**Since 2026-11-01 the ring's surface isn't made here.** Its cells, regions, settlements, paths, woods and fine ground are the shared
builder's, the same one as Humble Abode's: the World Layout window bakes them, and `StripHost`, `StripSurface` and the `Layout*`
streamers run them (`docs/shared-builder-plan.md`). This generator keeps the land and lakes (`Terrain.*`), the tram (`networks.json`
holds only its routes), the far side's painted ways (`Terrain.Surface`, run by `StripWorldBaker.PaintWays`) and the plant library.
The Buildings, Props and Validation nodes, `SurfaceClear`, `FairWeatherTown` and `FairWeatherPaths` are gone. **Don't re-run
`Macro.LandUse`, `Networks.Routes`, `Parcels.Plots` or `Ecology.Plants`:** they'd write the old roads, plots and plants back over
the cleared ring. What's below about those nodes is history, for the terrain nodes that still use the same machinery.

**Re-planning the ring** (seconds, edit mode, from an update callback): `StripPlacesBaker.PlanAndSave("Fair Weather", settings)` then
`StripInputsBaker.CutPlans("Fair Weather", settings)` (settings: `LayoutSettingsAssets.For("Fair Weather")`), the World Layout window's
"ring places" and "ring cell plans". Not `WorldLayoutBakeAll`'s early steps, which are the planet's. Then count it:
`Layout.CellCensus.Start("Fair Weather", true)` writes `Temp/cell-census.txt` (every cell's use, role, plots and features, the empty
ones first) in under a second, 20 s for Humble Abode. The settlement planners cache per cell (`Heroes.Known`), so compile before a
census when roles or plans have changed. A ring region's building family is `Provinces.Ring`.

Read `docs/fair-weather/generator-structure.md` first: the nodes (GenGraph, each declaring its inputs and going
stale per chunk), the layer tables inside the big nodes (each layer names the layers it needs), and the building
grammar split by family. `docs/fair-weather/procedural-plan.md` is the plan of record and the look.

## Coordinates

`GroundSpace` (Assets/Scripts/Game/FairWeather/GroundSpace.cs) is the chart every layer works in: s along the
spine, a across it (0 on the spine), h up. Two grounds implement it and the difference between them is the
difference between the two places:

- `GroundSpace.Ring` (a `RingStrip`): Fair Weather's ring, closed in s, 1500 m radius, a 400 m floor in 96 facets
  of about 98 m, the canal 44 m wide down a = 0, water 1 m below the floor.
- `HumbleAbode.PlanetPatch`: a patch of a planet's surface through a `PatchFrame`, open at both ends, up leaning
  about a degree every hundred metres. `PlanetPatch.Over(frame, mapRect, datum, sea, chunkLength, origin, rotation)`
  gives out positions in the patch's own local space.

**There is no current space.** Every class that works in a chart is handed the one it works in: a `GenNode` gets
`Space` from the run (`GenContext.Space`, set by `GenGraph.Run` on a fresh node instance), a builder holds the
chart its context gave it, a `MeshKit` is constructed with one, `TownGrammar` takes its kit's, and `RingGrid`,
`CellLookup` and `InstanceData` take one too. `LandUse.At`, `Parcels.Parcel.Contains` and `Instance.Matrix` ask for
a chart as an argument. Two places can be built or streamed at once without fighting over a global (the old
`RingSpace`/`StripSpace.Current` pair is gone).

Grids are `RingGrid`s (2 m cells), now per chart: `grid.S(chunk, i)`, `grid.A(j)`, `grid.CellAlong` are instance
members. `TownGrammar` builds each building from the chart in `Build()`/`Build(prop)`, using `Along`, `Across` and
`Up` at the building's own (s, a), so the same grammar stands a building correctly on either ground; the
`Build(b, o, x, y, z)` overload with a hand-made frame remains for callers that have one.

## Regenerating

From the CLI (a long job: use the update-callback pattern from the `unity-editor-ops` skill):

```csharp
FairWeather.Generation.GenGraph.Run(
    FairWeather.Generation.GenGraph.Get("Terrain.Surface"),
    FairWeather.Generation.GenScope.All(FairWeather.GroundSpace.Ring), false,   // false: this node alone
    FairWeather.Generation.GenContext.Load());
```

A full run from land use takes about 80 s. Output: `Assets/Generated/FairWeather/*.json`, `*.bytes` grids,
`trees.bytes`/`undergrowth.bytes`, `validation.txt`, `state.json` (stamps), and the Fair Weather prefab.

## The layers' order is fixed

A node's layers share one random stream, so their order decides every number drawn. Never reorder layers (even ones
that don't depend on each other), never add a random draw in the middle of an existing layer, and never sort layers
from their needs: the needs are checked against the written order, not used to produce it. New work goes in a new
layer at the end, or draws from its own seeded stream (`GenContext.Seed(nodeId, item)`).

## What a refactor has to keep

Majeric, 2026-10-22: "The only thing I care about preserving on fair weather is the river down the middle with the
train. Anything else can change." So **byte-identical regeneration is no longer the rule** (it was, and the whole
section that explained how to prove it is gone). What stands in its place:

1. (Tests deleted 2026-10-31, so none to run without Majeric's permission: testing rule, `CLAUDE.md`.) The old
   `GroundSpaceTests.cs` (`461d43a`) pinned the canal cut down the middle and full of
   water, one monorail looping the whole ring over the canal, both charts round-tripping, a planet patch's frame
   matching the one settlements used to build by hand, and no overlapping plots.
2. Regenerate from the highest node the change could affect (usually `Macro.LandUse`) and look at it: Fair Weather
   has to read as itself against the brief (white curved terraced buildings, planting everywhere, blue glass, cyan
   only for transit, paths not roads). `FairWeather.FairWeatherReview.Capture(degrees, axial, eye, yaw, pitch,
   path)` renders from any spot on the ring in play mode.
3. Where output really must not move (a change meant to be structural only), `git status Assets/Generated
   Assets/Prefabs` still tells you: only `state.json` (stamps) and `validation.txt` (its date) should change.

The layers' order still matters for repeatability within a seed (see above).

## Ecology and the plant library

Species are in the Generation Settings asset (`ecology.species`); `PrototypeBaker.Bake` appends new prototypes to
`Assets/Generated/FairWeather/Prototypes.asset` without reordering the old ones (trees.bytes store prototype indices,
so never reorder or remove). Species added for Humble Abode (palms, cacti) aren't used by Fair Weather's communities.
