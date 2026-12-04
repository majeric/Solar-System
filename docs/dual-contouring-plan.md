# Dual contouring in the world bake: plan

*2026-11-22. Asked for by Majeric: "evaluate what kind of effort it would take to integrate it into world creation.
I want to use it for planet baking. That way I can have caves... and we can use it to create tunnels and it will
help with river and lake creation and placement." And: "Evaluate the performance risks and how to mitigate them."*

**Status: the first piece is built (2026-11-22), as a world beside the first.** Majeric: "Build me a parallel system for building models using Dual Contouring. It should have all the same features as the existing worlds. Basically, it starts off as an abstract height map as per the existing height map rules. And then I want to subtitute all of the terrain shaping using the dual contouring. Build me a new World using this system that uses Humble Abode's height map." Chosen first piece: ground, rivers and plots, in its own scene. See "What is built" at the end. The caves' decisions still wait.


**Revised the same day.** Majeric answered the first version: "Honestly, I think we can do better with the rivers.
Every time you struggle to shape the world because you don't have a coherent solution. I keep seeing rivers that
travel up the walls of the terrain. Also you could do more terrain shaping by more subtly flattening spaces for
villages and buildings so that we don't get as bad z-fighting or terrain overlapping building." The first version
said rivers gain nothing; that was wrong about the thing that matters, and "One ground" below replaces it. Where the
two disagree, "One ground" stands.

## One ground: the coherent solution Majeric asked for

### What is wrong today, from the code

1. **A river's plan is right and its ground is wrong.** `WorldGroundEdits` sets a river's bed to "the lowest ground so
   far down the course, less the depth, so it never rises downstream" (`WorldGroundEdits.cs:260`). The open bug
   `bug-river-climbs-over-a-rise` (2026-10-26, Majeric: "See how the river goes down the basin and then back up?")
   found the bed correct at 53.2 m, and the built ground standing uncut at 58 to 61 m over the same points. Where the
   cut is lost was never found. The bed strip and the grass then go up over the rise: a river up a wall.
2. **The channel is narrower than the ground that has to hold it.** The edits are applied to the planet's height pass
   a near vertex at a time (`LayoutGround.Apply`), and near vertices are about 19 m apart. A channel is about 6 m wide.
   A cut can fall between vertices and vanish, or be caught by one and smeared 19 m wide.
3. **The ground exists four times.** The height pass (19 m), the planning heights (`WorldHeights`, 18 m, natural ground
   without the edits), the fine ground (2 m) and the colliders each hold their own copy, made by different code.
   Planners place things on one and the game draws another, which is where floating, buried and z-fighting come from.
4. **Edits meet by special cases.** `WorldGroundEdits.Edited` is a fixed order of rules: terraces, then pads, then a
   pad's flat again, then the lowest channel, then the nearest railway. Each new kind of thing adds a rule, and each
   meeting of two is settled by whichever rule comes later, not by design.
5. **A deep cut has no sides.** The same bug notes "a channel cut 8 m through a rise needs sloping sides", and
   `river-window-trenches` records sheer sawtooth trenches. A heightfield at 19 m can't hold a steep bank at all, and
   at 2 m it stretches triangles down it.

### The answer: one recipe, read by everything

The ground becomes **one function**: natural terrain, shaped by a list of shapes, each with its own soft blend.
Planning, drawing and colliding all ask that one function, at whatever fineness they need. This is exactly the
recipe dual contouring wants, so the two pieces of work are one.

| Shape | What it does to the ground | Replaces |
|---|---|---|
| River channel | A bed that never rises, swept along the course, with banks at a set slope that open wider the deeper the cut: a rise becomes a small valley, a ridge a gorge | The channel rule, the sheer trenches |
| Lake basin | A bowl to the spill level | Lakes as claims with flat strips |
| Settlement plot | The ground eased toward the plot's own gently tilted plane, fully under the building and fading over a wide margin, so nothing looks levelled | Pads under farmyards only; houses sunk on foundations |
| Way seat, rail bed, cutting, embankment | As now, as shapes | `LineEdit`, `WaySeat` |
| Cave, tunnel, overhang | Carved from the solid | (new) |

**Subtle flattening** is the plot shape: tilt with the hill rather than level across it, a full hold only under the
walls, and a margin several times the building's width. It is not a terrace, so it sits inside "minimise the use of
terraces". Buildings then stand on ground that was shaped for them, and the foundations become trim, not rescue.

