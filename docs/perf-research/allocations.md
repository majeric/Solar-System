# Managed allocations in the runtime builders, 2026-10-28

Read-only code review (nothing run, nothing measured). Symptoms come from `docs/perf-findings-2026-10-28.md`: incremental GC off,
about 1.9 MB allocated a frame while building, 83-175 MB in the frame of a single fine-cell build, and 19 of the 38 worst frames
holding a 30-120 ms GC.Collect. Sizes below are my estimates from the code, not profiler numbers. Assumptions: a cell is about 150 m
across (22,500 m2, from 2000 m reach and 558 cells), a 2 m lattice gives about 6.5k own points, and the lattice with the neighbours'
first ring is 10-13k points (N) and 20-26k small triangles (S). I could not check how many near triangles a cell holds.

## Two separate problems

1. **Garbage rate** (how often a collection is triggered). "GC Allocated In Frame" counts worker threads too, so the 83-175 MB
   "single fine-cell" frames are the cell's `Task.Run` workers plus whatever Edges and Rivers workers ran in the same frame. My
   estimate of the fine cell alone is only 6-10 MB, so most of the burst is probably items 1 and 6 below (Edges/Rivers workers).
2. **Live managed heap** (how long each collection stops the game). Unity's Boehm collector is not generational: a pause grows with
   everything alive, not with the garbage. Each built fine cell keeps a `FineData` (a `Dictionary<long,int>` of every point plus arrays)
   until `Forget`, and `shared` is never trimmed. At several hundred cells that is plausibly 100-250 MB of live objects to mark, which fits
   pauses of 50-120 ms. Cutting garbage makes pauses rarer; only cutting the live heap makes each one shorter.

## Ranked list

### 1. `GroundSurface.Weld` and `Laid` (LayoutCellGround.cs:841-849, 1035-1092): tens of MB per Edges/Rivers cell. Effort S, risk low
- `Laid` is four `List`s grown by doubling with no capacity (12, 12, 16 and 4 B per entry; doubling transiently costs 2x). `Weld` builds a
  second `Laid` the same way, a `Dictionary<(long,long,long), List<int>>` with a **new `List<int>` per unique vertex** (about 70 B for
  list plus array, plus a 40 B tuple-keyed entry), and `remap`. About 250-300 B per output vertex, so 10-20 MB for a cell whose strips and
  beds cut to 40-60k vertices (borders, paths and river beds are cut against 2 m triangles). Called by `LayStrips` (Edges) and per bed
  in Rivers' `Task.Run` (LayoutRivers.cs:1226).
- Fix: presize the lists (capacity about input triangles x 4) or reuse a `[ThreadStatic]` scratch `Laid`; weld with a flat chained hash
  (`int[] head` plus `int[] next`, keyed on a hash of the bucket) instead of a list per bucket; return exact-sized arrays so
  `LaidStrip`/`LaidBed` skip a copy. Keep the same first-match order and the output is identical.

### 2. Retained `FineData.point` dictionaries and `shared` (LayoutCellGround.cs:98-108, 121, 1816-1819): 100-250 MB live at 500+ cells. Effort M, risk medium
- `point` is a `Dictionary<long,int>` of about 6.5k entries a cell (about 30 B each: 0.2 MB), plus `positions` and `normals` (24 B a
  point) and four per-triangle arrays. The dictionary is the worst for marking and was a rehash source when built. `shared`
  (`Dictionary<long, Shared>`, 48 B payload) only grows.
- Fix: lattice keys are structured, so replace `point` with a sorted `long[] keys` plus binary search over `positions`/`normals` (two
  objects instead of thousands of entries), or index by arithmetic (triangle slot x 55 + `Index(i,j)`, edge and corner points resolved
  through the owning triangle). Better again, hold `positions`/`normals` in `NativeArray<Vector3>` (not scanned by the GC), disposed in
  `Destroy(Piece)`. Trim `shared` of forgotten cells. Also speeds `Candidates`/`Point` lookups in the Edges/Rivers workers. Medium risk:
  `GroundSurface.Point/GroundAt` must return identical values; `CheckLaid` and the layout tests cover it.

### 3. Fine cell lattice and `FineMesh` (LayoutCellGround.cs:1503-1546, 1612-1831): about 6-10 MB a cell. Effort S (presize) to M (pool), risk low
- `Lattice` (1506-1514): six unsized lists plus a `Dictionary<long,int>`, about 190 B a point after growth, about 2.3 MB. Presize from
  `triangles.Count * 55` and `* 81 * 3`.
