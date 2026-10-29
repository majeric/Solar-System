# Layout cell objects: what one cell creates at runtime

Catalogue for cutting draw calls. Read from `LayoutCellGround.cs`, `LayoutEdges.cs`, `LayoutRivers.cs`,
`HumbleAbode/Appear.cs`, and the generated-object builders they call (`GeometryNodes/GeometryOutput.cs`).
Counts are per cell and depend on the cell's plan; "per X" means one per instance of X. Nothing was measured.

## Table

| Builder | Object (name pattern) | Count per cell | Renderer | Material | Shadows | Collider (layer) | Notes |
|---|---|---|---|---|---|---|---|
| LayoutCellGround | `Cell N Ground` (+ ` Collider`) | 1 per fine cell (2 GOs) | MeshRenderer on render GO | `generator.TerrainMaterial`, shared | not set, so On (default) | MeshCollider on the collider GO, generator layer | Own mesh per cell. Starts inactive, shown by swap. No Appear. |
| LayoutCellGround | `Cell N Border Ground` (+ ` Collider`) | 1 per border cell (2 GOs) | MeshRenderer | `TerrainMaterial`, shared | not set, so On | MeshCollider, generator layer | Same as fine ground, coarser mesh. |
| LayoutEdges | `Cell N` holder | 1 per cell | none | none | n/a | none | Parent for the rest. Layer copied from the body. |
| LayoutEdges | Path strip (`way`, `verge`, `lane`, labelled by name) | 1 per lane strip. Town ways and verges are built once by the first cell to reach them, or laid by each cell they cross on fine ground | MeshRenderer | `GeometryOutput.DefaultMaterial`, shared | Off | none | Each strip is its own `Mesh`. Appear applied. |
| LayoutEdges | Laid strip (`LaidStrip`, fine ground only) | 1 per laid strip | MeshRenderer | `DefaultMaterial`, shared | Off | none | Same as path strip, but the lines were laid on the fine ground. Appear applied. |
| LayoutEdges | Wall / fence / hedge run (label from `what`) | 1 root per run (up to 48 m stretches), then child objects from `GeometryOutput.Build` | One child MeshRenderer per material per part, at each level | Per graph material, `Pick()`ed | Level 0 On, levels 1 and 2 Off | MeshCollider per child at level 0 (`colliders: true`) | This is the biggest multiplier. Each run is a whole GeometryNodes graph output. Possibly a `Levels of detail` child with LOD groups. Appear applied to the root. |
| LayoutEdges | Tree (`Instantiate` of template `Trees/<species><variant>`) | 1 per tree or signpost where lanes meet | Every renderer of the template: one per material per part, copied | Per graph material, shared | Trees On (default), signposts forced Off | MeshCollider per part (`colliders: true`) | Templates are built once, inactive, under `Templates`. Each copy is a new hierarchy with its own renderers. Signposts turn shadows off on every renderer. Appear applied to the root. |
| LayoutRivers | `River Water N` (one per run) | 1 per run, or per cut piece (`CutWater`) | MeshRenderer | `water`, shared | Off | none | Appear applied. |
| LayoutRivers | `Lake Water` / `Pond Water` | 1 per lake touching the cell | MeshRenderer | `water`, shared | Off | none | Each lake has its own `Mesh`. Appear applied. |
| LayoutRivers | `Lake Bed` (and bed strips from `LakeBeds`/`RiverBeds`) | 1 per lake or bed piece | MeshRenderer | `bedMaterial`, shared | Off | none | Appear applied. |
| LayoutRivers | `River Grass and Gravel (<material>)` and `River Rocks (<material>)` | 1 per (material, shadows) bucket. Usually a few per cell (grass and rocks, plus the big-rock shadow bucket) | MeshRenderer | Per template material, shared | `River Rocks` On only for big rocks (scale at or above `ShadowFrom`), otherwise Off | none | Things are combined with `CombineMeshes` per cell. Good already. Appear applied. |
| LayoutRivers | `River Template` (inactive) | once per (kind, variant), not per cell | none (inactive) | n/a | n/a | none | Not drawn, so no cost in the frame. |

## Notes

**Per-object material and property block breaks batching (the biggest finding).**
`Appear.cs` calls `GetPropertyBlock` and `SetPropertyBlock` on every renderer under the root. It does this for each
frame of the dissolve, and the final `Apply(1)` runs just before `Destroy(this)`. The property block is therefore
left on every renderer permanently, even though the component goes. A renderer with a `MaterialPropertyBlock` is
not SRP-batcher compatible. Check this in the frame debugger. This applies to every path, lake, bed, tree, and
wall or hedge root, so it covers most of the cell. Fix idea: after the dissolve, clear the block (set `_Appear` to 1
and then `SetPropertyBlock(null)`), or give the shader a constant instead of a per-renderer property. Not yet tested.

**Per-cell meshes that could be shared or merged.**
- Path and laid strips are one `Mesh` and one GO each. Merge the strips of one cell into one mesh per material
  (`CombineMeshes`, as the rivers already do for things).
- Lake water and beds: one GO per lake. Merge per cell per material.
- Walls, fences and hedges: one GO per run, with one child per material per part. Combining per cell per material
  would cut these a lot.
- Trees: each tree is a full copy of the template hierarchy. A GPU-instanced or combined mesh per species and
  variant would avoid the copies, but trees need their own transforms. Start with the renderer count per tree.

**Shadows.** Ground has shadows On because the property is never set; a lane strip, a bed and water are Off. The
ground is the only sizeable caster, so check whether it needs to cast at all.

**Colliders.** Walls, hedges and trees each add a MeshCollider per part at level 0 (`colliders: true`). Colliders are
not renderers, but they cost bake time. The CLAUDE.md rule prefers box colliders for built things.

**Layers.** Every object takes its parent's layer. Nothing is set to a special layer per cell.

**Renderer count, not object count, is what the draw calls follow.** The wall, fence, hedge and tree builders are
the largest sources of renderers per cell, since each one is a GeometryNodes output with a child per material per
part. Rivers are already combined per material. Ground is one renderer each.

## Files

- `Assets/Scripts/Game/Layout/LayoutCellGround.cs`: `MakeObjects` (around line 1999), `MakeMesh`, `Build`, `MakeFine`, `MakeBorder`.
- `Assets/Scripts/Game/Layout/LayoutEdges.cs`: `LaidStrip` (874), `Path` (903), `MakeTemplate` (963), `Feature` (982), `Run` (1013).
- `Assets/Scripts/Game/Layout/LayoutRivers.cs`: `Water`/`CutWater`, `LakeWater` (1411), `LakeBeds` (1482), the combine loop (about 1316-1350), `Template` (1371).
- `Assets/Scripts/Game/HumbleAbode/Appear.cs`: `Apply` (the property block, lines 55-70).
- `Assets/Scripts/GeometryNodes/GeometryOutput.cs`: `Build` (about 1015-1036), instances (about 1205-1222), levels (about 1286-1332).
