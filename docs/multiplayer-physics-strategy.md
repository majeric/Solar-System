# Multiplayer physics: the strategy

Written 2026-10-03, after the first two-player sessions (Multiplayer Play Mode, host plus one virtual player).
Builds on `docs/multiplayer-plan.md` (the framework and the frame-relative design); this is how the physics is
kept the same on every machine, what goes wrong today, and how it's tested.

## What the research says

- **Three ways to network physics** (Glenn Fiedler, [Gaffer on Games](https://gafferongames.com/tags/physics/)):
  deterministic lockstep (send inputs, everyone simulates the same), snapshot interpolation (send states, play them
  back with a delay) and state synchronisation (send states with velocities, extrapolate, smooth the corrections).
  Unity's PhysX is not deterministic across machines, so lockstep is out for anything that collides.
- **Snapshot interpolation**
  ([article](https://gafferongames.com/post/snapshot_interpolation/)): hold states in a buffer long enough to lose
  two packets in a row and still have something to interpolate towards (about 3 x the send interval, plus a frame or
  two for jitter). Linear interpolation shows a kink at every sample at low rates; Hermite interpolation, using the
  velocities sent with each state, is smooth. Extrapolation knows nothing about collisions: keep it short.
- **State synchronisation**
  ([article](https://gafferongames.com/post/state_synchronization/)): send velocities as well as poses, use a jitter
  buffer so states arrive evenly, and keep the visual correction separate from the simulation: an error offset that
  shrinks by a fixed fraction each frame (faster for big errors), so a correction never pops.
- **Players on moving bases.** Unreal's character movement replicates a character's position relative to the actor
  it stands on (its "movement base") for exactly this reason, and still struggles with fast platforms. Sea of
  Thieves is reported to run its crews on still copies of the ships and map their positions back. The lesson for
  us: a passenger's state belongs in the ship's frame, and the ship must never move under them by more than they're
  told it moves.
- **Space games** ([Luna Multiplayer for KSP](https://github.com/LunaMultiplayer/LunaMultiplayer/wiki/Interpolation)):
  vessels are sent relative to the body they orbit and replayed after a delay; most of its bugs come from players
  whose clocks (subspaces) disagree. The lesson: agree on the clock first.

## The principles for Heliopause

1. **Owner authority, never two simulations of one body.** Each player simulates their own astronaut; the pilot
   simulates the ship; the host owns the solar system and the shared game state. Everyone else shows a copy.
2. **Every state in the frame it lives in.** A ship by the body it's nearest (that body's turning frame); a
   crewmate in the cabin by the ship; a crewmate outside the ship by the body they're near. Never world space: each
   machine has its own floating origin.
3. **One clock, one start.** The solar system is deterministic given the same start and the same number of physics
   steps (the n-body integration is double precision, in a fixed order, at a fixed step). So everyone starts the
   world together and keeps the same step count; then the planets, their spin, Fair Weather's ring and anything
   timed by the step clock agree without being sent. The host's step count is the truth; the others slew their
   time scale a few percent to track it.
4. **Sender timestamps and a jitter buffer.** States carry the sender's clock; the receiver plays them back a fixed
   delay behind (about 3 x the send interval), interpolates with velocities (Hermite), and extrapolates only briefly.
5. **A followed ship's hull never moves faster than it says it does.** Its reported velocity (what an astronaut
   standing in it matches) is exactly its motion each step, corrections included; corrections are spread over time;
   a teleport is a last resort and always carries everyone aboard. A passenger's motion relative to the hull is
   kept as its own state, changed only by what their physics did to them (walls, a jump, the jetpack): measured
   afresh against the hull's reported velocity each step, it picked up the frame's change over the step, part of a
   g, and floated a passenger into the roof in seconds (found by the Follow test, 2026-10-03).
6. **Discrete game state is host-authoritative events.** Doors, the ladder, rescued cats, charted bodies, puzzles:
   any player asks, the host decides and tells everyone (the asker too), so all apply changes in the same order;
   a late joiner gets the current state on joining.

## What's done (2026-10-03)

- The lobby, roles, colours, launch, Steam and network discovery (`Assets/Scripts/Game/Multiplayer/`).
- Crewmates (`CrewSync`): pose in the ship's frame at 15 Hz, relayed by the host, 0.12 s behind.
- The shared ship (`CrewShip`, `Ship.Follow`): the pilot's state in the nearest body's frame at 20 Hz, stamped with
  the pilot's clock; the follower's hull velocity is its real motion; the turn rate is included.
- The door and ladder (`CrewDoor`).

## Why Player 2 still falls out of the ship

Reading the code against principle 5, three ways the hull can still move under a passenger without telling them:

1. **Letting go.** If no state arrives for 2 s (the host's editor hitching, a stall), the follower stops following
   and the ship becomes a free body with its own gravity and no pilot; when states return, it jumps back.
2. **Teleports beyond 3 m.** Any correction over 3 m teleports the hull. The passenger is carried only if the cabin
   test says they're inside it; standing by the door, on the ladder or half out of the box, they're left behind.
   At orbital speed, 3 m is a 2 ms timing error.
3. **Extrapolation, then a snap.** Past the newest state the follower extrapolates at most 0.5 s, then stops; the
   next state can be far off, and that's a teleport (2).

## The changes

- **Never let go while the session lasts:** dead-reckon (carry on at the last velocity in the body's frame) for up
  to 10 s; only a lost connection ends following.
- **Spread corrections:** the follower aims at the played-back pose, but moves towards it no faster than a set
  rate beyond the pilot's own motion (a fraction of the error per step); that motion is the reported velocity, so
  the passenger moves with it.
- **Teleport only when the first state arrives or the error is gross (over 50 m),** and carry everyone the ship
  holds: in the cabin, on the porch or the ladder, or standing on the hull (the player's own record of what they
  stand on), not just inside the cabin box.
- **Hermite interpolation** with the states' velocities.
- **Crewmates outside the ship** sent in the body's frame, not the ship's (so a crewmate on the ground or out on
  the jetpack stays where they are when the ship moves).
- **The clock:** a synchronised start (the host releases everyone's world at once, after all have loaded) and a
  step clock the others track by slewing their time scale; the host checks the bodies agree.
- **Shared game state:** rescued cats and charted bodies as host events, like the door.

## How it's tested

Physics that depends on the network is tested over a deliberately bad network: FishNet's latency simulator adds
latency, packet loss and reordering. Tests run in one editor in play mode: the game is one player, and **bots**
(extra FishNet clients in the same process) are the others, scripted to join, pick roles, send poses, fly a ship,
press doors. Each test asserts what a player would see:

- **Lobby:** joining, unique names, roles one each, ready gating, launch reaching everyone, leaving and the host
  leaving (the warning).
- **Relay:** a bot's pose arrives as a crewmate, in the right place, and is removed when the bot goes.
- **Door and ladder:** two bots pressing at once end the same on every machine.
- **Following a pilot:** a bot pilot flies a scripted path (accelerating, turning hard, stopping) over 100 ms of
  latency with 5% loss and reordering, while this player stands in the following ship's cabin: they must stay in
  the cabin, never move faster than a walk relative to its floor, and the ship's played-back path must stay within
  a set distance of the pilot's.
- **A stall:** the bot pilot goes quiet for 3 s mid-flight: the ship must carry on and the passenger stay aboard.
- **The clock:** after a synchronised start and a hitch on one side, the step counts and the planets' positions
  agree within a tolerance.

Run with `tools/network-tests.sh`. Non-networking physics stays with `tools/physics-tests.sh`.
