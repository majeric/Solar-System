# Architecture index

A map, not a spec: where each subsystem's plans, decisions and constraints live. Read it before planning a substantial
change; read the linked authority before touching a subsystem. Update it when a plan starts, finishes or is superseded.
Rules for agents: CLAUDE.md. Majeric's visual targets and live goals: `docs/visual-targets.md`. Work in progress:
`docs/todo.json` (`python tools/todo.py`).

## Subsystems

| Subsystem | Code | Authority (read first) | State |
|---|---|---|---|
| World layout (both worlds' builder: cells, claims, ways, ground, settlements) | `Game/Layout` (+ `Layout/Editor` bakers) | `docs/world-plan.md` (Handover first), `docs/shared-builder-plan.md` | Live |
| Settlements (layout, buildings) | `Layout/WorldSettlements`, `TownPlanner`, `CityPlanner`, `CityRoles`; kit in `Game/GeometryNodes/Nodes/World` | `docs/settlement-plan.html`, world-plan "Settlements" | Live; plan being steered |
| Rail, ground patches, kit catalogue | `Game/World/Build/Rail`, `World/Ground`, `World/Kit` | world-plan | Live (in a folder also holding old code) |
| Old world plan | `Game/World/Plan` (data types only: `WorldPlan.cs`, `PlanJson`, `GroundField`, `LayoutGeometry`) | `docs/world-builder.html` (historical) | Builders, `WorldStreamer`, `SettlementBuild3D` deleted 2026-11-05 (`d85034bd`). The data types stay: `RailBeds` still lays the old plan's rail beds on Humble Abode in play (`RailNetwork.Enabled`) from `Resources/World/HumbleAbodePlan.json`, and `RailLine` and `RailBeds` read `PlanRail` |
| Humble Abode extras | `Game/HumbleAbode` | skill `humble-abode-decoration` (largely pre-reset) | The old world is removed (Majeric, 2026-11-11: "Don't turn it off remove it"; "We don't need the old landing pads... the old settlements and ruins. Please remove them all"): `WildScatter`, the settlement and ruin streamers with their plans, builders and bakers, the pilot town, `OldSystems`, and the jump sites that stood on them. Kept because the game uses them: the elevator's pad (`LandingPads`' measures, `PadPlan`, `PadTarget`, `LandingPadKit`), `LandmarkBuilder`, `MeshArrays` (the railway's meshes), `WildCover` (the ground's shading), `LandUseMap` (feeds `HumbleAbodeGround`), and the ruin graphs in `Resources/HumbleAbode/Ruins` (the ancient sites build from them) |
| Fair Weather ring | `Game/FairWeather`, `Layout/Strip*` | shared-builder-plan (`docs/fair-weather/procedural-plan.md` historical) | Runs under Layout. Step 8's retirements are gone; what remains of the generator still feeds the ring: land use (peaks, lakes), terrain, the tram's networks and ways, parcels (`FairWeatherStructures`); `EcologyNode` holds `PrototypeBaker` for the plant library |
| Geometry Nodes engine | `Scripts/GeometryNodes` (asmdef) | skill `geometry-nodes`, `docs/geometry-nodes/` | Live |
| Game graphs and building kits | `Game/GeometryNodes` (asmdef) | `docs/landscape-elements.md`, visual-targets | Live |
| Rendering (URP, camera split, lights) | `Game` root, `Game/Lighting`, `Celestial/Effects` | `docs/rendering-architecture-review.md`, `docs/urp-spike.md`; skills `shader-pitfalls`, `real-lighting` | Live |
| Celestial bodies | `Celestial/*` | skill `solar-system-facts` | Live |
| Frames and floating origin | `Game` root (`EndlessManager`, `Gravity`) | skill `frames-and-origin` | Live |
| Ship, player, controllers | `Game/Ship`, `Game/Controllers`, `Game/Interactions` | skills `ship-model`, `character-animation`; `docs/ship-stations-assessment.md` (historical) | Live |
| Navigation | `Game/Navigation` | skill `trajectory-predictor` | Live |
| Multiplayer | `Game/Multiplayer` (FishNet) | `docs/multiplayer-physics-strategy.md`, `docs/architecture/hfsm-integration.md` | Live |
| HUD and menus | `Game/UI` | skill `hud-ui`, `docs/hud-ux.html` (proposal, status unknown) | Live |
| Services and singletons | `Game/World/GameWorld`, `Registry` | `docs/architecture/no-singletons.md` | Plan not started |
| Debug, test sites, editor tools | `Game/Debug`, `Game/Editor`, `tools/` | skills `unity-editor-ops`, `bug-hunting`; `docs/test-plan.md` | Live; no automated tests exist (2026-10-31) |
| Z-fighting detector | `MeshAnalysis` (asmdef) | `docs/z-fighting-detector.md` | Live |
| Graph folders (where graphs live) | `GeometryNodes/GraphFolders.cs`, `Game/Editor/GraphLibrary/GraphMove.cs` | the `geometry-nodes` skill, "Where graphs live" | Live 2026-11-06: graphs filed by category; old folder names in code resolve through GraphFolders |
| Ada3D graph engine (trial, beside Geometry Nodes) | package `com.ada3d.graph` (by path, `Packages/manifest.json`), graphs in `Assets/Ada3D`, `Game/Ada3D/Ada3DStructureLook.cs`, scene `Assets/Scenes/Ada3DTrial.unity` | `docs/geometry-nodes/ada3d-engine-handoff.md` (a copy; the original is in Ada3D, `Unity/HELIOPAUSE_HANDOFF.md`) | Trial 2026-11-10, Majeric's decisions: by path; Heliopause's look (vertex colours in the Structure material, put on by `Ada3DStructureLook`, which runs the graph a second time until the package carries colours); a scratch scene only, nothing in GameAssets or the kits. Flat shaded by the same component (Majeric: "Yes, flat"). Three props beside their originals (Water Barrel, Shade Sail, Stair Turn with its node groups): every vertex, normal and colour the same, nothing mirrored. Unseen in play and in a build. Heliopause's own nodes and graphs are unchanged; their future is Majeric's to decide |
| Building kits modelled in Ada3D, baked in the editor | `Game/Editor/Ada3DBake.cs` (Tools > Ada3D; models in `Assets/Ada3D/Models`, meshes in `Assets/Ada3D/Baked`), on `Game/Editor/Ada3DDocumentGraph.cs` | `docs/geometry-nodes/ada3d-building-kits-plan.md` | Planned 2026-11-17, Majeric's decisions: baked in the editor (the engine never runs in the game), agents copy the parts and Majeric refines, one whole building first (Civic Hall assumed). Replaces the trial's "nothing in GameAssets or the kits" for buildings. Step 0 done 2026-11-17: agents make Ada3D graphs through Ada3D's `unity-convert` (15 of 656 building and kit graphs convert as they are; the rest need the grammar as core-node groups). Steps 1 and 2 built 2026-11-17: the bake tool, and Civic Hall copied from plain nodes (`Game/GeometryNodes/Editor/Ada3DCopyGraphs.cs`, sources in `Assets/Ada3D/Sources`), converted clean and baked within 13 cm of the original's size, manifold. Awaiting Majeric's look and the refining loop (`test-ada3d-civic-hall`), then the go or no-go. Step 4 begun: ten swept Town Kit parts copied and baked to size, the game's tiles take a baked model in place of a kit graph's near one (`Game/Ada3D/Ada3DBaked.cs`, called in `LayoutEdges`; off by Tools > Ada3D > Draw baked models), `tools/ada3d-copy.py` runs the round. Found: the world places no Town Kit part (`TownPlanner.PlanetTrial` is empty; everything is the Village Kit), so no kit part baked is drawn yet. Heroes 2026-11-17: Civic Hall, Pavilion, Fountain and Lookout are baked and the first three seen in play drawn in place of their graphs, fitted to their plots by `Ada3DBaked.SwapOnPlot` (`test-ada3d-heroes`; `tools/cell-look.py` takes the pictures). Still Majeric's to settle: who stands a baked building on its plot. **Conversion by machine, 2026-11-18** (supersedes the hand copies): Ada3D gained the missing node kinds, `tools/ada3d-copy.py --game` converts, files and bakes every graph the game places, `Layout/Editor/Ada3DVariants.cs` lists each variant the worlds place (`Assets/Ada3D/Models/variants.json`) including what the code places by name (tiles, their looks, portals, river plants), `tools/ada3d-parity.py` is the measure. 265 graphs, 255 baked and the same, 514 variants, all the same but the Gassho's three and 18 heroes not compared. Bakes drawn for features, heroes, kit parts (seen in play), rail pieces, tiles, portals, river plants (not seen). Not baked: stations, and everything swept along a curve |
| Model Review (Majeric comments on an Ada3D model, an agent changes it live) | `Game/Editor/ModelReview.cs`, `ModelReviewData.cs`, `ModelReviewChecks.cs`, `tools/model-review.py`; comments and state in `ModelReview/` | the header of `ModelReview.cs` and of `tools/model-review.py` | Built 2026-11-18, awaiting Majeric's look. Tools > Ada3D > Model Review, on the model bench's scene: one `.ada3d` document built from its file and again whenever the file changes; comments pinned to a clicked spot, each with its view and a picture; a sample terrain from sliders (Flat, Slope, Hillside, Hollow, Ridge) with four ways of sitting; two checks shown in the window and run by agents with `tools/model-review.py check` (`ModelReviewChecks.cs`): manifold (ManifoldCheck) and whether the base is in the ground all round on the terrain as set. Agents model and check with it too (Majeric, 2026-11-18). Majeric's decisions: Ada3D models only, comments pinned in Unity, terrain by sliders |
| Graph library (thumbnails of every graph) | `tools/graph-library.py`, `tools/graph-library-rules.json`, `Game/Editor/GraphLibrary` | `docs/journal/graph-library.html`, `docs/journal/graph-library.json` | Live 2026-11-06; Tools > Geometry Nodes > Graph Library |
| Retired code | — | — | Deleted 2026-11-05 (`8d99fd98`), with `tools/perf-survey.py`; in git before that |

