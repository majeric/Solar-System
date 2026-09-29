# Multiplayer: scope of changes to the existing game

Scoping pass for Majeric, 2026-09-28. **Nothing here is implemented**; this is a survey of what the approach in
`docs/multiplayer-plan.md` (host-owned body snapshots, a step-count `SimClock`, frame-relative states, kinematic
`IRotatingFrame` proxies, ship owned by its pilot, `MenuOpen` split from a host pause, a package-free stage 0) means
for the code and content that already exist. It does not redesign the plan.

Sizes: **S** hours, **M** a day or two, **L** several days, **XL** a week or more. Stages are the plan's: 0 no
package, 1 LAN + bodies + remote astronauts, 2 shared ship, 3 shared state and saving, 4 internet play, 5 stations.

Of the 32,700 lines of C# under `Assets/Scripts`, about 13,000 are runtime game code; the changes below touch some
30 files and perhaps 4,000-5,000 lines of them. The rest (generation, shaders, editor tools, the Fair Weather
generator) is untouched; see "What does not change".

## 1. Core simulation and time

| Item | Files | What breaks | Change | Size | Stage |
|---|---|---|---|---|---|
| Step clock | `Universe.cs` (new `SimClock` beside it) | Nothing reads a shared clock; `Time.fixedTime`/`Time.time` differ per machine after any dropped step | New static `SimClock.Step`/`Time`, advanced by a small behaviour at execution order -1100 (before `EndlessManager`'s -1000) | S | 0 |
| N-body snapshots | `NBodySimulation.cs`, `CelestialBody.cs` | `SimPosition` is private-set (GameSave already pokes it by reflection); no capture/adopt; `bodies` found once at `Awake` and `Add`ed to for Ember | `CelestialBody.Adopt(Vector3d, Vector3d)` next to `Launch`; a sun-relative snapshot struct (name, position, velocity, step); a scratch integrate-forward from capture step to the client's step; lookup by `bodyName` | M | 0 (Adopt), 1 (snapshots) |
| Ember | `BinaryStar.cs` | `Start` launches Ember from the sun's and the biggest planet's poses at its own `Start`, a few steps into play, so each machine gets a different Ember | Clients still build the object (mesh, colour, light) but its state is overwritten by the first snapshot; snapshots always include Ember by `starName` | S | 1 |
| Floating origin | `EndlessManager.cs` | `Awake` finds *the* `Ship` and *the* `PlayerController`; `playerCamera = Camera.main` | Take the local player and ship from a `Players` registry; every proxy registered through the existing `AddPhysicsObject`; re-point the camera when the local astronaut boards or leaves a ship (today the camera object survives, so this may already hold) | S | 0 |
| Planet spin | `PlanetRotation.cs` | `_angle += _angularSpeed * Time.fixedDeltaTime` per step; save/load sets `_angle` by reflection | `_angle = _angularSpeed * SimClock.Time` (plus a per-body offset for a loaded save); `_baseRotation` from the scene at `Awake` is the same everywhere and stays | S | 0 |
| Ring spin | `SpinHabitat.cs` | Same accumulation; `_passengers` built once in `Start` from the one ship and one player (co-rotating air drag) | Same angle change; passengers become a list fed by the registry (local dynamic bodies only; kinematic proxies are already skipped by the `isKinematic` check) | S | 0 |
| Monorail | `FairWeather/MonorailTrain.cs` | `Place` uses `Time.fixedTime + dt` | `SimClock.Time + dt`; `MonorailCar` already is an `IRotatingFrame` with `Move(teleport)` and (train, index) ids | S | 0 |
| Elevator climbers | `SpaceElevator.cs` | `Update` uses `Time.time`; transforms only, not rideable | `SimClock.Time`; low priority until climbers are rideable (todo item 5) | S | 0 |
| Game start | `GameSetUp.cs` | Finds one ship and one player; the start condition places both | Runs for the host only; a joiner is placed beside the host's astronaut in the host's frame (plan rec. 9) | M | 1, 3 |
| System scale | `SolarSystemScale.cs` | `Awake` scales bodies then moves the one ship and player | Registry lookup; otherwise deterministic from the scene, the same on every machine | S | 0 |
| Pause and time scale | (see UI) | `Time.timeScale = 0` is the pause *and* the loading hold; `Time.timeScale` slewing for clock sync | Covered under Frontend below | | |
| Step size | `NBodySimulation.Awake` sets `Time.fixedDeltaTime = 0.01` (TimeManager says 0.02); Maximum Allowed Timestep 0.333 s | Nothing: the step is code, identical everywhere; the allowed-timestep cap is why snapshots exist | none | | |
| `LiquidBody`, `HabitatAtmosphere`, `HabitatWater`, gravity queries | | Point functions of body poses; run per owner | none | | |

## 2. Player and ship

| Item | Files | What breaks | Change | Size | Stage |
|---|---|---|---|---|---|
| Players registry | new, used by `EndlessManager`, `SpinHabitat`, `Ship`, `GameSave`, `CatRescue`, `Frontend`, `Hud`, `PhysicsTests`, `OrbitTeleport`, `FairWeatherInstances`, `GameSetUp`, `SolarSystemScale` | Twelve `FindObjectOfType<PlayerController>` / `<Ship>` sites assume one of each (some with `FindObjectsInactive.Include` because piloting deactivates the astronaut) | A static `Players` list with `Local`, plus `Ships`; every site reads it; the local astronaut is the one with a camera | M | 0 |
| Astronaut controller | `Controllers/PlayerController.cs` (676 lines) | `Time.timeScale == 0` gates in `Update` and `FixedUpdate`; `Input` reads; `_vehicle` recognised by `collision.rigidbody.GetComponent<Ship>()` or `MonorailCar`, so a remote ship's proxy would not count as a vehicle; frame choice (`turningGround` / `_vehicle` / `_referenceBody`) is internal | `MenuOpen` gates; expose `CurrentFrame` (frame id + local pose capture, sharing `GameSave.CapturePose`); recognise the proxy as a vehicle (a shared interface with `VelocityAt`); the component exists only on the local astronaut | M | 0 |
| Remote astronaut proxy | new component; `Player.prefab` | No such thing; the astronaut prefab carries the camera stack (see 3) | Kinematic interpolated rigidbody, `MovePosition`/`MoveRotation` to buffered frame-local samples, implements `IRotatingFrame`, teleport guard like `MonorailCar.Move`; drives the `Animator` from sampled speed and a jetpack flag | L | 0 (ghost), 1 (networked) |
| Ship | `Controllers/Ship.cs` (550 lines) | `PilotShip` does `FindObjectOfType<PlayerController>()` and `SetActive(false)` on it; camera reparented to `camViewPoint`; `Input` in `Update`/`FixedUpdate`; parked state (`_parkedOn`, `_parkedLocalPos/Rot`) private; `HandleCheats` uses `Hud.Instance`; `VelocityAt` is what passengers read | Pilot passed in, not found; a "seated in ship, station N" flag so others see a pilot; parked state exposed as (frame, local pose) for the wire; a `CurrentFrame` (parked frame, else nearest body) | M | 0 |
| Ship ownership and proxy | `Ship.cs`, new ship proxy | On every non-pilot machine the ship must be kinematic and frame-driven; today `Ship` is always dynamic and always piloted locally | Same `GameObject` carries `Ship` (enabled for the owner) and the proxy (enabled for everyone else); ownership transfer rebuilds the dynamic body from the last sample; the old owner's astronaut is placed as `StopPilotingShip` does; hatch open/closed becomes replicated state | XL | 2 |
| Riders under thrust | `PlayerController.cs`, `SpinHabitat`-style hold | Only coasting ships carry a passenger today; a dynamic astronaut on a kinematic ship under thrust slides | Prototype seats (locked to the ship) or a cabin hold towards the ship's `VelocityAt`; decide after stage 2's test | L | 2 |
| Autopilot, orbit teleport | `Controllers/Autopilot.cs`, `Controllers/OrbitTeleport.cs` | `Time.timeScale` gates; `OrbitTeleport.Update` finds *a* `PlayerController` for Shift+number; both act on *the* ship | `MenuOpen`; run only on the ship's owner; debug teleports move the local astronaut only, and the ship only if the local player pilots it | S | 0, 2 |
| Grappling hook | `Controllers/GrapplingHook.cs` | Installer adds a hook to every `PlayerController` (fine once remotes carry none); `Time.timeScale` gate; raycast hits everything; `AnchorVelocity` returns **zero** for a kinematic anchor with no `CelestialBody` parent, so hooking the remote (kinematic) ship pulls against the wrong velocity (the plan says "unchanged"; it is not, and a parked ship today has the same gap) | `MenuOpen`; raycast ignores the remote-astronaut layer; anchor velocity asks the hit rigidbody's `IRotatingFrame`/vehicle `VelocityAt` | S | 0, 2 |
| Flashlight | `Controllers/Flashlight.cs` | `Time.timeScale` gate; state is local | `MenuOpen`; an on/off flag on the astronaut state so others see the beam | S | 0, 1 |
| Interactables and hatch | `Interactions/Interactable.cs`, `Interactions/HatchButton.cs` | Trigger zones key on `tag == "Player"`, so a remote astronaut walking through the hatch zone would arm the prompt and let the local F press fire it; `HatchButton` finds *the* `Ship`; `Frontend.Freeze` disables every `Interactable` while paused | Remote prefab untagged (or zone checks the local player); hatch button acts on the ship it sits in; hatch toggle is an RPC to the ship's owner | S | 0, 2 |
| Cats' bed, sleeping cats | `Cats/CatRescue.PutToBed` | Cats are parented to `_ship.transform` | Fine as long as the proxy and `Ship` share the object | none | |
| Swimming, buoyancy, input settings | `LiquidBody.cs`, `InputSettings.cs` | Per owner / per player | none | | |

## 3. Per-player rendering and camera

| Item | Files | What breaks | Change | Size | Stage |
|---|---|---|---|---|---|
| Astronaut prefab carries the camera stack | `Prefabs/Player.prefab` (Camera, AudioListener, `CustomPostProcessing`, `OceanMaskRenderer`, `PlayerController`) | A second instance means two `AudioListener`s and two `OceanMaskRenderer`s; `CustomPostProcessing`, `StarTest` and `FXAATest` find *the* `OceanMaskRenderer` | A stripped "Remote Astronaut" prefab (mesh, animator, capsule, kinematic rigidbody, proxy) or a spawn-time strip; the local prefab as today | M | 0 |
| Camera installers | `CameraSplit.cs`, `SunInterior.cs`, `BinaryStar.LateUpdate`, `AmbientLightCaster`, `SunShadowCaster`, `StarDome`, `LODHandler`, `StreetLamps`, `CelestialBodyGenerator`, `DebugOverlay`, `PerfProbe` | All follow `Camera.main` | Nothing, provided remote prefabs carry no camera; `Frontend.RunInstallers` must also run on a join that loads the scene | S | 1 |
| Planet effects, town instancing, habitat air and water, sky mask | `Post Processing/Planet Effects/PlanetEffects.cs`, `FairWeather/FairWeatherInstances.Draw`, `HabitatAtmosphere`, `HabitatWater`, `StarTest.FollowCamera` | Per camera (`Camera.current`, `Camera.onPreCull`) | none | | |
| Town colliders | `FairWeather/FairWeatherInstances.cs` | Colliders spawned only in chunks near `_player` and `_ship` transforms, found once by `FindAnyObjectByType<Ship>()`; on a client whose ship is a proxy the `Ship` component may be disabled or absent | Track the shared ship's transform (proxy or `Ship`) and the local astronaut; proxies of remote astronauts need no colliders (they are kinematic and sample-driven) | S | 2 |
| Animator | `Player.prefab`, `PlayerController.Update` | Animation speed derives from the local controller's `_smoothVelocity` | The proxy drives the same animator from sampled velocity | S | 1 |

## 4. UI

| Item | Files | What breaks | Change | Size | Stage |
|---|---|---|---|---|---|
| Pause | `UI/Frontend/Frontend.cs` (`EnterPaused`, `Freeze`, `ShowCursor`, `TestsRunning`), guards in `PlayerController`, `Ship`, `Autopilot`, `Flashlight`, `GrapplingHook`, `OrbitTeleport`, `Hud`, `GameOverlay`, `DebugOverlay`, `PhysicsTests.ClosePauseMenu` | `Time.timeScale = 0` is the pause; ten input guards test it; `Freeze` disables `Ship` and every `Interactable` | `Frontend.MenuOpen` (blocks input and frees the cursor) separate from a host-only world pause that stops every client's `Step` together; the guards read `MenuOpen`; `Freeze` keeps working for the local ship only | M | 0 (flag), 4 (broadcast) |
| Loading hold | `Frontend.PrepareWorld`, `LoadStage.*`, `WarmUp` | `Time.timeScale = 0` while the planets generate, then a warm-up, then `GameSave.Apply` | The host may keep this (it is the world); a joining client can't stop the host's world, so it loads behind the curtain, connects, adopts the first snapshot and sets `Step` before spawning (plan rec. 2); the "Applying" stage becomes "joining" | M | 1 |
| Host / join flow | `Frontend.cs`, `Frontend.Screens.cs` (Home, Pause pages), UXML under `Assets/UI/Frontend` | No such screens; "Continue" and "New game" load the scene directly; scene loading is the frontend's own `LoadSceneAsync`, which must be reconciled with NGO's scene management (or NGO's disabled and connection made after the load) | Home gains Host / Join (address, later a Relay code); Pause shows who is connected; Save/Load hidden for clients; "Continue" for a client means join | L | 1, 4 |
| Progress readouts | `Frontend.Screens.ShowHome`, `NewGame` | Cats and charts counted from `PlayerPrefs` | Read the save file's shared state (host) or the network variables (client) | S | 3 |
| HUD | `UI/Hud/Hud.cs` (764 lines) | `Instance` singleton; `Time.timeScale` gates; `_player`, `_ship` found once; the ship HUD shows when `_ship.IsPiloted`, i.e. assumes the local player is the pilot; telescope charting writes `Charts` directly; `LockedBody` is fine per player | `MenuOpen`; registry; "ship HUD when the local player pilots"; a passenger in someone else's ship sees the suit HUD with the ship marker; charting becomes a request to the host; cats count from shared state | M | 0, 3, 5 |
| Charts | `UI/Hud/Charts.cs` | Static set in `PlayerPrefs` | A host-owned network list; `IsCharted` reads it; `Chart` becomes an RPC; `Forget` for tests | S | 3 |
| Prompts, debug overlay | `UI/GameOverlay.cs`, `Debug/DebugOverlay.cs` | `Time.timeScale > 0` gates; overlay `Input` toggles | `MenuOpen` | S | 0 |
| Settings, panels, canvases | `GameSettings.cs`, `SettingsMenu.cs`, `LegacyUi.cs`, `GamePanels.cs`, `HudCanvas.cs`, `HudSurface.cs`, `StarField.cs`, `Frontend.Backdrop.cs` | Per player | none | | |

## 5. Game content and state

| Item | Files | What breaks | Change | Size | Stage |
|---|---|---|---|---|---|
| Cat rescue | `Cats/CatRescue.cs` | Static `_rescued` in `PlayerPrefs`; installer keyed on finding *the* `Ship`; `Update` checks the one `_player`'s distance; `PutToBed` on `_ship` | Rescued set becomes a host-owned network list; each machine checks its own local astronaut and asks the host; every machine beds the cat in the shared ship and removes the wild one; `Frontend.StartNewGame` clears it on the host | M | 3 |
| Saving | `UI/Frontend/GameSave.cs` (`Capture(Ship, PlayerController)`, `Apply`, `SaveData`), `Frontend.SaveGame/Continue/StartNewGame` | One ship, one player; cats and charts copied from `PlayerPrefs` strings; turning bodies saved by their `_angle` (reflection), which becomes a derived value under `SimClock` | `SaveData` version 2: `SimClock.Step`, a list of player poses (each already frame-relative), shared state proper, Ember; host saves only; loading a co-op save is host loads, friends join; `Capture`/`Apply` take lists (stage 0 refactor) | M | 0 (lists), 3 (shared state) |
| Puzzle switches to come (solar array, elevator power, airlocks) | `FairWeather/SolarArray.cs`, `SpaceElevator.cs` | No switch state exists yet | When added, host-owned network variables from the start; nothing to convert today | none now | 3+ |
| Debug tools | `DebugTools.cs`, `Universe.cheatsEnabled`, `CheatCodes.cs`, `Ship.HandleCheats` | Number keys teleport *the* ship; Enter jumps it to the locked body; O freezes *the* astronaut | Ship cheats only for its owner; astronaut cheats local only; `DebugTools` stays a per-player pref | S | 1 |
| Session progress in `PlayerPrefs` | `CatRescue`, `Charts`, `Frontend` | Progress lives outside the save as well as in it | Progress moves wholly into the save (host) and the session's network state; `PlayerPrefs` keeps only settings and the debug-tools switch | included above | 3 |

## 6. Tools and tests

| Item | Files | What breaks | Change | Size | Stage |
|---|---|---|---|---|---|
| Physics tests, stage 0 | `Debug/PhysicsTests.cs` | `Player`/`Ship` statics via `FindFirstObjectByType`; `ClosePauseMenu` forces `Time.timeScale = 1`; timings by `Time.time` | Registry; `MenuOpen`; a ghost proxy fed by the local player's own states 150 ms late, and ghost versions of stand-on-pad, ride-monorail, leave-seat-travelling; closed-form checks of spin angles and monorail places after a faked hitch | M | 0 |
| Physics tests, two processes | `PhysicsTests.cs`, new `TestBot`, `tools/physics-tests.sh` | One editor, one process; the script drives `PhysicsTests.Run` through `unity command eval` | A `TestBot` `NetworkBehaviour` driven by RPC; a second player as a Multiplayer Play Mode virtual player or a headless build the script starts and joins to localhost; the seven regression tests of plan rec. 8 | L | 1-4 |
| Hitch and perf probes | `Debug/PerfProbe.cs`, `Debug/Editor/HitchAnalyzer.cs` | `Camera.main`; per machine | none (a "sleep 1 s" hitch inducer for test 6 is a few lines) | S | 1 |
| Review renders | `Editor/SceneCapture.cs`, `FairWeather/Editor/FairWeatherReview.cs` | Copy `Camera.main` | none | | |
| Editor windows and workshops | `Editor/*`, `Workshop/*`, `FairWeather/Editor/*`, `Celestial/Editor/*` | Edit-time or single-scene tools | none | | |

## 7. Scenes, prefabs and project settings

| Item | Files | What breaks | Change | Size | Stage |
|---|---|---|---|---|---|
| Astronaut as a spawned player | `Prefabs/Player.prefab`, `Scenes/LargeSolarSystem.unity` (the Player is placed in the scene) | Scene-placed singleton | A `NetworkObject` player prefab spawned by the `NetworkManager` (the host's replaces the scene instance, or the scene instance goes); the remote variant from section 3 | M | 1 |
| Ship as a shared object | `Prefabs/Space Ship.prefab` (`Ship`, `Interactable`, `HatchButton`), scene-placed | Scene-placed, always locally piloted | An in-scene `NetworkObject` owned by the host until someone takes the seat; carries both `Ship` and the ship proxy | S | 1 (spawn), 2 (ownership) |
| Bodies, Fair Weather, Ember | `Prefabs/Fair Weather.prefab`, `Star.prefab`, the planets | Addressed by `bodyName`/`starName` in snapshots | none: no `NetworkObject` needed on bodies | | |
| Layers and tags | `ProjectSettings/TagManager.asset`, `DynamicsManager.asset` | No named user layers (layer 10 is used as "walkable" unnamed); the collision matrix is all-on; `Interactable` keys on tag `Player` | A named "Remote Astronaut" layer, off against the astronaut and the hook's raycast; remote prefab untagged | S | 0 |
| Network manager and scene flow | new `NetworkManager` object (game scene, or `DontDestroyOnLoad` from `Frontend.unity`), `Frontend.LoadScene` | The frontend loads `LargeSolarSystem` itself and reloads it for a new game; `RuntimeInitializeOnLoadMethod` installers are re-run by `Frontend.RunInstallers` | Decide: frontend loads, then connects (NGO scene management off), keeping today's flow; installers run before spawning | M | 1 |
| Packages | `Packages/manifest.json` | Only `com.unity.multiplayer.center` present | `com.unity.netcode.gameobjects`, `com.unity.transport`, `com.unity.multiplayer.playmode` (stage 1); Relay, Lobby, Services (stage 4). Needs Majeric's go-ahead; stage 0 needs none | S | 1, 4 |
| Build settings | `ProjectSettings/EditorBuildSettings.asset` (Frontend, LargeSolarSystem) | One player build | A headless client profile for the test harness (`-batchmode -nographics`, auto-join) | S | 1 |
| Other game scenes | `Solar System.unity`, `RealSolarSystem.unity`, `TestSol.unity`, `Planet.unity` | Not in the build; the registry refactor is scene-independent | none | | |

## What does not change

- **Procedural generation**: `CelestialBodyGenerator`, every `Shape`/`Shading`/`NoiseSettings`/`Texture Gen` class, `SphereMesh`, `MeshBaker`, `PlanetRings`, `StarDome`, `SunCorona`, `BodyPlaceholder`, `SolarSystemSpawner`, `OrbitHierarchy`.
- **The Fair Weather generator and its runtime**: everything under `FairWeather/Editor/Generation`, `FairWeatherTown`, `FairWeatherTerrain` (LOD groups), `FairWeatherPaths`, `FairWeatherStructures`, `FairWeatherPlan`, `TownGrammar`, `MeshKit`, `RingSpace`, `RingGrid`, `Networks`, `Parcels`, `Props`, `LandUse`, `InstanceData`, `InstancePrototypes`, `SolarArray`, `StreetLamps` (its `Time.time` is cosmetic), the generated assets under `Assets/Generated`.
- **All shaders and post-processing**: `Atmosphere`, `Clouds`, `GasGiant`, `Ocean`, `Aurora`, `HabitatAtmosphere`, `HabitatWater`, `SunInterior`, `Bloom`, `FXAA`, `PlanetEffects`, `CustomPostProcessing`, `OceanMaskRenderer`, `CameraSplit`, `StarTest`, the lighting casters. All per camera; the only rule is that a remote astronaut carries none of them.
- **Physics helpers**: `IRotatingFrame` (the proxies implement it, the interface stays), `MonorailCar` (already the model for a proxy), `LiquidBody`, `GravityObject`, `Vector3d`, `Universe` constants, `NBodySimulation`'s integrator and gravity queries.
- **Cosmetics**: `CatPose` breathing, `AtmosphereSettings` time of day, HUD hold-until timers on `Time.unscaledTime`.
- **Settings**: `GameSettings`, `InputSettings`, `SettingsMenu`, `LegacyUi`, `GamePanels`, `HudCanvas`, `HudSurface`, `StarField`, `Frontend.Backdrop`.
- **Editor tools**: `SolarSystemWindow`, `SolarSystemScalerWindow`, `RealSolarSystemBuilder`, `PlanetWorkshop`, `BuildingWorkshop`, `PlanetWorkshopEditor`, `GeneratorEditor`, `TodoWindow`, `SceneCapture`, `FairWeatherReview`, `HitchAnalyzer`, `OrbitDebugEditor`, the Debug Viewer library, `OrbitDebugDisplay`.

## Totals

Rough working days, honestly uncertain (plus or minus half):

| Area | Stage 0 | Stages 1-4 | Total |
|---|---|---|---|
| Core simulation and time | 2-3 | 3-5 (clock sync, snapshots, Ember, late join) | 5-8 |
| Player and ship | 4-6 (registry, `CurrentFrame`, `PilotShip`, proxy, ghost) | 6-10 (ownership, riders, hatch/seat/parked state) | 10-16 |
| Rendering, camera, prefabs | 1 | 1-2 | 2-3 |
| UI | 1 (`MenuOpen`) | 4-6 (host/join, loading as a client, readouts, Relay UI) | 5-7 |
| Content, state, saving | 1 (lists) | 3-4 | 4-5 |
| Tools and tests | 2-3 (ghost tests) | 7-10 (`TestBot`, two-process harness, seven tests) | 9-13 |
| Scenes, settings, `NetworkManager`, scene flow | 0.5 | 2-4 | 2-4 |
| **Overall** | **11-15** | **26-41** | **37-56** (stage 5 adds about 5) |

Stage 0 is a self-contained two to three weeks with no download and no change to single-player behaviour worth
noticing; it retires the frame-relative risk and does most of the refactoring. Stages 1-4 are another five to eight
weeks, of which the test harness is the largest single piece.

## The five biggest and riskiest items

1. **The shared ship** (`Ship.cs`, the ship proxy, ownership transfer, riders under thrust): XL. `Ship` assumes it
   is dynamic and locally piloted everywhere; on other machines it must be a kinematic frame others walk in, and the
   handover has to rebuild a dynamic body from a sample without a physics step in between. Riders under someone
   else's thrust is new physics with a design call attached.
2. **The frame-relative proxy across frame changes and origin shifts** (new component, `PlayerController.CurrentFrame`,
   the ghost): L. This is the thing stage 0 exists to prove; if it pops on ring-to-ship or car-to-platform handovers
   everything above it is cosmetic.
3. **The two-process test harness** (`TestBot`, headless build or virtual player, `tools/physics-tests.sh`): L. Without
   it stages 1-4 cannot be regression-tested, and the codebase rule is that physics changes need a suite.
4. **The Frontend** (pause versus `MenuOpen`, `Time.timeScale = 0` as the loading hold, its own scene loading versus
   the `NetworkManager`, host/join screens, host-only save): L. It is 1,600 lines that assume they own time and the
   scene, and every player passes through it.
5. **Clock sync and body adoption** (`SimClock`, `Time.timeScale` slewing, snapshots, `BinaryStar`, late-join order):
   M-L, risky because any mistake is visible as a planet or ring twitching under a standing astronaut. Stage 1's hitch
   test is the only way to know.

## Single-player behaviour that could change as a side effect

- **Pause.** With `MenuOpen` split from the world pause, single player is the host, so Escape can still stop the
  world exactly as today; the code path changes, not the feel. The timed mode's rule (no pause) would be a policy
  on the host pause.
- **Loading.** The host keeps the `Time.timeScale = 0` hold during generation. Unchanged for one player.
- **Saving.** `save.json` goes to version 2 (clock step, player list, shared state, Ember). There is one save slot;
  either a one-off migration of a version-1 save or accepting that the first build after the change starts fresh.
- **Progress storage.** Cats and charts leave `PlayerPrefs` for the save file and the session state. Progress made
  before the change would need a one-off import or is reset; the home screen's "Cats rescued / Bodies charted" reads
  the save instead.
- **Spin angles from the clock.** Planet and ring spin become `speed * SimClock.Time` rather than accumulated; at
  scene start both are zero as today, and a loaded save restores the step, so nothing visible changes. Spin angles
  after a hitch are now exact rather than one step short per dropped step, which is a small correctness gain.
- **The astronaut prefab** splits into local and remote variants; single player only ever spawns the local one.
- **Cheats and debug keys** become "local astronaut / owned ship" scoped; in single player that is the same thing.
- **The physics test run** grows the ghost tests and takes a little longer; `tools/physics-tests.sh` is unchanged
  until stage 1 adds the second process.
- **Layers.** A new named layer and a collision-matrix change; nothing visible.

## Re-estimate: the agent does the work

Added 2026-09-28 after Majeric's follow-up. The tables above are in human working days and stay for comparison.
This section assumes Fable (this agent) implements everything with the project's tools: file edits, the `unity` CLI
driving the one open Editor (compile, play mode, `tools/physics-tests.sh`, review renders), no GUI clicking; Majeric
reviews, decides, playtests and approves commits.

### What is fast for an agent, and what stays slow

| Fast (typing is not the cost) | Slow whoever types |
|---|---|
| Code volume: `SimClock`, the state struct, the proxy component, `Adopt`, save format v2, UXML screens, `TestBot` scaffolding, the docs and journal | **One Editor, serial cycles.** Edit, compile, enter play, planets generate, warm-up: 1-2 min per look. The physics suite is 3-5 min per run and nothing else can use the Editor meanwhile |
| The registry refactor across the twelve `FindObjectOfType<PlayerController>/<Ship>` sites, the ten `Time.timeScale` guards, the layer and tag changes: one session each, mechanical | **A second process.** A headless client build is 5-15 min per build and must be rebuilt after every client-side change; Multiplayer Play Mode virtual players avoid the build but their activation is Editor UI (needs Majeric or a scripted workaround, unverified) |
| Test scaffolding: ghost variants of existing tests, RPC-driven bot tests, tolerance checks in the right frame | **Timing bugs that need observation.** Clock slew, adoption snaps, proxy pops on frame handover: seen over seconds of play, reproduced by repeated runs, diagnosed from logs and the bot's reports because the agent cannot watch two Game views |
| Reading the whole codebase before each change (already done in this pass) | **Feel.** Riders under thrust, how a body adoption looks from the ring, whether slewing shows on the spin: only Majeric can judge |
| Boilerplate around NGO (network variables, RPCs, serialisation, spawn hooks) | **External setup.** Package approval, Unity Services project and Relay/Lobby credentials, a friend on another machine for a real internet test |

Rule of thumb: the agent's typing and thinking is perhaps a fifth to a third of the wall-clock; the rest is Editor
cycles, builds, test runs and waiting for Majeric's look.

### Estimate in agent terms

A "session" is one focused stretch of two to four hours of wall-clock, Editor time included.

| Stage | Agent sessions | Wall-clock | Cost drivers (and where it is uncertain) |
|---|---|---|---|
| 0 groundwork, ghost, tests | 6-9 | 3-5 days | Ghost tolerances on frame handover (car to platform, pad to cabin): expect 10-20 suite runs. The registry refactor and `MenuOpen` are one session each. Low uncertainty |
| 1 NGO, LAN, bodies, remote astronauts, `TestBot` | 9-14 | 1.5-2.5 weeks | The build-and-run loop for the second process (each client change is a rebuild); clock slewing and adoption debugged from logs; late-join ordering. Highest uncertainty: the harness itself may take three or four sessions before the first real test runs |
| 2 shared ship | 8-12 | 1.5-2 weeks | Ownership handover without a physics step; riders under thrust needs Majeric's feel call before the second half; tests 3-5 each need several runs |
| 3 shared state, saving | 4-6 | 3-5 days | Mostly code; one save-migration decision; the late-join placement test |
| 4 internet play | 5-8 | about 1 week, elastic | Unity Services setup is Majeric's; the transport simulator makes latency and loss tests scriptable; connection-loss handling (a leaving pilot) is the debugging sink |
| 5 stations | 4-6 | 3-5 days | Mostly code and one bot test |
| **0-4** | **32-49** | **5-8 weeks** | Against 37-56 human days (7-11 weeks). The saving is in typing and refactoring; Editor and build cycles and the review cadence set the floor |

Agent cost is dominated by repeated test runs (a stage that needs 30 suite runs is 2-3 hours of Editor time on its
own) and by long debugging loops on stages 1 and 2 where the failure is "the proxy drifted 0.4 m once in five runs".
Those loops could double a stage; that is where the ranges are honest rather than tight.

### What still needs Majeric

| Stage | Decisions | Setup and approvals | Playtesting and feel | Hours |
|---|---|---|---|---|
| 0 | None open; confirm "one shared ship" (the plan asks) | Commit approval per step; stage-end look | Stand on the pad and ride the monorail with the ghost visible (one Editor) | 2-4 |
| 1 | Pause policy (host pause for all, or none in a session); where a joiner appears | Approve the three packages; possibly activate a Multiplayer Play Mode virtual player if the agent cannot script it; commit approvals | Two instances on one machine or LAN to a second machine: watch the remote astronaut stand still on the ring, ride a car, and the bodies agree after a faked hitch | 6-10 |
| 2 | Riders under thrust: seats, a cabin hold, or tumble; what happens to a ship whose pilot disconnects | Commit approvals | Take the seat from each other, park, lift off with a passenger, walk out into town; judge the rider feel | 6-10 |
| 3 | Save migration: import version 1 or start fresh | Commit approvals | Rescue a cat as the client, save and reload as the host, rejoin | 3-5 |
| 4 | Timed mode and pause | Unity Services project, Relay and Lobby enabled, credentials; a friend on another machine for one real internet run | Internet session with a friend | 5-8 |
| 5 | Which stations first | Commit approvals | Chart from the telescope seat while the other flies | 3-5 |
| **0-4** | | | | **22-37 h** (stage 5 adds 3-5) |

### Where the agent is most likely to go wrong here, and the guardrails

Likely mistakes, all with precedent in this codebase's journal:

- **Reading or writing `transform` instead of `rb.position`** on an interpolated rigidbody, or capturing a state in
  `Update`/`LateUpdate`: metres of error at orbital speed. Every sample and every proxy move must be a physics pose,
  in `FixedUpdate`.
- **Execution order.** `SimClock` (-1100) before `EndlessManager` (-1000), bodies, `PlanetRotation`/`SpinHabitat`
  (-900), `MonorailTrain` (-800), then the proxies, then `PlayerController`. A proxy that moves before the ring's
  `TargetRotation` is set trails by a step, exactly the bug the monorail already fixed.
- **World-space positions leaking** into a sample, a test expectation, or an NGO spawn: fine until the first origin
  shift, then a kilometre jump. Tests must measure in the frame, as the existing ones do.
- **Forgetting `Physics.SyncTransforms`** after placing something by transform (spawn, handover), so the next step
  restores the old pose.
- **Tests that pass by chance**: the elevator-dock test passes with a settling drift that a slightly different
  tolerance would fail; a ghost test with a wide tolerance proves nothing. Tolerances come from the plan's numbers,
  and a test is watched to fail first.
- **The one-Editor bottleneck**: the agent stopping play mode or reloading the scene while Majeric is looking. The
  Editor is Majeric's whenever a look is pending; the agent asks before `editor_stop`.
- **Reaching for NGO's `NetworkTransform`/`NetworkRigidbody` or `NetworkTime`** because they are there. The plan
  forbids both; a review check on every network file.
- **Renaming fields that `GameSave` reaches by reflection** (`_angle`, `_axis`, `_angularVelocity`, `SimPosition`)
  without updating the save; `GameSave` logs a warning, so the suite should include a save/load round-trip.
- **Frontend flow**: joining without `RunInstallers`, or NGO scene management fighting `Frontend.LoadScene`; decided
  once (frontend loads, then connects) and written down.
- **Headless build versus Editor differences** (no graphics, different timing, `Application.isEditor` gates on
  cheats and `DebugTools`) making the bot behave unlike a real client.

Guardrails:

1. The physics suite runs before and after every change that touches physics or the controllers, per the project
   rule; a failing run stops the step.
2. Each stage's regression test is written before the feature, watched to fail, then made to pass; the ghost in
   stage 0 reuses the real proxy so the same code is under test with and without a network.
3. Small, PR-sized steps, each committed only after Majeric's look; no stage bundles more than one risky change.
4. Induced-hitch and origin-shift cases in every proxy test (a `Thread.Sleep`, a flight past the shift threshold),
   not just the calm case.
5. A short journal entry per stage with what was observed, so timing bugs are reasoned about from evidence rather
   than re-guessed.
6. No new `Time.time`, `Time.fixedTime` or `Time.timeScale` reads in anything that moves the world; grep on review.

### Revised overall summary

| | Human estimate | Agent estimate |
|---|---|---|
| Stages 0-4 | 37-56 working days (7-11 weeks) | 32-49 agent sessions, 5-8 weeks wall-clock |
| Stage 0 alone | 11-15 days | 6-9 sessions, 3-5 days |
| Majeric | (was the whole figure) | 22-37 hours across stages 0-4: decisions, package and services setup, two-instance playtests, feel calls, commit approvals |
| Floor | | Editor cycles, headless builds, the suite's minutes per run, and the review cadence; not typing |

The honest difference from the human figure is smaller than the code volume suggests: the agent removes most of the
writing and refactoring time, but the parts that made this hard for a human (one Editor, a second process, watching
timing bugs, judging feel) cost the same wall-clock for an agent, and the agent needs Majeric's eyes for some of them.
