# Performance tricks for Heliopause, ranked (2026-10-28)

Research for Majeric. Read-only on the repo. Numbers are estimates from `docs/perf-findings-2026-10-28.md`; each should be
measured (FrameProfile, Frame Debugger) before it is promised.

## Facts that decide what is possible

- **Built-in pipeline** (`GraphicsSettings.asset`: `m_CustomRenderPipeline: {fileID: 0}`), Unity 6000.3.12f1. Surface shaders
  (`Earth.shader`, `Dappled.shader`: `#pragma surface ... fullforwardshadows`, Earth has `addshadow`).
- **Quality level 5 = Ultra** (`m_CurrentQuality: 5`): 6 pixel lights, shadows to 90 m, **2 cascades**, 2x MSAA, LOD bias 2.
  Very High is 2 cascades / 70 m / 3 pixel lights / LOD bias 1.5.
- `gcIncremental: 1` (on since commit `2d762aa`). Burst and Collections packages: not checked in `manifest.json` by name; builders use `Task.Run`, `GraphJob`
  and one `BakeJob` (`LayoutCellGround.cs` line 1695), not Burst.
- **Renderers a cell makes** (grep of `AddComponent<MeshRenderer>`): ground, 1 renderer + 1 MeshCollider object each
  (`LayoutCellGround.MakeObjects`); edges, one renderer per path strip and per border graph output, plus one *instantiated
  GameObject per tree or signpost* with its own renderers and colliders (`LayoutEdges.Feature`, templates built with
  `colliders: true`); rivers, one renderer per material for the combined grass/stones, plus ribbons, beds and a lake bed
  (`LayoutRivers` lines 1349-1900). Measured: about 170 ground tiles + 146 river renderers = 1,990 renderers, 4.5 draws each.
- **Existing assets to reuse:** `Graphics.RenderMeshInstanced` is already used by `WildScatter` (line 1594),
  `SettlementStreamer` (588) and `FairWeatherInstances` (338-418, including a merged "HLOD" canopy mesh per chunk beyond
  `nearDistance` = 320 m and shadows only within `shadowDistance` = 160 m). `FairWeatherTerrain` already uses `LODGroup`.
  The pattern for far merging and distance-gated shadows already exists in the project.
- **Why 4.5-6.5 draws per renderer:** forward base + additional lights, shadow caster passes (2 cascades on Ultra), the depth
  texture pass (the near camera's, which the sun's cascaded shadows need, so every opaque renderer is drawn again),
  and the far camera. These multiply every renderer you keep. Cutting renderer count or passes pays several times over.

## Ranked list

Ranking = gain per effort for THIS code, CPU first (the game is CPU-bound, 98% of dips).

### 1. Stop drawing and building the whole 2 km disc in detail (reach cap and distance bands) -- S
- **What:** fewer fine cells, or only some layers of them, beyond a distance.
- **Here:** `LayoutCellGround.Reach` (line 38, settable in play); `LayoutRivers.GatherFine` and `LayoutEdges.GatherFine` build for
  every fine cell regardless of `LayoutRivers.Reach`. Give each layer its own reach: ground 2000 (or coarse beyond 1000),
  edges and trees 800-1000, rivers 600, river grass/stones 300.
- **Gain:** the findings measure 950 / 2,370 / 9,370 draws at 100 / 250 / 450 cells; Camera.Render 6 / 9 / 26 ms. Expect 8-15 ms CPU in heavy views.
- **Effort/risk:** one number per layer. Risk: the "rich out to 2 km" wish is cut unless 2 and 3 below replace the detail.

### 2. Hierarchical LOD: merge far cells per area per material, with simplified meshes -- M/L (the big one for the wish)
- **What:** group cells into areas (for example the parent province or a 4-8 cell cluster). Beyond a distance, hide the per-cell
  objects and draw one combined, simplified mesh per area per material (HLOD). Per-cell renderers stay only near the player.
- **Here:** a new layer over `LayoutRivers` / `LayoutEdges` outputs: when a cell's combine step finishes (`CombineMeshes` already
  runs in `LayoutRivers` line 1347), also keep its vertex data for the area's merge. Reuse the `FairWeatherInstances` HLOD
  idea (merged canopy per chunk, `_hlodTrees`). Far version: no bed/ribbon detail, hedges as one coloured strip, trees as a
  low-poly clump or impostor (item 9), ground at a coarser grid (item 11). Build the merged mesh off-thread with `Mesh.MeshDataArray`
  (item 14) and swap it in with the existing `Appear` dissolve.
