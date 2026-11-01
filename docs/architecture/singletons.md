# Singletons and global state: the inventory

Counted on 2026-10-29 in `Assets/Scripts` (not `Retired/`, not `Packages/`, not the bundled Triangle library). Other
agents were editing many of these files at the time (the FindObject sweep, the Retired move, the HUD work), so the
numbers drift; the shape doesn't. "Files" and "refs" count other files that read the thing, and the uses in them.

## The headline numbers

| What | Count |
|---|---|
| Public static `Instance` (or `Current`, `Active`, `Main`) singletons | 24 |
| Hidden ones (private static `_instance`, `_primary`, `_main`) | 5 (NBodySimulation, DebugOverlay, GameConsole, CameraSplit, Ship) |
| Derived "current" look-ups that search or forward | 4 (`SceneOptions.Current`, `ShipDocking.Instance`, `Trajectory.Current`, `Interactable.Aimed`) |
| Public static mutable fields and properties (flags, tuning, reports) | about 150 |
| Private static mutable fields (caches, loaded data, counters) | about 240 |
| Static events (`Lobby.Changed`, `NavPlan.Changed`, `CatRescue.CatRescued` and others) | 13 |
| Static delegate hooks between assemblies (`PlanetGround.Find`, `GroupResultCache.GraphPrint` and others) | 13 |
| `FindObject*` / `GameObject.Find` calls | 305 |
| ... of which find the planets (`FindObjectsByType<CelestialBody>`) | 87, in 58 files |
| ... of which find the astronaut (`PlayerController`) | 45 |
| `[RuntimeInitializeOnLoadMethod]` hooks (most reset statics for the next play) | 75 |

So Majeric's "30 singletons" is right: 24 public, 5 hidden, plus the derived ones.

## Play mode and statics

