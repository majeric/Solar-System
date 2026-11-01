# The deleted tests and how long each took

Written 2026-10-31, after all tests were deleted at Majeric's request (`e8272c1`; `461d43a` still has them). Nothing was
run to make this page: **measured** times come from the logs of past sessions, the rest are estimates.

- **Measured:** the median of every recorded run, with the worst in brackets where it differs.
- **Estimated:** no recorded time. Editor unit tests are given the median of the recorded unit tests in the same group.
- **Not counted in any figure:** setting up a run, which costs far more than most tests. Measured: 10-15 s reload after
  a compile, 9-13 s reload on entering play. The scripts add 30 s or more of fixed waits, and world load wasn't measured.
- A time of 600 s or 121 s in a worst column can be a run cut off by its time limit, not a real time.

## Physics tests (`PhysicsTests`, play mode): 30 tests

30 have recorded times, adding up to about 15.3 min by their medians. Slowest first.

| Test | Typical | Worst | Runs recorded |
|---|---|---|---|
| Ride the space elevator | 3.0 min | 3.5 min | 33 |
| Ride the train from Central Station to the next station | 2.3 min | 2.4 min | 55 |
| Dock through the airlock | 1.1 min | 1.3 min | 132 |
| Dock the shuttle through the airlock | 56 s | 59 s | 67 |
| Land on Tansyport Pad and park, the ladder out | 40 s | 48 s | 31 |
| Sit at and leave each station | 39 s | 50 s | 109 |
| Park across a seam of Humble Abode's collider tiles, and walk across one with no catch | 34 s | 58 s | 56 |
| Land on the Space Elevator Pad and park, the ladder out, and walk into the station | 32 s | 32 s | 46 |
| Land hard on a roof pad | 32 s | 47 s | 163 |
| Ride a monorail car | 29 s | 35 s | 125 |
| Walk up the shuttle's stair into its cabin | 25 s | 1.0 min | 48 |
| Against a wall the ship still turns; on the ground it doesn't | 21 s | 31 s | 33 |
| Walk out through the door and down the ladder, and climb back up | 20 s | 37 s | 180 |
| Stand on fine ground while its hole is cut and closed again | 19 s | 22 s | 32 |
| A jump off the ground leaves the shuttle steerable | 17 s | 42 s | 79 |
| A fall takes as long as the gravity says | 15 s | 32 s | 14 |
| The shuttle's wings carry it in air, not in vacuum | 15 s | 18 s | 48 |
| Park on Humble Abode's ground and the ladder comes out | 14 s | 45 s | 111 |
| Take off from the ground and the ship steers again | 14 s | 1.1 min | 93 |
| Leave the pilot's seat while travelling | 12 s | 22 s | 118 |
| Run the train along its whole line | 12 s | 10.0 min | 21 |
| Choose a train's destination at its cab | 12 s | 1.5 min | 6 |
| Sit at a station by looking at its chair | 12 s | 22 s | 62 |
| Leave the pilot's seat in orbit | 11 s | 20 s | 151 |
| Air slows a coasting ship over Humble Abode | 11 s | 20 s | 51 |
| Fly from the pilot's chair taken from outside its zone, and F stands up | 11 s | 12 s | 32 |
| Roll in the cabin in orbit | 9 s | 19 s | 68 |
| Stand still on a planet | 9 s | 20 s | 178 |
| Leave the pilot's seat parked on the pad | 7 s | 18 s | 179 |
| Stand still on the habitat's pad | 6 s | 14 s | 126 |

## Other play-mode tests with recorded times (`TrajectoryTests`, `NetworkTests`, `SurroundingsTests`): 36

