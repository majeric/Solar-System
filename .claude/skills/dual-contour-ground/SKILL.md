---
name: dual-contour-ground
description: Shape and texture the dual contouring world's ground (Game/DualContour, the scene DualContourPlanetWorkshop) - adding a shape to GroundRecipe (channels, plots, cuttings, bores, portals), the order shapes are applied in, carrying a look to the ground's shader, placing models in holes the ground cuts, and checking it with the edit-mode dry run and a short play. Use when cutting, levelling, boring or colouring this ground, or when something pokes through, floats over or comes out ragged on it.
---

# The dual contouring world's ground

A world beside the first: Humble Abode's height map and baked plan, its near ground (500 m round the view) meshed by
dual contouring from one recipe. Authority: `docs/dual-contouring-plan.md` ("One ground", "What is built"); the index's
row "Dual contouring world". It installs itself in any scene whose name holds "DualContour".

## How it fits together

- `GroundRecipe` is the one ground: a density (negative in the ground, about a metre a metre) from the natural height
  map's facets, changed by lists of shapes. Everything asks it (`Density`, `At`, `RadiusAt`), so they agree.
- `GroundShapes` reads the shapes from what the layout already baked. **Nothing here plans anything anew**: rivers from
  the ground edits' lines, buildings from the cells' plans, ways from `LayoutEdges.Prepare`, railways from `Corridors.bytes` and `LineEdit.bore`,
  portals from the ground edits' portal pads.
- `DualContourWorld` works a round on worker threads (`Work`, `Fill`), hands densities to `GroundMesher`
  (`DualContouring.compute`), and draws the water, buildings, linings and portals.
- The ground's look is its own shader, `Celestial/Earth Contoured`: the planet's colour from `EarthSurface.hlsl`, plus
  what a vertex's uv0.x says.

## Adding a shape

1. A struct with what the shape needs, an `Add` that works out a ball holding all it can change and indexes it by box
   (`Index`), a list on `Scratch` filled in `Begin`, and one function that takes the density and returns it changed.
2. Raise ground with `Mathf.Min(density, height - top)`, cut it with `Mathf.Max(density, inside)`, where `inside` is
   how far a point is inside the air you are making (the least of its distances to each face).
3. Read the shape in `GroundShapes` from the baked layout and add it in `DualContourWorld.Read`.
4. Count it in `DualContourMenu.DryRun` (below) before anyone plays.

## Which way to shape, for what

Six ways of changing the density are built. Pick by what the thing needs of the ground, not by what it is.

| The ground must... | Strategy | How | Built for | Where in the order |
|---|---|---|---|---|
| lie level across something that follows it | **Seat** | density becomes `height - level` under it, blended back over a few metres by a weight | ways (`Seated`) | first: everything exact overrules it |
| be level under a footprint | **Hold and ease** | the same, held over a rectangle, eased over a margin | buildings (`Eased`) | after seats |
| be opened below itself | **Carve** | `Max(density, inside)`: a flat bed, sides rising at a run per metre for as high as the ground stands | rivers (`Carved`), cuttings (`Railed`) | after holds |
| be made up over itself | **Fill** | `Min(density, height - top)`: a flat top, sides falling at a run per metre until they meet the ground | embankments, a river's banks | with the carve it belongs to |
| have a hole through it | **Bore** | a carve whose `inside` is closed overhead, with cover made up over it first | tunnels (`Railed`, bores) | last, in the part that always runs |
| be exactly a given surface | **Replace by rule** | density becomes `height - shaped` wherever the rule answers, NaN where it doesn't reach | the hill behind a portal (`WorldTunnels.Ground`) | after what it must overrule |

Choosing among them:

- **Seat or hold where the thing sits on the ground; carve or fill where the ground must come to the thing.** A lane
  takes its level from the ground (seat). A railway's track height is planned, and the ground is brought to it (carve
  and fill). A building takes the mean of the ground under its foot, so as much is cut as filled (hold).
- **Where the level comes from decides how it looks.** From the natural ground, smoothed along the line: nothing
  looks built (ways: 3 points either way, the ends left alone so the next stretch meets). From the mean under a foot:
  a plot that hardly shows. From the plan: real earthworks, with banks and faces to be dressed.
