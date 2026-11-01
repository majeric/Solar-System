---
name: humble-abode-decoration
description: Work on decorating the planet Humble Abode - the setting (a looked-after world where nothing is completely wild, solarpunk buildings in a managed landscape), the Voronoi-regions plan, the pilot town, terrain holes, sites (flat terraces for big things like the elevator), patch frames, climate bands and the runtime wild scatter. Use for anything under Assets/Scripts/Game/HumbleAbode/, Celestial/TerrainHoles.cs, or the planet's surface detail.
---

# Decorating Humble Abode

Read `docs/humble-abode-decoration-plan.md` first: the setting, the approach, what's built, the order of work and
Majeric's open questions.

## The setting (Majeric)

**Superseded (Majeric, 2026-10-22):** the old premise, a rewilded world the civilisation had left, is dropped. Nothing is
completely wild: everything reads as looked after, forests included; the wild is one region among several. Fields,
hedges, walls and lanes make the country read as lived in, and the close-up is clean and empty (robots tidy away
clutter). Buildings are solarpunk. See the "Humble Abode's setting" rules in `CLAUDE.md` and `docs/world-plan.md`; the
plan document and some notes below were written to the old premise. Decorations reflect latitude.

## Placing anything: ask the claim rules first

Majeric (2026-10-29): "It's not first-come-first-served. The item placed should have a rule for excluding other
content. Like a paved road doesn't have plants on top of it." Every placer in the layout world asks the rule table
before it places a thing, whatever was planned first:

- **The table:** `Layout/ClaimRules.cs`. Each claim kind (lane, town path, crossing, river, railway, plot, hedge...)
  says which occupants it keeps off its core and its margin; occupants are `Occupant.Plant`, `BankPlant`, `Tree`,
  `Rock`, `Building`, `Prop`, `Border`. Defaults in code; Majeric edits them as a tick table in the World Layout
  window's claims panel (saved to `Assets/Generated/Layout/Humble Abode Claim Rules.json`, `ClaimRules.Load(body)`).
- **The query:** in the game, `rules.Allows(cellPlan, point, Occupant.X)` (a cell's lanes, crossings, junctions,
  town paths and plots); in the bakers, `WorldClaims.Allows(point, cell, who, rules, lineCandidates, spotCandidates)`.
  Both check every claim covering the point and allocate nothing. Near a cell's edge, ask the neighbouring cells'
  plans too (a lane on the shared edge or a junction the next cell owns: `LayoutRivers` does this).
- **A new kind of thing:** give it an `Occupant` (or reuse one) and a row where it should be kept off; a new kind of
  ground: a `ClaimKind` and its row. Add a layout test that no placed thing stands where the rules keep it off (see
  `NoRiverPlantStandsWhereTheRulesKeepItOff`).
- **Reserved ground:** `Layout/Editor/ReservedSpots.cs` lists what holds its own ground: each lake's real water as discs
  (`WorldLakes.WaterDiscs`, not the cells marked lake) and the elevator's site. Lanes refuse edges reaching them,
  streets are left out, and the spots go to the claims and cell plans. Ways are an occupant too (`Occupant.Way`).
- **Not yet covered:** `WildScatter` (off in the layout world), and the cell plan holds no hedge widths, so the in-game
  query can't see those (to-do `claim-rules-more-placers`).

**Crossings seam in the ground, not the meshes** (`Layout/WaySeats.cs`, baked after the cell plans, made last on the
height pass): a way's approach to a crossing is level across and comes up to the deck or panels, and a way by a river
stands on its own bank. Crossings are built to the way's width with its verges carried over. A crossing that won't fit
(over `LaneSettings.SquareWithin` degrees off square, reaching a junction or bend, a level crossing with the track over
3 m off the ground) is refused and the way stops short each side (`LaneCrossing.Refused`). `WayJoinsTests` asks what a
screenshot would.

