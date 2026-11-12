# Intersections: what is really in the code (audit of 2026-11-12)

A read-only audit, made from the code, not from the docs' or the commits' claims. Nothing was run in the editor, so
**"built" means the code that does it exists and is wired in, not that it was baked or seen in play** (most commits
say "not seen"; the baked files are out of git, so what the current bake holds is **not established**). Decisions are
Majeric's, from `docs/intersections.md` "Decided by Majeric"; pieces are from `docs/intersections-kit.md` section 3.

Status words: **built** (code makes it and it is wired in), **partly**, **counted only** (a report counts it, nothing
builds it), **not built**. Paths are under `Assets/Scripts/Game/`.

## 1. Decisions

| # | Decision (Majeric, 2026-11-11 unless noted) | Status | Evidence | What is missing |
|---|---|---|---|---|
| 0 | Fixed real cells (6513, 3005, 8457) are the test places; stations and bakes stay put (2026-11-12) | process, not a build | `Layout/Editor/WorldCorridorsBaker.cs:222` (`StationSpot`, still searching for a spot) | A rule for people, not code. Nothing freezes `StationSpot`; it re-decides at each bake from the railways step |
| 1 | Town water front is a low stone edge (0.8 m over water, walk on top) | **not built** | no match for stone edge, water front, quay, revetment in `Layout`, `GeometryNodes/Nodes/World`, `Nodes/Tiles`, `Editor/World` | The whole piece (kit 2, 3) and its rule for towns |
| 2 | A town's spring is a built basin and spout | **not built** | `Layout/LayoutRivers.cs:712-735` only scatters boulders and pebbles at every `ClaimKind.Spring` | Town basin and spout variant; the setting test |
| 3 | A lake's outlet is a stone sill, also where the shore path crosses | **not built** | grep for sill, outlet: only `LayoutRivers.cs:1295-1317` (`OutletDrop`, river start level) | Sill piece, shore-path crossing |
| 4 | Culvert opening is a stone arch, low headwall at the foot of the bank, turf above | **built** | `Layout/LayoutEdges.RiverCrossings.cs:156-197,225-260` (`BankFaceAt`); `GeometryNodes/Nodes/World/BankFaceKit.cs:21-60`, `Editor/World/BankFaceGraphs.cs` | Seen only in photographs of 2026-11-12; the to-do lists faults at 8457 and 3005 |
| 5 | Favour viaducts over banks; never a pier in a way | **built** | `Layout/WorldRoutes.cs:106,559` (`ViaductFrom = 6`); `Layout/RailPierSpots.cs:16-30`; `Layout/LayoutEdges.Piers.cs` | Piers are pooled objects, not batched tiles (commit `e9125718`) |
| 6 | Two tunnels under 120 m apart are one | **built** | `Layout/WorldTunnels.cs:46,166-169` (`ShortestGap = 120`) | The old baked railway is out of step until a rebake: not established whether rebaked |
| 7 | Bores and portals house more than one track | **partly** | Portal: `Layout/WorldTunnels.cs:95-98,343-380,435` (`Paired`, `DoubleMost` 9.2, `TwinMost` 20); `Layout/LayoutEdges.cs:2780-2790,2846`; `Editor/World/RailGraphs.Tunnels.cs:48-60` | Only the **Hill portal** takes `Apart`/`Twin` (template name is "Rail Hill Portal ..."). Mountain, Shore, Glass portals and the bore's own width: not established |
| 8 | No verge drawn along a river walk (and none on paths or tiles) | **built** | `GeometryNodes/Nodes/Tiles/PathStyle.cs:37` (`DrawsEdge => Kerbed`), `Tiles/Socket.cs:141`, `TileNodes.cs:183-188` | A street's kerb stays, as decided |
| 9a | Low railway, over 0.9 m: walk lowered 0.3 m, 2.4 m headroom (Passage) | **built** | `BankFaceKit.cs:114-128` (`Passage`: `Lowered = 0.3`, `LoweredHeadroom = 2.4`, `over > 0.9f`); `LayoutEdges.RiverCrossings.cs:377-415`; `Layout/WorldStreets.cs:511-615` (`ToPassages`, `NearPassage`) | Only at a **stream's Bank Face with a river walk arriving**; no other way under a railway (C3, C13, X9) |
| 9b | ...and the line lifted part way to meet it | **counted only** | `Layout/Editor/MeetingsReport.cs:223-229,389` (variant "line lifted to 3.0 m over the walk"); the Passage's own comment says "the line is never lifted here: that is the plan's" (`BankFaceKit.cs:112`). `Layout/RailAlignment.cs:108,1791` lifts only to bed + 4.5 for the arch | Nothing lifts a line for a walk |
| 9c | ...under 0.9 m: stone steps over the line | **counted only** | `MeetingsReport.cs:389` ("e Stone Steps over the line"); no steps piece exists (`Town/Stairs` node exists, used by the station and a settlement graph only) | Bank Steps piece, the gates at the top, the walk's routing over the line |
| 10 | A walk at a street's bridge joins the street at a T and crosses on the level | **partly** | `Layout/WorldStreets.cs:636-700` (`Cross`: a river walk crossing a town way is split there and joined by a patch or tile; a walk cut back by a bridge's claim ends at the way, ~793) | Nothing is specific to a bridge, and no T-with-crossing piece; level crossing of the street by the walk is not established |
| 11 | A lane over the railway on approach banks only if it joins settlements, else a turning place | **partly** | `Layout/WorldLanes.cs:502` (over-bridge chosen by track depth only: `offset <= -BridgeFrom`); `Layout/Editor/CellPackBaker.cs:333-360` (`Refused` when not square or no ground); `LayoutEdges.cs:985` | No settlement test anywhere; "approach banks" not established. A refused crossing stops the lane short and the ends picker may give it a head: not established that it always does |
| 12 | Timber post-and-rail fence with a hedge along all open line, gates at crossings | **not built** | no lineside fence in `Layout`, `Editor/World/RailGraphs*.cs` (the "fence" hits are `EdgeKind.Fence`, the field boundaries) | The piece (kit 40), its placement along the line, gates in it |
| 13 | Threshold 20 where a lane's earth meets a street's paving | **not built** | grep "Threshold": no piece in `Tiles/TileKit.cs` or `Editor/World/RailGraphs.Tiles.cs` | The tile, its pick at a lane-street join |
| 14 | Short stubs removed (30 m lane, 15 m town); every way that still ends gets a designed end | **built** | `Layout/Editor/TilePicker.cs:104-107,1253-1310` (`StubRule` on by default); ends `GeometryNodes/Nodes/Tiles/TileKit.cs:172-178,214-228` (turning head plain/gated/river, walk landing plain/river/view); picked `TilePicker.cs:729-819` | The "dry run first, show Majeric the count" step was `StubsReport`; whether the current bake has the rule: not established. Walk landing 12 View and River variants are the only path ends |
| 15 | Viaduct from 6 m (the bank becomes a viaduct) | **built** | `Layout/WorldRoutes.cs:106`; `WorldGroundEdits.cs:202` | Same as 6 |
| 16 | At a stream the line is lifted to ~4.5 m over the bed, a flatter segmental arch | **built** | `Layout/RailAlignment.cs:108,1782-1791` (`OverCulvert = 4.5`); `BankFaceKit.cs:40-60` (`StandardOver 4.5`, `LowLeast 2.4`, `StreamSpringing`) | Low Arch (no lift: by a station or turnout) exists in the builder; `MeetingsReport` counts the rest |
| 17 | Bridges in the province's stone | **built** | `GeometryNodes/Nodes/World/BridgeKit.cs`, `Layout/LayoutEdges.Piers.cs:51,157`, `LayoutEdges.RiverCrossings.cs:188` (`PathStyle.Stone(province)`); commit `de4665cf` | The tied arch's steel stays white |
| 18 | Stations need a design: external edges stepped, ramps that never hang off a slope, on the ground where possible | **partly** | `GeometryNodes/Editor/World/RailGraphs.Stations.cs:50-76` (Plinth, Stepped Edge, Stair Flights sized by the ground's fall, Forecourt); `Layout/MeetingGrounds.cs:98-260` (`StationSite.Grounds`, graded slope 1 in 3) | By the commit's own account (`b5a4c70c`) 6 of 42 stations still had water in reach and 16 stood over 3 m off the land. Rough: one size per settlement, one platform face |
| 19 | Stations get integrated landing pads | **built** | `Rail Station` graph `Part(b, "Pad", StationPad)` `RailGraphs.Stations.cs:76,321`; listed `World/Build/Rail/RailNetwork.cs:266-267` (`LandingPads.Stations`) | Placed by the railway's own builder, not the planner |
| 20 | The station comes off the space elevator | **built** | `WorldCorridorsBaker.cs` no longer mentions the elevator; commit `b890dd05` removed the special cases | Needs the rebake (baked state not established) |
| 21 | Accents match their surroundings; no verges on paths or tiles | **built** | `PathStyle.cs:37`, `Socket.cs:141`; commit `de4665cf` | (same as 8) |
| 22 | Shops in a town viaduct's arches | **built** | `Layout/LayoutEdges.Piers.cs:254-266,273` (rules: in a settlement, not over water or a way, ground falls under 0.8 m between piers, springing 2.4 to 4.5 m, two arches in three); `ViaductKit.cs:27-56,173-262` | Streets and walks under the spans "set to the street grid": the arch span is set from what passes under, not the street grid; not established that towns' grids align to spans |
| 23 | Stair piece and stepped junction for paths at steep junctions | **not built** | `TilePicker.cs:694-745` refuses a tile as "too steep"; no stair tile in `TileKit.cs:142-178` | Stair piece, stepped junction tile |
| 24 | Confluence prow and terrace only in a settlement's core | **not built** | grep prow: none; `LayoutRivers.cs:89-91` (`ShapeConfluences = false`, even the plain confluence water shaping is off) | The Confluence Point piece (kit 4) |
| 25 | Left-over strip is mown ground, hedge or wall moved to the claim's edge | **not built** | no match for mown, leftover in `Layout` (`WoodRecipes.cs:26` is an unrelated glade) | Strip detection, the hedge move |
| 26 | Stepped means built steps on a smooth slope, terraced ground last | **partly** | Stations only: `RailGraphs.Stations.cs:50-54,204-211` (`StairFlight`); `Town/Stairs` node (`Nodes/Town/StairsNode.cs`) | Junctions, bridges' approaches, anything else |
| 27 | The station is Concept 2, the Pad Bridge | **built** | `RailGraphs.Stations.cs:52-76`; asset `Assets/GeometryNodes/World/Rail/Rail Station.asset` named at `World/Build/Rail/RailNetwork.cs:25`, `World/Build/WorldGraphs.cs:67` | Not seen in the game per commit `32636a2d`; see 18 |
| 28 | The culvert's kind is recorded in the cell plan | **not built** | `Layout/LayoutEdges.RiverCrossings.cs:154-168,319-339`: the builder finds each crossing again by geometry with its own thresholds (`CulvertOver`, `TroughUnder`); `docs/world-plan.md:656` says the same | The plan has no crossing record: the line builder re-decides |

Counts (rows 1 to 28, with 9a, 9b and 9c counted separately: 30 rows; row 0 is process and not counted): **built 14**
(4, 5, 6, 8, 9a, 14, 15, 16, 17, 19, 20, 21, 22, 27), **partly 5** (7, 10, 11, 18, 26), **counted only 2** (9b, 9c),
**not built 9** (1, 2, 3, 12, 13, 23, 24, 25, 28).

## 2. The kit (40 pieces)

Who places: **L** = the line's own builder (`Layout.LayoutEdges*`), **T** = `Editor/TilePicker` (a separate pass,
tiles for junctions, ends and crossings), **R** = the railway's builder (`World/Build/Rail`), **G** = ground edits
(`WorldGroundEdits`), **none**.

