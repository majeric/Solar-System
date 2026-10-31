# Brief for the cell plans

Majeric: "start planning the population of the rest of the cell types. Just plans. No implementation yet. Draw diagrams
too. Helps me evaluate."

**Plans only.** Don't edit anything under `Assets/`, don't use any editor, don't commit, don't change `docs/todo.json`.
Write one self-contained page, `docs/cells/<family>.html`, that opens in a browser, with inline SVG diagrams in both
light and dark themes, and no scripts or outside files. Keep it short enough to read in 5 minutes.

## Read first
- `CLAUDE.md`, especially "Look and art", Humble Abode's setting, and the modular, batching and performance rules.
- `docs/world-plan.md`: Recipes, and how layers are planned. Every thing gets a recipe: what it is, its parts, where and
  how they go, what varies by region. The plan decides; the builder only reads it.
- The skills `humble-abode-decoration` and `asset-sourcing`.
- `Assets/Scripts/Game/Layout/`: `WorldLandUse.cs` (LandUse), `WorldCover.cs` (Cover), `WorldSpecialPlaces.cs`,
  `ClaimRules.cs`, `CellPack.cs`, `LayoutEdges.cs`, `LaneSides.cs`. `Assets/Scripts/Game/HumbleAbode/WildCatalogue.cs`, `WildScatter.cs` and `Assets/Scripts/Game/GeometryNodes/Nodes/Terrain/` (Kerr Seeding) show what exists.
- `docs/world-tiles.md`, for how joins and ways are handled.

## The rules Majeric has set
- **A cell contains things; it isn't filled by them.** "a cell should contain a farm or two, not that the cell should
  be a farm." Most of a cell is open ground, with hedgerow and specimen trees. Only settlements fill their cells. Be spartan: copses, not forests.
- **Everything reads as looked after, nothing completely wild.** Lived-in at the landscape scale, pristine at the prop
  scale: walls, gates, hedges, outbuildings, no clutter. Robots tidied up. Forests have tended edges, thinned stands, a clear understorey, rides and paths.
- **Fields are an extension of a settlement** and grade outward: gardens, worked fields, rougher pasture and coppice, wild.
- **Every place has a hero item,** one thing that answers "why am I here?".
- **Solarpunk is the house style for anything built:** white curved terraces, planting on roofs, blue glass, cyan only for transit.
- **Trees are placed by Kerr's seeding.** Decoration reflects latitude and rainfall.
- **Claim rules:** every placed thing asks the rule table; say what each thing claims and keeps off.
- **Modular:** a kit of shared parts, mixed, scaled and turned; instances drawn in batches per area, never a GameObject per part. Art from code or CC0 only, in Quaternius's low-poly flat-colour style. Only real lights.
- **Target 60 fps.** Give a budget per cell: draws, triangles, instances.

## For each cell type in your family
1. **What it contains:** the recipe, in plain words: the items, how many, how big, how much of the cell stays open.
2. **A top-down diagram of a typical cell** (a Voronoi cell about 150 m across, with lanes and hedges on its edges), to scale, labelled. A cross-section too, where height matters.
3. **Variation:** by province, climate, slope, and distance from a settlement. Show 2-3 variants small.
4. **Hero item:** what's the reason to go there?
5. **Kit:** parts needed, marking which exist, can be made in code, or would need a CC0 pack (don't download anything).
6. **Claims and budget.**

End with: an order of work, the riskiest assumption, and 3 questions for Majeric he can answer in a word.

Research first: how real landscapes of that type are laid out (`research-before-solving`); use the web politely. Your report to me: the file path and five lines, what's in it and the questions.
