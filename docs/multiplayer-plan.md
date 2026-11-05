# Multiplayer: which framework, and how

**The game uses FishNet (Majeric, 2026-11-04: "It's FishNet."); this plan's Netcode for GameObjects recommendation is superseded.**

Decision for the to-do item "Multiplayer networking". Written 2026-09-28 for Majeric. Unity 6000.3, built-in render
pipeline, no networking package installed yet (only `com.unity.multiplayer.center`).

**Reviewed 2026-09-28, before any of the work was started.** The review read the plan against the real systems
(`NBodySimulation`, `EndlessManager`, `IRotatingFrame` and its implementations, `PlayerController`, `Ship`,
`PhysicsTests`, `GameSave`) and the physics journal. The framework choice stands; the "shared clock, not shared world"
idea and the stage list were wrong in ways that matter for a physics-driven game and are corrected below. Sections
marked *Review* are new.

## What makes this game unusual to network

- **The world moves on rails, but not on the same rails everywhere.** The n-body orbits, the planets' spin, Fair
  Weather's spin and the monorail are all driven from the physics step. Their *inputs* are the same on every machine,
  but the step count isn't (a hitch drops steps on one machine only), the rounding isn't (`SimPosition` is kept in
  each client's own shifted origin frame), and the companion star is launched at a slightly different moment on each
  machine (`BinaryStar.Start` runs a frame or so after load). So the bodies must be *sent*, not merely recomputed;
  happily, fifteen bodies are a few hundred bytes.
- **Floating origin.** Each player's world is shifted to keep them near the origin (`EndlessManager`, in the physics
  step, on rigidbodies). Positions can't be sent in Unity world space; they must be sent relative to something both
  ends agree on.
- **Moving frames of reference.** Players stand on a spinning ring, ride a monorail, sit in a ship in orbit. The
  natural way to send a position is "this far from this body, in its turning frame" (the frames already exist:
  `IRotatingFrame` on `SpinHabitat`, `PlanetRotation` and `MonorailCar`, with `ToLocal`/`ToWorld` on the physics pose).
- **Speeds.** Orbits are hundreds of m/s; a small timing error is metres of error in world space but nothing in the
  body's own frame. Another reason to send frame-relative states.
- **Rigidbody physics on the client that owns it** (walking, jetpack, the ship) and several fixes that depend on it
  (vehicle frames, parking, levelling). A server-authoritative physics rewrite would throw that away.
- **Interpolated rigidbodies.** The codebase rule is "read and write `rb.position`, not the transform". Everything
  networked must be captured from and applied to physics poses, in `FixedUpdate`.
- **One of everything.** `EndlessManager.Awake`, `SpinHabitat.Start`, `Ship.PilotShip`, `GameSave`, `CatRescue`,
  `Autopilot` and `OrbitTeleport` each find *the* `Ship` and *the* `PlayerController`, and piloting switches the
  astronaut's GameObject off. Multiplayer means several astronauts and (later) more than one ship; that refactor
  comes before any packet is sent.

## Options

| | Netcode for GameObjects (Unity) | Netcode for Entities (Unity) | Fish-Networking | Mirror |
|---|---|---|---|---|
| Fits GameObjects + MonoBehaviours as the game is built | Yes | No (needs DOTS/ECS) | Yes | Yes |
| Client-owned physics (owner authority) | Yes (custom state sync; see below) | Server-predicted | Yes | Yes |
| Prediction and rollback built in | No | Yes | Yes (optional) | No |
| Custom serialization for frame-relative states | Yes (INetworkSerializable) | n/a | Yes | Yes |
| Relay and lobby (play across the internet without port forwarding) | Unity Relay/Lobby/Multiplayer Services, first-party | Same | Transport-agnostic, can use Unity Transport + Relay | Community transports, Steam, Epic |
| Multiplayer Play Mode (several players from one editor) | Yes | Yes | Works | Works |
| Maintained by | Unity | Unity | Community (active) | Community (active) |
| Licence | Unity Companion | Unity Companion | MIT | MIT |

Prediction and rollback don't help here whichever framework has them: they replay *their* physics, and the whole
point of this game's physics is that the owner's local simulation is the truth.

