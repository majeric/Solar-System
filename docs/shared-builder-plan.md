# One builder, one set of streamers

A plan for running Fair Weather and Humble Abode under the same builder and streamers. Written by the `fair-weather` and
`landscaping` sessions, 2026-11-01. Nothing here is built, and no shared code has changed for it.

Majeric: "One of my goals from the beginning and I stated this was that they were to run under the same builder", "and the same
streamers". And on 2026-10-22: "the constraints and shape are how fair weather and humble abode will deviate. They are effectively
different inputs for the landscaping systems."

## Status, 2026-11-01

All nine steps are built and committed, and none of it has been played. Humble Abode's 20 baked files match step 0's bake byte for byte, and the planning checksum matches on all 20,106 cells. How the ring looks, runs and feels is unproven: see `test-shared-builder-ring` on the to-do list.

Changes from the plan below: the ring's near mesh is its 2 m lattice uncut, so step 7 needed no cutting; the ring keeps its base colliders, and fine cells only draw; `LayoutHosts.WithRing()` chooses which streamers run on it.

## The idea

Everything that differs between the two places goes behind two interfaces, and the builders stop knowing which one they're on.

- **`ISurface`, the shape's maths.** Small, stateless and safe on worker threads, because nothing at runtime loads the 22 MB grid.
- **`ILayoutHost`, the body's facts at runtime.** One per body: its heights, frame, scale, reach and ground.

Woods reach the ring at step 4, paths with hedges and walls at step 6, and fine ground at step 7. Humble Abode must stay the same at
every step.

The ring's planners all carry over: cells, shore, claims, regions, exhibits, settlements, land use, lanes, and the wood planning.

## How others do it