## Active plans

| Plan | Status (as written) |
|---|---|
| `docs/cell-design-plan.html` | Written 2026-11-04: what each cell type contains, decided vs proposed; 6 questions for Majeric |
| `docs/settlement-plan.html` | City 8 built to it 2026-11-04; Majeric's notes pending; to fold into world-plan "Settlements" |
| `docs/rendering-architecture-review.md` | Phase 1 built 2026-11-03; the distance rule (section 8) built 2026-11-06, its cost unmeasured |
| `docs/performance-plan.md` | Written 2026-11-10 from a read-only deep dive (nothing run): the order of work for 60 fps across rendering, the main thread and settings; M1 run by night and by day (2026-11-10, 11); change 8's first half built and measured (the tiles' walk 2.59 to 1.26 ms); the capital flown with the Profiler recording (2026-11-11): the flying stalls are physics steps of 10 to 18 ms first, then garbage collection, builder steps past budget and waits on jobs; a staged plan for the stalls; stage A1 and A2 built 2026-11-11 with no measured gain, garbage collection found to own about an eighth of the stalls, the rest unnamed (worker threads competing is the reading to test next) |
| `docs/shared-builder-plan.md` | All 9 steps built 2026-11-01; ring not yet played (`test-shared-builder-ring`) |
| `docs/intersections.md` | Majeric's decision of 2026-11-11: a separate intersection generator decides every meeting as one designed piece and tells the line generators (rivers, railways, lanes, town ways, walks) how to arrive. Every kind of meeting enumerated (51 in four families, 10 compound places); solutions being worked out by family; nothing built or approved yet |
| `docs/intersections-status.md` | What is really built of the intersection decisions and the kit, read from the code on 2026-11-12: 14 of 30 decisions built, 8 of 40 pieces, and the five gaps before it is a separate generator. Read it before building any kit piece; update a row when its piece lands |
| `docs/props-ground-strategies.md` | Majeric's rule of 2026-11-12, "all props need to be build with a strategy that connects them to the ground": every kind of thing the generators place (49), how its height is found and how it meets the ground; 29 fine, 17 at risk, 3 lacking. To-do `props-connect-to-the-ground` |
| `docs/world-plan.md` "Paths and where they meet" | One paths plan: path types, their looks (sockets) and join tiles; `world-tiles.md` folded in and removed 2026-11-05; step 1 built, step 2 built for lanes; 2 questions open |
| `docs/architecture/no-singletons.md` | Waits on the FindObject sweep |
| `docs/architecture/hfsm-integration.md` | Package installed; decisions of 2026-10-29 |
| `docs/test-plan.md` | Nothing restored; tests only with Majeric's OK |
| `docs/water-strategy.html` | Status not stated |

