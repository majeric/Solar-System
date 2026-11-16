# Z-Fighting Detector

Majeric (2026-11-03): an editor tool that analyses meshes and finds the triangles that may Z-fight, "so a developer can
select a procedurally generated model, run an analysis, and immediately see exactly where potentially Z-fighting
geometry exists and which triangles are responsible."

Open it from **Tools > Mesh Analysis > Z-Fighting Detector**. It never changes a mesh.

## Use

1. Pick what to analyse:
   - **Selection:** the selected objects and everything under them.
   - **Active scene:** every drawn mesh in it.
   - **Mesh asset:** a single mesh, on its own.
   - **Graph:** a Geometry Nodes graph, built with its defaults: its loose meshes, parts, named objects and every
     instanced copy where it was placed, all at the nearest level of detail.
2. Set the tolerances if the defaults don't suit:

   | Setting | Default | What it means |
   |---|---|---|
   | Distance | 1 cm | Surfaces closer than this over an overlap are reported |
   | Angle | 1° | Planes within this angle of each other count as parallel |
   | Minimum area | 1 cm² | Smaller overlaps are left out |
   | Across meshes | on | Compare different renderers' triangles, not only each mesh's own |
   | Crossings | on | Look for triangles crossing at a shallow angle |
   | Shallow below | 5° | Crossings shallower than this are a risk |
   | Steep crossings too | off | Also list ordinary crossings |
   | Same point within | 0.1 mm | Corners this close count as one point |
   | Coplanar within | 0.1 mm | A gap smaller than this counts as no gap |
3. Press **Analyse**. A bar shows progress, and **Cancel** stops the run. The editor stays usable meanwhile, because the
   comparing runs on worker threads.
4. Read the list. Each row is a group: one kind of conflict between the same two meshes, with its count, total area,
   mean gap, largest angle and centre. Click a column to sort by it. Open a group to see its triangle pairs.
   - Click a row to highlight it in the Scene View, and double-click to frame it there.
   - The panel under the list names the two objects, meshes, submeshes and triangle indices. Its buttons are
     **Frame** and **Select objects**.
   - In the Scene View, conflicts are filled and outlined in red, lifted slightly towards the camera so the overlay
     doesn't fight itself. The selected one is yellow. Click a conflict's dot to select it.
   - Geometry from a mesh asset or a graph is drawn at the world origin.
5. **Export CSV** or **Export JSON** writes every pair with its numbers.

### What it reports

| Kind | Evidence | Meaning |
|---|---|---|
| Duplicate | Confirmed overlap | The same triangle twice, whatever the corner order or winding |
| CoplanarOverlap | Confirmed overlap | Two triangles in one plane, overlapping |
| NearlyCoplanar | Potential artefact | Overlapping, almost parallel, closer than the distance tolerance |
| BackToBack | Potential artefact | Overlapping in one plane but facing apart: back-face culling shows only one, unless both sides are drawn |
| ShallowIntersection | Potential artefact | Crossing at a shallow angle, so the two surfaces stay close along a band |
| Intersection | Ordinary | A steep crossing, an ordinary join. Listed only when asked for |

"Confirmed overlap" means the geometry really overlaps, and the two surfaces fight wherever both are drawn. "Potential
artefact" means they may fight depending on camera distance and depth precision.

Triangles that only share an edge or a corner are never reported. They have no overlapping area, and crossings that
share a corner are skipped. Faces of objects with negative scale are compared by the side Unity actually draws.

### The validator: pass or fail for many models

Majeric (2026-11-15). **Tools > Mesh Analysis > Z-Fighting Validator** runs the same analysis over many models, each on
its own, and says which need the detector.

1. Select graphs, prefabs, imported models, meshes, scene objects, or folders of them (a folder gives every graph, prefab,
   model and mesh under it).
2. Press **Validate selection**. A progress bar names each model, and its Cancel stops after the current one.
3. Read the list, worst first:

   | Verdict | Meaning |
   |---|---|
   | Fail | Confirmed overlaps facing the same way: duplicates or coplanar overlaps |
   | Error | The model couldn't be built or read; the row says why |
   | Warn | Potential artefacts only: nearly coplanar, back to back, shallow crossings, and faces built twice to show from both sides (the detector lists those as duplicates; culling draws only one) |
   | Empty | Nothing to check: a graph that builds nothing from its defaults (one that needs a Region or Footprint), or no readable mesh |
   | Pass | Neither |

   The table has a row a model: verdict, name, folder, triangles, overlapping pairs and their area, potential pairs,
   the worst group (its kind, the two parts, its area) and seconds. Click a column to sort by it, use the **Fail**,
   **Warn**, **Pass** and **Other** buttons and the search box to filter, click a row to select the asset, and
   double-click it to open the detector on it. The panel under the table has the row in full, with **Select** and
   **Open in Detector**. **Export TSV** writes the table.