| Test | Typical | Worst | Runs recorded |
|---|---|---|---|
| The autopilot flies a planned capture by Constant Companion | 2.0 min | 6.3 min | 30 |
| A low orbit round Humble Abode matches the prediction | 2.0 min | 2.0 min | 14 |
| The time warp drops for each burn and goes back up between them | 1.8 min | 1.8 min | 22 |
| The autopilot flies a planned burn after a time warp | 56 s | 1.0 min | 28 |
| Autopilot to the elevator dock holds in line with the airlock | 36 s | 36 s | 10 |
| The autopilot flies a planned prograde burn onto the planned orbit | 36 s | 52 s | 11 |
| The autopilot flies a planned retrograde and normal burn onto the planned orbit | 36 s | 51 s | 9 |
| Autopilot to the elevator dock holds off the pad | 35 s | 36 s | 28 |
| A planned burn matches the same burn on the real ship | 31 s | 2.0 min | 11 |
| A coast in deep space matches the prediction | 31 s | 31 s | 10 |
| A transfer from Humble Abode to Cyclops is planned, and its departure flown | 18 s | 26 s | 24 |
| Dock at the space elevator | 16 s | 36 s | 60 |
| Cross a seam of Humble Abode's collider tiles, sliding and walking, with no catch | 15 s | 15 s | 3 |
| Follow: a passenger stays aboard while the pilot flies hard over a bad network | 14 s | 14 s | 70 |
| Follow: a passtays aboard while the pilot flies hard over a bad network | 14 s | 14 s | 2 |
| Time warp on rails keeps the ship on its predicted orbit | 13 s | 1.5 min | 28 |
| Fly from the pilot's chair taken by looking, and F stands up | 13 s | 13 s | 6 |
| name | 12 s | 12 s | 36 |
| Walk out through the door and down the gangplank | 12 s | 32 s | 35 |
| Launch: the worlds start together | 10 s | 19 s | 20 |
| The navigation station keeps the prediction fresh, cheaply | 9 s | 9 s | 10 |
| Follow: the pilot goes quiet for 3 s and the passenger stays aboard | 8 s | 8 s | 60 |
| Voice: a bot's meow reaches the host as it was said | 5 s | 5 s | 14 |
| Seats: two players at one free seat at once, only one sits | 5 s | 5 s | 10 |
| Leave: a bot that goes leaves the room and the cabin | 4 s | 4 s | 20 |
| Crewmate: a bot's flashlight shines where it looks, and not from a seat | 4 s | 4 s | 16 |
| Lobby: bots join with names of their own | 3 s | 11 s | 32 |
| Lobby: launch waits for everyone to be ready | 2 s | 2 s | 20 |
| Crewmate: a bot at a station shows there | 2 s | 2 s | 34 |
| Door: two presses at once end the same everywhere | 2 s | 2 s | 20 |
| Lobby: one player to a role | 1 s | 6 s | 26 |
| Clock: the host's step count reaches everyone | 1 s | 1 s | 20 |
| Plan: the navigator's flight plan reaches everyone, on their own clocks | 1 s | 1 s | 15 |
| Lobby: a line reaches the board | 0 ms | 0 ms | 22 |
| Warp: the time warp stays off in a multiplayer game | 0 ms | 0 ms | 16 |
| Voice: the voice chat joins with the game | 0 ms | 0 ms | 10 |

## Editor unit tests, one row a file

A test with no record is counted at 20 ms, the median of all recorded unit tests.

### Game editor tests: 3 files, about 280 ms

| File | Tests | Measured | Whole file | Slowest recorded test |
|---|---|---:|---|---|
| GroundSpaceTests | 9 | 0 | 180 ms |  |
| ClimateRainfallTests | 4 | 0 | 80 ms |  |
| ShipPrefabTests | 1 | 0 | 20 ms |  |

### Geometry Nodes, game content: 41 files, about 4 s