- **Gain:** 1,990 renderers become roughly 30-60 area meshes beyond 500 m; draws drop by an order of magnitude beyond the near ring. 10-15 ms CPU, and GPU triangles
  (12-13M) fall by half or more if the far mesh is simplified.
- **Effort/risk:** large. Seams between near cells and the area mesh (hide on a ring boundary, with the cross-fade by dissolve),
  and rebuilds as the camera moves (use fixed areas, not camera-centred ones, so they build once). Needs the seam owner rule from CLAUDE.md: one owner per place.

### 3. Collision only near the player -- S
- **What:** a far cell's MeshCollider does nothing; PhysX still holds it in its broadphase and it costs a bake.
- **Here:** `LayoutCellGround.MakeObjects` adds a MeshCollider for every piece; the fine-cell collider is baked on a worker
  (`BakeJob`), which is good. Do not create or enable the collider object unless the cell is within about 300 m (or the ship/player is
  near it); disable with `piece.collider.SetActive(false)` and free the baked mesh when it is far. Same for tree and signpost
  colliders: `LayoutEdges.MakeTemplate` passes `colliders: true`, so every instanced tree has its own colliders. Give far trees none.
- **Gain:** hitches (bake and cooking memory), and a few tenths of a ms in Physics (1 ms floor today); colliders are also the main memory per cell. Small CPU gain, real hitch and memory gain.
- **Risk:** the ship flying low over distant ground needs the collider before it arrives; use a collider ring a little beyond the speed times lookahead. Test with `TestSites` `terrain-seam`; this is a physics change, so run the ground/seam physics tests only.

### 4. Turn GC from a hitch into a smooth cost -- S (switch) then M (allocations)
- **What:** Incremental GC spreads collection across frames (already on: `gcIncremental: 1`, commit `2d762aa`). Allocations: per frame 1.9 MB at 2000 m, up to 83-175 MB in one frame on a fine-cell build.
- **Here:** the switch is on (`ProjectSettings.asset` line 719); `GarbageCollector.incrementalTimeSliceNanoseconds` can still be tuned. Then remove the allocators:
  `LayoutEdges.Path` (`new Vector3[]`, `new Color[]`, `int[]`, `RecalculateNormals`), `mesh.vertices = ...` setters (copy managed arrays), `Instantiate` of tree templates,
  `entry.Value.ToArray()` before `CombineMeshes`, list growth in `LayoutCellGround` (`triangles.ToArray()`). Use pooled arrays/lists and `Mesh.SetVertexBufferData` (as `MakeMesh` in `LayoutCellGround` already does, a good model).
- **Gain:** removes about half of the 60 ms-plus hitches (19 of 38 had a GC.Collect of 30-120 ms). Also in a build, Boehm incremental GC is on all platforms in 6000.x.
- **Risk:** incremental GC has write-barrier overhead (about 1 to a few percent on the main thread); the editor behaves differently from a build. Call `GC.Collect()` deliberately at loading screens.

### 5. Shadows: fewer cascades, shorter distance, and no casters beyond a range -- S
- **What:** each cascade re-draws every caster in its range. Ultra uses 2 cascades to 90 m.
- **Here:** Ultra is already at 2 cascades to 90 m (commit `2d762aa`, with `shadowCascade2Split` 0.167); the cheapest
  big win: **`Light.layerShadowCullDistances`** on the sun (`Light.layerShadowCullDistances` works for directional lights only) so the ground-detail layer, hedges and trees stop casting beyond 60-100 m while the ship and buildings still do.
  This needs those objects on their own layers (see item 6). Many layout objects already have `shadowCastingMode = Off` (paths, borders, river parts), good;
  trees and combined river rocks still cast.
  `FairWeatherInstances` already gates shadow by distance in its own code (`shadowDistance` = 160): do the same in `WildScatter`/`SettlementStreamer`.
- **Gain:** 2-5 ms GPU, a third of draw calls (shadow passes are part of the 4.5-6.5 draws per renderer); CPU up to 3 ms in heavy views.
- **Risk:** visible shadow-pop; the shadows are a real light source in the look rules, so tune the distance by eye. Cascades with the planet's large `shadowDistance` and precision at planet scale: check with Majeric.