**Where dual contouring comes in.** The fine ground near the player (within 1,000 m, 2 m a vertex) is meshed from the
recipe. Where the recipe is gentle, a heightfield mesh of it is the same surface and cheaper. Where it is steep or
hollow (a gorge, an undercut bank, a waterfall, a cave mouth, a cutting's face), dual contouring meshes it, and those
are the places the heightfield draws badly today. The far mesh stays a heightfield sampled from the same recipe;
nothing narrower than its 19 m can show there anyway, and `FarWater` paints rivers on it.

### What this changes in the plan

- Option B grows: **the recipe comes first**, before any cave. It is the larger half of the work and it is what
  fixes the rivers and the buildings.
- The work becomes the stages below. Stages 1 and 2 need no dual contouring and answer both of Majeric's complaints;
  stage 3 brings the mesher in for the steep and hollow places; caves follow as before.

| Stage | What is built | Looked at in | Sessions |
|---|---|---|---|
| 1. Rivers that stay in their beds | Find where the cut is lost (the open bug). The channel as a shape with sloped banks, read by the fine ground at 2 m, not carried through 19 m vertices. Water, bed and banks from the one shape | Planet Workshop, at the rise by cell 8431 and river 91 | 2 to 3 |
| 2. Ground shaped for buildings | The plot shape for village houses and town buildings; planners and the fine ground read the same shaped height. Fresh checksum baseline, since Humble Abode changes on purpose | Planet Workshop, a village and a town | 2 to 4 |
| 3. One recipe | The remaining edits moved into the recipe, the fixed order of rules retired, planning heights read from it | Planet Workshop | 3 to 5 |
| 4. The mesher in Heliopause | Piece 1 of the table further down, reading the recipe | A model workshop | 2 to 3 |
| 5. Steep and hollow ground | Dual contouring for gorges, undercut banks and cuttings inside fine cells, stitched to the fine ground at the cell's own border | Planet Workshop | 3 to 5 |
| 6. Caves | Pieces 2 to 4 of the table further down | | 6 to 10 |

Stage 5 is where the performance risks of meshing in play come back (the fine ground is built as cells load, not
baked), so the table of risks applies to it in full: colliders in a job, pooled buffers, a cap on volumes in flight.

---

*The first version follows, kept for its survey, options and performance table.*

Sources read: Majeric's Terraforming fork (`F:\Github\MajericTerraforming`: `DualContouring.compute`,
`DualContouringMesher.cs`, `Docs/ARCHITECTURE.md`, `Docs/DUAL_CONTOURING_RESEARCH.md`) and Heliopause's ground as the
code has it today (the survey's findings are in "What the ground is today").

## The short answer

1. **The mesher itself ports easily.** It is about 760 lines (a 309-line compute shader and a 447-line driver), it is
   already URP-neutral, and nothing in it is tied to the Terraforming game.
2. **Its storage does not port.** The fork keeps its whole 500 m world as one dense 341³ texture, and that is also what
   makes its chunk seams free. Humble Abode is 6 km in radius. The same density at 2 m a voxel over a 400 m shell is
   about 23 thousand million voxels, around 90 GB. So density has to come from a recipe worked out a volume at a
   time, not from a stored planet.
3. **The cost is not the mesher, it is the heightfield's twelve consumers.** Everything in the world bake asks "how high
   is the ground here" and expects one answer. Replacing the planet's ground with voxels rewrites all of them.
4. **So the recommendation is a hybrid:** the heightfield stays the ground of record, and dual contouring builds
   closed volumes (caves first) at places the bake plans and claims, joined to the surface by a designed mouth.
   About 8 to 13 working sessions in four whole pieces, against several months for the whole planet.
5. **It helps caves a lot, tunnels a little, and river and lake placement not at all.** See "What it gives each goal".

## What the ground is today

Read from the code on 2026-11-22.

| Part | How it works now |
|---|---|
| Planet mesh | Not baked. `CelestialBodyGenerator` builds it on the GPU at every game start: an octahedron sphere, one height per direction (`TectonicShape`, then `LayoutGround.Apply`'s edits). Near mesh about 2.9 million triangles, 16 to 30 m an edge, drawn in 216 tiles |
| Fine ground | `LayoutCellGround` cuts each near triangle nine times a side (about 2 m a vertex) for cells within 1,000 m |
| Ground edits | Parametric shapes, not heights: `LineEdit` (rail beds, cuttings, river channels), `PadEdit`, `WaySeat`. Stored in `Ground Edits.bytes` (0.87 MB) and `Way Seats.bytes` |
| Heights for planning | `WorldHeights`: one float a near vertex, `Humble Abode Heights.bytes` (23 MB); about 67 `HeightAt` calls in 23 files |
| Collider | The near mesh in 24 tiles, cooked at play start; fine cells add theirs within 120 m of a mover |
| Holes | `TerrainHoles`: drops near triangles inside a rectangle. Used by every fine cell and by tunnel portals (a 4.8 m hole behind the headwall) |
| Rail tunnels | Not cut into the ground. The bore lies under untouched ground; a cutting leads to a headwall, and a small hole opens into the bore. 8 on Humble Abode |
| Rivers and lakes | Planned in 2D by priority-flood over the 1.44 million height corners. 576 lakes and ponds, 267 river courses. Channels are ground edits; beds are flat strips on the fine triangles |
| Sea | A post-process sphere at the sea's radius (6,000 m). Anything drawn below that radius is under water |
| The bake | `WorldLayoutBakeAll`: 17 steps, about 1.6 minutes, 171 MB in `Assets/Generated/Layout`. `layout-checksums.py` and `plan-checksum.py` hold Humble Abode's baseline |

**What assumes one height per place:** `WorldHeights` and every planner (`FarmPlanner`, `TownPlanner`, `CityPlanner`,
`Heroes`, `AncientSites`); `WorldGroundEdits`, `WaySeats`, `LayoutGround`; the corridors and rail fitting; rivers, lakes,
`FarWater`; `LayoutCellGround`, `LayoutEdges`, `TerrainHoles`; `PlanetRenderTiles`; the Earth shader's per-vertex data;
`GroundSay` and the props' ground strategies; 39 files of downward raycasts; the sea; Fair Weather's strip; the checksums.

## The options

| | A. Voxel planet | B. Volumes in a heightfield world (recommended) | C. No voxels |
|---|---|---|---|
| What | Dual contouring replaces the planet's ground everywhere | Heightfield stays. The bake plans closed volumes and dual contouring meshes them | Caves made as kit or Geometry Nodes meshes under a hole, as rail tunnels are now |
| Caves | Anywhere, any shape | Anywhere the bake plans one, any shape | Tube and chamber shapes from parts |
| Overhangs, arches | Yes | Inside a volume's footprint only | No |
| Rewrites | All twelve consumers, the planet's levels of detail, the collider, the shader's inputs, the checksums' baseline | None. New code beside the old | None |
| Data | A sparse octree with levels of detail and seam stitching: the hard, unbuilt part of the research doc (its phases 3 and 4) | A recipe a volume, and a baked mesh a volume | Meshes |
| Effort | Months, and every finished area goes back to "unseen" | 8 to 13 sessions | 3 to 5 sessions |
| Who does this | No Man's Sky, Astroneer (voxels are the game) | Common where the world is a heightfield and caves are places | Most open-world games with a few caves |

A works against Majeric's own goals: 60 fps, "finish what was agreed", and the months of settlement, farm and rail
work that stand on the heightfield. Nothing Majeric asked for needs it. C is cheapest, but gives up what dual
contouring is good at: chambers and passages that merge smoothly, in any shape, always closed and manifold (the
house rule for solids) without modelling a part for each.

## What it gives each goal

- **Caves: the real gain.** A cave is a union of carved shapes (capsules along a wandering line, ellipsoid chambers,
  noise on the walls). Dual contouring turns that into one closed mesh with no parts to author.
- **Tunnels: a little.** Rail tunnels work today because the hill above the bore is left alone; voxels would add
  nothing there. The gain is new kinds: walking tunnels through a hill for lanes and footpaths, and portals in a
  cliff face without the stepped shelf.
- **River and lake placement: nothing** (superseded by "One ground" above: where a river goes is sound, how its
  ground is shaped is not, and that is what Majeric sees). Placement is priority-flood over heights, which needs one
  height per place. Dual contouring could later shape a few set pieces a heightfield can't: a waterfall with a
  hollow behind it, a gorge with undercut walls, a river that goes underground. Those are volumes like any cave,
  not a change to how water is planned.

## The design (option B)

**One rule: the recipe is the truth, the mesh is baked.** This follows how ground edits already work (shapes, not
heights).

1. **A volume** is a box fixed to the planet, in body-local space: a place, a size, a voxel size, and a list of
   carve shapes. Typical: 128 by 128 by 64 m at 2 m a voxel, 64 by 64 by 32 cells.
2. **Density is worked out, not stored**, by a new compute kernel: solid everywhere, minus the carve shapes. The
   fork's `PlanetMap.compute` is the pattern; the blur pass and the three planet-sized textures are dropped.
3. **Meshing happens in the bake**, in the editor, with the fork's mesher run to completion (`Flush()`, which
   exists). The result is written to a pack beside `Cells Plan.pack`. The game only loads meshes; no compute, no
   readback and no voxel memory in play.
4. **Flat shading and vertex colours** added to the mesher's output, to match the house style. The fork's smooth
   normals are not the game's look. A cave gets its own small rock shader (triplanar, as the Earth shader's noise is),
   since the Earth shader needs per-vertex data a cave has no meaning for.
5. **Edits at run time are out.** The fork's terraforming (`EditTexture`, the brush, the player push-out) is not
   brought over. Majeric asked for baking.

### The seams, each with one owner

