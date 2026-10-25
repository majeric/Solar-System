# World kit: what exists, what's missing

The catalogue is `Assets/Scripts/Game/World/Kit/KitCatalogue.cs` (namespace `World`). It holds 242 pieces,
each with its source, path, rough size, inputs, bands, biomes, provinces and farm uses. Query it with
`KitCatalogue.Dwellings(KitProvinces.Dryfield)`, `Trees(KitBiomes.Conifer)`, `Trees(ClimateBand.Boreal)`,
`FarmBuildings(KitUses.SeedBank)`, `Crops(KitUses.Arable)`, `Heroes(p)`, `Find("Barn")`. This page lists the gaps.
Written 2026-10-22 for Majeric's world builder (`docs/world-builder.html`).

## Counts

| Category | Pieces | | Category | Pieces |
|---|---|---|---|---|
| Dwelling | 16 | | Boundary | 9 |
| Civic / hero | 13 | | Street prop | 19 |
| Shop | 5 | | Tree | 40 (15 graph species, 11 wild species, 8 CC0 prototypes, 3 kits, 2 blossoms, park tree) |
| Farm building | 11 | | Shrub | 17 |
| Industry | 3 (code only) | | Crop | 8 |
| Energy | 5 | | Ground cover | 16 |
| Transit | 11 | | Part | 26 |
| Water feature | 11 | | Ruin | 13 |
| Place / biome graph | 19 | | **Total** | **242** |

## Where things come from

| Source | Where | Note |
|---|---|---|
| Saved graphs | `Assets/GeometryNodes/{Buildings,City,Landmarks,Props,Wild,Water,Village,Trees,Bushes,Landscape/Graphs}` | Most of the kit |
| Built in memory | `BoundaryGraphs` (walls, gates, Hedge Run), `BuildingGraphs` (six envelopes from a `BuildingBrief`) | No saved assets yet |
| Wild prototypes | `WildTreeGraphs` → `WildTree_*`, `BushGraphs` → `WildBush_*`, plus the CC0 pack's trees | Instance library |
| Code only | `FairWeather.TownGrammar`: Hangar, Depot, Processor, Vent, Transit Entrance, Pylon, Monitor, Hatch | Not graphs yet |
| Duplicates | `HumbleAbode.LandmarkPosts` builds the weather mast, seed station and solar array in C# | Graphs are the same pieces |
| Orphans | `Landscape/Graphs/Tower`, `House`, `Elevator Base` | No builder in code, probably stale |

## Gaps by province

What each lineage needs that the kit lacks. "Have" lists the closest pieces already in the kit.

| Province | Have | Missing |
|---|---|---|
| Dryfield (courtyard, wind-catcher, earth vault) | Earth House, Shop House, Corner House, Town Hall, Arcade, Earth Storey, Wind Tower (small beehive), Shade Sail, Pergola, cob walls, olive, cypress, umbrella pine, palm | **Courtyard house** (rooms round an open court), **Yazd wind-catcher** (a tall square badgir; the current Wind Tower is a small beehive), **Nubian/Fathy earth vault and dome house**, solar pergola over a court, date palm (Palm is a coconut-ish stand-in), flat-roof terrace house |
| Saltmere (canal house, lagoon, stilts) | Town Terrace, Terrace Row, Boathouse, Jetty, Moored Boats, boats, Marsh Boardwalk, Lookout, Sea Lighthouse (ruin) | **Tall narrow gabled canal house**, **stilt house on piers**, **working lighthouse**, quay wall and canal edge, harbour mole, salt pans, footbridge over a canal, fish market hall |
| Thwaite (Bali, Toraja saddle roof, bamboo) | Pavilion, Shelter, Square Pergola, Timber Balcony, Terraced Tower, palm, kapok, jacaranda, Tropical Understorey, Step Pyramid and Mountain Temple (ruins) | **Saddle roof house** (Toraja tongkonan, Minangkabau), **bamboo frame building**, **bamboo** itself (no plant), **rice paddy terraces**, rice barn on stilts, open-sided bale pavilion, tea bushes, temple gate |
| Carrowmoor (alpine, turf roof, hill town) | Field Wall, Gate, Field Gate, Hedge Run, Hedgerow, Summit Hut, Barn, Envelope Block with pitch, Bell Tower, Hill Castle (ruin), oak, beech, larch, pine, gorse, heather | **Turf (green) pitched roof**, **stone-based chalet**, hill-town stacked houses on a slope, sheepfold (stone pen), stone byre, switchback lane retaining walls, chapel or campanile on a crest |
| Appleforth (Garden City, Japanese timber) | Villa, Farmhouse, Crescent, Terrace Row, City (radial spokes), Civic Hall, School, Pavilion, Fountain Plaza, blossom trees, fruit tree, maple, hedges, Planter | **Low timber-and-glass house with deep eaves and engawa veranda**, timber gate (torii-like) and roofed garden wall, tea house, cottage pair (Garden City semi-detached), cherry (pink Blossom Tree is close), clipped topiary |
| Wintermarch (domes, long halls, glasshouses) | Greenhouse Dome, Seed Station, Seed Silo, Lab, Observatory, Weather Mast, Dome (hero), Envelope Hall, Greenhouse, Summit Hut, spruce, blue spruce, krummholz, larch | **Habitable dome house** (the Dome is a hero form, not a home), **long insulated hall** (turf-walled or clad; the Hall envelope is a start), **geothermal glasshouse with steam vents**, **research station module** (to replace villages), Sámi lavvu or goahti, snow-shed walkway between buildings, geothermal plant |
| Fair Weather | Almost all the white, curved kit (towers, mid-rise, crescents, civic, kiosk, canopy, tram) | Per-region lineages are not designed yet; the code-only TownGrammar pieces have no graphs |

