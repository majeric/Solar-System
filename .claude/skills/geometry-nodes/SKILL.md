---
name: geometry-nodes
description: Heliopause's Geometry Nodes (Blender-style node graphs for procedural meshes) - building a graph in the editor window or from code with GraphBuilder, evaluating one at runtime for a Mesh or instances, adding a node type, the field model, the output conventions (flat shaded, vertex colours, one mesh per material, box colliders) and the pitfalls. Use when making procedural props, ruins, fences, scatter or towers with a graph, or when editing Assets/Scripts/GeometryNodes/.
---

# Geometry Nodes

A node graph asset (`GeometryGraph`, Assets > Create > Geometry Nodes > Graph) evaluated to meshes, points, curves
and instances, with named attributes and Blender-style fields. Code: the package, `Assets/Scripts/GeometryNodes/` (runtime, no
editor dependency; works in builds) and `.../GeometryNodes/Editor/` (window, inspector, examples, tests), knows nothing
of the game; Heliopause's own nodes, graphs and tests are in `Assets/Scripts/Game/GeometryNodes/` (assemblies
`Heliopause.GeometryNodes` and `.Editor`, namespace `Heliopause.GeometryNodes`; see "Package and game" below). Examples
and their scene: `Assets/GeometryNodes/Examples/` (menu Tools > Geometry Nodes > Create Examples rebuilds them
from `ExampleGraphs*.cs` and the game's `HeliopauseExampleGraphs*.cs`, so don't hand-edit them; copy one). The scene is Environment (sun, camera) and Plots:
one 50 m plot of Unity Terrain per example (terrain data in `Examples/Terrain/`), the example in its middle; a
plot's ground shape is `GeometryNodesExamples.PlotGround` (Buildings on a Slope gets rough sloping terrain).

The getting-started guide is `docs/geometry-nodes/README.md`; every node's ports are in `docs/geometry-nodes/reference.md` (the package's) and `reference-heliopause.md` (the game's), generated from the code (regenerate after changing a node: `python tools/geonodes-reference.py` or Tools > Geometry Nodes > Write Node Reference).

## Package and game

- **Package** (`GeometryNodes`, `GeometryNodes.Editor`): engine, editor, generic nodes (Attributes, Curve, Input,
  Mesh, Modelling, Points, Primitives, Regions but Land Use, Shapes, Sample, Zones, Heightfield, Slope, Plants),
  `BuildingOps`/`PrismWriter` (outline and prism helpers), the generic examples, TreeGraphs, LodGraphs, ModelPieces.
  It must never mention the game's types (Heliopause.* doesn't exist for it).
- **Game** (`Assets/Scripts/Game/GeometryNodes/`): Building/, Town/, Land Use, Biome At/Cells, Kerr Seeding, the
  Landscape/ (LandscapeMap, its shaders), Ship/ShipGraph, `HeliopauseExampleGraphs` (its examples; `using static
  GeometryNodes.ExampleGraphs` gives them the package's colours), `HeliopauseExamples` (adds them to the examples scene
  with `GeometryNodesExamples.Add(name, build, ground, setup)`), the graph families (Homes, Civic, Town, Village,
  Landmark, City, Water, Prop graphs, LandscapeBuilder) and `HeliopauseNodesTests`.
- **Inside `namespace Heliopause.GeometryNodes`, `GeometryNodes.X` means `Heliopause.GeometryNodes.X`**: write
  `global::GeometryNodes.X` (or rely on `using GeometryNodes;`).
- Game tests: `public partial class HeliopauseNodesTests` with `using static GeometryNodes.Editor.GeometryNodesTests;`
  for the package's helpers (Run, ModellingVolume...: make one public if a game test needs it). RunAll runs both.

## Using a graph

- **In the editor:** double-click the asset. Right-click or Space adds a node (menu by group), drag ports to link,
  unconnected inputs are edited on the node, settings (dropdowns) sit under the title. The side panel edits the
  graph's **inputs** (exposed parameters, with optional ranges for sliders) and outputs. The status bar shows
  counts, time and errors; a failing node gets a red border and message.
