# Geometry Nodes

Heliopause builds a lot of its world from node graphs: fences, ruins, rocks, terraced towers, whole hill towns. **Geometry Nodes** is a Blender-style node graph system for Unity. A graph is an asset; you wire nodes together in an editor window, and the graph turns into meshes, instances, lights and colliders, in the editor or at runtime. This guide is for C# developers who know Unity basics (scripts, components, the Inspector) but haven't met node-based modelling. It takes you from an empty graph to testing your own nodes. Every node, with its ports and defaults, is in the [node reference](reference.md), which is generated from the code.

**Files:** [runtime](../../Assets/Scripts/GeometryNodes/) (works in builds) · [nodes](../../Assets/Scripts/GeometryNodes/Nodes/) · [editor, examples and tests](../../Assets/Scripts/GeometryNodes/Editor/) · [example graphs](../../Assets/Scripts/GeometryNodes/ExampleGraphs.cs) · [node reference](reference.md) · Heliopause's own nodes: [code](../../Assets/Scripts/Game/GeometryNodes/), [reference](reference-heliopause.md)

## The package and the game

Geometry Nodes is two halves, so the framework can become a package of its own:

- **The package** (assemblies `GeometryNodes` and `GeometryNodes.Editor`, in `Assets/Scripts/GeometryNodes/`, namespace `GeometryNodes`): the engine (graphs, fields, the evaluator, caches, baking, the renderer, Scene Time, colliders), the editor (the window, node views, debug views, the node reference, baking), the generic nodes (attributes, curves, inputs, meshes, modelling, points, primitives, regions, shapes, sampling, zones, Heightfield and Slope, and the plants: the tree generator), and the examples that use only those (fence, rocks, ruined wall, tower, Garden City, the tram, the trees and their levels of detail). It knows nothing of Heliopause.
- **The game** (assemblies `Heliopause.GeometryNodes` and `Heliopause.GeometryNodes.Editor`, in `Assets/Scripts/Game/GeometryNodes/`, namespace `Heliopause.GeometryNodes`): Fair Weather's building grammar (Building/), the town nodes (Town/), Land Use, the landscape (LandscapeMap, Biome At, Biome Cells, Kerr Seeding, its shaders), the ship's graph (ShipGraph), the game's examples (`HeliopauseExampleGraphs`, added to the examples scene by `HeliopauseExamples`), the graph families the landscape builds (homes, civic, town, village, landmarks, city, water, props) and their tests (`HeliopauseNodesTests`). It references the package; the package never references it.

Nodes register explicitly, with no reflection (so nothing is lost to code stripping in builds): each assembly has one module listing its nodes, `CoreNodes` for the package's and `HeliopauseNodes` for the game's. The package's runs the first time the registry is used; the game's registers itself when the game loads (`RuntimeInitializeOnLoadMethod`) and when the editor does (`InitializeOnLoadMethod`), since the window, tests and examples need its nodes in edit mode. Another game would add its nodes the same way: its own module calling `NodeRegistry.Register(m => { m.Add(() => new MyNode()); })`.

---

## What it is

A graph is a little program that you draw rather than type. Each **node** is a function: Mesh/Cube takes a size and returns a box; Geometry/Transform takes geometry and returns it moved. A **link** passes one node's output into another's input. The graph's result is whatever reaches its **Group Output** node.

Geometry here means any mix of four things: a **mesh** (polygons), **points** (a point cloud), **curves** (polylines, open or closed) and **instances** (copies of other geometry, placed by a transform each). Each carries named **attributes**, typed arrays such as `color` per face or `radius` per curve point. When the graph's result is built, faces turn into Unity meshes, vertex coloured and flat shaded (unless Mesh/Set Shade Smooth says otherwise), one per material.

Why bother, when you could write a C# function? Because a graph is easy to look at and tweak. Its inputs become sliders, every node shows its values and errors, and changing a number rebuilds the result while you watch.

## A first graph