| File | Tests | Measured | Whole file | Slowest recorded test |
|---|---|---:|---|---|
| GeometryShipTests | 34 | 0 | 680 ms |  |
| GeometryTownTests | 10 | 0 | 200 ms |  |
| GeometryEnvelopeTests | 9 | 0 | 180 ms |  |
| GeometryGameExamplesTests | 9 | 0 | 180 ms |  |
| GeometryBuildingFixesTests | 8 | 0 | 160 ms |  |
| GeometryRuinKindsTests | 8 | 0 | 160 ms |  |
| GeometryLandmarkTests | 7 | 0 | 140 ms |  |
| GeometryShipEngineTests | 7 | 0 | 140 ms |  |
| GeometryWildMapTests | 7 | 0 | 140 ms |  |
| GeometryBoundaryTests | 6 | 0 | 120 ms |  |
| GeometryCityContentTests | 6 | 0 | 120 ms |  |
| GeometryPlanetWildTests | 6 | 0 | 120 ms |  |
| GeometryTownStyleTests | 6 | 0 | 120 ms |  |
| GeometryTreeTests | 6 | 0 | 120 ms |  |
| GeometryBuildingTests | 5 | 0 | 100 ms |  |
| GeometryCivicTests | 5 | 0 | 100 ms |  |
| GeometryPlotsTests | 5 | 0 | 100 ms |  |
| GeometryVillageTests | 5 | 0 | 100 ms |  |
| GeometryBushTests | 4 | 0 | 80 ms |  |
| GeometryFoundationTests | 4 | 0 | 80 ms |  |
| GeometryFrontageTests | 4 | 0 | 80 ms |  |
| GeometryPropsTests | 4 | 0 | 80 ms |  |
| GeometryWaterTests | 4 | 0 | 80 ms |  |
| GeometryAlongWayTests | 3 | 0 | 60 ms |  |
| GeometryDoorsTests | 3 | 0 | 60 ms |  |
| GeometryHomesTests | 3 | 0 | 60 ms |  |
| GeometryKerrTests | 3 | 0 | 60 ms |  |
| GeometryRockGeologyTests | 3 | 0 | 60 ms |  |
| GeometryRoofTests | 3 | 0 | 60 ms |  |
| GeometryRuinsTests | 3 | 0 | 60 ms |  |
| GeometryAbandonedTests | 2 | 0 | 40 ms |  |
| GeometryEvaluationContextTests | 2 | 0 | 40 ms |  |
| GeometryIndustryTests | 2 | 0 | 40 ms |  |
| GeometryLandBorderTests | 2 | 0 | 40 ms |  |
| GeometrySphereDistanceTests | 2 | 0 | 40 ms |  |
| GeometryStairsTests | 2 | 0 | 40 ms |  |
| GeometryGrammarFormsTests | 1 | 0 | 20 ms |  |
| GeometryGroundingTests | 1 | 0 | 20 ms |  |
| GeometryHillTownTests | 1 | 0 | 20 ms |  |
| GeometryWalkableTests | 1 | 0 | 20 ms |  |
| HeliopauseNodesTests | 1 | 0 | 20 ms |  |

### Railway, tiles and crops: 7 files, about 920 ms

| File | Tests | Measured | Whole file | Slowest recorded test |
|---|---|---:|---|---|
| TileTests | 12 | 0 | 240 ms |  |
| RailTests | 10 | 0 | 200 ms |  |
| TrainTests | 7 | 0 | 140 ms |  |
| ProvinceFormsBTests | 6 | 0 | 120 ms |  |
| ProvinceFormsATests | 5 | 0 | 100 ms |  |
| CropGraphsTests | 4 | 0 | 80 ms |  |
| RailCrossingsTests | 2 | 0 | 40 ms |  |

### World layout: 30 files, about 3.4 min

| File | Tests | Measured | Whole file | Slowest recorded test |
|---|---|---:|---|---|
| ClaimRulesTests | 5 | 5 | 2.1 min | 2.1 min: NoRiverPlantStandsWhereTheRulesKeepItOff |
| TunnelTests | 7 | 6 | 20 s | 22 s: NoGroundComesDownIntoABore |
| WorldHeightsTests | 11 | 11 | 9 s | 8 s: CornersAreJitteredWithinThePerturbStrength |
| WorldCellsTests | 10 | 10 | 7 s | 2 s: CellsAreRepeatable |
| WorldGroundEditsTests | 12 | 8 | 6 s | 3 s: ClaimsHoldTheEarthworks |
| TileWorldTests | 8 | 8 | 6 s | 4 s: EveryWayEndsAtASocketOrAJoin |
| WorldCorridorsTests | 7 | 7 | 5 s | 8 s: RailwaysKeepToTheirRoutes |
| WorldStreetsTests | 7 | 6 | 5 s | 4 s: PlotsKeepOffThePaths |
| WaySeamsTests | 5 | 5 | 5 s | 3 s: JunctionPatchesHoldTheirWaysEnds |
| WorldLanesTests | 6 | 6 | 3 s | 4 s: EveryEdgeOnce |
| RailAlignmentTests | 11 | 11 | 3 s | 1 s: EveryStationStandsByItsGround |
| WorldShoreTests | 6 | 6 | 2 s | 1 s: LandNeverBordersTheSea |
| WorldTrianglesTests | 9 | 9 | 2 s | 1 s: JitteredGridIsFoundInAFewSteps |
| WorldLakesTests | 3 | 3 | 1 s | 1 s: LakesLieUnderTheirWater |
| WorldHeightMapTests | 3 | 3 | 1 s | 1 s: MapPixelsAreTheQuery |
| WorldClimateTests | 5 | 5 | 1 s | 3 s: CellsAreTheGamesClimate |
| WorldClaimsTests | 5 | 5 | 730 ms | 1 s: RiversAndRailwaysAreClaimed |
| WorldRiversTests | 6 | 6 | 685 ms | 564 ms: EveryLandCellDrainsToTheSea |
| WorldCoverTests | 4 | 4 | 648 ms | 933 ms: CoverOnlyOnWoodsWildAndRock |
| WorldSettlementsTests | 7 | 7 | 602 ms | 559 ms: EveryProvinceHasItsPlaces |
| CellPackTests | 6 | 6 | 375 ms | 534 ms: LanesMeetAtJunctions |
| WorldRoutesTests | 7 | 7 | 314 ms | 383 ms: EveryCityAndTownIsOnOneNetwork |
| WorldLandUseTests | 5 | 5 | 291 ms | 192 ms: FixedUsesAreKept |
| WorldRegionsTests | 6 | 6 | 237 ms | 166 ms: AsManyRegionsAsAsked |
| WorldSpecialPlacesTests | 5 | 5 | 96 ms | 125 ms: EverySettlementHasItsHero |
| JunctionsTests | 7 | 7 | 25 ms | 20 ms: CloseJunctionsBecomeOne |
| WayJoinsTests | 10 | 9 | 20 ms | 9 s: NothingStandsInALake |
| WoodStandsTests | 1 | 0 | 20 ms |  |
| SocketSettingsTests | 1 | 1 | 1 ms | 5 ms: SocketsMatchTheWays |
| LayoutTests | 0 | 0 | 0 ms |  |

