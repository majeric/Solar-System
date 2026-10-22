# Landscape elements: what we have and where it goes

Majeric (2026-10-08): "Remember that scene Landscape, I think that has all of that Geometry Nodes-based landscaping
we did. I wanted to use it to decorate Humble Abode and Fair Weather. Every element we made should be used in those
locations." Also: nothing on Humble Abode or Fair Weather is overgrown. Janitors and drone robots keep everything
tended, so everything below is planned as tended.

This is a stock-take from reading the code (2026-10-08, no editor). It covers the Landscape scene
(`Assets/GeometryNodes/Landscape/Landscape.unity`, built by `LandscapeBuilder` from `LandscapeGraphs*.cs`), the graph
families it loads (City, Civic, Homes, Town, Village, Landmark, Prop, Water, tree and bush graphs), the examples, and
the Heliopause nodes. The state of each element comes from its edit-mode tests and its code. Tests weren't run for
this survey: "works" means it has passing-style tests or is built into the baked scene, with no open bug against it.

## The short version

- **145 elements** (rows below; a row can be a small family, such as the 15 tree species).
- **Humble Abode uses 12 today:** Kerr's seeding and the rock geology (the wild map), the 11 wild tree species and
  12 bush styles (baked into the plant library), the Landing Pad (every settlement's pad) and the 7 ruin kinds
  (streamed). Its settlements, posts and pilot town are built by Fair Weather's C# building grammar (`TownGrammar`),
  not by Geometry Nodes.
- **Fair Weather uses none.** Its generator is its own C# pipeline. Its plant library holds the baked wild trees and
  bushes, but nothing on the ring draws them.
- **133 are unused.** Of those, 6 rows are stubs or leftovers to retire (9 assets) and 10 are examples, which are
  "used" through the graphs they show. That leaves **117 to place**.
- **Most of the building and prop graphs repeat `TownGrammar`**, which Fair Weather and Humble Abode's settlements
  already use. The genuinely new parts are the town and village styles, the city extras (tram, plaza, turbines,
  roofs, vines), the water features, the biome heroes, the farms and orchards, the post kits and the ruin sites.

## Three ways in (already proven)

| Route | How it works today | Good for |
|---|---|---|
| **Planned graph** (`RuinStreamer`) | A graph in `Resources/HumbleAbode/Ruins/<kind>.asset` takes Ground, Seed and Planet Radius. It is planned once in the editor (`RuinPlanBaker` writes `RuinPlans.json`: the frame, the ground, the clear rectangles for the wild), then evaluated on a worker within 3 km and its meshes and colliders made over a few frames | One-off places on the planet: posts, observatories, boathouses, farmsteads, lake features, ruin sites, turbines |
| **Baked kit** (`LandingPadKit`, `LandingPadBaker`) | A graph baked in the editor for a few seeds into a Resources asset (meshes, box colliders, lights), then placed by C# on graded ground | Buildings on settlement lots (lots are graded flat, so a kit baked on flat ground fits), Fair Weather props |
| **Plant prototype** (`TreePrototypeBaker`, `BushPrototypeBaker`) | A graph baked into the shared instance library (`Prototypes.asset`, append-only), drawn by GPU instancing (`WildScatter`, settlement plants, Fair Weather's ecology) | Trees, bushes, crops and ground plants in their thousands |

One gap: the landscape's biome graphs read **LandscapeMap**, the test scene's 1 km map (Terrain/Biome Cells and Biome
At). On the planet they need Terrain/Planet Cells (which already gives slope, height, wood, band and wetness) with
the land-use label added. Neither space can run the Landscape graph, the District graph or the place graphs as they
stand.

## 1. Inventory

Key: HA = Humble Abode, FW = Fair Weather. "No" means not used. Graph paths are under `Assets/GeometryNodes/` unless
given in full.

### Terrain and biomes

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Landscape | The top graph: places, the trails between them, every biome in their scope | Landscape/Graphs/Landscape | No | No | Works (baked scene; city core holds only 3 buildings, `land-city-target`) |
| Painted biome ground | Terrain tiles painted by biome, dappled, field rows in the shader | `LandscapeBuilder`, Landscape/Terrain, LandscapeTerrain.shader | No (has its own Earth shader) | No (has its own terrain shader) | Works (scene only) |
| Forest | Kerr's woods, conifers high, broadleaves low; two elder oaks in clearings as heroes; understorey | Landscape/Graphs/Forest | No | No | Works |
| Grassland | Tufts, bushes, tussocks, lone cypresses and umbrella pines | Landscape/Graphs/Grassland | No | No | Works |
| Meadow | Grass and flowers in three colours, boundary trees | Landscape/Graphs/Meadow | No | No | Works |
| Scrub | Kerr thickets, rocks, acacias | Landscape/Graphs/Scrub | No | No | Works |
| Orchard | Fruit trees in rows, one fruit per region (apple, orange, lemon, plum), grass under | Landscape/Graphs/Orchard | No | No | Works (written "gone a little wild": some trees missing) |
| Farmland | Crop rows by field (wheat, greens, lavender, pumpkins, sunflowers, kale, tomatoes); a barn, greenhouse, silo or shed per field | Landscape/Graphs/Farmland | No | No | Works |
| Marsh | Kerr reed beds, willows | Landscape/Graphs/Marsh | No | No | Works |
| Beach | Dune grass, driftwood, rocks, palms | Landscape/Graphs/Beach | No | No | Works |
| Mountain | Boulders, dwarf conifers; an observatory (hero) on the highest gentle ground, two lookouts | Landscape/Graphs/Mountain | No | No | Works |
| Tundra | Flattened shrubs, lichened rocks | Landscape/Graphs/Tundra | No | No | Works |
| Ice | Blue-white boulders | Landscape/Graphs/Ice | No | No | Works |
| Waters | Sailboats, boathouses (hero), waterfall, island, marsh boardwalk, pebbles, moored boats, jetties | Landscape/Graphs/Waters | No | No | Works |
| Kerr Seeding | Trees grown from a few first trees into stands | Node Terrain/Kerr Seeding | **Yes**: the wild map's trees and bushes (`KerrSeedingNode.GrowGrid` in `WildMapBaker`) | No | Works (GeometryKerrTests) |
| Rock Geology | Rocks placed by the ground's geology | `Nodes/Terrain/RockGeology.cs` | **Yes**: the wild map's rocks | No | Works (GeometryRockGeologyTests) |
| Planet wild graph | Planet Cells, Kerr, Wild Plants: the wild as a graph on the planet | `Game/GeometryNodes/Planet/WildGraph.cs` | No (tests only; the wild map does it) | No | Works (GeometryPlanetWildTests) |
| Biome Cells, Biome At | Points and tests by the landscape's biome | Nodes Terrain/Biome Cells, Biome At | No (read LandscapeMap only) | No | Works, test map only |
| Land Use (node, example) | Voronoi land use grown by neighbours | Node Region/Land Use, example Land Use | No (HA has PlanetLandUse) | No (FW has its own) | Works (example) |

### Plants

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Tree species (15) | Acacia, Beech, Birch, Cypress, Fruit Tree, Jacaranda, Larch, Maple, Oak, Palm, Pine, Poplar, Spruce, Umbrella Pine, Willow, with levels of detail | Trees/ | No | No | Works |
| Wild trees (11) | Regional silhouettes: Maple, Autumn Maple, Copper Beech, Larch, Italian Cypress, Olive, Acacia, Baobab, Kapok, Blue Spruce, Krummholz | `WildTreeGraphs` (TreeGraphs.cs), library `WildTree_*` | **Yes**: the wild | No (in its library, unused) | Works |
| Bushes (12) | Broadleaf Shrub, Hazel, Holly, Hawthorn, Gorse, Juniper, Heather, Arctic Willow, Lavender, Thornbush, Tropical Understorey, Bramble | Bushes/ | **Yes**: the wild | No (in its library, unused) | Works |
| Bush kit | Two-blob bush at unit size | Landscape/Graphs/Bush | No | No | Works (roof plants, scrub) |
| Tuft kit | Grass tuft | Landscape/Graphs/Tuft | No | No | Works |
| Flower kit | A flower on a stem | Landscape/Graphs/Flower | No | No | Works |
| Rock kit | A squashed rock | Landscape/Graphs/Rock | No | No | Works |
| Log kit | Driftwood | Landscape/Graphs/Log | No | No | Works |
| Conifer and Broadleaf kits | Early stand-in trees | Landscape/Graphs/Conifer, Broadleaf | No | No | **Stub** (nothing uses them: the species replaced them) |
| Reeds and Fruit Tree kits | Early stand-ins | Landscape/Graphs/Reeds, Fruit Tree | No | No | **Stub** (Wild/Reeds and Trees/Fruit Tree are used instead) |
| Wild ground props (7) | Fern, Stump, Mossy Log, Mossy Rock, Rock, Reeds, Tussock | Wild/ | No (the wild uses CC0 ones) | No | Works (GeometryPropsTests) |
| Crops (4) | Pumpkin, Sunflower, Kale, Tomato | Wild/ | No | No | Works |
| Blossom trees (2) | Pink and white blossom street trees | City/Blossom Tree, White Blossom Tree | No | No | Works |
| Garden Gone Wild | Unkempt garden round a building | City/Garden Gone Wild | No | No | Works, but **breaks the tended rule** |
| Roof Planting | Planters and plants on a roof | City/Roof Planting | No | No | Works (unused even in the scene) |
| Facade Vines | Vines down a facade | City/Facade Vines | No | No | Works (unused even in the scene) |
| Hedgerow | A laid hedge with trees between fields | Water/Hedgerow | No | No | Works (unused even in the scene) |

### Water

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Waterfall | A ribbon over a drop, pool, foam, rocks | Water/Waterfall | No | No | Works |
| Jetty | A jetty with its boats | Water/Jetty | No | No | Works |
| Moored Boats | Boats along a shore curve | Water/Moored Boats | No | No | Works |
| Marsh Boardwalk | A raised boardwalk through reeds | Water/Marsh Boardwalk | No | No | Works |
| Island | A wooded island standing in water | Water/Island | No | No | Works |
| Shore Pebbles | A strip of pebbles along a shore | Water/Shore Pebbles | No | No | Works |

### Buildings: homes, towers, farms

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Villa | Superellipse ground floor, turned capsule upper, covered terrace | Landscape/Graphs/Villa | No (TownGrammar villa) | No (TownGrammar) | Works |
| Crescent | Three stepped planted floors on a curved band | Landscape/Graphs/Crescent | No | No | Works |
| Terraced Tower | Two to four turning, shrinking tiers with planted terraces | Landscape/Graphs/Terraced Tower | No | No | Works |
| Needle | The city's hero needle | Landscape/Graphs/Needle | No | No | Works |
| Dome | Ribbed glass dome hero | Landscape/Graphs/Dome | No | No | Works |
| Terrace Row | Curved row of houses | Buildings/Homes/Terrace Row | No | No | Works (GeometryHomesTests) |
| Mid-Rise | Curved mid-rise block | Buildings/Homes/Mid-Rise | No | No | Works |
| Disc Tower | Stacked white discs, blue glass | Buildings/Homes/Disc Tower | No | No | Works |
| Glass Tower | Glass tower in tiers | Buildings/Homes/Glass Tower | No | No | Works |
| Tower crowns | Crown Disc, Crown Planted, Crown Rings, Roof Shrub (parts) | Buildings/Homes/ | No | No | Works (inside the towers) |
| Farmhouse | Farmhouse | Buildings/Homes/Farmhouse | No | No | Works |
| Barn | Vaulted barn | Buildings/Homes/Barn | No | No | Works |
| Shed | Vaulted shed | Buildings/Homes/Shed | No | No | Works |
| Silo | White silo, cyan band | Buildings/Homes/Silo | No | No | Works |
| Greenhouse | Ribbed glass vault | Buildings/Homes/Greenhouse | No | No | Works |
| Summit Hut | Stone hut, light glass | Buildings/Homes/Summit Hut | No | No | Works (unused even in the scene) |
| Roof Solar Array | Solar panels on a roof | City/Roof Solar Array | No | No | Works (unused even in the scene) |
| Roof Cafe | A café on a roof | City/Roof Cafe | No | No | Works (unused even in the scene) |
| Barn and Greenhouse kits | Unit-size stand-ins | Landscape/Graphs/Barn, Greenhouse | No | No | **Stub** (Farmland uses the Homes ones) |
| House and Tower | Early landscape buildings (1 October) | Landscape/Graphs/House, Tower | No | No | **Stub** (no code makes them now) |

### Buildings: the town and village styles

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Town Hall | Earth arcade below, white floors above, bell tower | Buildings/Town/Town Hall | No | No | Works (GeometryTownStyleTests) |
| Shop House | Timber shopfront, awning, white floors over | Buildings/Town/Shop House | No | No | Works |
| Corner House | Corner building | Buildings/Town/Corner House | No | No | Works |
| Town Terrace | Terrace of town houses | Buildings/Town/Town Terrace | No | No | Works |
| Town parts (8) | Earth Storey, Arched Door, Shopfront, Striped Awning, Arcade, Timber Balcony, Window Box, Town Roof | Buildings/Town/ | No | No | Works (inside the buildings) |
| Market Stall | Market stall | Buildings/Town/Market Stall | No | No | Works |
| Square Pergola | Pergola for a square's corners | Buildings/Town/Square Pergola | No | No | Works |
| Earth House | Cob house, raked glass front, wind tower, planted roof (with parts Cob Shell, Planted Roof, Glazed Front, Entrance, Wind Tower) | Village/Earth House | No | No | Works (GeometryVillageTests) |
| Village garden props (7) | Lavender, Pergola, Shade Sail, Raised Bed, Garden Wall, Water Barrel, Solar Panel | Village/ | No | No | Works |

### Civic

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Civic Hall | Sweeping roof over a planted terrace | Buildings/Civic/Civic Hall | No (TownGrammar) | No (TownGrammar) | Works (GeometryCivicTests) |
| School | School | Buildings/Civic/School | No | No | Works |
| Lab | Research lab | Buildings/Civic/Lab | No | No | Works |
| Pavilion | Domed colonnade | Buildings/Civic/Pavilion | No | No | Works |
| Fountain | Basin and bowl | Buildings/Civic/Fountain | No | No | Works |
| Shelter | Roof on posts over a table | Buildings/Civic/Shelter | No | No | Works |
| Sculpture | Park sculpture | Buildings/Civic/Sculpture | No | No | Works |
| Lookout | Lookout tower | Buildings/Civic/Lookout | No | No | Works |
| Observatory | Domed observatory | Buildings/Civic/Observatory | No | No | Works |
| Boathouse | Boathouse facing the water | Buildings/Civic/Boathouse | No | No | Works |
| Playground | Playground frames | Buildings/Civic/Playground | No | No | Works |
| Sports Stand | Steps under a canopy | Buildings/Civic/Sports Stand | No | No | Works (unused even in the scene) |
| Goal | Goalposts | Buildings/Civic/Goal | No | No | Works (unused even in the scene) |

### Settlement layouts

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| City | Eight spiral spokes, four rings, tram boulevard, core, districts, suburbs, parks | Landscape/Graphs/City | No (`SettlementLayout.CityCore` etc.) | No | Works (core thin) |
| Town | Street grid round a square: fountain, café tables, pergolas, market ring, town hall hero | Landscape/Graphs/Town | No | No | Works |
| Village | Winding lane, the green, the great autumn oak as hero, earth houses | Landscape/Graphs/Village | No | No | Works |
| District | Plots along paths, buildings A-D by share, a hero nearest the centre, street trees, lamps, benches, hedges | Landscape/Graphs/District | No | No | Works (needs Biome At) |
| City Park | Pavilions, playgrounds, sculptures, shelters, park trees, grass, flowers | Landscape/Graphs/City Park | No | No | Works |
| Spokes | Spiral spokes about a centre | Landscape/Graphs/Spokes | No | No | Works |
| Stewardship (place) | Ring lane, the post house, weather mast, seed station, solar flowers, pad | Landscape/Graphs/Stewardship | No | No | Works |
| Ruins (place) | A ruin site round a point | Landscape/Graphs/Ruins | No | No | Works |
| Garden City (example) | Voronoi districts, split lots, a body per lot | Examples/Garden City | No | No | Works (example) |
| Hill Town (example) | A whole town on terrain | Examples/Hill Town | No | No | Works (example) |
| Abandoned Town and Lane (examples) | Mossy slabs, dark windows, meadow lawns | Examples/Abandoned Town, Abandoned Lane | No | No | Works (example), **breaks the tended rule** |
| Regions and Plots Along a Way (examples) | Voronoi lots; plots set back from a way | Examples/Regions, Plots Along a Way | No | No | Works (example) |
| Building showcase examples | Homes, Mid-Rise, Disc Tower, Farm, Civic Hall, School, Park, Town Style, Village, Grammar Forms, Terraced Tower, Tower, Buildings on a Slope, Doors, Roof Gardens and Crowns, Levels of Detail | Examples/ | No | No | Works (example) |

### Ways and paths

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Way (ground) | Curves swept as ground decks, unioned at joins | Node Town/Way | No (settlements grade their own paths) | No | Works (GeometryTownTests) |
| Skywalk (raised way and stairs) | A raised way on piers with a stair at each end | Landscape/Graphs/Skywalk | No | No | Works (open bug: stair openings leave railing slivers) |
| Skywalk (glass-roofed) | A bridge from start to end under a glass roof | City/Skywalk | No | No | Works (unused even in the scene) |
| Stairs | Flights and landings along a curve | Node Town/Stairs | No | No | Works |
| Along Way | Points beside a way for lamps, benches, trees and hedges | Node Town/Along Way | No | No | Works |
| Plots Along Way | Plots set back from a way | Node Town/Plots Along Way | No | No | Works |
| Worn Paving | 2 m slabs: clean, mossy or missing | Node Town/Worn Paving | No | No | Works, **mossy and missing break the tended rule** |
| Trails | Gentle curves between places, swept as 2.6 m decks | In Landscape | No | No | Works |
| Cycle Lane | Red cycle lane beside a path | City/Cycle Lane | No | No | Works |
| Tram Track | Rails along a curve | City/Tram Track | No | No | Works |
| Tram | The cyan tram car | City/Tram | No | No | Works (moves by Scene Time) |
| Tram Stop | Stop with real lamps | City/Tram Stop | No | No | Works |
| Path examples | Winding Path, Ways, Stairs, Along a Way | Examples/ | No | No | Works (example) |

### Props

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Lamp | Fair Weather's halo lamp with a real light | Props/Lamp | No (TownGrammar lamp) | No (TownGrammar lamp) | Works |
| Bench | Bench | Props/Bench | No | No | Works |
| Bin | Bin | Props/Bin | No | No | Works (unused even in the scene) |
| Cafe Table | Table and chairs | Props/Cafe Table | No | No | Works |
| Canopy | Curving planted canopy | Props/Canopy | No | No | Works (unused even in the scene) |
| Fingerpost | Trail sign | Props/Fingerpost | No | No | Works (unused even in the scene) |
| Hedge | Clipped hedge | Props/Hedge | No | No | Works |
| Kiosk | Kiosk pod | Props/Kiosk | No | No | Works (unused even in the scene) |
| Picnic Table | Picnic table | Props/Picnic Table | No | No | Works (unused even in the scene) |
| Planter | Planter | Props/Planter | No | No | Works (inside city graphs) |
| Rowboat | Rowing boat | Props/Rowboat | No | No | Works (inside water graphs) |
| Sailboat | Sailing boat | Props/Sailboat | No | No | Works |
| Shuttle Stop | Shelter for the shuttles | Props/Shuttle Stop | No | No | Works |
| Fence (example) | Posts and rails along a curve, Fence Post group | Examples/Fence, Groups/Fence Post | No | No | Works (example) |
| Terraced Lamps (example) | Wooden lamp posts with real lights round a tower | Examples/Terraced Lamps | No | No | Works (example) |
| Wind Turbine | Turbine whose rotor turns | City/Wind Turbine | No | No | Works |
| Fountain Plaza | Fountain, paving, blossom trees and lamps at a city's heart | City/Fountain Plaza | No | No | Works |

### Landmarks

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Weather Mast | 22 m guyed lattice mast, instruments, red beacon | Landmarks/Weather Mast | No (posts off; `LandmarkPosts` is C#) | No | Works (GeometryLandmarkTests) |
| Seed Station | Glass seed dome, silos, racks (parts Greenhouse Dome, Seed Silo, Seed Racks) | Landmarks/Seed Station | No | No | Works |
| Solar Flower Array | Three sunflower heads open to the south (part Sunflower Head) | Landmarks/Solar Flower Array | No | No | Works |
| Landing Pad | Deck, lights, colliders, path stub | Landmarks/Landing Pad, Resources/HumbleAbode/Landing Pad | **Yes**: every settlement's pad (baked kit) | No | Works |
| Elevator Base | An early stand-in for the elevator's foot | Landscape/Graphs/Elevator Base | No | No | **Stub** (no code makes it; HA has the real elevator) |
| Stewardship Post (example) | Mast and seed station in a clearing | Examples/Stewardship Post | No | No | Works (example) |

### Ruins

| Element | What it is | Graph or asset | HA today | FW today | State |
|---|---|---|---|---|---|
| Ruin Site | Foundations, tower stumps (hero), colonnade, long walls, rubble round a point | Landmarks/Ruin Site | No | No | Works |
| Ruins (region body) | The same as a For Each Region body | Landmarks/Ruins | No | No | Works |
| Ruin pieces | Ruin Foundation, Tower Stump, Colonnade | Landmarks/ | No | No | Works |
| Landscape Ruin | A house's broken foundation walls | Landscape/Graphs/Ruin | No | No | **Stub** (unused; same as Ruin Foundation) |
| Ruin Wall (node and examples) | Broken mossed walls on any curve, rubble points; Ruined Wall, Ruins, Ruin and Walkways examples | Node Town/Ruin Wall, Examples/ | No | No | Works |
| Viaduct | Harrowmere Viaduct over a sea inlet | Resources/HumbleAbode/Ruins/Viaduct | **Yes** (streamed) | No | Works (awaiting Majeric's look) |
| Sea Lighthouse | Cape Stillwater Light | .../Sea Lighthouse | **Yes** | No | Works (look) |
| Launch Gantry | Larkmoor Gantry | .../Launch Gantry | **Yes** | No | Works (look) |
| Arcology Frame | Fernhallow Dome | .../Arcology Frame | **Yes** | No | Works (look) |
| Hill Castle | Wrenscar Castle | .../Hill Castle | **Yes** | No | Works (look) |
| Step Pyramid | Greenmantle Pyramid | .../Step Pyramid | **Yes** | No | Works (look; its "jungle" is overgrowth) |
| Mountain Temple | Snowcairn Temple | .../Mountain Temple | **Yes** | No | Works (look) |

All structures on Humble Abode share an open bug: they're lit at night (`bug-structures-lit-at-night`). It will
apply to everything placed below.

## 2. Placement map

Humble Abode's land use has 2,000 regions: 105 grassland, 71 scrub, 210 forest, 276 mountain, 40 tundra, 161 ice,
23 beach, 11 marsh, 21 lakes, 18 meadow, 15 orchard, 17 ruins, plus the places: 3 villages, 4 towns, 3 cities and 5
posts. The posts are 2 seed stations (Wren Post, Marten Lookout), 1 solar array (Rowan Watch) and 2 weather masts
(Alder Station, Sedge Station). Climate bands: Tropical, Warm, Temperate, Boreal, Polar.

Fair Weather's zones: City (the canal-side band between the skywalk legs and the wall side, station squares, the
needle plazas, the promenade), Suburb (avenues and closes), Rural, Farmland, Lake, Mountain, Parkland, Forest
(the weekend woods). Its brief: white curved terraced buildings, planting everywhere, blue glass, cyan only for
transit, paths and no roads.

Hooks: **Plan** = planned graph (RuinStreamer route), **Kit** = baked kit on a settlement lot or Fair Weather prop,
**Proto** = plant prototype. **FW layer** = a new layer at the end of a Fair Weather node, or one with its own seeded
stream, so earlier output regenerates byte for byte.

### Humble Abode

| Element(s) | Where | Hook |
|---|---|---|
| Weather Mast, Seed Station, Solar Flower Array, Villa (the post's house), Landing Pad | The 5 posts, each with its own kit (masts at Alder and Sedge, seed stations at Wren and Marten, solar flowers at Rowan) and a pad; the mast or the dome is the hero | Plan: a Post graph per kind (the Stewardship place graph's arrangement on a Ground input) |
| Earth House and village garden props | The 3 villages (Ploverley tropical, Thistlecombe and Quillcombe temperate) in place of the grammar's villas, farmhouses and terraces; the glasshouse dome stays the hero | Kit (13 x 10 m plot) |
| Town Hall, Shop House, Corner House, Town Terrace, Market Stall, Square Pergola, Cafe Table, Fountain | The 4 towns: town houses on the main streets, the town hall on the square (in place of the grammar's civic hall), stalls and pergolas round the square; the Spire stays the hero | Kit |
| Disc Tower, Glass Tower, Terraced Tower, Mid-Rise, Crescent, Needle, Dome, Terrace Row | City cores and districts (Ambersound, Orielholm, Sorrelcombe), form by form in place of the grammar's | Kit |
| Villa, Farmhouse, Greenhouse | Suburb regions (33) | Kit |
| Tower crowns, Roof Solar Array, Roof Cafe, Roof Planting, Facade Vines | Tops and faces of city towers and mid-rises (roof spots from the buildings' Roof outputs) | Kit (baked with the building) |
| Fountain Plaza | Each city core's square, in place of the grammar's fountain | Kit |
| Blossom trees | Cities' street trees, warm and temperate | Proto |
| Tram Track, Tram, Tram Stop | A ring through each city's districts, a way of its own | Kit plus a mover parented to the planet (the tram moves by Scene Time) |
| Cycle Lane, Skywalk (both kinds) | Cities: lanes beside the main ways; glass skywalks between core towers; raised skywalks with stairs over the tram ring | Kit |
| Shuttle Stop, Bench, Bin, Planter, Kiosk, Canopy, Hedge, Lamp | Settlement streets and squares, in place of the grammar's props (the lamp keeps its real light) | Kit |
| Pavilion, Playground, Sculpture, Shelter, Sports Stand, Goal | City parks (6): a pitch with goals and a stand in each | Kit |
| Civic Hall, School, Lab | Town centres and city districts | Kit |
| Wind Turbine | The high ground 250-350 m round each city, 5 each, turning | Plan |
| Farmland (crops, Barn, Greenhouse, Silo, Shed, Farmhouse), Hedgerow | Meadow regions next to towns and cities, warm and temperate (the old farmland, now tended): crop rows, a farmstead per field, hedgerows on the field edges | Proto (crops), Plan (farmsteads, hedgerows) |
| Orchard and the Fruit Tree | The 15 orchard regions: rows, nothing missing, mown grass; oranges and lemons tropical and warm (12 regions), apples and plums temperate and boreal (3) | Proto, drawn in rows by the wild |
| Meadow (flowers), Flower and Tuft kits | Meadow regions and city parks, as the wild's ground plants | Proto |
| Boathouse, Jetty, Rowboat, Moored Boats, Sailboat | Lakes (21: 13 boreal) and sheltered coast near settlements: a boathouse and jetty each, boats moored and out on the water | Plan |
| Island | One lake per band, the lake's hero | Plan |
| Waterfall | Where a lake's shore meets steep ground | Plan |
| Marsh Boardwalk, Reeds | Marsh regions (11), a loop out from the nearest place | Plan |
| Shore Pebbles | Lake shores near boathouses | Plan |
| Forest's elder oaks | Each big forest's two oldest trees, giant and in clearings: the forest's hero | Plan (the wild map knows the ages) |
| Observatory, Lookout, Summit Hut | Mountains: an observatory on the highest gentle ground of each big range, lookouts on spurs, huts near summits | Plan |
| Mountain, Scrub, Beach, Tundra, Ice extras: Log (driftwood), Rock kit, Wild ground props (Fern, Stump, Mossy Log, Mossy Rock, Tussock, Rock, Reeds) | The wild's own ground cover in those bands (the wild, not settlements, may keep logs and moss) | Proto, added to `WildCatalogue` |
| Tree species (15) | Wherever the wild lacks a look of its own: Jacaranda and Palm tropical, Umbrella Pine and Cypress warm, Poplar along rivers and lakes, Willow on marshes; Oak, Beech and Birch in settlement gardens | Proto |
| Ruin Site, Ruins, ruin pieces, Ruin Wall | The 17 land-use ruin regions (4 tropical, 2 warm, 6 temperate, 5 boreal), kept tended | Plan |
| Trails, Way, Stairs, Fingerpost, Picnic Table | Paths between settlements, posts and ruins; fingerposts at their ends, picnic tables at viewpoints | Plan (needs a route planner over the heights) |

### Fair Weather

| Element(s) | Where | Hook |
|---|---|---|
| Blossom trees, Fruit Tree | The species they already stand for (city blossom, orchard apples), with the prototype swapped: the draws stay the same, only the prototype index changes | Proto |
| Tree species, wild trees, bushes | Parkland specimen trees (Jacaranda, Umbrella Pine, Copper Beech), garden shrubs (Lavender, Hazel, Holly) in suburbs | Proto, FW layer (ecology) |
| Crops | Farmland's crop strips (today the terrain shader draws them): real plants in the rows | Proto, FW layer |
| Fountain Plaza | Each city's needle plaza | Kit, FW layer (props) |
| Roof Solar Array, Roof Cafe, Facade Vines | City mid-rises and terraced towers | Kit, FW layer |
| Marsh Boardwalk, Shore Pebbles | Lake margins (wetland meadow) and lake loops | Kit, FW layer |
| Tram, Tram Track, Tram Stop | Only if Majeric wants a ground tram along the city promenades; the monorail is the ring's transit | Question |

Not on Fair Weather: Wind Turbine (no wind in the ring), Cycle Lane (red is off the palette), Earth House and the town
style (the ring is white), ruins, posts, the biome graphs.

### Duplicates, and which to keep

| Duplicate | Keep |
|---|---|
| Biome graphs' scatter versus `WildScatter` and the wild map | The wild map (planet-wide, budgeted, Kerr-baked); take only the biome graphs' heroes and features |
| Painted biome ground versus each space's own terrain shader | Each space's own |
| GN buildings (Landscape Villa, Crescent, Terraced Tower, Needle, Dome; the Homes and Civic graphs) versus `TownGrammar` | GN in the long run (Majeric's mandate). Now: GN where it brings a new look (villages, towns), then cities form by form. Fair Weather keeps `TownGrammar` until its generator becomes graphs (`td-fw-generator`) |
| GN props versus `TownGrammar` props | HA settlements switch to GN with the building kits; Fair Weather keeps its own |
| Landmark kits versus `LandmarkPosts` (C#, off) | GN; retire `LandmarkPosts` |
| Ruin Site and pieces versus `LandmarkRuins` (C#, off) | GN; retire `LandmarkRuins` |
| Landscape Ruin versus Ruin Foundation | Ruin Foundation |
| Barn and Greenhouse kits versus the Homes ones | Homes |
| Conifer, Broadleaf and Fruit Tree kits versus the tree species | Species |
| Reeds kit versus Wild/Reeds | Wild/Reeds |
| Waterfall, Jetty, Moored Boats, Island, Hedgerow versus Fair Weather's falls, jetties, moored boats, terrain islands, hedgerow trees | Fair Weather's own on the ring; GN on Humble Abode |
| Landing Pad versus Fair Weather's pads | Fair Weather's (LandingPadMarker, physics tests) |
| Raised skywalk versus glass skywalk versus Fair Weather's skywalks | Both GN kinds on HA (long raised walks; tower-to-tower bridges); Fair Weather's own on the ring |
| Landscape Village's great oak versus the village's glasshouse dome | The dome (one hero); the elder oaks go to the forests instead |
| Village, Town, City, District layout graphs versus `SettlementLayout` | `SettlementLayout` (planned, pads, planet-aware); the graphs' buildings come in as kits |
| `WildGraph` versus the wild map | The wild map; keep `WildGraph` as tests |
| `PilotTown` (off) | Retire: the settlements replace it |
| House, Tower, Elevator Base | Delete (stale, nothing makes them) |

### Tended, not overgrown

Use these only with tended settings, or not at all:

- Garden Gone Wild: needs a tended version, or retire it.
- Worn Paving: clean slabs only.
- The Abandoned Town and Lane examples: lawns gone to meadow, mossy slabs.
- The Orchard graph's missing trees.
- The Meadow graph is written as "old fields gone to meadow"; read it as a sown wildflower meadow.
- Mossy Log and Stump: the wild only, never in settlements.
- The ruins' ivy and moss, and the pyramid's jungle: a question for Majeric.

The other agent's overgrowth pass (gardens, edge woods) covers the settlements themselves.

## 3. Order of work

Each step is small, visible and on its own. Every placed thing needs clear rectangles in its plan, so the wild keeps
off it. The bake order then grows by one: sites, land use, settlements, pad, ruins, **new plans**, wild map. Bake
surface runs it.

1. **The five posts.** Each kit with its house and pad, planned at the land-use post sites and streamed like the
   ruins. Nothing is built at the posts today, so nothing can break. Files: a new
   `Assets/Scripts/Game/GeometryNodes/Editor/LandmarkGraphs.Posts.cs` (one graph per kind on a Ground input, saved
   beside the ruins in `Assets/Resources/HumbleAbode/Ruins/`), `Assets/Scripts/Game/HumbleAbode/Editor/RuinPlanBaker.cs`
   (a `PlanPost`), `Assets/Scripts/Game/HumbleAbode/RuinPlans.cs` (names),
   `Assets/Scripts/Game/Debug/TestSites.cs` (`post-<name>`). Then Bake surface. Test: Geometry Nodes unit tests for
   the post graphs.
2. **Earthen villages.** First the kit baker: generalise `LandingPadBaker` and `LandingPadKit` into a building kit
   (any For Each Region body baked on its flat design plot for a few seeds, near and far levels, box colliders,
   lamps, plant points). Then the villages use the Earth House. Files: new `HumbleAbode/BuildingKit.cs`,
   `HumbleAbode/Editor/BuildingKitBaker.cs`, `HumbleAbode/SettlementLayout.cs` (`VillageHouse`),
   `HumbleAbode/SettlementBuild.cs` (place a kit where it calls the grammar), `HumbleAbode/SettlementStreamer.cs` (the
   kits' material slots, the ones the ruins already use), `Assets/Resources/HumbleAbode/Buildings/`. Start only
   after the overgrowth agent is done with the settlement files.
3. **Town style.** The town graphs on the 4 towns' main streets and square (town hall, stalls, pergolas, café
   tables). Files: `SettlementLayout.cs` (`TownBuilding`, `Centre`), the baker's list. Run the Tansyport pad tests
   only if the pad moves.
4. **City extras.** The fountain plaza on each core square, blossom street trees, then wind turbines on the heights
   (planned), then the tram ring and its stops. Files: `SettlementLayout.cs` (`CityCore`, `CityDistrict`, a ring
   way), `SettlementBuild.cs`, a turbine plan in `RuinPlanBaker.cs`, `TreePrototypeBaker.cs` (blossoms). The tram's
   motion needs a mover parented to the planet (see the `frames-and-origin` skill).
5. **Water.** Boathouses, jetties, boats, an island, waterfalls, boardwalks and pebbles at lakes and coasts near
   places. Files: a water planner beside `RuinPlanBaker.cs`, graphs wrapping the Water ones on a Ground input,
   `TestSites.cs`.
6. **Orchards and farms.** Fruit trees and crops baked as prototypes, drawn in rows in the orchard and meadow
   regions; farmsteads and hedgerows planned. Files: `TreePrototypeBaker.cs` (or a crop baker),
   `HumbleAbode/Editor/WildMapBaker.cs` (rows, no wild trees there), `HumbleAbode/WildScatter.cs` (`Land` for
   Orchard and Meadow), `HumbleAbode/WildCatalogue.cs`, a farm planner.
7. **Heroes of the wild.** The forests' elder oaks, mountain observatories, lookouts and huts. Files: the planner,
   `WildMapBaker.cs` (the clearings).
8. **Ruin sites** in the 17 ruin regions, tended. Files: `RuinPlanBaker.cs`, `TestSites.cs`.
9. **Trails** between places, with fingerposts and picnic tables. Needs a route planner over the heights and ground
   for the decks (holes or patches): the largest step.
10. **Fair Weather,** in new layers only: 10a swap the blossom and fruit prototypes; 10b a props layer at the end
    of `Props.Street` (fountain plazas, roof solar and cafés, vines, boardwalks, pebbles); 10c crops and specimen
    trees in a new ecology layer. Files: `FairWeather/Props.cs` (kinds appended), `FairWeather/Editor/Generation/PropNode.cs`,
    `FairWeather/TownGrammar.Props.cs` (build from a kit), `FairWeather/FairWeatherTown.cs`,
    `Editor/Generation/GenerationSettings.cs` (species), the prototype library (append only).
11. **Tidy up** (with Majeric's yes): retire the stubs, `LandmarkPosts`, `LandmarkRuins` and `PilotTown`.

### What's risky

- **Fair Weather's byte-for-byte rule.** Never reorder its layers or add a draw inside one. New work goes in a last
  layer or on its own seeded stream. Prove it: regenerate from `Macro.LandUse`, and only the new layer's output,
  `state.json` and `validation.txt` may change (step 10a: only the swapped species' indices in `trees.bytes`). The
  prototype library is append-only.
- **Budgets.**
  - Humble Abode's wild is about 0.3M triangles standing.
  - A village's meshes are about 0.1M, a town's 0.2-0.3M, a city's 0.6-1.3M.
  - A village's plants already come to 2.6M drawn with shadows (over budget, on the to-do list).
  - GN town buildings may reach 8,000 triangles each (about 44 in Tansyport is 350k), so the far levels must be
    baked. Earth houses are under 4,000.
  - Roof and garden plant points add instanced plants: cap them.
  - Fair Weather: under 1,500 draw calls, 3M triangles and 6 ms for the ring.
- **The wild map's exclusions.** Every new place's clear rectangles go into its plan, and the wild map must be
  rebaked after (`WildScatter.Exclusions` at run time too), or trees grow through it. Orchards and farms replace the
  wild over whole regions (about 480 m across), so the wild map has to know them.
- **Frames.** Everything placed on the planet is parented to it. Moving parts (the tram, the turbines' rotors, the
  solar flowers turning) need Scene Time or a mover in the planet's frame.
- **Materials and night.** The GN kits use three material slots (plain, dappled plants, earth), while settlements
  draw one. Structures on Humble Abode are lit at night today (open bug).
- **Shared files.** The overgrowth agent is in the settlement files now. Steps 2-4 wait for it.
- **Tended.** Keep the overgrown settings out (see the list above).
- **Editor time.** Each bake (kits, plans, wild map) needs the shared editor and its lock. A full surface bake is
  minutes, not seconds.

## Questions for Majeric

1. Villages in the earth style and towns in the town style, in place of today's white city buildings? (Yes or no.)
2. Ruins: weathered moss and ivy allowed, or tended too?
3. A ground tram in Fair Weather's cities, or Humble Abode only?
4. Delete the stale graphs (House, Tower, Elevator Base and the unused kits)?