4. **Validate every graph and prefab** runs the asset check below and shows its table. **Show last check** shows the
   table the last such run wrote, a build's included; the window opens on it, and rereads it when a newer one appears.

It runs on the main thread, so the editor waits while it works. It runs in play mode too, for models built at run time
(the space elevator's stations): select them in the Hierarchy. Scene objects are read in world space, so one far from the
origin picks up float error of about a millimetre at 10 km. From a script:
`ZFightingValidator.ValidatePaths(paths, reportPath)` returns the summary line and writes the table;
`ZFightingValidator.Validate(model, settings)` gives one model's result.

### The asset check: every graph and prefab, on each build

Majeric (2026-11-15): "iterate through the assets as a part of the build process so that we can catch them early."
`ZFightingAssetCheck` runs the validator over every Geometry Nodes graph and prefab under `Assets/`:

- **On each player build**, before it starts. It only warns and never stops a build (Majeric: "Warn, never stop").
  **Tools > Mesh Analysis > Check Assets on Build** turns it off and on (on by default, kept per machine).
- **Tools > Mesh Analysis > Validate All Graphs and Prefabs** runs it now, with a Cancel, and shows the table in the
  Z-Fighting Validator window (Majeric, 2026-11-15: "we need to display the table in an editor").

It writes the whole table to `Logs/z-fighting-assets.tsv` (verdict, counts, areas, the worst group, seconds per model),
logs one summary line, and gives the 25 worst failing models a Console warning each; click one to select the asset.

**In the game, or not** (Majeric, 2026-11-15: "isolate demo models from models we use in game... only focus on fixing
the assets that are used in game"). Every graph the game uses is loaded through `GameAssets.Load`, which, played in the
editor, notes each one in `ProjectSettings/GameGraphsUsed.txt` when play ends. The check marks a model **in game** when it
is in that list, is a graph one of those is built from, or is a prefab. The table has an **In game** column and an
**In game only** filter, the summary counts them apart, and in-game failures come first. The list only grows, and
knows only the places played: one session at the start gave 365 graphs, 684 with their parts. A graph the game uses
only through a bake (the shuttle's) isn't in it. Delete a line, or the file, to start again.

**Overlaps that can't show** (Majeric, 2026-11-15: "Find the visible ones first"). The five largest in-game failures
turned out to be nothing anyone could see, so the validator sets two sorts of same-facing overlap aside. They are
counted in the **Can't show** column and no longer fail a model:
- two faces drawn alike, one material and one colour (vertex colours and the material slot, read with the triangles):
  whichever wins a pixel, it looks the same. Rail Bore's floor slabs, laid overlapping on purpose, and faces built twice;
- in an asset, two undersides within 2 cm of the model's own ground: the ground, or the part it stands on, covers them.
  The farm buildings' wall and plinth undersides. A model whose foot can be seen from below (a train, a bridge) is
  wrongly excused by this one. Scene objects don't get this rule.

The detector's own list is unchanged and still shows them. With the rule: 178 fail of 1,012, and in game 81 of 700,
which are 30 distinct models once colours and detail levels are folded together.

**The fix as a rule the builders apply** (Majeric, 2026-11-15: "capture fixes that can be encapsulated as procedural
fixes that can be applied universally across models"; "Both, kits first"). Nearly every fix made by hand was one move:
where a face of one box lies in a face of another facing the same way, pull one 1 cm inside. `GeometryNodes.BoxSeparation`
does it: given a kit's boxes in the order made, a later box's face lying in an earlier box's is pulled 12 mm inside, boxes
of one look are left flush, and overlaps under 5 mm are left alone. It costs nothing in the game beyond the arithmetic when
a part is made, and the solids stay closed. Wired into `TowerParts.Writer`, so into every tower and village kit part: the
Shop Front and Workshop Front, failing in all twelve colours, pass. Also wired (2026-11-15): the province and farm forms' kit (`FormKitB.KeepBoxes` and `DrawBoxes` round each form's build in `FormNodeB`, across its walls, roof and details) and the walk-in train's clusters (`TrainGraphs.InFrame`: a car, a door's leaf and a gangway each its own frame, a cluster yielding to those drawn before it). Bale Tani and Vault Byre pass with it. Not reached by it: walls that aren't plain boxes (Oast Barn's kilns, Einhof), faces written one at a time, and the train's 1 mm growth. Still to build:
and a node that does the same for any mesh, for swept and round parts, kept to small ones as it runs when the game builds
the graph.

The validator's "drawn alike" test now compares the two faces' colours at the place they overlap, worked out between
their corners' colours, not the corners' colours themselves: a wall shaded from foot to top has corners unlike a smaller
face lying in it, yet they are one colour where they overlap.

**For any mesh: the node `Mesh/Separate Coplanar Faces`** (`CoplanarSeparation`). Where a face of one solid lies in a
face of an earlier one, within 5 mm, facing the same way and of another look, the later solid is squashed along that
face's normal: nothing at its far side, the full move at the face, so it stays closed. A solid is the faces joined edge
to edge; meshes over 20,000 faces pass through untouched. It is a node to put in a graph and look at, not something the
kits run on every part: it can't tell a face that shows from one set against something, and would pull the later of two
fittings' backs 12 mm off their wall. It was tried inside the kits and taken out again for that. For the same reason the
tower and village kits' boxes say which face is their back, and `BoxSeparation` pushes a back into the wall where it pulls
any other face in.

**Windows at a distance** (Majeric, 2026-11-15: "Windows are the worse offender of z-fighting.. particularly at a
distance"; and that it switches on at a set distance). The depth buffer isn't the cause: it is 32-bit float, reversed,
good to a tenth of a millimetre at a kilometre. The levels of detail are. A building's middle and far levels are made by
snapping its corners to a grid (0.5 m, then 2 m), and a window standing 3 cm proud of its wall lands exactly in the wall's
plane: glass in stone, from the distance that level takes over. The check had only ever read the near level.
- `CoplanarSeparation.LiftDetails` cuts the smaller of two such faces, the detail, loose on corners of its own and stands
  it 2 cm off the larger; a detail on a detail is lifted again, up to six layers. `Geometry/Level of Detail` does it to
  its Middle and Far inputs, so every graph with levels has it with no graph rebuilt.
- The validator reads a graph's middle and far levels too when it has any (`MeshTriangleExtractor.FromGraph(graph, max,
  level)`), and says "At the far level: ..." when that is where the worst is. The asset check takes about 65 s for it,
  where it took 26.

After it, in game: 53 fail of 709, 15 of them only at a distant level, and none of those a window: Round Roof and Terrace
in six colours each, the Fountain, Trullo Store and Water Barrel, round shapes whose faces fold onto one another.

**Hairlines.** The validator also sets aside an overlap under 5 mm across, however long (its area over the shorter of the
two triangles' longest edges). Kits slide their solids a fraction of a millimetre apart, or grow them by one, to keep
them closed, which leaves such lines where one band of wall meets the next: Oast Barn's 2.8 m2 was all of this kind.

With both: 142 fail of 1,012; in game 47 of 700, 19 distinct models. With the farm kit and the train wired: 140, and 45 in game. With backs sunk and hairlines set aside: 116, and 38 in game, 12 distinct models.

What it leaves out, and its limits:
- `ProjectSettings/ZFightingSkip.txt` lists asset paths and folders to skip, one a line. The ten whole-landscape
  graphs of the Landscape scene are in it: they take from 2 s to 8 minutes each. Skipped rows are in the report.
- A graph that builds more than 250,000 triangles is built and counted but not analysed ("Skipped").
- A build's check stops after 120 s and says how many assets it didn't reach. It can't interrupt one graph's own
  build; while it works, `Logs/z-fighting-assets.current.txt` names the asset in hand, so a hang names its cause.
- Imported pack models aren't walked, and nothing built only in play (the space elevator) can be: it is no asset.
- Graphs that need a Region or Footprint come back Empty.

Measured 2026-11-15: 1,012 assets in 68 s with five landscapes in the skip list, of which 42 s was five more now
listed too, so about 26 s a build. First result: 309 fail, 310 warn, 353 pass, 30 empty. In game: 700 models, 149 fail,
231 warn, 302 pass; 102 of the failures are Kit Parts, many the same part in several colours and levels.

### From code

```csharp
MeshTriangleExtractor.Extraction e = MeshTriangleExtractor.FromGraph(graph);   // or FromGameObjects, FromScene, FromMesh
ZFightingReport report = TriangleOverlapAnalyzer.Analyze(e.Set, new ZFightingSettings { DistanceTolerance = 0.005 });
string csv = ZFightingReportExporter.ToCsv(report, e.Set);
```

`Analyze` takes an optional `ZFightingProgress` and `CancellationToken`, and it is safe to call off the main thread.

## Folder structure

```
Assets/Scripts/MeshAnalysis/
  Core/    Heliopause.MeshAnalysis (editor only, no engine references): Double3, TriangleSet,
           TriangleSpatialIndex, TriangleOverlapAnalyzer, ZFightingConflict (and the group and report), ZFightingSettings,
           ZFightingReportExporter
  Editor/  Heliopause.MeshAnalysis.Editor: ZFightingDetectorWindow, ZFightingValidatorWindow (and ZFightingValidator), ZFightingAssetCheck (and the build step),
           MeshTriangleExtractor, ZFightingSceneVisualizer
  Tests/   Heliopause.MeshAnalysis.Tests: NUnit edit-mode tests of the core
```

The core is plain C#, so it can be tested without a scene and runs on worker threads. Everything that touches Unity is in
`Editor/`. To use the tool in another project, copy the folder. Its only dependency outside the folder is the
`GeometryNodes` assembly, for graph input. Remove `FromGraph` to drop that.

## Tests

The tests are in `Tests/TriangleOverlapAnalyzerTests.cs` and cover:
- duplicates, partial coplanar overlaps (checking the area) and nearly coplanar pairs, inside and outside the tolerance;
- triangles sharing an edge or a corner, separated triangles, the across-meshes switch, back-to-back pairs and mirrored
  sources;
- shallow against steep crossings, degenerate triangles, a 3,200-triangle grid with one added duplicate (checking that
  comparisons stay local), and the CSV and JSON escaping.

Run them in the Test Runner (Window > General > Test Runner, EditMode, `Heliopause.MeshAnalysis.Tests`). Under the
project's testing rule, they're run only with Majeric's OK. A run should take about a minute, most of it Unity starting
the Test Runner. The tests themselves take well under a second.

## How it works, and what it costs

1. **Extraction (main thread):** read each mesh's vertices and triangle submeshes, and move every corner to world space in
   doubles. Linear in vertices and triangles.
2. **Preparation:** each triangle's unit normal, plane, area and bounds. Degenerate triangles (area under a billionth of
   their longest edge squared) are skipped. O(N).
3. **Spatial index:** a bounding volume hierarchy over the triangles' boxes, split at the median along the longest axis,
   with four triangles per leaf. O(N log² N) to build with the sorts used, O(N) memory. A BVH rather than a spatial
   hash, because procedural models mix very large triangles with very small ones.
4. **Candidate pairs:** each triangle's box, grown by the distance tolerance, is looked up in the BVH. Only later
   triangles are kept, so each pair is seen once. About O(N log N + K) for K candidate pairs, never O(N²) unless every
   triangle really overlaps every other.
5. **Pair test:** for planes within the angle tolerance, project both triangles into the first one's plane, clip the
   second by the first (Sutherland-Hodgman), and measure the overlap's area and the mean gap across it. For steeper pairs,
   find where each triangle crosses the other's plane and whether those spans meet. Constant time per pair.
6. **Grouping:** by the two sources and the kind. O(conflicts).

Steps 2 to 5 run in parallel across cores. Memory is about 220 bytes per triangle while it runs (corners, normals, bounds,
the index), so a million triangles take about 220 MB.

## Limits

- It finds geometry that may fight, not fighting seen through a particular camera. Whether a near-coplanar pair
  flickers depends on distance, the near and far planes and depth precision (see below).
- The gap is the mean over the overlap's corners. A pair tilted within the angle tolerance can be closer at one end than
  that.
- Back-to-back pairs are listed as potential, since they only fight on double-sided materials. Material settings aren't
  read.
- Only meshes with Read/Write enabled can be read. Others are named in a warning.
- A skinned mesh is analysed in its current pose.
- At most 100,000 conflicts are kept per run, and the rest are counted.
- The Scene View draws at most 3,000 conflicts at once, the selected group first.
- Graphs are built with their default inputs only.
- Extraction runs on the main thread. A huge scene stalls the editor for as long as reading its meshes takes, before
  the progress bar appears.

## A depth-buffer mode, later

Majeric's spec asks for room for a GPU mode that finds real depth conflicts under a camera: its position, projection,
near and far planes and depth precision. It belongs beside the geometric analysis, not inside it, because coplanar
geometry and depth-buffer fighting are related but different problems.

The plan:
- **Producer:** render the scene's depth twice with tiny opposite polygon offsets, or render each renderer's depth into
  a buffer that keeps the two nearest depths per pixel.
- **Flagging:** mark pixels whose two nearest fragments are within the depth buffer's resolution at that depth.
- **Results:** map flagged pixels back to renderers (an ID buffer) and report them per renderer pair, with screen
  positions.
- **Placement:** it would produce its own result type, read the same `TriangleSource` names, and get its own tab in the
  window. The geometric core stays as it is.