- **An easing's length buys gentleness only up to a point.** Easing a difference of d over a length L adds about
  1.5 d / L to the slope at its steepest. Level across a 4 m lane on a 1 in 2 hillside is a 1.25 m difference at the
  edge; 4 m of easing adds 0.47 to the slope, 6 m adds 0.31, and the hillside's own 0.5 is still under it. Past the
  slope the ground's shader draws as bare earth, the fix is a different strategy (let the way tilt, or a wall), not a
  longer easing.
- **Steep faces want a model in front.** A face steeper than about 1 in 1 and a few metres high comes out ragged.
  Carve behind where a wall, a lining or a portal will stand, clear of it, and let the model be what is seen.
- **Overlaps blend by how fully each holds, never by order.** Each shape gives a hold from 0 to 1 and a level; the
  result is the levels weighted by `hold / (1 - hold)`, applied by `1 - product(1 - hold)`. Two stretches of one way,
  or ways at a junction, then meet without a step whichever comes first. Where two full holds overlap and their
  levels differ (joined buildings), the one the point is deeper inside keeps it.
- **A model's own way of meeting the ground can go where the ground now meets it.** A building's kit carries a
  foundation sunk 3 m for sloping ground; on a held plot it is asked of the recipe once the round's shapes are in
  (`GroundShapes.Levelled`) and left out where the ground comes up to the floor all round. Ask the finished ground,
  never assume the hold held: a channel or a cutting may have overruled it.
- **Cuts take the greatest `inside`, fills the least top.** Many reaches of one river or one line fold together with
  `Max` and `Min`, so a point between two reaches gets the nearer one's say and no seam.
- **A fill is capped and edged; a carve is not.** A carve stops by itself where its sides meet the ground. A fill
  goes on until told to stop: cap its height (`BankMost`, `GroundShapes.BankUpTo`), say where it ends along the line,
  and reopen whatever it buries.
- **Several things on one level share one hold.** A farm's yard is one plot at the layout's own level for it, and
  its buildings stand on that; a plot each would step between them. Take a level the layout already has
  (`FarmYard.level`, `FarmPlanner.GlassPad`) before working one out.
- **Read each shape from the layout as the layout reads it:** ground edits' lines for rivers and railways,
  `Corridors.bytes` for track heights, the cell plans for buildings, `LayoutEdges.Prepare` for ways (a strip of
  three lines, the second its middle), portal pads for portals. A shape read per cell (plots, ways) is added in
  `DualContourWorld.Work` with the boxes it reaches put in `changed`, so ground already made is made again.

Not built, and each would be a new strategy to settle in the plan first: terraces (several holds stepped down a
slope), a way that tilts with a steep hillside, quarries and cliffs (a carve with an upright face and a model's
dressing), overhangs and caves (a bore with no line to follow).

## What went wrong, so it doesn't again

- **Order decides every meeting, and one place owns it.** `GroundRecipe.Railways` cuts the cuttings, then puts the
  ground behind each portal's wall to `WorldTunnels.Ground`'s shape whatever the cuttings made of it, then bores.
  Done in one pass, the bore's cover filled the cutting in front of the wall.
- **What a fill buries has to be opened again, by the fill's owner.** An embankment is made up over whatever lies
  under it, a river's channel too; straight after, `Culverted` puts the river back through it (a barrel for a narrow
  bed, the open channel for a wide one). A check that looks down from above (`RadiusAt`) then meets the bank's top:
  ask for the air over the bed instead (`At`).
- **Anything made up needs an edge.** A bore's cover that began at the wall's face came through the face; it now
  begins behind the wall's back. Banks are not made up beside a lake. Ask of every fill: where does it stop?
