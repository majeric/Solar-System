# Cell loading plan: tallest first, by the window of view

Written 2026-11-20 with Majeric, by a side session that read the code and built nothing. **Nothing here is built,
measured or run.** The to-do item is `perf-tallest-first` (its notes hold the whole conversation, Majeric's words
quoted). This document is the hand-over for the session that builds it.

Research behind it: `docs/loading-strategies.md` (2026-10-25), techniques 2 (prefetch by velocity), 3 (priority by
screen size), 6 (far levels always resident), 7 (detail by altitude and speed) and 13 (streaming along the track).
That document describes a streamer since deleted; its techniques stand, its "what our code does today" does not.

## What Majeric decided

In his words, 2026-11-20, in the order he said them:

1. "loading cells from their tallest object to their shortest objects based on relative distance to the cell of the
   player."
2. "It would replace existing cell loading strategies."
3. "Of course the ground would be an exception."
4. "the player's velocity relative to the cell would also play a role in if an object in the cell gets loaded. Walking
   on the ground and everything in the vicinity gets loaded... Travelling in a ship across a cell at 200m/s you're only
   going to load the tallest things."
5. "evaluating if a cell is loaded is based on the proximity and the relative velocity to the cell... and if you are
   moving away from it (negative velocity) would be judged differently than positive velocity."
6. "Velocity could be measured by player camera to the cell." And: "closing speed wouldn't be the only factor... the
   velocity vector would still have some value judgement... like there a relationship between the angle the cell is to
   the player."
7. "Rather than layers, can we not create an index based on height of cell objects?"
8. "Rivers should be managed at the same time that the terrain detail is managed."
9. "The railway loader would have 2 cases. When travelling on the track, it would prioritize the line that it's on or
   any potential line that it might go on. It would spawn farther along that line. When not on the line, it would follow
   the distance and velocity policy... but it would prioritize the viaduct spawning over the track spawning."

Everything below the next heading is the proposal that follows from those. Where it goes beyond his words it says
"proposed"; those parts are his to change.

## What loading does today

Read from the code on 2026-11-20 (`Assets/Scripts/Game/Layout/`).

- **Four streamers, each with its own set of cells and its own queue**, nearest first: the fine ground
  (`LayoutCellGround`, `Reach` 1000 m, a border ring round it, everything of a round swapped in together), lanes,
  walls and buildings (`LayoutEdges`, on the fine ground's cells: `GatherFine`), rivers (`LayoutRivers`, the same
  cells), woods (`LayoutWoods`, `host.WoodReach` 1700 m). They share the main thread through `FrameBudget` (4 ms a
  frame, an equal share each).
- **A cell is built whole.** `LayoutEdges.Build` is one coroutine of about 700 lines: plan read on a worker
  (`Prepare`), ground heights asked (`host.AskHeights`), paths, walls and hedges, rail runs, rail bridges, river
  crossings, strips laid on the fine ground, then the features in the plan's order (buildings, trees, crops, plants).
- **Distance decides only the order.** Every cell within 1 km is built in full. A crop patch 900 m away is built
  though `LayoutTiles` draws crops to 120 m (`PaintedReach`) and a small thing to its own range (`RangeOf`: 468 m
  for each metre it stands, at most `FarReach` 1000 m).
- **Distance is measured on the ground**, from the point under the camera (`host.Surface.Foot`), with a flat ceiling
  (`Highest` 1500 m above the surface, nothing built). Speed and direction play no part.
- **Past 1 km** only the sky towers' stand-ins (`CitySkyline`), the woods and the planet's own terrain stand.
- **Leaving:** a built cell no longer wanted is hidden, the 48 furthest hidden are kept (`KeptHidden`), the rest
  taken down; one half built is abandoned (`Abandoned`).
- **Rivers:** the channel is carved in the planet's heights (`LayoutGround`), so every level of terrain has it; the
  water and bed are `LayoutRivers`' own work, after the ground.
- **Railways:** each cell builds its own runs by kind (track on its bed, a viaduct's deck then its piers, a bore, the
  river bridges), from the cell plan's pieces. The plan holds each line whole (`RailLine`, a point every 5 m).

## The design

### 1. One judgement: the window of view

For anything that can be loaded, three measures from the camera to it, in the body's own turning frame:

- `d`: the distance from the camera itself (not its foot on the ground), so height above the land counts.
- `s`: the camera's speed over the land, smoothed over about a second.
- `a`: the angle between the velocity and the bearing to the thing.

For a thing drawn to range `R`:

| Question | Sum |
|---|---|
| Closing speed (ahead positive, abeam nought, behind negative) | `s cos a` |
| Nearest it will come | `b = d sin a` (ahead); `d` (behind) |
| Ever in view? | only if `b <= R`, or `d <= R` now |
| Enters view in | `(d cos a - sqrt(R^2 - b^2)) / s`, or 0 if `d <= R` |
| Leaves view in | `(d cos a + sqrt(R^2 - b^2)) / s`; never, standing still inside `R` |
| Time in view | leaves minus enters |