| Where they meet | Owner | How |
|---|---|---|
| Cave and surface | The mouth, a designed piece | As the rail portal does now: a rock arch or headwall stands in the hillside, `TerrainHoles` opens a small hole behind it, the closed cave mesh begins there. No stitching of two meshes. Belongs with `docs/intersections.md` |
| Cave and claims | `WorldClaims` | A cave claims its mouth on the surface like anything else. Whether its body under the ground claims the surface above is decision 2 |
| Cave and "how high is the ground" | A new `CaveFloors` query | Nothing in `WorldHeights` changes. Things placed inside a cave ask the cave for its floor at a point; this becomes a strategy in `docs/props-ground-strategies.md` |
| Cave and the sea | The cave planner | The sea is drawn as a sphere at 6,000 m, so a cave below that radius would look flooded. Caves stay above sea level, unless flooding is wanted on purpose |
| Cave and the sky's light | `SkyLight` | Under the house rule a cave is dark but for real lamps and its mouth. The atmosphere's ambient must not reach inside: the cave's renderers need to be left out of it |
| Cave and the far view | The mouth | From beyond the fine cells the near mesh is 16 to 30 m an edge, too coarse for a hole. The mouth piece is what is seen from afar; the hole exists only in fine cells |
| Cave and the baseline | The bake | Cave mouths add claims, so Humble Abode's planning changes on purpose: its own commit and a fresh checksum baseline, by the existing rule |
| Fair Weather | The dual contouring world | Majeric, 2026-12-03: "We can use dual contouring to create and shape the land contained within fair weather", in the dual contouring scenes only, as the planet; see "Fair Weather on this ground" |

## Performance risks and what answers each

Costs are named as per frame, a hitch, or offline. The numbers are estimates from arithmetic, not measurements;
piece 1 measures them.

| Risk | Kind | Size of it | What answers it |
|---|---|---|---|
| Dense voxel storage | Memory | 90 GB for the planet at 2 m. The fork's three 341³ textures alone are 476 MB | Never store the planet. Density exists only in the editor, a volume at a time (64 by 64 by 32 cells is 0.5 MB), during the bake |
| Triangles in view | Per frame | Uniform dual contouring doesn't simplify: one vertex a surface cell. A 128 m cave at 1 m a voxel is around 60,000 triangles; at 2 m, around 15,000 | 2 m voxels (which also suits the low-poly style). Draw a cave only when the player is within reach of its mouth or inside; a cave is hidden from outside anyway. Hold it to the `performance-budgets` skill's numbers |
| No occlusion | Per frame | Unity doesn't cull run-time meshes behind a hill, so caves near the camera would draw though unseen | Switch each cave's renderers by distance to its mouth and by whether the camera is inside its box. Split long systems into chambers switched one at a time |
| Shadows | Per frame | Every cave mesh in the sun's shadow pass costs, and the camera split doubles the passes | Cave meshes cast no sun shadow (they are inside the hill, which already casts). Lamps inside use URP's light limit sparingly: few, short-ranged |
| Collider cooking | Hitch | `Physics.BakeMesh` on 15,000 triangles is some milliseconds; on the main thread it is a visible stutter | Cook in a job, as the fork's `MeshBaker` does, and only within 120 m of a mover, the rule fine cells already follow (`CollideNear`) |
| Collider arrives late | Correctness | A player sent straight into a cave (F7, a test site) could fall through before the collider lands | Placement waits for the cave's collider, as the fork's `Flush()` does at its start |
| Loading meshes | Hitch | 15,000 triangles is about 0.5 MB a cave. A hundred caves is about 50 MB on disc | Load by distance through the streamers that already load cells. 16-bit indices and packed vertices roughly halve it |
| Garbage | Per frame | The fork's driver makes a new object for every chunk in flight | Not an issue if meshing is bake-only. If meshing ever moves into play, pool them first (the lesson of `docs/gc-recycling-study.md`) |
| GPU readback in play | Per frame, latency | The fork reads counts and collider data back from the GPU; one to three frames late, and a cost on the frame it lands | Bake-only removes it altogether |
| Float precision | Correctness | Positions 6 km from the planet's centre are good to about 0.5 mm, but the fork writes world positions | Vertices are written relative to the volume's own corner; the volume is parented to the body, so the planet's turning and the floating origin cost nothing |
| Two machines disagree | Correctness (multiplayer) | Different GPUs can round differently, so meshes worked out in play could differ between players | Baked meshes are the same file for everyone |
| Bake time | Offline | The layout bake is 1.6 minutes. A volume is a few thousandths of a second on the GPU | A hundred caves add seconds. Each volume bakes alone, so one cave can be rebaked in a workshop without the planet |
| Non-manifold corners | Correctness | One vertex a cell can pinch two walls together where rock is a voxel thick | The recipe keeps walls and pillars at least two voxels thick; `tools/manifold-report.py` checks each baked volume |
| Unproven on a GPU here | Risk to the plan | The research doc marks the mesher "Done, not yet run in the Editor" for both of its phases | Piece 1 starts by running it. If Majeric has since played the fork, this is settled |

**What bake-only costs:** no digging in play, and caves take disc space. If Majeric later wants terraforming, the
recipe is still the truth, so meshing can move into play then, with the pooled, GPU-side path the fork already has.

## The work, in whole pieces

Each piece ends in something Majeric can look at. A session is one sitting of agent work with Majeric's look at its
end. The estimates are rough, the later ones most of all.

| Piece | What is built | Looked at in | Sessions |
|---|---|---|---|
| 1. The mesher in Heliopause | The compute shader and a bake-time driver brought in under their own folder, to the house code style. A density kernel that takes carve shapes. Flat shading, vertex colours, volume-local positions. A Cave Workshop scene meshing one hand-written cave in edit mode, with its triangle count, bake time and manifold check shown | A model workshop, edit mode | 2 to 3 |
| 2. One cave in the planet | One cave placed by hand in one cell: the mouth piece, the hole, the baked mesh loaded by distance, the collider in a job, the rock shader, dark inside. Measured against 60 fps | Planet Workshop | 2 to 3 |
| 3. The cave planner | A bake step that chooses where caves go (hillsides above the sea, by slope and rock), asks and records claims, writes the recipes and the pack, and `CaveFloors`. Fresh checksum baseline | Planet Workshop, several cells | 3 to 5 |
| 4. Inside a cave | Lamps, what stands in one, and a hero cave or two as a reason to go in | Planet Workshop, then a walk in the solar system scene | 1 to 2 |
| Later, each its own decision | Walking tunnels through hills; a waterfall or gorge set piece; open pits and sinkholes (these need the cave's mesh truly stitched to the fine ground, the one seam this plan avoids) | | |

## Decisions for Majeric

1. **Which option?** B is recommended. A is what "use it for planet baking" could also mean, and it is the one that
   works against the frame rate and the finished work.
2. **Does a cave under the ground claim the ground above it?** If yes, nothing is built over a cave (simple, and
   caves stay rare under towns). If no, the claims map needs an underground layer.
3. **Voxel size: 2 m?** It matches the fine ground and the low-poly look and quarters the triangles. 1 m gives finer
   walls at four times the cost.
4. **Should caves count as a visual target?** If so, `docs/visual-targets.md` gets an entry with what a cave should
   look like, before piece 1's cave is shaped.
5. **Start with stage 1 (rivers)?** It is the smallest whole piece and the fault Majeric keeps seeing.
6. **How flat is "subtly"?** Stage 2 needs Majeric's eye on one village before it reaches every settlement.

## What is built (2026-11-22)

The dual contouring world: `Assets/Scripts/Game/DualContour`, scene `Assets/Scenes/DualContourPlanetWorkshop.unity`
(the Planet Workshop copied; the world installs itself in any scene whose name holds "DualContour", and there the
layout's own ground, edits and streamers stand down).

The whole game on this ground (Majeric, 2026-11-29: "Create a solar system scene"):
`Assets/Scenes/DualContourSolarSystem.unity`, the solar system's scene copied as it was saved that day (Heliopause >
World > Dual Contour > Make the Solar System Scene, `DualContourMenu.MakeSystem`). It is a copy and does not follow
`LargeSolarSystem.unity`: make it again when that scene has changed. Played once (2 minutes to enter): the world
installs, settles round the start pad (410 pieces of ground, 466 buildings) at about 52 fps, its first round 13 s
against 3 to 5 in the workshop. Not checked there: walking and landing on this ground away from the pad, the trains,
the elevator's base. `TestSites.Place` found no flat ground at a layout cell there (it asks the planet's own colliders).