- **In a scene:** add `GeometryGraphRenderer` to a GameObject, set its graph. The inspector shows the parameters;
  changing one (or the graph in the window) rebuilds the children (`GN <graph>`, not saved). Materials by index
  (face attribute `material`); none set means the `HumbleAbode/Structure` vertex-colour material.
- **From code:**
  ```csharp
  var output = graph.Build(new Dictionary<string, object> { ["Length"] = 12f, ["Seed"] = 4 });  // GeometryOutput
  output.Build(parent, materials, colliders: true, layer: planet.layer);   // MeshFilter/Renderer children + BoxColliders
  // or: var result = graph.Evaluate(parameters); result.Geometry.Mesh (polygon data), result.Outputs
  ```
  `GeometryOutput.Meshes` is one Unity Mesh per material index, flat shaded with vertex colours from the `color`
  attribute; `Instances` are prefab or mesh instances (prefabs can't be realised); `Colliders` are boxes.
- **Parts:** every Node Group stamps the faces it hands out (face attribute `part`, names in `Geometry.PartNames`) with
  its path, label or else graph name; nested groups make "Outer/Inner" and the innermost keeps its faces. The output
  puts them in `GeometryOutput.Parts` (not `Meshes`) and builds `GN <graph> > Outer > Inner > <a mesh per material>`
  (not static, to move as one). Named objects win over parts; copies built as objects aren't split; faces a group was
  given and hands back unclaimed become its part. Many nodes build a new Geometry and drop PartNames; their faces
  then go loose or to the next group out. Tests: `GeometryPartTests.cs`.
- **Graphs from code** (tests, game code, examples): `GraphBuilder`:
  ```csharp
  var b = new GraphBuilder(graph);            // or GraphBuilder.New() for an in-memory graph
  b.Parameter("Height", ValueKind.Float, 2.5f, 0.5f, 6, hasRange: true);
  var grid = b.Node("Mesh/Grid").Set("Vertices X", 17).FromInput("Length", "Size X");
  var wall = b.Node("Mesh/Extrude Faces").From(grid, "Mesh", "Mesh").FromInput("Height", "Offset Scale");
  b.Output(wall, "Mesh");
  ```
  Node type keys are the menu paths (`Mesh/Cube`, `Point/Instance on Points`); `NodeRegistry.Types` lists them.

## Regions, loops, lamps (the town-building nodes)

- **Regions** are mesh faces in plan (XZ, facing +Y) with an int face attribute `region`. Make them with
  Region/Voronoi Regions, Grid Regions, Split Lots; test points with Inside Region; clear scatter with Footprint
  Exclusion (faces and curves, plus a margin). Shared helpers: `Nodes/Regions/RegionOps.cs`.
- **Group/For Each Region** runs a body graph per face. The body declares any of these inputs by name: `Region`
  (the face as a mesh plus its outline curve), `Region Index`, `Region ID`, `Centre`, `Area`, `Seed`; its other
  inputs become ports on the node. **Group/Repeat** feeds the body's Geometry back N times, passing `Iteration`.
- **Bodies built in code** (examples): make them with `GraphBuilder.New`, `hideFlags = DontSave`, and set them as
  the node's Graph; Create Examples saves them inside the example's asset. Selected nodes become a group with
  right-click > Make Group... (kept in the graph's asset; Share with Project moves it to Assets/GeometryNodes/Groups).
- **Lamps** are Geometry/Point Light (real Lights built by GeometryOutput, carried through instancing), never
  emissive tricks. Input/Collection Info + Instance on Points' Pick Instance picks models by weight.
- **Sampling** (Sample/): Raycast onto a mesh, Physics Raycast onto scene colliders, Geometry Proximity (Plan mode
  for paths), Sample Nearest, Sample Index, Planet Up. BVH in `Nodes/World/ProximityTree.cs`.
- **Curves**: Sample Curve, Curve Length, Offset (mitred, + is right), Fillet, Trim, Reverse (`Nodes/CurveEdit/`).
  Curve Intersections: points where splines cross in plan (all against all, or Curves against Curves B; Self for a
  spline crossing itself; touching ends count, parallel overlaps don't), with `curve_a`/`curve_b`, `factor_`,
  `length_`, `height_` and `direction_` a/b, and `rotation` between the two: junctions, crossings, markings.
- **Buildings** (Building/, `Nodes/Building/`) port Fair Weather's town grammar: Footprint (rounded rect, circle,
  superellipse, capsule, band) and Floors (bullnose slab rims, spandrel, glass set in, balconies; outputs Top,
  Roof outline, Glass selection). `BuildingOps`/`PrismWriter` hold the grammar's inset and prism helpers for new
  building nodes. Tower example: `ExampleGraphs.TerracedTower`. Roofs: Building/Roof Garden (Garden, Terrace) and
  Building/Crown (Disc, Planted, Rings) take Floors' Roof and output Plants (points with `size`) and Top; example
  `ExampleGraphs.RoofGardensAndCrowns`. Building/Doors: framed doors on a footprint's front (Front or Along Front),
  with door points for paths; example `ExampleGraphs.Doors`. A building test that looks from all round: `BuildingBackFaceHits` (targets
  must be inside the solid). The town-building to-do list is item 43.
- **Uneven ground:** Building/Foundation samples the ground under a footprint (a Ground mesh, or with none the
  scene's colliders: Unity Terrain, planets), outputs Base Height (the high point, into Floors) and a stone plinth
  down to below the low point. Graphs know where they stand: `GraphEvaluator.LocalToWorld` (the renderer passes its
  transform; `graph.Evaluate(params, matrix)` from code) so Physics Raycast and Foundation cast along the renderer's
  down, which on a planet points at its centre. Example: `ExampleGraphs.BuildingsOnASlope`.
- **Ship and shapes:** `Ship/ShipGraph.cs` rebuilds the player's ship from build_ship.py's numbers (the Ship
  example). Shape nodes: Curve From Points (text "x,y,z[,radius]; ..."; with Curve to Mesh's radius scaling it is a
  one-node loft), Quadrilateral (a profile), Mirror.
- **Round things: Mesh/Revolve** (a profile turned about an axis; closed profile = shell) **+ Mesh/Set Shade Smooth**
  (smooth normals under an angle; everything else stays flat). Output keeps material slots: Set Material, then give
  the renderer's `materials` list (slot 0 null = default) e.g. the real glass. Refining a ship part (Majeric's way):
  measure the model's part in the editor (group its vertices into rings or bins in the ship's frame), rebuild it
  from those numbers, and test ring by ring against the FBX. Skids: a point path with per-point radius (taper),
  Fillet, Curve to Mesh. Windshield and collar: Revolve.
- **Measuring a model part:** `GeometryNodes.Editor.ModelPieces.Describe(fbxPath, meshName)` splits a mesh into its
  separate pieces and lists each one's centre, size and material (also in Temp/model-pieces.txt): rows of rails,
  slats, buttons or ribs show as same-size pieces at steady steps. `ModelPieces.Split` gives them to tests: the ship's
  tests check graph geometry fills each model piece's box. A sweep over every part of the model (each piece has
  graph points within 6 cm) finds what's still missing; big faces with no corner inside a small piece read as
  missing, so read the list, don't trust it blindly.