## In flight (2026-11-04; replace as work moves)

Who is doing what, so work survives a context switch. Each session's latest report is the detail; the to-do list
holds what waits for Majeric's look (`test-*` items).

| Work | Session | State and next step |
|---|---|---|
| Rail and river crossings | trains | Built and rebaked (`c3de047b`, `29eee644`, `16365826`; world-plan "Where railways cross rivers"): 31 culverts, 11 bridges, 2 troughs, 8 tunnels; baselines retaken. Seen in play: culvert at 4021 (opening was buried, fixed unseen), bridge at 4419 fine, trough at 3644 missing by a portal (fixed unseen). Next: Majeric's look (`test-rail-river-crossings`) |
| Viaduct piers off paths | trains | Built (`505eced9`): piers move along the line or leave a longer span, by rule (`RailPierSpots`), reading the plan's claims; check and sketch `RailPierCheck`. Humble Abode: 178 blocked before, 10 after (5 cells where the viaduct runs along a lane). Unseen in play (`test-viaduct-piers`) |
| Rail river bridges from the kit (style B) | trains | Built (`2562dfe1`, `827e845f`): the low river bridges (under 15 m, 7 of 11) on the kit's girder, track and abutments, bank to bank, owned by the spot's cell; viaducts over rivers kept. The kit follows the line's curve and grade and leaves the spans unsplit (`5f78088d`, `e3241d47`, landscaping). Seen in play at 9682 and 7064 (girder on stone abutments, river clear); 8313 not yet. Next: Majeric's look |
| Paths plan and join tiles | landscaping | Step 1 built (`08dcff6d`): one look per path type (`PathStyle`), tiles in each way's look, Y and crossroads tiles; step 2 for lanes: tiles on in every province. Fords built: a 20 m ford tile, 8 lane fords (`TileKit.Ford`, `CellTile.depth`, pack v20). Unseen in play (`test-path-looks-tiles`). Town junctions take tiles, plots splayed (Majeric's "A"): 405 town junctions and 45 dead ends, about half; the rest stay patches (too close, too steep, a river or rail). River walks (31.7 km) and woodland paths built. Edges unbroken strip to tile to patch (kerb material, contrast, corners, end caps, pack v22); town streets bridge rivers, walks meet them at one node; walks meet ways at their ends and ramp with bridge approaches (`WaySeats.OnApproaches`). Bridge kit built (`BridgeKit`, graphs in `World/Bridges`): all three styles by way and span (world-plan, "Bridges" table: footpaths and lanes to 24 m stone arches, beyond a white girder; streets to 14 m stone, to 40 m white tied arch, beyond a girder; rail girder), laid over every lane and town way crossing water; rail parts (Girder Span, Pier, Abutment) handed to trains. Bridges follow the way's curve (`5f78088d`, `BridgeKit.Bend`: A on straights between piers, C's arch over a straight middle or B if tighter than 8°, B curved throughout). Path piers keep off the channel by its claim (`e02be0db`). Unseen in play. T 20 gap: not seen in edit mode, needs play; bridge streak: no lane bridge tile left. Next: boardwalks, footpath fords, more town junctions (slopes, tight spacing) |
| City 8 (Saltmere) | landscaping | Roles, A/B/C towers, manifold stacking, planting all built, unseen in play. Majeric's "update our test city" (2026-11-06, settlement-plan "Making it read as a city"): step 1 blocks and frontages built (rows on building lines, block gardens), step 2 joins counted and fixed (doors, squares on slopes and their plots); step 3 built: Majeric's concept A, the smooth terrace (TerraceParts, 17 new kit parts), shops, workshops and homes told apart, four quarters' characters, the civic plaza with its domed hall and fountain. Rolled out to every city and the capital (Teakside's elevator base kept as its centre, a Landmark): layout and planting everywhere, buildings only in Saltmere's city until each province has its own family (Majeric, 2026-11-06). Carrowmoor's family built (concept C, turf vaults; Teakside 2.60M triangles); Appleforth's built (concept C, layered eaves; 1.83 to 1.95M). Next: Wintermarch's concepts, then Thwaite, Dryfield. Also: the square lamps' real lights (to-do), the ring later |
| Farm buildings and greenhouses on their ground | landscaping | Fixed (`bug-barns-greenhouses-floating`): yards and greenhouse beds checked every 4 m against river and rail claims, greenhouses on level beds, a planned pad's flat holds against other pads and way seats; all 1,388 farm buildings and 274 greenhouses within 1 m. Unseen in play. Next: Majeric's foundations for every building (`foundations-for-all-buildings`) |
| Planting for towns and countryside | landscaping | Held until the join tiles are done; uses `PlantPalette` |
| Clean power in meadows (`meadow-energy`) | — | Held until the settlements are built (Majeric's order); recipe in commit `9c6088d` |
| Old code | fair-weather | Deleted (`8d99fd98`, `d85034bd`). Kept and open: the old rail beds (RailBeds, `HumbleAbodePlan.json`), The old wild scatter, settlements, ruins, their pads and the pilot town were removed 2026-11-11 |
| Dropping the Terraces land use | — | To-do `no-land-terraces`; paddy and tea stay |
| Distance rule (3 m and up to 1 km, ranges, near only) | rendering | Built (`fa6e9261`, review section 8): tiles 3 m and up to 1 km, smaller kinds to their measured range, walls, hedges and fences dissolving per pixel, lane trees on their levels, towers' stand-ins past 990 m. Sky towers: their stretched parts at the near model to 1 km in kits of their own (`LayoutEdges.PartKit`; Majeric, 2026-11-12, "Full model to 1 km", knowing the cost: the snapped far level stood a fin 30 m past a roof), stand-ins (`CitySkyline`, every family's parts) past it; worst city adds about 140k triangles. The tower and terrace kit parts' middle and far levels snap to a grid fitted to each part's own bounds (`ExampleGraphs.Simplified` with `fit`, `VillageKitGraphs.StackedFit`; Majeric, 2026-11-12, "Fix the snapping"), so storeys keep their exact height and depth and thin fins their thickness; far triangles 12% fewer. Checksums match. Next: a play capture at 300 m, 800 m and 1 km for its cost, with Majeric's OK |
| Cell design plan questions | Majeric | Shore use, Kerr seeding for all woods, farms' family, icebergs |