- **One recipe** (`GroundRecipe`): the height map's own facets as a density; plots eased level under every village, town
  and city building (the plot has the whole say on its held ground, joined buildings step between their levels);
  river channels cut with banks at 1.25 to 1, and banks made up to 3 m where the ground beside a river lies lower
  than its water (a river along a hillside).
- **The mesher** is the Terraforming fork's, fed a chunk's density at a time (32 cells of 2 m a side), writing in the
  generator's space from whole lattice cells so neighbours agree bit for bit.
- **The world** follows the surface from box to box round the view (500 m), and moves a hole in the planet's own ground
  and colliders under the chunks only once their colliders stand.
- **Measured** (dry run, edit mode, `python tools/dual-contour-dry-run.py <cell> <reach>`, seconds): 91 chunks and
  175,000 triangles meshed with colliders in about 0.1 s; their densities 1.6 s on the CPU. At cell 8431, where the
  river climbed over a rise: 163 stations, none with ground over its bed, none rising downstream, 1 bank point of 326
  under the water. Town 14: 60 buildings, no foot point off its plot's level. Village 64: 15 buildings, 3 foot points
  off (worst 1.35 m), not looked into.
- **Played once** (79 s, the Planet Workshop's photographs): 421 chunks, 800,000 triangles at 500 m, a round about 3 s,
  a move of the view under 1 s.

**Lakes and beds, 2026-11-23** (Majeric: "Lakes and river beds"; `GroundWaters`). A lake's water is its height grid
triangles flat at its surface, the ground rising through it for a shore; its bed and a river's were strips laid over the
ground (replaced the same day, below). A river's water stops where a
lake's takes over, a tributary's bed is eased down to the river it joins over 25 m, a bed is at least 3 m wide (the 2 m
cells lose a narrower one), and the ground is made up to bed and banks anywhere but by a lake. Dry run at cell 8431 over
300 m: 330 stations, none with ground over its bed, none rising, 6 of 660 bank points under the water. Played once more
(75 s): the hollow by cell 8431 holds its lake and both rivers run into it. Not seen close: the river beds under their
water. Unexplained: small dark jagged shapes on that lake's steep shore.

**The beds are the ground, 2026-11-23** (Majeric: "Can we texture the actual ground?"). The bed strips laid over the
ground are gone. Beside the density the recipe now gives how far a point is inside a bed, in metres (negative outside):
a river's from its channel's own numbers (the floor and the banks up to 0.4 m over the water, no wider), a lake's from
the height of its surface over the height grid's triangles it covers (`GroundRecipe.Beds`, `Density`, `scratch.bed`).
The density's texture carries both numbers a point, the mesher reads the bed at each vertex from its cell's corners
(28 bytes a vertex, uv0.x), and the ground is drawn by its own shader, `Celestial/Earth Contoured`
(`Resources/DualContour/EarthContoured.shader`): the planet's colour from the same `EarthSurface.hlsl` and the planet's
own numbers, copied once from its material, and where the bed passes nought the browns and greys with pebbles, the edge
broken by noise. Because the number is a distance and nearly straight across a cell, the edge is finer than the 2 m
cells. Humble Abode's own shader and material are untouched. The same channel is where other looks of the ground would
go (paths, plots, soil). Dry run at cell 8431 over 300 m: the ground is bed at all 282 stations' middles that lie in a
cut, and at 1 of 564 points 4 m past the water's edge; 179 boxes' densities in 1.4 s, no slower. Played twice (61 s,
then 50 s): the first showed the beds and the water over them black, because copying the planet's material put nought
in the bed's own colours and sizes; with those put back the water is as before and the beds show as a brown and grey
rim along the rivers and the lake's shore. The dry run also counts the bed as the vertices carry it (11,907 of 177,488
inside a bed). Not seen: the bed from close by or under the water. The brown patches on steep cut banks are still
there and look like the planet's own steep rock colour; not checked.

**Railway cuttings and tunnels, 2026-11-23** (Majeric: "Tunnels."). The first ground here that a height map can't
hold. Nothing is planned anew: which of a railway's points are in a bore is the layout's own (`LineEdit.bore`, from
`WorldTunnels`), and the track's height is the corridors' (`Humble Abode Corridors.bytes`, a sixth file).
`GroundShapes.Railways` reads the 50 railways as 6,312 stretches (`RailReach`), and `GroundRecipe.Railed` takes them
out of the ground: a cutting is the bed flat and the sides at 1 in 2, open to the sky; a bore is a horseshoe 6.6 m wide
and 5.2 m to its crown (the portal's own opening), which the ground closes over, and where the ground over it lies under
6.5 m it is made up, as the ground edits do. At a mouth the cutting stops in a steep face across the line (leaning back
0.35 a metre) with the bore going on in under it. The ballast is drawn through the bed's channel. A bore is bored
however deep its hill, past the 40 m the other shapes stop at. Dry run at cell 4309 over 300 m (railway 263's 160 m
bore, the hill 21 m over it): 17 bore points, all with a train's room clear and ground under the ballast, 14 with
ground over the crown (the other 3 at or beside the mouths); 51 cutting points as deep as 13.5 m, none with its floor
off the track. Densities there 2.0 s for 188 boxes. `DualContourMenu.Tunnels` lists all 56 bores with their cells, and
the photographs have a step for a mouth (`mouth:<railway>:<back>:<up>`). Not built: embankments (track over the
ground is left as the ground lies), viaducts and bridges, the portal's wall and lining, track, lamps, trains. Not
known: whether a bore whose mouths are both out of reach is found by the round's search (it follows the surface from
box to box, and a bore joins the surface only at its mouths). Played twice (78 s, 79 s) at railway 263: the bore runs
through the hill with daylight at the far end and the hill unbroken over it. The first play showed the ballast in
patches (its edge was set 0.3 m over the floor, inside the ragged edge's reach; now 1.5 m, so the edge is the bed's
width) and shards on a mouth's face (leaning back 0.35 a metre; now 0.6). Still to be seen to: the far mouth's face is
still ragged, with a few stray dark triangles on the hill beside the cutting; the bore's walls are faceted, 2 m cells
round a 6.6 m bore; and from 40 m inside, sky shows in the picture's top corners, not looked into.