- Repeated shapes: build once, place copies (one Node Group output into several Transforms, or Instance on Points
  along a line): the same inputs give the same shape, and building it again only costs time.
- **Ways** (Town/Way, `Nodes/Town/`): curves swept as ground decks (follow Ground or the scene, round ends) or
  raised skywalks (railings, landings, piers off Keep Clear). Union joins decks with the Boolean and opens railings
  where ways join. The Boolean treats solids that share a point as one part: union ways one Csg.Apply at a time.
  Example: `ExampleGraphs.Ways`. Town/Along Way places points beside a way (lamps, benches, hedges, trees) facing
  it, with the props' spacings; feed Instance on Points. Example: `ExampleGraphs.AlongAWay`. Town/Stairs: flights
  (0.18 m risers) and landings along a curve whose points carry the heights; example `ExampleGraphs.Stairs`.
  Town/Plots Along Way: plots set back from a way (off steep ground, overlaps, other ways) as regions for For Each
  Region, plus Centres facing the way; example `ExampleGraphs.PlotsAlongAWay`. Tests can pass a C#-built mesh in as
  a Geometry graph input (`b.Parameter(..., ValueKind.Geometry, null)` + `Run(build, parameters)`). Town/Worn
  Paving: abandoned 2 m slabs (clean, mossy, gone) with Tufts; example `ExampleGraphs.AbandonedLane`. Town/Ruin
  Wall: broken mossed walls on any curve (a footprint = a foundation; Break Tower on a circle = a stump) with
  Rubble points; example `ExampleGraphs.Ruins`.
