# Integrating HFSM Opus

A plan for using HFSM Opus (`com.hfsmopus.hfsm`, installed 2026-10-29) in Heliopause. HFSM Opus is Majeric's
hierarchical state machine package: charts in JSON say *when* things change; small C# state classes say *what* each
state does. It has a graph editor, a live debugger, parallel regions, a typed blackboard, networked machines and
per-state asset loading.

## Why

Heliopause's modes are scattered across flags and private enums today. Nothing tells you which mode the astronaut
or the ship is in, and several systems work it out again for themselves:

- **The astronaut** (`PlayerController`, 1,228 lines) is in its mode because of a mix of `_isGrounded`,
  `_swimming`, `_floatingFree`, `_ladder` and `_anchored`, plus the seat, elevator and train it might be in. Its
  `debugMode` string is the nearest thing to a current state.
- **The ship** (`Ship`, 1,302 lines) has `_parked`, `_anchored`, `_following`, `_hatchOpen`, `_shipIsPiloted`
  and a derived `InFlight`. The nav ball, HUD and music each read a different subset of these.
- **The front end:** `Frontend.Page` (Splash, Home, Loading, Playing, Paused) and `LoadStage` (seven stages),
  with `CurtainMode` and `MultiplayerView` beside them.
- **Devices:** `ElevatorCar.Phase`, `Ladder.Phase`, `AirlockPort.State`, `GrapplingHook.State`,
  `NavAutopilot.Phase` and `Lobby.State`, each a hand-written switch.

These are the bugs that come from that:

- The nav ball's haywire landed state.
- The shuttle start that leaves the iris shut.
- The seat tests that broke when the start changed.

All three are "two systems disagree about which mode we're in".

## Principles

1. **One machine owns each fact.** The astronaut's machine owns "on foot or seated"; the ship's owns "flying,
   landed or anchored". The HUD, nav ball and music *read* those machines; they don't keep their own copies. This
   is the seam rule from CLAUDE.md applied to modes.
2. **No global runner.** `HFSMRunner.Instance` and the static `HFSM` facade are singletons, and
   `docs/architecture/no-singletons.md` is removing ours. Each owner builds and ticks its own machine (the package's
   "Option B"), and the game flow machine hangs off `GameWorld`. Never touch `HFSM.*`: it creates the runner
   GameObject.
3. **Physics stays in FixedUpdate.** Machines that drive bodies (the astronaut and the ship) tick from `FixedUpdate`
   after the forces are worked out. The state picks *which* movement code runs, but the movement code itself
   doesn't change.
4. **Behaviour in classes, timing in charts.** States publish flags to the context, and the chart's transitions read
   them. Never request a transition from `OnEnter` or `OnExit`: the package drops it.
5. **Keep it small and grouped,** like the Geometry Nodes rule: a chart of more than about 25 states splits into
   sub-chart files (`childStateMachinePath`), one per composite.
6. **Meaningful ids,** prefixed per region (`Ship_Landed`, `Hatch_Open`), since ids are global within a machine.

## Per-frame cost (60 fps target)

Two things in the package allocate:

- **Dispatching an event** allocates (`_activeStates.ToArray()` in `StateMachine.DispatchEvent`).
- **Setting a value-type context key** boxes it.

So:

- **Drive transitions by polling flags** that change rarely, not by events every frame.
- **Write a context key only when its value changes,** never a speed or a position each frame. Continuous
  quantities stay as fields on the component.
- **Profile the first machine** with the overlay (F3) and PerfCapture before rolling out more. If ticking allocates,
  fix it in the package (it's Majeric's), not with workarounds here.

## The levels

### 1. Game flow (one machine, owned by `GameWorld`)

```
Game
├─ Splash
├─ Home ─ Multiplayer (Choice, Join, Lobby)
├─ Loading (LoadingScene → Generating → Settling → WarmingUp → Applying → Ready)
└─ Session (parallel)
   ├─ Play: Playing ⇄ Paused (Settings, Dialog)
   └─ Input: Open ⇄ Blocked      (InputGate's holds, read from the context)
```