### 6. Camera.layerCullDistances (+ layerCullSpherical) for small stuff -- S/M
- **What:** per-layer cull distances: a layer's renderers are not even considered beyond N metres. `Camera.layerCullSpherical = true` makes the distance a sphere around the camera instead of a plane. Built-in only, 32 entries, 0 means far plane. Shares the setting with `Light.layerShadowCullDistances` (the smaller wins).
- **Here:** all layout objects take the planet generator's layer (`LayoutCellGround.MakeObjects`, `new GameObject(label){layer = ...}`), so a new layer needs to be used for small props: "Layout Props" (trees, signposts, stones, grass) and "Layout Edges", "Layout Rivers" detail. Set on the near camera in `CameraSplit.Awake`, e.g. props 450 m, edges 900 m, rivers 600 m; the far camera needs its own array. Cheap: culling a whole layer by distance happens before the visible-object work.
- **Gain:** the cheapest runtime version of item 1 for objects that must stay built (no rebuild when the camera moves back). Draw calls proportional to the culled count (possibly 30-50% of renderers at 2 km).
- **Risk:** layers are limited to 32 and used by physics collision matrices (ground collision layer must not change; put only render-only objects on the new layers, or use render objects separate from colliders). Pop-in; use `Appear` or let the distance be inside the fog/haze.

### 7. Combine tiny meshes into few: static-style mesh combining -- M
- **What:** fewer renderers per cell. In the built-in pipeline there is no SRP Batcher, so **each renderer costs a draw and a SetPass change per material per pass**. Static batching (needs the Static flag and `StaticBatchingUtility.Combine`) is inapplicable to runtime-built cells because it duplicates vertices into new buffers on the main thread, counts toward memory, and is invalid in the dynamic-world design. Dynamic batching only applies to meshes under 300 vertices and has CPU cost per vertex; useless here with 12M triangles and tiny batches.
- **Here:** merge by (cell, material) as `LayoutRivers` line 1347 already does ("River Grass and Gravel", "River Rocks"). Apply the same to `LayoutEdges`: one mesh per cell for all paths of the cell (vertex colours already carry colour, one material `GeometryOutput.DefaultMaterial`), one for all borders, one for all trees' trunks and one for leaves (but see 8: instanced trees are better than merged ones). Also merge a cell's river ribbons, beds and lake bed into one per material.
- **Gain:** renderers per cell from about 6-10 to about 3-4; 30-50% fewer draws. 3-6 ms CPU.
- **Risk:** bounds get large (more culled-in overdraw); merged meshes can't be hidden piecewise. Fine, as the cell is the culling unit.

### 8. GPU instancing for trees, stones, grass, fence posts (instead of Instantiate'd GameObjects) -- M
- **What:** `Graphics.RenderMeshInstanced` draws one mesh many times in one call (up to 1023 instances per call for the non-indirect path in the built-in pipeline; needs `#pragma multi_compile_instancing` and `enableInstancing` on the material). `Graphics.RenderMeshIndirect` / `DrawMeshInstancedIndirect` with a compute-filled buffer is the GPU-driven version (no per-frame CPU matrix upload; needs the shader to read a structured buffer, so a custom surface shader).
- **Here:** `LayoutEdges.Feature` does `Instantiate(template)` for every tree and signpost, giving N GameObjects, N renderers (each with several parts) and N colliders. Replace with the matrices list per (mesh, material) and one `RenderMeshInstanced` per chunk, as `WildScatter` (line 1586-1594) and `SettlementStreamer` already do (their `MaterialPropertyBlock`/`worldBounds` pattern is reusable). Fence posts and stones in the border graphs could use the same path if the graph outputs instances (Geometry Nodes outputs "instances", see the `geometry-nodes` skill) rather than baking them into a mesh.
- **Gain:** trees are the richest thing the wish adds; instancing makes thousands cost a handful of draws (and fewer shadow draws: same instancing in the caster pass). CPU several ms; scales the "rich out to 2 km" wish.
- **Risk:** `Appear` and the per-object colliders no longer attach; matrices must be rebuilt in the builder; the Standard-based surface shaders need `#pragma instancing_options` (Earth.shader and Dappled.shader: check they support instancing; `FairWeather/Instanced` shader already does). Frustum culling is per call (bounds of the chunk), so chunk by cell.