| # | Piece | Status | Made by (node / graph / builder) | Placed by | Note |
|---|---|---|---|---|---|
| 1 | Grass Bank (profile) | partly | ground edits cut a bank by `ClaimSettings.RiverBank` (`Layout/Editor/CellPackBaker.cs:91`, `WorldGroundEdits.cs`) | G | The 1 in 2 / 4 m / stone toe profile is not established |
| 2 | Stone Edge (Walk Edge, Revetment, Tiered) | not built | none | none | |
| 3 | Shore Edge (Open, Marsh, Wooded, Beach, Cliff Top, Town Front) | not built | none (shore classes exist in the plan, `WorldShore`, not as edge profiles: not established) | none | |
| 4 | Confluence Point | not built | none; `LayoutRivers.cs:91` `ShapeConfluences = false` | none | |
| 5 | Riffle Step (Riffle, Cascade, Waterfall) | partly | boulders on steep stretches and a gravel bar `LayoutRivers.cs:15`; Waterfall graph `GeometryNodes/Editor/WaterGraphs.cs` | L (rivers) | Not as the kit's stepped set stones; kit sizes not established |
| 6 | Spring Head | partly | Boulder variant only `LayoutRivers.cs:712-735` | L (rivers) | No Woodland or Town variant |
| 7 | Lake Inlet | not built | none | none | |
| 8 | Lake Sill | not built | none | none | |
| 9 | Sea Mouth | not built | none | none | |
| 10 | Bank Face (1, 2, N tracks; skew to 45) | built | `Nodes/World/BankFaceKit.cs`, `Editor/World/BankFaceGraphs.cs`; `LayoutEdges.RiverCrossings.cs:225` | L | Skew clamped (`SteepestSkew`); 2 or N tracks not established |
| 11 | Stream Arch (Standard, Low) | built | in `BankFaceKit.cs` (`Opening`, `StreamSpringing`); label ", Low Arch" at `RiverCrossings.cs:258` | L | |
| 12 | Passage (opening) | partly | `BankFaceKit.cs:114-128`, `BankFaceGraphs.cs:41-50` | L, walks by `WorldStreets.ToPassages` | Riverside walks at a Bank Face only; lane, street and path under a line (C3, C13, X9) and the country-lamp rule not established |
| 13 | Viaduct (Stone Arch, piers and deck) | built | `Nodes/World/ViaductKit.cs`, `Editor/World/RailGraphs.cs:63-73`; `LayoutEdges.Piers.cs`; `RailPierSpots.cs` | L | Pooled objects, not batched (commit `e9125718`); over a short run of points still no piers |
| 14 | Rail Bridge (short span, girder, Flyover) | partly | girder bridge `Layout/LayoutEdges.RailBridges.cs` (under 15 m, `RailBridgeHighest`); `BridgeKit.cs` `GirderSpan` | L | No Flyover (rail over rail); skew not established |
| 15 | Land Span | not built | only named in `MeetingsReport` | none | |
| 16 | Stream Trough | built | `RiverCrossings.cs:204-216` (`Trough`, "Rail Block" tiles) | L | |
| 17 | Portal (Hill, Shore, Town; Single, Double, Twin; crossable cover) | partly | `Editor/World/RailGraphs.cs:75-78` (Hill, Mountain, Shore, Glass), `RailGraphs.Tunnels.cs`; Double and Twin on Hill only | L | No Town variant, no crossable cover |
| 18 | Covered Way | not built | none | none | |
| 19 | Twin Portal Cut | not built | none | none | |
| 20 | Causeway | not built | none (the "causeway" hits are the ford's stone, `RailGraphs.Tiles.cs:295`) | none | |
| 21 | Turnout Bed (single, Ladder, Throat, Junction) | partly | `Editor/World/RailGraphs.Turnouts.cs:36-72`; the keep-off claim `MeetingGrounds.cs:31-36,355-360`, held back by `RailAlignment.TurnoutHold` (`RailAlignment.cs:802`) | L, R | The keep-off is `TurnoutLength` + a strip; "+20 m to any structure, + `PortalReach` to a portal" not established; Ladder and Throat variants not established |
| 22 | Station | partly | `Editor/World/RailGraphs.Stations.cs` (Pad Bridge); ground `MeetingGrounds.cs:98-260` | R (`World/Build/Rail/RailNetwork.cs`), spot by `WorldCorridorsBaker.cs:222` | No Passage or footbridge place at a platform end; "no crossing of water" not guaranteed (6 of 42) |
| 23 | Level Crossing (lane, street, path arms; 1 or 2 tracks; skew) | built | tile `TileKit.LevelCrossing` (`Tiles/TileKit.cs:145`), graph "Rail Level Crossing" (`RailGraphs.cs:83`); asks `CellPackBaker.cs:368` | T | Gate in the fence: no fence |
| 24 | Stone Steps (Water Steps, Bank Steps) | not built | `Town/Stairs` node exists (`Nodes/Town/StairsNode.cs`), no kit piece | none | |
| 25 | Rail Footbridge | not built | the station's deck stair is its own | none | |
| 26 | Ford | built | `TileKit.Ford` (`TileKit.cs:158`), `RailGraphs.Tiles.cs:301` | T | |
| 27 | Way Bridge | partly | "Lane Bridge" graph (`RailGraphs.cs:82`), `BridgeKit.cs`; `World/Bridges/Bridge` (`LayoutEdges.cs:354`); over a railway `WorldLanes.cs:502` | T, L | Stone arch and girder built; path-only Clapper and Timber, piers-and-deck for rivers: not established |
| 28 | Turning Head 20 (plain, gated, River) | built | `TileKit.cs:147,174-175` | T | |
| 29 | Walk Landing 12 (Plain, River, View) | built | `TileKit.cs:176-178` | T | |
| 30 | Slipway | not built | none | none | |
| 31 | Jetty | partly | a Jetty exists in the landscape's `WaterGraphs.cs`/`LandscapeGraphs.cs` | none in `Layout` (no placement) | Not placed in the world by any generator I found |
| 32 | Arrival Mouth | not built | none | none | |
| 33 | Threshold 20 | not built | none | none | |
| 34 | Join tiles + Sloped plate | partly | `TileKit.cs:142-152` (T 20/40, Y, crossroads) | T | No Sloped plate mode (too steep = refused, `TilePicker.cs:705`) |
| 35 | Long Junction 20xL | not built | none | none | |
| 36 | Field Gate | partly | graph in `GeometryNodes/Editor/BoundaryGraphs.cs`; the gated turning head carries one (`TileKit.cs:204`) | T | No placement in boundaries |
| 37 | Path Gate | not built | none | none | |
| 38 | Boundary End | not built | none | none | |
| 39 | Boundary Corner | not built | none | none | |
| 40 | Lineside Fence | not built | none | none | |

Counts: **built 8** (10, 11, 13, 16, 23, 26, 28, 29), **partly 12** (1, 5, 6, 12, 14, 17, 21, 22, 27, 31, 34, 36),
**not built 20**. None of the kit is "counted only" as a piece, but Land Span (15) is only named in a report.

## 3. The generator

**What exists** (`Layout/`):

- `MeetingGrounds.cs`: one in-memory set of grounds (a strip a to b with a radius, or a disc), bucketed in 200 m cells.
  `From` (`:331`) holds the stations' whole ground, every `Bridge`, `GradeCrossing`, `Confluence`, `Junction`,
  `LaneCrossing` and `RailPortal` claim as a disc (`IsMeeting`, `:324`), and every turnout (`MeetingGround.Turnout`).
  `Reserve` (`:414`) is the one question: free, then held; else refused. Nothing but reservation.
- Who asks: town ways at a crossing of a river or railway (`WorldStreets.Asked`, `WorldStreets.cs:420-508`, `Reserve` at
  `:470`; a river walk never asks at a river and a way beside a Passage stops short, `:469`); lanes
  (`CellPackBaker.cs:249,368`, a refusal makes `LaneCrossing.Refused`, the lane stops short); turnouts at the railway
  stage (`RailAlignment.TurnoutHold`, `RailAlignment.cs:802`: slides a turnout along its line until its ground clears the
  rivers); portals pair side by side (`WorldTunnels.Paired`, `WorldTunnels.cs:362`, used by claims, ground edits and the
  cell plans alike).
- `Editor/MeetingsReport.cs` (`Write`, `DryRun`, `DryRunRailway`, `Variants`) counts stacked meetings and which kit piece
  each railway crossing of water *would* get, from the baked plans. It builds nothing.
- `LayoutEdges.BankFaceSites` (`LayoutEdges.RiverCrossings.cs:319`) lists the Bank Faces a plan will build, by the same
  rules the builder uses, so ground edits and rivers can open the ground for them. That is a second copy of the
  decision, not a record.
- `TilePicker` (`Layout/Editor/TilePicker.cs`) is the nearest thing to a separate picker: it chooses join tiles, level
  crossings, fords, lane bridges, turning heads and walk landings, applies the stub rule, and writes tiles and way gaps
  into the plans. It covers lanes, streets and paths; it knows nothing of railways' own meetings.

**Which meetings hold ground:** railway-over-river bridge (disc of at least `RailOverRiver`), grade crossing, confluence,
junction, lane crossing, portal, turnout, station, town-way crossings. **Which do not:** a Bank Face's passages
(only a 30 m keep-off, `WorldStreets.cs:591`), river walks at rivers, viaduct piers (a separate rule,
`RailPierSpots`, via claim rules), tunnels beyond their portal, ends and landings, anything in the water, boundary or
junction families.

**Still chosen and shaped by each line's own builder:** Bank Face versus trough versus bridge versus viaduct
(`LayoutEdges.RiverCrossings.cs:154-168`, `RailBridges.cs`, `Piers.cs`; each with its own thresholds); portal variant and
width (`LayoutEdges.cs:2780`); station placement and form (`WorldCorridorsBaker.StationSpot`, `RailNetwork`); the
Passage's floor and the walk's arrival (`WorldStreets.ToPassages` guessing from ground-edit marks, `WorldStreets.cs:511-615`).

**Shortest honest description of what is missing:** there is a reservation system and several special-case pickers, but
not "a separate generator responsible for intersections that informs the path generators": no meeting record (kind, piece,
footprint, sockets) is ever written to the plan, so every line builder still decides its own piece at build time from
geometry.

### Top five gaps

1. **No meeting record in the plan.** The plan types a crossing (`RailAlignment.Typed`) and the builder ignores it and
   re-derives by geometry (`docs/world-plan.md:656`, `LayoutEdges.RiverCrossings.cs:154-168`; `BankFaceSites` is a second
   copy). Kit rule 2 and the sockets (kit section 5) have nowhere to live.
2. **Reservation is not composition.** `MeetingGrounds` refuses overlap; it never merges, aligns or orders (kit section 6,
   rules 1 to 5). A refusal means the asking way "stops short", not that a designed piece takes over. Its state is rebuilt per
   bake step and not saved.
3. **Ways are told "no", not "arrive here".** Nothing gives a way a socket (point, direction, level, width, approach length);
   a river walk reaching a Passage is a special case guessed from ground marks (`WorldStreets.ToPassages`). The low-line
   rule's lift, the stone steps and the T at a bridge have no home.
4. **Whole families have no piece:** water (stone edge, shore, confluence, sill, spring town basin, inlet), boundaries
   (lineside fence, gates, ends, corners), threshold, arrival mouth, stone steps, sloped plate, slipway, covered way,
   causeway, flyover (20 of 40 kit pieces).
5. **Rules sit in three places with their own thresholds and are unproven in the bake.** The half-a-person rule is
   in `BankFaceKit.Passage` (builder), `MeetingsReport.Variants` (report) and `RailAlignment` (lift 4.5 only); the line is
   never lifted for a walk. Most of the above is "not seen in play" and the baked data is out of git, so what the current
   bake holds is not established.
