# Garbage collection in run-time world building: a study of recycling

Written 2026-11-21 for Majeric, who asked for the project's existing recycling to be carried on and improved. A study:
no game code was changed. To-do: `perf-gc-recycling`; the bug it serves is `bug-glitch-every-second-moving`.

## The short answer

Riding the flatbed at 30 m/s, the game makes about **2 MB of garbage a frame** (about 49 MB a second), and
**89% of it is made on worker threads**, not in the loader's steps on the main thread. Half of it is three things:
the fine ground's mesh building, laying strips and water onto the fine ground, and a boxed enumerator in the ground
edits. None of the three is recycled today: what the project recycles is GameObjects, merged meshes and whole cells,
which is the main thread's side.

So the work is a **scratch kit lent to each worker task** (lists, arrays and dictionaries cleared and reused), built
like the loader's own stack of spare `Work` objects, and three small fixes that are not recycling at all. Together
they should remove about three quarters of the garbage.

## What is recycled today

| What | Where | How |
|---|---|---|
| The loader's `Work` objects and its round's lists | `CellLoader.cs` (`spare`, `Ask`, `Release`; `kept`, `judged`, `candidates`) | A stack of spares; cancelled work goes back too. The round allocates nothing once its lists have grown |
| Copies of trees, signposts, colliders, piers | `TemplatePool.cs` (`Get`, `TakeBack`); handed back by `RemoveEntry`, `TakeDown` (`LayoutEdges.Loading.cs`), `RemoveStretch` (`LayoutEdges.Rail.cs`) | Children moved to an inactive holder. No cap, never destroyed |
| Merged meshes | `MergedMeshes.cs` (`Merge`, `TakeBack`) | A stack of up to 64 spare `Mesh`es, reused with `Clear()`. A piece cancelled before merging has its meshes destroyed, not kept |
| Cells kept hidden for turning round | Edges: `KeptHidden` = 48 (`LayoutEdges.Loading.cs`); ground: `KeptFine` (`LayoutCellGround.cs`); rivers keep a cell's dressing with its ground | Hidden, not rebuilt; the furthest go past the cap, none are kept once the camera has left |
| Graph results, once per kind of thing | `LayoutEdges.cs` (`templates`, `featureKits`, `groundOutputs`, `tileLooks`), `viaductKits`, `HeightTable.Asked` | A graph runs once per kit; later placings add a matrix to the tiles |
| Instance arrays and lists | `LayoutTiles.cs` (the 1023-matrix buffers, a group's arrays doubling), `LayoutWoods.cs` (lists cleared, rebuilt after a 15 m move) | Drawing allocates nothing per frame |
| Property blocks, group numbers, found-collider lists | `LayoutCellGround.cs`, `LayoutRivers.cs`, `LayoutEdges.Loading.cs`, `LayoutEdges.Rail.cs` | One of each, reused |

Not used anywhere in this code: `UnityEngine.Pool`, `ArrayPool`, `NativeArray` kept between builds, or
`Mesh.Clear` outside the merger. **Nothing made on a worker thread is recycled.**

## What was measured

One ride on 2026-11-21 (Majeric allowed two; the second never entered play, the editor did not answer in time, and
was not repeated): the solar system's scene, the flatbed at 30 m/s, the Profiler recording allocation call stacks
for 22 s, 546 frames, every thread. The ride began where the game starts, not at cell 3712 (the jump call failed).
Call-stack recording slows the game (median frame 32 ms), so read the figures as shares and as bytes a second;
at 60 fps the same garbage would be about 0.8 MB a frame.

- Mean 1,957 KB a frame, median 1,174 KB, a tenth of frames over 3,992 KB, the worst 18.8 MB. This agrees with
  Majeric's own captures of 2026-11-20 (about 1.5 MB a frame).
- Thread-pool workers 1,746 KB (89.2%); the main thread 207 KB (10.6%), 132 KB of it inside `CellLoader.Update`.

| # | Who allocates | KB a frame | Share | What it is |
|---|---|---|---|---|
| 1 | Fine ground: `LayoutCellGround.MakeLattice` 220, `FineMesh` 193, `MakeFine`'s tasks 36, `BorderArrays` 48 | 497 | 25% | Lists grown by doubling, then arrays, dictionaries and a `FineData` made afresh for every cell (worker) |
| 2 | Laying on the fine ground: `GroundSurface.ConformTriangles` (`Small` 208, `Weld` 148, the rest 32) | 388 | 20% | Rivers' beds and water (about 310) and the edges' strips (about 75): clipped pieces in new lists, and a `List<int>` per weld bucket, 742 a frame (worker) |
| 3 | Ground edits: `WorldGroundEdits.Edited` 153, `BedLimit` 81 | 234 | 12% | A boxed enumerator, 40 bytes, each time a list is walked through `IEnumerable`: 5,800 objects a frame (worker) |
| 4 | Geometry Nodes, building: `MeshData.Append`, `KeepFaces`, `Concat`, `Attribute.Blank`, `AttributeSet.Grow` and `CopyFrom`, the evaluator, `PrismWriter`, `FormMesh` | about 190 | 10% | Copies at each node, and one loop that boxes every element (`CopyFrom`) |
| 5 | Rivers' preparation: `BedInputs` 83, `KeepBedOffWays`, `LaidBed`, `Join`, `AddProbes`, `Prepare`, `Bank` | 147 | 7.5% | Lists and arrays per cell's water |
| 6 | Geometry Nodes, level of detail: `CoplanarSeparation.Flat` 62, `Overlapping` 49 | 111 | 5.7% | Two small lists per pair of faces tried, 2,300 a frame |
| 7 | Edges' preparation and planners: `LayoutEdges.Prepare`, `WildPlanting.Plant`, `FarmPlanner.Crops`, `CellPlan.Read`, `WayStretch` | about 100 | 5% | Per cell opened, and again when the rivers ask a neighbour's ways |
| 8 | Kerr seeding: `KerrSeedingNode.Neighbours` | 55 | 2.8% | A list per plant asked for its neighbours, 510 a frame (river banks and woods) |
| 9 | `GeometryOutput.ToMeshes` | 49 | 2.5% | Five lists per material grown by doubling (main thread) |
| 10 | The rest of the main thread: height readbacks 20, text 8, perf capture's picture 15, `LaidBed` 13.5, small ones | about 110 | 5.5% | |

The full table with call stacks is in the sessions' notes folder (`gc-recycling/ride-2026-11-21.txt`), with the
scripts that made it (`ride.py`, `profon.cs`, `analyse.cs`).

Why it hurts although incremental collection is on: the collector here (Boehm) takes its work in slices of about
3 ms on the main thread, but when allocation outruns it, it falls back to a whole collection with every thread
stopped. Worker threads allocating 50 MB a second is exactly that case, and the captures show it (collections of 10
to 31 ms).

## How others do it, and what fits here

- **Pools of collections** (`UnityEngine.Pool.ListPool`, `DictionaryPool`, `ObjectPool`): the standard answer, but
  Unity's are for one thread. Fits `ToMeshes` and the main thread's steps; **not** the workers.
- **A scratch object per worker task** (chunk mesh builders in voxel games work this way: each worker owns one
  reusable builder): a class holding every list and array a build needs, taken from a locked stack at the task's
  start and given back in `finally`. Fits rows 1, 2 and 5. `System.Buffers.ArrayPool<T>.Shared` is the
  thread-safe ready-made for plain arrays.
- **Mesh data off the managed heap** (`Mesh.AllocateWritableMeshData`, `NativeArray`, `SetVertexBufferData`): a
  worker writes straight into the mesh's own memory, so there are no managed arrays to collect and no copy on the
  main thread. Fits the fine ground's `RenderVertex[]`; it also shortens the main thread's mesh step, which the
  track-hitch work wants.
- **Reusing `Mesh` objects with `Clear`**: already done by the merger; extends to ground, strips, beds and water.
- **No boxing, closures, LINQ or string building in hot code**: row 3 is this, and so are `CopyFrom` and the small
  per-step things (a `Stopwatch` a step, log strings built whether or not the log is on).
- **Spending spare frame time on collection** (`GarbageCollector.CollectIncremental`, or a longer
  `incrementalTimeSliceNanoseconds`): keeps the collector ahead so it never stops the world. A setting, not a cure.

## The options, ranked

| | Option | Saves (of 1,957 KB) | Cost | Risk |
|---|---|---|---|---|
| A | **Stop the boxing in the ground edits**: `Edited` and `BedLimit` take lists and walk them by index | 234 KB, 12%, and 5,800 objects a frame | An hour | None to speak of: the same numbers come out; the baked checksums prove it |
| B | **A scratch kit for the ground's workers**: `MakeLattice`, `FineMesh`, `BorderArrays`, `ConformTriangles` and `Weld` build in lent lists, arrays and dictionaries; `Weld`'s buckets become two arrays; a cell's `FineData` goes back when the cell is forgotten | 600 to 800 KB, 30 to 40% | Two days | Stale data in a reused buffer (lengths, never capacities; clear on lending); a cancelled task must keep its kit until it has really ended; the ground must come out the same to the byte (`tools/layout-checksums.py`). Touches `LayoutCellGround.cs`, which the tunnel-gap session is editing: after it lands |
| C | **The same kit for the rivers' and edges' preparation** (`BedInputs`, `KeepBedOffWays`, `Prepare`, the planners) | 150 to 200 KB, 8 to 10% | A day, after B | As B; prepared data is kept and shared between neighbours, so only the scratch is lent, never what is kept |
| D | **Geometry Nodes, the named spots only**: `CoplanarSeparation` and `KerrSeedingNode.Neighbours` reuse a per-thread list; `ToMeshes` uses pooled lists sized first; `CopyFrom` copies without boxing | about 240 KB, 12% | A day | The package serves every space: each change must leave graph results identical (the harness and the Graph Library's records show it). No change to what a node hands on, so nothing lent can be held by a cached result |
| E | **Collect in spare frame time**: when the frame budget has time left, give the collector a slice | No garbage saved; fewer whole collections | Two hours, with a measurement | Spends up to its slice every frame; may show nothing if the workers still outrun it. Best judged after A and B |
| F | **Meshes and holders recycled; the fine ground written as native mesh data**: the merger's stack of spare meshes becomes the one mesh pool for ground, strips, beds and water; `TemplatePool` takes their holders | Little garbage (about 30 KB); main-thread time per step | Two to three days | A mesh handed back while a collider still bakes from it; belongs with the track-hitch work more than here |
| G | **Geometry Nodes, deep**: pooled `MeshData` and attribute arrays through the evaluator | Up to 190 KB, 10% | A week or more | High: cached results and templates hold what nodes made, so a lent buffer could be reused under them. Not recommended now |

## Recommendation

**A, then B, then D**, measuring after each the same way; then C if rivers still stand out, and E as a short
experiment once the workers are quieter. That is about four days for roughly three quarters of the garbage
(A 12% + B 30 to 40% + D 12% + C 8 to 10%). F is worth doing for the hitches but is not a garbage fix; G waits.

## As built

Majeric, 2026-11-21: "build A then B". Each measured the same way from cell 3712 (the flatbed at 30 m/s, 25 s
recorded); the study's own ride ran from the start place, so compare A with B, not either with the study's total.

| | KB a frame | MB a second | On workers | The rows it was after |
|---|---|---|---|---|
| The study's ride | 1,957 | 49 | 89% | |
| After A (`33fc28c8`) | 1,638 | 47 | 84% | `Edited` and `BedLimit`: 234 KB and 5,800 objects a frame before, gone from the table |
| After B | 778 | 27 | 70% | `MakeLattice` 245 to 0, `FineMesh` 211 to 31, `ConformTriangles` and `Weld` 243 to 20, `BorderArrays` 107 to 6 |

**A** is a change of parameter types in `WorldGroundEdits.cs`. Plan checksum the same on all 20,106 cells.

**B** is `GroundScratch` in `LayoutCellGround.cs`: one object holding every list, array and dictionary a fine cell, a
border cell or a laying on the ground is worked out in, taken from a locked stack of up to 12 and given back. Its
rules are in its comment: clear what you use, read a lent array only as far as you wrote, hand nothing lent to anyone
who keeps it, give it back only where no worker can still be at it. `MakeFine` holds one for the whole making and
gives it back at its end (a making dropped part-way drops its scratch, which is safe); `BorderArrays` and
`ConformTriangles` take and give within themselves. The weld's buckets and the border's edge lists became chains in
lent lists. The fine cell's render vertices and triangles are lent until its meshes are made; what a cell keeps
(`FineData`, the collider's points) is still made new.

Left out by Majeric's choice (2026-11-21): handing a forgotten cell's `FineData` back. The rivers' and edges' workers
can still hold it after the cell is forgotten, so reuse could corrupt their work; it is most of the 31 KB left in
`FineMesh`.

How B was checked: every mesh round cell 3712 hashed before and after (positions, normals, triangles). All 156 fine
cells and all 141 laid meshes (river beds, lake beds, merged paths) keep the same counts and triangles; 48 of 49
border cells are the same to the byte. Of the fine cells, 131 are the same to the byte and 25 differ in some points,
but which ones differ changes from session to session on the same code (30 in one run, 25 in the next, 13 in both),
and things B never touches (rail lamps, bore linings) differ every session too: a cell's edge points depend on which
neighbour was built first. So the hash cannot prove the last 13 cells, and Majeric's look at the ground is the
remaining check. The baked files are unchanged (22 of 22).

What is on top now, per frame: `FarmPlanner.Crops` 44, the rivers' `BedInputs` 39, `GeometryOutput.ToMeshes` 39, `LayoutEdges.Prepare` 34,
`MeshData.Append` 34, Kerr seeding 30: options C and D.

## C to F (2026-11-22)

Majeric, 2026-11-22: "Implement C through F". C and D are built; E was built, measured worse and taken out; F is
left out by Majeric's choice.

**C, as built, is mostly not lent lists.** Reading the code showed where the rivers' preparation garbage came from:
each cell's water asked the edges' whole preparation (`LayoutEdges.Prepare`: farms, towns, planting and all) of the
cell and every neighbour, about seven cells a water, only to read where their lanes run, and threw the rest away. The
planners' own allocations are the plan's features, which are kept, so there was nothing there to lend. So:

- `LaneWays.cs`: a cell's lane points and junction patches, worked out once from the baked plan and kept (up to 2,048
  cells a pack, forgotten when live tuning plans cells again). `LayoutRivers.KeepBedOffWays` asks it.
- `Lent.cs`: lists and arrays lent and given back from any thread (the general form of the ground's scratch), used by
  `BedInputs` for the beds' triangles, given back once they are laid.

**D** is the four named spots: `CoplanarSeparation.Overlapping` keeps three lists a thread; `KerrSeedingNode.Neighbours`
gives every point's neighbours in two arrays a thread keeps, not a list a point; `GeometryOutput.ToMeshes` gathers in
lists a thread keeps; `AttributeSet.CopyFrom` copies by type, not through boxed values. No node hands on anything lent.

Measured from cell 3712 as before (430 frames in 25 s; call-stack recording ran slower this time, so the comparison is
by bytes a second, against the ride after B):

| Row | KB a second after B | After C and D |
|---|---|---|
| Rivers' `BedInputs` | 1,363 | gone from the table |
| `FarmPlanner.Crops` | 1,519 | 178 |
| `LayoutEdges.Prepare` | 1,190 | 294 |
| `WildPlanting.Plant` | 817 | 137 |
| `KerrSeedingNode.Neighbours` | 1,024 | gone |
| `GeometryOutput.ToMeshes` | 1,340 | 51 |
| `AttributeSet.CopyFrom` | 397 | gone |

In all 20.4 MB a second against 27, of which 5.9 MB is an allocator that was not there before and is not the
builders' (`PlanetRenderLayers.Update`, to-do `bug-planet-render-layers-garbage`); without it, about 14.5. The ride was
not a clean one (the flatbed was gone by its end, and E was on, see below), so the rows are the result, not the total.

How C and D were checked:

- Every Geometry Nodes graph (990 graphs, 975 meshes) built in edit mode before and after and compared byte for byte:
  974 the same. The one that differed, the Landscape graph, differs because graph evaluations stop at a 20 s budget
  and the new code gets further before it; with the budget lifted, old and new build the same mesh to the byte
  (13,236,304 triangles). So the Graph Library's Landscape picture is cut short by that budget (to-do
  `bug-graph-library-budget-cuts-landscape`).
- Plan checksum with the old Kerr code and the new: the same on all 20,106 cells, woods and rivers included.
- Not proven by a check: that a river's bed still thins round the ways as before. `LaneWays` gathers the same points in
  the same order by reading; Majeric's look at a bed beside a lane is the check (`test-gc-rivers-ways`).

**E, measured worse, removed.** `SpareCollection` gave the collector up to 2 ms of the builders' unspent frame time
once 24 MB had been allocated since the last collection. Standing at cell 3712, in blocks of 9 s, off, on, off, on:

| | Frames with a collection | Collection time | Worst | Frames over 33 ms |
|---|---|---|---|---|
| Off | 3, then 2 | 50 ms, then 21 ms | 28 ms | 19, then 2 |
| On | 58, then 46 | 1,150 ms, then 866 ms | 61 ms | 60, then 48 |

`GarbageCollector.CollectIncremental` did not keep to the slice it was given (49 of its 58 frames ran over 5 ms), and
starting collections by hand made about twenty times as many. Left alone, the collector here collects rarely. The
file was deleted before it was ever committed. The ride that measured C and D had it on, which is why its frames
were long.

**F, left out** (Majeric, 2026-11-22): after B a fine cell costs 0.4 ms on the main thread, and a mesh pool would save
about 30 KB a frame for two to three days' work and a real risk (a reused mesh under a collider still baking).
Revisit only if the track-hitch work finds mesh creation in its slow steps. **G** still waits.