- Register an example in `All` only once its ExampleGraphs file is saved: the shared editor compiles on any save.
- **A whole town on terrain:** `ExampleGraphs.HillTown` (copy it). Plots Along Way's Area keeps plots in bounds;
  Footprint's Plot fits a building in a plot region; Doors' Face Towards turns doors to the paths. To test on an
  example's own terrain: `GeometryNodesExamples.PlotTerrainData(name)` placed at `PlotTerrainOffset` from a far point,
  then `graph.Evaluate(null, Matrix4x4.Translate(point))` (see `HillTownStandsOnItsTerrainWithNothingOnThePaths`).
  Other grammar forms from plain nodes (needle, dome, villa, stepped crescent): `ExampleGraphs.GrammarForms`.
- Example to copy for a town: `ExampleGraphs.GardenCity` (Voronoi districts, Split Lots, a For Each Region body).

## Animating a graph (Live inputs and Scene Time)

- **Live inputs** (the Live tick on a graph input): the renderer bakes the graph, freezing what they don't reach and
  making what a Transform moves by them a piece of its own; changing one (`renderer.SetLive`) only sets the pieces'
  transforms from a flattened `PosePlan`. Only Transform-driven moves of meshes, colliders and anchors can be Live.
- **Scene Time** (`Input/Scene Time`, output Seconds): the clock as a Live value, so a graph moves its own pieces with
  no game code. Wire Seconds into the arithmetic that feeds a Transform (the tram: Speed x Seconds, Math Wrap round
  Curve Length, Sample Curve by Length, yaw from the tangent by Arctan2; `ExampleGraphs.Tram`). Works inside groups
  and bodies too. The renderer sets it each frame in play (`GeometryGraphRenderer.SceneClock`, for the game's shared
  clock, else `Time.timeAsDouble`) and in the editor only with Animate In Editor; each frame costs the plan's
  arithmetic and the transforms, never an evaluation (`SetSceneTime`; tests count `GraphEvaluator.Evaluations`).
- From code: pass the time as the `SceneTimeNode.Key` ("@Scene Time") parameter; `GraphBaker.LiveInputs` lists it
  when the graph (or a graph inside it) has the node, and a renderer's `constants` can freeze it.
- Posing builds frozen geometry after all where a node making only values reads it (Sample Curve and Curve Length
  reading the track); a node making geometry and values from frozen geometry still reports a problem.
- Seconds is a float: after days of play its steps grow (0.06 s at 10^6 s). Tests: `GeometrySceneTimeTests.cs`.

## How evaluation and fields work

- `GraphEvaluator` pulls from the Group Output: each node runs once, outputs memoised. Cycles and exceptions
  become `GraphResult.Errors` (node id + message), never a hang.
- Every non-geometry value on a link is a `Field`: a constant, or a function of a `FieldContext` (geometry,
  domain, count) giving an array. Math, Random Value, Noise, Position, Index, Named Attribute make fields; a
  geometry node (Set Position, Set Color, Instance on Points, Delete...) evaluates its field inputs on the domain it
  works on. `field.Float()` reads a field as one value (constants, or element 0).
- Domains: Point, Face, Corner, Curve (splines), Instance. Attributes are typed arrays (`AttributeSet`) per domain;
  standard names: `color` (Color), `material` (int, faces), `id` (int), `normal`/`rotation` (points from scatter
  and curves), `radius` (curve points), `uv` (corners). A point attribute read on faces is averaged.