- `FineMesh` line 1769 `foreach (int v in new[] { a, b, c })` allocates an `int[3]` (36 B) for every small triangle, about 0.9 MB; unroll it.
  Lines 1765-1766 allocate `corners` and `at` for each own small triangle, about 0.9 MB; use locals. `nx/ny/nz` are three `double[N]`
  (24 B a point). `meshIndex` (`Dictionary<int,int>`), `order` and `triangles` are unsized: replace the dictionary with an `int[count]`
  filled with -1 (lattice numbers are dense).
- `MakeFine` (1618-1670): `new HashSet<int>(cellTriangles[cell])`, `all`, `Ring`'s `HashSet`/`List`, `lattice.directions.ToArray()` (a copy;
  make `directions` an array built once), `known`. Each under 1 MB.
- Biggest lever: cell builds are serial (one `IEnumerator` at a time), so pool the `Lattice`/`FineMesh` scratch (2-3 sets) and `Clear()`
  keeping capacity.

### 4. Per-call `List<int>` in `GroundAt` (LayoutCellGround.cs:1103-1152): small each, thousands of calls a cell. Effort S, risk low
- `GroundAt` does `new List<int>()` per call (then grows it). Edges calls it for every path point (LayoutEdges.cs:629-634), Rivers for every
  thing and shore point (LayoutRivers.cs:1237-1241) on workers, so it is a steady few hundred KB a cell. Use a `[ThreadStatic]` scratch
  list (or a parameter) and `Clear()` it. `ConformTriangles` already reuses its own list.

### 5. Meshes built through property setters (LayoutEdges.cs:874-952; LayoutRivers.cs:1643-1676, 1751-1806, 1810-1846, 1848-1900): 1-3 MB a cell, plus main-thread time. Effort S-M, risk low
- `LaidStrip`/`LaidBed`/`CutWater`: copy lists into `Vector3[]`, `Vector3[]`, `Color[]` (16 B a vertex), `Vector2[]`, then
  `mesh.vertices =` etc. copy again into native memory. `CutWater` also does `new List<int>(cut.triangles)` and `new List<Vector3>(vertices)`
  only to call `FaceUp`. `Path`, `Bed`, `Water`, `LakeWater`, `LakeBeds` use `new Mesh { vertices =, colors =, triangles = }` and
  `RecalculateNormals()` on the main thread.
- Fix: pack on the worker and upload with `SetVertexBufferParams`/`SetVertexBufferData`/`SetIndexBufferData` as `LayoutCellGround.MakeMesh`
  already does, or `Mesh.AllocateWritableMeshData` and `ApplyAndDisposeWritableMeshData` (native memory, no managed arrays). Use `Color32`
  (or a UV channel) to save 12 B a vertex. Compute normals on the worker.

### 6. `Prepare` in Edges and Rivers (LayoutEdges.cs:438-540, 550-553; LayoutRivers.cs:527-600): 50-300 KB a cell on workers, repeated about 7 times per cell. Effort S, risk low
- A `$"..."` label for each piece and stretch, a `key` string with three `RoundToInt` and a format per way, `foreach (float side in new[]
  { 1f, -1f })` allocating an array per way, unsized `pieces`/`directions`. Each cell's up to six neighbours are `Prepare`d again for
  every cell built (`others`), so a plan is read and prepared about 7 times over the run. Fix: cache `Prepared` per cell in a small LRU;
  keep kind and number and build labels on the main thread only when the object is made; unroll the array.
- Not inspected, worth a profile: `CellPack.Reader.Read`, `LaneSides`, `KerrSeedingNode.Grow` (with `spots.ToArray()`/`canGrow.ToArray()`
  copies in `Bank`/`Shores`), and `LayoutGround.Edit` (LayoutGround.cs:159-204: a `Parallel.For` closure and partitioner, three throwaway
  lists per call, `WorldStreets.Inside`).

