# Geometry Nodes: Heliopause's nodes

The node types Heliopause adds to the Geometry Nodes package (assembly Heliopause.GeometryNodes, registered by its own module): what each does, its ports and its settings. The package's own nodes are in the [node reference](reference.md); start with the [guide](README.md).

25 node types in 4 groups. **Generated from the code; don't edit by hand.** Regenerate with Tools > Geometry Nodes > Write Node Reference in the editor, or `python tools/geonodes-reference.py` from the shell (no editor needed). The descriptions are the `///` comments above the node classes.

The key (the menu path) is what `GraphBuilder.Node("Mesh/Cube")` takes and what a graph asset saves. Every input except geometry is a **field**: a constant, or a value per element when linked to a field node such as Position. Port names are case-sensitive: GraphBuilder refuses one a node doesn't have and lists those it has.

## Groups

- [Building](#building): Barrel Vault, Crown, Doors, Floors, Footprint, Foundation, Inset Sweep, Plant Rim, Plot Frame, Prism, Roof Garden, Row Units, Settle on Ground
- [Region](#region): Land Use
- [Terrain](#terrain): Biome At, Biome Cells, Kerr Seeding, Planet Cells, Wild Plants
- [Town](#town): Along Way, Plots Along Way, Ruin Wall, Stairs, Way, Worn Paving

## Building

### Barrel Vault

Key: `Building/Barrel Vault` · Source: [BarrelVaultNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/BarrelVaultNode.cs)

The grammar's barrel vault (TownGrammar.Vault: barns, sheds, huts, greenhouses, hangars): a half-ellipse spanning Width across x, rising Rise above Bottom, run along z for Length, centred on the origin, so its ends face the front (+z) and back. The shell has an inside as well, so it reads through glass and open ends; closed ends are fans in End Color. Ribs: slim strips standing just proud along each segment's edge and across the vault every Rib Spacing (the greenhouses' white frame).

| Input | Kind | Default |
|---|---|---|
| Width | Float | 8 |
| Length | Float | 12 |
| Rise | Float | 3 |
| Bottom | Float | 0 |
| Segments | Int | 12 |
| Shell Color | Color | (0.97, 0.97, 0.96) |
| Ends | Bool | true |
| End Color | Color | (0.97, 0.97, 0.96) |
| Ribs | Bool | false |
| Rib Color | Color | (0.97, 0.97, 0.96) |
| Rib Spacing | Float | 2.5 |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Top | Float |

### Crown

Key: `Building/Crown` · Source: [CrownNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/CrownNode.cs)

The grammar's three tower crowns (TownGrammar.Crown) on each roof outline: Disc, a sweeping cantilevered disc on a glass drum with a planted terrace on top; Planted, a planted terrace with a ring of posts carrying a pergola ring; Rings, three turning rings stepping in, their ledges planted, and a slender cyan spire.

| Input | Kind | Default |
|---|---|---|
| Roof | Geometry |  |
| Seed | Int | 0 |
| Color | Color | (0.97, 0.97, 0.96) |
| Glass Color | Color | (0.2, 0.42, 0.68) |
| Ring Glass Color | Color | (0.13, 0.27, 0.45) |
| Railing Color | Color | (0.38, 0.62, 0.86) |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Plants | Geometry |
| Top | Float |

| Setting | Options | Default |
|---|---|---|
| Kind | Disc, Planted, Rings | Disc |

### Doors

Key: `Building/Doors` · Source: [DoorsNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/DoorsNode.cs)

The grammar's doors (TownGrammar.Door): a dark glass door under a white frame and a small canopy, standing Offset out from each footprint outline (clear of the slab rim). Front: one door at the outline's point furthest towards Front. Along Front: a door every Spacing along the runs of the outline that face Front (shops 12 m, city 18 m, houses 8 m). With Face Towards connected (curves: the paths), Front is the way from each footprint's middle to the nearest of them. Doors outputs a point at each door's foot, facing out, for paths to run to. Stoop: on falling ground a stone step under each threshold, from the wall out past the door and down into the ground (read as Foundation reads it: the Ground mesh, else the scene's colliders), so no door hangs in the air. Only for doors built where they stand: a building made at the origin and moved after would read the ground at the origin.

| Input | Kind | Default |
|---|---|---|
| Footprint | Geometry |  |
| Base Height | Float | 0 |
| Front | Vector | (0, 0, 1) |
| Face Towards | Geometry |  |
| Width | Float | 1.8 |
| Height | Float | 2.8 |
| Spacing | Float | 12 |
| Offset | Float | 0.4 |
| Frame Color | Color | (0.97, 0.97, 0.96) |
| Glass Color | Color | (0.13, 0.27, 0.45) |
| Stoop | Bool | false |
| Ground | Geometry |  |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Doors | Geometry |

| Setting | Options | Default |
|---|---|---|
| Mode | Front, Along Front | Front |

### Floors

Key: `Building/Floors` · Source: [FloorsNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/FloorsNode.cs)

The town grammar's floors on each footprint curve: per floor a white bullnose slab rim standing proud, a white spandrel, then a band of glass set in; a roof rim on top. Balconies push the rims out as decks with glass railings. Outputs the roof height and outline (for roof gardens or the next tier) and a selection of the glass. Window Width over zero punches windows into white walls instead (the town's style): white piers between windows of that width, at least Pier Width, under a white Head, the glass set in behind them.

| Input | Kind | Default |
|---|---|---|
| Footprint | Geometry |  |
| Floors | Int | 4 |
| Base Height | Float | 0 |
| Floor Height | Float | 4.2 |
| Slab Depth | Float | 0.5 |
| Proud | Float | 0.3 |
| Spandrel | Float | 0.8 |
| Glass Inset | Float | 0.2 |
| Balconies | Bool | false |
| Window Width | Float | 0 |
| Pier Width | Float | 1.2 |
| Head | Float | 0.6 |
| Slab Color | Color | (0.97, 0.97, 0.96) |
| Glass Color | Color | (0.2, 0.42, 0.68) |
| Railing Color | Color | (0.38, 0.62, 0.86) |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Glass | Bool |
| Top | Float |
| Roof | Geometry |

### Footprint

Key: `Building/Footprint` · Source: [FootprintNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/FootprintNode.cs)

A building's footprint outline, the town grammar's shapes: a cyclic curve on the ground, counter-clockwise, centred, width along x and depth along z (the front is +z). With a Plot connected (a rectangle, such as a region from Plots Along Way) the shape is fitted inside it instead, Plot Margin in from its edges: its width along the plot's longer side, centred on it and at its height.

| Input | Kind | Default |
|---|---|---|
| Width | Float | 20 |
| Depth | Float | 14 |
| Corner Radius | Float | 3 |
| Exponent | Float | 3 |
| Sag | Float | 4 |
| Resolution | Int | 24 |
| Rotation | Float | 0 |
| Plot | Geometry |  |
| Plot Margin | Float | 0.5 |

| Output | Kind |
|---|---|
| Curve | Geometry |

| Setting | Options | Default |
|---|---|---|
| Shape | Rounded Rect, Circle, Superellipse, Capsule, Band | Rounded Rect |

### Foundation

Key: `Building/Foundation` · Source: [FoundationNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/FoundationNode.cs)

Stands a building on uneven ground, the way Fair Weather's generator does: samples the ground under the footprint (its outline, points along its edges and a grid inside), puts the building's base on the highest point and fills a stone plinth from just below the lowest point up to it. The low point is read under the plinth's own outline (Margin out from the footprint), so on a slope its outer edge doesn't float either. The ground is a mesh in the graph (Ground connected) or, with nothing connected, the scene's colliders (a Unity Terrain, a planet), cast along the graph's own down: the renderer's, which on a planet points at its centre.

| Input | Kind | Default |
|---|---|---|
| Footprint | Geometry |  |
| Ground | Geometry |  |
| Spacing | Float | 2 |
| Ray Height | Float | 100 |
| Layer Mask | Int | -1 |
| Margin | Float | 0.4 |
| Below | Float | 0.3 |
| Color | Color | (0.62, 0.6, 0.56) |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Base Height | Float |
| Low | Float |
| Is Hit | Bool |

### Inset Sweep

Key: `Building/Inset Sweep` · Source: [InsetSweepNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/InsetSweepNode.cs)

A profile swept round a footprint, the way a leaning cob wall or a roof's rim is made: each point of the Profile (a curve in XY: x how far in from the outline, y how far up) becomes a ring, the footprint inset by x at its own height plus y, and bands of faces join the rings in order. A band faces out of the footprint where the profile rises, up where it steps in on the level and inwards where it comes down inside, so one profile can run up a wall, over a rim and down into a roof. Inner is the last ring as a curve (a roof to fill).

| Input | Kind | Default |
|---|---|---|
| Footprint | Geometry |  |
| Profile | Geometry |  |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Inner | Geometry |

### Plant Rim

Key: `Building/Plant Rim` · Source: [PlantRimNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/PlantRimNode.cs)

Planting spots round a building (TownGrammar.PlantRim and FootBed): every Spacing along each outline, Inset in from it (negative: out, a bed round the foot), Height above the outline's own height; Big Share of them size 2, the rest 1 (Roof Garden's sizes: 1 a shrub, 2 a big shrub). Front keeps only the stretches facing +z (a terrace's front edge); Door Clear leaves the doorway at the front (+z, x near 0) clear by that much either side.

| Input | Kind | Default |
|---|---|---|
| Outline | Geometry |  |
| Inset | Float | 0.8 |
| Spacing | Float | 4 |
| Height | Float | 0 |
| Big Share | Float | 0.3 |
| Door Clear | Float | 0 |
| Seed | Int | 0 |

| Output | Kind |
|---|---|
| Plants | Geometry |

| Setting | Options | Default |
|---|---|---|
| Side | All, Front | All |

### Plot Frame

Key: `Building/Plot Frame` · Source: [PlotFrameNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/PlotFrameNode.cs)

A plot's frame, for building something at the origin and setting it on the plot: its Centre (at the plot's height), the Rotation that turns +Z to face its front (Y, degrees), and its Width (along the front) and Depth. The front faces the nearest of Face Towards' curves (the paths) when connected, else +Z. Plot: a region's outline (For Each Region's Region) or any footprint curve.

| Input | Kind | Default |
|---|---|---|
| Plot | Geometry |  |
| Face Towards | Geometry |  |

| Output | Kind |
|---|---|
| Centre | Vector |
| Rotation | Vector |
| Width | Float |
| Depth | Float |

### Prism

Key: `Building/Prism` · Source: [PrismNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/PrismNode.cs)

The town grammar's basic mass (TownGrammar.Prism and Rim): each outline curve stood up as walls from Bottom to Bottom + Height above the outline's own height, closed by caps. Inset moves the walls in (negative: out). Bullnose makes the grammar's rounded slab edge instead: three bands, the middle Proud of the outline. Glass is a Prism with a glass colour (alpha 0). Outputs the top height (the first outline's) and the outline at the top, inset as built, for whatever stands on it.

| Input | Kind | Default |
|---|---|---|
| Outline | Geometry |  |
| Bottom | Float | 0 |
| Height | Float | 3 |
| Inset | Float | 0 |
| Proud | Float | 0.3 |
| Wall Color | Color | (0.97, 0.97, 0.96) |
| Cap Top | Bool | true |
| Top Color | Color | (0.97, 0.97, 0.96) |
| Cap Bottom | Bool | true |
| Bottom Color | Color | (0.97, 0.97, 0.96) |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Top | Float |
| Top Outline | Geometry |

| Setting | Options | Default |
|---|---|---|
| Style | Plain, Bullnose | Plain |

### Roof Garden

Key: `Building/Roof Garden` · Source: [RoofGardenNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/RoofGardenNode.cs)

The grammar's roofs (TownGrammar.RoofGarden and Terrace) on each roof outline, at the outline's height (Floors' Roof). Garden: a green tray 0.25 m deep set 0.4 m in, inside its white parapet, with a clipped hedge block in the middle. Terrace: a green tray 0.3 m deep, a glass railing 1.05 m high on the rim's edge, and Plants every Spacing round its edge 1.6 m in (points with a size, 1 or 2, for shrubs and small trees).

| Input | Kind | Default |
|---|---|---|
| Roof | Geometry |  |
| Spacing | Float | 4.2 |
| Seed | Int | 0 |
| Color | Color | (0.97, 0.97, 0.96) |
| Railing Color | Color | (0.38, 0.62, 0.86) |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Plants | Geometry |
| Top | Float |

| Setting | Options | Default |
|---|---|---|
| Style | Garden, Terrace | Garden |

### Row Units

Key: `Building/Row Units` · Source: [RowUnitsNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/RowUnitsNode.cs)

A terrace row's plan (TownGrammar.TerraceRow): Footprint's curved band, Width across x, Depth deep, bowing Sag towards the front (+z), cut across into Units equal houses. Units: one plan face per house (regions for For Each Region), each with "region" (its index) and "floors", drawn between Floors Min and Max from the Seed. Fins: the white fins standing at the joins, Fin Proud past the band front and back, as tall as the house to their right plus Fin Above (the grammar's), from Base Height. Outline: the whole band, for the foundation.

| Input | Kind | Default |
|---|---|---|
| Width | Float | 30 |
| Depth | Float | 10 |
| Sag | Float | 2.5 |
| Units | Int | 5 |
| Floors Min | Int | 2 |
| Floors Max | Int | 4 |
| Seed | Int | 0 |
| Resolution | Int | 4 |
| Base Height | Float | 0 |
| Floor Height | Float | 3.5 |
| Fin Above | Float | 0.8 |
| Fin Thickness | Float | 0.3 |
| Fin Proud | Float | 0.6 |
| Fin Color | Color | (0.97, 0.97, 0.96) |

| Output | Kind |
|---|---|
| Units | Geometry |
| Fins | Geometry |
| Outline | Geometry |

### Settle on Ground

Key: `Building/Settle on Ground` · Source: [SettleOnGroundNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Building/SettleOnGroundNode.cs)

Sets loose pieces (garden props, posts, beds, walls, shrubs) on uneven ground one by one, as Foundation does for a building (to-do gn-foundations-grounded: "quite a bit of floating"). A piece is a run of mesh parts that touch (a barrel's hoops and staves, a bench's legs and seat). Each is moved up or down so its foot sits on the highest ground under it, then its foot's points are pulled down to the ground under each (less Sink), so on a slope a wall or a barrel reaches down on its low side instead of hanging over the ground. The ground is a mesh (Ground) or, with none, the scene's colliders along the graph's down, as Foundation reads it. Pieces with no ground under them stay where they are; box colliders and lamps over a piece move with it. Mode Reach Down never lifts: it only pulls feet down, for pieces fixed to a building (a pergola at its door, a sail tied to its wall) and for a whole building's leftovers (posts, steps, shrubs) after its Foundation; a piece standing on one point (a shrub's ball) is lowered whole instead of drawn into a spike, and a piece whose foot is more than Max Reach over the ground (a roof's planting, an overhang) is left where it is. Instances and points are set one by one by their origin (scattered shrubs in a bed).

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Ground | Geometry |  |
| Ray Height | Float | 100 |
| Layer Mask | Int | -1 |
| Sink | Float | 0.05 |
| Max Reach | Float | 2 |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Mode | Settle, Reach Down | Settle |

## Region

### Land Use

Key: `Region/Land Use` · Source: [LandUseNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Regions/LandUseNode.cs)

Tags regions with land uses by growth through neighbours, the way a settlement spreads: the first use (a city) starts at the region nearest Centre and claims its share of the regions one neighbour at a time; each next use (suburb, farmland...) starts on the edge of everything claimed so far and grows through its own neighbours; the last takes the rest. Each step claims the neighbour nearest Centre, give or take Roughness (0 gives even rings, 1 ragged ones), so each use comes out as one patch wrapped round the ones before, never scattered cells (only the last, the leftovers, can be in pieces). Regions are neighbours when their outlines come within Neighbour Distance (so cells with paths between them still count). Writes the face attribute "use" (the use's place in Uses) and, with Colour on, each use's colour.

| Input | Kind | Default |
|---|---|---|
| Regions | Geometry |  |
| Uses | String | `City, Suburb, Farmland, Forest` |
| Shares | String | `0.15, 0.3, 0.3, 0.25` |
| Centre | Vector | (0, 0, 0) |
| Roughness | Float | 0.5 |
| Neighbour Distance | Float | 0.5 |
| Seed | Int | 0 |

| Output | Kind |
|---|---|
| Regions | Geometry |

| Setting | Options | Default |
|---|---|---|
| Colour | on or off | on |

## Terrain

### Biome At

Key: `Terrain/Biome At` · Source: [BiomeAtNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Terrain/BiomeAtNode.cs)

Which of the landscape's biomes (LandscapeMap) each element stands in, read at its position in the graph's space: Biome (its number) and Is (true where it's one of Biomes, "CityCore" or "Suburb, TownCentre"). For keeping a district's plots to its own ground, or anything else to its part of the map.

| Input | Kind | Default |
|---|---|---|
| Biomes | String | `Forest` |

| Output | Kind |
|---|---|
| Is | Bool |
| Biome | Int |

### Biome Cells

Key: `Terrain/Biome Cells` · Source: [BiomeCellsNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Terrain/BiomeCellsNode.cs)

Candidate points for one or more of the landscape's biomes (LandscapeMap): a grid of Spacing over the map, each jittered within its cell, kept where its biome (LandscapeMap.AtScattered, so plants mingle across borders) is one of Biomes ("Forest", or "Meadow, Orchard"), and set on the ground: the landscape's own terrain tiles when they're loaded (their real surface), else the map's height. Each point carries "normal", "slope" (degrees), "height" (m), "wetness" (0..1), "biome" (its number) and "region" (which Voronoi region of the map), and for fields "crop" (LandscapeMap.Crop) and "rows along x" (1 or 0), for the graph to choose and shape what grows there.

| Input | Kind | Default |
|---|---|---|
| Biomes | String | `Forest` |
| Spacing | Float | 4 |
| Jitter | Float | 0.8 |
| Seed | Int | 0 |

| Output | Kind |
|---|---|
| Points | Geometry |

### Kerr Seeding

Key: `Terrain/Kerr Seeding` · Source: [KerrSeedingNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Terrain/KerrSeedingNode.cs)

Wesley Kerr's forest seeding (2004, written up in 2014; docs/procedural-trees/README.md "Seeding"): the cells are the incoming points (a terrain's vertices, a grid dropped onto the ground, points on a planet). A few trees to start; then rounds: the seed lying on every cell decays, empty cells sprout with a chance equal to the seed lying there, and every tree drops seed on the cells within Seed Radius of it, less towards the edge. Where canopies overlap the seed piles up, so stands fill in from their edges and close over; an isolated stand stays a stand. It stops at Target Cover (of the cells that can grow). Kerr's intuitions: Initial Trees sets how many stands; a small Seed Radius gives tight clumps, a large one a looser wood; a high Seed Strength fills every seeded cell (round blobs); a high Decay gives many small patches. Out come the tree cells as points with "age" (1 for the first trees, falling to 0 for the last round's) and "normal"; jitter them within a cell for a natural look.

| Input | Kind | Default |
|---|---|---|
| Cells | Geometry |  |
| Can Grow | Bool | true |
| Initial Trees | Int | 6 |
| Seed Radius | Float | 3 |
| Seed Strength | Float | 0.15 |
| Decay | Float | 0.2 |
| Target Cover | Float | 0.4 |
| Max Rounds | Int | 200 |
| Seed | Int | 0 |

| Output | Kind |
|---|---|
| Trees | Geometry |
| Cover | Float |
| Rounds | Int |

### Planet Cells

Key: `Terrain/Planet Cells` · Source: [PlanetCellsNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Terrain/PlanetCellsNode.cs)

Cells on a planet's ground round where the graph stands (td-planet-frame): a grid of Spacing over a square of Size about the graph's origin, in its plane (its y the planet's up there), each nudged within its cell by Jitter (so what grows there isn't in rows; the same every time, from Seed) and dropped along the planet's down onto its true ground (PlanetSurface: the planet's own shape, read back for the whole grid at once). Each point carries "normal" (from its neighbours), "up" (the planet's up there), "slope" (degrees between them), "height" (m over the sea; under 0 is sea), "wood" (0..1, the share of woods the wild has there, from the land-use map), "band" (the climate band, drawn across a blended edge) and "wetness" (0..1), all in the graph's space: cells for Kerr Seeding, or anything else that grows on a planet. No planet there, no points.

| Input | Kind | Default |
|---|---|---|
| Size | Float | 160 |
| Spacing | Float | 4 |
| Jitter | Float | 0.8 |
| Seed | Int | 0 |

| Output | Kind |
|---|---|
| Points | Geometry |

### Wild Plants

Key: `Terrain/Wild Plants` · Source: [WildPlantsNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Terrain/WildPlantsNode.cs)

The wild's own plants on a planet's points (Terrain/Planet Cells, Kerr Seeding's trees): for each point the planet's plants of Kind in its climate band (IPlanetGround.Plants: Humble Abode's are its wild's catalogue, Fair Weather's models) that grow in its wetness, height over the sea and slope, one picked by their shares, stood upright along the planet's up, turned at random, sunk by its own sink and sized within its heights by "age" (1 the tallest; a random draw without it). Points with no plant that suits stay bare. With a Cell Area (square metres, each point's share of the ground) the points are thinned to the planet's density for the kind there (IPlanetGround.Density, per hectare): the understorey's cells; without one (0) every point gets a plant: Kerr's trees. Rocks and logs lean with the ground ("normal"). Out come instances named "Wild/&lt;model&gt;".

| Input | Kind | Default |
|---|---|---|
| Points | Geometry |  |
| Kind | String | `Tree` |
| Cell Area | Float | 0 |
| Seed | Int | 0 |

| Output | Kind |
|---|---|
| Instances | Geometry |

## Town

### Along Way

Key: `Town/Along Way` · Source: [AlongWayNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Town/AlongWayNode.cs)

Points beside a way, the way Fair Weather's props are placed (PropNode.Along): every Spacing along each curve, the first half a spacing in, Offset beyond the way's edge, on alternating sides, both, or one; every Nth left out (Skip Every: the hedges' gaps) and any within Clearance of Keep Clear's curves (crossings). Each point faces the way (its rotation's forward points at it, so a model's length lies along the way) and carries its side (-1 left, 1 right) and its count along the curve. Numbers: lamps 0.8 m off every 22 m in a city, 30 in a suburb, 70 on lanes; benches 1.2 m off every 45 m; hedges 1.6 m off every 6.5 m on both sides, every 4th left out. Layer Mask limits which scene colliders count as the ground (the terrain's layer, not trees or buildings).

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Ground | Geometry |  |
| Keep Clear | Geometry |  |
| Width | Float | 3 |
| Height | Float | 8 |
| Spacing | Float | 22 |
| Offset | Float | 0.8 |
| Skip Every | Int | 0 |
| Clearance | Float | 2 |
| Layer Mask | Int | -1 |

| Output | Kind |
|---|---|
| Points | Geometry |
| Side | Int |
| Index | Int |

| Setting | Options | Default |
|---|---|---|
| Mode | Ground, Raised | Ground |
| Sides | Alternate, Both, Left, Right | Alternate |

### Plots Along Way

Key: `Town/Plots Along Way` · Source: [PlotsAlongWayNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Town/PlotsAlongWayNode.cs)

Plots set back from a way, as Humble Abode's settlements fill their lanes (SettlementLayout.FillAlong): walking each curve on one side or both, from a random 2-12 m in, a Length x Depth plot Setback beyond the way's edge, its front facing the way; after each plot a random Gap. A plot is refused, and the walk moves on 5 m, where the ground rises more than Max Rise across it (with a metre round it), where it overlaps a plot already placed, or where any of the ways (these and Keep Clear's) comes within its half width and 1.5 m of it; a way's width is its own where it carries one (a way network's, WayNode.WidthAttribute), else Width. A plot that meets another way first steps back from its own, a metre at a time up to Push Back. Plots come out as regions (plan faces with a "region" id, for For Each Region) at the ground's height at their centres, and as Centres: points facing the way, for Instance on Points. With Area connected (faces in plan), plots must lie wholly inside it (a town's bounds, a settlement's own ground). Layer Mask limits which scene colliders count as the ground (the terrain's layer, so trees and buildings don't read as rising ground).

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Ground | Geometry |  |
| Keep Clear | Geometry |  |
| Area | Geometry |  |
| Width | Float | 4.5 |
| Setback | Float | 3 |
| Length | Float | 10 |
| Depth | Float | 8 |
| Gap Min | Float | 2 |
| Gap Max | Float | 6 |
| Max Rise | Float | 4.5 |
| Push Back | Float | 0 |
| Seed | Int | 0 |
| Layer Mask | Int | -1 |

| Output | Kind |
|---|---|
| Plots | Geometry |
| Centres | Geometry |

| Setting | Options | Default |
|---|---|---|
| Sides | Both, Left, Right | Both |

### Ruin Wall

Key: `Town/Ruin Wall` · Source: [RuinWallNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Town/RuinWallNode.cs)

Humble Abode's ruins (LandmarkRuins) along curves: a broken stone wall in pieces about Piece Length long, each a closed block from 0.5 m under the ground up to a top that wanders between low and Max Height, a piece missing now and then (Gap), the tops mossed. On a footprint's outline it is a building's foundation; on a circle with Tower, a round tower's stump broken off high on one side and low on the other, with a doorway. Rubble: points for fallen blocks, beside the gaps and on a tower's low side. Colliders: a turned box per piece up to its lower end's top, as LandmarkRuins had. Layer Mask limits which scene colliders count as the ground (the terrain's layer, not trees or buildings standing on it).

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Ground | Geometry |  |
| Thickness | Float | 0.8 |
| Max Height | Float | 2 |
| Gap | Float | 0.2 |
| Piece Length | Float | 1.6 |
| Seed | Int | 0 |
| Layer Mask | Int | -1 |
| Colliders | Bool | true |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Rubble | Geometry |

| Setting | Options | Default |
|---|---|---|
| Break | Wandering, Tower | Wandering |

### Stairs

Key: `Town/Stairs` · Source: [StairsNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Town/StairsNode.cs)

Stairs along a curve whose points carry the heights (FairWeatherStructures.Stairs): each segment that rises or falls is a flight of treads Riser high at most (0.18 m), each a closed slab; a level segment is a landing. Concrete stringers 0.12 m thick run up both sides from 0.3 m under the pitch line to 1 m over it, as a handrail wall. Width 2.5 m, as the skywalks' stairs.

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Width | Float | 2.5 |
| Riser | Float | 0.18 |
| Tread Depth | Float | 0.18 |
| Tread Color | Color | (0.84, 0.82, 0.78) |
| Stringer Color | Color | (0.93, 0.92, 0.89) |
| Colliders | Bool | true |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Way

Key: `Town/Way` · Source: [WayNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Town/WayNode.cs)

Fair Weather's ways swept along curves (FairWeatherPaths and FairWeatherStructures' numbers). Ground: a low deck following the ground, 0.1 m proud with a bevel down into it and round ends. Raised: a 0.5 m deck Height above the curve, glass railings with a cap rail, round landings where it turns sharply or where an end meets another of its ways, and piers down to the ground every Pier Spacing, slid up to 4 m to keep Clearance off Keep Clear's ways (off their edges, where they carry a width: WidthAttribute). Union makes the decks and landings one solid and opens the railings wherever another way's walking space crosses them, so a way joining from the side meets an opening, not a wall of glass. Openings: curves at their own heights (a Stairs flight's curve, whose top meets the deck) that open the railings where they arrive, Opening Width wide (0: 0.4 m wider than the way, so the cutter's sides aren't in the railing's outer glass and leave no sliver of cap rail). Layer Mask limits which scene colliders count as the ground (the terrain's layer, so a deck doesn't climb over the trees or buildings standing on it).

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Ground | Geometry |  |
| Keep Clear | Geometry |  |
| Width | Float | 3 |
| Height | Float | 8 |
| Deck Depth | Float | 0.5 |
| Deck Height | Float | 0.1 |
| Bevel | Float | 0.25 |
| Step | Float | 1.5 |
| Railing Height | Float | 1.1 |
| Landing Angle | Float | 45 |
| Pier Spacing | Float | 15 |
| Pier Size | Float | 0.7 |
| Clearance | Float | 2 |
| Deck Color | Color | (0.84, 0.82, 0.78) |
| Railing Color | Color | (0.62, 0.78, 0.86) |
| Structure Color | Color | (0.93, 0.92, 0.89) |
| Colliders | Bool | true |
| Openings | Geometry |  |
| Opening Width | Float | 0 |
| Layer Mask | Int | -1 |

| Output | Kind |
|---|---|
| Mesh | Geometry |

| Setting | Options | Default |
|---|---|---|
| Mode | Ground, Raised | Ground |
| Union | on or off | on |

### Worn Paving

Key: `Town/Worn Paving` · Source: [WornPavingNode.cs](../../Assets/Scripts/Game/GeometryNodes/Nodes/Town/WornPavingNode.cs)

A way paved in slabs and left to the grass, as Humble Abode's abandoned towns are (SettlementBuild.Paving): slabs Slab Length long, split across the width into two strips (three over 4 m), each clean, mossy or gone by noise, the edge strips wearing first; Wear adds to it (0 as the towns, 0.3 long gone). A slab's top stands 0.08 m over the ground, its sides go 0.3 m down into it. Tufts: points where the paving has cracked (a quarter of the slab rows), for grass. Layer Mask limits which scene colliders count as the ground (the terrain's layer, not trees or buildings standing on it).

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Ground | Geometry |  |
| Width | Float | 4 |
| Slab Length | Float | 2 |
| Wear | Float | 0 |
| Seed | Int | 0 |
| Layer Mask | Int | -1 |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Tufts | Geometry |