## Gaps by farm and industry type

| Type | Have | Missing |
|---|---|---|
| Allotments | Raised Bed, Water Barrel, Shed, Greenhouse, Garden Wall, Gate, Kale, Tomato, Pumpkin, Greens | Allotment plot layout (beds in a grid), cold frame, compost bay |
| Arable (wheat, barley) | Barn, Silo, Farmhouse, Field Barn, Field Wall, Field Gate, Hedgerow, Hedge Run, Wheat (tuft), Sunflower, Lavender Rows | Barley, grain store, threshing floor, haystack, strip fields |
| Paddy | none | Paddy terrace graph, rice plant, water channel, rice barn |
| Tea | none | Tea bush rows on contours, drying house |
| Orchard | Fruit Tree (apples, oranges, lemons, plums), Blossom Trees, Barn, Shed | Espalier rows, cider/fruit store |
| Vineyard | none | Vine rows on trellis, winery |
| Olive grove | Olive (wild), Barn | Olive press house, terraced grove walls |
| Date palms | Palm (stand-in) | Date palm species |
| Coppice and forestry | Hazel, Birch, Willow, Poplar, Stump, Shed | Coppice stools as cut stems, log stack, charcoal stack |
| Bamboo | none | Bamboo plant, grove |
| Sheepfold | Field Wall, Field Gate, Envelope Shelter, Summit Hut, Heather, Tussock | Sheepfold pen, sheep (animals), shearing shed |
| Dairy | Barn, Silo, Farmhouse, Fence Post, Field Gate | Byre/milking parlour, cattle, water trough |
| Fish ponds and aquaculture | Jetty, Marsh Boardwalk, Boathouse, Rowboat, Reeds | Fish pond with sluice, net pens |
| Kelp lines | Rowboat, Jetty, Moored Boats | Kelp lines and buoys, drying racks |
| Glasshouses and vertical farms | Greenhouse, Greenhouse Dome, Field Greenhouse, Envelope Vault (glazed) | Vertical farm tower, geothermal heated glasshouse |
| Solar flower fields | Solar Flower Array, Sunflower Head, Roof Solar Array, Solar Panel | Inverter/battery building (only a cabinet in the array) |
| Wind farms | Wind Turbine | Small village turbine, substation |
| Small hydro | Waterfall (the site) | Turbine house, weir, mill leat, water wheel |
| Quarries | Rock | Quarry face and benches, stone cutting shed, spoil heap |
| Brick and tile works | none | Kiln, drying sheds, clay pit |
| Salt pans | none | Salt pan grid, salt heaps, windpump |
| Timber yards | Barn, Envelope Vault, Stump, Mossy Log | Sawmill, log stacks, drying shed |
| Rail depot | Tram, Tram Track, Tram Stop, Envelope Hall, Depot and Hangar (code only) | Railway track and train for land lines, station building, engine shed, signal, bridge, glass sea tunnel portal |
| Research campus | Lab, Weather Mast, Observatory, Seed Station, Monitor (code) | Antenna array, campus layout |
| Observatory on a peak | Observatory, Lookout, Summit Hut | Larger telescope dome, radio dish |
| Monastery or retreat | Mountain Temple (ruin only) | A lived-in monastery, cloister, retreat cabins |
| Seed bank | Seed Station, Seed Silo, Seed Racks, Greenhouse Dome | Vault entrance into a hillside |
| Festival ground | Sports Stand, Goal, Pavilion, Market Stall, Kiosk, Canopy, Playground, Shelter, Picnic Table | Stage or bandstand, festival tents, maypole/lantern posts |

## Also missing everywhere

- **Railways**: no rail track, train, station, bridge or tunnel mouth for land lines (the tram is the only rail).
- **Animals**: no livestock at all.
- **Street trees and boundaries in each province's style**: one lamp, one bench and one hedge serve every province.
- **Roof variety**: planted flat, barrel vault, Town Roof and a pitched option in the envelopes; no turf, saddle,
  tiled hip or dome-house roofs.

## Contact sheets

`World.Editor.KitSheet.Shoot(dir, plants, start, count)` renders the catalogue's graphs one tile each without saving
anything (92 structures, 66 plants; about a minute of editor time in chunks of 12). Code-built pieces, CC0
prototypes, envelopes, parts, places and the streamed ruins are left out. Graphs that need a curve or points
(Landscape Skywalk, Shore Pebbles, Lavender Clumps, Garden Gone Wild) come out empty, and the unit kits show in their
default bright green because their placer sets the colour.