### 7. Geometry Nodes jobs (GraphJob.cs:51-67; LayoutEdges.cs:770, 1013-1051; LayoutRivers.cs:1298): unknown, probably 1-5 MB per hedge or wall run. Effort M-L, risk medium
- Each run copies the parameter dictionary, builds a `CurveData`, a `Geometry` and a `Dictionary<string,object>` (boxing floats, ints,
  `Color`), the evaluator allocates intermediate geometry, then `Realize` and `GeometryOutput.Build`. I did not read the evaluator; use the
  profiler's allocation call stacks before changing it. Cheap wins: cache the boxed constant inputs (`Height`, `Thickness`, `Colour`).

### 8. `MakeBorder` (LayoutCellGround.cs:1844-1996): about 0.3-1 MB per border cell on the main thread, remade whenever its fine neighbours change. Effort S, risk low
- `Dictionary<long,List<int>> byEdge` with a `List<int>` per edge, three `HashSet`s, `int[] corner` and `List<int> loop` per triangle,
  unsized `vertices`/`triangles`/`index`. Hundreds of border cells per round at 2000 m reach means a few MB a round. Presize, replace the
  per-edge lists with a pair of ints, reuse `loop`/`corner`, and consider a worker like `MakeFine`.

### 9. Log strings built even when not written (LayoutCellGround.cs:395, 462, 291-296, 415; LayoutEdges.cs:410; LayoutRivers.cs:444): tens of KB a round. Effort S, risk none
- `Swap` builds `change` with four `Except()` calls (each a `List` and `string.Join`) before it knows whether anything is logged; `Build` joins
  `missing`; Edges and Rivers `GatherFine` join `waiting` (up to about 600 numbers, 3-5 KB, twice per round). `RefreshLog.Write` takes a
  finished string. Make it take a `Func<string>` or guard with `if (RefreshLog.Enabled)`. `Write` also formats a line and does
  `Camera.main` per call.

### 10. Rivers combine step (LayoutRivers.cs:1316-1357): 1-3 MB per cell. Effort S, risk low
- `CombineInstance` lists (80 B each) then `entry.Value.ToArray()` for `CombineMeshes`: a second copy. Keep a reusable
  `CombineInstance[]` scratch, or add instances directly into one array sized to the count.

### 11. Per-frame constants: a few hundred bytes a frame. Effort S, risk none
- `Stopwatch.StartNew()` per frame and per step in `LayoutCellGround.Update` (235, 237), Edges (196, 207), Rivers: use two `Stopwatch`
  fields and `Restart()`. `waiting.Sort((a, b) => ...)` lambdas allocate a closure per sort.
- `PerfCapture.LateUpdate` allocates `double[19]`, `long[8]` and a queue tuple every frame (about 300 B, 18 KB/s). Use 60 preallocated
  rows. `RefreshLog.Recent` allocates only on a dip. The capture tool is not what feeds the 1.9 MB a frame.

## Checked and clean
- `LayoutCellGround.MakeMesh` already uses the one-copy mesh API; `ConformTriangles` reuses its lattice arrays and clip lists within a call.
- No LINQ in the files read. `Mesh.vertices/.triangles` getters appear only in debug checks (`CheckLaid`, LayoutCellGround.cs:2043-2095).
- No boxing in hot loops except `GraphJob`'s `Dictionary<string,object>` inputs.
- `TerrainHoles.Replace` and `PlanetRenderTiles.HideCells` are cheap (HideCells reuses its byte array).

## Incremental GC (`ProjectSettings.asset` line 718: `gcIncremental: 0`)
- Safe to turn on. It needs no code change, and workers (`Task.Run`, `Parallel.For`, `GraphJob`) are supported. It costs a small constant
  slowdown from write barriers on reference stores; the hot loops here are mostly value types, so it should be minor.
- **What it fixes:** the single long stop-the-world pause becomes many slices (3 ms each by default; tunable with
  `GarbageCollector.incrementalTimeSliceNanoseconds`), which should remove most of the 30-120 ms GC.Collect frames.
- **What it does not fix:** the allocation rate (still 1.9 MB a frame; slice work is paid every frame), main-thread build cost, or heap
  growth. If allocation outruns marking, which a 100+ MB burst from one cell certainly can, Unity falls back to a full collection for
  that cycle, so the worst case stays until items 1-3 shrink the bursts and the live heap.
- The captures were taken in the editor, whose play mode manages the GC in its own way; check the effect in a development build.
- Recommendation: switch it on (one setting, reversible), do items 1, 3, 4 and 11 (all S, low risk), then item 2, and re-run PerfCapture
  to compare "GC Allocated In Frame" and the number of GC.Collect-bearing dips.
