# Geometry Nodes: porting to another engine

For a parallel implementation outside Unity (Majeric's Ada3D). It says what a port must match for graphs to give the
same results, which nodes port as they are, and which belong to Unity or to Heliopause. Each node's ports, kinds,
defaults and settings are in the generated references, [reference.md](reference.md) (the package) and
[reference-heliopause.md](reference-heliopause.md) (the game); the guide to the system is [README.md](README.md).

**171 node types:** 123 core (pure geometry, port as they are), 16 bound to Unity (colliders, lights, LOD, assets,
the physics scene, time: map each to Ada3D's own), 28 Heliopause content (building grammar, towns, ruins; portable
geometry, but the game's), and 4 that read Heliopause's own data (planet ground, climate, the Landscape map).

## The model a port has to match

**Geometry** is up to four optional parts, carried together along a link and merged part by part by Join:

| Part | Data | Domains |
|---|---|---|
| Mesh | point positions; faces as n-gons (corner lists: `Corners`, with `FaceStart` and `FaceSize`), not triangles | Point, Face, Corner |
| Points | positions | Point |
| Curves | poly splines: point positions, `SplineStart`, `SplineSize`, `Cyclic` per spline | Point, Curve (a whole spline) |
| Instances | a transform each (4x4), plus a reference into a list of geometries | Instance |

Plus, in Unity: colliders, point lights, anchors (named points) and moving pieces. A port can carry the same lists,
or anchors only.

**Attributes** are named arrays on a domain, of kind Float, Int, Bool, Vector (3 floats), Color (RGBA) or String.
Names that mean something to nodes: `id` (randomness, see below), `material` (face, the material index), `rotation`
(point, Euler degrees, read by Instance on Points when its Rotation is unlinked), `region` (face, an int, for the
region nodes), `radius` (curve points), `color` (the vertex colour the renderer draws).

**Fields.** Every input except geometry is a field: a constant, or a function evaluated per element on the domain of
the node that uses it (think `Func<FieldContext, T[]>`, where the context is the geometry, the domain and the count).
Nothing is evaluated until a node asks, so the same field gives different arrays on different geometry. A port must
keep this lazy, per-use evaluation: it is what makes Position, Normal and Index mean "this element's".

**Reading across domains** (Named Attribute and the inputs that read attributes):
- an attribute on the asked domain is read as it is;
- a point attribute read on faces or corners goes through each corner's point (a face averages its corners);
- a face attribute read on points is averaged over the faces round each point, and a Bool is true where any is;
- Position on each domain: the point; a face's centre; a corner's point; a spline's mean point; an instance's
  translation;
- Normal: a face's normal on faces and corners; on curve points the parallel-transport frame's normal (it starts as
  close to world up as it can); on instances the transform's up;
- on a geometry with more than one part, the Point domain is the mesh's points if it has any, else the point cloud's,
  else the curves'. Keep this order.

**Conventions.** Unity's: left-handed, **Y up**, metres. Rotations are Euler angles in degrees as a vector, applied
in Unity's order (Z, then X, then Y). Regions and building plans lie in XZ, facing +Y; footprints are
cyclic curves, counter-clockwise, as Building/Footprint makes them; "forward" in the game's graphs is +Z. If Ada3D is right-handed or Z-up, convert
at the boundary (import and export) and keep the nodes' maths in this frame; otherwise every node that assumes "up"
and plans in XZ (regions, Heightfield, Slope, Planet Up, the building grammar, scatter) has to change.

**Determinism** is the part to copy exactly, or every seeded graph comes out different. The code is
[Noise.cs](../../Assets/Scripts/GeometryNodes/Noise.cs).

```
Hash(uint x):  x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16   (uint32, wrapping)
Hash(a, b)    = Hash((uint)a * 0x9E3779B1  ^  Hash((uint)b + 0x632BE5AB))
Hash(a, b, c) = Hash(Hash(a, b)  ^  Hash((uint)c + 0x1B873593))
Value(id, seed, salt = 0) = (Hash(id, seed, salt) & 0xFFFFFF) / 16777216.0      // [0, 1), 24 bits
Range(id, seed, min, max, salt) = min + (max - min) * Value(id, seed, salt)
Vector(id, seed, min, max) = (Range(..., salt 1), Range(..., salt 2), Range(..., salt 3))
Stream(seed): state = Hash((uint)seed + 0x9E3779B9); Next(): state = Hash(state + 0x9E3779B9)   (Poisson and similar)
```

- **Random Value** hashes each element's ID with the Seed. Its ID input, if linked, else the element's `id`
  attribute, else its index; then salted by the ID set on the node, so two Random Values with the same seed differ.
- **Noise Texture** is 3D Perlin gradient noise with fractal octaves:
  - 16 gradients, in this order (the hash picks one by index): (1,1,0) (−1,1,0) (1,−1,0) (−1,−1,0) (1,0,1) (−1,0,1)
    (1,0,−1) (−1,0,−1) (0,1,1) (0,−1,1) (0,1,−1) (0,−1,−1) (1,1,0) (−1,1,0) (0,−1,1) (0,−1,−1), chosen by
    `Hash(x, y, z) & 15` at each lattice corner;
  - fade 6t⁵ − 15t⁴ + 10t³ and a trilinear blend;
  - fractal: Detail is the octave count, its fraction weighting the last octave; Roughness is the gain, Lacunarity the
    frequency step; the sum is normalised by the weights and mapped from [−1, 1] to [0, 1];
  - the colour output samples three copies, offset by (0, 0, 0), (31.7, 17.3, 5.1) and (−9.2, 43.9, 27.5).
- Floats are 32-bit throughout. Bit-exact matches need the same operation order; close is the realistic goal for
  anything iterative (relaxation, merging by distance).

**Graphs.** A node's type key is its menu path (`Mesh/Cube`), saved in graph assets and never renamed; ports are
matched by name, case-sensitive. The group nodes (Node Group, Repeat, For Each Region, Group Input and Output, Get and
Set Context) are part of the core. Graph assets are Unity ScriptableObjects; to share graphs between the two
programs, the simplest common format is the GraphBuilder calls themselves (`Node(key).Set(port, value).From(node,
out, in)`), which a small JSON of nodes, values, settings and links can carry.

**The examples are the conformance suite.** Each example graph in `Assets/Scripts/GeometryNodes/ExampleGraphs*.cs`
and its tests (`Assets/Scripts/GeometryNodes/Editor/`) builds a known result. Running the same graphs in Ada3D and
comparing counts (points, faces, instances) and bounds is the quickest way to find a node that disagrees.

## Every node, sorted for a port

**Core:** ports as it is. **Unity:** an engine feature; the note says what to map it to. **Game:** Heliopause's
content (its town grammar, ruins, ways), portable geometry but specific to the game; port it if Ada3D wants the same
buildings. **Game, host-bound:** reads Heliopause's own data and needs an equivalent source. Click a name for its
ports.

### Attribute

| Node | Port? | What it does |
|---|---|---|
| [Capture Attribute](reference.md#capture-attribute) `Attribute/Capture Attribute` | Core | Evaluates a field on the geometry now and hands back a field that reads the stored result, so a value computed before a change (a position before... |
| [Remove Named Attribute](reference.md#remove-named-attribute) `Attribute/Remove Named Attribute` | Core | Removes the attribute with this name from every domain of the geometry (mesh, points, curves, instances) |
| [Store Named Attribute](reference.md#store-named-attribute) `Attribute/Store Named Attribute` | Core | Writes a field into a named attribute of the chosen domain, so later nodes (or the output) can read it |

### Curve

| Node | Port? | What it does |
|---|---|---|
| [Curve Circle](reference.md#curve-circle) `Curve/Curve Circle` | Core | A circle in the XZ plane (so it lies on the ground) |
| [Curve From Points](reference.md#curve-from-points) `Curve/Curve From Points` | Core | A poly curve through points typed as text ("x,y,z |
| [Curve Intersections](reference.md#curve-intersections) `Curve/Curve Intersections` | Core | The points where curves cross in plan (XZ, heights ignored, so a skywalk crosses the path under it) |
| [Curve Length](reference.md#curve-length) `Curve/Curve Length` | Core | The total length of a curve's splines (a cyclic spline counts its closing segment) |
| [Curve Line](reference.md#curve-line) `Curve/Curve Line` | Core | A straight curve from Start to End, with Resolution evenly spaced points |
| [Curve Spiral](reference.md#curve-spiral) `Curve/Curve Spiral` | Core | A spiral rising up Y: Rotations turns from Start Radius to End Radius over Height |
| [Curve to Mesh](reference.md#curve-to-mesh) `Curve/Curve to Mesh` | Core | Sweeps a profile (a curve in the XY plane, Z along the path) along each spline, scaled by the "radius" point attribute when there is one |
| [Curve to Points](reference.md#curve-to-points) `Curve/Curve to Points` | Core | Points along each curve (Count per spline, one every Length, or the curve's own points), with each point's tangent, normal and rotation as outputs |
| [Fill Curve](reference.md#fill-curve) `Curve/Fill Curve` | Core | Fills each spline's outline |
| [Fillet Curve](reference.md#fillet-curve) `Curve/Fillet Curve` | Core | Rounds each corner of a poly curve into a circular arc of Count points whose ends touch the two legs |
| [Offset Curve](reference.md#offset-curve) `Curve/Offset Curve` | Core | Moves a curve sideways |
| [Points to Curve](reference.md#points-to-curve) `Curve/Points to Curve` | Core | Points in order become a poly spline (the curve of a scattered path, a mesh's outline) |
| [Quadratic Bezier](reference.md#quadratic-bezier) `Curve/Quadratic Bezier` | Core | A quadratic Bezier curve as a poly line |
| [Quadrilateral](reference.md#quadrilateral) `Curve/Quadrilateral` | Core | A closed four-sided curve in the XY plane (Curve to Mesh's profile plane), centred |
| [Resample Curve](reference.md#resample-curve) `Curve/Resample Curve` | Core | Rebuilds each spline with Count evenly spaced points (or one every Length), blending the point attributes between the old points |
| [Reverse Curve](reference.md#reverse-curve) `Curve/Reverse Curve` | Core | Runs the selected splines the other way |
| [Sample Curve](reference.md#sample-curve) `Curve/Sample Curve` | Core | The position, tangent and normal at a factor or length along a curve, as fields |
| [Set Curve Radius](reference.md#set-curve-radius) `Curve/Set Curve Radius` | Core | Sets the `radius` attribute of the selected curve points (Curve to Mesh scales its profile by it) |
| [Trim Curve](reference.md#trim-curve) `Curve/Trim Curve` | Core | Keeps the part of each spline between Start and End (factors 0..1 or lengths from the start), with new end points interpolated, attributes included |

### Geometry

| Node | Port? | What it does |
|---|---|---|
| [Anchor](reference.md#anchor) `Geometry/Anchor` | Core | A named point the game finds a part by (a seat's eye, a trigger zone's centre, the ladder's top), carried with the geometry without adding to it |
| [Bounding Box](reference.md#bounding-box) `Geometry/Bounding Box` | Core | The geometry's axis-aligned bounds, as a box mesh and as its Min and Max corners |
| [Box Collider](reference.md#box-collider) `Geometry/Box Collider` | Unity | Adds a box collider fitted to the geometry's bounds (grown by Padding on each side). A physics shape carried with the geometry: map to Ada3D's collision shapes, or drop |
| [Capsule Collider](reference.md#capsule-collider) `Geometry/Capsule Collider` | Unity | Adds a capsule collider along X, Y or Z, fitted to the bounds or sized by Radius and Height. As Box Collider |
| [Convex Mesh Collider](reference.md#convex-mesh-collider) `Geometry/Convex Mesh Collider` | Unity | Adds a convex mesh collider made from the geometry. As Box Collider (a convex hull) |
| [Cylinder Collider](reference.md#cylinder-collider) `Geometry/Cylinder Collider` | Unity | Unity has no cylinder collider, so this is a convex mesh collider shaped as a low-poly cylinder. As Box Collider (a convex low-poly cylinder, since Unity has no cylinder shape) |
| [Delete Geometry](reference.md#delete-geometry) `Geometry/Delete Geometry` | Core | Deletes the selected elements of a domain |
| [Join Geometry](reference.md#join-geometry) `Geometry/Join Geometry` | Core | Joins geometries into one |
| [Level of Detail](reference.md#level-of-detail) `Geometry/Level of Detail` | Unity | Levels of detail. Renderer LOD switching by camera distance: map to Ada3D's LOD, or keep only Near |
| [Merge by Distance](reference.md#merge-by-distance) `Geometry/Merge by Distance` | Core | Welds selected mesh or cloud points closer than Distance into one |
| [Mesh Collider](reference.md#mesh-collider) `Geometry/Mesh Collider` | Unity | Adds a mesh collider made from the geometry, convex or not. As Box Collider (a triangle-mesh shape) |
| [Named Object](reference.md#named-object) `Geometry/Named Object` | Unity | Makes the incoming mesh its own object with this name in the output (the ship's Front Window, which the game hides while piloting), instead of.... Splits a mesh out as its own named scene object: map to a named output object |
| [Non-convex Mesh Collider](reference.md#non-convex-mesh-collider) `Geometry/Non-convex Mesh Collider` | Unity | Adds a non-convex mesh collider made from the geometry. As Mesh Collider |
| [Point Light](reference.md#point-light) `Geometry/Point Light` | Unity | Adds real point lights to the geometry (the game allows no fake glows). A light carried with the geometry: map to Ada3D's point lights |
| [Separate Geometry](reference.md#separate-geometry) `Geometry/Separate Geometry` | Core | Splits the geometry by a selection on the chosen domain |
| [Set Position](reference.md#set-position) `Geometry/Set Position` | Core | Moves points |
| [Sphere Collider](reference.md#sphere-collider) `Geometry/Sphere Collider` | Unity | Adds a sphere collider fitted round the bounds or of a set Radius, plus Padding. As Box Collider |
| [Split to Instances](reference.md#split-to-instances) `Geometry/Split to Instances` | Core | Splits a mesh's faces (or a point cloud's points) into one instance per Group ID, as Blender's Split to Instances |
| [Terrain Collider](reference.md#terrain-collider) `Geometry/Terrain Collider` | Unity | Adds a terrain collider for a TerrainData asset at Position. Unity TerrainData only: skip |
| [Transform](reference.md#transform) `Geometry/Transform` | Core | Moves, rotates (Euler degrees) and scales the whole geometry |
| [Wheel Collider](reference.md#wheel-collider) `Geometry/Wheel Collider` | Unity | Place under a vehicle Rigidbody to use Unity's suspension and tyre simulation. Unity's vehicle suspension only: skip |

### Group

| Node | Port? | What it does |
|---|---|---|
| [For Each Region](reference.md#for-each-region) `Group/For Each Region` | Core | Runs the Graph once per region and joins what the runs make |
| [Get Context](reference.md#get-context) `Group/Get Context` | Core | Reads a value Set Context gave the nodes beneath it, by name |
| [Group Input](reference.md#group-input) `Group/Group Input` | Core | The graph's exposed parameters as outputs |
| [Group Output](reference.md#group-output) `Group/Group Output` | Core | The graph's result |
| [Node Group](reference.md#node-group) `Group/Node Group` | Core | Another graph used as a node |
| [Repeat](reference.md#repeat) `Group/Repeat` | Core | Runs the Graph Iterations times, each run's Geometry output fed into the next run's "Geometry" input, with "Iteration" (0, 1, ...) when the body... |
| [Set Context](reference.md#set-context) `Group/Set Context` | Core | Sets a named value for everything evaluated beneath it (see GraphContext) |

### Input

| Node | Port? | What it does |
|---|---|---|
| [Boolean](reference.md#boolean) `Input/Boolean` | Core | A constant true or false |
| [Collection Info](reference.md#collection-info) `Input/Collection Info` | Unity | A small collection of project meshes or prefabs as instances (one per object set, at the origin), and Pick. A set of Unity assets as instances: map to an Ada3D asset list |
| [Color](reference.md#color) `Input/Color` | Core | A constant colour |
| [Curve Tangent](reference.md#curve-tangent) `Input/Curve Tangent` | Core | The direction a curve runs at each of its points (unit length), as Blender's Curve Tangent |
| [Domain Size](reference.md#domain-size) `Input/Domain Size` | Core | How many points, faces, splines and instances the geometry has |
| [ID](reference.md#id) `Input/ID` | Core | The "id" attribute when the geometry has one (scattered points keep theirs through instancing), else the index |
| [Index](reference.md#index) `Input/Index` | Core | Each element's index on the domain it is read on (a field) |
| [Integer](reference.md#integer) `Input/Integer` | Core | A constant whole number |
| [Named Attribute](reference.md#named-attribute) `Input/Named Attribute` | Core | Reads an attribute by name as a field of the chosen type, and whether it exists on the domain read |
| [Noise Texture](reference.md#noise-texture) `Input/Noise Texture` | Core | Fractal noise as a field |
| [Normal](reference.md#normal) `Input/Normal` | Core | Each element's normal (a field) |
| [Object Info](reference.md#object-info) `Input/Object Info` | Unity | A project mesh or a prefab or scene object as geometry (triangles become faces. Reads a Unity mesh, prefab or scene object: map to Ada3D asset references |
| [Position](reference.md#position) `Input/Position` | Core | Each element's position (a field) |
| [Radius](reference.md#radius) `Input/Radius` | Core | The "radius" of curve points or points (Set Curve Radius, Mesh to Points), as Blender's Radius |
| [Random Value](reference.md#random-value) `Input/Random Value` | Core | A random value per element, hashed from its ID and the Seed |
| [Scene Time](reference.md#scene-time) `Input/Scene Time` | Unity | The scene's clock in seconds, for a graph that moves its own pieces (a tram on its track, a turbine turning). The host's clock (a Live input): map to Ada3D's time |
| [Spline Parameter](reference.md#spline-parameter) `Input/Spline Parameter` | Core | Where a curve point is along its spline |
| [String](reference.md#string) `Input/String` | Core | A constant piece of text |
| [Value](reference.md#value) `Input/Value` | Core | A constant number |
| [Value List](reference.md#value-list) `Input/Value List` | Core | A list of numbers typed as text ("0.5 1 0.25 ..."; spaces, commas or semicolons) as a field |
| [Vector](reference.md#vector) `Input/Vector` | Core | A constant vector |

### Mesh

| Node | Port? | What it does |
|---|---|---|
| [Bevel](reference.md#bevel) `Mesh/Bevel` | Core | Chamfers (Segments 1) or rounds every edge of a mesh by Width (see Bevel) |
| [Boolean](reference.md#boolean) `Mesh/Boolean` | Core | Union, Difference or Intersect of closed meshes (see Csg) |
| [Cone](reference.md#cone) `Mesh/Cone` | Core | A cone or truncated cone standing on Y, Depth tall and centred, with selections of its top, side and bottom faces |
| [Cube](reference.md#cube) `Mesh/Cube` | Core | A box of the given Size, centred on the origin |
| [Cylinder](reference.md#cylinder) `Mesh/Cylinder` | Core | A cylinder standing on Y, Depth tall and centred, with selections of its top, side and bottom faces |
| [Duplicate Elements](reference.md#duplicate-elements) `Mesh/Duplicate Elements` | Core | Copies the selected faces Amount times each, as separate faces with their own points (Blender's Duplicate Elements on faces |
| [Extrude Edges](reference.md#extrude-edges) `Mesh/Extrude Edges` | Core | Extrudes edges into walls, as Blender's Extrude Mesh in Edges mode |
| [Extrude Faces](reference.md#extrude-faces) `Mesh/Extrude Faces` | Core | Moves the selected faces by Offset x Offset Scale, building side walls |
| [Flip Faces](reference.md#flip-faces) `Mesh/Flip Faces` | Core | Turns the selected faces inside out (their winding reversed), on the mesh and, as Blender's does, on the meshes of its instances |
| [Grid](reference.md#grid) `Mesh/Grid` | Core | A flat grid in the XZ plane (Unity's ground plane), centred, with uv 0..1 on its corners |
| [Ico Sphere](reference.md#ico-sphere) `Mesh/Ico Sphere` | Core | A sphere of triangles, refined Subdivisions times (0 to 6) |
| [Inset Faces](reference.md#inset-faces) `Mesh/Inset Faces` | Core | Insets each selected face by Thickness (and moves it out by Depth), ringing it with new faces |
| [Lattice Mast](reference.md#lattice-mast) `Mesh/Lattice Mast` | Core | A lattice mast standing on the origin |
| [Mesh From Text](reference.md#mesh-from-text) `Mesh/Mesh From Text` | Core | A mesh typed as text, for a hand-made cage or a shape measured elsewhere |
| [Mesh to Points](reference.md#mesh-to-points) `Mesh/Mesh to Points` | Core | A point cloud at the mesh's vertices or face centres, carrying their attributes, normals and rotations |
| [Mirror](reference.md#mirror) `Mesh/Mirror` | Core | Reflects the geometry across a plane through the origin, optionally alongside the original |
| [Points](reference.md#points) `Mesh/Points` | Core | A single point cloud point (or several, with Count) at a position |
| [Revolve](reference.md#revolve) `Mesh/Revolve` | Core | A profile curve turned about an axis through the origin (Blender's Spin, a lathe) |
| [Scale Faces](reference.md#scale-faces) `Mesh/Scale Faces` | Core | Scales the selected faces about their own centres (individual), for broken tops and shrunken rubble |
| [Set Color](reference.md#set-color) `Mesh/Set Color` | Core | The vertex colour on output |
| [Set Material](reference.md#set-material) `Mesh/Set Material` | Core | Sets the material index (face attribute `material`) of the selected faces |
| [Set Shade Smooth](reference.md#set-shade-smooth) `Mesh/Set Shade Smooth` | Core | Marks faces to be shaded smooth (Blender's Set Shade Smooth) |
| [Subdivide Mesh](reference.md#subdivide-mesh) `Mesh/Subdivide Mesh` | Core | Splits every face into smaller ones, Level times (0 to 6), without smoothing |
| [Subdivision Surface](reference.md#subdivision-surface) `Mesh/Subdivision Surface` | Core | Catmull-Clark subdivision, as Blender's Subdivision Surface |
| [Triangulate](reference.md#triangulate) `Mesh/Triangulate` | Core | Splits every polygon into triangles |
| [UV Sphere](reference.md#uv-sphere) `Mesh/UV Sphere` | Core | A sphere of Segments around and Rings from pole to pole |

### Plant

| Node | Port? | What it does |
|---|---|---|
| [Jagged Skirt](reference.md#jagged-skirt) `Plant/Jagged Skirt` | Core | One tier of a conifer at the origin |
| [Leaflets](reference.md#leaflets) `Plant/Leaflets` | Core | Leaflets along each spline of a curve, as on a palm frond or a fern |
| [Tree](reference.md#tree) `Plant/Tree` | Core | A low-poly tree of one of eight species, about Height tall, standing on y = 0: flat-shaded facets, vertex colours (two or three greens so the leaf... |

### Point

| Node | Port? | What it does |
|---|---|---|
| [Distribute Points on Faces](reference.md#distribute-points-on-faces) `Point/Distribute Points on Faces` | Core | Scatters points over the selected faces |
| [Geometry to Points](reference.md#geometry-to-points) `Point/Geometry to Points` | Core | Copies points into a point cloud from any geometry (instances' origins, curve points, mesh points) |
| [Hero Score](reference.md#hero-score) `Point/Hero Score` | Core | A hero's score that keeps it where people will see it (to-do gn-hero-score |
| [Instance on Points](reference.md#instance-on-points) `Point/Instance on Points` | Core | An instance of the Instance geometry (or a project mesh or prefab) at every point |
| [Pick Heroes](reference.md#pick-heroes) `Point/Pick Heroes` | Core | A place's hero item (Majeric, 2026-10-01: "what's the hero item? Why am I here?") |
| [Realize Instances](reference.md#realize-instances) `Point/Realize Instances` | Core | Bakes instances into real mesh, points and curves (prefab instances stay as they are) |
| [Rows on Revolve](reference.md#rows-on-revolve) `Point/Rows on Revolve` | Core | Points in rows round a surface of revolution about +Y (Mesh/Revolve's Y axis, its Profile in XY: x out, y up) |
| [Transform Instances](reference.md#transform-instances) `Point/Transform Instances` | Core | Moves, turns and scales each instance about its own origin (or in its parent's frame with Local off) |

### Region

| Node | Port? | What it does |
|---|---|---|
| [Footprint Exclusion](reference.md#footprint-exclusion) `Region/Footprint Exclusion` | Core | Deletes points (or instances, or mesh points) that fall inside a footprint face in plan, or within Margin of a footprint face's edges or a... |
| [Grid Regions](reference.md#grid-regions) `Region/Grid Regions` | Core | A grid of lots centred on the origin, streets of width Gap between them (and half a street round the edge, as Voronoi Regions leaves) |
| [Inside Region](reference.md#inside-region) `Region/Inside Region` | Core | A field |
| [Lloyd Relax](reference.md#lloyd-relax) `Region/Lloyd Relax` | Core | Lloyd relaxation |
| [Split Lots](reference.md#split-lots) `Region/Split Lots` | Core | Cuts each region into lots the way town parcels are cut |
| [Voronoi Regions](reference.md#voronoi-regions) `Region/Voronoi Regions` | Core | Voronoi cells of the seed points in plan, clipped to a rectangle (or the hull of a Boundary geometry), each shrunk by half the gap so paths run... |

### Sample

| Node | Port? | What it does |
|---|---|---|
| [Geometry Proximity](reference.md#geometry-proximity) `Sample/Geometry Proximity` | Core | The nearest point on a target's points, edges or faces to each element being evaluated, and how far it is |
| [Physics Raycast](reference.md#physics-raycast) `Sample/Physics Raycast` | Unity | Raycast against the scene's colliders instead of a mesh in the graph, for placing things on whatever is already built (terrain, a ship, a planet's.... Raycasts the engine's physics scene: map to Ada3D's scene queries |
| [Planet Up](reference.md#planet-up) `Sample/Planet Up` | Core | Up on a round world |
| [Raycast](reference.md#raycast) `Sample/Raycast` | Core | Casts a ray from each element of the geometry being evaluated onto a target mesh, Blender's way |
| [Sample Index](reference.md#sample-index) `Sample/Sample Index` | Core | Reads a field on another geometry at given indices |
| [Sample Nearest](reference.md#sample-nearest) `Sample/Sample Nearest` | Core | The index of the target's nearest point or face to each element being evaluated, for Sample Index to read the target's attributes there (a colour... |

### Terrain

| Node | Port? | What it does |
|---|---|---|
| [Heightfield](reference.md#heightfield) `Terrain/Heightfield` | Core | Ground from fractal noise |
| [Slope](reference.md#slope) `Terrain/Slope` | Core | How steep the surface is where each element sits |

### Utility

| Node | Port? | What it does |
|---|---|---|
| [Align Rotation to Vector](reference.md#align-rotation-to-vector) `Utility/Align Rotation to Vector` | Core | The Euler rotation (degrees) that turns an axis onto a direction |
| [Attribute Statistic](reference.md#attribute-statistic) `Utility/Attribute Statistic` | Core | Min, max, mean and sum of a field over a geometry's domain, as single values |
| [Boolean Math](reference.md#boolean-math) `Utility/Boolean Math` | Core | Logic on two true/false fields |
| [Clamp](reference.md#clamp) `Utility/Clamp` | Core | Keeps a value between Min and Max |
| [Color Ramp](reference.md#color-ramp) `Utility/Color Ramp` | Core | Blender's Color Ramp |
| [Combine XYZ](reference.md#combine-xyz) `Utility/Combine XYZ` | Core | Makes a vector from three numbers |
| [Compare](reference.md#compare) `Utility/Compare` | Core | Compares A with B (less, greater, equal within Epsilon...) as a true/false field |
| [Float to Integer](reference.md#float-to-integer) `Utility/Float to Integer` | Core | Turns a number into a whole number by rounding, floor, ceiling or truncation |
| [Map Range](reference.md#map-range) `Utility/Map Range` | Core | Maps a value from one range to another, clamped to the new range when Clamp is on |
| [Math](reference.md#math) `Utility/Math` | Core | Arithmetic and functions on numbers (add, multiply, power, minimum, modulo, sine...), per element when the inputs are fields |
| [Mix](reference.md#mix) `Utility/Mix` | Core | Mixes two values by a factor |
| [Reroute](reference.md#reroute) `Utility/Reroute` | Core | A dot on a wire whose only job is tidying the wiring (Shader Graph's Redirect, Blender's Reroute) |
| [Rotate Euler](reference.md#rotate-euler) `Utility/Rotate Euler` | Core | Euler rotation of a random turn about one axis |
| [Separate XYZ](reference.md#separate-xyz) `Utility/Separate XYZ` | Core | Splits a vector into its X, Y and Z. |
| [Switch](reference.md#switch) `Utility/Switch` | Core | Picks one of two inputs per element (any kind |
| [Vector Math](reference.md#vector-math) `Utility/Vector Math` | Core | Arithmetic on vectors (add, cross and dot products, length, normalise, distance...) |
| [Vector Rotate](reference.md#vector-rotate) `Utility/Vector Rotate` | Core | Rotates a vector about an axis through Center by Angle degrees |

### Building (Heliopause)

| Node | Port? | What it does |
|---|---|---|
| [Barrel Vault](reference-heliopause.md#barrel-vault) `Building/Barrel Vault` | Game | The grammar's barrel vault (TownGrammar.Vault |
| [Crown](reference-heliopause.md#crown) `Building/Crown` | Game | The grammar's three tower crowns (TownGrammar.Crown) on each roof outline |
| [Doors](reference-heliopause.md#doors) `Building/Doors` | Game | The grammar's doors (TownGrammar.Door) |
| [Floors](reference-heliopause.md#floors) `Building/Floors` | Game | The town grammar's floors on each footprint curve |
| [Footprint](reference-heliopause.md#footprint) `Building/Footprint` | Game | A building's footprint outline, the town grammar's shapes |
| [Foundation](reference-heliopause.md#foundation) `Building/Foundation` | Game | Stands a building on uneven ground, the way Fair Weather's generator does |
| [Inset Sweep](reference-heliopause.md#inset-sweep) `Building/Inset Sweep` | Game | A profile swept round a footprint, the way a leaning cob wall or a roof's rim is made |
| [Plant Rim](reference-heliopause.md#plant-rim) `Building/Plant Rim` | Game | Planting spots round a building (TownGrammar.PlantRim and FootBed) |
| [Plot Frame](reference-heliopause.md#plot-frame) `Building/Plot Frame` | Game | A plot's frame, for building something at the origin and setting it on the plot |
| [Prism](reference-heliopause.md#prism) `Building/Prism` | Game | The town grammar's basic mass (TownGrammar.Prism and Rim) |
| [Roof Garden](reference-heliopause.md#roof-garden) `Building/Roof Garden` | Game | The grammar's roofs (TownGrammar.RoofGarden and Terrace) on each roof outline, at the outline's height (Floors' Roof) |
| [Row Units](reference-heliopause.md#row-units) `Building/Row Units` | Game | A terrace row's plan (TownGrammar.TerraceRow) |
| [Settle on Ground](reference-heliopause.md#settle-on-ground) `Building/Settle on Ground` | Game | Sets loose pieces (garden props, posts, beds, walls, shrubs) on uneven ground one by one, as Foundation does for a building (to-do... |

### Region (Heliopause)

| Node | Port? | What it does |
|---|---|---|
| [Land Use](reference-heliopause.md#land-use) `Region/Land Use` | Game | Tags regions with land uses by growth through neighbours, the way a settlement spreads |

### Ruins (Heliopause)

| Node | Port? | What it does |
|---|---|---|
| [Arcology Frame](reference-heliopause.md#arcology-frame) `Ruins/Arcology Frame` | Game | The frame of a vast domed habitat, centred on the origin on the Ground (a mesh in the same frame |
| [Hill Castle](reference-heliopause.md#hill-castle) `Ruins/Hill Castle` | Game | A ruined castle on a hilltop, centred on the origin on the Ground (a mesh in the same frame |
| [Launch Gantry](reference-heliopause.md#launch-gantry) `Ruins/Launch Gantry` | Game | A launch gantry from the rocket age before the elevator, its pad centred on the origin on the Ground (a mesh in the same frame |
| [Mountain Temple](reference-heliopause.md#mountain-temple) `Ruins/Mountain Temple` | Game | A mountain monastery on a slope, after Tibet's, on the Ground (a mesh in the same frame |
| [Sea Lighthouse](reference-heliopause.md#sea-lighthouse) `Ruins/Sea Lighthouse` | Game | A lighthouse on a sea cliff, its foot at the origin on the Ground (a mesh in the same frame |
| [Step Pyramid](reference-heliopause.md#step-pyramid) `Ruins/Step Pyramid` | Game | A stepped temple pyramid in the rainforest, centred on the origin on the Ground (a mesh in the same frame |
| [Viaduct](reference-heliopause.md#viaduct) `Ruins/Viaduct` | Game | A collapsed stone viaduct along x, centred on the origin, across a valley in the Ground (a mesh in the same frame |

### Terrain (Heliopause)

| Node | Port? | What it does |
|---|---|---|
| [Biome At](reference-heliopause.md#biome-at) `Terrain/Biome At` | Game, host-bound | Which of the landscape's biomes (LandscapeMap) each element stands in, read at its position in the graph's space. Reads the Landscape test scene's LandscapeMap |
| [Biome Cells](reference-heliopause.md#biome-cells) `Terrain/Biome Cells` | Game, host-bound | Candidate points for one or more of the landscape's biomes (LandscapeMap). Reads the LandscapeMap |
| [Kerr Seeding](reference-heliopause.md#kerr-seeding) `Terrain/Kerr Seeding` | Game | Wesley Kerr's forest seeding (2004, written up in 2014; docs/procedural-trees/README.md "Seeding") |
| [Planet Cells](reference-heliopause.md#planet-cells) `Terrain/Planet Cells` | Game, host-bound | Cells on a planet's ground round where the graph stands (td-planet-frame). Reads a Heliopause planet's ground (its generator and frame) |
| [Wild Plants](reference-heliopause.md#wild-plants) `Terrain/Wild Plants` | Game, host-bound | The wild's own plants on a planet's points (Terrain/Planet Cells, Kerr Seeding's trees). Reads Heliopause's wild catalogue and climate bands |

### Town (Heliopause)

| Node | Port? | What it does |
|---|---|---|
| [Along Way](reference-heliopause.md#along-way) `Town/Along Way` | Game | Points beside a way, the way Fair Weather's props are placed (PropNode.Along) |
| [Plots Along Way](reference-heliopause.md#plots-along-way) `Town/Plots Along Way` | Game | Plots set back from a way, as Humble Abode's settlements fill their lanes (SettlementLayout.FillAlong) |
| [Ruin Wall](reference-heliopause.md#ruin-wall) `Town/Ruin Wall` | Game | Humble Abode's ruins (LandmarkRuins) along curves |
| [Stairs](reference-heliopause.md#stairs) `Town/Stairs` | Game | Stairs along a curve whose points carry the heights (FairWeatherStructures.Stairs) |
| [Way](reference-heliopause.md#way) `Town/Way` | Game | Fair Weather's ways swept along curves (FairWeatherPaths and FairWeatherStructures' numbers) |
| [Worn Paving](reference-heliopause.md#worn-paving) `Town/Worn Paving` | Game | A way paved in slabs and left to the grass, as Humble Abode's abandoned towns are (SettlementBuild.Paving) |

## What to leave out, or replace

- The Unity nodes above have no meaning outside an engine's physics, lighting and assets. The colliders, lights and
  anchors are carried on Geometry as plain lists, so a port can keep the lists and map them at output.
- Baking, Live inputs and moving pieces (`GeometryGraphRenderer`, `Baking.cs`) are how Unity saves results and moves
  parts in play; Ada3D will have its own.
- Caching (`GraphCache`, `GroupResultCache`) and worker evaluation (`GraphJob`) are optimisations, not behaviour.
- **Town/Worn Paving** and the "abandoned" dials on some examples predate Majeric's rule that places are maintained
  (2026-10-08); the game no longer uses them that way.

*Written by hand around a table built from the references. When nodes are added, regenerate the references
(`python tools/geonodes-reference.py`) and update the table.*