**The rule (proposed numbers, to tune by eye):** build it if it enters view within the lead time (the time it takes
to build, and a margin: start at 3 s) and stays in view at least the dwell (start at 3 s). Standing still this is
today's rule, "within range". At 200 m/s crops (120 m) are in view 1.2 s at most and are not built; buildings (1 km)
10 s and are. Behind the camera the window is closing: nothing new starts, and what stands is kept until it leaves
and a grace after (longer on foot, so turning round shows it as it was: today's hidden cells).

The player's own cell and its neighbours are always built in full, whatever the speed: that is where the colliders
are needed.

A second angle, where the camera looks, may weigh the **order** only, never whether a thing is built: a head turns
faster than a cell builds.

Speed must be reset, not smoothed, across a jump (F7, a test site, the floating origin's shift, boarding).

### 2. Cells: a height index, not layers

Each cell has one list of what it holds, tallest first, each entry with its height; the cell's state is a cursor in
that list.

- The window gives each cell a least height worth building: the least `R` that passes the rule, over
  `LayoutTiles.RangePerMetre`. Time in view only grows with `R`, so the entries that pass are always the top of the
  list: build down to the first that fails. Nearing or slowing moves the cursor down; leaving moves it back.
- One number decides both drawing and building: the entry's range is `LayoutTiles.RangeOf` of its height (and
  `PaintedReach` for crops and wild plants). Never a second table of ranges.
- **Entries are not always single objects.** A run of wall, hedge or fence is one entry at its height (they are
  merged per cell: see the seams). A field's crop patches are one entry. A lane's or a town way's path is an entry
  that reads by its width, not its height (proposed: its range from its width).
- **Heights known before building:** the plan's `CellFeature.size` (farm and town blocks, storeys),
  `LaneSides.Heights` (lane trees), the composers' returned heights (`VillageComposer`, `CityComposer`,
  `TownComposer`), the walls' and hedges' own, and for everything else the Ada3D bakes' measured bounds per variant
  (`Assets/Ada3D/Models/variants.json`, `Layout/Editor/Ada3DVariants.cs`), made into a table at bake time. A kit's
  own height is otherwise known only once its mesh is made (`LayoutTiles.Kit.sized`).
- **Where the list is made:** on the worker that already reads the plan (`LayoutEdges.Prepare`), so no bake and no
  checksum changes. Into the cell pack later only if sorting shows as a cost.

### 3. The ground, and rivers with it

The ground is outside the index and comes first: things are laid on its triangles and fitted to it.

Rivers are managed with it (decision 8): the ground's round makes a cell's water and bed with its fine ground and
swaps them in together, so a river is there the moment its ground is and leaves with it. Each level of terrain has
its river: fine ground the real water and bed; far ground (proposed) the channel painted as water in the ground's
own colours, as `CropRows` carries the fields. River grass, rocks and bank plants are not ground: they are entries
in the cell's index.

### 4. Railways: a loader along the line

The unit is a stretch of a line (proposed: a few hundred metres), in runs by kind as today.

- **Riding the train:** the line the train is on, and every branch a turnout ahead could take until the route is
  known, before everything else; further along the line than the off-line range, by the train's speed times the
  time a stretch takes to build. Proposed in addition: the track under and just ahead of the train is a guarantee,
  not a priority, bores and bridges with it (a missing run once left a hole the train drove through).
- **Off the line:** the window of view, a run's range from how it reads. Viaducts and bridges by their height, so
  they come first and from far; plain track by its bed, near.

Meetings (rail bridges, culverts, crossings, piers moved off ways) stay owned by their cell, as `docs/intersections.md`
decides.

### 5. Past the fine ground: stand-ins

Proposed: `CitySkyline`'s way, for more than towers. The tallest entries of cells past 1 km (heroes, turbines,
viaducts) drawn as coarse stand-ins on the planet's coarse heights, each staying until its real build has finished
(the rule of `b2a6c82f`). Technique 6 of the research.

### 6. One scheduler

One queue for everything loadable (ground rounds, cell entries, railway stretches, stand-ins), in place of the four
streamers' own gathers and `FrameBudget`'s equal shares. Order: the ground first; then the guarantees (the player's
own cell and its neighbours, the track under a train); then by enters-soonest, the bigger on screen first (height
over distance). The streamers keep their building and drawing; they stop deciding what and when.

## The seams, each with one owner

| Where two parts meet | Owner and rule |
|---|---|
| An entry and its cell's ground | The scheduler: an entry laid on or fitted to the fine ground waits for that cell's ground. Past the fine ground only stand-ins, on coarse heights |
| Drawing range and building range | `LayoutTiles.RangeOf`: the index reads it, nothing else holds a range |
| A cursor moving and the merged walls | `LayoutEdges`: each wall, hedge and fence entry merges by itself, so adding one never re-merges a cell |
| A stand-in and the real thing | The stand-in's owner: it stays until the real build has finished |
| A cell and a line through it | The cell owns the meetings; the line loader leaves those points out (as `OffBridge` does now) |
| Painted water and real water | The ground: the same swap as its fine cells |
| The loading screen | Whoever holds "settled": today `LayoutEdges.Settled` and `LayoutCellGround.Settled`. Proposed: settled when the own cell, its neighbours and everything due by the rule are built |
| Both worlds | One loader for Humble Abode and Fair Weather (`LayoutHost`, `StripHost`); the ring's curve shows far cells more, so its reaches come from its host |
| Colliders | By nearness only, never height: to-do `perf-near-colliders` (blocked, needs a design) is the same seam |
| `LiveTuning.Rebuild`, F7 | The scheduler: a rebuilt cell goes back in at its place; a jump resets the speed |