*Review: is NGO still right, given that the movement sync is custom anyway?* Yes. The custom part (frame-relative
state structs, the step clock, body snapshots, kinematic proxies) is the same work on any framework, or over raw
Unity Transport. What NGO adds on top is what would otherwise have to be written by hand: connection and player
spawning, object identity across machines, ownership and ownership transfer (the ship's pilot), RPCs, network
variables and lists for game state, late-join state delivery, Relay and Lobby integration, and Multiplayer Play
Mode. Raw Unity Transport would save nothing and cost all of that. The rule is: **use NGO for plumbing and game
state; never use `NetworkTransform`, `NetworkRigidbody` or `NetworkAnimator` for anything that moves with the world.**
Those sync world-space transforms and would fight the floating origin (a 1 km "teleport" every shift), interpolate
in world space (remote players would slide on the ring) and write transforms rather than physics poses. Also ignore
NGO's own tick/`NetworkTime` for physics; the game's clock is the physics step count (below). Use the client-server
(host) topology, not distributed authority: the host owns the bodies and the game state anyway.

## Recommendation: Netcode for GameObjects, owner-authoritative, frame-relative

1. **Netcode for GameObjects** with Unity Transport, and Unity Relay for internet play. It fits how the game is
   built (GameObjects, a handful of networked objects), it's first-party and supported in Unity 6, and the
   Multiplayer Center package already in the project points at it.
2. **Owner authority, not server authority.** Each player simulates their own astronaut and any ship they pilot, as
   today, and sends its state. It's a cooperative sandbox, not a competitive shooter; cheating isn't a concern, and
   it keeps every physics fix that exists. On every other machine that object is a **kinematic proxy** moved with
   `MovePosition`/`MoveRotation` to interpolated targets, the way `MonorailCar.Move` already moves the trains.
3. **Send states in a body's frame.** Each networked state is (reference frame, position and velocity in that
   frame, rotation in that frame, the physics step it was captured at). The receiver converts it into its own
   floating-origin world through the same frame. Remote players then stand still on a spinning ring instead of
   sliding.
4. **Shared step clock, host-owned bodies** (*corrected in the review*). The clock is the count of physics steps
   since the session began, not `Time.time`. The host is the only authority for the celestial bodies and sends their
   double-precision states a few times a second; clients keep integrating between snapshots for smoothness and adopt
   each snapshot. Every kinematic world object (planet spin, ring spin, monorail, elevator climbers) becomes a pure
   function of the step clock.
5. **Game state** (rescued cats, charted bodies, puzzle switches, the timed-mode clock) becomes host-owned network
   variables and lists instead of `PlayerPrefs`; the host saves it with `GameSave`.

## Review: what was wrong in the first draft

- *"Nothing about the bodies needs to be sent; only the clock does."* Wrong for three reasons, all in the code:
  `SimPosition` is stored in the shifted origin frame, so two machines round differently; `Maximum Allowed Timestep`
  is 0.333 s, so a slow frame on one machine drops physics steps there and nowhere else; and `BinaryStar` launches
  Ember from the sun's and the reference planet's positions at its own `Start`, which is a frame or two (a few
  steps) after load, so Ember's starting state differs by metres per machine. Any of these alone would need the
  snapshot-and-adopt scheme; together they make it mandatory. It costs almost nothing.
- *"Owner-authoritative NetworkTransform or custom."* Custom only, for the reasons above.
- *"The host re-sends the bodies' states every few seconds and clients blend any drift away."* Blending body
  positions is unnecessary and risky: anything anchored in a body's frame (`PlayerController` anchor, a parked ship)
  follows the body exactly, so a sub-centimetre adoption is invisible, while a slow blend keeps the body's velocity
  wrong for seconds. Adopt (snap) when the difference is small; snap and re-anchor when it's large (a hitch).
- *"A physics test per stage" as the last stage.* Tests come with each stage, and the first tests run with no
  network at all (stage 0).
- The stages started with installing packages. The most valuable first milestone needs no package: the step clock,
  the many-players refactor and a local "ghost" proxy that retires the frame-relative risk in one editor.

## Review: additional recommendations for this physics-driven project

### 1. The clock: a step counter, slewed, never `Time.time`

- Add a `SimClock` (a static, next to `Universe`): `Step` (long), `Time => Step * Universe.physicsTimeStep`, advanced
  once per `FixedUpdate` at execution order before `EndlessManager` (-1000), i.e. -1100. Everything that today reads
  `Time.fixedTime`, `Time.time` or accumulates `angle += speed * dt` reads or derives from `SimClock` instead:
  `PlanetRotation._angle` and `SpinHabitat._angle` become `AngularSpeed * SimClock.Time` (the double stays; the
  orientation is rebuilt from the angle already), `MonorailTrain.Place` uses `SimClock.Time + dt`, `SpaceElevator`'s
  climbers use `SimClock.Time`. Cosmetic uses (`CatPose` breathing, `StreetLamps`, HUD hold-until times) can stay.