**The bores' linings, 2026-11-23** (Majeric: "While dual contouring cuts the hole. I still want internal geometry
defining the tunnel walls. That's spawned and recycled as necessary"). The contouring cuts the hole and nothing more;
what is seen in a bore is the layout's own `Rail Bore` graph (the white horseshoe lining and dado, floor, track, light
strips, lamps and the boxes to stand on), swept along the track a length at a time (`GroundShapes.BoreRuns`, at most 7
points, about 60 m) as `LayoutEdges` lays a run, with its lamps kept by `BoreLamps`. A length is made when its middle
comes within 420 m of the view and taken away, its meshes with it, past 520 m (`DualContourWorld.Linings`, `Line`). The
ground is cut 0.8 m clear of the lining's inside all round and 1 m under the ballast (`BoreClear`, `BoreUnder`), so the
2 m cells' wandering stays behind the lining, and a bore's cover is made up to 8 m. This is also the answer to the
first world's terrain triangles through a tunnel's entrance: there the ground was a height map with a hole cut in it,
here the hole is the ground's own shape. Dry run at cell 4309: 17 bore points, all clear, 13 with ground over the
lining's crown, all with ground under its floor. Played once (81 s): 3 lengths lined railway 263's bore, lit, with
track, daylight at the far end. To be seen to: the lining's floor runs a few metres out of the mouth onto the ballast;
a mouth has no portal wall, so the cut shows round the lining's end; the far mouth's face is still ragged.

**The tunnels' portals, 2026-11-23** (Majeric: "And the tunnel entrance model"). The layout's own `Rail Hill Portal`
stands at each mouth, made once for its width (one track's, a double's or a twin's, from the ground edits' portal pads,
which are already paired) and copied to each portal within 420 m, the copy taken away past 520 m
(`DualContourWorld.Stand`). The hill is shaped to it by the layout's own rule, `WorldTunnels.Ground`, asked from the
recipe (`GroundRecipe.Railways`): the cuttings are cut, with a cutting's end running square to the wall's back
(`WallDepth`); then behind each wall the ground is put to that rule's shape whatever the cuttings' ends made of it (the
step up to the wall's top, the shelf under the roof's slab, the hill cut back at 1 in 1, low ground brought up over
the box); then the bores are bored through. A cutting's sides are now the railway's rock face, 1 in 1
(`WorldGroundEdits.RailFace`), which the wall and its wings are drawn to. A bore makes up no cover within the wall:
begun at the face, it came through it (seen in the first play). Dry run at cell 4309: 2 portals, the hill a metre
behind each wall's back within 0.08 m of the wall's top; 15 of 17 bore points with ground over the lining's crown.
Played twice (79 s, 67 s): both mouths stand with whole faces, the lining and track running in behind. To be seen to:
the portals are in the plain stone, not their province's (the cell's plan says which, and isn't read here), nor drawn
from their Ada3D bakes; the lining's floor shows as a pale apron in front of the opening; a notch in the hill beside
one wall's top, and the wings' feet a little clear of the slope at the mouth in shadow, neither looked into.

**The railway's embankments, and fewer viaducts, 2026-11-23** (Majeric: "Can we reduce the train viaducts?... Can we
finish the railway's earthworks?"; asked how far, with the plan's numbers: "Banks up to 15 m"). As planned, of 133 km
of railway 36 km is bored, 16 km in cutting or level, 12.6 km on banks up to 6 m and 69 km carried, 30 km of that over
80 m up and the tallest 379 m. **Decision:** in this world alone, track up to 15 m over the ground stands on an
embankment (`GroundShapes.BankUpTo`); the layout, and the first world, still carry anything over 6 m. That makes 221
embankments, 25.0 km in all, 12.4 km of them viaduct in the plan. The tall viaducts are as they were: reducing them is
the route planner's (cost by height, a cap, more bores or loops), a rebake that changes the first world too, and not
asked for. An open stretch now brings the ground to the bed both ways (`GroundRecipe.Railed`): made up under it with
sides at 1 in 2 where the ground lies low, cut over it where it stands high. Carried points the layout carried for
something other than height stay carried: a river's bridge, and a lane's way under the line (32 of them; no bank
within 12 m of one and as far again as the bank's side would run). A river an embankment is made over goes through it
again (`Culverted`): a bed up to 3 m either side in a barrel 2.5 m high, a wider one in its open channel, for a bridge.
Dry run at cell 7082 (railway 267, 280 m of bank as tall as 15 m): 63 points on an embankment, none with its top off
the track; 25 river stations in a culvert under it, with air over the bed. Played once (68 s): the bank stands with
ballast along its top and the river going under. `DualContourMenu.Banks` lists the tallest. Not built: the decks,
bridges and viaducts over what is still carried (57 points at that place have nothing under them), a culvert's
headwalls, the lanes' underpasses (no lanes here yet), track in the open. To be looked at: 100 m of river in one
culvert there, which suggests the river runs along under the bank, not across it.

**The ways, smoothed into the ground** (Majeric, 2026-11-23: "Terrain can be gently smoothed for roads and paths").
Every lane, street, path and farm's track the layout lays, and each junction's patch, read as the layout itself reads
them (`LayoutEdges.Prepare`, from the baked plan; `GroundShapes.Ways`), a cell at a time as it comes within reach. The
ground is held level across a way at the height its middle line has, the bumps along it smoothed over 6 m either way,
0.5 m past its edges, and eased back to the ground round it over 6 m more (`GroundRecipe.Seated`, `WayReach`). Ways
come first, so a building's plot, a river's channel and a railway's earthworks each overrule one. The way is drawn on
the ground itself in the paths' own colour (`PathStyle`, a lane's earth for every kind as yet), carried in the bed's
number in a range of its own: under nought, 8 m under at a way's edge (`GroundRecipe.Look`; the shader's `_WayColour`,
`_WayRagged`). Dry run at cell 8431: 221 stretches and 10 patches in reach; across a way the ground fell 0.58 m on
average as it was and 0.01 m now; 3 stretches where something else has the say. Plans for 34 cells took 0.4 s. Played
twice (68 s, 69 s): the lanes show from above and lie benched along the hillside. Rough: on a steep hillside the
bench's cut and made-up sides are steep enough to draw as bare earth, two brown streaks beside the lane; every way is
a lane's colour, a town's paving too. Not built: the ways' crossings (fords, bridges, level crossings, the 32
underpasses: a way stops each side), verges, kerbs, and the first world's seats at a crossing's approach (`WaySeats`).