## Constraints (decided; see source)

- One builder and one set of streamers for both worlds (shared-builder-plan, 2026-11-01).
- Plan first: the builder never decides placement; a cell's type is what it contains; Voronoi cells are part of the look; every exclusion is a claim (world-plan, "Agreed so far", 2026-10-25).
- Ground and paths as parallel facets, no painting (world-plan, 2026-10-27). Settlements are not terraced (world-plan, 2026-10-26).
- URP Forward+, gamma, Render Graph; the near/far camera split stays (urp-spike, 2026-11-01; CLAUDE.md).
- Rendering extends the instanced/merged path; cell batches; no Nanite-style LOD (rendering review, 2026-11-03).
- Models from shared kit parts drawn as instances; graphs under ~25 nodes split into named groups (CLAUDE.md).
- Art from code or CC0 only; only real light sources (CLAUDE.md).
- Multiplayer is FishNet; the ship is the HFSM pilot (hfsm-integration, 2026-10-29).

## Superseded or historical

`world-builder.html` (hierarchy kept, details superseded by world-plan) · `city-generation.html` (rewilded premise; ideas
live as to-dos) · `humble-abode-decoration-plan.md` · `multiplayer-plan.md` (chose NGO; FishNet was built) ·
`multiplayer-scope.md` · `world-performance.md`, `perf-tricks.md`, `perf-findings-2026-10-28.md`, `perf-research/settings.md`
(built-in era) · `architecture/singletons.md` · `fair-weather/walkways-audit.md` · `overnight-2026-10-28.md`,
`session-summary-2026-10-31.md` · `deleted-tests.md` · `MyTodoList.txt`.