Where ways meet, they join exactly: a way's end is worked out from the junction it leaves, as the junction's patch is,
so they share their corner points; crossings end flush with the path (`WaySeamsTests`). Junctions too close for their patches are merged into one when
the lanes are laid (`Junctions.Merge`, `WorldLanes.Merged`): a way's ends are its corners' **nodes**
(`lanes.NodeAt`, `plan.NodeAt(k)`), not the cell's corners, so anything following a lane or town way asks for the node.

## Woods (2026-10-31)

`Layout/LayoutWoods.cs` builds the layout world's woods at run time, no bake: a cell's lattice heights through `RequestPlannedHeights`, its stands on
a worker (`WoodStands`: Kerr, contour outline and ride, thinning, shrub edge, hero), one matrix list per model, drawn through FairWeather/Instanced in
the planet's frame (draws go by models in view; lists are remade only when the camera moves 15 m or turns 12 degrees). Tune a wood in `WoodRecipes.cs`,
one entry a kind; models are instance library names, plus the two code-built in `WoodKit`. Go and see: `wood-<kind>` sites, called twice. `LayoutWoods.Instance.Report`
gives cells, plants, draws and triangles. `WoodStandsTests` checks every plant against the claim rules.

## Tunnels

`Layout/WorldTunnels.cs` decides which stretches of a route are bores, and lanes, ground edits and tests all ask it: a stretch under 60 m stays a
cutting, a gap under 60 m is carried over, and a line that dead-ends in a bore opens 40 m short of its end. Portals (`Rail Hill Portal` graph, one
template) are claimed before lanes are laid (`RailPortal`). The hill steps up behind the wall and the fine ground leaves that step out, drawn and
collider, with a floor box in the same step, so a hole never exists without a floor. Bores (`Rail Bore`) are built with the fine cells through
`FrameBudget.Wait`; `BoreLamps` draws runs within 350 m and lights them with its own shader, since the sun has no shadows and would shine through
the hill. Go there with `TestSites.Place("tunnel-portal-N")`; `PortalViews.Shots(n, folder, label)` takes the standard views.

## The pieces

- **Planet facts:** radius 6,000 m, sea at exactly 6,000 m, ground 200-300 m above it near the elevator, gravity 12,
  600 s day, horizon 155 m standing. Heights for any directions: `shape.CalculateHeights` on a buffer, read back.
- **TerrainHoles** (`Celestial/TerrainHoles.cs`): register a rectangle on the sphere; `CelestialBodyGenerator`
  drops the near mesh's and collider's triangles inside it (the collider baked on a job). Opt-in: no hole, no change.
  A hole can be `CollidersOnly` (only the collider tiles are cut; `TerrainHoles.Replace` adds and removes in one
  change). The world layout's fine ground does this and hides the drawn triangles on the GPU instead: fine tile
  vertices carry their layout cell in TexCoord3 and the Earth shader collapses hidden cells from `_HiddenCells`
  (`LayoutCellGround.HideOnGpu`), so render tiles are never re-meshed. Check `Temp/refresh.log` (`RefreshLog`) for
  cells rebuilt more often than they need to be.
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
- **Going there:** `TestSites.Place("village-ploverley")`, `"city-ambersound"`, `"settlement-<Name>"`,
  `"pad-<name>"` (the ship on "<Name> Pad"), or `python tools/unity.py site ...`. Asked for, a place builds whatever
  the camera's distance: call again until true.

## Settlements: villages, towns and cities