**Buildings without foundations on levelled ground** (Majeric, 2026-11-23: "We can also minimize the foundations on
buildings by gently flattening their footprint"). Once a round's plots and ways are in the recipe, each building's
ground is asked at its foot's middle, corners and sides (`GroundShapes.Levelled`); where it comes within 0.25 m of
the floor all round, the building is composed without its kit's Foundation part (`DualContourWorld.Build`). Where
something exact overrules the plot (a river's channel, a railway's cutting), the foundation stays, as the rule of
2026-11-06 wants ("all buildings should have a foundation that can be sunk through the terrain"). The shared kits
and the first world are untouched. Dry run at cells 14642 and 15019: 51 buildings each, the ground at most 0.02 m
from the plot's level, all 51 built without one. Played once (70 s) at 14642: the town stands on its plots with no
stone showing, its streets and square drawn on the ground. Rough, seen there: plots on the hillside step down with
dark faces between them; one glazed building near the square sits tilted into the ground.

**Farms: yards, their buildings and the fields' greenhouses** (Majeric, 2026-11-23: "We have to get all there at
some point so pick one and keep going"). A cell's plan is now the one the game completes when the cell loads
(`LayoutEdges.Prepare`, once a cell, shared by the buildings and the ways), so its farms and hero are in it, and a
hero's plots are no longer built on. A farm's yard is one plot at the level the layout gives it (`FarmYard.level`),
held a metre past its square and eased over 12 m; its buildings stand on that level. A greenhouse in the fields has
a bed at the level the layout's own pad has (`FarmPlanner.GlassPad`), eased over 8 m. Each is drawn from its one
graph as `LayoutEdges` builds a feature (`FeatureKey`, `FeatureInputs`, `FarmBuildingGraph`, the Ada3D bake where
there is one), its kind made once, with the kind's colliders. Dry run at cell 8431 (300 m): 4 yards and a bed, 16
farm buildings and a greenhouse, no foot point over 0.15 m from its level (worst 0.09 m); plans for 34 cells still
0.4 s. Played once (81 s) at cells 8342, 8054, 8863 and 9096: barns, sheds, silos and a greenhouse standing level
with tracks to the lane. Rough: a yard is plain grass, with no yard surface; a short dark notch beside one yard.
Not built: the fields themselves (parcels, crops, orchards' trees), hedges, walls and fences, the yard's surface
and gate, heroes (their plots are left empty), a farm building's own foundation (inside its graph, under ground on
a level yard).

Not there yet, in the order they would come: the far ground's channels and painted water past 500 m; the ways'
crossings, farms, hedges and woods on this ground; the railways' structures over what is carried, and track in the open; the densities on the GPU or in Burst (the 3 s round).

**The ways' crossings** (Majeric, 2026-11-23: "Yes, crossings"). Each crossing the layout lays in a cell
(`LayoutEdges.Prepared.crossings`) is planned by `GroundShapes.Crossings` and stood by `DualContourWorld.Cross` as the
tunnel linings are: a bridge over water (the layout's lane bridge and its ford both, from the kit `World/Bridges/Bridge`
in the style its way and span choose), a bridge over a cutting (`World/Rail/Lane Bridge`) and a level crossing
(`World/Rail/Rail Level Crossing`, its way seated across the line at the track's level). A way under the line needs
nothing: the layout lays it unbroken and it is seated with the rest. A deck's ends take their height from this world's
finished ground, not the natural ground: a channel's bank is cut back under where the way stops, and decks from the
natural ground hung 1.16 m over it. The kit is told how far under the deck the water and this world's bed lie. Dry runs
at 400 m: cell 8431 a ford in 8520, cell 14642 a level crossing in 14930, cell 7082 a bridge in 7459; deck ends at most
0.27 m from the ground. Played once (80 s; `workshop-photos.py`'s new `deck:` step aims at a cell's crossing). Rough: a
strip of grass between a way's colour and a bridge's end, where the channel's look overrules the way's; a level
crossing's panels lie on bare ballast, since track in the open is not drawn yet; none seen over a cutting. Not built: a
middle pier under a long bridge over a cutting.

**The farmed cell's planting and borders** (Majeric, 2026-11-23: "Instead of asking me for every individual feature,
just work on implementing a cell type"). Every feature of a cell's plan that stands on the ground as it is (a tree, a
signpost, a bench, a patch of crop, a wild plant, a solar array, a wind turbine) is drawn from its own graph as
`LayoutEdges` draws a feature, its kind into the tiles by the one rule both worlds now ask (`LayoutEdges.AddFeatureKit`),
its foot on the finished ground (`GroundShapes.Stand`). Every hedge, wall and fence of the plan (each piece of
`LayoutEdges.Prepared.pieces` that is not a way) is its graph swept along its run on the finished ground, with its
colliders (`GroundShapes.Borders`, built in `DualContourWorld.Build`). This serves every cell type, not farms alone: a
village's trees and a lane's signposts come by the same road. A cell that went out of reach has what it held asked for
again when it comes back (it was not before), and `Settled` waits for the build queue. Dry run at cell 8431, 400 m:
4,241 patches of crop, 22 trees, 16,512 wild plants, 303 borders (49 hedges, 76 walls, 178 fences); plans 3.0 s of a
5.1 s round. Played once (98 s) at cells 8342, 8054 and 8109. Rough: a fence or a row of crop runs on over a river's
cut where the layout's ground had none; fields and yards are plain grass under their crops. Not built then: a hero, an ancient site, a solar garden's flowers. (Wrong, as first written here: the first world draws a field on its ground, see the fields' look below.)

**Heroes and ancient sites** (2026-11-24, the settlements' cell types). A settlement's hero (a clock tower, a market
hall, a bridge house, a downtown), a summit's shelter, a lighthouse and an ancient site (a ruin, a temple, standing
stones, a gantry) each stand on a pad of their own, levelled as the layout levels it (`Heroes.Pads`,
`AncientSites.Pads`): the mean of the natural ground at its middle and round its flat's rim, eased back past it
(`GroundShapes.Buildings`; `AncientSites.Flat` made public for it). Each is drawn from its own graph as the first world
draws it, a hero on `Heroes.Ground`. A great tree stands on the ground as it is. Junction tiles need no model here: a
junction's patch is seated and drawn on the ground with the ways. Dry run at cell 14642: the Clock Tower on its pad,
111 trees, 76 walls. Played once (83 s) at cells 14642, 8375 (temple), 7888 (standing stones) and 12236 (lighthouse).
Rough: the temple at 8375 stands at a river's mouth with the river's cut beside its steps; a dark pit in the ground by
the lighthouse; one foot point of the clock tower's footprint is 2.05 m off its pad where a neighbour overrules it.
Not built: a solar garden's flowers, kerbed town tiles' own models.

**The fields' look on the ground** (Majeric, 2026-11-24: "Where is the land texturing of the farms?"). The first
world's fine ground carries each field to its vertices (`FarmPlan.TintAt`: the crop, how far in from the field's edge,
the place across its rows) and `CropRows.hlsl` draws soil and crop rows from it in the crop's colours; this world had
none of it, and an earlier note here said wrongly that the first world had none either. Now a farmed cell's fields go
into the recipe (`GroundRecipe.AddFields`), and each lattice point within 7 m of the surface is told its field beside
its density and bed (`GroundRecipe.Field`, four numbers a point: `GroundMesher.PointFloats`), the crop and the edge
distance packed in one number so the mesher takes them apart corner by corner. The mesher gives a vertex the crop of
its cell's corner furthest inside a field, never a blend of two crops, and where its corners hold two crops gives it
to neither (`DualContouring.compute`; a vertex is 44 bytes now, the field in `TEXCOORD1`). The ground's shader draws
it with `CropRows`, under the beds and the ways. Dry run at cell 8431: 13 farmed cells' fields, the round's densities
2.4 s where they were 2.1 s. Played once (97 s) at cells 8342, 8054 and 8321. A house yard's lawn, gravel and beds
come with it: `HouseYards` adds them to the same `FarmPlan` as parcels, and `LayoutEdges.Prepare` has planned the
village, so they were in the recipe from the start (seen at cell 8321; a note here first said they were not built).
The same two views of cell 8342 taken in the first world (2026-11-24) match this world's rows.

**The woods** (2026-11-24). The first world's woods are a streamer of their own (`LayoutWoods`: stands planned by
`WoodStands` and `WoodSeeding`, drawn instanced with stand-ins to 1,650 m, trunks' capsules, woodland paths), told
when by the body's `CellLoader`. Both were switched off in this scene with the rest of the layout's streamers; they
are left on now (`DualContourWorld.Switch`), the loader serving the woods alone, and nothing of them is rewritten.
They stand on the planet's planned heights (`ILayoutHost.AskHeights`; the layout's edits are off here), which is this
world's ground away from any shape, and the plan's claims keep them off ways, plots and water. Played once (82 s) at
cells 8287 and 8664: coppice, rainforest and their paths on the ground. The seam left open: a tree beside a cut
(a channel's bank, a cutting's side) is not seated on the finished ground, and a woodland path's strip lies on the
natural ground too. None seen floating in those two cells.