## Known conflicts

None open. Majeric's answers, 2026-11-04 (docs being brought into line):

1. **Settlement sizes:** Humble Abode city 24, town 6, village 2, capital 40; the ring 16, 6, 2. Older 3/2/1 and ranges are superseded.
2. **Squares:** "Squares are encouraged."
3. **Terraces:** "No land terraces", settlements and farms alike (to-do `no-land-terraces`). Amended by Majeric, 2026-11-11: "Can we amend the no terraces rule to be 'minimize the use of terraces'." So terraced ground is no longer forbidden, only kept to the least: a smooth slope carrying a built stepped feature (stairs, stepped stone courses) comes first, and a terrace is for where that can't serve.
4. **Rewilded:** remove every reference to the premise.
5. **Fair Weather's old generator:** retire it; `fair-weather/procedural-plan.md` is no longer the ring's authority. Done 2026-11-05 as far as nothing live reads it (the Fair Weather ring row).
6. **Old code** (`Retired/`, `World/Plan`, HumbleAbode's switched-off systems): delete; git keeps them. Done 2026-11-05 (`8d99fd98`, `d85034bd`) except the half-used parts the rows above name, left for Majeric.
7. **Multiplayer:** FishNet.
8. **Tests:** a new, cohesive testing plan (to-do `testing-plan-cohesive`); until then the CLAUDE.md testing rule stands.
9. **Commits:** free; ask before any push.
10. **World Check:** retired; the join tiles' plan is world-plan's "Paths and where they meet" (built in province 3, checked).