- **Files:** `SettlementStreamer` (what's built, by camera distance; draws the plants), `Settlement` (one place, or
  one city patch: planning, height read-back, meshes, colliders, holes, the wild's exclusion), `SettlementLayout`
  (what goes where, per kind: pure C#), `SettlementBuild` (the worker thread: coarse surfaces, layout, grading, ground
  arrays, buildings from `TownGrammar` in the patch's frame, paving, plants).
- **Planned in the editor** (2026-10-08): Heliopause > Humble Abode > Plan settlements (`SettlementPlanBaker`,
  `SettlementPlans.Plan`) plans every place from the GPU heights into `Resources/HumbleAbode/Settlements.json`; the
  game builds only what's planned there (no planning in play; plans made on another land-use map are refused).
  **Bake order** (each reads the one before): sites, land use, settlements, landing pad, wild map. Heliopause >
  Humble Abode > Bake surface runs all five in that order; after changing any one, bake the ones after it.
- **A patch per built region** (`Settlement.PlanPatches`, over a height reader): turned to the contour
  (a city's patches all take the core's axes), centred on its gentle dry ground, as big as its kind wants but no
  more than half way to the next built region, cut back (one side at a time) where it would meet room already taken
  (the elevator's terrace and shoulder, the places planned before). Its seed comes from the place's name and its
  order, so it's the same every visit.
- **Pads built in** (`LandingPads.Plan`): one per place, "<Name> Pad", on gentle dry ground near the edge of the
  centre's (or core's) patch, at the end of the main way where it can, facing the middle; the layout keeps plots,
  ways and plants off it (`SettlementPatch.OnPad`) and joins it with a path (`SettlementLayout.PadPath`); graded flat
  last. Its deck is the Geometry Nodes Landing Pad graph baked into `LandingPadKit` (Bake landing pad). Every pad is
  a nav target from the start (`PadTarget`).
- **Heroes** (`SettlementLayout.HeroLot`, built on their own mesh under Hero): a village's Glasshouse Dome, a town's
  Spire (a 40-50 m needle over the square's uphill corner), a city's Needle Tower.
- **Kept, never overgrown** (Majeric, 2026-10-08, still true under the tended-landscape premise: the janitors and their drones look after every place): no wild
  inside a patch; the wild map keeps each footprint clear and a mown margin round it (`WildMapBaker.TidyMargin`,
  about 30 m, wobbling), the wild coming back over `WildEdge` (40 m) past that. Ruins get the same margin.
- **Kinds** (`SettlementKind`, from the region's label via `Settlement.KindOf`): Village, TownCentre, Suburb,
  CityCore, CityDistrict, CityPark. Meadow and Orchard regions are the wild's. Each kind's layout is one function in
  `SettlementLayout`; its building mix is a picker there (`VillageHouse`, `TownBuilding`, `CoreTower`,
  `DistrictBlock`...). Plots keep off ground rising over `MaxRise` and within `AboveSea` of the sea.
- **Streaming:** villages and towns whole within 3 km (dropped at 3.6 km). Cities patch by patch (the pad's patch
  first when asked for), the core built within 2.6 km (for the skyline), the rest within 1.8 km, each dropped
  600 m past its reach. One build at a time; every main-thread step stays under about 10 ms (height read-back split
  over three frames, meshes in pieces of `KitVertices`, colliders baked on jobs, the planet's hole cut on a worker).
  Each settlement's `Report` gives buildings, plants, triangles, worker ms and its worst step.
- **Abandoned but kept:** windows dark (uv.x set to 1), 0-2 lamps still running with real lights, clean whole paving
  in 2 m slabs, every grammar planting spot planted, kept gardens (a clipped row at the back, a fruit tree or two, a
  bed along the front), mown ground; parks get their trees.
- **Budgets:** a village ~0.1M triangles of meshes (mostly the 2 m ground), a town 0.2-0.3M, a city 0.6-1.3M in all
  (core ~0.2M); the plants on top (a village's 1,500 about 2.6M drawn with shadows, 2026-10-08: over budget, to-do).

### Adding or tuning a city

1. Land use: `LandUseSettings` cities section (`cities`, `citySeparation`, `cityGap`, `citySlope`, `cityHeight`,
   `cityWater`, ring sizes). The city pass runs last with its own random salts (20+), so the rest of the map doesn't
   change: rebake and diff the JSON (only the city regions' use/label/place may differ). Labels CityCore,
   CityDistrict, CityPark are appended at the end of `LandUse` (never insert: the JSON stores numbers). Add a colour
   to `LandUseBaker.Palette` for any new label, and a case in `WildScatter.Land` if the wild should treat it
   specially.
2. Look: `SettlementLayout.CityCore/CityDistrict/CityPark` (grid spacing, square size, building targets) and the
   pickers `CoreTower` / `DistrictBlock` (forms, floors). Patch sizes: `Settlement.Plan`'s `wanted`.
3. Streaming: `SettlementStreamer` constants (`CoreReach`, `PatchReach`, `PatchDrop`). Then Plan settlements and
   Bake wild map (or Bake surface).
4. Add a `city-<name>` site to `TestSites.Names` for tests and renders.

## Sites: flat terraces for big things (2026-10-08)

Big things (the space elevator; later spaceports, observatories) stand on **sites** built into the terrain itself, not
in holes or on separate ground patches. Terrain holes stay for ground finer than the planet mesh (a town's paths).

- **The asset:** `PlanetSites` (Create > Celestial Body > Planet Sites), on the shape's `sites` field
  (Humble Abode: `Assets/Celestial Body/Solar System/Humble Abode/Sites.asset`). Each entry has a name, its needs
  (`SiteNeeds`: latitude band, terrace radius, shoulder width, height above the sea, steepest raw lean over the
  footprint, steepest shoulder, relief scale, distance from the coast and from other sites, candidate spacing) and
  what the bake found (direction in the planet's frame, height as a multiple of the radius, and readable numbers).
- **The search:** Heliopause > Sites > Bake sites, or `SiteBaker.BakeAll()` / `SiteBaker.Bake(shape, shading,
  radius)` as an editor job (under a second). It scores candidates over the shape's **raw** heights
  (`shape.CalculateRawHeights`): footprint mean for the terrace, a fitted plane for the lean, highest less lowest for
  the relief, score = height above the sea / (1 + relief / relief scale); dry out to the coast distance; shoulder
  steepness from the land at its outer edge. Deterministic from the shape's seed. The log names the site, its
  numbers and how many candidates passed.
- **The pad pass:** `CelestialBodyShape.CalculateHeights` runs `SitePads.compute` after the shape's own compute: each
  site flat to its terrace, a smootherstep shoulder out to the land. So the mesh, the collider, the colouring and
  every bake (land use, wild map, settlements, patches) see the same ground, for any shape (Earth, Tectonic).
- **Reading a site:** `shape.sites.TryGet(name, out PlanetSite site)`: `site.direction` (planet frame),
  `site.height * generator.BodyScale` for the ground radius, `site.needs.radius` for the flat part.
- **Scene view:** each baked site draws its terrace (green; red when the shape's seed changed since the bake: bake
  again), its shoulder (yellow) and a named mast. `showGizmos` on the asset turns it off.

### Adding a site for a new big thing

1. Measure its footprint from its own geometry (the elevator: drum 90 m, ramp foot about 112 m, so a 125 m terrace).
2. Add an entry to the planet's Sites asset with those needs (or `CreateInstance` and `CreateAsset` for a new planet,
   and set `shape.sites`). Order matters: earlier sites are placed first, later ones keep `fromOthers` away.
3. Bake sites; read the log. Too few candidates passing: loosen the needs (a 15 degree shoulder found only far
   lower ground on Humble Abode; 20 kept the elevator near its old spot).
4. Read the site where the thing is built (`TryGet`), keep a fallback if there's none, and use the site's direction
   for its clearing and test site too.
5. Everything that read the old ground needs rebaking: the wild map (Bake wild map), and the land use if the site
   moved (its elevator region is placed by its own search, `PlanetLandUse.ElevatorSite`).
6. Check in play: raycasts against the terrain's collider across the terrace and the shoulder (flat to a few cm, the
   shoulder under 20 degrees, no steps).

## Ruins: the older age (2026-10-08)

- **Kinds:** Harrowmere Viaduct (a collapsed stone viaduct over a sea inlet), Cape Stillwater Light (a lighthouse on
  a sea cliff, broken open over its stair, the cottage roofless), Larkmoor Gantry (an 80 m rusted launch tower, pad,
  blast pit, crawlerway), Fernhallow Dome (an arcology's ribs over a mown floor). Each is one game node
  (`Game/GeometryNodes/Nodes/Ruins/`: ViaductNode, LighthouseNode, GantryNode, ArcologyNode, all writing through
  `RuinWriter`: faces with a material each, named boxes) wrapped in a graph with its fallen
  blocks (`LandmarkGraphs.Ruins.cs`, saved to `Assets/Resources/HumbleAbode/Ruins/<kind>.asset`; Tools > Geometry
  Nodes > Create Ruin Graphs). Every graph takes Ground (a mesh in its frame), Seed and Planet Radius.
- **Planned once:** Heliopause > Humble Abode > Plan ruins (`RuinPlanBaker`) searches the whole planet's heights for
  the best spot of each kind, clear of settlements, posts, the elevator and each other, reads the ground under it into
  the plan, and writes `Resources/HumbleAbode/RuinPlans.json`. Bake surface runs it after the pad, before the wild
  map. Draw ruins map writes `Temp/RuinsMap.png` and a .json of the marks. A new kind: a node, a graph, a `Plan<Kind>`
  search, names in `Names`, a test site in TestSites.Names.
- **Frame:** `PlannedRuin`: x = east, y = up, z = their cross; `ToPlanet`/`ToLocal`; the lighthouse's +z is the sea,
  the gantry's crawlerway runs along +x. No grading: the ruins stand on the planet's own ground (the gantry's pad is
  its own raised hardstand on the flattest plain found).
- **Kept like a heritage site** (Majeric, 2026-10-08): ruins stay broken, but nothing grows on or in them (no trees,
  bushes, ivy or vines; old stone weathers only to `RuinWriter.Weathering`, which the ruin tests' `Overgrown` count
  checks). The plan's `clear` rectangles (the dome's whole floor too) go into the wild map with its mown margin
  (`WildMapBaker`, rebake after planning) and `WildScatter.Exclusions` at run time.
- **Streaming:** `RuinStreamer` builds a ruin within 3 km (the gantry 4.5 km) from its graph on a worker
  (`GraphJob`), the mesh arrays on a worker too (`MeshArrays`), and makes meshes and colliders over a few frames
  (40 colliders a frame). Each is a nav target (`RuinTarget`). `RuinStreamer.Instance.Request("ruin-<name>")`,
  `TestSites.Place("ruin-<name>")`; the Ruin's `Report` gives triangles and timings.
- **The traditional three** (2026-10-08, Majeric: "a castle, a pyramid and a temple high up in the mountains"):
  Wrenscar Castle (Ruins/Hill Castle, CastleNode: curtain, round towers, gatehouse and ramp along +z, keep, wall
  stair), Greenmantle Pyramid (Ruins/Step Pyramid, PyramidNode: nine weathered tiers, the stair up +z, shrine and
  roof comb, in a clearing in the rainforest), Snowcairn Temple (Ruins/Mountain
  Temple, TempleNode: three halls up a slope falling to +z, stupas, a switchback stair, prayer flags; its Snow input
  from the climate's coldness). Shared pieces in `RuinParts` (Hexa from eight corners, battered wall Pieces, Slope
  colliders, Flight: even steps between two heights with one sloping collider through the nosings, Shell).
- **Choosing by climate:** the planners get `climate(direction, aboveSea)` (Climate.Sample with the planet's settings)
  and the land use's wood (`WildScatter.WoodOf`), so a kind can want a band (the pyramid tropical and wooded, the
  temple boreal or polar, the castle temperate).
- **Walkable checks in play:** a stair is one sloping box per flight through its nosings (keep it under 45 degrees;
  the astronaut's limit is 50). To walk one in play, start a coroutine from an eval that sets
  `PlayerController.scriptedWalk` towards each of the ruin's named colliders' tops in turn (as PhysicsTests' WalkTo
  does); no physics tests for ruins.

## Watch for

- The wild's distant trees look pale and the far levels of detail look bad from the air (to-do items).
- Renders: see `unity-editor-ops` for daylight and placing; SkyLight lights shadowed faces under the sky.
- Keep towns in Fair Weather's vernacular (white curved terraces, planting, blue glass) but abandoned; landmarks and
  ruins in code, in the same flat-shaded style.