- Rotations are Euler degrees as Vector3 (Unity's convention). Instance on Points uses the points' `rotation`
  attribute when its Rotation port is unconnected: connect an `Input/Vector` (0,0,0) to stop that.
- Randomness is hashed from element id and seed (`GeoRandom`), so results are identical everywhere.
- Meshes are polygon meshes (`MeshData`: positions, corner runs per face, attributes); winding: the cross product
  of the first edges points **out** (Unity's front face). Output fans each polygon into triangles with its own
  vertices (flat shading).

## Adding a node type

A class with `[GeoNode("Group/Name")]` deriving `GeoNode`, in the package's `Nodes/` (generic) or the game's
`Game/GeometryNodes/Nodes/` (only Heliopause needs it): `Define()` declares ports (`InGeometry`,
`InFloat("Radius", 1)`, `InSelection()`, `Out("Top", ValueKind.Bool)`) and settings (`Setting("Mode", "A", "A",
"B")`, `SettingToggle`, `SettingDomain()`); `Run(ctx)` reads (`ctx.Geometry()` is a copy to change,
`ctx.GeometryRead()` to look, `ctx.Field("Scale").Floats(new FieldContext(g, Domain.Face))`, `ctx.Float`,
`ctx.Setting`) and writes `ctx.Set(port, value)`. Selection outputs (Top, Side) are fields reading a face
attribute you set, named with the node id (`"_top_" + Data.id`) so two of the node don't clash. Ports that depend
on a setting or data go in `Configure()` (see Switch, Named Attribute, Node Group). **Register it**: one line,
`m.Add(() => new MyNode());`, in its assembly's module (`CoreNodes.cs` for the package, `HeliopauseNodes.cs` for the
game; no reflection, so builds keep it); the menu path comes from the attribute (never change a path: graph assets
save it). `EveryNodeClassIsRegistered` fails for a forgotten line. A node that must run on Unity's main thread or must
never be cached: `MainThread.Learn(path)`, `GraphCache.NeverCached.Add(path)` in the module (the game does it for
Biome Cells). Add a test (the package's `Editor/`, or the game's `Editor/Tests/`), then regenerate the reference.

## Debug views (seeing what a node makes)

- **Using:** tick the small box in a node's title corner (or right-click > Debug view). Every GeometryGraphRenderer
  showing the graph then draws that node's output in the Scene view (Handles, where the renderer stands; never the
  Game view or builds, nothing saved). Off by default; saved as `NodeData.debugView`.
- **How:** the evaluator keeps a ticked node's inputs and outputs (`GraphResult.Captures` by node id, editor only; a
  ticked node off the output runs anyway). A field output gets `UsedOn`, the geometry of the first node using it.
  The renderer holds them (`DebugCaptures`); `Editor/DebugViews/DebugViewDrawer.cs` draws them.
- **Inside groups and bodies:** open the group's or body's graph in the window and tick a node there. Each use of a
  Node Group and each run of For Each Region or Repeat keeps its own capture (`GraphResult.NestedCaptures`, the
  renderer's `NestedDebugCaptures`; `capture.Graph` is the body, `capture.Run` says where, "Lots Region 3"), drawn
  in the outer graph's space (bodies build there; a Transform or instancing after the group isn't followed). The
  outer run looks for ticks below it once (`TickedInside`); with one, group nodes skip GraphCache and
  GroupResultCache so their insides run. Renderers listen to every graph inside theirs, so ticking in a body
  rebuilds them. Tests: `GeometryDebugViewNestedTests.cs`.
- **Generic view** (`DebugViews.Generic`): region faces outlined, tinted and numbered; other meshes as wire (up to
  1500 faces); points as dots with normal and facing; curves with arrows and numbered points; instances; bounds;
  fields coloured on faces or points with values at a few; constants as one label with the node's name.
- **A node's own view:** a class in `Editor/DebugViews/` with `[DebugView("Group/Name", ...)]` implementing
  `INodeDebugView.Build(capture, result, shapes)`; call `DebugViews.Generic` first to keep the generic drawing. Read
  `capture.Inputs`/`Outputs`/`Linked`, add to `DebugShapes` (lines, dots, fills, labels, boxes, each with a Kind).
  Examples: Foundation (Base Height and Low levels), Footprint Exclusion (zones, margin bands, points taken out),
  Raycast/Physics Raycast/Geometry Proximity (rays). Test the shapes, not pixels (`GeometryDebugViewTests.cs`).
- Not yet: renderers showing a saved bake or with Live inputs or Scene Time (baked, not evaluated).

## Checking and rendering