- **Cesium** runs one engine over any body: an `Ellipsoid` object carries the shape, and all local-frame maths takes it as a parameter.
  That's the pattern here. [Ellipsoid](https://cesium.com/docs/cesiumjs-ref-doc/Ellipsoid.html),
  [GlobeTransforms](https://cesium.com/learn/cesium-native/ref-doc/classCesiumGeospatial_1_1GlobeTransforms.html)
- **PlanetGen for Unreal** claims walkable cylinders on the same pipeline as its spheres. That's a marketing post, unverified.
  [PlanetGen V1.5](https://www.patreon.com/CodeLikeMe/posts/163838163)
- **Toroidal paging:** a closed ring tiles as a repeating grid, simpler than a sphere. Forum source only.
  [GameDev.net](https://www.gamedev.net/forums/topic/318822-issues-involving-large-cylindrical--spherical-interiors/?page=0)

We found no primary source for one streamer running over a planet and a rotating ring, so this design is our own.

## What has to change

| Where | What assumes a planet |
|---|---|
| `CellPlan.Frame`, `ToLocal`, `ToWorld` | The hub: up is `seed.normalized`. About 69 calls |
| `CellPackBaker`, `WorldStreets`, `Junctions`, `WaySeats`, `LaneSides` | Frame calls and sphere lifts |
| `LayoutEdges`, `LayoutWoods`, `LayoutCellGround` | 63 lines using unit directions, GPU heights, `BodyScale`, horizon |
| `LayoutCellGround` | Also the planet's near mesh, `HideCells`, its own clipping planes, `shading` in UV0 |
| `LayoutGround` and every streamer's `Instance` | Built for one body. Both worlds are in the scene at once |
| Each streamer's `Install` | `bodyName == "Humble Abode"`, in six places |
| Constants for 150 m cells | `Reach = 300`, verges, junction radii |

**Not touched:** `WorldCorridors`, `RailAlignment` and `WorldTunnels`, as the ring has no railway. `WorldLanes`, `WorldCover`,
`WorldHeights` and `WorldCells` already work on the ring.

### `ISurface`

| Member | Sphere: today's expression, moved | Ring |
|---|---|---|
| `Up(point)` | `point.normalized` | toward the axis |
| `Foot(point)`, which up line a point is on | `point.normalized` | the floor point |
| `Level(point)`, for differences only | `point.magnitude` | distance up from the floor |
| `Frame`, `ToLocal`, `ToWorld` | `CellPlan`'s | the chart, exact |
| `Plane(seed)`, double-precision clipping | `LayoutCellGround`'s | chart metres |
| `Apart(a, b)`, ground distance | angle times radius | chart distance |
| `HorizonFrom(point)` | `sqrt(2 R h)` | infinity |

`landscaping` owns `ISurface` and `SphereSurface`; `fair-weather` owns `StripSurface`.

### `ILayoutHost`

`Body`, `Surface`, `Frame` (the existing `IRotatingFrame`), `Cells`, `SeaLevel`, `AskHeights(feet, callback)`, `Stand(foot, height)`, reach
settings and `NearGround`. `INearGround` is its own interface, reached through the host; only `LayoutCellGround` reads it.

## What's truly different on the ring

1. **No horizon. This is the biggest risk.** The far side is always in view, up to 3 km overhead, and `LayoutEdges` reaches 300 m. Woods
   can stay built everywhere with far stand-ins: there are only 109 wooded cells. Far paths and hedges need painted ground.
2. **Faster turning:** 122 m/s at the floor, one turn in 77 s. The streamers already sit under a turning planet, and `SpinHabitat` is an
   `IRotatingFrame`, so this is untried, not unknown.
3. **`CellAt` on hills:** callers pass the floor point, as a point lifted up a 235 m peak can read the wrong cell.
4. **The two wall cells:** labelled deep sea they stay out of the layers, but the cell pack must skip them.
5. **Lighting:** streamed things use the planet's lighting path. `rendering` should check that at step 4.

## Steps

Effort: small is a sitting, medium a day of agent work, large several.

| # | Step | Majeric sees | Effort | Owner |
|---|---|---|---|---|
| 0 | Baseline: a read-only checksum list; bake twice and compare | Nothing | Small | `landscaping` |
| 1 | `ISurface`; `CellPlan`'s frames behind it | Nothing | Medium | `landscaping` |
| 2 | Bakes run on the ring: streets, claims, ground edits, cell pack, way seats | Ring plans in the Cell Inspector | Medium | both |
| 3 | `ILayoutHost`, `INearGround`, per-body state, reach per body | A look at a standard stretch of Humble Abode before step 4: nothing should change | Medium to large | `landscaping` |
| 4 | `LayoutWoods` on the ring, far side kept built, `Apart`, `HorizonFrom`, `CellJump` on the ring | **Walk the woods** | Medium | `fair-weather` |
| 5 | The ring's edits into its heights at load | Ground under paths and places | Small | `fair-weather` |
| 6 | `LayoutEdges` on the ring | **Walk the paths, with hedges and walls** | Large | both |
| 7 | `LayoutCellGround` on the ring: cell ids, `clip`, ground material | **Ways lie on the ground as on the planet** | Large | `landscaping`; `rendering` for the shader |
| 8 | Retire the old | Same ring | Small to medium | `fair-weather` |

No two steps write the same file at once. Step 7 may shrink: the ring's triangles are already about 2 m, so it may not need the near
mesh's cutting. That's to be checked first.

**Other work:** the lake re-plan and the rail rock faces change Humble Abode on purpose, and both wait for Majeric's test run. Take them
as one world change with one new baseline. Steps 0 to 2 can go first, as they change nothing. Step 1 must land or wait, not run alongside
them, as they share files. Steps 3 on don't touch the planning code, so they can carry on either side.

## What retires

| Thing | When |
|---|---|
| `FairWeatherInstances` | Step 4; `LayoutWoods`' lookup of the plant library moves first |
| `FairWeatherPaths`, `StripPaths` | Step 6 |
| `FairWeatherTerrain` as near ground | Step 7 |
| Old generator nodes, `FairWeatherTown`, `SurfaceClear`, `World/FairWeather`, `tools/ring-plan` | Step 8; the HUD's region names move first |

**Stays:** `FairWeatherStructures` and `MonorailTrain`, `TownGrammar`, `MeshKit`, `GroundSpace`, the plant library, the canal lamps, the
solar array. `FairWeatherTerrain` stays as base and far ground, so the far paint stays too: the paving and `Terrain.Surface` step remains
until something replaces it.

Until step 6 the ring keeps today's plain path decks.

## Proving Humble Abode doesn't change, without tests

1. **Checksums of its baked files,** 19 `.bytes` files and the pack, before and after each step. Steps 1 and 2 only touch what runs from
   the lanes on, about 1.3 minutes of editor time. A full bake hasn't been timed.
2. **Step 0 is done:** a bake repeats exactly, 20 files of 20, when it starts from the same files. So every comparison restores the
   same back-up first, then bakes from "clearing the old lanes and edits". Baking twice in a row without that doesn't compare equal, because
   rail levels read the lakes and the railways lower the lakes, so each partial bake moves the next one's start.
3. **Moves stay moves:** each `SphereSurface` member is today's expression in the same order, because floats change if it's rewritten.
   That includes where a sum is cut: moving part of `a * b + c` into a method rounds it early and changed Way Seats at step 2, so such sums
   stay whole and the surface gives only a term.
4. **Runtime has no bake.** `LayoutEdges.Prepare` and `WoodStands.Plan` run in edit mode, so a checksum over every cell needs no play
   session; that's new validation, for Majeric to allow, under 2 minutes a run. Otherwise it's Majeric's eyes on a standard stretch at
   each step.
5. **World changes never share a commit with a move.**

## What's at risk

| Risk | What we'll do |
|---|---|
| **A bake may not repeat.** Only Way Seats has been seen to, so the checksum proof isn't established yet | Step 0 finds out |
| **The ring's far side** shows no streamed paths or hedges | Painted ground out there, woods kept built all round |
| **The fast frame:** streamed colliders and walking at 122 m/s are untried | First felt at step 4, on foot |
| **Humble Abode could break at step 3,** where no file can be compared | The look before step 4 |
| **Steps 6 and 7 are big,** in over 4,000 lines Humble Abode runs on | They go last, one at a time, with the planet's code behind the host |
| **No one seems to have done this:** no game documented running one streamer over both shapes | Small steps, each one looked at |

## Decisions, Majeric, 2026-11-01

Majeric approved this plan: go, starting at step 0.

1. **Far side:** painted ground for far paths and hedges.
2. **Order:** woods before paths.
3. **`LayoutRivers` stays off the ring,** an exception to "the same streamers": the canal and lakes stay as they are.
4. **`FairWeatherTerrain` stays as base and far ground,** a second exception, as the planet's generator is under its fine cells.
5. **Step 0's baseline bake** and its checksum script: yes.
6. **A checksum of the streamers' planning:** yes, and that's Majeric's OK for its runs at steps 3 to 7, each under 2 minutes.

If Humble Abode's checksums differ at any step, the work stops. Each step is committed when its proof holds. No play sessions without
Majeric's OK. Work stops before step 3, which needs Majeric's look.