- The host's `Step` is the truth. Each body snapshot and each player state carries the step it was captured at. A
  client estimates `hostStep + latency` and keeps its own `Step` within a step or two of it by slewing
  `Time.timeScale` between about 0.97 and 1.03 (NGO's time system does the same trick on its own tick); if it's more
  than, say, 50 steps out (a hitch, a debugger pause) it jumps and the bodies snap to the next snapshot. Never run
  extra `FixedUpdate`s by hand: the astronaut and ship physics live there too.
- **Pause.** `Frontend` pauses by setting `Time.timeScale = 0` and the controllers guard input with
  `Time.timeScale > 0` checks (`PlayerController`, `Ship`, `Autopilot`, `Flashlight`, `GrapplingHook`,
  `OrbitTeleport`, `ShipHUD`). In a session, the world can't stop for one player's menu. Split the two meanings:
  a `Frontend.MenuOpen` flag that blocks input and the cursor (what those checks actually want), and a real pause
  that only the host can trigger and broadcasts to everyone (all clients stop advancing `Step` together; the step
  clock makes this consistent). For a friends' co-op game "host pauses for all" is fine and is what cozy mode
  wants; the timed mode may forbid it. A client with a menu open simply keeps simulating with no input.
- **Saves carry the clock** (Majeric, 2026-10-02). Loading means restarting the game from the save, a new session,
  so without this the clock would begin at zero and every angle that is a function of it (planet spin, the ring,
  the monorail, the elevator climbers) would jump: the time of day would change across a reload. `GameSave` stores
  `SimClock.Step`, and loading sets it before anything moves; the per-body spin angles it saves today
  (`PlanetRotation`/`SpinHabitat._angle`) then become redundant. In a session the host loads, resumes the clock
  from the save, and joiners take it from the host as usual.
- **Time warp**, if it's ever added, must be a host-broadcast change of a shared step size, and every kinematic
  object must already be a function of `SimClock.Time` for it to be safe. Don't design for it now; just don't read
  Unity time anywhere that moves the world.

### 2. Bodies: host integrates, clients follow

- Keep `NBodySimulation` running on every machine (it gives smooth per-step body poses between snapshots, and the
  gravity everything else needs). The host sends, 2-5 times a second, for each body: name, `SimPosition`,
  `SimVelocity` as doubles (Ember included, by `starName`), plus the capture step. About 16 x 50 bytes: negligible.
- Snapshots must be expressed origin-free. Send positions relative to the sun's `SimPosition` (the host's origin
  offset cancels); the client rebuilds `SimPosition` from its own sun. Add `CelestialBody.Adopt(Vector3d position,
  Vector3d velocity)` next to `Launch` (which also resets the transform and is for spawning).
- On receipt the client integrates the snapshot forward from its capture step to the client's current step (a
  handful of steps of the same double-precision integrator, done in a scratch copy) and adopts the result. Under a
  centimetre of difference nothing else needs to know; over a metre, `PlayerController` already re-anchors when
  its frame drift exceeds 0.1 m, the parked `Ship` re-targets each step, and `GrapplingHook` anchors are local to
  the body. Test this with an induced hitch, not just by staring at it (stage 1 test).
- Don't let clients run `BinaryStar`'s launch and then fight the host: on a client, `BinaryStar.Start` still builds
  Ember (the object must exist with the right mesh, colour and light) but its state is whatever the first snapshot
  says. Simplest: the snapshot always includes Ember, and adoption overwrites the launch.
- Late joiners get a full snapshot on join before anything else is spawned for them; the joiner's `NBodySimulation`
  must not take a step from scene defaults with the host's players already placed (order: adopt bodies, set `Step`,
  then spawn proxies).

### 3. Floating origin and networked states

- Never a world-space position on the wire. A state is `{ frameId, localPosition, localVelocity, localRotation,
  step, flags }`, captured with `ToLocal(rb.position)`, `Quaternion.Inverse(PhysicsRotation) * rb.rotation` and the
  velocity relative to `VelocityAt(rb.position)`, all from physics poses in `FixedUpdate` (the same conversions
  `GameSave.Capture` already does; share the code).