- **Majeric wants fast iteration here: no screenshots or visual checks.** The EditMode unit tests (`tools/geonodes-tests.sh`) were deleted on 2026-10-31 (`e8272c1`; `461d43a` has them). Under the testing rule in `CLAUDE.md`, no test is made or run without Majeric's express permission, an estimate and a 5-minute cap. Check with `python tools/typecheck.py` and the harness below.
- **Manifold:** solid graphs (buildings, bridges, kit parts) must build closed, manifold meshes (CLAUDE.md, Majeric
  2026-11-06). `python tools/manifold-report.py [graphs or folders]` runs `GeometryNodes.Editor.ManifoldCheck` under the
  editor lock and writes a report; `--no-plants` leaves trees and plants, which are exempt, out.
- **The library's 3D viewer** (2026-11-07): `tools/graph-library.py` also exports each entry's level-0 model (GraphLibrary.Export, raw in
  `Temp/graph-library/mesh`), welds and quantises it (KHR_mesh_quantization, no normals: the viewer shades flat) and bundles
  them per category into `docs/journal/models/*.glb` (split at `viewer.bundleBytes`; over `viewer.maxTriangles` thumbnail only).
  The page loads three.js 0.160.0 from jsdelivr and a bundle only when a card is opened. Keep the bundles few (the published
  page holds 511 files) and their total under about 20 MB; the run prints it.
  Artifacts refuse .glb: `--page-only --artifact <folder>` writes the page, thumbnails and bundles as embedded
  `.gltf.json` (about 26 MB) into a folder ready to publish.
  The published page's audit (2026-11-07) keeps Majeric's verdicts in its `db` at `audit/<entry id>`
  ({verdict: fine|improve|add|deprecate|delete, note, path, updated, by}); publish with
  `capabilities: {db: {rules: [{path: "audit", read: "view", write: "admin"}]}, user: {}}` and read them with ArtifactData.
- **Where graphs live** (since 2026-11-06): folders by what a model is (Trees, Bushes, Wild Plants and Crops, Rocks, Props,
  Boundaries, Water, Buildings/<province, Shared, Farm, Civic, Industry>, Kit Parts, Towers, Bridges, Join Tiles and Paths,
  Rail, Landmarks, Ruins). Whole places and references (the Landscape scene, the examples, demos such as Rail
  Demo) go in Landscape or Examples, never among the models (Majeric, 2026-11-07); the one exception is the Tile Yard, which
  the game places, so it stays in Join Tiles and Paths. Older code names graphs by their old folders
  ("World/Rail/..."); `GeometryNodes.GraphFolders.Resolve` maps those to the new places, and every load
  (`GameAssets.Load`) and builder save (`CreateGraphAt`) goes through it. Name new graphs by their real path. To move
  graphs again: add the mapping to `GraphFolders`, list the files in `Temp/graph-move/moves.tsv` and run
  `GraphMove.Start()` under the lock (it keeps GUIDs), then check `tools/plan-checksum.py` and `tools/layout-checksums.py`.
- **What a graph looks like, without rendering it:** look it up in `docs/journal/graph-library.json` (category,
  variants, triangles, parts, manifold) or its thumbnail in `docs/journal/img/graph-library/<id>.jpg`. After changing
  graphs, refresh both with `python tools/graph-library.py` (only changed graphs are re-rendered, in locked batches;
  `--all` after editing a node group). New folders go in `tools/graph-library-rules.json`, or they show as Uncategorised.
  Each entry's `status` says whether the game places it (in use), it's a reference (Landscape scene, examples), unused
  for the future, or probably deprecated (`supersededBy`); check it before building on a graph.
- **Z-fighting:** Tools > Mesh Analysis > Z-Fighting Detector takes a graph (built with its defaults), a mesh, the
  selection or the scene, and lists duplicate, coplanar, nearly coplanar and shallow-crossing triangle pairs, shown red in
  the Scene View. From code: `MeshTriangleExtractor.FromGraph(graph)`, then `TriangleOverlapAnalyzer.Analyze(e.Set,
  new ZFightingSettings())`. See `docs/z-fighting-detector.md`.
