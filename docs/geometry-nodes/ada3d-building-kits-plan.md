# Plan: the building kits modelled in Ada3D, baked in the editor

Written 2026-11-17. Authority for moving Heliopause's buildings and building kits onto Ada3D. The engine itself is
described in [ada3d-engine-handoff.md](ada3d-engine-handoff.md).

## The task, as Majeric restated it (2026-11-17, evening)

"The task I presented you with is to convert all the models that are used in the game to Ada3D. If that means adding
nodes to Ada3D... great... but I want it done to completion." This is the task; the steps below it were slices of it,
and several were left part-done, which Majeric named as the fault ("You keep taking the longest route").

**Scope:** every graph the game places: 238 by the graph library's record (`status: in use`).

**The route:** make Ada3D able to run them, so the converter moves every graph across by machine. The 72 node kinds
they lack are ported into Ada3D: the general ones as Ada3D nodes, the game's own (Building, Tile, Town, World, Plant)
as thin kinds over its helpers ported once, Unity's own as kinds that carry their data. Rewriting a model by hand from
plain nodes, as Civic Hall and the Town Kit parts were below, is the long way and is not how the rest is done.

**Done is, in order:**

1. `python tools/ada3d-parity.py --run` says 238 of 238 convert clean and run. No Unity editor needed. Today: 28.
2. Each converted model's mesh is the same as Heliopause's own (a check to build; it needs Heliopause's evaluation).
3. Every one is filed under `Assets/Ada3D/Models` and baked (`tools/ada3d-copy.py`), and the game draws the baked
   model. This needs the editor, which Majeric withdrew on 2026-11-17 until he says otherwise.

**The editor** (Majeric, 2026-11-17): withdrawn, then "You can use the Editor if you create a lightweight scene that
is used for only rendering models. You are not allowed to use the LargeSolarSystem Scene." So this work uses the
editor only with `Assets/Scenes/ModelBench.unity` open (`ModelBench`, Tools > Ada3D > Model Bench): a sun, a ground and
a camera. It never plays, and never opens the solar system's scene; `tools/cell-look.py` now refuses to run.

**Where it stands, 2026-11-17, late: all 238 converted and baked; 198 match, 32 to fix in Ada3D.**

Ada3D's session ported the nodes by the short route (seven commits there, not pushed): 14 general nodes written as
Ada3D nodes, Unity's five as kinds that carry their data, and Heliopause's own 55 kinds run **as their sources are**,
copied by a script and compiled against a stand-in for Unity's maths. `python tools/ada3d-parity.py --run`: 238 of 238
placed graphs convert clean and run. With the package rebuilt, `python tools/ada3d-copy.py --game` filed all 238
documents and baked them with their variants (590 mesh assets, 64 MB; the documents 22 MB), and
`python tools/ada3d-bake-tally.py` reads the comparison:

| Of the 238 models | |
|---|---|
| Bake the same as the original (size, triangles, area of every colour) | 159 |
| The same but for a colour one 8-bit level low in a channel (rounding in Ada3D's colour packing) | 39 |
| Really different (ruins built twice over, bushes, rocks and palms a different size, trunks painted wrong, a few triangle counts) | 27 |
| Refuse to run in the package (Store Named Attribute "color": Hazel, Lavender, Willow) | 3 |
| Make no mesh alone, in Heliopause either (part graphs given their geometry by others) | 10 |

Of the 365 variants baked: 211 the same, 74 the colour rounding, 63 really different (they are the same 29 models'),
17 not compared (given a plot). The 32 models to fix and the rounding are with Ada3D's session, with Heliopause's own
numbers for every graph and variant written by the bake to `Temp/ada3d-bake/reference.json` so it can check without
Unity. **Not done:** those fixes; Ada3D's `verify` (examples, pictures and reference pages for the 74 new kinds; one
allowance list that is Majeric's to widen); seeing any of it drawn in the game. Superseded and left in place: the
hand-made copy graphs (`Ada3DCopyGraphs`, `Assets/Ada3D/Sources`), whose documents the machine's replaced.

**2026-11-18, after the session's first fixes** (Unity's colour rounding; Set Position on points and curves;
examples, pictures and reference pages for the 74 kinds), the package rebuilt and all 238 baked again: **211 the same**
(159 before), 14 really different, 3 refuse to run, 10 make no mesh alone; variants 319 the same of 365, 29 different,
17 not compared. Left: Hazel, Lavender and Willow (Store Named Attribute "color"); the three ruins (built twice);
Rock and Mossy Rock; the Barn; the Gassho Farmhouse; the walk-in train, the level crossing, Tile Ford and Tile Yard
(triangle counts); the Colonnade; the Palm (unpainted faces); the Tussock. The session stopped at the account's usage
limit with these left and was sent them again.

**2026-11-18, after the session's second batch** (its commit `d9d11a7`; Ada3D's `verify` fails one check only, the
parts allowance that is Majeric's to widen), the package rebuilt and all baked again: **225 of the 228 models that
make a mesh are the same as their originals**, and 345 of 368 variants (17 are heroes on a plot, not compared). Left:
Hazel, Lavender and Willow (they run now, and paint some faces otherwise: the stored "color" attribute) and three of
the Gassho Farmhouse's 22 variants (+4 triangles). The walk-in train was the comparison's fault, not Ada3D's: it left
out what a Named Object node sets apart (the doors); with those counted it matches.

**Third batch** (its commit `2c03074`): Hazel, Lavender and Willow match. **226 of 228 models, 341 of 368 variants.**
Its fix gave every instance its point's colour, which broke two that had matched: the Fruit Tree (its fruit lose
their colour) and the Village Kit's Roof Light. The Gassho Farmhouse's four triangles are found: on the two gable
ends the bake has a point every metre down the roof's slope where Unity's build has one every two, the same outline
and area. All three are back with the session.

**Fourth batch** (its commit `815fb8e`): **all 228 models that make a mesh are the same as their originals, and 348
of the 351 variants compared.** The three left are the Gassho Farmhouse's, and there Ada3D is right: Heliopause's
`FormMesh.Stitch` means to put the roof strips' corners into the gable's edge and Unity's run leaves two of five out,
as T-junctions (to-do `bug-gassho-gable-t-junctions`); the bake has all five.

**The ruins.** Seven graphs the game places are kept under `Assets/Resources/HumbleAbode/Ruins`, outside the 238.
They are in the count now (`tools/ada3d-parity.py`: 245 placed graphs, 245 clean), their documents are filed under
`Assets/Ada3D/Models/Resources`, and their bakes go under `Assets/Ada3D/Baked/Resources`. Ada3D's session is
porting their seven kinds; until its package has them they are **not baked**.

**The ruins baked** (the session's commit `b2542c1`): six of the seven the same as their originals, and all 13 of the
ruins' variants the world places. The Sea Lighthouse has 10 triangles fewer and some stone shades otherwise; back
with the session. **Now: 245 placed graphs convert; 235 make a mesh, 234 the same as their originals; 361 of 364
compared variants the same**, the three being the Gassho's.

**2026-11-18, the conversion and the comparison are complete** (the session's commit `17ebe00`, its package rebuilt):

| | |
|---|---|
| Graphs the game places, by the library's record, the two worlds' plans and the ruins' folder | 250 |
| Convert clean and run in Ada3D (`tools/ada3d-parity.py --run`) | 250 |
| Filed as documents under `Assets/Ada3D/Models` | 250 |
| Make a mesh alone, and baked | 240 |
| Bake the same as the original: size, triangles, the area of every colour | 240 |
| Make no mesh alone, in Heliopause either (parts given their geometry by other graphs) | 10 |
| Variants the two worlds place (Humble Abode 408, Fair Weather 17 more), all baked | 425 |
| Variants the same as the original built with the same values | 404 |
| Variants not compared: a hero on its plot, which the bake fits afterwards | 18 |
| Variants where Ada3D's mesh is the right one (the Gassho's gables) | 3 |

Five graphs the library files as references, under `Landscape/Graphs`, are the wild's tufts, bushes, flowers, rocks
and reeds, placed by the million; the worlds' own list found them, and `tools/ada3d-parity.py` now counts whatever
that list names. `Ada3DVariants` counts both worlds into the one list. The Sea Lighthouse matched after one more fix.

**What is left of the task, none of it the conversion itself:**

1. **The game drawing the bakes.** Wired where `LayoutEdges` makes a feature's, a hero's and a kit part's kind, and
   seen in play on 2026-11-18 (Planet Workshop, 150 s: farms' variants, the oak, the wild's tufts and flowers).
   Wired the same day: the railway's fixed pieces (Rail Pier, Rail Tall Pier,
   Rail Pier Head, Rail Block, the four turnouts), the plain tiles (`LayoutTiles`), a tile's look and a hill portal
   (`LayoutEdges`), the rivers' rocks and plants (`LayoutRivers`).
   - **The first count missed what the code places by name** (found 2026-11-18): the 14 `Tile ... World` graphs
     (`TileKit.WorldSuffix`) and `Rail/Rail Bank Face`, in no plan and not marked in use by the library.
     `Ada3DVariants` now lists them, with each tile's looks (`LayoutEdges.TileLookKey`), the portals
     (`LayoutEdges.PortalInputs`) and the rivers' seeds (`LayoutRivers.BakeVariants`). Any new place that builds a
     graph by name must be added there, or it is in no count.
   - **Counts after that round** (2026-11-18, Ada3D at `841e692`): 265 placed graphs convert clean and run and are
     filed; 255 make a mesh and all bake the same as their originals; 514 variants baked, 493 the same, 18 heroes on
     plots not compared, 3 the Gassho's. Eight looks of `Tile Crossroads 20 World` had differed: a whole-number
     input past 2^24 (the four arms packed a byte each) lost bits in Ada3D, fixed in its session.
   - **Seen in play** (Planet Workshop, 159 s): tile looks and the rail piers and pier heads drawn from their bakes.
     Not confirmed by a run yet: the plain tiles, hill portals, turnouts, the block, the rivers' rocks and plants.
   - **The swap, corrected:** a variant with no bake of its own is drawn from its graph (it fell back to the plain
     bake, the model at other values); a swap takes the graph's unrealised copies with it, as the bake holds them.
   - **Not baked: the stations** (`RailNetwork`, `Rail Station`): each is built from the ground's heights under it,
     which only the running game samples. Its plain bake exists and is not drawn.
   - **Shaped per stretch, so no bake:** track, viaduct deck, bridges, walls, hedges, fences, the bank face at each
     crossing's span and skew (item 2). The bank face converts and its plain bake matches.
   - **Moving pieces:** the train (item 3).
   - After Ada3D's package is rebuilt, run `python tools/unity.py compile` before baking: the editor keeps the old
     engine until it refreshes.
2. **The 15 graphs handed a curve** have no variants to bake (above).
3. **Models with moving pieces** (below).
4. **Ada3D's `verify`** fails one check, by its session's report: the parts allowance for Heliopause's generator
   nodes, which Ada3D's rules leave to Majeric. Its commits are not pushed.
5. **The repository** carries 106 MB under `Assets/Ada3D` for this: 769 baked meshes and 265 documents.

**To settle before the game draws a baked model with moving pieces** (the train's doors, a solar flower's head): a
bake is one mesh with the pieces in it, and `Ada3DBaked` replaces only a graph's fixed near model, so the pieces
would be drawn twice. Nothing with moving pieces is wired to a bake today.

**The round, for the record.** One command does it for whatever converts:
`python tools/ada3d-copy.py --game` converts every graph, files those the game places that converted clean and ran,
and bakes them as an editor job (a document a frame). Then `ModelBench.Pairs(folder, graphs...)` renders each baked
model beside its graph on the bench, about a second each.

- 28 of the game's 238 placed graphs convert clean and run in Ada3D today.
- 24 of them are baked, and each is the same as its original in size, triangle count and the area of every colour
  (the bake's own report), and looks the same on the bench: ![Pergola](img/ada3d-bench-pergola.jpg)
- 3 wait on the Unity package being rebuilt with Ada3D's new nodes (Leaf Cluster wants Mix; Facet Dome and Vault want
  Switch): the converter has them, the engine inside the package is the older build.
- 1, Lavender, makes nothing without the points the game hands it as it runs: one of the models in the question below.
- The other 210 wait on the 72 node kinds, being ported in Ada3D's own session.
- The game does not draw these 24 from their baked models yet: only kit parts and heroes are wired
  (`Ada3DBaked.Swap`, `SwapOnPlot`). Wiring the rest is one call where each kind's output is made in `LayoutEdges`
  and wherever else a graph is built; not done, and not checkable without playing the game.

**Models the game gives values to: "Bake each variant"** (Majeric, 2026-11-17). A farm building at its plot's size
and climate, a tree by its seed, a crop in its colour: each set of values the world uses is baked as a model of its
own. It is a small list. Counted from Humble Abode's plans, completed as the game completes them when a cell loads
(`Ada3DVariants`, Tools > Ada3D > Count the world's variants, about 4 minutes in edit mode): **408 variants of 60
graphs stand for 3.84 million placed features**, the most of any graph being the Field Barn's 23. Besides those,
4,211 buildings are composed of kit parts, which are fixed meshes.

- The list, with the values each variant is built with, is `Assets/Ada3D/Models/variants.json`. Count again after
  the world's plan changes: a variant not in the list is drawn from its graph, as before.
- `Ada3DBake` bakes each listed variant of a document beside its plain bake, in a folder named as the graph is, and
  compares it with the original graph built with the same values. Tried on what converts today: 20 variants baked;
  Farm Block's three, at 7 x 3.2 x 5 m, are the same as the original's in size, triangles and colours.
- `Ada3DBaked.SwapVariant`, called where `LayoutEdges` makes a feature's kind, draws the variant's bake, else the
  graph's plain bake, else the graph. Compiles; **not seen in the game**, which this work may not play.
- By the graphs' own inputs (`python tools/ada3d-inputs.py`, no editor): of the 229 placed graphs found, 95 take no
  inputs, 110 take numbers or colours, and 33 are handed geometry.

**Still open, and Majeric's: the 15 graphs handed a curve as the game builds a place** (walls, hedges, ways, track,
bridges swept along a lane's or a line's own curve). Every stretch is its own shape, so there is no list of variants
to bake: baking them would be baking the world's every border. They need either Ada3D's engine in the game for those
alone, or to stay on Heliopause's nodes in the game while their graphs are kept in Ada3D. Not needed until their
nodes are ported. The 12 handed a plot (Region, Paths) are the heroes: fitted to the plot by `SwapOnPlot`.

**Not counted yet:** Fair Weather's plan; the ruins' graphs under `Assets/Resources/HumbleAbode/Ruins`, which lie
outside `Assets/GeometryNodes` and so outside the converter's run and the 238.

## Majeric's decisions (2026-11-17)

1. **Bake in the editor.** A part is modelled as an Ada3D graph and baked to a mesh in the editor, as the Solarpunk
   Shuttle is. Ada3D's engine does not run in the game.
2. **Agents copy, Majeric refines.** Agents rebuild each existing part as an Ada3D graph that matches today's; Majeric
   then edits any part in Ada3D and bakes again.
3. **One whole building first**, before any kit. Civic Hall is assumed; Majeric may name another.

This replaces the trial's limit "a scratch scene only, nothing in GameAssets or the kits" (2026-11-10) for buildings.
Heliopause's own Geometry Nodes stay for everything else; their future is still Majeric's to decide.

## What is there today (read from the code, 2026-11-17)

- The kits are mostly C# mesh code (`Game/GeometryNodes/Nodes/World`: `TownKit`, `VillageKit`, `TowerKit`, `FarmKit`,
  `FormKit`, `FormKitB` and the form nodes), each wrapped in a thin graph asset.