- **What it replaces:** `Frontend.Page`, `LoadStage`, `CurtainMode` and `MultiplayerView`. `Frontend` keeps
  drawing the screens; the machine decides which one.
- **Loading** can later use the package's asset scopes (`HFSMOpus.Assets`) to load a state's assets on entry and
  report progress.
- **Why first:** it's visible, has no physics, and `LoadStage` is the tangle behind the loading screen bugs.

### 2. The astronaut (one machine per player)

```
Astronaut
├─ OnFoot
│  ├─ Grounded
│  ├─ Air
│  ├─ FloatingFree
│  ├─ Swimming
│  └─ Ladder
├─ Seated (ship station, pilot's seat, elevator seat)
└─ Riding (elevator car, train)
```

- **Where it lives:** `PlayerController` owns it and ticks it in `FixedUpdate`. Each `OnFoot` child calls the
  existing movement code for that mode, which is no rewrite of the physics.
- **What it replaces:** `debugMode` becomes the active path, which the F8 snapshots and the debugger both show.
- **Tests:** it changes how the player works, so it needs the physics tests that touch it (walking, steps,
  ladders, seats, swimming). Add a test for each mode change it formalises.

### 3. The ship (one machine per ship: the crew ship, the shuttle, the jalopy)

```
Ship (parallel)
├─ Flight: Flying ⇄ Landed ⇄ Anchored, Following, Berthed
├─ Pilot: Empty ⇄ Piloted (Autopilot: Off, Waiting, Turning, Firing)
├─ Hatch: Shut ⇄ Opening ⇄ Open ⇄ Closing
└─ Ladder: Stowed ⇄ Extend ⇄ Deployed ⇄ Retract
```

- **What it replaces:** `_parked`, `_anchored`, `_following` and `InFlight`, plus the `Ladder` and
  `NavAutopilot` phases. The stair's colliders (on only while parked and not anchored) become enter/exit work
  on `Landed`.
- **Who reads it:**
  - The nav ball fades its orbit markers on `Landed`.
  - The HUD picks its context.
  - The music picks `Ship` or `Travelling`.
- **Tests:** the ship's physics tests (parking, anchoring, berthing, boarding).

### 4. Readers, not machines: HUD and music

The HUD's context and `MusicDirector.Mood` are *derived* from levels 1 to 3, so they get no machines of their own.
They read the active states through a small query (`world.Player.Machine.IsIn("Seated")`) instead of their own
flag checks. If a reader needs a mode no machine has, add it to the owning machine.

### 5. Devices (small machines, one per object)

There are six:

- `ElevatorCar` (Waiting, Closing, Riding).
- `AirlockPort` (Idle, Capturing, Latched, Retracting).
- `GrapplingHook`.
- The train.
- `Lobby`.
- The cat rescue.

Each is a short chart ticked by its own component. They're cheap to convert, so do them one at a time, when
someone is already working in that file, not as a sweep.

### 6. Missions (later)

The custodians premise ("collect what was left, turn off the lights", shuttle races) is a natural fit for
data-authored charts: a mission is a chart, each step a state, the conditions read the world. Missions are new
content rather than a conversion, so they come after levels 1 to 3 have proved the pattern.

### 7. Multiplayer

The game uses FishNet; the package ships a Mirror backend only.

- **The adapter:** write a FishNet adapter (`IHfsmNetworkAdapter`, about one small class) in our code, or in the
  package if Majeric wants it there.
- **The limit:** networked replication sends one active leaf, not a parallel configuration. So replicate the
  regions that matter as context keys (the ship's Flight and Hatch, the astronaut's top level) until the package
  supports full configurations. This ties into the to-do item `mp-shared-world-time`.