### 9. Impostors / billboards for far trees -- M
- **What:** beyond about 150-300 m a tree is a camera-facing quad or two crossed quads (or a 3-4 triangle low-poly "clump" for the lane trees).
- **Here:** `LayoutEdges` trees (heights by species `LaneSides.Heights`) and `WildScatter`. Cheapest path with CC0 / code art: a low-LOD mesh made by `Geometry Nodes` (the same graph at a lower detail) instanced beyond the near distance, as `FairWeatherInstances._hlodTrees` does with a merged canopy. A true textured billboard needs a baking tool (Amplify Impostors is paid; do not buy) so prefer a flat-coloured low-poly proxy, which suits the flat-colour style anyway.
- **Gain:** triangle count (12-13M, much of it far foliage); draws unchanged if already instanced. GPU 2-4 ms.
- **Risk:** pop between versions; blend with dithered cross-fade or only swap at the distance where it is below a few pixels.

### 10. LODGroup (and cross-fade) -- S/M, but poor fit at cell scale
- **What:** component with screen-size thresholds per LOD; built-in supports cross-fade (dither) with `LODFadeMode.CrossFade` and `lodBias`. Costs a CPU evaluation per group per camera per frame (hence "thousands of LODGroups" is itself a cost).
- **Here:** useful for the few unique hero items and the ship/buildings (`SettlementStreamer`), and for `FairWeatherTerrain`/`Paths` where it is used. Not for per-cell layout meshes: those are built once, so build the far/near variants as separate meshes and switch with distance code per area (item 2), which is cheaper than one LODGroup per tree. Note `lodBias` is 2 on Ultra, which keeps high LODs longer: lower to 1-1.5.
- **Gain:** modest. **Risk:** LODGroup bounds with `Appear` and runtime-built renderers need `RecalculateBounds()`.

### 11. Geomipmapping / CDLOD for the fine ground: coarser meshes for far cells -- M/L
- **What:** the fine ground is 2 m grid everywhere out to 2000 m (`LayoutCellGround.Cuts = 9`, about 19 m near triangles cut 9 times). Cell distance bands: 2 m (0-300 m), 4 m (to 800 m), 8-16 m beyond, and the planet's own coarse tile beyond 2 km. Edges stay exact with the stitched skirt/border approach already used for the border ring.
- **Here:** `LayoutCellGround` builds one fine mesh per cell; add a `Cuts` per distance band (`Cuts` is const 9: make it a property of the band), and rebuild as a cell crosses a band (build off-thread as now). The colliders only need the near-band mesh (item 3).
- **Gain:** ground is 1.7M of the triangles in heavy views; coarser far bands cut that to under 0.5M and the vertex build cost per cell by 4-16x (also less GC, the 83-175 MB single-frame allocations). GPU 2-4 ms, hitches less.
- **Risk:** cracks at band boundaries and the banks/edits of `WorldGroundEdits` (steep edit edges already zigzag on a 2 m grid, a coarser grid makes them worse); same seam rule. Do it after item 2, since area HLOD also wants a coarse ground.

### 12. Cut the fixed pass cost: depth texture, MSAA, pixel lights, Ultra quality -- S
- **What:** the findings show GPU 10-12 ms with only 350-800 draws: 4 cascades (2 now), 2x MSAA, two depth passes.
- **Here:** the near camera's depth pass can't be dropped: Unity builds the cascaded sun shadows on it, so it runs whether or not `CameraSplit` asks for it, and the planet effects read it too (to-do `try-dropping-depth-pass`). Only the far camera's could go, and it has (`CameraSplit.FarDepthFromBuffer`). Set pixel lights from 6 to 2 and test MSAA off against 2x (MSAA doubles bandwidth for big triangles; but flat-shaded low poly looks rough without it, so judge by eye). Set the quality level used by builds to Very High, not Ultra.
- **Gain:** the far camera's pass, measured 2026-10-31: no clear change looking at the ground; 3.6% of draw calls and about 1 ms GPU looking up. MSAA and pixel lights not measured.
- **Risk:** atmosphere/planet effects read the depth; verify every effect on both cameras (`shader-pitfalls` skill, "near/far camera split").

