# Fair Weather: procedural generation plan

How the ring habitat's landscape, water, communities, buildings, forests and life are generated, from the
macroscopic to the detail, and how it is all drawn fast. This is the plan of record and the handoff document: a new
session should be able to continue from here alone. The last section, *Handoff*, lists what is built, what changes
next, and the traps already found.

**Target:** a lived-in garden world after the user's concept art (white terraced towers, glass domes, a needle tower,
bridges and a monorail over the canal, dense forests, lakes, mountains, warm lights), but at true scale and with varied
land use. Every region exists for a reason in the lives of the people who live there.

## Ground rules

1. **Macro to micro.** Generation is a hierarchy. Each level reads only the levels above it and writes plain data
   (cells, points, splines, polygons, grids), never GameObjects. Only the runtime (level 8) turns data into things on
   screen.
2. **Every region has a reason.** Land use is not noise. A city is where people work; its suburb is where they live;
   its farmland feeds them; its forests, lakes and mountains are where they play. The generator assigns land by
   meeting each community's needs, and records the story.
3. **Order is priority.** What a higher level places clears space for the levels below: terrain features, then
   networks, then buildings, then trees, then shrubs, then props. (Far Cry 5's roads clear the forest the same way.)
4. **Deterministic and non-destructive.** Every level has its own seed, and every item a stable id with a seed derived
   from it. Change a mountain and everything below regenerates around it. Hand edits are *pins* (force this here) and
   *exclusions* (nothing here), never moved objects.
5. **Any branch, any scope.** Any node, or a node and everything downstream of it, can be run over any part of the
   ring (see *Partial regeneration*). Tuning a building must not rebuild the ring.
6. **Baked in the editor, drawn at runtime.** The station never changes; generation runs in the editor and saves
   compact data; the game loads and draws it.
7. **Art from code or CC0 only** (a firm project rule): procedural geometry from C# or the Blender scripts, models
   from the CC0 packs in `Assets/CC0Assets` (Quaternius nature and crops, KayKit Space Base Bits, Molten Maps
   interiors). No AI model generators.

## Coordinates: ring space

Everything is generated in *ring space* and converted to Fair Weather's local 3D space only when drawn
(`FairWeather.RingSpace`):

| Axis | Range | Meaning |
|---|---|---|
| `s` | 0 to 9425 m, wraps | Arc length round the ring (1 degree = 26.2 m); the ship's landing pad is at 180 degrees |
| `a` | -200 to +200 m | Axial offset across the floor: 0 is the canal's centre line, + north bank, - south bank |
| `h` | metres | Height above the flat floor, towards the spin axis (negative is below it) |

Local position = `radial(s / R) * (facet radius - h) + Y * a`, R = 1500 m, spin axis along local +Y. The floor is
96 flat facets (the walls and hull are faceted to match), so the floor radius at an angle is the facet's, not R.
Unity's angle round the ring is Blender's `th` + 180 degrees (the FBX export turns Blender x, y, z into Unity -x, z, -y).

## Level 0: the fixed frame

| Feature | Size |
|---|---|
| Floor radius | 1500 m (spin gravity 1.0 g) |
| Floor width | 400 m between the walls; walls 160 m high (about 45-50 storeys), 20 m thick |
| Canal | 44 m wide (about a six-lane road), bed 6 m deep |
| Canal paths | 18 m each side (a = 22 to 40); street lamps at a = +/-46 every 1.875 degrees |
| Each bank | 160 m from path to wall: about two city blocks |
| Circumference | 9425 m; 96 ring chunks of 98 m |
| Water level | 1 m below the floor everywhere |

Width is the scarce dimension. Cities are strips at most two blocks deep either side of the canal; mountains lean on
the walls; lakes are 60-150 m. The concept art's buildings are toy-scale by comparison: real towers here are 10-25
storeys (35-90 m) and will loom over the canal like buildings over a wide avenue.

## Level 1: macro layout, Voronoi land use

The macro layout *is* a Voronoi partition of the floor, each cell labelled with a use.

### Cells

- About 60-90 sites over the ring (average cell about 250 x 250 m), jittered then relaxed (two or three Lloyd
  iterations) so the cells are even. Distances wrap round the ring. Cells may cross the canal.
- Rasterised into a cell-id grid in ring space for fast lookup, with the cell adjacency graph.

### Uses

| Use | What it is | Placed where |
|---|---|---|
| **City** | Where people work: towers, domes, the station, the spaceport | On the canal, round its monorail station |
| **Suburb** | Where they live: villas, terraces, crescents, gardens | The ring of cells round a city, sized to its population |
| **Farmland** | Where their food comes from: fields, orchards, farmyards | Within reach of the suburbs, on flat ground, sized to the population |
| **Rural** | Homesteads of the people who work the land | Between farmland and forest |
| **Forest** | Where people walk and explore; the buffers between towns | Unclaimed cells, and each city's nearby "weekend woods" |
| **Lake** | Where they swim and sail | At least one within reach of each city; hollows in the terrain |
| **Mountain** | Where they climb | One or two massifs, against the walls, away from cities |
| **Parkland** | Greens and meadows on a town's edge | Between suburbs and the wild |
| **Spaceport** (overlay) | A landing pad and its depot | At regular intervals round the ring (for example every 45 degrees): inside a city it is the city's spaceport; in the country a depot with a lane to the nearest town |

### Communities (the narrative)

The assignment works by communities, not noise:

1. **Cities**: a few city centres (3-4), spaced round the ring with jitter, each with a population. The ship's pad
   at 180 degrees is inside the first city (its spaceport). The city claims its centre cell and, if large, a
   neighbour or two.
2. **Suburbs**: each city grows suburb cells outwards through the adjacency graph, as many as its population needs.
3. **Farmland**: each city claims flat cells within a few steps of its suburbs, as many as its population needs to
   eat. Farm cells get rural homesteads at their edges.
4. **Recreation**: each city needs a lake and a forest within reach (shared where two cities are close), and the
   mountain massifs are placed where they serve one or two cities but separate them.
5. **The wild**: every cell nobody claimed becomes forest (deep woodland), with parkland between suburbs and the wild.
6. **Spaceports**: landing pads at regular intervals, avoiding lakes and mountains.
7. **Names and stories**: every cell gets a name from its use and its community ("Ashgrove", "Ashgrove Heights",
   "Millbrook Farms", "Keld Fell", "Lake Serin") and a one-line narrative from its relationships:
   - *Ashgrove Heights: where Ashgrove's workers live, a ten-minute walk from the monorail.*
   - *Millbrook Farms grow the grain and apples that feed Ashgrove.*
   - *Fernwood: Ashgrove's weekend woods, laced with trails.*
   - *Keld Fell: the mountain Ashgrove and Port Serin climb on long weekends.*

   These drive signs, the HUD line shown when you enter a region, and a debug overlay map.

**Authored inputs** (all a user sets): the seed, the number of cells and cities, city sizes, the pad spacing, the
balance of forest, farm and lake, and optional pins ("a city here", "a lake here", "a mountain here").

**Output** (`LandUse` data): cells (site, use, name, community, relationships, narrative), the cell-id grid, city
centres, station positions (one per city, plus halts at country spaceports), spaceports, mountain peaks, lake centres.

## Level 2: terrain and water, shaped by use

Height is a sum of fields, each owned by a cell's use, blended softly across cell borders (soft Voronoi weights):

| Use | Ground |
|---|---|
| City | Levelled terraces, gentle ramps between |
| Suburb | Gentle undulation |
| Farmland | Nearly flat |
| Rural, Parkland | Low rolling hills |
| Forest | Rolling hills |
| Lake | A basin dug below the water level, shallow margins, maybe an island |
| Mountain | A peak leaning on the wall: ridged, rocky upper faces, walkable lower flanks; a waterfall where a mountain meets a lake |
| Spaceport | A level clearing |

Always: the canal bed (6 m channel, quay edges), the paths flat along the canal and the lamps, never below the floor at
the walls.

**Water** is one level everywhere, a cylinder just below the floor; wherever the ground dips below it there is water,
so the canal and every lake fill themselves. Drawn with the planets' ocean shading on a ray-cylinder test
(`HabitatWater.shader`), before the station's air so the air hazes it. Swimming: `LiquidBody` to get the same shape.

**Derived fields** (grids, about 2 m cells): slope, water depth, cell id and use. **Surface** colours per vertex:
grass, dark grass by the walls, rock on steep slopes, shore sand, paths, canal bed.

## Level 3: networks

| Network | Rule |
|---|---|
| **Monorail** | Above the canal centre (a = 0) at about 14 m for the whole loop, on arches spanning the canal every 40-60 m (keeping the water clear for boats) |
| **Stations** | One per city (at its centre), halts at country spaceports: a platform deck over the canal |
| **Station bridges** | Rising from both banks to each station deck at about 1 in 12: every stop is also a crossing, so you either board or walk across. About 150-180 m each |
| **Footbridges** | Low arched crossings, frequent in cities (every 200-400 m), rare in the country |
| **City streets** | A main street parallel to the canal on each bank, cross streets every block (60-90 m) |
| **Suburban streets** | Curving streets and closes off the main street |
| **Country lanes and farm tracks** | Between farms, homesteads and towns; straight between fields |
| **Paths** | Through forests and parks and up mountains, routed over the slope field (A* with a slope cost) |
| **Spaceport roads** | From every pad to the nearest street or lane |

Output: splines with a width and a type, plus a clearance mask for the levels below.

## Level 4: parcels

Blocks are the areas the networks enclose within each cell; parcels divide them by use (after Vanegas et al.):

| Use | Parcels |
|---|---|
| City | Small, dense plots on the street frontage; plazas; the station square; the needle tower's plot |
| Suburb | Street-fronted lots with gardens; greens |
| Rural | Large homestead plots |
| Farmland | Field strips, orchard blocks, farmyards |
| Parkland | Greens, meadows, playgrounds |
| Spaceport | Pad, apron, depot yard |

## Level 5: buildings, by use

A shape grammar per use and style (after CGA shape, Müller et al. 2006): footprint (rounded, chamfered, crescent)
> mass (extrude, set back every few floors) > floors (3.5 m) > bays (slab edge, glass band, balcony) > roof (garden,
dome, mast).

| Use | Buildings |
|---|---|
| **City** | Terraced towers (10-25 storeys) with setback gardens, slender glass towers, the needle tower, geodesic glass domes, curved mid-rise blocks, the station |
| **Suburb** | Villas, terraced rows, low crescents (2-4 storeys) with gardens |
| **Rural** | Farmhouses, barns, sheds: the KayKit Space Base Bits fit here |
| **Farmland** | Silos, greenhouses, stores |
| **Spaceport** | Pad, hangar, depot (KayKit landing pads, cargo, trucks) |

Built from a **kit of parts** (slab rings, glass bands, balcony rings, dome segments, roof-garden trays, bridge spans,
monorail track and arches) generated by a Blender script and exported once: every building is unique, but only a few
dozen meshes exist, so everything is instanced. Each building also outputs collision boxes, window slots for night
lighting and roof-garden areas.

## Level 6: vegetation, by use

Plants from **recipes** (after Far Cry 5): each use has a community (a density and a species mix) and the fields push
the choice at each spot (willows by water, pines on high ground and under the walls).

| Use | Plants |
|---|---|
| Forest | Dense mixed woodland (200-400 trees per hectare), undergrowth of bushes, rocks, stumps, logs |
| Mountain | Pines to the treeline, then rock |
| Lake | Willows and shore plants |
| City | Street trees, roof and terrace gardens, blossom trees in the squares |
| Suburb | Garden trees, hedges, flower beds |
| Farmland | Orchards in rows, crop strips (the Quaternius crops pack), hedgerows |
| Rural, Parkland | Specimen trees, groves, meadows |

Positions come from a jittered grid keyed by ring position (seamless, and any chunk regenerates alone), thresholded
against density with low-frequency clumping for groves and glades. Pink blossom trees need a recoloured CC0 tree (none
in the packs).

## Level 7: props and life

- Lamps (dense in cities, sparse in the country), benches, bins, signs, fences, hedges, gates, sheds.
- Boats moored at quays and on the lakes; the monorail train running station to station.
- Lit windows at night (emissive window slots, a varying share per building).
- Later: people (a CC0 character pack).

## Level 8: runtime and LOD

The far side of the ring is overhead, up to 3 km away and always visible, so everything needs a cheap far form, not
just culling.

- **Chunks**: data per ring chunk (96 x 98 m).
- **Drawing**: GPU instancing (`Graphics.RenderMeshInstanced`) per chunk, decided per camera in `Camera.onPreCull`.
  Instance matrices stay in the habitat's frame; the shader applies the habitat's current transform (it spins, orbits
  and moves with the floating origin), so no instance is ever rewritten.
- **LOD tiers**: full meshes near (under about 320 m), generated stand-ins beyond, nothing past about 3.4 km; later,
  merged per-chunk meshes (HLOD) for city buildings far away, and impostors if needed. Terrain chunks have four LODs.
- **Colliders**: instanced things have no GameObjects, so trunk (and later building) colliders are spawned only in
  the chunks near the player and the ship. The terrain has a collider per chunk.
- **Budgets**: draw calls under 1500, triangles in view under 3 million, the ring under 6 ms a frame, instance data
  under 200 MB.

## Partial regeneration

- **Nodes** with declared inputs; each a pure function of (settings, seed, inputs, scope).
- **Scope**: the whole ring, a range of degrees, around the Scene view camera, or (later) one item: a city, a cell, a
  parcel, a building.
- **Output per chunk**, so a run over a few chunks replaces only those.
- **Run a node, or it and everything downstream**, within the scope.
- **Stale tracking**: a node's fingerprint (its settings) and the time it last ran on each chunk; a node is stale where
  its settings changed or an input ran after it.
- **Stable ids and seeds** per item, so one item regenerated alone matches a whole-ring run, and changing one doesn't
  reshuffle its neighbours.

## Tooling

- **Tools > Fair Weather > Generator**: the node tree with stale counts, the scope picker, *Run* and *Run ↓* per node,
  the authored inputs and all settings.
- To come: Scene view overlays (cells coloured by use with their names, density heat maps, splines, parcels);
  validation after runs (slopes along paths, clearances, every town reachable on foot, draw-call counts).

## Handoff

### What is built (in `Assets/Scripts/Game/FairWeather/`)

| Piece | Files | Notes |
|---|---|---|
| Ring space | `RingSpace.cs` | Coordinates, facets, chunks, conversions |
| Grids | `RingGrid.cs` | Per-chunk fields, 49 x 201 vertices per chunk (about 2 m), binary `.bytes` |
| Generator framework | `Editor/Generation/GenCore.cs`, `GeneratorWindow.cs` | `GenNode`, `GenScope`, `GenContext` (seeds), `GenStore` (grids, stale state in `Assets/Generated/FairWeather/state.json`), `GenGraph` (nodes found by reflection, run with downstream) |
| Settings | `Editor/Generation/GenerationSettings.cs` | One section per node; asset `Assets/FairWeather/Generation Settings.asset` |
| Level 1 (to be replaced) | `FairWeatherPlan.cs` | A hand-written region list and anchors (`Assets/FairWeather/Fair Weather Plan.asset`). **Superseded by the Voronoi land use above** |
| Level 2 terrain | `Editor/Generation/TerrainNodes.cs` (`Terrain.Height`, `Terrain.Fields`, `Terrain.Surface`), `FairWeatherTerrain.cs`, `FairWeatherTerrain.shader` | Height from hills, peaks, lakes, canal bed, pad clearing; the ground is built at load from `height.bytes` and `colour.bytes` into 96 chunks x 4 LODs with colliders |
| Water | `Game/HabitatWater.cs`, `Celestial/Shaders/PostProcessing/HabitatWater.shader`, hook in `PlanetEffects.cs` | Uses Humble Abode's `OceanSettings`; `depthScale` 60 m |
| Level 8 renderer | `InstancePrototypes.cs`, `InstanceData.cs`, `FairWeatherInstances.cs`, `FairWeatherInstanced.shader` | Per chunk, per camera, near / far stand-ins, colliders near player and ship |
| Level 6 ecology | `Editor/Generation/EcologyNode.cs` (`Ecology.Plants`, `PrototypeBaker`, `InstancesSetup`) | About 30,000 trees and 17,000 undergrowth; communities per region type; orchards on farmland |
| Station build | `Assets/Graphics/Models/SpaceStation/Editor~/build_elysium.py` | `FLOOR_IN_UNITY = True`: the Blender build is now walls, hull, hub, lights only; run in the Blender open on `Elysium.blend` with `build()`, `build_lamp()`, `export()` |

Generated data lives in `Assets/Generated/FairWeather/` (grids, instance layers, the prototype library and its
materials); authored inputs in `Assets/FairWeather/`. The Fair Weather prefab (`Assets/Prefabs/Fair Weather.prefab`)
holds a `Terrain` child (`FairWeatherTerrain`), an `Instances` child (`FairWeatherInstances`) and the `HabitatWater`
component. The old `FairWeatherGardens.cs` and `FairWeatherBuildings.cs` tools are superseded (their outputs were
removed from the prefab); they remain as reference for the KayKit settlement maps.

### Next steps

1. **Level 1 rework**: a `Macro.LandUse` node: Voronoi cells, communities (city, suburb, farmland, rural,
   recreation, wild), spaceports at regular intervals, names and narratives; output the cell data and a cell-id grid.
   Replace `FairWeatherPlan`'s region list with the authored inputs (seed, counts, balances, pins).
2. Switch `Terrain.Height` to fields by cell use with soft blending; switch `Ecology.Plants` communities to cell uses.
3. A Scene view overlay of the cells (colour by use, names) and a HUD line with the region's name and narrative.
4. Level 3: monorail, stations, station bridges, streets, lanes, paths.
5. Levels 4-5: parcels and the building grammar and kit; a city vertical slice by the ship's pad.
6. Level 7; HLOD; performance pass.

### Traps already found

- **The station is beyond the physics world bounds in edit mode** (about 660 km from the origin): raycasts and
  collider queries against it find nothing. Move it to the origin while measuring (`FairWeatherGardens.TerrainProbe`),
  or better, sample the generator's grids instead of raycasting.
- **CC0 colours are linear values imported as display colours**: several shades too dark. Convert with `.gamma` and
  lift slightly (`PrototypeBaker.Lift`). The project is in gamma colour space.
- **The project serialises assets as text**: generated meshes stored as assets came to 705 MB. Store compact binary
  grids and instance lists; build meshes at load.
- **Instanced drawing must be decided per camera** (`Camera.onPreCull`), or other cameras (Scene view, test cameras)
  get the main camera's LODs and culling.
- **Generated meshes marked `DontSave` must be destroyed by hand** (an earlier leak ran Unity out of memory at 25 GB).
- **Contact points on the spinning ring are one step stale** (the floor moves about 120 m/s): use contact normals, and
  rays for positions. Speculative contacts are reported far away: ignore contacts with separation over 0.05.
- **Kinematic targets are the end of the step**: a body parked on the ring must aim for where the ring will be, not
  where it is (`Ship` parking), or it trails by metres.
- **Loose mesh sheets get their normals flipped** by Blender's recalculation: force floor faces to face the axis.
- **The Unity CLI's `eval` times out after 5 seconds**, but long runs finish in the background: check the console for
  the generator's summary line ("Fair Weather generation over ...").
- **Reviewing the look**: render from a temporary copy of the main camera in play mode (the scripts used in the
  session put it at chosen ring positions near local noon, where the ring is lit). The daylit part of the ring moves
  as the station spins and orbits.

## References

- Parish and Müller, *Procedural Modeling of Cities*, SIGGRAPH 2001
- Müller, Wonka et al., *Procedural Modeling of Buildings* (CGA shape), SIGGRAPH 2006
- Vanegas et al., *Procedural Generation of Parcels in Urban Modeling*, 2012
- Chen et al., *Interactive Procedural Street Modeling* (tensor fields), SIGGRAPH 2008
- Deussen et al., *Realistic Modeling and Rendering of Plant Ecosystems*, SIGGRAPH 1998
- Carrier, *Procedural World Generation of Far Cry 5*, GDC 2018
- van Muijden, *GPU-Based Run-Time Procedural Placement in Horizon Zero Dawn*, GDC 2017
- Unreal Engine, *Procedural Content Generation framework* (hierarchical generation, partition grids)