### Not for HFSM

These are pipelines or maths, not modes:

- World generation (the layout layers, Fair Weather's generator).
- Geometry Nodes.
- The trajectory predictor.
- Gravity and the n-body simulation.

## Order of work

Each step ends with something Majeric can look at:

1. **Groundwork:**
   - Charts in `Assets/StateCharts/`.
   - Context keys in one `StateKeys` class per machine.
   - Teach `tools/typecheck.py` the package's assemblies.
   - A skill (`state-machines`) with the rules above.
2. **Game flow** (level 1). Look: the menu, loading and pause behave as before, and the debugger shows the flow.
3. **The ship** (level 3), with the nav ball, HUD and music reading it (level 4). Look: landing, anchoring, the
   hatch and the stair. The tests to run are the ship's physics tests.
4. **The astronaut** (level 2). Look: walking, ladders, seats, swimming and the elevator. The tests to run are the
   player's physics tests.
5. **Devices** (level 5), as their files are touched.
6. **The FishNet adapter** (level 7), when multiplayer work resumes.
7. **Missions** (level 6).

## Decided (Majeric, 2026-10-29)

1. **The pilot is the ship** (level 3), not the game flow.
2. **The FishNet adapter lives in the game,** not the package.
3. **Allocations: fix them in the package.** Done 2026-10-29 in the HFSMOpus clone (not yet committed or pushed): ticks and events now allocate nothing when no transition fires, proved by `AllocationTests` (3 allocations a tick and 14 per pair of events before; 0 after).

## The app machine: scenes, windows and network, connected (Majeric, 2026-10-29)

Majeric: "I want to use it for scene management, Window Management, Network management. Those should all be
connected." One app machine, where the hierarchy is the connection: each window and network state lives inside the
part of the game it belongs to, so leaving a parent ends everything under it.

```
App
├─ Boot                         splash, settings loaded
├─ Menu                         menu scene, backdrop
│  ├─ Home
│  ├─ Settings
│  └─ Multiplayer               Choice, Hosting (Creating → In Lobby), Joining (Joining → In Lobby)
└─ Session                      a game; leaving it unloads the world, closes the windows and shuts the network
   ├─ Network   Solo | Host | Client (Connecting → Connected)
   ├─ World     Loading (Scene → Generating → Settling → Warming Up → Applying) → Playing
   │                                         (the ship and astronaut machines live and die with Playing)
   └─ Windows   None | Paused (Settings, Dialog) | Map | Nav Planner
```

- **Solo is a Session whose network is Solo** (decided 2026-10-29): solo and multiplayer load the same way.
- Losing the connection is one transition, Session → Menu with a "connection lost" dialog.
- The ship's chart is to be redone hierarchically too (Free > Flying / Resting, Held > Landed (ladder) / Docked
  (Capturing → Latched) / Following, a Cabin region with the hatch and the pilot's seat), with the behaviour in
  the states rather than flags in Ship (Majeric, 2026-10-29: "the whole point of a HFSM is that it's hierarchical").

## Allocation findings (read from the package at 7e4426d)

- **Every tick:** `EvaluatePollTransitions` loops `foreach` over an `IReadOnlyList<ITransition>`, which boxes the
  list's enumerator: one small allocation per active state per tick, even when nothing changes. Fix: an index loop
  (`for (int i = 0; i < transitions.Count; i++)`).
- **Every context write of a value type:** `Set` stores `object`, so a `bool`, `int` or `float` is boxed. Writes on
  change only keep this rare; a typed store per value type would remove it.
- **Every context write while watched:** `ContextChangeEventArgs` is a class, allocated only when something
  subscribes (the debugger and `HFSMHistory`), so it costs nothing in normal play.
- **Every event:** `DispatchEvent` copies the active states (`ToArray`). Fix: reuse a buffer list.
- Reads (`Get`) and the built-in conditions on `bool` keys don't allocate.