### 13. Culling cost of thousands of renderers: CullingGroup, visibility gating by area -- S/M
- **What:** Unity's built-in culling is multithreaded and cheap per renderer (about 0.1-0.3 microseconds each), so 2,000 renderers is not the problem; draw submission is. **`CullingGroup` API** gives bounding-sphere distance bands and visibility callbacks for custom code. **`BatchRendererGroup` is not supported in the Built-in pipeline** (Unity 6 manual: BRG works in URP, HDRP and custom SRPs with the SRP Batcher; built-in "No"), and the **GPU Resident Drawer** is likewise URP/HDRP only, so those are out.
- **Here:** use `CullingGroup` (or a plain distance loop over the ~450 cells, 0.05 ms) to drive per-cell level switching: a cell's `SetActive(false)` on its detail objects beyond the layer's reach. This is the same thing as item 6 but with hysteresis and per-cell control, so choose whichever is simpler (6 is simpler; this one needs no layers).
- **Occlusion culling (Umbra):** needs baked static scenes; not usable for runtime-built cells. A cheap substitute: cells below the horizon of the planet's curvature are not visible (radius 6 km gives a horizon of about 3.5 km at 1 km altitude; at 10 km up the whole disc shows). Disable per-cell detail renderers when the camera is above about 600 m altitude (the findings: heavy views occur from orbit with 815 coarse tiles and 447 river renderers at 10.5 km) -- see item 1.
- **Gain:** orbit and cabin views (10-13k draws for nothing the player can see). **Risk:** low.

### 14. Mesh API and MeshDataArray, Jobs and Burst for the builders -- M/L
- **What:** `Mesh.AllocateWritableMeshData` + `Mesh.ApplyAndDisposeWritableMeshData` let a job fill a mesh's native vertex and index buffers with no managed arrays and no copy on the main thread. `Physics.BakeMesh` (used in `BakeJob`) is the sanctioned way to cook colliders off the main thread. Burst compiles the filling loops.
- **Here:** `LayoutCellGround.MakeMesh` is already near this model (`SetVertexBufferData` with `DontValidateIndices`...). `LayoutEdges.Path` and the `mesh.vertices = ...` / `RecalculateNormals` / `RecalculateBounds` calls (lines about 880-950) and `LayoutRivers` `CombineMeshes` run on the main thread; move them to a `Task.Run` worker computing arrays then one `SetVertexBufferData`, or a Burst job writing into `MeshData`. Compute normals while laying the strip instead of `RecalculateNormals`. The existing `GraphJob` already moves graph evaluation to workers.
- **Gain:** the 3-4 ms per frame builder tax, and the 118-259 ms single-frame fine-cell builds. Makes 60 fps while flying fast.
- **Risk:** Burst needs `com.unity.burst` and `com.unity.collections` (check `Packages/manifest.json`; adding a package is a download, so ask Majeric first). Plain C# workers get most of it without Burst.