- **A reach's round end reaches further than it looks.** A cut's end cap is as wide as the cut is at that height, so a
  reach 10 m short of a mouth still cut 10 m past it. Where a shape must stop square, something after it has to
  overrule it there (the portal's ground does), or its end must be flagged (`headA`, `headB`).
- **Cut clear of a model, never to it.** The 2 m cells wander by most of a metre. A bore is cut 0.8 m wider than its
  lining's inside and 1 m under the ballast (`BoreClear`, `BoreUnder`); what is seen is the model, never the cut.
- **A feature under a cell or two across comes out ragged or is lost.** A bed is at least 3 m wide; a steep face a
  few metres high came out in shards. Hide such a face behind a model, or make the shape gentler.
- **Deep shapes are skipped by the early-out.** `Density` returns early well over or deep under the natural ground;
  what must reach deeper (a bore under a 300 m hill) goes in the part that always runs.
- **Use the layout's own rules where it has them** (`WorldTunnels.Ground`, `PortalMeasures`, `WorldGroundEdits.RailFace`),
  so the models drawn to those numbers fit. Cutting sides were 1 in 2 by guess; the portal's wings wanted 1 in 1.

## Looks on the ground

- The recipe leaves a second number beside the density in `scratch.bed`: **how far inside a look's edge a point is,
  in metres, negative outside**, not an amount from 0 to 1. The mesher reads it at each vertex from its cell's corners,
  and because a distance is nearly straight across a cell, the edge comes out finer than the cells.
- **Keep the surface well inside the edge.** The shader moves the edge by `_BedRagged` (0.6 m) of noise. Ballast set
  0.3 m over its floor sat on the edge and came out in patches; at 1.5 m its edge is the bed's width alone.
- A new look wants its own number (another channel in the density's texture and the vertex) or its own range of this
  one; say which in the plan before adding it. Ways took a range: under nought, 8 m under at a way's edge
  (`GroundRecipe.Look`). A range must join the others with no jump, or the mesher carries the jump across a cell as a
  stripe: a way's say fades out over the last 4 m to a bed's edge.
- **A shape that only eases the ground goes first**, so whatever is exact (a plot, a channel, a cutting) overrules
  it. Ways are seated before everything else. Level across a steep hillside is still a bench: its sides come out
  steep enough to draw as bare earth, however long the easing.
- **`CopyPropertiesFromMaterial` puts nought in every property the source lacks.** The ground's material copies the
  planet's, and its own properties are put back after (`DualContourWorld.SetUp`). Forgetting one draws it black, and
  the water over it. Add any new property to that list.
- A vertex is 28 bytes (`GroundChunk.VertexLayout`, `VertexBytes`); the compute shader's `Vertex`, `CopyToMesh` and the
  collider's read-back all change with it.

## Models in the holes

Made as they come within reach of the view and taken away past it (`DualContourWorld.Linings`, `Line`, `Stand`):
swept pieces a length at a time with `MergedMeshes.DestroyMeshes` when they go; fixed pieces as one template copied.
Use the layout's own graphs (`LayoutEdges.FeatureGraph`) and lay them as `LayoutEdges` does. A bore's lamps go to
`BoreLamps` (`Add`, and `Tick` each frame).

## Checking

1. **Dry run, edit mode, seconds, no permission needed:** `python tools/dual-contour-dry-run.py <cell> <reach>` under
   the editor lock. It times the densities and meshing and counts what each shape is for (stations on their bed, banks
   over the water, bore points with a train's room, the hill behind a portal's wall, the bed as the vertices carry
   it). Add a count for every new shape; it catches wrong numbers, not wrong pictures.
2. `DualContourMenu.Tunnels()` lists every bore with its cells, for choosing where to look; the dry run's
   "buildings:" line ends with the cells that hold farms.
3. **One short play**, with Majeric's permission (the testing rule), in `DualContourPlanetWorkshop`, about 20 s to
   enter: `python tools/workshop-photos.py <folder> cell:<cell>:<back>:<up> mouth:<railway>:<back>:<up>[:<which>]`.
   A mouth's `back` less than nothing walks the camera into the bore along its own course.
4. After a material or shader change, ask the editor for the shader's errors (`ShaderUtil.ShaderHasError`) and read a
   new material's properties back in edit mode before playing: both take a second.

## Known limits

- A round's search follows the surface from box to box, so a bore is found only through a mouth within reach.
- Past 500 m the ground is the planet's own, with no channels, water or cuts.
- A round takes 3 to 5 s (the densities, on worker threads without Burst).
- Not built: caves, a riverside walk's Passage through a culvert's face.
- A model that must hide a square step in the ground (a culvert's headwall): add a shape that switches the ground between
  two densities you already have (before the fill, after it) and put the switch inside the model's thickness
  (`GroundRecipe.Faced`, `FaceCut`); ease it back past the model's ends, or a cliff shows beside it. Find where to look
  with a scan of the plans first (a railway's piece crossing a river's in a cell), then `workshop-photos.py
  crossing:<cell>:<along>:<up>`; `up` is from the track, so less than nothing looks from down by the stream under a tall bank.
- A join tile's paving (a junction, a dead end, a landing) is drawn in the ground with its ways (`GroundShapes.Paved`);
  only its planters, walls and gate are models. The skyline past 500 m is the first world's `CitySkyline`, told by `DualContourWorld.Skyline` which cells' real things stand.
- What carries the railway (`GroundShapes.Viaducts`: decks, piers, arches, towers, river girders) is planned a cell at a time from the plan's pieces. Pieces reach past their cell, so anything planned from them must keep only what stands in the cell (`Owned`), or it is drawn two or three times. The dry run's "carried railway" line lists each carried run: how its points stand (o on the ground, b bored, - carried) and the line's height over the finished ground. A model at ground level beside a bank lies in the bank's end: start the deck at the bank's last point instead.
- The woods are the first world's own (`LayoutWoods`, told when by `CellLoader`, both left on in this scene), seated on
  this ground through `LayoutWoods.Seat` (`DualContourWorld.SeatWoods`): heights there are the ground's whole radius in
  the host's units, not metres over the datum (a first try put every tree at the planet's middle). Anything asking the
  recipe from a thread of its own while the world runs takes `GroundRecipe.Gate`.
- A model that meets the ground where another shape has the say (a bridge's deck at a channel's bank) takes its
  height from the finished ground (`recipe.RadiusAt`), not the natural ground: decks from the natural ground hung
  1.16 m over the cut bank. The dry run's "crossings:" line names the cells; `workshop-photos.py deck:<cell>:<back>:<up>`
  photographs one.
- Anything a cell's plan places goes through `PlannedBuilding` and the one build queue (`DualContourWorld.Build`): a
  composed building, a whole model on a plot, a planted thing (`planted`, its foot from `GroundShapes.Stand`) or a
  border (`border`, a run swept by its graph). Kinds go into the tiles by `LayoutEdges.AddFeatureKit`, the first
  world's rule. The dry run's "planting:" line counts them and names the cells with crops.
- A look that is a kind, not an amount (a field's crop), must not be blended by the mesher: pack it so the compute
  takes it apart at each corner, pick one corner's kind, and blend only the amounts of the corners of that kind
  (`GroundRecipe.Field`, `DualContouring.compute`). Before saying the first world has no such thing, search its
  shaders too (`CropRows.hlsl` drew the fields; a grep of the C# alone missed it).
- `sed -i` in Git Bash writes a CRLF file back with LF: patch with a script that keeps the endings.
- This world banks track up to 15 m over the ground (`GroundShapes.BankUpTo`, Majeric's choice); the layout and the
  first world carry anything over 6 m on a viaduct.
- A way's look is `WayReach.look` (`GroundShapes.WayLook`): kind in the low three bits, province above. It reaches the shader in the field's third number (`crop.z`); the colours are globals set by `GroundShapes.SetWayLooks`. A kerb is drawn by how far inside the way the bed's number says, so keep that number honest across height (the factor 4 in `GroundRecipe.Seated`).
- A shape's density must stay about a metre a metre on both sides of its surface. A cutting that left the hill's own depth (tens of metres) under its floor had its floor meshed up to a lattice step too high, over the track. Check a new cut or fill below its surface as well as above.
- A flat model on the ground (a join tile's plate) needs the ground held level under it: add a `WayReach` with `unseen = true` over its footprint, then stand it a few cm over (`GroundShapes.TileLift`). Look at one close with `python tools/workshop-photos.py <folder> tile:<cell>:<back>:<up>`; the dry run lists the cells that own tiles.
