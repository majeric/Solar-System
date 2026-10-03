# Fair Weather's generator: its modules and what depends on what

The generator is built in two tiers. The **nodes** are the big steps, run and re-run from the generator window
(Tools > Fair Weather > Generator), each over any part of the ring; a node is stale when anything it reads has
changed. Inside the largest nodes, **layers** are the smaller steps, each in its own file, each naming the layers it
needs before it. Both tiers declare their dependencies in code, and both are checked when they run.

## Nodes (GenGraph; each declares its inputs)

| Level | Node | Reads | Writes |
|---|---|---|---|
| 1 | `Macro.LandUse` (LandUseNode) | the plan | land-use cells, cities, stations, spaceports, lakes, peaks |
| 2 | `Terrain.Height` (TerrainNodes) | land use | the height grid |
| 2 | `Terrain.Fields` | height, land use | slope, water and other fields |
| 3 | `Networks.Routes` (NetworkNode) | land use, height, fields | networks.json, the paving and clearance grids |
| 4 | `Parcels.Plots` (ParcelNode) | land use, networks, height, fields | parcels.json |
| 2 | `Terrain.Surface` | height, fields, networks, plots | the ground's colours |
| 5 | `Buildings.Shapes` (BuildingNode, with TownGrammar) | plots, height, networks | buildings.json, the buildings' plantings and doors |
| 6 | `Ecology.Plants` (EcologyNode) | land use, height, fields, networks, plots, buildings | trees and undergrowth |
| 7 | `Props.Street` (PropNode) | networks, buildings, height | props.json |
| 8 | `Validation.Checks` (ValidationNode) | networks, plots, buildings, height | validation.txt |

## Layers inside the nodes

**Networks** (`NetworkNode.cs` holds the layer table and the shared helpers):

| Layer | Needs | File |
|---|---|---|
| Monorail | none | NetworkBuilder.Transit.cs |
| Stations (notes where the ramps start low) | Monorail | NetworkBuilder.Transit.cs |
| Pads (on the stations' roofs) | Stations | NetworkBuilder.Transit.cs |
| Footbridges | Monorail | NetworkBuilder.Transit.cs |
| BankLines (notes the city blocks and the wild stretches) | Stations | NetworkBuilder.Streets.cs |
| CrossStreets | Stations, BankLines | NetworkBuilder.Streets.cs |
| Closes | BankLines, CrossStreets | NetworkBuilder.Streets.cs |
| FarmTracks | none | NetworkBuilder.Streets.cs |
| Trails (from the nearest way below) | BankLines, CrossStreets, Closes, FarmTracks | NetworkBuilder.Paths.cs |
| Loops | none | NetworkBuilder.Paths.cs |
| Skywalks | Stations, BankLines | NetworkBuilder.Skywalks.cs |
| JoinFeet (every stair and bridge foot joined to the ground's ways) | all the above | NetworkBuilder.Paths.cs |

**Parcels** (`ParcelNode.cs` holds the layer table and plot placing). Each plot goes only where no earlier one
stands, so each layer takes the room the ones before it leave:

| Layer | Needs | File |
|---|---|---|
| Spaceports | none | ParcelBuilder.Places.cs |
| CityLandmarks | Spaceports | ParcelBuilder.Cities.cs |
| Cities | CityLandmarks | ParcelBuilder.Cities.cs |
| Suburbs | Cities | ParcelBuilder.Suburbs.cs |
| Country | Suburbs | ParcelBuilder.Country.cs |
| Recreation | Country | ParcelBuilder.Country.cs |
| Landmarks | Recreation | ParcelBuilder.Places.cs |
| Machinery | Landmarks | ParcelBuilder.Places.cs |

The layers run in the listed order, which is fixed, not sorted from the needs: a node's layers share one random
stream, so reordering them would change the whole layout. A layer whose needs haven't run stops the build with an
error naming them.

**The building grammar** (`TownGrammar.cs` holds the colours, the shape helpers, floors, rims, terraces and
planting; `Build` picks a form):

| Family | File |
|---|---|
| Towers: terraced, disc and glass towers, crowns, the needle, domes | TownGrammar.Towers.cs |
| Homes: curved blocks and crescents, villas, terrace rows, farmhouses | TownGrammar.Homes.cs |
| Country: barns, sheds and huts, boathouses, silos, greenhouses, hangars, depots | TownGrammar.Country.cs |
| Civic and parks: pavilions, shelters, fountains, civic halls, schools, stands, sculptures, lookouts, observatories, labs | TownGrammar.Civic.cs |
| The machine beneath: hatches, processors, vents, transit entrances, pylons, monitors, playgrounds | TownGrammar.Machine.cs |
| Street furniture and water: lamps, benches, boats, falls | TownGrammar.Props.cs |
| Skywalk links and their landings | TownGrammar.Links.cs |

## Still to split

- `LandUseNode.cs` (about 1,000 lines) and `EcologyNode.cs` (about 900: one long Run with local functions) are the
  next candidates for the same treatment.
- The same structure is meant to carry over to Humble Abode's decoration pass (to-do 6), with the ring's
  coordinates swapped for a sphere's.