## Stages

Each is a whole piece to agree with Majeric, build, compile and hand over for his look. Stage 2 is the first he will
see a gain from.

| # | Stage | Done when |
|---|---|---|
| 0 | **Measure.** Split the edges' build report by entry kind (it has plan, ground, paths, walls, hedges, features) | One capture at a summit and one fly-over at 200 m/s give the share of build time spent on things out of their own range. Needs Majeric's OK: one play session, about 5 minutes, Planet Workshop |
| 1 | **The index.** The height table; `Prepare` makes each cell's list; `Build` takes the features in its order | Every cell builds what it built before, tallest first; the bakes' checksums untouched |
| 2 | **The window and the cursor** in `LayoutEdges`: the three measures, the rule, a cursor per cell, entries added as the player nears, walls merged per entry | Far cells hold only what can be seen from where the player is; at 200 m/s only the tall things; on foot everything, as now |
| 3 | **Rivers with the ground:** water and bed in `LayoutCellGround`'s round; dressing into the index | A river arrives and leaves with its ground; `LayoutRivers` has no queue of its own |
| 4 | **The scheduler:** one queue; the ground, the edges and the woods ask it | The four gathers are gone; `FrameBudget` shares by priority |
| 5 | **The railway loader,** its two cases | Riding, no stretch ahead is missing; off the line, viaducts stand before track |
| 6 | **Stand-ins past 1 km** for heroes, turbines, viaducts; painted water on the far ground | The horizon from a summit holds its tall things and its rivers |
| 7 | **Colliders by nearness** (`perf-near-colliders`) | Its own design first |

Stage 4 may come before 2 if the builder finds the cursor cannot be made cleanly inside `GatherFine`'s present queue;
say so to Majeric before changing the order.

## Rules that bind the builder

- CLAUDE.md throughout. In particular: the testing rule (no play session or test without Majeric's express OK and a
  time estimate; 5 minutes at most), the shared editor (`python tools/unity.py`, never save under `Assets/` while it
  plays), type-check first (`python tools/typecheck.py`), Rider's style, CRLF.
- Read first: `docs/ARCHITECTURE_INDEX.md`, `docs/world-plan.md` (its Handover; search, do not read whole),
  `docs/shared-builder-plan.md`, `docs/rendering-architecture-review.md` section 8 (the distance rule), the
  `performance-budgets` and `frames-and-origin` skills.
- The plan decides placement; this changes only when and whether a planned thing is built. Claims and reservations
  are the bake's and are untouched. Humble Abode's baked files and planning checksum must match after every stage
  (`tools/layout-checksums.py`, `tools/plan-checksum.py`).
- 60 fps: say of each cost whether it is per frame, a build hitch or offline. The judgement itself runs per cell per
  recentre, never per object per frame.
- Finish each stage whole; if one proves wrong or much larger than agreed, stop and ask.

## Not established

- What share of a cell's build is spent on things out of range (stage 0). The size of stage 2's gain rests on it.
- Whether `LayoutEdges.Build` can be cut at entry boundaries without a rewrite: the paths, strips and ways' ownership
  (`builtWays`) are worked out together across a cell and its neighbours.
- How the woods fit the index: they are instanced lists per cell with their own levels and a view cone, not objects.
- What the border ring of ground cells shows for water, and painted water's look at the hand-over.
- The cost of stand-ins for every tall thing in view past 1 km.
- The numbers: lead, dwell, grace, the smoothing of speed. All to tune by Majeric's eye.

## How it is to be built (Majeric, 2026-11-20)

- "I want you to build all 7 stages all in one go and then when it's complete I'll test it." Asked how, with the
  cost named (a fault at the end has no quick way to be traced): **all in one go, no switches**; the old loading is
  replaced outright. A commit per stage all the same.
- Stage 0, the measurement: **skipped**. No play session; Majeric judges the result by eye.
- Paths and lanes: **with the ground**. They stay built wherever the fine ground is; they are not index entries with
  a range of their own.
- Fair Weather: **both worlds together**, one loader.
- "I want the plan completed in it's entirety." Stage 7 (colliders by nearness) included, its design made as part of
  the work.
- Agents: "use as many Fable agents as effective"; one coordinating session hands the work out, and "an agent solely
  responsible for reviewing the solutions of the other agents independently and providing them feedback."
- Testing is Majeric's, once it is all built: nothing is played or tested by agents. Type-checking and compiling are
  not tests.

## Questions answered

All three are answered above (measurement skipped, paths with the ground, both worlds together). As asked:

1. May stage 0's measurement run (one play session, about 5 minutes)?
2. Paths and lanes: built by their width as proposed, or always with the ground?
3. Fair Weather on the new loader from stage 2, or Humble Abode first?