1. **Make the asset:** Assets > Create > Geometry Nodes > Graph, then double-click it. Opening it in the window gives it its Group Input and Group Output (a graph has exactly one of each, so they aren't in the node menu and can't be deleted).
2. **Open it:** double-click the asset (or Window > Geometry Nodes).
3. **Add nodes:** press Space, or right-click, and pick from the menu, which is grouped like the reference (Mesh, Curve, Point, Utility...). Add Curve/Quadratic Bezier, Curve/Curve to Points, Mesh/Cube, Point/Instance on Points and Point/Realize Instances.
4. **Link them:** drag from an output port to an input port. Quadratic Bezier's Curve goes into Curve to Points' Curve; its Points go into Instance on Points' Points, and the Cube's Mesh into its Instance; Instances go into Realize Instances, and that into the Group Output's Geometry. You now have a row of boxes along a curve.
5. **Set values:** an input with nothing linked to it is edited on the node itself (Cube's Size, Quadratic Bezier's End). **Settings**, the dropdowns and toggles under a node's title, change what the node does: set Curve to Points' Mode to Length, and its Length becomes the spacing.
6. **Expose parameters:** the window's side panel lists the graph's **inputs**. Add one (a float called Spacing, with a range so that it shows as a slider), then link it from the Group Input node into Curve to Points' Length. Inputs can carry a tooltip, shown in the Inspector.
7. **Show it in a scene:** add a `GeometryGraphRenderer` component to a GameObject and set its Graph. The Inspector shows the graph's inputs as this object's parameters; change one, or the graph, and the renderer rebuilds its children (`GN <graph name>`, not saved with the scene). Its **materials** list is indexed by the face attribute `material` (Mesh/Set Material sets it); an empty slot uses a plain vertex-colour material. Give your boxes a colour with Mesh/Set Color before instancing them.

That is most of the Fence example (open the original to compare), which goes on to sweep rails along the same curve with Curve to Mesh.

While you work, the status bar shows counts, time and errors, and a node that fails gets a red border and its message. A slow graph evaluates on a worker thread with a progress bar; click the bar to cancel. **Layout** in the toolbar tidies the nodes into columns.

## Fields, in plain words

This is the one idea that makes node graphs click. Every input except geometry takes a **field**: either a constant, or a value for every element of the geometry it ends up used on.

Think of a field as a `Func<int, T>` over the elements, not a value. Input/Position is "each element's position"; on its own it has no geometry to read. Plug it, through Separate XYZ and Compare, into Set Position's Selection, and Set Position evaluates it on its own mesh's points: "the points whose Y is above 0.01". The Ruined Wall example breaks its top edge this way, with Random Value giving each top point its own drop.

- **Domains:** a field is read on a domain: Point, Face, Corner, Curve (whole splines) or Instance. A node that works on faces evaluates its fields per face. A point attribute read on faces is averaged.
- **Field nodes** make per-element values: Position, Normal, Index, ID, Named Attribute, Random Value, Noise Texture. Math nodes (Utility/Math, Vector Math, Compare, Map Range...) combine them, still per element.
- **Selections** are boolean fields: which elements a node acts on. Some nodes output one, such as Extrude Faces' Top or a cylinder's Side, for the next node to use.
- **Randomness is hashed** from each element's id and a seed, never from a running random generator, so a graph gives exactly the same result every time and everywhere.
- **Capture Attribute** keeps a value from before a change (a position before Set Position moves it), and **Store Named Attribute** saves one under a name for later nodes.

Rotations are Euler angles in degrees, as a Vector3, Unity's convention. One trap: Instance on Points uses the points' own `rotation` attribute (scatter and curves set one) when its Rotation is unlinked; link an Input/Vector (0, 0, 0) to stop that.

## Regions and For Each Region

Towns are built from **regions**: mesh faces lying flat in plan (XZ, facing +Y), each with an int face attribute `region`. Region/Voronoi Regions, Grid Regions and Split Lots make them; Inside Region tests points against them; Footprint Exclusion clears scatter from footprints and paths.