### Geometry Nodes, the engine: 37 files, about 4 s

| File | Tests | Measured | Whole file | Slowest recorded test |
|---|---|---:|---|---|
| GeometryNodesTests | 17 | 0 | 340 ms |  |
| GeometryBlenderPortTests | 13 | 0 | 260 ms |  |
| GeometryCurveEditTests | 13 | 0 | 260 ms |  |
| GeometryColliderTests | 11 | 0 | 220 ms |  |
| GeometryRegionTests | 11 | 0 | 220 ms |  |
| GeometryWorldTests | 11 | 0 | 220 ms |  |
| GeometryZoneTests | 11 | 0 | 220 ms |  |
| GeometryDebugViewTests | 10 | 0 | 200 ms |  |
| GeometryTreeTests | 10 | 0 | 200 ms |  |
| GeometryModellingTests | 8 | 0 | 160 ms |  |
| GeometryLodTests | 7 | 0 | 140 ms |  |
| GeometryOutputTests | 7 | 0 | 140 ms |  |
| GeometryCurveIntersectionsTests | 5 | 0 | 100 ms |  |
| GeometryEngineTests | 5 | 0 | 100 ms |  |
| GeometryFixesTests | 5 | 0 | 100 ms |  |
| GeometryGroupCacheTests | 5 | 0 | 100 ms |  |
| GeometryBakeTests | 4 | 0 | 80 ms |  |
| GeometryInsertionTests | 4 | 0 | 80 ms |  |
| GeometryPartTests | 4 | 0 | 80 ms |  |
| GeometrySceneTimeTests | 4 | 0 | 80 ms |  |
| GeometryClipboardTests | 3 | 0 | 60 ms |  |
| GeometryDebugViewNestedTests | 3 | 0 | 60 ms |  |
| GeometryInstancingTests | 3 | 0 | 60 ms |  |
| GeometryProvenanceTests | 3 | 0 | 60 ms |  |
| GeometryContextTests | 2 | 0 | 40 ms |  |
| GeometryExamplesTests | 2 | 0 | 40 ms |  |
| GeometryGroupingTests | 2 | 0 | 40 ms |  |
| GeometryNewGraphTests | 2 | 0 | 40 ms |  |
| GeometryRegistryTests | 2 | 0 | 40 ms |  |
| GeometryTerrainTests | 2 | 0 | 40 ms |  |
| GeometryGardenCityTests | 1 | 0 | 20 ms |  |
| GeometryJoinTests | 1 | 0 | 20 ms |  |
| GeometryMainThreadTests | 1 | 0 | 20 ms |  |
| GeometryRealizeTests | 1 | 0 | 20 ms |  |
| GeometryReferenceTests | 1 | 0 | 20 ms |  |
| GeometryLayoutTests | 0 | 0 | 0 ms |  |
| UndoTests | 0 | 0 | 0 ms |  |
