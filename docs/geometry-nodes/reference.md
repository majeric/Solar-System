# Geometry Nodes: node reference

Every node type in Heliopause's Geometry Nodes: what it does, its input and output ports (with their kinds and defaults) and its settings, the dropdowns and toggles under a node's title. New to the system? Start with the [guide](README.md).

153 node types in 14 groups. **Generated from the code; don't edit by hand.** Regenerate with Tools > Geometry Nodes > Write Node Reference in the editor, or `python tools/geonodes-reference.py` from the shell (no editor needed). The descriptions are the `///` comments above the node classes.

The key (the menu path) is what `GraphBuilder.Node("Mesh/Cube")` takes and what a graph asset saves. Every input except geometry is a **field**: a constant, or a value per element when linked to a field node such as Position. Port names are case-sensitive: GraphBuilder refuses one a node doesn't have and lists those it has.

## Groups

- [Attribute](#attribute): Capture Attribute, Remove Named Attribute, Store Named Attribute
- [Building](#building): Barrel Vault, Crown, Doors, Floors, Footprint, Foundation, Inset Sweep, Plant Rim, Plot Frame, Prism, Roof Garden, Row Units, Settle on Ground
- [Curve](#curve): Curve Circle, Curve From Points, Curve Intersections, Curve Length, Curve Line, Curve Spiral, Curve to Mesh, Curve to Points, Fill Curve, Fillet Curve, Offset Curve, Points to Curve, Quadratic Bezier, Quadrilateral, Resample Curve, Reverse Curve, Sample Curve, Set Curve Radius, Trim Curve
- [Geometry](#geometry): Anchor, Bounding Box, Box Collider, Capsule Collider, Convex Mesh Collider, Cylinder Collider, Delete Geometry, Join Geometry, Level of Detail, Merge by Distance, Mesh Collider, Named Object, Non-convex Mesh Collider, Point Light, Separate Geometry, Set Position, Sphere Collider, Terrain Collider, Transform, Wheel Collider
- [Group](#group): For Each Region, Get Context, Group Input, Group Output, Node Group, Repeat, Set Context
- [Input](#input): Boolean, Collection Info, Color, Domain Size, ID, Index, Integer, Named Attribute, Noise Texture, Normal, Object Info, Position, Random Value, Scene Time, Spline Parameter, String, Value, Vector
- [Mesh](#mesh): Bevel, Boolean, Cone, Cube, Cylinder, Extrude Faces, Flip Faces, Grid, Ico Sphere, Inset Faces, Lattice Mast, Mesh to Points, Mirror, Points, Revolve, Scale Faces, Set Color, Set Material, Set Shade Smooth, Subdivide Mesh, Triangulate, UV Sphere
- [Plant](#plant): Jagged Skirt, Leaflets, Tree
- [Point](#point): Distribute Points on Faces, Geometry to Points, Hero Score, Instance on Points, Pick Heroes, Realize Instances, Rows on Revolve, Transform Instances
- [Region](#region): Footprint Exclusion, Grid Regions, Inside Region, Land Use, Lloyd Relax, Split Lots, Voronoi Regions
- [Sample](#sample): Geometry Proximity, Physics Raycast, Planet Up, Raycast, Sample Index, Sample Nearest
- [Terrain](#terrain): Biome At, Biome Cells, Heightfield, Kerr Seeding, Slope
- [Town](#town): Along Way, Plots Along Way, Ruin Wall, Stairs, Way, Worn Paving
- [Utility](#utility): Align Rotation to Vector, Attribute Statistic, Boolean Math, Clamp, Combine XYZ, Compare, Float to Integer, Map Range, Math, Mix, Reroute, Rotate Euler, Separate XYZ, Switch, Vector Math, Vector Rotate

## Attribute

### Capture Attribute

Key: `Attribute/Capture Attribute` · Source: [CaptureAttributeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Attributes/CaptureAttributeNode.cs)

Evaluates a field on the geometry now and hands back a field that reads the stored result, so a value computed before a change (a position before Set Position) survives the change

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Value | Float | 0 |

| Output | Kind |
|---|---|
| Geometry | Geometry |
| Attribute | Float |

| Setting | Options | Default |
|---|---|---|
| Type | Float, Int, Bool, Vector, Color | Float |
| Domain | Point, Face, Corner, Curve, Instance | Point |

### Remove Named Attribute

Key: `Attribute/Remove Named Attribute` · Source: [RemoveNamedAttributeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Attributes/RemoveNamedAttributeNode.cs)

Removes the attribute with this name from every domain of the geometry (mesh, points, curves, instances).

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Name | String | empty |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Store Named Attribute

Key: `Attribute/Store Named Attribute` · Source: [StoreNamedAttributeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Attributes/StoreNamedAttributeNode.cs)

Writes a field into a named attribute of the chosen domain, so later nodes (or the output) can read it

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |
| Name | String | `value` |
| Value | Float | 0 |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Type | Float, Int, Bool, Vector, Color | Float |
| Domain | Point, Face, Corner, Curve, Instance | Point |

## Building

### Barrel Vault

Key: `Building/Barrel Vault` · Source: [BarrelVaultNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/BarrelVaultNode.cs)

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

Key: `Building/Crown` · Source: [CrownNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/CrownNode.cs)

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

Key: `Building/Doors` · Source: [DoorsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/DoorsNode.cs)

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

Key: `Building/Floors` · Source: [FloorsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/FloorsNode.cs)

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

Key: `Building/Footprint` · Source: [FootprintNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/FootprintNode.cs)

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

Key: `Building/Foundation` · Source: [FoundationNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/FoundationNode.cs)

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

Key: `Building/Inset Sweep` · Source: [InsetSweepNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/InsetSweepNode.cs)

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

Key: `Building/Plant Rim` · Source: [PlantRimNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/PlantRimNode.cs)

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

Key: `Building/Plot Frame` · Source: [PlotFrameNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/PlotFrameNode.cs)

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

Key: `Building/Prism` · Source: [PrismNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/PrismNode.cs)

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

Key: `Building/Roof Garden` · Source: [RoofGardenNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/RoofGardenNode.cs)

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

Key: `Building/Row Units` · Source: [RowUnitsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/RowUnitsNode.cs)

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

Key: `Building/Settle on Ground` · Source: [SettleOnGroundNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/SettleOnGroundNode.cs)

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

## Curve

### Curve Circle

Key: `Curve/Curve Circle` · Source: [CurveCircleNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/CurveCircleNode.cs)

A circle in the XZ plane (so it lies on the ground); the profile for Curve to Mesh wants XY, see "Plane"

| Input | Kind | Default |
|---|---|---|
| Resolution | Int | 16 |
| Radius | Float | 1 |

| Output | Kind |
|---|---|
| Curve | Geometry |

| Setting | Options | Default |
|---|---|---|
| Plane | XZ, XY | XZ |

### Curve From Points

Key: `Curve/Curve From Points` · Source: [CurveFromPointsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Shapes/CurveFromPointsNode.cs)

A poly curve through points typed as text ("x,y,z; x,y,z; ..."), so an outline or a path with known coordinates (a hull section, a loft's spine) needs one node rather than a chain of Points nodes. A fourth number on a point is its radius (Curve to Mesh scales its profile by it); two numbers mean z = 0.

| Input | Kind | Default |
|---|---|---|
| Points | String | `0,0,0; 1,0,0; 1,0,1` |

| Output | Kind |
|---|---|
| Curve | Geometry |

| Setting | Options | Default |
|---|---|---|
| Cyclic | on or off | off |

### Curve Intersections

Key: `Curve/Curve Intersections` · Source: [CurveIntersectionsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/CurveEdit/CurveIntersectionsNode.cs)

The points where curves cross in plan (XZ, heights ignored, so a skywalk crosses the path under it): every spline of Curves against every other, or with Curves B connected each of Curves' splines against each of B's. Self adds where a spline crosses itself. Curves that touch (an end on another's side, a junction) meet at one point; parallel and overlapping stretches have none. Tolerance is how near counts as touching and how close two finds of one crossing are taken as one. One point per crossing and pair of splines, at curve A's height, with the point attributes curve_a and curve_b (the two spline indices; a &lt; b within one geometry, a = b on Self), factor_a/factor_b and length_a/length_b (how far along each spline), height_a/height_b (each curve's own height there), direction_a/direction_b (each curve's direction), rotation facing between the two directions in plan, and normal up.

| Input | Kind | Default |
|---|---|---|
| Curves | Geometry |  |
| Curves B | Geometry |  |
| Self | Bool | false |
| Tolerance | Float | 0.01 |

| Output | Kind |
|---|---|
| Points | Geometry |
| Curve A | Int |
| Curve B | Int |
| Factor A | Float |
| Factor B | Float |

### Curve Length

Key: `Curve/Curve Length` · Source: [CurveLengthNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/CurveEdit/CurveLengthNode.cs)

The total length of a curve's splines (a cyclic spline counts its closing segment)

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |

| Output | Kind |
|---|---|
| Length | Float |

### Curve Line

Key: `Curve/Curve Line` · Source: [CurveLineNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/CurveLineNode.cs)

A straight curve from Start to End, with Resolution evenly spaced points.

| Input | Kind | Default |
|---|---|---|
| Start | Vector | (0, 0, 0) |
| End | Vector | (0, 0, 1) |
| Resolution | Int | 2 |

| Output | Kind |
|---|---|
| Curve | Geometry |

### Curve Spiral

Key: `Curve/Curve Spiral` · Source: [CurveSpiralNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/CurveSpiralNode.cs)

A spiral rising up Y: Rotations turns from Start Radius to End Radius over Height; Reverse turns it the other way.

| Input | Kind | Default |
|---|---|---|
| Resolution | Int | 32 |
| Rotations | Float | 2 |
| Start Radius | Float | 1 |
| End Radius | Float | 2 |
| Height | Float | 2 |
| Reverse | Bool | false |

| Output | Kind |
|---|---|
| Curve | Geometry |

### Curve to Mesh

Key: `Curve/Curve to Mesh` · Source: [CurveToMeshNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/CurveToMeshNode.cs)

Sweeps a profile (a curve in the XY plane, Z along the path) along each spline, scaled by the "radius" point attribute when there is one. A closed profile's faces point out of it whichever way round it was drawn (as Blender's do): an anticlockwise one, like Curve Circle's, used to sweep into an inside-out tube

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Profile Curve | Geometry |  |
| Fill Caps | Bool | false |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Curve to Points

Key: `Curve/Curve to Points` · Source: [CurveToPointsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/CurveToPointsNode.cs)

Points along each curve (Count per spline, one every Length, or the curve's own points), with each point's tangent, normal and rotation as outputs.

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Count | Int | 10 |
| Length | Float | 1 |

| Output | Kind |
|---|---|
| Points | Geometry |
| Tangent | Vector |
| Normal | Vector |
| Rotation | Vector |

| Setting | Options | Default |
|---|---|---|
| Mode | Count, Length, Evaluated | Count |

### Fill Curve

Key: `Curve/Fill Curve` · Source: [FillCurveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/FillCurveNode.cs)

Fills each spline's outline: one polygon face when it is convex, otherwise triangles by ear clipping, so concave outlines (an L-shaped plaza) fill correctly. The fill faces up, or whichever way its winding leans least against +Y.

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Fillet Curve

Key: `Curve/Fillet Curve` · Source: [FilletCurveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/CurveEdit/FilletCurveNode.cs)

Rounds each corner of a poly curve into a circular arc of Count points whose ends touch the two legs. Radius is a field on the curve's points. "Limit Radius" shrinks a fillet that would not fit, sharing each leg between the corners at its two ends, so short zig-zags don't loop back on themselves. Open ends stay put.

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Radius | Float | 0.5 |
| Count | Int | 4 |
| Limit Radius | Bool | true |

| Output | Kind |
|---|---|
| Curve | Geometry |

### Offset Curve

Key: `Curve/Offset Curve` · Source: [OffsetCurveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/CurveEdit/OffsetCurveNode.cs)

Moves a curve sideways: a positive offset goes to the right looking along the curve (+X when it heads +Z). Corners are mitred so the new line stays parallel to both legs, up to MitreLimit times the offset at sharp corners. "Plan" offsets flat in XZ (the points keep their height), as kerbs and verges want; without it the side comes from the curve's own normal. Offset is a field on the curve's points.

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Offset | Float | 1 |

| Output | Kind |
|---|---|
| Curve | Geometry |

| Setting | Options | Default |
|---|---|---|
| Plan | on or off | on |

### Points to Curve

Key: `Curve/Points to Curve` · Source: [PointsToCurveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/PointsToCurveNode.cs)

Points in order become a poly spline (the curve of a scattered path, a mesh's outline)

| Input | Kind | Default |
|---|---|---|
| Points | Geometry |  |
| Cyclic | Bool | false |

| Output | Kind |
|---|---|
| Curve | Geometry |

### Quadratic Bezier

Key: `Curve/Quadratic Bezier` · Source: [QuadraticBezierNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/QuadraticBezierNode.cs)

A quadratic Bezier curve as a poly line

| Input | Kind | Default |
|---|---|---|
| Resolution | Int | 16 |
| Start | Vector | (-1, 0, 0) |
| Middle | Vector | (0, 0, 2) |
| End | Vector | (1, 0, 0) |

| Output | Kind |
|---|---|
| Curve | Geometry |

### Quadrilateral

Key: `Curve/Quadrilateral` · Source: [QuadrilateralNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Shapes/QuadrilateralNode.cs)

A closed four-sided curve in the XY plane (Curve to Mesh's profile plane), centred: a rectangle, or a trapezoid with different top and bottom widths. Swept along a circle it makes a ring with that section.

| Input | Kind | Default |
|---|---|---|
| Width | Float | 2 |
| Height | Float | 2 |
| Bottom Width | Float | 4 |
| Top Width | Float | 2 |

| Output | Kind |
|---|---|
| Curve | Geometry |

| Setting | Options | Default |
|---|---|---|
| Mode | Rectangle, Trapezoid | Rectangle |

### Resample Curve

Key: `Curve/Resample Curve` · Source: [ResampleCurveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/ResampleCurveNode.cs)

Rebuilds each spline with Count evenly spaced points (or one every Length), blending the point attributes between the old points.

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Count | Int | 10 |
| Length | Float | 1 |

| Output | Kind |
|---|---|
| Curve | Geometry |

| Setting | Options | Default |
|---|---|---|
| Mode | Count, Length | Count |

### Reverse Curve

Key: `Curve/Reverse Curve` · Source: [ReverseCurveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/CurveEdit/ReverseCurveNode.cs)

Runs the selected splines the other way: point order and point attributes reversed (Selection is per spline)

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Selection | Bool | true |

| Output | Kind |
|---|---|
| Curve | Geometry |

### Sample Curve

Key: `Curve/Sample Curve` · Source: [SampleCurveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/CurveEdit/SampleCurveNode.cs)

The position, tangent and normal at a factor or length along a curve, as fields: each element of the geometry that evaluates them (points, instances...) gets its own sample, so an Index-driven factor spreads points along a path. "All Curves" treats the splines as one, end to end; otherwise Curve Index picks the spline.

| Input | Kind | Default |
|---|---|---|
| Curves | Geometry |  |
| Factor | Float | 0 |
| Length | Float | 0 |
| Curve Index | Int | 0 |

| Output | Kind |
|---|---|
| Position | Vector |
| Tangent | Vector |
| Normal | Vector |

| Setting | Options | Default |
|---|---|---|
| Mode | Factor, Length | Factor |
| All Curves | on or off | off |

### Set Curve Radius

Key: `Curve/Set Curve Radius` · Source: [SetCurveRadiusNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/SetCurveRadiusNode.cs)

Sets the `radius` attribute of the selected curve points (Curve to Mesh scales its profile by it).

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Selection | Bool | true |
| Radius | Float | 1 |

| Output | Kind |
|---|---|
| Curve | Geometry |

### Trim Curve

Key: `Curve/Trim Curve` · Source: [TrimCurveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/CurveEdit/TrimCurveNode.cs)

Keeps the part of each spline between Start and End (factors 0..1 or lengths from the start), with new end points interpolated, attributes included. A cyclic spline is opened at its first point. Start and End are fields on the splines, so each can be trimmed differently.

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Start | Float | 0 |
| End | Float | 1 |

| Output | Kind |
|---|---|
| Curve | Geometry |

| Setting | Options | Default |
|---|---|---|
| Mode | Factor, Length | Factor |

## Geometry

### Anchor

Key: `Geometry/Anchor` · Source: [AnchorNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/AnchorNode.cs)

A named point the game finds a part by (a seat's eye, a trigger zone's centre, the ladder's top), carried with the geometry without adding to it: transforms move it with its part, and the output builds it as an empty object with that name. On a moving part it becomes that part's child, so it moves too.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Name | String | `Anchor` |
| Translation | Vector | (0, 0, 0) |
| Rotation | Vector | (0, 0, 0) |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Bounding Box

Key: `Geometry/Bounding Box` · Source: [BoundingBoxNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/BoundingBoxNode.cs)

The geometry's axis-aligned bounds, as a box mesh and as its Min and Max corners.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |

| Output | Kind |
|---|---|
| Bounding Box | Geometry |
| Min | Vector |
| Max | Vector |

### Box Collider

Key: `Geometry/Box Collider` · Source: [BoxColliderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/BoxColliderNode.cs)

Adds a box collider fitted to the geometry's bounds (grown by Padding on each side); the visible geometry passes through unchanged.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Padding | Vector | (0, 0, 0) |
| Name | String | empty |
| Is Trigger | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Capsule Collider

Key: `Geometry/Capsule Collider` · Source: [CapsuleColliderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/CapsuleColliderNode.cs)

Adds a capsule collider along X, Y or Z, fitted to the bounds or sized by Radius and Height; the visible geometry passes through unchanged.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Fit Bounds | Bool | true |
| Radius | Float | 0.5 |
| Height | Float | 2 |
| Padding | Float | 0 |
| Offset | Vector | (0, 0, 0) |
| Name | String | empty |
| Is Trigger | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Direction | X, Y, Z | Y |

### Convex Mesh Collider

Key: `Geometry/Convex Mesh Collider` · Source: [ConvexMeshColliderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/ConvexMeshColliderNode.cs)

Adds a convex mesh collider made from the geometry; the visible geometry passes through unchanged.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Name | String | empty |
| Is Trigger | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Cylinder Collider

Key: `Geometry/Cylinder Collider` · Source: [CylinderColliderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/CylinderColliderNode.cs)

Unity has no cylinder collider, so this is a convex mesh collider shaped as a low-poly cylinder: posts and pipes collide as round things without a capsule's domed ends.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Sides | Int | 8 |
| Fit Bounds | Bool | true |
| Radius | Float | 0.5 |
| Height | Float | 2 |
| Padding | Float | 0 |
| Offset | Vector | (0, 0, 0) |
| Name | String | empty |
| Is Trigger | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Direction | X, Y, Z | Y |

### Delete Geometry

Key: `Geometry/Delete Geometry` · Source: [DeleteGeometryNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/DeleteGeometryNode.cs)

Deletes the selected elements of a domain: points take their faces with them, faces leave orphan points behind to be dropped

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Domain | Point, Face, Corner, Curve, Instance | Point |

### Join Geometry

Key: `Geometry/Join Geometry` · Source: [JoinGeometryNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/JoinGeometryNode.cs)

Joins up to eight geometries into one (a ninth link connects nothing: chain two Joins).

| Input | Kind | Default |
|---|---|---|
| Geometry 1 | Geometry |  |
| Geometry 2 | Geometry |  |
| Geometry 3 | Geometry |  |
| Geometry 4 | Geometry |  |
| Geometry 5 | Geometry |  |
| Geometry 6 | Geometry |  |
| Geometry 7 | Geometry |  |
| Geometry 8 | Geometry |  |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Level of Detail

Key: `Geometry/Level of Detail` · Source: [LevelOfDetailNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/LevelOfDetailNode.cs)

Levels of detail: Near close to the camera, Middle from Middle Distance, Far from Far Distance, nothing past Cull Distance (metres; 0 never). The levels travel as face tags (Geometry.LevelAttribute) through Transform, Join, instancing and realising; the output builds a LODGroup for objects and picks a level per copy for GPU-instanced ones. Instances inside a level are realised, since the levels are tagged faces. Colliders, lights, anchors, points and curves come from Near only, so the far levels never add a second set. All Levels is geometry every level shares (a tree's trunk and limbs, a building's shell): it goes into each level that's given, so it needn't be wired into Near, Middle and Far through a Join each.

| Input | Kind | Default |
|---|---|---|
| Near | Geometry |  |
| Middle | Geometry |  |
| Far | Geometry |  |
| All Levels | Geometry |  |
| Middle Distance | Float | 60 |
| Far Distance | Float | 150 |
| Cull Distance | Float | 0 |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Merge by Distance

Key: `Geometry/Merge by Distance` · Source: [MergeByDistanceNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/MergeByDistanceNode.cs)

Welds selected mesh or cloud points closer than Distance into one.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |
| Distance | Float | 0.001 |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Mesh Collider

Key: `Geometry/Mesh Collider` · Source: [MeshColliderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/MeshColliderNode.cs)

Adds a mesh collider made from the geometry, convex or not; the visible geometry passes through unchanged.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Convex | Bool | false |
| Name | String | empty |
| Is Trigger | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Named Object

Key: `Geometry/Named Object` · Source: [NamedObjectNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/NamedObjectNode.cs)

Makes the incoming mesh its own object with this name in the output (the ship's Front Window, which the game hides while piloting), instead of merging it with everything else

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Name | String | `Object` |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Non-convex Mesh Collider

Key: `Geometry/Non-convex Mesh Collider` · Source: [NonConvexMeshColliderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/NonConvexMeshColliderNode.cs)

Adds a non-convex mesh collider made from the geometry; the visible geometry passes through unchanged.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Name | String | empty |
| Is Trigger | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Point Light

Key: `Geometry/Point Light` · Source: [PointLightNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Zones/PointLightNode.cs)

Adds real point lights to the geometry (the game allows no fake glows): one at Position, or one per point offset by Position (lamps along a path). They follow Transform and instancing, and GeometryOutput builds each as a Light. In "At Points" the other inputs are fields read per point.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |
| Position | Vector | (0, 0, 0) |
| Color | Color | (1, 0.85, 0.6) |
| Range | Float | 10 |
| Intensity | Float | 1 |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Mode | Single, At Points | Single |
| Shadows | on or off | off |

### Separate Geometry

Key: `Geometry/Separate Geometry` · Source: [SeparateGeometryNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/SeparateGeometryNode.cs)

Splits the geometry by a selection on the chosen domain: what is selected, and the rest (Inverted).

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |

| Output | Kind |
|---|---|
| Selection | Geometry |
| Inverted | Geometry |

| Setting | Options | Default |
|---|---|---|
| Domain | Point, Face, Corner, Curve, Instance | Point |

### Set Position

Key: `Geometry/Set Position` · Source: [SetPositionNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/SetPositionNode.cs)

Moves points: Position and Offset are fields on the Point domain (so Position defaults to where each point already is)

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |
| Position | Vector | (0, 0, 0) |
| Offset | Vector | (0, 0, 0) |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Sphere Collider

Key: `Geometry/Sphere Collider` · Source: [SphereColliderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/SphereColliderNode.cs)

Adds a sphere collider fitted round the bounds or of a set Radius, plus Padding; the visible geometry passes through unchanged.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Fit Bounds | Bool | true |
| Radius | Float | 0.5 |
| Padding | Float | 0 |
| Offset | Vector | (0, 0, 0) |
| Name | String | empty |
| Is Trigger | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Terrain Collider

Key: `Geometry/Terrain Collider` · Source: [TerrainColliderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/TerrainColliderNode.cs)

Adds a terrain collider for a TerrainData asset at Position; the visible geometry passes through unchanged.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Terrain Data | Object | none |
| Position | Vector | (0, 0, 0) |
| Name | String | empty |
| Is Trigger | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Transform

Key: `Geometry/Transform` · Source: [TransformNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/TransformNode.cs)

Moves, rotates (Euler degrees) and scales the whole geometry.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Translation | Vector | (0, 0, 0) |
| Rotation | Vector | (0, 0, 0) |
| Scale | Vector | (1, 1, 1) |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Wheel Collider

Key: `Geometry/Wheel Collider` · Source: [WheelColliderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/WheelColliderNode.cs)

Place under a vehicle Rigidbody to use Unity's suspension and tyre simulation.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Offset | Vector | (0, 0, 0) |
| Radius | Float | 0.5 |
| Mass | Float | 20 |
| Suspension Distance | Float | 0.3 |
| Spring | Float | 35000 |
| Damper | Float | 4500 |
| Target Position | Float | 0.5 |
| Wheel Damping Rate | Float | 0.25 |
| Force App Point Distance | Float | 0 |
| Motor Torque | Float | 0 |
| Brake Torque | Float | 0 |
| Steer Angle | Float | 0 |
| Forward Extremum Slip | Float | 0.4 |
| Forward Extremum Value | Float | 1 |
| Forward Asymptote Slip | Float | 0.8 |
| Forward Asymptote Value | Float | 0.5 |
| Forward Stiffness | Float | 1 |
| Sideways Extremum Slip | Float | 0.2 |
| Sideways Extremum Value | Float | 1 |
| Sideways Asymptote Slip | Float | 0.5 |
| Sideways Asymptote Value | Float | 0.5 |
| Sideways Stiffness | Float | 1 |
| Name | String | empty |
| Is Trigger | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |

## Group

### For Each Region

Key: `Group/For Each Region` · Source: [ForEachRegionNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Zones/ForEachRegionNode.cs)

Runs the Graph once per region and joins what the runs make. A region is a mesh face lying in plan (XZ, facing +Y) with an int face attribute "region". The body gets, when it declares them: "Region" (the face as a mesh and its outline as a cyclic curve, both keeping the face's attributes), "Region Index", "Region ID" ("region", else the index), "Centre", "Area" and "Seed" (hashed from the id, so each region varies).

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Regions | Geometry |  |
| Graph | Object | none |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Name Each Run | on or off | on |

### Get Context

Key: `Group/Get Context` · Source: [ContextNodes.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/ContextNodes.cs)

Reads a value Set Context gave the nodes beneath it, by name; Default when nothing above sets it

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Default | Float | 0 |

| Output | Kind |
|---|---|
| Value | Float |
| Is Set | Bool |

| Setting | Options | Default |
|---|---|---|
| Name | text | empty |
| Type | Float, Int, Bool, Vector, Color, String, Geometry, Object | Float |

### Group Input

Key: `Group/Group Input` · Source: [GroupInputNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/GroupInputNode.cs)

The graph's exposed parameters as outputs; the ports come from the graph, so it configures itself

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

### Group Output

Key: `Group/Group Output` · Source: [GroupOutputNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/GroupOutputNode.cs)

The graph's result: what is linked into Geometry is what the graph makes, and the graph's other outputs (side panel) become inputs here.

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |

### Node Group

Key: `Group/Node Group` · Source: [NodeGroupNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Attributes/NodeGroupNode.cs)

Another graph used as a node: its inputs become ports, its outputs too. The graph is the "Graph" default.

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Graph | Object | none |

| Setting | Options | Default |
|---|---|---|
| Own Object | on or off | off |

### Repeat

Key: `Group/Repeat` · Source: [RepeatNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Zones/RepeatNode.cs)

Runs the Graph Iterations times, each run's Geometry output fed into the next run's "Geometry" input, with "Iteration" (0, 1, ...) when the body declares it. For terraces and floors; 0 iterations passes through.

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Iterations | Int | 1 |
| Graph | Object | none |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Set Context

Key: `Group/Set Context` · Source: [ContextNodes.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/ContextNodes.cs)

Sets a named value for everything evaluated beneath it (see GraphContext): what makes its Geometry input, and the graphs that runs. The geometry passes through unchanged.

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Value | Float | 0 |
| Geometry | Geometry |  |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Name | text | empty |
| Type | Float, Int, Bool, Vector, Color, String, Geometry, Object | Float |
| Dependency | Full, Footprint, Bounds | Full |

## Input

### Boolean

Key: `Input/Boolean` · Source: [BooleanNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/BooleanNode.cs)

A constant true or false.

| Input | Kind | Default |
|---|---|---|
| Value | Bool | false |

| Output | Kind |
|---|---|
| Value | Bool |

### Collection Info

Key: `Input/Collection Info` · Source: [CollectionInfoNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Zones/CollectionInfoNode.cs)

A small collection of project meshes or prefabs as instances (one per object set, at the origin), and Pick: a weighted random index per element for Instance on Points' Instance Index with Pick Instance on. The index counts only the objects set, in order, so it matches the instances.

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| ID | Int | 0 |
| Seed | Int | 0 |
| Object 1 | Object | none |
| Object 2 | Object | none |
| Weight 1 | Float | 1 |
| Weight 2 | Float | 1 |

| Output | Kind |
|---|---|
| Instances | Geometry |
| Pick | Int |

| Setting | Options | Default |
|---|---|---|
| Count | 1, 2, 3, 4, 5, 6, 7, 8 | 2 |

### Color

Key: `Input/Color` · Source: [ColorNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/ColorNode.cs)

A constant colour.

| Input | Kind | Default |
|---|---|---|
| Value | Color | (1, 1, 1) |

| Output | Kind |
|---|---|
| Value | Color |

### Domain Size

Key: `Input/Domain Size` · Source: [DomainSizeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/DomainSizeNode.cs)

How many points, faces, splines and instances the geometry has.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |

| Output | Kind |
|---|---|
| Point Count | Int |
| Face Count | Int |
| Spline Count | Int |
| Instance Count | Int |

### ID

Key: `Input/ID` · Source: [IdNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/IdNode.cs)

The "id" attribute when the geometry has one (scattered points keep theirs through instancing), else the index

| Output | Kind |
|---|---|
| ID | Int |

### Index

Key: `Input/Index` · Source: [IndexNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/IndexNode.cs)

Each element's index on the domain it is read on (a field).

| Output | Kind |
|---|---|
| Index | Int |

### Integer

Key: `Input/Integer` · Source: [IntegerNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/IntegerNode.cs)

A constant whole number.

| Input | Kind | Default |
|---|---|---|
| Value | Int | 0 |

| Output | Kind |
|---|---|
| Value | Int |

### Named Attribute

Key: `Input/Named Attribute` · Source: [NamedAttributeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/NamedAttributeNode.cs)

Reads an attribute by name as a field of the chosen type, and whether it exists on the domain read.

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Name | String | empty |

| Output | Kind |
|---|---|
| Attribute | Float |
| Exists | Bool |

| Setting | Options | Default |
|---|---|---|
| Type | Float, Int, Bool, Vector, Color | Float |

### Noise Texture

Key: `Input/Noise Texture` · Source: [NoiseTextureNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/NoiseTextureNode.cs)

Fractal noise as a field: Fac (0 to 1) and a colour, sampled at the elements' positions unless Vector is linked.

| Input | Kind | Default |
|---|---|---|
| Vector | Vector | (0, 0, 0) |
| Scale | Float | 5 |
| Detail | Float | 2 |
| Roughness | Float | 0.5 |
| Lacunarity | Float | 2 |

| Output | Kind |
|---|---|
| Fac | Float |
| Color | Color |

### Normal

Key: `Input/Normal` · Source: [NormalNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/NormalNode.cs)

Each element's normal (a field).

| Output | Kind |
|---|---|
| Normal | Vector |

### Object Info

Key: `Input/Object Info` · Source: [ObjectInfoNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/ObjectInfoNode.cs)

A project mesh or a prefab or scene object as geometry (triangles become faces; submeshes the material index). "As Instance" keeps a prefab as one instance for the renderer to instantiate instead.

| Input | Kind | Default |
|---|---|---|
| Object | Object | none |
| As Instance | Bool | false |

| Output | Kind |
|---|---|
| Geometry | Geometry |
| Location | Vector |
| Rotation | Vector |
| Scale | Vector |

| Setting | Options | Default |
|---|---|---|
| Transform | Original, Relative | Original |

### Position

Key: `Input/Position` · Source: [PositionNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/PositionNode.cs)

Each element's position (a field).

| Output | Kind |
|---|---|
| Position | Vector |

### Random Value

Key: `Input/Random Value` · Source: [RandomValueNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/RandomValueNode.cs)

A random value per element, hashed from its ID and the Seed. A connected ID is each element's ID; unconnected, each element's own id (or index) is used, salted by an ID set on the node, so two Random Values with different IDs draw different numbers (a set ID was ignored: every draw of a plot moved together).

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Min | Float | 0 |
| Max | Float | 1 |
| Min Vector | Vector | (0, 0, 0) |
| Max Vector | Vector | (1, 1, 1) |
| Probability | Float | 0.5 |
| ID | Int | 0 |
| Seed | Int | 0 |

| Output | Kind |
|---|---|
| Value | Float |

| Setting | Options | Default |
|---|---|---|
| Type | Float, Int, Vector, Bool | Float |

### Scene Time

Key: `Input/Scene Time` · Source: [SceneTimeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/SceneTimeNode.cs)

The scene's clock in seconds, for a graph that moves its own pieces (a tram on its track, a turbine turning). Its value is Live: a renderer bakes what it moves into pieces and each frame only sets their transforms from the game clock (GeometryGraphRenderer.SceneClock), with no evaluation. From code, pass the time as the Key parameter (0 without it).

| Output | Kind |
|---|---|
| Seconds | Float |

### Spline Parameter

Key: `Input/Spline Parameter` · Source: [SplineParameterNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/SplineParameterNode.cs)

Where a curve point is along its spline: factor 0..1, length from the start, and its index

| Output | Kind |
|---|---|
| Factor | Float |
| Length | Float |
| Index | Int |

### String

Key: `Input/String` · Source: [StringNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/StringNode.cs)

A constant piece of text.

| Input | Kind | Default |
|---|---|---|
| Value | String | empty |

| Output | Kind |
|---|---|
| Value | String |

### Value

Key: `Input/Value` · Source: [ValueNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/ValueNode.cs)

A constant number.

| Input | Kind | Default |
|---|---|---|
| Value | Float | 0 |

| Output | Kind |
|---|---|
| Value | Float |

### Vector

Key: `Input/Vector` · Source: [VectorNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Inputs/VectorNode.cs)

A constant vector. Linking one into Instance on Points' Rotation stops it using the points' own rotations.

| Input | Kind | Default |
|---|---|---|
| Value | Vector | (0, 0, 0) |

| Output | Kind |
|---|---|
| Value | Vector |

## Mesh

### Bevel

Key: `Mesh/Bevel` · Source: [BevelNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Modelling/BevelNode.cs)

Chamfers (Segments 1) or rounds every edge of a mesh by Width (see Bevel)

| Input | Kind | Default |
|---|---|---|
| Mesh | Geometry |  |
| Width | Float | 0.1 |
| Segments | Int | 1 |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Boolean

Key: `Mesh/Boolean` · Source: [MeshBooleanNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Modelling/MeshBooleanNode.cs)

Union, Difference or Intersect of closed meshes (see Csg). Mesh B may hold several parts (join them upstream): Union merges every overlapping part of A and B, Difference cuts each part of B out of A. Faces keep their colour and material, so a window cut by a Difference shows the cutter's colour on its reveals.

| Input | Kind | Default |
|---|---|---|
| Mesh A | Geometry |  |
| Mesh B | Geometry |  |

| Output | Kind |
|---|---|
| Mesh | Geometry |

| Setting | Options | Default |
|---|---|---|
| Operation | Union, Difference, Intersect | Difference |

### Cone

Key: `Mesh/Cone` · Source: [ConeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/ConeNode.cs)

A cone or truncated cone standing on Y, Depth tall and centred, with selections of its top, side and bottom faces.

| Input | Kind | Default |
|---|---|---|
| Vertices | Int | 16 |
| Radius Top | Float | 0 |
| Radius Bottom | Float | 1 |
| Depth | Float | 2 |
| Fill Caps | Bool | true |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Top | Bool |
| Side | Bool |
| Bottom | Bool |

### Cube

Key: `Mesh/Cube` · Source: [CubeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/CubeNode.cs)

A box of the given Size, centred on the origin.

| Input | Kind | Default |
|---|---|---|
| Size | Vector | (1, 1, 1) |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Cylinder

Key: `Mesh/Cylinder` · Source: [CylinderNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/CylinderNode.cs)

A cylinder standing on Y, Depth tall and centred, with selections of its top, side and bottom faces.

| Input | Kind | Default |
|---|---|---|
| Vertices | Int | 16 |
| Radius | Float | 1 |
| Depth | Float | 2 |
| Fill Caps | Bool | true |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Top | Bool |
| Side | Bool |
| Bottom | Bool |

### Extrude Faces

Key: `Mesh/Extrude Faces` · Source: [ExtrudeFacesNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/ExtrudeFacesNode.cs)

Moves the selected faces by Offset x Offset Scale, building side walls. Offset left at zero (unconnected) means each face's own normal, as Blender's does; a value typed on the node or a link replaces the normals.

| Input | Kind | Default |
|---|---|---|
| Mesh | Geometry |  |
| Selection | Bool | true |
| Offset | Vector | (0, 0, 0) |
| Offset Scale | Float | 1 |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Top | Bool |
| Side | Bool |

| Setting | Options | Default |
|---|---|---|
| Individual | on or off | off |

### Flip Faces

Key: `Mesh/Flip Faces` · Source: [FlipFacesNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/FlipFacesNode.cs)

Reverses the winding of the selected faces, so they face the other way.

| Input | Kind | Default |
|---|---|---|
| Mesh | Geometry |  |
| Selection | Bool | true |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Grid

Key: `Mesh/Grid` · Source: [GridNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/GridNode.cs)

A flat grid in the XZ plane (Unity's ground plane), centred, with uv 0..1 on its corners

| Input | Kind | Default |
|---|---|---|
| Size X | Float | 1 |
| Size Y | Float | 1 |
| Vertices X | Int | 3 |
| Vertices Y | Int | 3 |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Ico Sphere

Key: `Mesh/Ico Sphere` · Source: [IcoSphereNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/IcoSphereNode.cs)

A sphere of triangles, refined Subdivisions times (0 to 6).

| Input | Kind | Default |
|---|---|---|
| Radius | Float | 1 |
| Subdivisions | Int | 1 |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Inset Faces

Key: `Mesh/Inset Faces` · Source: [InsetFacesNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/InsetFacesNode.cs)

Insets each selected face by Thickness (and moves it out by Depth), ringing it with new faces; Top selects the inset faces.

| Input | Kind | Default |
|---|---|---|
| Mesh | Geometry |  |
| Selection | Bool | true |
| Thickness | Float | 0.1 |
| Depth | Float | 0 |

| Output | Kind |
|---|---|
| Mesh | Geometry |
| Top | Bool |

### Lattice Mast

Key: `Mesh/Lattice Mast` · Source: [LatticeMastNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Shapes/LatticeMastNode.cs)

A lattice mast standing on the origin: Sides legs (three for a guyed weather mast, four for a pylon) on a polygon Width across a side, braced at every Pitch by a ring of bars and a zigzag of diagonals, all square bars. Dozens of bars at steady steps are tedious as nodes and cheap as a loop, so this is one node.

| Input | Kind | Default |
|---|---|---|
| Height | Float | 22 |
| Width | Float | 1 |
| Sides | Int | 3 |
| Pitch | Float | 1.4 |
| Leg | Float | 0.09 |
| Ring | Float | 0.05 |
| Brace | Float | 0.04 |
| Color | Color | (0.86, 0.87, 0.88) |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Mesh to Points

Key: `Mesh/Mesh to Points` · Source: [MeshToPointsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/MeshToPointsNode.cs)

A point cloud at the mesh's vertices or face centres, carrying their attributes, normals and rotations.

| Input | Kind | Default |
|---|---|---|
| Mesh | Geometry |  |
| Selection | Bool | true |

| Output | Kind |
|---|---|
| Points | Geometry |

| Setting | Options | Default |
|---|---|---|
| Mode | Vertices, Faces | Vertices |

### Mirror

Key: `Mesh/Mirror` · Source: [MirrorNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Shapes/MirrorNode.cs)

Reflects the geometry across a plane through the origin, optionally alongside the original: the way to build one side of something symmetric (a ship's legs, thrusters) and get the other for free.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Axis | X, Y, Z | X |
| Keep Original | on or off | on |

### Points

Key: `Mesh/Points` · Source: [PointsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/PointsNode.cs)

A single point cloud point (or several, with Count) at a position: the start of an instancing chain

| Input | Kind | Default |
|---|---|---|
| Count | Int | 1 |
| Position | Vector | (0, 0, 0) |

| Output | Kind |
|---|---|
| Points | Geometry |

### Revolve

Key: `Mesh/Revolve` · Source: [RevolveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Shapes/RevolveNode.cs)

A profile curve turned about an axis through the origin (Blender's Spin, a lathe): domes, windows, tanks, columns, vases. Draw the profile in a plane holding the axis (for the z axis: x is the distance out, z along it). Points on the axis close the surface there with a fan. A cyclic profile makes a closed shell. Faces point away from the axis (a closed shell: outward), whichever way the profile was drawn; Flip reverses that. Points of a full turn are shared round the seam, so Set Shade Smooth rounds it off without a crease.

| Input | Kind | Default |
|---|---|---|
| Profile | Geometry |  |
| Segments | Int | 32 |
| Angle | Float | 360 |
| Flip | Bool | false |

| Output | Kind |
|---|---|
| Mesh | Geometry |

| Setting | Options | Default |
|---|---|---|
| Axis | X, Y, Z | Z |

### Scale Faces

Key: `Mesh/Scale Faces` · Source: [ScaleFacesNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/ScaleFacesNode.cs)

Scales the selected faces about their own centres (individual), for broken tops and shrunken rubble

| Input | Kind | Default |
|---|---|---|
| Mesh | Geometry |  |
| Selection | Bool | true |
| Scale | Float | 1 |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Set Color

Key: `Mesh/Set Color` · Source: [SetColorNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/SetColorNode.cs)

The vertex colour on output: stored per face (flat shading's natural unit) or per point

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |
| Color | Color | (1, 1, 1) |

| Output | Kind |
|---|---|
| Geometry | Geometry |

| Setting | Options | Default |
|---|---|---|
| Domain | Face, Point, Instance | Face |

### Set Material

Key: `Mesh/Set Material` · Source: [SetMaterialNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/SetMaterialNode.cs)

Sets the material index (face attribute `material`) of the selected faces; the renderer's materials list maps indices to materials.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |
| Material Index | Int | 0 |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Set Shade Smooth

Key: `Mesh/Set Shade Smooth` · Source: [SetShadeSmoothNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Shapes/SetShadeSmoothNode.cs)

Marks faces to be shaded smooth (Blender's Set Shade Smooth): the output averages their normals where they share points and meet at less than Angle degrees, so curved surfaces (a window, a dome) read as round while real edges stay crisp. Unmarked faces stay flat, the house style for everything else.

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |
| Shade Smooth | Bool | true |
| Angle | Float | 60 |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Subdivide Mesh

Key: `Mesh/Subdivide Mesh` · Source: [SubdivideMeshNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/SubdivideMeshNode.cs)

Splits every face into smaller ones, Level times (0 to 6), without smoothing.

| Input | Kind | Default |
|---|---|---|
| Mesh | Geometry |  |
| Level | Int | 1 |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Triangulate

Key: `Mesh/Triangulate` · Source: [TriangulateNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Mesh/TriangulateNode.cs)

Splits every polygon into triangles.

| Input | Kind | Default |
|---|---|---|
| Mesh | Geometry |  |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### UV Sphere

Key: `Mesh/UV Sphere` · Source: [UvSphereNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Primitives/UvSphereNode.cs)

A sphere of Segments around and Rings from pole to pole.

| Input | Kind | Default |
|---|---|---|
| Segments | Int | 16 |
| Rings | Int | 8 |
| Radius | Float | 1 |

| Output | Kind |
|---|---|
| Mesh | Geometry |

## Plant

### Jagged Skirt

Key: `Plant/Jagged Skirt` · Source: [JaggedSkirtNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Plants/JaggedSkirtNode.cs)

One tier of a conifer at the origin: a star of drooping, jagged needle tips round the trunk, from an apex Height above down to the tips, with a darker underside. Graphs stack these (Group/Repeat) into a pine or a spruce. Colour paints it, a few percent lighter or darker per facet.

| Input | Kind | Default |
|---|---|---|
| Radius | Float | 0.3 |
| Height | Float | 0.25 |
| Points | Int | 10 |
| Droop | Float | 0.4 |
| Notch | Float | 0.55 |
| Seed | Int | 0 |
| Colour | Color | (0.22, 0.38, 0.2) |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Leaflets

Key: `Plant/Leaflets` · Source: [LeafletsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Plants/LeafletsNode.cs)

Leaflets along each spline of a curve, as on a palm frond or a fern: a saw-tooth strip either side of the curve, each leaflet pointing on along it and hanging below it, widest in the middle. Both faces are drawn (a frond is seen from below as well as above), the under one darker.

| Input | Kind | Default |
|---|---|---|
| Curve | Geometry |  |
| Width | Float | 0.12 |
| Hang | Float | 0.45 |
| Seed | Int | 0 |
| Colour | Color | (0.36, 0.56, 0.2) |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Tree

Key: `Plant/Tree` · Source: [TreeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Plants/TreeNode.cs)

A low-poly tree of one of eight species, about Height tall, standing on y = 0: flat-shaded facets, vertex colours (two or three greens so the leaf clusters read apart, warm bark). Seed grows a different individual. Each species is shaped by hand-picked numbers rather than a general recursion, since the look (an oak's broad dome on a forking trunk, an acacia's flat umbrella) matters more here than botanical generality.

| Input | Kind | Default |
|---|---|---|
| Seed | Int | 0 |
| Colour | Color | (0.4, 0.58, 0.18) |
| Fruit Colour | Color | (0.78, 0.13, 0.1) |
| Height | Float | 1 |

| Output | Kind |
|---|---|
| Mesh | Geometry |

| Setting | Options | Default |
|---|---|---|
| Species | Pine, Spruce, Oak, Maple, Birch, Willow, Cypress, Acacia, Palm, Fruit Tree, Poplar, Umbrella Pine, Beech, Jacaranda, Larch | Oak |

## Point

### Distribute Points on Faces

Key: `Point/Distribute Points on Faces` · Source: [DistributePointsOnFacesNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Points/DistributePointsOnFacesNode.cs)

Scatters points over the selected faces: Random (Density per square metre) or Poisson Disk (Density Max candidates thinned to Distance Min apart). Points carry their face's attributes, normal and rotation.

| Input | Kind | Default |
|---|---|---|
| Mesh | Geometry |  |
| Selection | Bool | true |
| Distance Min | Float | 0.5 |
| Density | Float | 1 |
| Density Max | Float | 10 |
| Density Factor | Float | 1 |
| Seed | Int | 0 |

| Output | Kind |
|---|---|
| Points | Geometry |
| Normal | Vector |
| Rotation | Vector |

| Setting | Options | Default |
|---|---|---|
| Mode | Random, Poisson Disk | Random |

### Geometry to Points

Key: `Point/Geometry to Points` · Source: [GeometryToPointsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Points/GeometryToPointsNode.cs)

Copies points into a point cloud from any geometry (instances' origins, curve points, mesh points)

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |

| Output | Kind |
|---|---|
| Points | Geometry |

### Hero Score

Key: `Point/Hero Score` · Source: [HeroScoreNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Points/HeroScoreNode.cs)

A hero's score that keeps it where people will see it (to-do gn-hero-score: the forest's elders landed in the map's corner). The art direction's Score (age, height) is scaled down near the Area's edge (the region faces the points stand in, or with none the points' own extent: the map), far from Paths, and where another point crowds it (Room). Each term is off at zero distance. Outputs the points with a "hero score" attribute and that score as a field, for Pick Heroes' Score.

| Input | Kind | Default |
|---|---|---|
| Points | Geometry |  |
| Score | Float | 1 |
| Area | Geometry |  |
| Edge Distance | Float | 60 |
| Paths | Geometry |  |
| Path Distance | Float | 0 |
| Room | Float | 0 |

| Output | Kind |
|---|---|
| Points | Geometry |
| Score | Float |

### Instance on Points

Key: `Point/Instance on Points` · Source: [InstanceOnPointsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Points/InstanceOnPointsNode.cs)

An instance of the Instance geometry (or a project mesh or prefab) at every point. Rotation is Euler degrees; with Pick Instance the Instance geometry's own instances are picked by Instance Index.

| Input | Kind | Default |
|---|---|---|
| Points | Geometry |  |
| Selection | Bool | true |
| Instance | Geometry |  |
| Object | Object | none |
| Pick Instance | Bool | false |
| Instance Index | Int | 0 |
| Rotation | Vector | (0, 0, 0) |
| Scale | Vector | (1, 1, 1) |

| Output | Kind |
|---|---|
| Instances | Geometry |

### Pick Heroes

Key: `Point/Pick Heroes` · Source: [PickHeroesNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Points/PickHeroesNode.cs)

A place's hero item (Majeric, 2026-10-01: "what's the hero item? Why am I here?"): from the incoming points, the Count with the highest Score, each at least Spacing from the others. Score is the art direction, a field weighing what makes a point stand out (age, height above its neighbours, room around it, how many paths see it). Heroes out one side, the rest the other, so the heroes get their special asset and the rest stay as they were.

| Input | Kind | Default |
|---|---|---|
| Points | Geometry |  |
| Score | Float | 0 |
| Count | Int | 1 |
| Spacing | Float | 50 |

| Output | Kind |
|---|---|
| Heroes | Geometry |
| Rest | Geometry |

### Realize Instances

Key: `Point/Realize Instances` · Source: [RealizeInstancesNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Points/RealizeInstancesNode.cs)

Bakes instances into real mesh, points and curves (prefab instances stay as they are)

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Rows on Revolve

Key: `Point/Rows on Revolve` · Source: [RowsOnRevolveNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Building/RowsOnRevolveNode.cs)

Points in rows round a surface of revolution about +Y (Mesh/Revolve's Y axis, its Profile in XY: x out, y up): Rows rings spread between From and To (shares of the profile's height), Count points round each, every other row turned half a step when Stagger is on (a honeycomb: the wind tower's holes). Each point stands Offset out from the surface; its normal is the surface's and its rotation turns +Z onto that normal with +Y up the slope, so a shape drawn facing +Z (a Curve Circle in XY, filled) lies flat on the surface when instanced.

| Input | Kind | Default |
|---|---|---|
| Profile | Geometry |  |
| Rows | Int | 6 |
| Count | Int | 9 |
| From | Float | 0.1 |
| To | Float | 0.9 |
| Stagger | Bool | true |
| Offset | Float | 0.02 |

| Output | Kind |
|---|---|
| Points | Geometry |

### Transform Instances

Key: `Point/Transform Instances` · Source: [TransformInstancesNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Points/TransformInstancesNode.cs)

Moves, turns and scales each instance about its own origin (or in its parent's frame with Local off)

| Input | Kind | Default |
|---|---|---|
| Instances | Geometry |  |
| Selection | Bool | true |
| Translation | Vector | (0, 0, 0) |
| Rotation | Vector | (0, 0, 0) |
| Scale | Vector | (1, 1, 1) |
| Local Space | Bool | true |

| Output | Kind |
|---|---|
| Instances | Geometry |

## Region

### Footprint Exclusion

Key: `Region/Footprint Exclusion` · Source: [FootprintExclusionNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Regions/FootprintExclusionNode.cs)

Deletes points (or instances, or mesh points) that fall inside a footprint face in plan, or within Margin of a footprint face's edges or a footprint curve: how scatter keeps out of buildings and off paths

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Footprint | Geometry |  |
| Margin | Float | 0 |

| Output | Kind |
|---|---|
| Geometry | Geometry |

### Grid Regions

Key: `Region/Grid Regions` · Source: [GridRegionsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Regions/GridRegionsNode.cs)

A grid of lots centred on the origin, streets of width Gap between them (and half a street round the edge, as Voronoi Regions leaves). Region faces with "region" = row x Lots X + column, and "row" and "column".

| Input | Kind | Default |
|---|---|---|
| Size X | Float | 20 |
| Size Z | Float | 20 |
| Lots X | Int | 4 |
| Lots Z | Int | 4 |
| Gap | Float | 1 |

| Output | Kind |
|---|---|
| Regions | Geometry |

### Inside Region

Key: `Region/Inside Region` · Source: [InsideRegionNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Regions/InsideRegionNode.cs)

A field: whether each element's position lies inside a region face in plan, and that face's "region" id (-1 outside). Faces are bucketed on a grid, so thousands of points stay quick. Position defaults to the elements' own positions.

| Input | Kind | Default |
|---|---|---|
| Regions | Geometry |  |
| Position | Vector | (0, 0, 0) |

| Output | Kind |
|---|---|
| Inside | Bool |
| Region | Int |

### Land Use

Key: `Region/Land Use` · Source: [LandUseNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Regions/LandUseNode.cs)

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

### Lloyd Relax

Key: `Region/Lloyd Relax` · Source: [LloydRelaxNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Regions/LloydRelaxNode.cs)

Lloyd relaxation: moves each point to the centroid (in plan) of its Voronoi cell, Iterations times, so scattered seeds spread out evenly and Voronoi Regions made from them come out as even, rounded cells instead of slivers and giants. The cells are clipped to the same rectangle or Boundary hull as Voronoi Regions; points keep their height and attributes. Feed the result to Region/Voronoi Regions.

| Input | Kind | Default |
|---|---|---|
| Points | Geometry |  |
| Boundary Size | Vector | (20, 0, 20) |
| Boundary | Geometry |  |
| Iterations | Int | 3 |

| Output | Kind |
|---|---|
| Points | Geometry |

### Split Lots

Key: `Region/Split Lots` · Source: [SplitLotsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Regions/SplitLotsNode.cs)

Cuts each region into lots the way town parcels are cut: across its long axis (of its oriented bounding box) near the middle, again and again, until a lot's long side is at most Min Size or Max Depth is reached. Convex regions cut exactly; concave ones are approximated. New faces get fresh "region" ids, "parent" (the region they came from) and the parent's other face attributes.

| Input | Kind | Default |
|---|---|---|
| Regions | Geometry |  |
| Min Size | Float | 6 |
| Max Depth | Int | 4 |
| Seed | Int | 0 |
| Jitter | Float | 0.3 |
| Gap | Float | 0 |

| Output | Kind |
|---|---|
| Regions | Geometry |

### Voronoi Regions

Key: `Region/Voronoi Regions` · Source: [VoronoiRegionsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Regions/VoronoiRegionsNode.cs)

Voronoi cells of the seed points in plan, clipped to a rectangle (or the hull of a Boundary geometry), each shrunk by half the gap so paths run between them. Region faces: "region" is the seed's index, and the seed's point attributes are carried onto its face.

| Input | Kind | Default |
|---|---|---|
| Points | Geometry |  |
| Boundary Size | Vector | (20, 0, 20) |
| Boundary | Geometry |  |
| Gap | Float | 0 |

| Output | Kind |
|---|---|
| Regions | Geometry |

## Sample

### Geometry Proximity

Key: `Sample/Geometry Proximity` · Source: [GeometryProximityNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/World/GeometryProximityNode.cs)

The nearest point on a target's points, edges or faces to each element being evaluated, and how far it is. Edges are a mesh's edges and a curve's segments, so a path curve works as a target (keeping props off paths); points take every mesh, cloud and curve point. Plan (XZ) measures across the ground only, ignoring height, and Position is then the target's real point there. Is Valid is false when the target has nothing of that element (Distance is then huge, so "closer than" selects nothing).

| Input | Kind | Default |
|---|---|---|
| Target | Geometry |  |
| Source Position | Vector | (0, 0, 0) |

| Output | Kind |
|---|---|
| Position | Vector |
| Distance | Float |
| Is Valid | Bool |

| Setting | Options | Default |
|---|---|---|
| Target Element | Points, Edges, Faces | Faces |
| Plan (XZ) | on or off | off |

### Physics Raycast

Key: `Sample/Physics Raycast` · Source: [PhysicsRaycastNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/World/PhysicsRaycastNode.cs)

Raycast against the scene's colliders instead of a mesh in the graph, for placing things on whatever is already built (terrain, a ship, a planet's collider). Fields like Raycast's, cast when a geometry node reads them; triggers are ignored. The scene must have synced its transforms (Physics.SyncTransforms) for colliders moved this frame. Positions and directions are in the graph's space; the evaluator's LocalToWorld (the renderer's transform) places them in the world, and hits come back in the graph's space.

| Input | Kind | Default |
|---|---|---|
| Source Position | Vector | (0, 0, 0) |
| Ray Direction | Vector | (0, -1, 0) |
| Ray Length | Float | 100 |
| Layer Mask | Int | -1 |

| Output | Kind |
|---|---|
| Is Hit | Bool |
| Hit Position | Vector |
| Hit Normal | Vector |
| Hit Distance | Float |

### Planet Up

Key: `Sample/Planet Up` · Source: [PlanetUpNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/World/PlanetUpNode.cs)

Up on a round world: the unit direction from the planet's centre through each position, and the Euler rotation (degrees) turning +Y onto it, the same convention as Align Rotation to Vector, so Instance on Points stands things upright on a planet or a ring

| Input | Kind | Default |
|---|---|---|
| Centre | Vector | (0, 0, 0) |
| Position | Vector | (0, 0, 0) |

| Output | Kind |
|---|---|
| Up | Vector |
| Rotation | Vector |

### Raycast

Key: `Sample/Raycast` · Source: [RaycastNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/World/RaycastNode.cs)

Casts a ray from each element of the geometry being evaluated onto a target mesh, Blender's way: the outputs are fields, so the rays are cast when a geometry node (Set Position, Store Named Attribute) reads them, from its own elements. Source Position defaults to where each element is; the target is caught when this node runs. Attribute is a field on the target (its faces, or its points interpolated across the hit triangle) read back at each hit. Misses give zeros, as Blender's do: select on Is Hit.

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Target Geometry | Geometry |  |
| Attribute | Float | 0 |
| Source Position | Vector | (0, 0, 0) |
| Ray Direction | Vector | (0, -1, 0) |
| Ray Length | Float | 100 |

| Output | Kind |
|---|---|
| Is Hit | Bool |
| Hit Position | Vector |
| Hit Normal | Vector |
| Hit Distance | Float |
| Attribute | Float |

| Setting | Options | Default |
|---|---|---|
| Data Type | Float, Vector, Color | Float |
| Domain | Face, Point | Face |

### Sample Index

Key: `Sample/Sample Index` · Source: [SampleIndexNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/World/SampleIndexNode.cs)

Reads a field on another geometry at given indices: Value is evaluated on the target's domain when the node runs, Index (defaulting to each element's own index) on the geometry doing the reading. Out-of-range indices are clamped to the ends.

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Value | Float | 0 |
| Index | Int | 0 |

| Output | Kind |
|---|---|
| Value | Float |

| Setting | Options | Default |
|---|---|---|
| Data Type | Float, Int, Bool, Vector, Color | Float |
| Domain | Point, Face, Corner, Curve, Instance | Point |

### Sample Nearest

Key: `Sample/Sample Nearest` · Source: [SampleNearestNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/World/SampleNearestNode.cs)

The index of the target's nearest point or face to each element being evaluated, for Sample Index to read the target's attributes there (a colour from the nearest seed point, a region id from the nearest face)

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Sample Position | Vector | (0, 0, 0) |

| Output | Kind |
|---|---|
| Index | Int |

| Setting | Options | Default |
|---|---|---|
| Domain | Point, Face | Point |

## Terrain

### Biome At

Key: `Terrain/Biome At` · Source: [BiomeAtNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Terrain/BiomeAtNode.cs)

Which of the landscape's biomes (LandscapeMap) each element stands in, read at its position in the graph's space: Biome (its number) and Is (true where it's one of Biomes, "CityCore" or "Suburb, TownCentre"). For keeping a district's plots to its own ground, or anything else to its part of the map.

| Input | Kind | Default |
|---|---|---|
| Biomes | String | `Forest` |

| Output | Kind |
|---|---|
| Is | Bool |
| Biome | Int |

### Biome Cells

Key: `Terrain/Biome Cells` · Source: [BiomeCellsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Terrain/BiomeCellsNode.cs)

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

### Heightfield

Key: `Terrain/Heightfield` · Source: [HeightfieldNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Terrain/HeightfieldNode.cs)

Ground from fractal noise: a grid of Size, Vertices across, each point lifted by the noise (Blender's Noise Texture: Scale per metre, Detail octaves, Roughness) to between 0 and Height. Seed shifts where in the noise it reads, so each seed is different ground. The heights are kept as the point attribute "height" (0 to 1).

| Input | Kind | Default |
|---|---|---|
| Size X | Float | 40 |
| Size Y | Float | 40 |
| Vertices X | Int | 41 |
| Vertices Y | Int | 41 |
| Height | Float | 6 |
| Scale | Float | 0.06 |
| Detail | Float | 3 |
| Roughness | Float | 0.5 |
| Seed | Int | 0 |

| Output | Kind |
|---|---|
| Mesh | Geometry |

### Kerr Seeding

Key: `Terrain/Kerr Seeding` · Source: [KerrSeedingNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Terrain/KerrSeedingNode.cs)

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

### Slope

Key: `Terrain/Slope` · Source: [SlopeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Terrain/SlopeNode.cs)

How steep the surface is where each element sits: the angle in degrees between its normal and Up (0 on the level, 90 on a cliff). On a planet, connect Planet Up. For keeping trees off slopes, paths to the gentle ground.

| Input | Kind | Default |
|---|---|---|
| Up | Vector | (0, 1, 0) |

| Output | Kind |
|---|---|
| Angle | Float |

## Town

### Along Way

Key: `Town/Along Way` · Source: [AlongWayNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Town/AlongWayNode.cs)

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

Key: `Town/Plots Along Way` · Source: [PlotsAlongWayNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Town/PlotsAlongWayNode.cs)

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

Key: `Town/Ruin Wall` · Source: [RuinWallNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Town/RuinWallNode.cs)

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

Key: `Town/Stairs` · Source: [StairsNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Town/StairsNode.cs)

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

Key: `Town/Way` · Source: [WayNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Town/WayNode.cs)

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

Key: `Town/Worn Paving` · Source: [WornPavingNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Town/WornPavingNode.cs)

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

## Utility

### Align Rotation to Vector

Key: `Utility/Align Rotation to Vector` · Source: [AlignRotationToVectorNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/AlignRotationToVectorNode.cs)

The Euler rotation (degrees) that turns an axis onto a direction: for standing instances up along a normal

| Input | Kind | Default |
|---|---|---|
| Rotation | Vector | (0, 0, 0) |
| Vector | Vector | (0, 1, 0) |

| Output | Kind |
|---|---|
| Rotation | Vector |

| Setting | Options | Default |
|---|---|---|
| Axis | X, Y, Z | Y |

### Attribute Statistic

Key: `Utility/Attribute Statistic` · Source: [AttributeStatisticNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/AttributeStatisticNode.cs)

Min, max, mean and sum of a field over a geometry's domain, as single values

| Input | Kind | Default |
|---|---|---|
| Geometry | Geometry |  |
| Selection | Bool | true |
| Attribute | Float | 0 |

| Output | Kind |
|---|---|
| Mean | Float |
| Min | Float |
| Max | Float |
| Sum | Float |
| Range | Float |

| Setting | Options | Default |
|---|---|---|
| Domain | Point, Face, Corner, Curve, Instance | Point |

### Boolean Math

Key: `Utility/Boolean Math` · Source: [BooleanMathNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/BooleanMathNode.cs)

Logic on two true/false fields: And, Or, Not, Not And, Nor, Xor.

| Input | Kind | Default |
|---|---|---|
| A | Bool | false |
| B | Bool | false |

| Output | Kind |
|---|---|
| Result | Bool |

| Setting | Options | Default |
|---|---|---|
| Operation | And, Or, Not, Not And, Nor, Xor | And |

### Clamp

Key: `Utility/Clamp` · Source: [ClampNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/ClampNode.cs)

Keeps a value between Min and Max.

| Input | Kind | Default |
|---|---|---|
| Value | Float | 1 |
| Min | Float | 0 |
| Max | Float | 1 |

| Output | Kind |
|---|---|
| Result | Float |

### Combine XYZ

Key: `Utility/Combine XYZ` · Source: [CombineXyzNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/CombineXyzNode.cs)

Makes a vector from three numbers.

| Input | Kind | Default |
|---|---|---|
| X | Float | 0 |
| Y | Float | 0 |
| Z | Float | 0 |

| Output | Kind |
|---|---|
| Vector | Vector |

### Compare

Key: `Utility/Compare` · Source: [CompareNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/CompareNode.cs)

Compares A with B (less, greater, equal within Epsilon...) as a true/false field.

| Input | Kind | Default |
|---|---|---|
| A | Float | 0 |
| B | Float | 0 |
| Epsilon | Float | 0.001 |

| Output | Kind |
|---|---|
| Result | Bool |

| Setting | Options | Default |
|---|---|---|
| Operation | Less Than, Less Equal, Greater Than, Greater Equal, Equal, Not Equal | Less Than |

### Float to Integer

Key: `Utility/Float to Integer` · Source: [FloatToIntegerNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/FloatToIntegerNode.cs)

Turns a number into a whole number by rounding, floor, ceiling or truncation.

| Input | Kind | Default |
|---|---|---|
| Float | Float | 0 |

| Output | Kind |
|---|---|
| Integer | Int |

| Setting | Options | Default |
|---|---|---|
| Mode | Round, Floor, Ceil, Truncate | Round |

### Map Range

Key: `Utility/Map Range` · Source: [MapRangeNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/MapRangeNode.cs)

Maps a value from one range to another, clamped to the new range when Clamp is on.

| Input | Kind | Default |
|---|---|---|
| Value | Float | 1 |
| From Min | Float | 0 |
| From Max | Float | 1 |
| To Min | Float | 0 |
| To Max | Float | 1 |
| Clamp | Bool | true |

| Output | Kind |
|---|---|
| Result | Float |

### Math

Key: `Utility/Math` · Source: [MathNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/MathNode.cs)

Arithmetic and functions on numbers (add, multiply, power, minimum, modulo, sine...), per element when the inputs are fields.

| Input | Kind | Default |
|---|---|---|
| A | Float | 0.5 |
| B | Float | 0.5 |
| C | Float | 0 |
| Clamp | Bool | false |

| Output | Kind |
|---|---|
| Value | Float |

| Setting | Options | Default |
|---|---|---|
| Operation | Add, Subtract, Multiply, Divide, Multiply Add, Power, Logarithm, Square Root, Absolute, Exponent, Minimum, Maximum, Less Than, Greater Than, Sign, Round, Floor, Ceil, Truncate, Fraction, Modulo, Wrap, Snap, Ping-Pong, Sine, Cosine, Tangent, Arcsine, Arccosine, Arctangent, Arctan2, To Radians, To Degrees, Smooth Minimum, Smooth Maximum | Add |

### Mix

Key: `Utility/Mix` · Source: [MixNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/MixNode.cs)

Mixes two values by a factor: floats, vectors or colours (the setting picks the kind)

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Factor | Float | 0.5 |
| A | Float | 0 |
| B | Float | 1 |

| Output | Kind |
|---|---|
| Result | Float |

| Setting | Options | Default |
|---|---|---|
| Type | Float, Vector, Color | Float |

### Reroute

Key: `Utility/Reroute` · Source: [RerouteNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/RerouteNode.cs)

A dot on a wire whose only job is tidying the wiring (Shader Graph's Redirect, Blender's Reroute): it passes its input through untouched. Its Type follows the wire it was put on, so it carries any kind of value.

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Input | Float | 0 |

| Output | Kind |
|---|---|
| Output | Float |

| Setting | Options | Default |
|---|---|---|
| Type | Float, Int, Bool, Vector, Color, String, Geometry, Object | Float |

### Rotate Euler

Key: `Utility/Rotate Euler` · Source: [RotateEulerNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/RotateEulerNode.cs)

Euler rotation of a random turn about one axis: the usual "spin each instance a bit"

| Input | Kind | Default |
|---|---|---|
| Rotation | Vector | (0, 0, 0) |
| Axis | Vector | (0, 1, 0) |
| Angle | Float | 0 |
| Local | Bool | true |

| Output | Kind |
|---|---|
| Rotation | Vector |

### Separate XYZ

Key: `Utility/Separate XYZ` · Source: [SeparateXyzNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/SeparateXyzNode.cs)

Splits a vector into its X, Y and Z.

| Input | Kind | Default |
|---|---|---|
| Vector | Vector | (0, 0, 0) |

| Output | Kind |
|---|---|
| X | Float |
| Y | Float |
| Z | Float |

### Switch

Key: `Utility/Switch` · Source: [SwitchNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/SwitchNode.cs)

Picks one of two inputs per element (any kind: the setting picks the port type)

*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*

| Input | Kind | Default |
|---|---|---|
| Switch | Bool | false |
| False | Float | 0 |
| True | Float | 0 |

| Output | Kind |
|---|---|
| Output | Float |

| Setting | Options | Default |
|---|---|---|
| Type | Float, Int, Bool, Vector, Color, String, Geometry, Object | Float |

### Vector Math

Key: `Utility/Vector Math` · Source: [VectorMathNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/VectorMathNode.cs)

Arithmetic on vectors (add, cross and dot products, length, normalise, distance...): vector results in Vector, numbers in Value.

| Input | Kind | Default |
|---|---|---|
| A | Vector | (0, 0, 0) |
| B | Vector | (0, 0, 0) |
| C | Vector | (0, 0, 0) |
| Scale | Float | 1 |

| Output | Kind |
|---|---|
| Vector | Vector |
| Value | Float |

| Setting | Options | Default |
|---|---|---|
| Operation | Add, Subtract, Multiply, Divide, Multiply Add, Cross Product, Project, Reflect, Dot Product, Distance, Length, Scale, Normalize, Absolute, Minimum, Maximum, Floor, Ceil, Fraction, Modulo, Wrap, Snap, Sine, Cosine | Add |

### Vector Rotate

Key: `Utility/Vector Rotate` · Source: [VectorRotateNode.cs](../../Assets/Scripts/GeometryNodes/Nodes/Utility/VectorRotateNode.cs)

Rotates a vector about an axis through Center by Angle degrees.

| Input | Kind | Default |
|---|---|---|
| Vector | Vector | (0, 0, 0) |
| Center | Vector | (0, 0, 0) |
| Axis | Vector | (0, 1, 0) |
| Angle | Float | 0 |

| Output | Kind |
|---|---|
| Vector | Vector |