- Saved graphs: Town Kit 50 parts, Village Kit 470 (a few dozen kinds in several earths), about 125 building graphs
  under `Assets/GeometryNodes/Buildings`, 27 of them level-of-detail graphs.
- The game loads a part's graph once (`GameAssets.Load`), evaluates it with no inputs (`LayoutTiles`, `LayoutEdges`)
  and draws the mesh as batched instances. A part is a unit mesh, scaled and turned by its placer.
- Ada3D has none of Heliopause's building nodes, and its runner refuses geometry inputs, so nothing converts by
  itself: each part is modelled again from Ada3D's core nodes.
- `SolarpunkShuttleBuilder` and `Ada3DDocumentGraph` already read a `.ada3d` document, run the engine in the editor
  and save meshes. `Ada3DStructureLook` already puts on vertex colours and flat faces.

## Why baking suits this

The unproved parts of the engine (a built player, IL2CPP, whole-graph rebuilds on the main thread, no instances,
colliders or levels of detail) only matter if it runs in the game. Baked, the game sees a mesh asset and nothing else
changes: placers, claims, batching, 60 fps and multiplayer are untouched, and a build needs no Ada3D assembly.

## The seam: a part's contract

The bake tool is the one owner of where Ada3D meets the game. A baked part must keep, exactly:

- its name and its place in the kit (so `KitCatalogue`, `TownPlanner`, `CityPlanner` and `LayoutEdges` don't change);
- its size, origin and facing (+Z forward; straights a metre long, storeys `HumanScale.Storey`);
- its material slots, vertex colours and flat shading (the Structure material);
- a closed, manifold mesh (`tools/manifold-report.py`);
- its levels of detail, where it has them.

## Steps

Each step ends with something Majeric can look at. Every check below needs Majeric's OK when it comes, with its time.

0. **Prove an agent can write an Ada3D graph.** Find how Ada3D lets a graph be made without the window (its harness,
   or the document's JSON), and rebuild one trial prop that way to an identical mesh. If agents can't, decision 2
   goes back to Majeric.
1. **A general bake tool.** Lift the shuttle builder's document-to-mesh part into `Ada3DBake`: a `.ada3d` object in,
   a flat, vertex-coloured mesh asset out, with a report (bounds, triangles, slots, open edges) set against the
   original graph's. A Unity menu, since Majeric's tools live in Unity.
2. **One building: Civic Hall.** Its graph in Ada3D, in named groups of at most about 25 nodes; baked; beside the
   original in an edit-mode picture. Majeric's look. Then Majeric changes it in Ada3D and bakes again, which proves
   the refining loop.
3. **Go or no-go**, Majeric's call, on what step 2 showed.
4. **Town Kit** (50 parts). `LayoutTiles` takes a baked mesh where one exists and the old graph where not, so parts
   move over one at a time and both can be compared.
5. **Village Kit.** One graph per kind with a Colour input, baked once per earth.
6. **The building graphs**, province by province, heroes first.
7. **Retire the C# kit code**, a kit at a time, only on Majeric's word.

## Step 0, done 2026-11-17: yes, through the converter

An agent can make an Ada3D graph with no window open. The way that works today:

1. Build the graph with Heliopause's `GraphBuilder` from core nodes only, and save it as a graph asset.
2. Convert it with Ada3D's harness, from Ada3D's folder (about 18 s with the build, a second or so a graph after):
   `dotnet run --project Ada3D.Harness -- unity-convert "<asset or folder>" "<output folder>" [--no-run]`.
   It writes a `.ada3d` document Majeric can open and edit, and `conversion-report.md` naming any kind Ada3D lacks.
3. `Ada3DDocumentGraph.ToGraphAsset` reads the document in the editor for the bake.

Checked: the Water Barrel converted afresh has the same graph, value for value, as the trial's
(`Assets/Ada3D/Water Barrel.ada3dgraph`), whose mesh was measured the same as the original on 2026-11-10. No mesh
was built again, and the editor was not used.

Ada3D's own MCP server (`mcp-serve`: add node, connect, set value, result, capture) is the direct way, but it cannot
save a document, make a node group or expose an input yet, so it is not usable for this today.

**What the converter says of today's graphs** (`--no-run`, 13 s for all): 4 of the 126 building graphs and 11 of the
530 kit parts convert clean. The rest use kinds Ada3D lacks, of three sorts:

- **The kit's code as a node** (`Building/Terrace Part` 282 graphs, `Building/Tower Part` 108, `World/Town Part` 50):
  these are the parts to model again, which is the plan.
- **The building grammar** (`Building/Footprint` 111 graphs, `Prism` 58, `Doors`, `Floors`, `Plant Rim`, `Inset
  Sweep`, `Barrel Vault`): each needs a node group of core nodes that does the same, made once and shared.
- **General nodes Ada3D has not got**: `Utility/Switch`, `Utility/Mix`, `Utility/Float to Integer`,
  `Curve/Curve to Points`, `Curve/Quadratic Bezier`, `Geometry/Bounding Box`, `Geometry/Separate Geometry`,
  `Point/Distribute Points on Faces`, `Point/Rows on Revolve`. To ask of Ada3D; until then a copy works round them.

**A seam found:** 51 building graphs, Civic Hall among them (133 nodes), stand themselves on their plot inside the
graph (`Building/Plot Frame`, `Foundation`, `Settle on Ground`), and 46 make their own colliders (`Geometry/Box
Collider`), 43 their levels of detail. A baked building has no plot. So the bake makes the building at the origin on
flat ground, and who then stands it on the ground, with which colliders, needs one owner on the game's side. That is
Majeric's call before step 2; the kit parts (steps 4 and 5) don't have this problem.

## Step 1, built 2026-11-17: the bake tool

`Assets/Scripts/Game/Editor/Ada3DBake.cs`, under Tools > Ada3D:

- **Bring in and bake a model file...** copies a `.ada3d` document into `Assets/Ada3D/Models` and bakes it.
- **Bake all models** bakes every document in that folder again.

Each object of a document that carries one graph becomes a mesh asset of its name in `Assets/Ada3D/Baked`, written
over the one already there so whatever points at it keeps pointing at it. The graph runs once (not twice, as
`Ada3DStructureLook` must): flat faces, vertex colours from what the graph painted or else the slot's material, a
submesh for each slot in use. The Console's report gives triangles, vertices, size, centre, colours, slots and open
edges, and sets size and triangles beside the Heliopause graph of the same name under `Assets/GeometryNodes` when
there is exactly one. From code: `Ada3DBake.BakeDocument(path)`, `Ada3DBake.Run(graphAsset, inputs)`.

A document keeps its place: `Models/Props/Village/X.ada3d` bakes to `Baked/Props/Village/X.asset` and is compared
with `Assets/GeometryNodes/Props/Village/X.asset`. Submeshes are in material slot order (0 structure, 1 plants).
First run, the Water Barrel: 144 triangles, the same size and triangles as the original, no open edges, about a
second in edit mode. Not done here: levels of detail, colliders, and giving a baked mesh to `LayoutTiles` (step 4).

## Step 2, built 2026-11-17: Civic Hall, copied and baked

![The original](img/ada3d-civic-hall-original.jpg) ![The copy, baked](img/ada3d-civic-hall-baked.jpg)

`Assets/Scripts/Game/GeometryNodes/Editor/Ada3DCopyGraphs.cs` (Tools > Ada3D > Create Copy Graphs) builds Civic Hall
again from nodes Ada3D has, saved at `Assets/Ada3D/Sources/Buildings/Civic/Civic Hall.asset`: 6 nodes at the top
(Terrace, Hall, Roof) over 12 groups, the largest 32 nodes. The converter took it clean and ran it in Ada3D (4,252
faces, 198 ms). Baked: 5,744 triangles, 39.28 x 12.54 x 21.71 m against the original's 39.15 x 12.54 x 21.66 on its
43 x 26 plot, 6 colours, two slots, no open edges, manifold by `tools/manifold-report.py`.

**The grammar as plain nodes** (reuse these for the next buildings):

- *Band*: `BuildingOps.Band` as a grid bent onto the parabola by Set Position, with Grow doing the grammar's inset.
- *Band Slab*: the grammar's Prism (the band raised, its underside joined, sides and top painted).
- *Slab Rim*, *Floor*: `PrismWriter.Rim` and `Building/Floors` as stacked slabs.
- *Door*: `DoorsNode.Door` as five boxes; *Set on the Band* puts one on the front, facing out.
- *On the Crescent*, *Rim Planting*, *Bush*: the columns, planters and roof planting.

**Different from the original, on purpose or by approximation:** three doors set evenly (the original's Along Front
gives four, one hanging past the terrace's end); the roof's bushes at slightly different spacings; insets
approximated at the band's ends (centimetres); no foundation, plot fitting, colliders or levels of detail; the
seed's choices (the crescent's Sag, the white) are inputs, so one bake is one variant.

**How a copy is made** (about a minute end to end, all in edit mode):

1. Add the building to `Ada3DCopyGraphs`, compile, `Ada3DCopyGraphs.CreateAll()`.
2. `unity-convert` the source asset (step 0) and put the `.ada3d` under `Assets/Ada3D/Models` in the same folders.
3. `Ada3DBake.BakeDocument(path)`; read the report.
4. Pictures: `GraphLibrary.Picture(meshPath, jpg)` for the baked mesh, and a `Temp/graph-library/job.txt` line with
   `GraphLibrary.Start()` for the original, both in under a second.

Once Majeric has changed a model in Ada3D, its document is the one to keep: don't convert over it again.

**Not yet tried: the refining loop** (Majeric changes the document in Ada3D, bakes again). To-do:
`test-ada3d-civic-hall`. Step 3, the go or no-go, waits on that look.

## Step 4, begun 2026-11-17: the Town Kit, and what it showed

Majeric: "Go: Town Kit". Built:

- **Ten of its 28 parts**, the swept ones (Band, Wash, Wall, Rim and Rail, a straight and a corner each), in
  `Ada3DCopyGraphs`. A wall's section is one Curve From Points node, swept a metre (*A Metre Along*) or a quarter turn
  (*Quarter Turn*) and painted by where each face is. All ten convert clean, are manifold, and bake to the originals'
  size; the corners match triangle for triangle and colour for colour, the straights have fewer triangles (one run where
  the kit's have a lap piece at each end).
- **The game takes a baked model**: `Ada3DBaked.Swap` (`Game/Ada3D/Ada3DBaked.cs`), called where `LayoutEdges` makes
  a kit part's kind, puts the baked mesh in place of the graph's near model and keeps its far levels. It finds the mesh
  by the graph's own path, so it serves the village kit as it stands. Tools > Ada3D > Draw baked models turns it off.
  `GameAssetsBuildStep` puts the baked meshes in a build's catalogue. Checked in edit mode on four parts.
- **`python tools/ada3d-copy.py [--only "<folder>"]`**: create the copy graphs, convert, file the documents and bake,
  in one command with the report. It leaves alone any document changed since its last conversion (edited in Ada3D),
  by the hashes in `Assets/Ada3D/Models/converted.json`.
- The bake's report now compares the area of each colour, and its open-edge count minds which way faces run.

**Found: the world doesn't place the Town Kit.** A town building of the Town Kit is planned only for settlements in
`TownPlanner.PlanetTrial`, which is empty; every village, town and city is composed from the Village Kit
(`VillageComposer`, `CityComposer`). A play session at town 28 (cell 3582, 67 s to load) swapped no part. So the ten
copies are right but nothing draws them, and the remaining 18 Town Kit parts would be work nobody sees. **The kit to
move is the Village Kit**; which of its kinds first is Majeric's call.

**Found: what copying costs.** The swept parts suit a graph: the section is the design, and it is one node. The
other parts (shrubs, blobs, domes, vaults, gables) are fixed lumps made from seeded numbers; a graph of plain nodes
can only approximate them, a part at a time. The Village Kit's kinds are of both sorts (`TerracePartNode`,
`TowerPartNode`, 870 lines).

## The heroes, 2026-11-17: baked buildings drawn in the world

Majeric: "Test a few buildings that the world actually draws. Not Village Kit nor Town Kit." The settlements' heroes
(`Layout/Heroes`) are the civic graphs, so: Civic Hall (downtowns, market halls), and now Pavilion (chapels),
Fountain (wells) and Lookout (clock towers) in `Ada3DCopyGraphs`. Those three were plain nodes already but for the
plot, the seed and a door; all convert clean and bake triangle for triangle as the originals (420, 432, 536), manifold.

![Market hall, from its graph](img/ada3d-market-hall-graph.jpg) ![Market hall, baked](img/ada3d-market-hall-baked.jpg)

**Who stands a baked building on its plot** (the seam, answered for the test; Majeric may change it): the game does,
in `Ada3DBaked.SwapOnPlot`, called where `LayoutEdges` makes a hero's kind. It centres the baked model on the plot in
plan and shrinks it in plan to fit a metre in from the edges, to three quarters at the least, as `CivicGraphs`'
`Body.Finish` does. The graph still runs: its far levels and colliders are kept, only its near model is replaced.

**Seen in play**, baked models on and off from the same views (three sessions, 186 to 254 s each, 62 s to load):
market hall 3327 (the Civic Hall on a 34.4 x 20.8 plot, shrunk to fit), chapels 6271 and 12735, well 2877. Each baked
building stands where its graph's did, the same size and colours; the pictures are in `img/ada3d-*-baked.jpg` and
`-graph.jpg`. `python tools/cell-look.py <folder> <cells>` takes them and names what was swapped.

**Not carried by a baked hero:** the graph's foundation (under the ground on a level pad, so nothing shows); what the
seed chose (every baked pavilion is one size and one white, every hall one curve); the Lookout was not seen (no
clock tower stood in the cells tried). To-do: `test-ada3d-heroes`.

## Majeric's review, 2026-11-18: standing on the ground, doors flush

Majeric's Model Review comments (2 to 34) named two themes: "the building doesn't sit flush on the ground with a foundation
that makes the building look like it's actually standing on the ground", and "doors and window aren't flush with the
building". **Where a fix goes** (Majeric, 2026-11-18, asked): no document had been edited in Ada3D (`converted.json`), and
most buildings are one Heliopause node, so the fixes go in Heliopause's graphs and node code; then Ada3D's own
`Ada3D.GeometryNodes/Heliopause/port.py` copies the changed sources, `Unity/Build-Package.ps1` rebuilds the package (both
in Ada3D's repository, generated copies only) and `tools/ada3d-copy.py --game` converts and bakes.

**How a building meets the ground, decided from how the game stands them:** the world levels a pad under each hero
(`Heroes.Pads`) and a yard under each farmstead (`FarmPlanner.YardPads`), so a building's floor line is the ground's and
its doors open onto level ground. A model carries, besides: a stone foundation reaching below its floor line by
`GroundRule.Depth` (the farm and town forms had theirs, 3 m; the heroes' `Building/Foundation` built nothing when there
was no ground to read, which a bake never has, and now builds its plinth to its Below depth); and steps that run on
below the floor line (`FormKitB.StoopZ`, `StoopDepth` 1.1 m) in front of every ground-floor door, so on falling ground
the steps meet it and on level ground they lie under it. Ramps and stairs the same (the Einhof's earth ramp a solid bank,
the Stadel's flight and the hill and turf houses' steps on stone to that depth). Research: a building on a slope stands on
a plinth that shows on the low side, with steps down to the grade; a game that places a fixed model at one point's height
sinks its base past the fall (Majeric, 2026-11-12, `GroundMeeting`).

**Doors flush:** `Building/Doors` stood each door Offset out from its outline with nothing behind the frame; its posts,
lintel and canopy now reach back into the wall, measured to the outline behind each post, so curved walls (the Lookout's
core, the Observatory's drum, Civic Hall's crescent) close too. Along Front keeps every door half a door and its frame
in from its run's ends. The cottage pair's door stood in its plinth's face; it now stands proud of it.

## Node parity, 2026-11-17: what Ada3D lacks

Majeric: "I built Ada3D geometry nodes after the Unity Geometry nodes with the intention of having node parity where
it makes sense", and, asked whether to port the missing general nodes: "Yes, port them". Ada3D's converter over every
graph under `Assets/GeometryNodes` (987, `--no-run`, 15 s): 68 convert clean, 919 use a kind Ada3D lacks, 118 kinds
in all. Graphs using each, most used first:

- **General nodes, where parity makes sense** (to port, the first ten first): Utility/Switch 114, Geometry/Bounding
  Box 111, Utility/Mix 107, Curve/Curve to Points 105, Mesh/Points 104, Input/Spline Parameter 67, Geometry/Separate
  Geometry 63, Utility/Align Rotation to Vector 56, Curve/Quadratic Bezier 46, Point/Distribute Points on Faces 39;
  then Point/Rows on Revolve 30, Utility/Float to Integer 26, Curve/Offset Curve 11, Curve/Sample Curve 8, Mesh/Mesh
  to Points 8, Sample/Geometry Proximity 8, Utility/Vector Rotate 8, Sample/Raycast 5, Curve/Trim Curve 4, Mesh/Lattice
  Mast 4, Curve/Curve Length 3, Geometry/Named Object 3, Curve/Points to Curve 1, Point/Transform Instances 1,
  Group/Get Context 15 and Set Context 2, and the region and terrain nodes (For Each Region 29, Footprint Exclusion 21,
  Voronoi Regions 3, Lloyd Relax, Split Lots, Heightfield, Slope).
- **Unity's own, where it doesn't:** Geometry/Level of Detail 344, Box Collider 79, Point Light 27, Cylinder Collider 7,
  Sample/Physics Raycast 11, Input/Scene Time 1.
- **Heliopause's grammar and one-node models** (Majeric's call whether Ada3D carries them): Building/Footprint 135,
  Foundation 74, Prism 68, Plot Frame 61, Settle on Ground 60, Doors 33, Floors 25 and the rest of Building, Town, Tile
  and Terrain; Terrace Part 286, Tower Part 108, Town Part 56 and each farm and province building.

The port is work in Ada3D's repository under its rules (`F:\Development\AdaSuite\Ada3D\ORIENTATION.md`, "Add a
geometry node": a node there needs its kind, descriptions, an example document, its reference page and harness checks
before `verify` passes). Not started. To measure progress: run the converter again and count the clean graphs.

## Kept in mind

- **Visual targets.** Copies first, so the look doesn't move; refinements go toward `docs/visual-targets.md`
  ("Buildings and architecture", the city reference's families, the Landscape scene's building graphs).
- **Humble Abode's baseline.** The layout and plan checksums read the plan, not the meshes, so an exact copy should
  leave them matching; confirm at step 4. A refined part that changes size changes Humble Abode on purpose: its own
  commit and a fresh baseline.
- **Graph Library.** Majeric's verdicts in the `audit` collection carry over to the Ada3D part of the same name.
- **The package is referenced by path** on this machine. Baked meshes are committed, so only baking needs it.

## Asked of Ada3D, on its side and under its rules

None blocks this plan. The nine general nodes listed under step 0 would make copies shorter and closer. The MCP
server saving a document, making groups and exposing inputs would let agents work in Ada3D directly. The package carrying colours and faces would drop `Ada3DStructureLook`'s second run. Geometry
inputs, colliders, lights and levels of detail as lists would be needed only if graphs ever run live.

## Open

- Which building goes first, if not Civic Hall.
- Where a building's box colliders come from today, and so what a baked part must hand on. Not yet read from the
  code (Civic Hall's graph has no Box Collider node); settle it in step 2.