**Group/For Each Region** runs another graph, its **body**, once per region and joins what the runs make. The body asks for what it needs by declaring inputs with these names: `Region` (the face as a mesh, plus its outline as a closed curve), `Region Index`, `Region ID`, `Centre`, `Area` and `Seed` (different for each region). Its other inputs become ports on the node. **Group/Repeat** is the loop: it feeds the body's Geometry back into itself Iterations times, passing `Iteration`, which suits terraces and floors.

A body is just another graph. To make one from part of your graph, select the nodes and right-click > **Make Group...**: they become a Node Group kept in your graph's asset, and Share with Project moves it to `Assets/GeometryNodes/Groups` for other graphs. Every Node Group stamps the faces it hands out with its name (face attribute `part`), and the renderer builds each part as a child object of its own (`GN <graph> > Outer > Inner`). The Garden City example is the one to copy for a town.

## Baking and Live inputs

Evaluating a big graph takes time, so a finished one is **baked**: its meshes are saved with the object they belong to. A renderer in a prefab bakes into the prefab, one loose in a scene into the scene, with the meshes in a `.Baked` folder beside it. Bake from the renderer's Inspector, or the graph window's Bake button (every prefab and open-scene object using the graph). A build bakes anything left stale. In the editor, a bake that the graph or its parameters have moved on from is hidden, and the live result is shown until you bake again.

Some inputs need to change while the game runs: a door's opening, a lift's height. Tick **Live** on such an input in the side panel. The bake then freezes everything the input doesn't reach, and keeps what it moves (through a Transform node) as separate pieces, so changing a Live value at runtime only sets those pieces' transforms (`GeometryGraphRenderer.SetLive`), with no evaluation. On a single renderer you can still bake a Live input in as a constant (its **Bake** tick in the Inspector). For movement without game code, use **Input/Scene Time**: the scene's clock in seconds, always Live, set by the renderer every frame in play (and in the editor with Animate In Editor), so it only moves the baked pieces. The Tram example runs a tram along its track this way.

## Debug views

To see what one node makes, tick the small box in its title corner (or right-click > Debug view). Every renderer showing the graph then draws that node's output in the Scene view, where the renderer stands: region faces outlined and numbered, other meshes as wireframe, points as dots with their normals, curves with arrows and numbered points, field values coloured on the faces or points with a few written out, constants as a label. It is drawn with Handles: never in the Game view or builds, and nothing is saved but the tick. Some nodes add their own drawing: Foundation shows its base and low levels; Footprint Exclusion its zones, margins and the points it took out; Raycast, Physics Raycast and Geometry Proximity their rays.

Nodes inside a group or a For Each Region or Repeat body draw too: open the body's graph and tick them there, and each use or run draws its own, where it made its geometry. A renderer showing a saved bake, or a graph with Live inputs or Scene Time, draws nothing (it is baked, not evaluated). To give a node type its own view, write a class in `Editor/DebugViews/` with `[DebugView("Group/Name")]` implementing `INodeDebugView`; see the `geometry-nodes` skill.

## Graphs from code

Tests, game code and the examples build graphs in C# with `GraphBuilder`. A node's type key is its menu path, as in the reference:

```csharp
var b = new GraphBuilder(graph);            // or GraphBuilder.New() for an in-memory graph
b.Parameter("Height", ValueKind.Float, 2.5f, 0.5f, 6, hasRange: true);
var grid = b.Node("Mesh/Grid").Set("Vertices X", 17).FromInput("Length", "Size X");
var wall = b.Node("Mesh/Extrude Faces").From(grid, "Mesh", "Mesh").FromInput("Height", "Offset Scale");
b.Output(wall, "Mesh");
```

`Set` fixes an unlinked input, `Setting` a dropdown, `From(node, outputPort, inputPort)` links, `FromInput(parameter, inputPort)` links a graph input, and `Label` names the node in the window. GraphBuilder refuses a port name the node doesn't have, and lists the ones it has. Nodes name their geometry ports differently (most mesh nodes `Mesh`, Transform and Join `Geometry`, curve nodes `Curve`), so check the reference.

To run a graph from code:

```csharp
var output = graph.Build(new Dictionary<string, object> { ["Length"] = 12f, ["Seed"] = 4 });  // GeometryOutput
output.Build(parent, materials, colliders: true, layer: planet.layer);   // child objects with meshes and colliders
// or: var result = graph.Evaluate(parameters); result.Geometry, result.Outputs, result.Errors
```

