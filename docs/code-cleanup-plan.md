# Code cleanup plan

Written 2026-12-04 from a read-only survey (nothing run, nothing changed). Scope: `Assets/Scripts`, about 1,080 C#
files and 290,000 lines. Each stage is one commit, type-checked with `python tools/typecheck.py`. Stages 1 to 3 must
leave Humble Abode's baked files and checksums unchanged (`tools/layout-checksums.py`, `tools/plan-checksum.py`).
Nothing here is built until Majeric approves the stage.

## Where the code is

| Folder | Lines | Note |
|---|---|---|
| Game/Layout | 61,000 | the world builder; four files over 2,000 lines |
| Game/GeometryNodes | 49,000 | game graphs and kits |
| Game/Debug | 34,600 | 26,100 of it is the unused Debug Viewer (below) |
| GeometryNodes | 33,000 | the engine |
| Game/Editor | 17,200 | |
| Game/FairWeather | 14,200 | what remains of the old generator |

## Stage 1: delete dead code (no behaviour change)

**Built 2026-12-04** (Majeric: "Stage 1 only"): deleted `Game/Debug/Debug Viewer/` (26,100 lines, a copy of
Triangle.NET and Sebastian Lague's Visualizer, its shaders and material; nothing outside it used it, no scene or prefab
referenced it), `Celestial/Test/` (RayStepTest and its Phase shader and material), `Debug/RandomTest`, and `Game/Test/`
`CamTest`, `LODTest`, `NormalRotTest`, `RaySphereTest`, `SunTest` (no scene, prefab, code, tool or doc named them).
Type-checked and compiled clean.

Kept after a closer look: the Geometry Nodes debug views (found by their `[DebugView]` attribute), and the editor
picture makers agents call by eval (`IndustrySheet`, `TrainBench`; `SpikeUrpSetup` was changed today, so left alone).

Left for Majeric:
1. About 25 scripts no code references but a tool or doc still names (picture makers such as `ArkPictures`,
   `WaterShots`, `TileViews`; probes such as `FrameProfile`, `ContactProbe`, `NetworkBot`). `GroundEditDemo` is used
   only by `TestSites`.
2. `MeshAnalysis/Tests/TriangleOverlapAnalyzerTests.cs`, if the testing rule's deletion of tests covers it.

## Stage 2: one shared helper per job (no behaviour change)

Only where the copies give the same numbers; anything that would change output waits for stage 4.

1. **Point in polygon:** 7 private `Inside` copies (`WorldClaims`, `LayoutEdges.RiverCrossings`, `LayoutPictures`,
   `TownGrammar`, `ArcologyShape`, `PlotsAlongWayNode`) onto `WorldStreets.Inside`, moved to a shared `PolyMath`.
   Signed area: `RegionOps` and `BuildingOps` share one.
2. **Mesh builders:** `FairWeather/MeshKit`, `World/Build/MeshBuf`, the private `Kit`s in `SpaceElevator`,
   `LayoutTiles` and `CityComposer` onto one builder (MeshBuf plus MeshKit's `lit`). Check against the
   `code-built-geometry` skill, which names Kit and MeshKit.
3. **Sphere tangents:** `PlanetLandUse.Tangents` and `SphereVoronoi.Tangents` (different conventions; merge only if
   the axes agree).

## Stage 3: structure (no behaviour change)

1. Split files over about 1,500 lines (18 files) into partial classes by job, as `LayoutEdges.*.cs` already is:
   first `LayoutCellGround` (3,700), `LayoutEdges` (2,900), `LayoutRivers` (2,700), `DualContourWorld` (2,500),
   `Hud` (2,100), `PlayerController` (1,800).
2. Move the live rail code out of `Game/World/Build` (a folder the index says also holds old code) into
   `Game/Rail`, and `MeshBuf` and `WorldGraphs` to where their users are.
3. The 47 loose files in `Game/` root into folders by subsystem (rendering, frames, celestial glue), updating the index.

## Stage 4: changes that alter output or need Majeric's call

1. **Hashes:** 10 private integer hashes (`ArcologyShape`, `Climate`, `WorldPlan`, `FormKit`, `FormKitB`,
   `AsteroidMeshes`, `AncientSites`, `TownLights`, `RingGroundTints`, `PlanetLandUse`) onto `GeoRandom`. Their numbers
   differ, so this changes generated content and needs a rebake and new baselines in its own commit.
2. **Noise:** `AsteroidMeshes`' and `Climate`'s own noise onto `GeometryNodes/Noise`. Same cost as 1.
3. **`CityPlanner` and `RecipeCities`** repeat the planting noise blocks almost line for line. This is the parallel
   implementation Majeric asked for (index, "Recipe planners"); merge only when Majeric settles which planner stays.
4. **Old plan data** (`World/Plan`, `RailBeds`, `HumbleAbodePlan.json`): the index leaves these for Majeric.

## Ongoing, not a stage

- `var` (about 5,100 lines) and Rider warnings: fixed in files as they are edited, per CLAUDE.md, not in one sweep.
- `FindObjectOfType` and friends (225 calls): belongs to `docs/architecture/no-singletons.md`, which waits on this sweep.
- `Debug.Log` calls (153): review for log spam when a file is touched.