**Solar flowers, and each way's own look** (2026-11-24; Majeric: "Just build it until it's in complete parity with
the original build"). A solar garden's flower is four features at one spot (stem, hub, truss, petals): the stem
stands as any planted thing, and the head's parts go to the first world's own `SolarFlowers`, which this world now
holds and asks each frame (`DualContourWorld.LateUpdate`), so the heads open with the day and turn to the sun here
as there. Every way now carries its look (`WayReach.look`, from `GroundShapes.WayLook` by the name the first
world's strips take their colour from): its kind, in the order ways lead where they meet (`PathStyle.Rank`), and
its province. The look rides above the field's number at each lattice point (`GroundRecipe.WayStep`), the mesher
takes it off and gives a vertex the leading look of its cell's corners (the field's third number), and the
ground's shader draws the kind's surface (`PathStyle.Surface`) and, for a street, a kerb a verge wide in the
province's stone (`PathStyle.Edge`), the street's seat widened by that verge. The colours are set once for every
ground (`GroundShapes.SetWayLooks`). How far inside a way a point is now falls four times as fast with height as
across, so lattice points over and under sloping paving do not read as its edge (the first try drew a square as
kerb all over). Played twice (103 s, 81 s) at cells 8404 (a garden of six flowers) and 14642 (the town's square,
streets and paths). Rough: a junction's patch is a disc, so a street's corner is rounded where the first world's
is cut to its outline; a verge corner's own patch is not drawn.

**Track in the open** (2026-11-24). The layout's `World/Rail/Rail Track` (ballast, sleepers, rails, masts and wire)
is swept along every stretch of a railway that lies on the ground (`GroundShapes.TrackRuns`: between two points in
the open, a bore's last point among them), in lengths made and taken away with the bores' linings
(`DualContourWorld.Line`). Majeric, on the first of it: "The train track is clipping the path", and "If you look at
how paths were originally created they follow the surface geometry of the world". Two causes. The track's curve ran
through the line's own points alone; it now runs along the same straights the bed is shaped from, a point every 4 m,
4 cm over it. And the real one: under a cutting's floor the density was still the hill's own depth, tens of metres,
so the mesher put the floor up to a lattice step too high between its points and it stood over the sleepers. The
cutting's density now holds under its floor too, about a metre a metre (`GroundRecipe.Railed`). The rule for any new
shape: a density must stay about a metre a metre on BOTH sides of the surface it makes. Played four times (87 to
122 s) at railway 271's and 255's mouths and the level crossing in cell 14930. Rough: a dark bar leans out of the
portal at 271's mouth beside the track. Not built: turnouts, the decks, piers and bridges over what is carried,
stations and trains (`RailNetwork` is off here).

**Join tiles and turnouts** (2026-11-24). Each join tile a cell owns (`plan.tiles`: a junction's plate, a dead end's
turning head, a ford's causeway) is drawn from its own graph in the look of the ways it meets, as the first world
draws it (`LayoutEdges.TileLookKey`, the Ada3D bake where its look has one), on the finished ground, 2 cm over it;
a railway's turnout from its graph at the track's level (`GroundShapes.Buildings`, `DualContourWorld.Build`). Dry run
at cell 14642: 11 join tiles, no turnout. Played once (62 s): the town's kerbed turning head and plates lie on the
ground. Not seen yet: a turnout, a ford's causeway.
Majeric, on the first of them: "paths are clipping the surface": a flat plate lay half in ground that was not flat.
The ground is now held level under each plate as far as the tile keeps clear (`CellTile.clear`; a `WayReach` marked
`unseen`, which seats the ground and draws nothing), and the plate lies 8 cm over it (`GroundShapes.TileLift`).
Seen close at cells 10136, 9992 and 10369 (`workshop-photos.py`'s new `tile:` step; the dry run lists the tiles'
cells). Rough: a way drawn in the ground stops a metre or two short of some plates' arms, with a brown stub between;
a plate reads whiter than the ways drawn in the ground beside it.

**Stations, the train and the far water, by leaving the first world's own on** (2026-11-24). `RailNetwork` reads the
layout's lines by itself and builds each station at the track's level, so it is left on here (`DualContourWorld.Switch`):
Central Station, its platforms, pad and train stand (20 lines, 41 stations; cell 10136). `FarWater` paints the rivers
and lakes on the planet's own ground past this world's reach, and is left on too: seen from 500 m up at cell 10136.
A turnout is a copy of its model, not a tile: its lamps' materials are not for instanced drawing, and as a tile it
threw every frame and the view went black. Not checked: a station's ground (the layout benches it; this world has no
plot for it), riding the train, a raised station's piers.

**What carries the railway, 2026-11-25.** `GroundShapes.Viaducts` plans, a cell at a time, what stands under every
stretch that is neither in a bore nor laid on the ground: the layout's viaduct deck in the province's stone, without a
parapet on a side another line shares (`SharedDecks`), in lengths streamed as the crossings are (`PlannedSpan`,
`DualContourWorld.Span`); stone piers by the layout's own rule, moved off ways and rivers (`RailPiers`,
`RailPierSpots`), arches between them and shops in a town's arches (`ViaductKit`, drawn as kit tiles), towers and heads
under the tall ones; and over a river low down the kit's girder, abutments and track (`LayoutEdges.RailBridges`' rule).
Three things are this world's own. A cell's pieces reach past it, so each cell draws only what stands in it
(`Owned`); before that every stretch was drawn two or three times. The deck covers the whole carried run, from one
bank's last point to the next bank's first, its end standing in the bank's end: the layout's plain track up to a deck
(`LayoutEdges.DeckEnds`) lay in the ground here. And `Railways` banks a viaduct's low ends too (points the layout
carried under 6 m at the end of a run that rises to a viaduct's height). The dry run's "carried railway" line counts
all of it and lists each run with how its points stand and the line's height over the ground. Seen at cells 7795,
7884, 8028 and 8206 (played three times, 98 to 119 s, no errors). Not seen yet: a tower, a shop, a river bridge's
girder (none in reach there; the dry run counts the layout's river bridge points this world banks up instead, 0
there). Rough: at a deck's end its edge strips lie over the bank's ballast.