A graph that samples the world (Physics Raycast, Foundation) needs to know where it stands: pass the transform with `graph.Evaluate(parameters, localToWorld)`. The renderer passes its own.

## The examples

The examples are built in code (the package's in `ExampleGraphs*.cs`, the game's in `HeliopauseExampleGraphs*.cs`, added with `GeometryNodesExamples.Add` along with any ground shape or renderer setup they need) and saved as assets in `Assets/GeometryNodes/Examples/` by Tools > Geometry Nodes > **Create Examples**, or from the shell with `python tools/unity.py gn-examples`. Don't hand-edit those assets, since the next rebuild replaces them; copy one instead. Their scene, `GeometryNodesExamples.unity`, gives each example its own 50 m plot of terrain. Good ones to start from: Fence and Ruined Wall (fields and instancing), Rocks (scatter), Regions and Garden City (regions and For Each Region), Terraced Tower (Repeat and the building nodes), Ways and Along a Way (paths and the props beside them), and Hill Town (a whole town on terrain).

## Adding a node

A node is a class deriving from `GeoNode` with a `[GeoNode("Group/Name")]` attribute (its menu path, which graph assets save: never change one), in `Assets/Scripts/GeometryNodes/Nodes/` for a generic node or `Assets/Scripts/Game/GeometryNodes/Nodes/` for one only Heliopause needs. `Define()` declares its ports and settings, and `Run(ctx)` reads its inputs and sets its outputs. Register it with one line in its assembly's module, `m.Add(() => new MyNode());` in `CoreNodes.cs` (package) or `HeliopauseNodes.cs` (game); it then appears in the menu. The test `EveryNodeClassIsRegistered` fails for a node class no module registers. Put a `///` comment above the class saying what it does in a sentence: that is its description in the reference. Then regenerate the reference (below) and add a test. The `geometry-nodes` skill has the details and the pitfalls.

## Testing

- **EditMode tests:** `bash tools/geonodes-tests.sh "Fence|Wall"` runs the tests whose names contain any of the words (no filter runs them all) in the open editor. It waits its turn for the shared editor, refuses while someone is playing, and compiles first. Type-check before touching the editor with `python tools/typecheck.py`. The package's tests live in `Assets/Scripts/GeometryNodes/Editor/` as parts of `GeometryNodesTests`, the game's in `Assets/Scripts/Game/GeometryNodes/Editor/Tests/` as parts of `HeliopauseNodesTests` (it uses the package's helpers, `Run` and the like, through `using static`); the script runs both. A typical one builds a graph with GraphBuilder, evaluates it and checks the numbers.
- **Without the editor:** `python tools/geonodes-harness.py my-check.cs` compiles the runtime code (the game's nodes included) and runs a C# file against it in seconds, so it's fine while the editor is busy. `Harness.Geo("Mesh/Boolean", inputs, settings)` runs one node by its key; `Volume`, `Area` and `OpenEdges` measure the result. Start from `tools/geonodes-harness/example.cs`. It can't touch Unity's native side (Quaternion, Mesh, GameObject, ScriptableObject), so whole graphs stay in the EditMode tests.

## The node reference

[reference.md](reference.md) lists every package node: what it does, its input and output ports with their kinds and defaults, and its settings; [reference-heliopause.md](reference-heliopause.md) lists Heliopause's own (a node's assembly decides its file). It is written from the code by `NodeReference` (`Assets/Scripts/GeometryNodes/Editor/NodeReference.cs`), so regenerate it after adding or changing a node, with either:

- Tools > Geometry Nodes > **Write Node Reference** in the editor, or
- `python tools/geonodes-reference.py` from the shell (no editor needed).

The test `NodeReferenceCoversEveryNodeType` fails while a registered node is missing from its file.

---

*Geometry Nodes was built for Heliopause by Majeric, with Claude, after Blender's Geometry Nodes. Heliopause itself is built on Sebastian Lague's Solar System.*
