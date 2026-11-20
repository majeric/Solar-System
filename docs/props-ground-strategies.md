# Props and the ground: what each kind does to meet it

Inventory for to-do `props-connect-to-the-ground` (Majeric, 2026-11-12: "all props need to be build with a strategy that connects them to
the ground", "Most buildings can have a foundation base that intersects with the ground"). Read from the code on 2026-11-12; nothing was
run or looked at in play. Where the code didn't settle a point it says "not established".

Strategies: **foundation** (a base sunk into the ground), **plinth/courses** (stepped stone down to the land), **legs/piers**,
**bed** (a levelled and reserved ground edit), **draped** (follows the ground's shape), **rooted** (a plant's stem starts below
ground), **none** (sits at a point's height and can float or bury).

## How the layout places things (the facts everything below rests on)

1. **A feature is one point and one height.** `LayoutEdges.Build` asks the planet's height pass for each feature's point, then
   (with the fine ground) takes the fine ground's own height there and sinks it `Sink = 0.1 m`
   (`LayoutEdges.cs:46`, `:1443`). `Feature` and `TownBuilding` then place the kit at that point, turned to the planet's up, not the
   slope (`LayoutEdges.cs:2579`, `:2611`). Every single-point prop (buildings, trees, benches, signposts, turbines, rocks, plants)
   gets exactly this and nothing more unless its own mesh reaches below y = 0.
2. **A kit's mesh is made once per kind, with no ground.** `GraphJob.Start(graph, inputs, Matrix4x4.identity, ...)`
   (`LayoutEdges.cs:1874`); only heroes get a ground, a flat 120 m plane at y = 0 (`Heroes.cs:371`). So a graph's `Building/Foundation`
   or `Settle on Ground` node (`FoundationNode.cs`, `SettleOnGroundNode.cs`), which samples real ground under a footprint in the
   Landscape scene and in the editor sheets (`GroundingSheet.cs`), finds a flat plane or nothing at runtime. Its footing/plinth is then
   only its minimum depth (0.3 m `Below`). The graph-level foundations are therefore not a runtime strategy; only fixed-depth
   geometry (the 3 m `VillageKit.FoundationDepth`) and ground edits (beds) are.
3. **Ground edits are the other strategy.** Beds (`PadEdit`) level the ground for farm yards, greenhouses, heroes, ancient sites,
   junctions, portals and stations (`LayoutGround.cs:131-133`, `WorldGroundEdits.cs:288`, `WorldStreets.cs:1247`); the railway's bed,
   cuttings and banks and the rivers' channels are edits too. Later edits (rivers, rails, `WaySeats`) can override an earlier pad.
4. **Nothing gates buildings by slope.** `TownPlanner`, `CityPlanner`, `FarmPlanner` and `ClaimRules` have no slope test for a
   building (grep for slope/steep finds only squares, `SquareRise = 1.5 m`, `WorldStreets.cs:1000`, and the station bench).
5. **Fair Weather uses the same builder** (`LayoutEdges` over `StripHost`/`StripSurface`), so every kind below is placed the same way
   on the ring; its ground is the ring's own, much flatter. Differences are not established.

How far a foundation is safe: the foundation reaches `FoundationDepth + Sink` = 3.1 m below the floor at the building's point, so
on a slope of angle t a footprint of half-extent h shows no gap on its low side while h * tan(t) is under 3.1 m (and buries its
high side by the same amount). Quoted below as "safe to" per footprint.

## The foundations built on 2026-11-05 (`foundations-for-all-buildings`): what they cover

Built: `VillageKit.FoundationDepth = 3` (`VillageKit.cs:103`) in three places.
- **Farm buildings**: `FarmFormGraphs.cs:93` (low wall from -3 m) and `:142-153` (`Foundation(b)` joined to the whole building).
- **Field greenhouses**: `FieldGraphs.cs:49-54`.
- **Village houses**: the `Stone Plinth` kit part, now 3 m deep (`VillageKitGraphs.cs:107-113`, placed `VillageKit.cs:237`, lifted
  0.12 to 0.9 m on wet or Carrowmoor ground, which takes that much off its depth).
- **City buildings**: the `Foundation` kit part (`VillageKitGraphs.cs:99-105`) added by `CityComposer.Foot` (`CityComposer.cs:260`),
  called from `Terrace` :329, `Vaulted` :380, `Layered` :424, `EaveHall` :476, `EaveTower` :500, `VaultHall` :563, `VaultTower` :587,
  `Hall` :652, `Tower` :717, `MidRise` :830. Court, Market and Pair (`ShellAt`, :265) take the 3 m `Stone Plinth` under their
  ground-floor shells.

So the families added since without a separate foundation: **none of the ones the brief names**. Carrowmoor's turf vaults
(`Vaulted`), Appleforth's layered eaves (`Layered`, `EaveHall`, `EaveTower`), Carrowmoor's halls and towers, the TerraceParts bays and
the sky towers (`Tower` with `Form.SkyTower`, `CityComposer.cs:165`) all call `Foot`, and the earth houses have the plinth. The gaps
are elsewhere: **Allotments** (`Plots`, :879) and **Plaza** (:671) have none (they are beds, a barrel, a pergola, a fountain and
lamps); **heroes and ancient sites** were left on their levelled pads on purpose (the to-do's own note); and **the trial towns'
non-composed forms** (`TownForms.cs:43-49`) have only their shallow plinths.

## Strategies in code (2026-11-12, after this inventory)

`GroundMeeting` and `GroundRule` (`Assets/Scripts/Game/GeometryNodes/Nodes/World/GroundMeeting.cs`) name the strategies and the one depth
rule: a base reaches half the footprint's longer side times the tangent of the steepest slope the kind may stand on, plus 0.5 m
(0.3 m for a small piece). Slopes: buildings 20 degrees, turbines 20, ground arrays 8, garden and square pieces 12, heroes 15.
`Layout.PropGround.Of(CellFeatureKind, species)` gives every feature kind its strategy and throws for a kind that names none. The
check: Heliopause > Props and the Ground, or `Layout.PropGround.Report()` by eval, writes `Temp/props-ground-report.txt` in under a
second (kinds with no strategy or connected under 15 degrees first). On 2026-11-12: before 33 kinds, 3 with no strategy, 11 under 15
degrees; after, 1 with no strategy (rocks), 8 under 15.

## The table

Verdicts: **F** fine, **R** at risk, **L** lacks a strategy. "Safe to" is the slope or size at which a gap or burial would show.

### Buildings

| # | Kind | Placed at | Height from | Strategy | Safe to | Verdict |
|---|------|-----------|-------------|----------|---------|---------|
| B1 | Village earth houses (8 provinces, `VillageComposer`) | `LayoutEdges.cs:1822-1862`, `TownBuilding` :2579; planned `TownPlanner.cs:107`, `CityPlanner.cs:207` | fine ground at the plot's point, less 0.1 | foundation: `Stone Plinth`, 3 m (`VillageKitGraphs.cs:107`) | house about 9 x 6 m: about 34 degrees at the long side's half (4.5 m); uphill side buries by the same | F |
| B2 | City smooth terrace bays (shop, workshop, home), `Terrace` | `CityComposer.cs:327`; planned `CityPlanner.cs:346,515` (each bay its own feature) | each bay's own point | foundation, 3 m (`Foot` :329) | bay about 5 m: about 30 degrees; neighbouring bays each stand at their own height, so a row on a slope steps (whether that shows is not established) | F |
| B3 | Carrowmoor turf-vault bays, `Vaulted` | `CityComposer.cs:378-380` | as B2 | foundation, 3 m | as B2 | F |
| B4 | Appleforth layered-eave bays, `Layered` | `CityComposer.cs:422-424` | as B2 | foundation, 3 m | as B2 | F |
| B5 | Civic halls: `Hall`, `EaveHall`, `VaultHall` | `CityComposer.cs:649,474,561`; `CityPlanner.cs:307` | the plot's point | foundation, 3 m (:652, :476, :563) | hall about 16 m: about 21 degrees | F |
| B6 | Quarter towers and twins: `Tower`, `EaveTower`, `VaultTower` (9 or 7 storeys) | `CityComposer.cs:715,498,585`; `Form.PebbleTower/TwinPebble` | the plot's point | foundation, 3 m (:717, :500, :587) | footprint up to 18 x 16 m: about 21 degrees | F |
| B7 | Sky towers (`Tower` with `Form.SkyTower`, up to 175 m; the tiles' own sky-tower kinds, `LayoutEdges.cs:96`) | `CityComposer.cs:165`; `CityPlanner.cs:113,155` | the plot's point | foundation sized by `GroundRule.FoundationDepth`: 4.9 m under 24 x 22 m (`CityComposer.Foot`, the 3 m part stretched down; halls 3.4 m, quarter towers 3.8 m) | 22.5 degrees with no gap; the uphill side still buries its door by the same fall (no slope gate) | F (2026-11-12) |
| B8 | Mid-rise, court houses, market rows, pairs: `MidRise`, `Court`, `Market`, `Pair` | `CityComposer.cs:827,896`, `ShellAt` :265 | the plot's point | foundation (`MidRise` :830) or the 3 m `Stone Plinth` under ground shells (`ShellAt`, only when y is 0 or less) | as B5 | F |
| B9 | Allotments (`Plots`: beds, barrel, pergola) | `CityComposer.cs:879`; `CityPlanner.cs:202-208` | pieces at offsets from one point (up to about 11 m out) | foundation per piece: each bed, the barrel and the pergola stand on a footing of the foundation part, as deep as its reach from the point needs at 12 degrees (`CityComposer.PieceFoot`, `PieceFooting`; up to 2.8 m) | about 14 degrees | F (2026-11-12) |
| B10 | Squares (`Plaza`: fountain, lamps, beds) | `CityComposer.cs:671-712`; `CityPlanner.cs:666` | pieces at offsets from the square's point | foundation per piece, as B9 (lamps 0.36 m square footings, the fountain a 6 m one, beds 1.6 m); the square's ground is also held within `SquareRise` | about 14 degrees | F (2026-11-12) |
| B11 | Farm buildings (all farm forms) | `FarmPlanner.cs:824`; `LayoutEdges.cs:1869` | yard bed level (`yard.level`, mean of samples, `FarmPlanner.cs:741`) | bed (`YardPads` :347, flat to the yard's corners) and foundation 3 m (`FarmFormGraphs.cs:142`) | both: the best covered kind | F |
| B12 | Field greenhouses | `FarmPlanner.cs:615-621` | bed level, mean of 5 samples (`GlassPad` :387) | bed and foundation 3 m (`FieldGraphs.cs:49`) | as B11 | F |
| B13 | Heroes: civic buildings (Pavilion, Lookout, Boathouse, Observatory, Shelter, Hall) | `Heroes.cs:224`; graphs via `CivicGraphs.cs:581` (`Grounded`) | pad level, mean of 9 samples, flat to footprint radius + 1, banked 6 m (`Heroes.Pads` :392) | bed, and the graph's `Foundation` now reaches `Below` = half the plot's longer side x tan 15 degrees + 0.5 m under the pad (6.3 m for the 43 m hall; `CivicGraphs` Finish), for where a later edit cuts the pad | holds on the pad; past its edge to 15 degrees. Not looked at in the game: the edit-mode picture has no ground, so it draws no base | F (2026-11-12, not seen) |
| B14 | Heroes: Fountain, Sculpture, Harbour Light, Hut, great tree, wind turbine | `Heroes.cs:340,437`; forms `Heroes.cs:40-51` | as B13 | bed; each graph's own base not established (Harbour Light has a plinth, `LandmarkGraphs.Lights.cs:33`) | not established | R |
| B15 | Ancient sites: ruin site, castle, pyramid, standing stones, launch gantry | `AncientSites.cs:119,150-167`; graphs `Landmarks/Ruin Site`, `Resources/HumbleAbode/Ruins/*` | pad level, mean of ring samples, flat 10 to 26 m, bank 10 to 30 m (`AncientSites.cs:166`) | bed; graphs carry `Footing` blocks that call `Foundation` (`LandmarkGraphs.cs:942-957`) but get no ground at runtime (fact 2), so they add nothing | holds only on its pad; a castle or pyramid on a hill rests on the pad's bank | R |
| B16 | Trial towns' composed forms (Courtyard House, Canal Row, Stilt House) | `TownPlanner.cs:60-82` (`PlanetTrial` settlements only); `TownComposer.cs:31-42` | the plot's point | plinth 3 m deep (`TownKit.cs:87`) | as B1 | F |
| B17 | Trial towns' other forms (Stilted Saddle House, Turf House, Hill House, Cottage Pair, Engawa House, Long Hall, Glasshouse) | `TownPlanner.cs:60-82`; `TownForms.cs:43-49` | the plot's point | foundation: the inventory missed it: `TownFormGraphs.Form` stands each on the `World/Town Plinth` (3 m, dark stone), and `TownPlinthNode.DropFor` now sizes it by the rule (4.9 m for 24 x 18 m) | 22.5 degrees | F (2026-11-12) |

### Railway

| # | Kind | Placed at | Height from | Strategy | Safe to | Verdict |
|---|------|-----------|-------------|----------|---------|---------|
| R1 | Track: ballast, sleepers, rails, catenary masts (Rail Track graph) | `LayoutEdges.cs:1514-1590`, `Run` :2906 | the plan's track height at each point | bed (railway earthworks cut or bank to the line, `WorldGroundEdits.cs`) | by construction | F |
| R2 | Viaduct deck | `LayoutEdges.cs:1566-1580`, `DeckEnds` | the plan's track height; drawn only where the ground is `DeckClear` 1.5 m below | draped to the line's level, drawn only where the ground falls away | by construction | F |
| R3 | Stone piers (`StonePier`) | `LayoutEdges.Piers.cs:129` | the deck's level and the ground at the pier's one point (interpolated between two plan points), stretched down plus `PierSink` 1.5 m | legs/piers: sunk 1.5 m (plus 0.1) | base 6 m across the line (`ViaductKit.cs:43`): 27 to 28 degrees cross slope; a pier a metre from the ground is left out | F |
| R4 | Tall piers (towers and heads, `StoneTower`) | `LayoutEdges.Piers.cs:185`, `Tower` :2880 | as R3 | legs/piers: sunk 1.5 m | footprint of the tall pier not established | R |
| R5 | Arch bays between piers | `LayoutEdges.Piers.cs:201-244` | spring and footing from the higher of the two piers' ground | legs/piers (the arch rests on its piers); ground between them is checked for water and ways only, never for a hill | ground rising between two piers buries the arch (the stream arch half buried in the photographs may be this, or R8: not established) | R |
| R6 | Shopfronts in arches | `LayoutEdges.Piers.cs:250-256` | mean of the two piers' ground + 0.1 | none beyond the mean (levels within `ShopLevel` only) | a 0.4 m fall between the piers shows | R |
| R7 | River rail bridges: girder, round piers, abutments | `LayoutEdges.RailBridges.cs:106`, `RiverBridgePiers` `Piers.cs:150` | the line's own points; abutment reaches the bed - 0.5 m (`BridgeKit.cs:281`) | legs/piers (as R3) and abutments into the banks | as R3 | F |
| R8 | Bank face / culvert (headwalls, arch, apron, wings) | `LayoutEdges.RiverCrossings.cs:134-290` | the bed at the line's middle; the ground cut to the kit's coping line (`BankFaceKit.cs:29`) | foundation 0.6 m under the bed (`Footing`) and a ground edit that agrees with it | any change in the bank's slope or the stream's skew past 45 degrees (the code clamps) breaks the agreement; photographed half buried | R |
| R9 | Trough (stream over the line) | `LayoutEdges.RiverCrossings.cs:422` | the bed; floor 0.5 m deep; rests 2 m on the ground past the cutting (`:46`) | plinth: bearing on the ground edge | not established | R |
| R10 | Tunnel portals (`Rail Hill Portal`) | `LayoutEdges.cs:2835`; graph `RailGraphs.Tunnels.cs:32` | the bed at the portal's face | foundation: wall foot -6 m; plus the portal's own ground edit (`WorldTunnels.Ground`, made after every other edit) | by construction | F |
| R11 | Turnouts | `LayoutEdges.cs:2819` | the turnout's level on the bed | bed (the line's bed) | by construction | F |
| R12 | Stations (Pad Bridge: plinth, courses, stairs, deck, hall, forecourt) | `RailNetwork.cs:242-259`; graph `RailGraphs.Stations.cs:24-115,238` | the line's level; four ground samples (+-70 m along, 45 m across) give the stairs' lengths, clamped to +-15 m | bed (`WorldStreets.cs:1247` bench, 20 x 34 m, graded 1 in 3) plus plinth/courses (3 courses of 0.3 m) | plinth foot only 0.4 m below (`PlinthFoot -0.4`, forecourt kerbs the same): holds only on the levelled bench; the forecourt read as a loose slab in the photographs | R |

### Ways and what stands by them

| # | Kind | Placed at | Height from | Strategy | Safe to | Verdict |
|---|------|-----------|-------------|----------|---------|---------|
| W1 | Paths, lanes, streets, verges | `LayoutEdges.cs:1790-1810` (`LaidStrip`) | laid on the fine ground's own triangles, lift 0.04 m | draped | by construction | F |
| W2 | Join tiles: junctions, dead ends, turning heads, walk landings | `LayoutEdges.cs:1661-1700`; `TileKit.cs:142-178` | the tile's stored level (`tile.level`) | bed: a way seat (`WaySeats`, round pad where a = b) and the `JoinTile` claim | by construction; the tile's own ground part's depth not established | F |
| W3 | Lane bridges from the bridge kit | `LayoutEdges.cs:1710-1747` | the paths' tops at each end (`CrossingProfile`), humped | legs/piers: abutments to the bed - 0.5 m | ends flush with the paths | F |
| W4 | Fords | `LayoutEdges.cs:1661`, `TileKit.cs:158` | the tile's level, depth from the tile | draped / bed (ramp strips) | by construction | F |
| W5 | Level crossings | `LayoutEdges.cs:1710`, `CrossingProfile` | the track's bed level; ends a panel lower | bed (the railway's) | by construction | F |
| W6 | Lane-bridge piers | `LayoutEdges.cs:2855` | one ground point + `PierSink` 1.5 m, only where the deck stands more than 2.5 m over it | legs/piers | as R3 | F |
| W7 | Benches (streets, squares, heroes, solar gardens) | `CityPlanner.cs:683,769`; `Heroes.cs:249-269`; `EnergyPlanter.cs:113` | one point, turned to the planet's up | none beyond 0.1 m sink (leg depth in the `Props/Bench` graph not established) | a 1.7 m bench shows a gap above about 7 degrees | R |
| W8 | Signposts (fingerposts) | `LaneSides.cs:11`; `LayoutEdges.cs:2423` | one point | rooted (a thin post) with 0.1 sink | thin: holds on any slope that is not sheer | F |
| - | Steps, lamps, gates along ways | not placed by the layout generators (no code found); `Gate` and `Field Gate` exist as graphs (`BoundaryGraphs.cs:59-60`) but nothing in `Layout/` places them | n/a | n/a | n/a | not counted |

### Walls, hedges, fences

| # | Kind | Placed at | Height from | Strategy | Safe to | Verdict |
|---|------|-----------|-------------|----------|---------|---------|
| E1 | Field walls | `LayoutEdges.cs:1514` (`Run`), graph `BoundaryGraphs.cs:98-107` | fine ground every `Step` 4 m, less 0.1; a battered section whose foot is below the ground | foundation along its length: foot 0.5 m (in section units, so about 0.4 to 0.6 m) | a hollow under the 4 m chord deeper than about 0.5 m | F |
| E2 | Garden walls and fences (a fence is the garden wall graph, 1 m high, `LayoutEdges.cs:2916`) | as E1; `BoundaryGraphs.cs:82` (height 0.75) | as E1 | foundation along its length: foot about 0.4 m | a hollow deeper than about 0.45 m | F |
| E3 | Hedges (`Hedge Line`) | as E1; `BoundaryGraphs.cs:175-190` | as E1 | rooted: foot 0.12 x height (about 0.15 m) + 0.1 sink | a hollow deeper than about 0.25 m under a 4 m chord, a concave bend of radius under about 8 m | R |

### Trees, plants, rocks, energy

| # | Kind | Placed at | Height from | Strategy | Safe to | Verdict |
|---|------|-----------|-------------|----------|---------|---------|
| P1 | Street, lane and junction trees (`CellFeatureKind.Tree`) | `CityPlanner.cs:680,728,952`; `Heroes.cs:248`; `WildPlanting.cs:178`; placed `LayoutEdges.cs:2611` | one point, less 0.1 | rooted, but only 0.1 m | a 0.3 m trunk shows a gap above about 18 degrees (trunk radius per species not established) | R |
| P2 | Woods (`LayoutWoods`) | `LayoutWoods.cs:996` | the fine ground, less `Sink` 0.3 and 0.4 x the slope under the plant | rooted, with a slope term | by construction | F |
| P3 | Wild plants: tufts, flowers, heather, gorse, bushes, reeds | `WildPlanting.cs:195`; `CityPlanner.cs:895` | one point, less 0.1 | rooted | small | F |
| P4 | Rocks (stone, lichen, moss, scree 0.2 to 0.45 m; boulders 1.2 to 2.4 m) | `WildPlanting.cs:25-34` | one point, less 0.1 | none beyond 0.1 (whether the `Rock` graph goes below y = 0 not established) | a boulder shows a gap or buries above a few degrees | R |
| P5 | Crop plants and orchard trees | `FarmPlanner.cs:1083`; `LayoutEdges.cs:2467` | one point each, less 0.1 | rooted (each plant its own point) | small, as P3 (orchard trees as P1) | F |
| P6 | Solar flowers (stem, head, petals, truss) | `EnergyPlanter.cs:122` (planted as wood plants), `LayoutEdges.cs:2624` (`Moves`) | the wood plant's sink, if it takes that route; not established whether the base plate reaches down | rooted (stem), base not established | not established | R |
| P7 | Wind turbines (energy gardens, hero) | `EnergyGardens.cs:126`; graph `CityGraphs.cs:264-273` | one point, less 0.1 | foundation: a stone drum 3 m in radius, 0.4 m proud and 1.6 m into the ground (`GroundRule.TurbineDrumDepth`) | about 29 degrees | F (2026-11-12) |
| P8 | Ground solar arrays (the roof array graph used on the ground) | `EnergyGardens.cs:135` (room 14 m); `CityGraphs.cs:293-313` | one point; modules in a grid 24 x 14 m | legs: the panels lifted 1.7 m (`GroundRule.ArrayLift`) so the high edge clears rising ground, each back leg reaching 2 m under the point (`ArrayLegsBelow`), set by `LayoutEdges.FeatureInputs`; roofs keep both 0 | about 8 degrees each way (solar sites are chosen under 6) | F (2026-11-12) |

### Other

| # | Kind | Placed at | Height from | Strategy | Safe to | Verdict |
|---|------|-----------|-------------|----------|---------|---------|
| O1 | Space elevator pad (Landing Pad graph; `ElevatorSite` claim) | `LandingPads.cs`; `LandmarkGraphs.cs:469-515` | the graded site | bed; rim reaches 0.5 m under the deck; a `Footing` block that needs the ground (not given at runtime) | not established; the old settlement pads were removed | F |

Not catalogued because they don't stand on the ground: bores (inside the hill), the `Spine` and tram bridges (Fair Weather's ring,
claimed but placed by the old ring builders), water and river beds (edits, not props).

## Totals

49 kinds: **29 fine, 17 at risk, 3 lacking** (B17, P7, P8) as read on 2026-11-12. After the work the same day: **36 fine, 13 at risk,
0 lacking** (B7, B9, B10, B13, B17, P7, P8 now fine; B17 was already fine, see its row). Still at risk: B14, B15, R4-R6, R8, R9, R12, W7,
E3, P1, P4, P6.

## Not established

- Fair Weather's differences (fact 5); the leg depths of the `Props/Bench` and `Rock` graphs; trunk radii per tree species; the
  tall pier's footprint (R4); the trough's behaviour on a slope (R9); whether the stilt forms (B17) reach the ground by legs;
  whether the solar flowers' base reaches below y = 0 (P6); each non-civic hero graph's own base (B14); whether the `Footing`
  blocks in `LandmarkGraphs` find any ground at runtime (inferred from `LayoutEdges.cs:1874` that they do not).

## Whole pieces set on their own ground (2026-11-19)

Majeric, 2026-11-19: "bushes, stairs, foundations or other visual elements just stop at a plain and don't extend to the ground"; his
decision: ground parts fitted on placing, whole pieces first (to-do `models-know-ground-and-plot`). `VillageKit.GroundStanding` names the
kit parts that stand on the ground by themselves (Pergola, Shade Sail, Raised Bed, Water Barrel, Lavender, Small Tree, Fountain, Lamp Post).
When `LayoutEdges` places a village, town or city building it reads the fine ground under each such piece placed at the building's own
level (one worker task a building) and moves the piece, and its own `PieceFoot` footing, up or down to it (`townDrops`, at most
`MostDrop` 4 m; the same sink as the building's). A piece put higher, on a roof or terrace, is not moved. Cost: a build-time wait of a
frame or more for each building that has such pieces; nothing per frame, and the pieces stay instances of their kit. Compiled, not seen in
play. Not yet: parts inside one mesh (paving, a hero's forecourt), which wait on the shader route.

## One routine, proved on the bench (2026-11-19, later the same day)

Majeric: "If you need the planet workshop, you've decided on the wrong solution" and "I should be able to place the model on any terrain
and have that portion of it dynamically conform." So the fitting is one routine in the game's own code, `GroundFit` (`Fit` for a mesh's
marked vertices, `Drop` for a whole piece), told what the ground is by whoever places the model: the Model Review's sample terrain, any
scene's colliders (the `GroundConform` component, which refits when its object moves), the world's fine ground (`LayoutEdges.FineGround`).
The bench is where it is seen: a model dragged across the terrain, and the game's own composed houses (`Composed/<Province> house`) with
their barrels, beds and pergolas. `LayoutEdges` uses the same calls for pieces (above) and, new, for a feature whose model carries marks
(a hero): that placing gets its own fitted copy of the model's meshes, kept under "<key> on its ground in <cell>/<number>".
Not covered: the long Garden Wall beside a house is one rigid piece and is not yet ground-standing; trial-town forms.
