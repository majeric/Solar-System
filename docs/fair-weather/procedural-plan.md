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

Everything is generated in *ring space* and converted to Fair Weather's local 3D space only when drawn.
Ring space is one chart of `FairWeather.GroundSpace` (`GroundSpace.Ring`, a `RingStrip`); the other is
`HumbleAbode.PlanetPatch`, a patch of a planet's surface, so the same generator builds either (2026-10-22).
There is no "current" space: every class that works in a chart is handed the one it works in.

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

## Level 1: macro layout, Voronoi land use (`Macro.LandUse`, built)

The macro layout *is* a Voronoi partition of the floor, each cell labelled with a use.

### Cells

- 84 sites by default (cells about 220 m across), on a jittered grid of about two rows (one per bank), then relaxed
  three times (Lloyd). Distances wrap round the ring. Pins are sites that don't move.
- Measured on a 5 m raster: each cell's area, centroid, neighbours, and whether it touches the canal or a wall.
- Rows fall either side of the canal, so the canal is usually a cell border: each bank has its own land, and a city
  claims the cells facing each other across the water.
- Output: `landuse.json` (cells, cities, stations, spaceports, peaks, lakes, falls) and the `cell` grid. `CellLookup`
  (in `LandUse.cs`) finds a point's cell fast, and gives soft Voronoi weights for blending across borders.

### Uses