- **No face of one box in a face of another** (Majeric, 2026-11-15): `GeometryNodes.BoxSeparation.Apply(min, max, look)` takes a
  kit's boxes in the order made, in one frame, and pulls a later box's face 12 mm inside wherever it lies in an earlier box's
  facing the same way; boxes of one look are left flush. A kit keeps its boxes until its part is finished, applies it, then
  draws them: `TowerParts.Writer` does (every tower and village kit part). Wire a new box kit the same way rather than
  nudging boxes by hand. Check with Tools > Mesh Analysis > Z-Fighting Validator (the In game filter).
  A box's back, against the wall it is fixed to, goes in `sunk`: it is pushed into the wall, never pulled off it. For
  parts that aren't boxes there is the node `Mesh/Separate Coplanar Faces` (`CoplanarSeparation.Apply(mesh)`): it squashes
  the later solid inside the earlier, but can't tell a hidden back from a face that shows, so look at what it did.
- **Numbers without the editor:** `python tools/geonodes-harness.py <file.cs>` compiles the runtime code and runs a
  C# file against it outside Unity (seconds, fine while someone plays). Helpers in `tools/geonodes-harness/Harness.cs`:
  `Harness.Geo("Mesh/Boolean", inputs, settings)` runs one node by menu path; `Volume`, `Area`, `OpenEdges`, `Box`,
  `Print`. Copy `tools/geonodes-harness/example.cs` to start. Plain maths only: no Quaternion, Mesh, GameObject,
  ScriptableObject (so no graphs), Physics or Light. The EditMode tests stay the real check.
- (Deleted 2026-10-31) `tools/geonodes-tests.sh` ran the EditMode tests through an eval job, the package's then the
  game's, refusing in play mode. Only set one up again if Majeric allows it.
- Renders without play mode or switching scenes: eval `GeometryNodes.Editor.GeometryNodesExamples.Render("<png>",
  eye, lookAt)` opens the examples scene additively, renders through its own camera, closes it. Queue it as a job
  (see unity-editor-ops); right after Create Examples the editor's main thread is busy importing for a minute and
  evals time out: wait until `isUpdating` answers, don't retry blindly.
- Timings seen: a 15k-vertex scatter 17 ms, a 61k-vertex noisy sphere 170 ms evaluate + 30 ms mesh building.

## Pitfalls

- **A swept section lies mirrored** (2026-11-21): Curve to Mesh / the builders' `Sweep` puts the section's +x to the LEFT of the way the curve's points run (a deck on a line running +z with only its +x parapet has it at -x in the world). A side-of-travel input wired by the section's sign took the viaduct's outer parapets off and left the inner ones. Before naming anything left or right, evaluate the graph on a straight line and read where the part's vertices are.
- **Extrude Faces moves the face** (as Blender's does): a solid made by filling an outline and extruding it has no
  base. Join the fill, flipped (Mesh/Flip Faces), as its other side, or the far side is see-through.
- **Join Geometry has eight inputs** (Geometry 1-8). A link to "Geometry 9" connects nothing, silently, and that part
  vanishes: join in eights (ShipGraph.Join does it for you).
- Nodes name their geometry output differently (Boolean and most mesh nodes: `Mesh`; Transform, Join: `Geometry`;
  curves: `Curve`). Linking a port name that doesn't exist connects nothing, silently: check the node's Define.

- Scattered points carry their surface's face attributes (including `color`): an instance with no colour of its
  own gets painted the ground's colour on Realize. Give the instanced geometry a Set Color.

- Editor code must stay under `Editor/`; the runtime folder can't reference UnityEditor (builds).
- Don't hand-edit the four example assets; the menu regenerates them from code.
- Project meshes read by Object Info or instanced by mesh need Read/Write enabled for builds.
- Poisson mode: "Density Max" is the candidate density, then "Distance Min" thins them; too low a density gives
  fewer points than the distance allows.
- Extrude Faces (region) averages the per-face offset onto shared points; Individual keeps faces apart.
- `Fill Curve` keeps one n-gon for convex outlines and ear-clips concave ones.
- Footprint Exclusion also keeps clear of footprint **curves**: a For Each Region body's Region carries its outline
  as a curve, so a footprint made from it keeps things off the lot's edge too.
- Sample Index with Index unconnected reads each element's own index; connect an Input/Integer for a constant.
- A cyclic profile needs "Plane XY" on Curve Circle for Curve to Mesh (Z runs along the path).