**The skyline, 2026-11-25.** The first world's own `CitySkyline` runs here too (`DualContourWorld.Skyline`): sky
towers, heroes, turbines and viaducts as stand-ins on the planet's own ground, as far as each stands two pixels tall.
A stand-in gives way, within the first world's hand-over (990 m), where its cell's real things stand here: its
buildings, and for a viaduct its piers and every length of deck (a span's key holds its cell). Past this world's
reach nothing real stands, so the stand-ins are drawn there. Seen from 700 to 1,500 m at town 14 (cell 3639) and
cell 8206 (played once, 103 s, no errors). Rough: where this world banks the line, a viaduct's stand-in still shows
past its reach (the planet's own ground there has no bank either); between the decks' streaming (420 m) and the
buildings' reach a stand-in and the real piers may stand together.

**What is still missing against the first world** (an audit of the switched-off streamers, 2026-11-24), most seen
first:
this world's reach itself, 500 m against the first world's 1,000 m.

**The rivers' dressing** (built 2026-11-27): river grass and reeds seeded in clumps along the banks, gravel inside the
bends, rocks at the cut banks and in the rapids, by the first world's own seeding and claims' rules
(`LayoutRivers.DressingOf`), each thing planted on this world's ground (`GroundShapes.Dressing`) and drawn in batches
with the buildings' tiles; only the bigger rocks cast shadows. The dry run counts them (3,879 things in 21 cells round
cell 8431). A lake's shore is dressed too (`GroundShapes.Shores`: this world finds the shore's spots, a 1.5 m grid kept
where the ground lies from 0.3 m under a lake's surface to 2 m over it, and the first world's seeding grows them,
`LayoutRivers.ShoreDressing`), and a boulder in the stream is stood up to break the water where the bed is deeper
than it shows.

**Culverts' stonework** (built 2026-11-28): where this world's bank crosses a stream, the layout's own Bank Face stands
(`GroundShapes.RiverCrossings`, by `LayoutEdges.BankFaceInputs`, the first world's rule): a headwall at each toe with the
stream's arch, a barrel between, an apron and wing walls, in the province's stone. Whether the line is on the ground at
a crossing is asked of this world's ground (it banks to 15 m what the layout carries from 6 m). The ground stops square
behind each headwall (`GroundRecipe.FaceCut`, `Faced`): past it, over the face's reach, it is the river's own ground
with no bank made up; before it the bank is whole, with no barrel of the ground's own; past the face's ends the bank
comes back over 5 m. A trough over a cutting is planned the same way (`LayoutEdges.TroughBlocks`), but no stream
crosses an open cutting anywhere on Humble Abode, so none stands. About twenty faces on the planet; seen at cells 6513,
8457, 8418 and 10136. Not yet: a riverside walk's Passage through a face; a face whose upstream side stands in a lake
(8418).

**The woods on this ground** (built 2026-11-28): the first world's woods ask their heights of the planet; here
`LayoutWoods.Seat` hands each point to this world's ground (`DualContourWorld.SeatWoods`, `recipe.RadiusAt`), so a tree
beside a channel or a cutting stands on the cut ground, and none is planted where the ground is made up more than
0.75 m over the natural ground (a railway's bank, wider here than the layout's claims allow for). The recipe is asked
under `GroundRecipe.Gate`, which a round's work holds while it adds shapes. Past the ground's reach the planet's own
ground is drawn uncut, so a far tree by a cut stands a little low until the ground under it is made. The woodland
paths' strip still lies on the planet's heights.

## Fair Weather on this ground (decided 2026-12-03)

Majeric: "The texturing of the land was legacy and doesn't make sense. It needs updating. We can use dual contouring to
create and shape the land contained within fair weather." Asked where and what first, he chose: **the dual contouring
scenes only** (the ring's old ground stands down only where the planet's does; `LargeSolarSystem` keeps today's ring), and
**the ground and its new texturing as one first piece**: the recipe and shapes made surface-generic (the ring's up is
toward the axis, its chart wraps along s), chunks found and meshed round the view on the ring, the old floor stood down
under them, and the ground drawn by a ring version of the contoured shader (its colour from the plan: biome, each cell's
tint, ways, beds and crop rows), with the canal, lakes, ways and the tram's pads cut as on the planet. The legacy painted
grids (`colour.bytes`, `ground.bytes`, `paving.bytes`) are not read there.

**Built 2026-12-03** (`1cc4fbc2`..`c8b796b8`, compiled, dry-run once, not played; to-do `test-fw-dual-contour-ground`).
The recipe and shapes do all their geometry through a `GroundFrame` (`SphereFrame`: Humble Abode's own sums; `StripFrame`: the
ring unrolled as a chart (s, h, a), up +y, anchored at the view's s, the ring's world read again past half the ring less two
reaches). One world per body (`DualContourWorld.Instance`, `.Ring`). The mesher bends the chart's vertices and normals onto the
ring on the GPU as `RingStrip.ToLocal` does; colliders from the same readback. The ring's world covers the floor's whole width
within reach along the ring; the old floor's chunks under it stand down (`FairWeatherTerrain.Show`), and the rest draw with
the new look. The ground is a slab stopping 2 m into the end walls and 12 m under the floor. The canal, its walks and the lakes'
hollows are in the natural heights; `HabitatWater` draws their water; `FairWeatherStructures` (stations, pads, monorail) still
builds. **The texturing:** `RingContoured.shader` (and its `RING_OLD_FLOOR` variant for the far floor): the ring's own colour
rules from its chart, Humble Abode's dapple, and a tint for every cell by its land use (`RingGroundTints`, "each cell its own
ground tint"), with beds, ways, kerbs and crop rows from the vertices; the legacy painted grids are not read. Bed and way drawing
moved unchanged into `ContouredGround.hlsl`. Dry runs: Humble Abode 8431 clean; the ring at cell 142 (reach 500 m) 279 chunks,
2 empty, 7 old chunks stood down, the canal 6 m deep in the middle, 56 buildings with 2 foot points off (worst 2.16 m). Open:
the ring's ways are not held level (`bug-fw-dc-ways-not-level`); the `Tunnels`/`Banks` menus and `WorldTunnels.Ground` stay
sphere-only (the ring has no railways); a seam may show at s = 0.