### 15. Editor overhead vs a build -- S (measure, not code)
- **What:** the findings put 5-7 ms of PlayerLoop outside any marker down to the editor; there are also Scene/Game view repaints, the Profiler itself, `FrameProfile` and `PerfCapture`, and Mono vs IL2CPP.
- **Here:** make one development build (IL2CPP is not needed to see the editor's share) and run the same standard site at 250 m and 2000 m, so every number in this file is checked against the thing that ships. In the editor: close the Scene view, turn Gizmos off, `FrameProfile.profile = false`.
- **Gain:** knowing the true target. Often 20-30% frame time. **Risk:** none (but a build is a large file under `Build/`; keep it out of git).

### 16. Fewer materials and SetPass calls -- S/M
- **What:** each distinct material per pass is a SetPass call (the findings: 5-6k SetPass in heavy views, 290-460 on the floor). Sharing one material and carrying variation in vertex colours (already done: `GeometryOutput.DefaultMaterial`) is the best the built-in pipeline offers. Texture atlases are only needed if textures differ.
- **Here:** `LayoutRivers` uses several river materials per cell (water, beds, grass, stones); merging by material across a whole area (item 2) keeps SetPass per area, not per cell. Keep material property blocks off (`MaterialPropertyBlock` breaks nothing in built-in but `Appear` sets one per renderer: after the dissolve completes, clear it so renderers return to the plain path; instanced draws also batch only with equal blocks).
- **Gain:** SetPass is the main CPU cost of the render thread (10-14 ms). Part of items 2 and 7.

### 17. Move to URP? -- not now
- URP gives the SRP Batcher (cuts SetPass cost per material), `BatchRendererGroup`, the GPU Resident Drawer (auto-instances GameObjects) and GPU occlusion culling. In Unity 6 the Built-in pipeline is on a deprecation path (marked deprecated in 6.5). Unity gives its support window two ways: the [current manual](https://docs.unity.com/en-us/engine/current/manual/render-pipelines) (6.6) says it stays supported "through the full Unity 6.7 LTS lifecycle"; the [Render Pipelines strategy for 2026](https://unity.com/topics/render-pipelines-strategy-for-2026) says official support runs at least until the end of 2028 (2029 with Enterprise or Industry licences), with no removal date decided. **But** the project depends on surface shaders, the near/far camera split with custom depth, and the planet/atmosphere effects, all written for built-in; a port means rewriting every shader (Earth, Dappled, atmospheres, far depth) in HLSL/Shader Graph and is a multi-week job with its own regression risk. Better: do items 1-9 on the built-in pipeline; revisit URP when the shaders are due for a rewrite anyway, or when the built-in deprecation lands.

## Things that do not apply (say so, don't try)
- `BatchRendererGroup`, GPU Resident Drawer, SRP Batcher: not on built-in.
- Static batching: runtime-built cells; costs memory and a main-thread combine.
- Dynamic batching: meshes under 300 vertices only, heavy CPU for few savings.
- Umbra occlusion culling: needs baked static geometry.
- Realtime Shadowmask for far objects: needs baked lightmaps and a static scene; use the shadow cull layers (item 5) instead.

## Sources
- Unity manual, BatchRendererGroup (works with SRP only): https://docs.unity3d.com/6000.0/Documentation/Manual/batch-renderer-group-how.html
- Unity, Render Pipelines strategy for 2026 (Built-in deprecated from 6.5, support dates): https://unity.com/topics/render-pipelines-strategy-for-2026
- Unity manual, render pipelines (Built-in's support through 6.7 LTS): https://docs.unity.com/en-us/engine/current/manual/render-pipelines
- Camera.layerCullDistances / layerCullSpherical (built-in only): https://docs.unity3d.com/ScriptReference/Camera-layerCullDistances.html and https://docs.unity3d.com/ScriptReference/Camera-layerCullSpherical.html
- Light.layerShadowCullDistances (directional lights only, smaller of the two wins): https://docs.unity3d.com/ScriptReference/Light-layerShadowCullDistances.html
- Not re-verified in this session (from knowledge): RenderMeshInstanced's 1023-per-call limit, Physics.BakeMesh thread safety, MeshDataArray, incremental GC. Check the Scripting API before relying on exact limits.

## Recommended order for tonight (one agent, biggest gain per effort first)

1. **Per-layer reach (item 1)** and **hide detail above about 600 m altitude** (item 13): a few lines, measure with FrameProfile at the standard 2000 m site. Keep the current Reach as the fallback.
2. **Incremental GC on** (item 4, the switch only; already done), plus **colliders only near the player** (item 3, including tree colliders): both small, both remove hitches.
3. **Shadows (item 5)**: cascades and distance are done, and the near camera's depth pass has to stay (item 12); measure GPU ms and draws with the Frame Debugger. Set the sun's `layerShadowCullDistances` once item 6 has layers.
4. **Layers and `layerCullDistances` (item 6)** for trees, edges, river detail: one new layer set, one setup in `CameraSplit`, Majeric checks pop-in by eye.
5. **Merge per-cell renderers (item 7)** in `LayoutEdges` and `LayoutRivers`, then move the lane trees and signposts to **`RenderMeshInstanced` (item 8)**, copying `WildScatter`'s pattern.
6. **Allocation clean-up in the builders (item 14)**, starting with `LayoutEdges.Path` and the `CombineMeshes` ToArray.
7. Only if time remains: coarser far ground bands (item 11); area HLOD (item 2) is the real fix for "rich to 2 km" and a design job for Majeric's go-ahead.
8. Make a development build (item 15) once, to check all of the above against a real player.

After each step re-run the same standard site and record draws, SetPass, CPU main, render thread, GPU in the findings doc; the 60 fps target is 16.7 ms.
