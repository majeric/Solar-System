---
name: humble-abode-decoration
description: Work on decorating the planet Humble Abode - the setting (a rewilded world the solarpunk civilisation just left), the Voronoi-regions plan, the pilot town, terrain holes, patch frames, climate bands and the runtime wild scatter. Use for anything under Assets/Scripts/Game/HumbleAbode/, Celestial/TerrainHoles.cs, or the planet's surface detail.
---

# Decorating Humble Abode

Read `docs/humble-abode-decoration-plan.md` first: the setting, the approach, what's built, the order of work and
Majeric's open questions.

## The setting (Majeric)

An advanced solarpunk civilisation restored the wilderness and left recently (the players were asleep). So: mostly
wild by design; a few abandoned towns, intact and lightly overgrown; older ruins from what was taken down for the
rewilding; a few working stewardship posts; the space elevator still runs. Decorations reflect latitude.

## The pieces

- **Planet facts:** radius 6,000 m, sea at exactly 6,000 m, ground 200-300 m above it near the elevator, gravity 12,
  600 s day, horizon 155 m standing. Heights for any directions: `shape.CalculateHeights` on a buffer, read back.
- **TerrainHoles** (`Celestial/TerrainHoles.cs`): register a rectangle on the sphere; `CelestialBodyGenerator`
  drops the near mesh's and collider's triangles inside it (the collider baked on a job). Opt-in: no hole, no change.
- **PatchFrame / PatchGround** (`HumbleAbode/`): a flat local map round a centre direction; heights read, graded,
  meshed at 2 m with a blended edge onto the planet's own surface, using the planet's terrain material.
- **PilotTown:** the hand-made test town beside the elevator's base (6 buildings from Fair Weather's grammar, props,
  9 real lamps). It still re-transforms ring coordinates; new code uses `TownGrammar.Build(b, origin, x, y, z)`.
- **Climate** (`Climate.cs`): bands at 15/35/55/66 degrees from the spin axis, 6 degrees colder per 100 m, wetness
  from distance to the sea, blended edges with noise.
- **WildScatter:** trees, bushes, rocks and ground plants in ~100 m cube-sphere cells near the camera, the same every
  visit from a seed per cell; trees on a jittered grid a crown apart; raycast onto the planet's collider (so nothing
  grows in holes); `Exclusions` for clearings (the elevator's base measures its own reach plus 20 m). Budget about
  0.3M triangles standing. `InstallOnLoad` switches it on.

## Built on the land-use map (2026-09-30)

- **The map:** `LandUseMap.Load()` (Assets/Resources/HumbleAbode/LandUse.json, baked by Heliopause > Humble Abode >
  Bake land use): 2,000 regions labelled wild, worked, left behind or working, plus named places (4 towns, 3 villages,
  5 posts, the elevator, 3 cities). `map.At(dir)` gives a direction's region (dir in the planet body's local frame).
- **The wild follows it:** `WildScatter.Land(dir)` turns a region's label into cover (forest dense, grassland open,
  ice bare...). Tune the table there.
- **Posts and ruins:** `LandmarkBuilder` (+ LandmarkPosts, LandmarkRuins, LandmarkShapes, LandmarkGround): built within
  3 km, dropped past 3.6 km, budgeted per frame; `LandmarkBuilder.Instance.Report()`.
- **Villages and towns:** `SettlementStreamer` / `Settlement` / `SettlementLayout` / `SettlementBuild`: a patch per
  built region (heights read back, graded, holes cut, built on a worker thread), streamed by distance, excluded from
  the wild. `TownGrammar.Build(building, origin, x, y, z)` builds in any frame.
- **Going there:** `TestSites.Place("village-ploverley")`, `"city-ambersound"`, `"settlement-<Name>"`, or
  `python tools/unity.py site ...`. Asked for, a place builds whatever the camera's distance: call again until true.

## Settlements: villages, towns and cities

- **Files:** `SettlementStreamer` (what's built, by camera distance; draws the plants), `Settlement` (one place, or
  one city patch: planning, height read-back, meshes, colliders, holes, the wild's exclusion), `SettlementLayout`
  (what goes where, per kind: pure C#), `SettlementBuild` (the worker thread: coarse surfaces, layout, grading, ground
  arrays, buildings from `TownGrammar` in the patch's frame, paving, plants).
- **A patch per built region** (`Settlement.PlanPatches`, worker thread, coarse mesh only): turned to the contour
  (a city's patches all take the core's axes), centred on its gentle dry ground, as big as its kind wants but no
  more than half way to the next built region, cut back (one side at a time) where it would meet a hole already
  there. Its seed comes from the place's name and its order, so it's the same every visit.
- **Kinds** (`SettlementKind`, from the region's label via `Settlement.KindOf`): Village, TownCentre, Suburb,
  CityCore, CityDistrict, CityPark. Meadow and Orchard regions are the wild's. Each kind's layout is one function in
  `SettlementLayout`; its building mix is a picker there (`VillageHouse`, `TownBuilding`, `CoreTower`,
  `DistrictBlock`...). Plots keep off ground rising over `MaxRise` and within `AboveSea` of the sea.
- **Streaming:** villages and towns whole within 3 km (dropped at 3.6 km). Cities patch by patch: planned whole
  within 4.5 km (`CityPlans`), the core built within 2.6 km (for the skyline), the rest within 1.8 km, each dropped
  600 m past its reach. One build at a time; every main-thread step stays under about 10 ms (height read-back split
  over three frames, meshes in pieces of `KitVertices`, colliders baked on jobs, the planet's hole cut on a worker).
  Each settlement's `Report` gives buildings, plants, triangles, worker ms and its worst step.
- **Abandoned:** windows dark (uv.x set to 1), 0-2 lamps still running with real lights, paving in slabs some mossy
  or missing, every grammar planting spot planted, wild gardens, meadow grass; parks get a grove.
- **Budgets:** a village ~0.1M triangles (mostly the 2 m ground), a town 0.2-0.3M, a city 0.6-1.3M in all
  (core ~0.2M).

### Adding or tuning a city

1. Land use: `LandUseSettings` cities section (`cities`, `citySeparation`, `cityGap`, `citySlope`, `cityHeight`,
   `cityWater`, ring sizes). The city pass runs last with its own random salts (20+), so the rest of the map doesn't
   change: rebake and diff the JSON (only the city regions' use/label/place may differ). Labels CityCore,
   CityDistrict, CityPark are appended at the end of `LandUse` (never insert: the JSON stores numbers). Add a colour
   to `LandUseBaker.Palette` for any new label, and a case in `WildScatter.Land` if the wild should treat it
   specially.
2. Look: `SettlementLayout.CityCore/CityDistrict/CityPark` (grid spacing, square size, building targets) and the
   pickers `CoreTower` / `DistrictBlock` (forms, floors). Patch sizes: `Settlement.Plan`'s `wanted`.
3. Streaming: `SettlementStreamer` constants (`CityPlanReach`, `CoreReach`, `PatchReach`, `PatchDrop`).
4. Add a `city-<name>` site to `TestSites.Names` for tests and renders.

## Watch for

- The wild's distant trees look pale and the far levels of detail look bad from the air (to-do items).
- Renders: see `unity-editor-ops` for daylight and placing; SkyLight lights shadowed faces under the sky.
- Keep towns in Fair Weather's vernacular (white curved terraces, planting, blue glass) but abandoned; landmarks and
  ruins in code, in the same flat-shaded style.