- Frame ids: a `CelestialBody` by `bodyName` (Ember's is `starName`); a `MonorailCar` by (train, index), whose pose
  is an exact function of the step clock on both ends; a ship by its `NetworkObject` id. A body without an
  `IRotatingFrame` (the sun, moons that don't turn) is a non-turning frame: position relative to `body.Position`,
  velocity relative to `body.Velocity`, rotation in world axes.
- Every remote object's proxy must be registered with `EndlessManager.AddPhysicsObject` (as the monorail cars are)
  so the shift moves it; and since proxies are re-placed from frame-relative targets every step, a shift between
  samples is harmless anyway.
- NGO's `NetworkObject` spawn position is world space and meaningless here; spawn proxies at the origin and let the
  first state place them (teleport on the first sample, as `MonorailCar.Move`'s `teleport` flag does).

### 4. Choosing and changing frames

- Send in the frame the local controller is already using, so what's sent is what the owner's physics believes:
  `PlayerController` on ground uses `turningGround` (a `MonorailCar` first, else the ground's `IRotatingFrame`), in a
  cabin `_vehicle` (the ship last touched), otherwise `_referenceBody` (nearest surface). `Ship` uses the turning
  ground it's parked on, else the nearest body. Expose these as a `CurrentFrame` on each controller rather than
  re-deriving them for the network.
- The receiver interpolates in the *frame's local coordinates* between buffered samples (about 100-150 ms behind
  the newest, indexed by step), then converts to world with the frame's pose *now*. A remote astronaut standing
  still on the ring is then exactly still on the ring, whatever the latency. Extrapolate at most one step;
  beyond that hold the last local pose (holding still in the frame is the right guess on a ring, in a car, in a
  cabin).
- On a frame change (ring to ship, ship to planet, walking out of a monorail car), convert the proxy's *currently
  displayed* pose into the new frame and interpolate from there to the new sample. Don't try to convert old samples
  through old frame poses. The proxy's `Move` should carry `MonorailCar.Move`'s "teleport if the jump is absurd"
  guard, sized like its `jump` threshold, for the cases that still pop.
- Proxies are kinematic rigidbodies with interpolation on, moved by `MovePosition`/`MoveRotation` to the target for
  the end of the step, and they implement `IRotatingFrame` (as `MonorailCar` does, with `VelocityAt` from the
  interpolated motion) so a local astronaut can stand on, anchor to and measure speed against them. This is the
  single most reusable piece: the remote ship, the remote astronaut and the stage-0 ghost are the same component.

### 5. The shared ship

- **Ownership.** The pilot owns the ship's `NetworkObject`; on their machine it is today's dynamic `Ship`. Elsewhere
  it's the kinematic proxy above. Riders' states are sent in the ship's frame and applied to the proxy's pose, so a
  passenger in a ship flown by someone else stands where they stand, delayed only with the ship.
- **Taking the seat.** A request to the host; the host transfers ownership (`NetworkObject.ChangeOwnership`) and
  tells everyone. The new owner rebuilds the dynamic body from the last proxy sample: position, velocity, angular
  velocity in the frame, and the parked flag (a parked ship stays parked in its frame with no physics step in
  between). The old owner's `Ship` becomes a proxy; their astronaut is placed in the cabin exactly as
  `StopPilotingShip` does now. `Ship.PilotShip` must stop deactivating the astronaut: send a "seated in ship X,
  station N" flag so others see a pilot in the seat; locally the astronaut can stay switched off as today.
- **Landing, parking, docking** happen on the pilot's machine with the pilot's physics: no latency in the loop that
  matters. Other players see the landing ~150 ms late, which is fine. The `Ship`'s parking lock is state, not
  physics, for everyone else: "parked in frame F at local pose P".
- **Riders under thrust** are new physics: today the only astronaut in the cabin while it moves is in a coasting
  ship (`LeavePilotSeatTravelling`, `LeavePilotSeatInOrbit`), never one accelerating under someone else's thrust. A
  dynamic astronaut standing on a kinematic ship at several m/s² will slide to the back wall, which is realistic but
  unkind. Two options to prototype: ship stations *seat* a rider (locked to the ship, not simulated, like the
  pilot), and free riders get a cabin hold like `SpinHabitat`'s `airDrag` towards the ship's `VelocityAt`. Decide
  after stage 2's test shows how bad it is.
- **Collisions.** The remote ship's proxy is kinematic; it shoves a local astronaut (a doorway closing on someone
  is harmless). Astronaut proxies should *not* collide with local astronauts (layer matrix): no standing on heads,
  no blocking doorways, nothing to resolve. If a second ship ever exists, ship-ship collisions are off too.
- **Grapple.** `GrapplingHook` stores its anchor local to what it hit and pulls relative to that body's velocity, so
  hooking the remote ship proxy works unchanged. Forbid hooking other astronauts (they're on the no-collide layer,
  so the raycast should ignore them as well).

### 6. Kinematic world objects: confirm they're functions of the shared clock

| Object | Today | Needed |
|---|---|---|
| `NBodySimulation` / `CelestialBody` | Per-step double integration; `SimPosition` in the shifted frame | Host snapshots (rec. 2) |
| `PlanetRotation` | `_angle += speed * fixedDeltaTime` per step; base rotation from the scene at `Awake` | `_angle = speed * SimClock.Time`; base rotation is fine (same scene everywhere) |
| `SpinHabitat` | Same accumulation; steering from the sun's position (from the body sim) | Same change; steering is fine once bodies agree |
| `MonorailTrain` | `Time.fixedTime + dt` | `SimClock.Time + dt`; everything else is already a pure function |
| `SpaceElevator` climbers | `Time.time` in `Update`, transforms only, not rideable | `SimClock.Time` for consistency; low priority |
| `BinaryStar` | Launched from a slightly frame-dependent state | Overwritten by the first snapshot |
| `LiquidBody`, `HabitatAtmosphere` effects | Point functions of body poses | Nothing |

### 7. Physics between players: forbid by default

Allowed: standing, sitting and walking on the remote ship proxy and monorail cars; hooking the ship; two astronauts
in one cabin. Forbidden, by layers: astronaut-astronaut contact, hooking an astronaut, ship-ship contact, pushing
each other's ships. Nothing in the design (rescue animals, puzzles, stations) needs any of them.

### 8. The test suite for multiplayer

- **Stage 0 tests run in one editor, no network**: `PhysicsTests` gains a *ghost*, the proxy component fed by the
  local player's own frame-relative states with a 150 ms delay (a ring buffer, no sockets). Every existing test
  can then also check the ghost: on the pad, in the monorail car, in the cabin at 2 km/s across a floating-origin
  shift. This retires most of the frame-relative risk before a package is installed, and `tools/physics-tests.sh`
  runs it unchanged.
- **From stage 1, two processes.** The editor is the host and runs the test coroutine; the second player is either a
  Multiplayer Play Mode virtual player (quick on Majeric's machine) or a headless build started by the script
  (`-batchmode -nographics`, auto-joins localhost; better for the CLI flow `physics-tests.sh` already has). Either
  way the client runs a `TestBot` `NetworkBehaviour`: the host test drives it by RPC (teleport, walk, board, take
  the seat, `Thread.Sleep(1000)` to fake a hitch) and it reports its own local measurements back by RPC; the host
  measures its proxies. Both sides matter: "the bot didn't drift" and "the bot's proxy didn't drift".
- Key regression tests, each measuring in the right frame like the existing ones:
  1. *Remote stands on the pad*: bot idle on Fair Weather's pad; the host's proxy drifts < 0.1 m in the ring frame
     over 5 s and never moves against the floor faster than 0.5 m/s.
  2. *Remote rides the monorail*: the proxy slides < 0.05 m along the car through a stop and a run.
  3. *Passenger across an origin shift*: host flies at 2 km/s (as `LeavePilotSeatTravelling`); the bot stands in the
     cabin; both the bot's own floating origin and the host's shift; the bot reports < 0.2 m movement in the ship
     frame and the host's proxy of the bot stays in the cabin.
  4. *Frame handover*: the bot walks from the pad into the parked ship; the proxy never jumps more than 0.3 m in
     one step.
  5. *Pilot handover*: host parks; the bot takes the seat; the ship stays parked (< 0.1 m in the ring frame) and the
     host's astronaut stands in the cabin; then the bot lifts off and the host's proxy of the ship matches the bot's
     reported pose within 1 m in the ring frame.
  6. *Bodies agree after a hitch*: the bot sleeps 1 s; within 2 s every body matches the host within 1 m
     (sun-relative), the ring's spin angle within 0.01 degrees, and test 1 still passes throughout.
  7. *Late join*: the bot joins with the host's ship in orbit; within 3 s bodies, ring angle, ship and host
     astronaut match the host's within the tolerances above.

### 9. Game state, puzzles, saving

- Host-authoritative, shared: puzzle switches (solar array, elevator power, airlocks), rescued animals (a cat
  rescued by anyone sleeps in the shared ship; `CatRescue`'s rescued set becomes a `NetworkList` the host writes),
  charted bodies (the telescope is a ship station, so charts are the ship's), timed-mode clock, ship damage and
  repairs. Per-player: settings only. Requests to change state are RPCs to the host; clients render from the
  variables.
- Late join: NGO delivers network variables on spawn; the physics snapshot (rec. 2) and the ship's state must arrive
  first. Spawn the joiner beside the host's astronaut in the host's current frame (on the pad, or in the cabin).
- Saving: only the host saves. Extend `SaveData` with every player's pose (each already frame-relative), the shared
  state and Ember; loading a co-op save is "host loads, friends join". `GameSave.Capture/Apply` take one `Ship` and
  one `PlayerController` today; that's part of the stage 0 refactor.

### 10. Scope

Smallest valuable milestone: two players on Fair Weather's pad seeing each other stand still on the ring and ride
the monorail, over LAN (stage 1). The biggest risk to retire first is the frame-relative proxy across frames and
origin shifts, which stage 0 does with no network. Postpone: Relay/Lobby (a `NetworkManager` transport swap
later), more than one ship, ship stations beyond pilot, voice, any time warp.

## Revised stages, each with its test

0. **Single-player groundwork (no package).** `SimClock`; kinematic objects from it (rec. 6); `Frontend.MenuOpen`
   split from pause; the many-players refactor (a `Players` registry replacing the `FindObjectOfType<PlayerController>`
   calls, `EndlessManager`/`SpinHabitat` passenger lists that accept additions, `Ship.PilotShip` no longer assuming
   one astronaut, `GameSave` taking lists); the frame-relative state struct and the kinematic proxy with
   `IRotatingFrame`; the ghost. *Test:* all 8 existing tests pass unchanged, plus the ghost versions of stand-on-pad,
   ride-monorail and leave-seat-travelling (tolerances as in rec. 8); spin angles and monorail places after a faked
   hitch equal the closed-form values.
1. **Install NGO + Unity Transport; LAN host and join.** Step clock sync with slewing; body snapshots and adoption;
   remote astronauts as proxies; `TestBot`. *Test:* rec. 8 tests 1, 2, 6 and 7 in the two-process suite.
2. **The shared ship.** Ownership transfer, proxy ship as a walkable vehicle, riders in the ship frame, seated flag,
   parking as state. *Test:* tests 3, 4 and 5; plus decide the rider-under-thrust policy from what test 3 shows with
   thrust on.
3. **Shared state and saving.** Cats, charts, puzzle switches as network variables; host save/load; late-join spawn
   placement. *Test:* a bot rescues a cat and the host sees it asleep in the ship; host saves, both quit, host loads,
   bot rejoins to the same pad spot (frame drift < 0.1 m) with the cat still rescued.
4. **Internet play.** Relay and Lobby through the same `NetworkManager`; host pause broadcast; connection loss
   handling (a leaving pilot's ship returns to the host). *Test:* test 1 and 5 over Relay with 150 ms simulated
   latency and 2% loss (Unity Transport's simulator), same tolerances.
5. **Ship stations.** Telescope, communications, repair as seated states with RPCs; shared charts from the telescope
   seat. *Test:* the bot charts a body from the telescope seat while the host flies; the chart appears on the host.

## Risks and open questions for Majeric

- **Riders under thrust** (rec. 5): seats only, a cabin hold, or let them tumble? Needs a design call after stage 2.
- **Pause policy**: host-only pause for everyone, or no world pause at all in a session? Cozy mode suggests the
  former; the timed mode may want the latter.
- **One ship or one per player?** The design ("find the ship, parked at the top of the elevator") reads as one
  shared ship, which makes ownership transfer the important case and keeps ship-ship physics out. Confirm.
- **Where does a joiner appear** mid-session, and what happens to a player whose connection drops while piloting?
  (Proposed: the ship reverts to the host, parked if it was parked, coasting if not.)
- **Astronaut-astronaut collision off** removes standing on each other and physical blocking; any puzzle idea that
  needs two bodies pushing one thing would need a different mechanism (a switch each).
- **Determinism is deliberately not relied on.** If a future physics change (a different integrator, a variable
  step) makes clients' between-snapshot integration diverge visibly, the snapshot rate goes up; nothing else breaks.
- **Unknown until measured:** how visible a body adoption is while standing on a planet versus the ring, and
  whether `Time.timeScale` slewing shows on the ring's spin. Stage 1's hitch test is there to find out.
- **Package download** (`com.unity.netcode.gameobjects`, `com.unity.transport`, `com.unity.multiplayer.playmode`)
  still needs Majeric's go-ahead; nothing in stage 0 needs it.