| Use | What it is | How it is placed |
|---|---|---|
| **City** | Where people work: towers, domes, the station, the spaceport | On the canal round its station: the centre cell, the cell facing it across the canal, and a cell or two more along the canal if large (one per 4,500 people) |
| **Suburb** | Where they live: villas, terraces, crescents | Grown outwards from the city through the adjacency graph, 0.35 cells per thousand people |
| **Parkland** | Greens and meadows on a town's edge | Grown from the suburbs, 2 per city (before the farms, so every town has its green edge) |
| **Farmland** | Where their food comes from: fields, orchards, farmyards | Grown from the suburbs and parks, 0.25 cells per thousand people |
| **Rural** | Homesteads of the people who work the land | Beside each city's farmland, 2 per city |
| **Forest** | Weekend woods, and the deep woods that separate towns | One weekend wood per city beside its edge; every unclaimed cell is deep woodland |
| **Lake** | Where they swim and sail | One within three cells of each city's streets (shared where near enough); one at the foot of each mountain, along the ring from it. 42-62 m across (the bank's width caps it) and 1.8-3 times that along the ring |
| **Mountain** | Where they climb | In the widest gaps between cities, midway between two stations (never on one), against a wall, two cells a massif; 110-190 m high (the tallest top the 160 m walls), 115-135 m across and 1.5-2.2 times that along the ring; they serve the cities either side and separate them |
| **Stations and pads** (overlay) | A monorail station, and a landing pad off it | A station every 45 degrees from 180 (the ship's), exactly: the cities are centred on alternate stations, country halts between. Off each station, an elevated pad (radius 28 m, at platform height) over the south bank, 45 m back from the crossing, joined to the deck by a bridge; in a city it is the city's spaceport, in the country a depot. The ship starts on the 180-degree station's pad |

Growth is round-robin between the cities, a cell at a time, nearest the city's centre first, so neighbouring cities
share fairly. With the defaults: four cities (14,000, 9,000, 7,000 and 5,000 people), 28 forest cells, 12 suburb, 9
city, 9 farm, 8 rural, 8 parkland, 6 lake, 4 mountain (two massifs).

### Names and stories

Every cell is named from its use and community (roots and endings, never repeated: "Linford", "Linford Heights",
"Ashbrook Farms", "Mount Keld", "Thornmere", "Dal Falls") and given a line of story from its relationships:

- *Linford: where 14,000 people work, round Linford Central; its spaceport is Linford Spaceport.*
- *Linford Heights: where Linford's workers live, a five-minute walk from the monorail.*
- *Ashbrook Farms grow the oats, potatoes and plums that feed Linford.*
- *Mar Forest: Linford's weekend woods, laced with trails.*
- *Dal Crag: the mountain Ivybridge and Valemouth climb on long weekends; it stands between them.*
- *Marshing Tarn: under Dal Crag, fed by its falls; where the people of Valemouth swim and sail.*

Stations ("Linford Central", "Holly Halt") and spaceports ("Linford Spaceport", "Holly Depot") get names and stories
too. The HUD shows the region's name, and its story when you walk into it.

**Authored inputs** (`Fair Weather Plan.asset`): the seed, the cell count, the cities' populations, the pad spacing,
the mountain count, the balances (people per city cell, suburbs and farms per thousand, rural, parkland, lakes and
weekend woods per city, mountain lakes) and pins (a use forced at a place, optionally named). The hand-written region
list is gone.

## Level 2: terrain and water, shaped by use (`Terrain.Height`, `Terrain.Fields`, `Terrain.Surface`, built)

Height is a sum of fields owned by the land use:

| Field | Rule |
|---|---|
| Rolling hills | 90 gaussian hills, scaled by each cell's use (forest and mountain 1, rural 0.55, parkland 0.5, lake 0.45, suburb 0.3, farmland 0.12, city 0.08), blended across cell borders over 30 m |
| Mountains | Each massif is three summits along its wall (the peak and two lower, 0.45-0.7 of it), the highest of them wins; ridged crags on the upper faces |
| Falls | A gully 7 m wide, 3 m deep, down the flank from high on the mountain to the lake at its foot |
| Lakes | Basins dug below the water level with wandering shores (radius 0.8-1.2 of nominal with the angle), shallow margins, and an island in most large lakes |
| Fixed frame | The canal bed and quays, the flat paths, never below the floor at the walls |
| Clearings | Level ground round every landing pad (75 m at the ship's, 45 m at the others) |

**Water** is one level everywhere (a cylinder 1 m below the floor), so the canal and every lake fill themselves.

**Fields**: slope, water depth, `use` (per vertex). **Surface** colours: grass, lawn in towns, meadow in parks and the
country, farmland strips (wheat, young crops, vegetables, tilth; 16 m strips in 80 m hedged blocks, orchards on grass),
dark grass by the walls, shore sand, rock on steep slopes, and on top of those the ways (stone, gravel, earth, footpath)
and the plots (plazas paved, farmyards gravelled, aprons concrete, playgrounds sand).

## Level 3: networks (`Networks.Routes`, built)

Output: `networks.json` (routes: polylines in ring space with a kind and width; elevated ones carry their deck height)
and two grids, `paving` (the kind of way on the ground) and `clear` (distance to the nearest way, capped at 12 m).
Everything but a pad's own road bends round the landing pads.

| Network | Rule |
|---|---|
| **Monorail** | Straight down the canal's centre (a = 0) at 14 m for the whole loop, on arches from quay to quay every 50 m (none under the stations) |
| **Stations** | A deck 20 m wide over the canal at each city's centre (80 m long) and each country spaceport (a halt, 50 m); platforms at 13 m, a canopy on columns |
| **Station bridges** | From each bank a ramp along the bank (a = ±52) rising 1 in 12 (about 150 m), turning at the top to cross the promenade onto the deck; the north one climbs with the ring, the south against it, so the two landings meet in one straight crossing: every stop is also a crossing |
| **Footbridges** | Low arches (apex 4.5 m) between the monorail's arches: every 250 m in cities, 400 m in suburbs, 900 m in the country, 1500 m in the wild |
| **Main streets** | Down the middle of each bank (a = ±115): 10 m wide and straight through the cities, 7 m and gently wandering through the suburbs ("... Avenue"), becoming a 4.5 m lane through the country; they step round lakes |
| **Cross streets** | Every 80-115 m through the cities, from the promenade to the wall |
| **Walkways** | On the ground, for the people on foot the skywalks imply: a mid-block passage through each city block from the promenade to the main street and on to a garden by the wall; in the suburbs, walks from the avenue down to the canal every 200 m or so |
| **Skywalks** | Overhead walkways at 8 m in each city: a loop on each bank, one leg above the garden strip by the promenade (a = ±46), the other along the main street's verge (a = ±107), so the canal-side towers and domes stand between them and bridge across; joined to the station bridge where its ramp passes 8 m; stairs down every 110-160 m |
| **Closes** | Off the suburban avenues every 70-95 m, alternately towards the canal and the wall, 38-55 m long with a turning circle |
| **Farm tracks** | Along the hedges between field blocks, from the canal path to the wall |
| **Trails** | Through each wild stretch of each bank, from the lane or street before it to the one after, found by A* over the slope field (grades over 1 in 7 cost dearly) with a little noise so they wander; up each mountain from the flank away from its falls (switchbacks, grade 1 in 5) |
| **Loops** | Round each lake's shore, each park ("... Circuit") and each weekend wood ("... Trail") |
| **Pad roads** | From each pad to the nearest street, lane or track on its bank |

## Level 4: parcels (`Parcels.Plots`, built)

Plots are oriented rectangles (or round plots) with a kind; `parcels.json` and the `plot` grid.

| Use | Plots |
|---|---|
| City | Blocks between cross streets, in two bands: the canal side (between the skywalk's legs) and the wall side (from the main street to the wall). A station square by each station; one needle tower's round plaza per city near its station; domes (30-42 m), terraced towers, glass towers, curved mid-rise blocks and small gardens, one across a band or two back to back, slid along until clear of the walkways. Towers beside a skywalk get a bridge to it |
| Suburb | Villas (18-24 x 20-26 m, 6 m front gardens) and terraces (3-5 houses) along both sides of the avenues and closes; round each turning circle a crescent or three villas |
| Rural | 1-3 homesteads per cell beside its lanes and tracks, facing them, 90 m apart |
| Farmland | A farmyard per farm cell by a lane or the canal path |
| Recreation | A boathouse on each lake (on the shore nearest the canal, facing the water); a hut near each summit; a pavilion and playground on each park circuit; a picnic shelter in each weekend wood |
| Spaceport | A hangar beside each pad, doors to the pad; a depot (a terminal in a city) beside it |

## Level 5: buildings (`Buildings.Shapes`, built)

The node decides each building's form, size, floors, ground and seed (`buildings.json`, and the `built` grid of
footprints); the grammar (`TownGrammar.cs`, after CGA shape) makes the meshes when the scene loads: footprint (rounded
rectangle, circle, curved band) > mass (floors, set back every few) > floors (a white slab edge standing proud, a white
spandrel, a band of glass set in) > roof (garden with parapet and hedges, dome, mast, spire).

| Form | Rules |
|---|---|
| Terraced tower | 9-16 floors by the canal, 13-24 against the wall; tiers of 3-5 floors, each set back 2-3 m from the front and sides, its terrace a roof garden; a mast or a small glass pavilion with a dome on top |
| Glass tower | Glass all the way with thin white slab lines, a dark glass crown, a white cap, a spire |
| Needle | 80-105 m: a glass lobby, a white shaft with a ring half way, a saucer at 78% with a glass band, its roof, a spire |
| Dome | A geodesic glass dome (flat facets, white ribs) on a white drum with a glass band |
| Mid-rise | Curved blocks, 4-6 floors, bowing up to 7 m, roof gardens |
| Villa | A glazed ground floor, one or two cantilevered white floors above, a roof garden |
| Terrace, crescent | Rows of houses a floor more or less than their neighbours; crescents curve round the turning circle |
| Farmhouse, barn, shed, hut | Walls and a pitched roof (terracotta, slate), windows on the farmhouse |
| Silo, greenhouse | Metal cylinders with domed caps; glass boxes with glass roofs |
| Boathouse | Wooden, pitched roof, a jetty out over the water on posts |
| Hangar | A barrel vault, alternate metal and white bands, a framed door facing the pad |
| Depot, terminal | A box with a window band and metal roof; a glass terminal with a canopy |
| Pavilion, shelter, fountain | A domed colonnade; a roof on posts over a table; a basin with a bowl |

Every building stands on the highest ground under it with a stone plinth down to the lowest. Glass (vertex alpha 0)
lights up at night: night is worked out per pixel from the sun and the ring (the far side of the ring has its own
day), and each window's own random decides whether it is lit (55%).

## Level 6: vegetation (`Ecology.Plants`, built)

**Meadows** (user, 2026-09-27: "an engineered space, meant to look intentional"): a broad groves-and-meadows pattern
(230 m scale, about half the country open) with crisp grove edges, and lower base densities, halve the trees (about
19,900), and the meadows keep only a sparse few bushes and stones (12% of the groves' undergrowth). Communities by use (`GenerationSettings.ecology.communities`): deep forest 0.85 (weekend woods 75% of that, for
glades), mountain pines to the treeline, lakes' birches and willows, parkland specimen trees, rural groves with apple
trees, suburban gardens (common, blossom, birch, apple), city blossom. Farmland: orchards in rows, hedgerow trees only
along the field blocks' ends. **Blossom** is the CC0 common tree with its leaves recoloured pink (`Species.leafTint`).
Nothing grows on the ways (`clear` under 2.5 m for trees), plazas, yards or building footprints (`built`); gardens
keep their trees. **Street trees** stand in rows 12 m apart along both sides of city and suburb streets and walkways.

## Level 7: props and life (`Props.Street`, built)

| Prop | Rule |
|---|---|
| Lamps | Alternating sides along the ways: 22 m in cities, 30 m in suburbs, 70 m on lanes, 40 m round the parks and lakes; lanterns glow at night |
| Benches, bins | Along the walkways (45 m) and park and lake paths (50 m), a bin by every third; on the promenade facing the canal every 36 m in towns, planters between them in the cities |
| Fingerposts | Where each trail begins and ends |
| Boats | Moored along the city and suburb quays every 35-120 m (clear of the bridges and arches), a third of them sailing boats; rowing boats at the boathouses' jetties; three sailing boats out on each lake |
| Falls | A ribbon of water down each gully and foam where it meets the lake |
| Monorail trains | One train of three cars per station, equally spaced round the loop on top of the beam (with the stations evenly spaced, every train stands at a station at the same moment), 25 m/s, accelerating and braking at 1 m/s², 15 s at each stop; their place is a function of time (`MonorailTrain`) |

To come: people (a CC0 character pack), boats that move, sounds.

## Level 8: runtime and LOD

The far side of the ring is overhead, up to 3 km away and always visible.

- **Ground**: 96 chunks x 4 LODs with colliders, built at load from `height.bytes` and `colour.bytes`.
- **Structures and town**: built at load from `networks.json`, `buildings.json` and `props.json`: one mesh per chunk
  each (about 0.5 M and 0.7 M triangles in all), with colliders, in one vertex-coloured material
  (`FairWeather/Structure`).
- **Plants**: GPU instancing per chunk, decided per camera in `Camera.onPreCull`. Near chunks: each tree decides alone
  (full mesh within 220 m, casting shadows within 90 m if it is a tree, a stand-in beyond). Far chunks: **HLOD**, the
  chunk's plants merged into one mesh of six-point canopies in their leaves' colours (291 k triangles for the whole
  ring), one call per chunk; bushes and rocks drop out beyond 700 m.
- **Measured** (the player at the ship's pad, the whole solar system in view): 4.6 M triangles, 1,476 batches, about
  7.5 ms render. Of that, shadow cascades were the big cost (every caster is drawn again per cascade).
- **Budgets**: draw calls under 1500, triangles in view under 3 million for the ring, the ring under 6 ms a frame.

## Partial regeneration

- **Nodes** with declared inputs; each a pure function of (settings, seed, inputs, scope).
- **Scope**: the whole ring, a range of degrees, or around the Scene view camera. Grid-writing nodes (terrain,
  ecology) honour it chunk by chunk; the layout nodes (land use, networks, parcels, buildings, props) are global and
  cheap (2-7 s each), so they always compute the whole ring.
- **Run a node, or it and everything downstream**, within the scope. The whole chain from `Macro.LandUse` down runs
  in about 45 s.
- **Stale tracking**: a node's fingerprint (its settings) and the time it last ran on each chunk.
- **Stable ids and seeds** per item.

## Tooling

- **Tools > Fair Weather > Generator**: the node tree with stale counts, the scope picker, *Run* and *Run ↓* per
  node, the plan and all settings.
- **Tools > Fair Weather > Land-use overlay**: cell names coloured by use, and the networks, in the Scene view.
- **Maps**: `landuse.png`, `networks.png`, `parcels.png` in `Assets/Generated/FairWeather`, the ring in four rows of
  90 degrees (0 at the top left), for checking a run by eye.
- **Review renders**: `FairWeatherReview.Capture(degrees, axial, eye, yaw, pitch, path, sunFromNoon)` in play mode
  turns the ring so the spot is in daylight (or night: sunFromNoon over 90), renders a copy of the main camera, and puts
  everything back.
- To come: validation after runs (slopes along paths, every town reachable on foot, plots that failed to fit).

## Phase 2: one coherent, inhabited world

The user's design brief (2026-09-27): **a hard-SF megastructure containing a soft, optimistic solarpunk
civilization.** The station's engineering stays large, angular and structural; everything made for people is
**white, curved, terraced, green, comfortable, human**. The goal is *places rather than biomes*: every human-built
thing plainly by the same civilization, districts recognisable by function, and later layers visibly responding to
earlier ones. Phase 2 works through the brief's priorities in order, one at a time, each reviewed in renders before
the next.

### Architectural signature

Warm white and off-white structure, pale stone and concrete, **dark glazing**, muted wood, abundant planting; cyan
(the megastructure's accent) only on transit, lighting, signs, railings and interfaces. Curves shape the silhouette
itself (not rounded corners on boxes): ellipses, capsules, arcs, crescents, discs, curved slabs. Upper floors recede,
offset, turn a little and open into planted terraces, with **controlled asymmetry** (never concentric "Jetsons"
stacks). No pitched roofs, no generic greebling, no car-dominated streets.

### What changes where

| Brief | Level | Change |
|---|---|---|
| P1 Architectural kit | 5 | A family of curved primitives (ellipse, superellipse slab, capsule, arc, crescent, disc) stacked, scaled, offset and turned; building families (residential, mid-rise, tower, civic, farm, utility) all from it; barrel-vaulted barns and greenhouses instead of gables; dark glazing, white slab bands, cyan railings |
| P4 Vegetation as architecture | 5 > 6 | The grammar emits **planting spots** (terrace edges, roofs, courtyards, podiums); the ecology plants small trees and shrubs there. The forest moves upward: planting on buildings rises as ground planting falls with density |
| P2 Transitions | 1-2, 4-6 | Density gradients: city core > mid-rise > low-rise > residential > scattered > parkland > woodland > forest (floors and plot kinds by distance from the station and the city's edge); forest density falling to sparse woodland and meadow at edges, with clearings; lake margins (shore, wetland meadow, sparse trees); mountain footprints (foothills, scattered rocks, formations, exposed rock) |
| P3 Connectivity | 3 | **No roads** (user, 2026-09-27): every way on the ground is a path for people and small, slow transport (bicycles, golf-cart-like shuttles), sized for that: the main "streets" become broad tree-lined promenades, lanes and closes narrow shared paths. Tiers: the monorail; broad paths between towns; local paths; footpaths, trails, waterfront paths and skywalks; routes that cross district boundaries |
| P5 Landmarks | 4-5 | One per district at some probability: civic crescent, cultural hall, transit hub; school, community centre; sculpture, sports field; greenhouse complex, research building; lookout, observatory |
| P6 Human-scale detail | 7 | **Lamp posts stay** (user): the same posts in the same layout, for a uniform lighting language, but redesigned modern (slim, white, with the cyan accent and a modern luminaire). Foliage, buildings and landscape furniture only: benches, bins, planters, signs, transit stops, cafés' tables, playgrounds, sports fields. **No people, no bicycles** |
| P7 The machine beneath | 4, 7 | Rare exposed engineering: maintenance hatches, atmospheric processors, ventilation structures, transit entrances going down, structural pylons, conduits, monitoring stations |

### Building reference

The user's reference for the buildings' visual language, `reference-solarpunk-buildings.webp` (beside this plan):
clean, solarpunk, integrated foliage, curved shapes. Read as: stacks of broad white discs with thick rounded
(bullnose) rims and **blue** glass set deep between them, the discs swelling and narrowing; dense foliage crowns and
planted rims spilling over; blue geodesic domes with white ribs; curving white paths with lawn strips and clipped hedge
rows; small round white pods.

### As built (phase 2, first pass)

- **P1 kit** (`TownGrammar.cs`): superellipse, capsule, band, vault primitives; bullnose rims on every slab; blue
  glazing; terraced towers in tiers that shrink 12-18%, drift back and turn; **disc towers** (three in four of the
  slim towers) after the reference; crescent mid-rise with stepped planted terraces and courtyard trees; curved villas
  with a turned, cantilevered upper volume and a disc canopy; curved terrace rows with fins; vaulted barns, sheds,
  huts and boathouses (no gables); ribbed glass greenhouse vaults; white silos with a cyan band.
- **P4 plants on buildings**: the grammar reports planting spots (terrace edges, rims, crowns, courtyards; about
  1,900); the ecology plants small trees and shrubs there (`terraceTrees`, `terraceShrubs`).
- **Bounce light** (`FairWeatherBounce.cginc`): the sunlit floor lights walls and undersides in the ring's own
  shaders, only where that part of the ring is in daylight; the planets keep their true darkness.
- **Populations** now plan for what the land holds (3,500 / 2,000 / 1,500 / 1,200); the stories say "home to N
  people"; the census in the log compares.
- **P3 paths, no roads**: promenades 6 m, avenues 4.5 m, cross walks 4 m, closes and lanes 3.5 m, tracks 3 m,
  service paths to the pads 4 m; warmer path colours; clipped hedge rows along the town paths.
- **P2 transitions**: towers taper from the station (to half height at 280 m); the city's edges favour mid-rise and
  gardens; suburbs tighter near town, looser outward; vegetation communities blended over 45 m (forest thins through
  woodland to meadow); clearings in the deep woods; lake margins (wetland colour, reeds, trees drawing back, willows
  staying); mountain foothills and rocks gathering towards their feet.
- **P5 landmarks**: a civic crescent hall per city (sweeping roof over a planted terrace), a school with a sports
  field per town, sculptures and some sports fields in the parks, a research station (greenhouse vaults, lab, silo)
  per town's farms, lookout towers in the deep woods, an observatory on the first summit.
- **P6 furniture**: the lamp posts keep their layout with a modern design (slim white shaft, cyan band, glowing halo
  luminaire); café tables in the squares and gardens, shuttle stops on the promenades and avenues, picnic tables in
  the parks and woods, playground frames.
- **P7 the machine beneath** (rare, per cell): maintenance hatches in meadows and fields, atmospheric processors
  rising above the forest canopy, ventilation structures and structural pylons at the walls, a service entrance going
  underground by each station, monitoring masts.

Built since: kiosk pods (station squares, city gardens, promenades every 160 m), a curving planted canopy in each
station square, plazas patterned with a lawn ring cut by four paths. Next in phase 2: planted rims on more building
types, a second pass on each district's look in renders.


## Handoff

### What is built (in `Assets/Scripts/Game/FairWeather/`)

| Piece | Files | Notes |
|---|---|---|
| The charts, grids | `GroundSpace.cs` (`RingStrip`), `HumbleAbode/PlanetPatch.cs`, `RingGrid.cs` | Coordinates, facets, chunks; per-chunk fields, binary `.bytes` |
| Generator framework | `Editor/Generation/GenCore.cs`, `GeneratorWindow.cs`, `GenerationSettings.cs` | Nodes, scopes, seeds, stale state; one settings section per node |
| Level 1 | `FairWeatherPlan.cs` (inputs), `LandUse.cs` (data, `CellLookup`), `Editor/Generation/LandUseNode.cs` | `landuse.json`, `cell` grid, `landuse.png` |
| Level 2 | `Editor/Generation/TerrainNodes.cs` (`TerrainShape`, `Farm`), `FairWeatherTerrain.cs` | `height`, `slope`, `water`, `use`, `colour` grids |
| Level 3 | `Networks.cs`, `Editor/Generation/NetworkNode.cs` (with A*), `FairWeatherStructures.cs`, `MeshKit.cs`, `Editor/Generation/StructuresSetup.cs` | `networks.json`, `paving`, `clear` grids, `networks.png` |
| Level 4 | `Parcels.cs`, `Editor/Generation/ParcelNode.cs` | `parcels.json`, `plot` grid, `parcels.png` |
| Level 5 | `Buildings.cs`, `TownGrammar.cs`, `FairWeatherTown.cs`, `Editor/Generation/BuildingNode.cs`, `Graphics/Materials/FairWeatherStructure.shader` | `buildings.json`, `built` grid |
| Level 6 | `Editor/Generation/EcologyNode.cs` | Communities by use, street trees, blossom |
| Level 7 | `Props.cs`, `Editor/Generation/PropNode.cs`, `MonorailTrain.cs` | `props.json` |
| Level 8 | `FairWeatherInstances.cs` (HLOD, per-tree LOD and shadows) | |
| HUD | `Game/UI/Hud/Hud.cs`, `FairWeatherTown.RegionAt` | Region name, story on entering |
| Tools | `Editor/Generation/LandUseOverlay.cs`, `Editor/FairWeatherReview.cs` | |

The Fair Weather prefab holds `Terrain`, `Instances`, `Structures`, `Town` and `Monorail Trains` children and the
`HabitatWater` component; the nodes set them up.

### Next steps

1. **Phase 2** (above), priority by priority, starting with the architectural kit.
2. **Validation** after runs: slopes along paths, every town reachable on foot, plots that failed to fit, counts.
3. **More life**: people, moving boats, the train's sound, fountains' water.
4. **Interiors and access**: doors, lobbies, the stations' stairs and lifts to the platforms, the skywalks' landings
   inside the towers.
5. **Performance**: an HLOD for the town's far chunks (drop glass bands and slabs to plain boxes beyond 1 km) and a
   budget check at the busiest spots (a city centre at night).

### Traps already found

- **The station is beyond the physics world bounds in edit mode** (about 660 km from the origin): raycasts and
  collider queries against it find nothing. Sample the generator's grids instead of raycasting.
- **CC0 colours are linear values imported as display colours**: convert with `.gamma` and lift (`PrototypeBaker.Lift`).
- **The project serialises assets as text**: store compact binary grids and JSON; build meshes at load.
- **Instanced drawing must be decided per camera** (`Camera.onPreCull`).
- **Generated meshes marked `DontSave` must be destroyed by hand** (every builder here frees its own).
- **Contact points on the spinning ring are one step stale**; **kinematic targets are the end of the step**.
- **Loose mesh sheets get their normals flipped** by Blender's recalculation.
- **The Unity CLI's `eval` times out after 5 seconds**, but long runs finish in the background: check the console for
  "Fair Weather generation over ...". An exception inside `eval` is only in the eval's own result, not the console:
  wrap runs in try/catch and log. `EditorApplication.delayCall` doesn't fire while the Editor is unfocused.
- **Shadow cascades multiply casters**: every shadow-casting instance is drawn again per cascade (4). Decide shadows
  per instance, and let only trees cast them.
- **Glass is vertex alpha 0** in the structure shader (plain surfaces alpha 1, Unity's default), so a colour made
  without an alpha is never glass by mistake.
- **`Mathf.Pow` of a tiny negative is NaN** (`sin(pi)` comes out just below zero): clamp first. A rounded rectangle
  with zero segments divided 0 by 0 the same way.
- **Ways must bend round the landing pads**: the ship lands there; `ClearOfPads` in the network builder.
- **Changing a settings list's key** (communities keyed by region, now by use) leaves the saved asset's entries with
  the default key: reset the list from the defaults after such a change.
- **Reviewing the look**: `FairWeatherReview.Capture` in play mode; the daylit part of the ring moves as the station
  spins (a turn every 78 s) and orbits.

## References

- Parish and Müller, *Procedural Modeling of Cities*, SIGGRAPH 2001
- Müller, Wonka et al., *Procedural Modeling of Buildings* (CGA shape), SIGGRAPH 2006
- Vanegas et al., *Procedural Generation of Parcels in Urban Modeling*, 2012
- Chen et al., *Interactive Procedural Street Modeling* (tensor fields), SIGGRAPH 2008
- Deussen et al., *Realistic Modeling and Rendering of Plant Ecosystems*, SIGGRAPH 1998
- Carrier, *Procedural World Generation of Far Cry 5*, GDC 2018
- van Muijden, *GPU-Based Run-Time Procedural Placement in Horizon Zero Dawn*, GDC 2017
- Unreal Engine, *Procedural Content Generation framework* (hierarchical generation, partition grids)