`ProjectSettings/EditorSettings.asset` has `m_EnterPlayModeOptionsEnabled: 1` and `m_EnterPlayModeOptions: 0`
(changed on 28 October in the performance commit). Options 0 means "reload the domain and the scene", so today every
static is wiped each time play starts, as in a default project. But the to-do list records runs with domain reload
**off** (4 and 8 October: the network bots' transport survived into the next run), and the 75 reset hooks were
written for that. With domain reload off (Unity's fast "enter play mode" setting), a static keeps its value from the
last play, and an `Instance` can point at a destroyed object, unless something resets it at
`SubsystemRegistration`. Edit mode has the same problem today: an `Instance` set in play is still set after you stop,
until the next compile.

## The singletons

Lifetime: **scene** = lives in the game scene and dies with it; **process** = survives scene loads
(`DontDestroyOnLoad`), one per running copy of the game; **per body / per ship** = one per planet or ship, a singleton
only because there is one of them today.

"By nature" means the game really has exactly one; "by convenience" means the static is there so other code needn't
find it.

| Singleton | Lifetime | Readers (files / refs) | Main readers | Nature |
|---|---|---|---|---|
| `NBodySimulation` (private; `Bodies`, `Running`, `StepOnRails`, `Add`) | scene | 47 / 46 for `Bodies` | Hud, TimeWarp, Trajectory predictor, the layout grounds, NavTarget, SpinHabitat, CrewClock | **By nature**: one simulation of one solar system |
| `Ship.Main` (searches when stale) | scene | 30 / 43 | TimeWarp, Frontend, NavHologram, Crew*, WildScatter, tests | By nature per world: one crew ship. Ship already keeps a list (`Ships`) filled in OnEnable |
| `Ship.Flown`, `Ship.LastFlown` | scene | 6 / 11 | Hud, NavBall, predictor | Derived state of the player, not a singleton |
| `TimeWarp` (+ `OnRails`, `Achieved`, `Blocked`, `Factor`) | scene, added to the ship | 1 / 1, but `OnRails` 8 / 16 | NBodySimulation, Ship, PlanetRotation, SpinHabitat, Hud | **By nature**: one game clock rate |
| `GameClock` (static class, `Skipped`) | play session | 11 / 38 | NavPlan, autopilot, predictor | **By nature**: one game time |
| `Lobby` (+ 6 static events) | process | 5 / 34 | Frontend, TimeWarp, NetworkTests | **By nature**: one Steam lobby per process |
| `SteamSession` (`Ready`, `Problem`) | process | few | Lobby | **By nature** |
| `CrewVoice` | process | 0 | itself | By nature (one microphone) |
| `CrewClock` (`Step`, `HostStep`, `Divergence`, `Slew`) | play session | few | Crew* | By nature per session |
| `Frontend` (+ `QuickStartSuppressed`, `StagedGeneration`) | process | 4 / 10 | GameAudio, GameSounds, MusicDirector | By nature: one menu |
| `GameSettings` (static properties over PlayerPrefs) | process | many | menus, audio | By nature: settings. Fine as is |
| `GameAudio` (+ `Helmet`) | process | 0 | itself | By nature |
| `Hud` | scene | 5 / 9 | Ship, NavBall, Frontend, OrbitTeleport | By nature per local player |
| `GameOverlay` | scene | 1 / 4 | | By nature per local player |
| `DebugOverlay`, `GameConsole` (private) | process | 0 | themselves | By nature (debug) |
| `CameraSplit` (`Active`, `FarDistance`, private `_primary`) | scene | 4 / 5 | StarDome, BinaryStar | By nature per camera rig |
| `SceneOptions.Current` (searches every call) | scene | 3 / 3 | AsteroidBelt, FairWeatherReview | By nature: the scene's options |
| `WorldStreamer` | per body (Humble Abode) | 9 / 30 | the other streamers, WorldCheck, TestSites, PerfSurvey | **By convenience**: one per planet, added by an installer |
| `CountrysideStreamer` (+ `Focus`, `Enabled` and 4 switches) | per body | 4 / 31 | WorldCheck, CountrysideViews, PerfSurvey | By convenience (per planet) |
| `RailNetwork` | per body | 4 / 14 | WorldCheck, PhysicsTests | By convenience (per planet) |
| `WaterStreamer`, `AncientSiteStreamer` | per body | 1-2 / 4-6 | WorldCheck, SiteViews | By convenience (per planet) |
| `LayoutCellGround` | per body | 2 / 4 | | By convenience (per planet) |
| `WildScatter` | per body | 8 / 27 | every other streamer (to clear its trees) | By convenience; an old system kept on until the countryside covers the ground (`OldSystems`) |
| `SettlementStreamer`, `RuinStreamer`, `PilotTown`, `LandmarkBuilder` | per body | 0-2 | | Old systems, off by default (`OldSystems`, `Enabled = false`); likely candidates for `Retired/` |
| `SpaceElevator` | per body | 6 / 20 | TestSites, PhysicsTests, GameSetUp, NavTarget | By convenience: one elevator today, a planet could have more |
| `AsteroidBelt` (+ `SimTime`, `RenderTime`) | scene | 2 / 2 | | By nature: one belt |
| `ShipCabin` | per ship | 3 / 3 | | By convenience: the crew ship's cabin |
| `ShipDocking.Instance` (forwards to `Ship.Flown`) | per ship | 3 / 7 | | Derived, already "owned" by the ship |
| `NavHologram` | per ship | 0 | | By convenience |
| `Trajectory.Current` (TrajectoryPredictor) | scene | 5 / 7 | Hud, autopilot, NavHologram | Derived: the latest prediction for the flown ship |
| `NavPlan` (static class: `Engaged`, `Until`, `InProgress`, `Remaining`, `Version`, `Changed`) | scene | 8 / 15 | Ship, Hud, TimeWarp, autopilot, CrewPlan | One plan per crew ship; static by convenience |
| `Interactable.Aimed` | scene | 2 / 13 | Hud | Derived state of the local player |
| `ElevatorSeat.Occupied`, `RailSeat.Occupied` | scene | few | | State of the local player |
| `TestCamera.Active` | editor tests | 0 | | Debug |

The one most asked about, **`Ship.InputBlocked`** (`Ship.cs` line 180): a public static bool. Written by `Frontend`
only (true when a menu opens in flight, false when it closes). Read by `Ship` (3 places), `NavHologram` and
`TimeWarp`. Nothing owns it: if two things ever blocked input, the first to finish would unblock it for both.

## Other static state, by kind

| Kind | Examples | Count (about) | What to do |
|---|---|---|---|
| **Switches for systems** | `WorldStreamer.Enabled`, `LayoutRivers.Enabled`, `OldSystems.*`, `PlanetRenderTiles.Enabled`, `GroundEdits.Off`, `CountrysideRecipes.KerrWoods` | 35 | Debug and feature switches set from menus and tests. Leave for now; later one settings object per world |
| **Tuning numbers** | `LayoutCellGround.Reach`, `WaterStreamer.Reach`, `ChunkLod.FarDistance`, `TrajectoryPredictor.Horizon`, `StepFraction` | 20 | Constants that tests tweak. Leave; they're harmless while nothing writes them in play |
| **Player and session state** | `Ship.InputBlocked`, `SelfieCamera.On`, `CrewPlan.NotFlyer`, `CrewVoice.Talking`, `Lobby.LaunchedRole`, `CatRescue.LastRescue`, `ElevatorSeat.Occupied` | 25 | The real problem: state that belongs to someone, written in one place, read in many |
| **Test and tool reports** | `PhysicsTests.Status/Report`, `WorldCheck.Status`, `PerfProbe.lastReport`, `TestSites.Report` | 25 | Read by the CLI through `eval`. A static is the right tool here (the CLI needs a fixed address); keep |
| **Hooks between assemblies** | `PlanetGround.Find`, `BiomeAtNode.Source`, `GroupResultCache.GraphPrint`, `GeometryGraphRenderer.SceneClock`, `CountrysideCell.Rail`, `WorldGraphs.EditorProvider` | 13 | The Geometry Nodes package can't see the game, so the game plugs functions in. A known pattern; keep, but set them in one place |
| **Loaded data and caches** | `CoastMap._loaded`, `LandUse._loaded`, `RuinPlans._loaded`, graph caches in `*Graphs.cs`, shader IDs, shared meshes | 200 | Read-only once loaded. Fine as statics if they're reset on reload; leave |
| **Thread-local** | `NodeContext.Current` (`[ThreadStatic]`) | 1 | Correct as is: each builder thread has its own |

## The planet searches

`NBodySimulation.Bodies` already lists the bodies, and `NBodySimulation.BodiesOrScene()` (added during the FindObject
sweep) falls back to a scene search in edit mode and menus. 87 calls still search for `CelestialBody` in 58 files;
the busiest are the world builders (`WorldStreamer`, `CountrysideStreamer`, `RailNetwork`, the layout grounds), each
searching once at start to find the sun or Humble Abode. Many of them do the same thing: "find the body called X" or
"find the sun". The FindObject sweep is replacing these now.
