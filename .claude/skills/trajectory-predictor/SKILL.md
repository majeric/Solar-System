---
name: trajectory-predictor
description: Use and change Heliopause's trajectory predictor (TrajectoryPredictor, Assets/Scripts/Game/Navigation/Trajectory*.cs) - its sun-relative frame, the half-step velocity rule, the burn frame, Capture versus Solve threading, the refresh rule, its cost, and the cost and limits it was tested to (its tests were deleted on 2026-10-31). Use when drawing, planning burns or flying the autopilot from a prediction, or when editing the predictor.
---

# The trajectory predictor

`TrajectoryPredictor.Predict(ship, seconds, burns)` steps the solar system forward (it is deterministic) and returns a
`Trajectory`; `TrajectoryPredictor.Current` is the live one for the ship the player is in. Types and doc comments:
`Assets/Scripts/Game/Navigation/Trajectory.cs`; maths: `TrajectoryPredictorSolver.cs`; refresh:
`TrajectoryPredictorRunner.cs`.

## The frame

- `TrajectoryPoint.Position` / `Velocity` are **relative to the sun at that point's moment** (the sun moves: Ember pulls
  it). `BodyPositions` (via `BodyAt(point, body)`) are the same, `Bodies.Length` per point; the sun's entry is zero.
  The floating origin can't touch any of it.
- `Time` is seconds from the prediction's start; `StartTime` is the `GameClock.Now` of the step it started
  from. `SampleAt(t, ...)` gives a smooth state between points.
- `Dominant`: the deepest sphere of influence the point is in (Laplace's, capped at half way to the primary so a twin
  doesn't swallow its partner). `Primary`, `SphereOfInfluence`, `Mu` (G·M), `SurfaceRadius` per body.
- Apsides: every one in `Periapses` / `Apoapses`; `PeriapsisIndex` / `ApoapsisIndex` are the first of each in the last
  stretch under one dominant body after the last burn. `ImpactIndex` / `ImpactBody`: the first point at a surface
  (the prediction stops there).

## The ship's pull is not the bodies'

Since 2026-11-11 the ship (and the astronaut) is pulled a quarter harder than the bodies pull each other: `Gravity.CraftScale`.
The solver steps the bodies with their plain `Mu` and the ship with the scaled one, and the `Mu` a `Trajectory` hands out is the
scaled one, since the navigation uses it for the ship's apsides, circular speeds and transfers. For the pull on the ship use
`NBodySimulation.CraftAcceleration`; for a body's own acceleration, `CalculateAcceleration(body.Position, body)` as before.
Checked 2026-11-11: coasting 61 s in low orbit, the ship was 0.31 m from its prediction.

## The half-step rule (the one that bites)

The game steps semi-implicit Euler (velocity first, then position): a rigidbody's or body's velocity trails its
position by half a step. Bring it forward before using it with a position: `v + a * dt / 2` for the ship
(`NBodySimulation.CraftAcceleration(rb.position)`) **and** for the body (`CalculateAcceleration(body.Position,
body)` on `SimVelocity`). The predictor's `Capture` does it. Forgotten, a burn worked out from the real ship pointed
0.006° off and the flights parted 1.5 m in two minutes; done, they agree to 0.08 m. The pattern is in
`TrajectoryTests.BurnMatches`.

## The game clock and the time warp

Game time is `GameClock.Now`, never `Time.fixedTimeAsDouble`: the time warp (`TimeWarp`) passes time on rails, stepping
the n-body and the coasting ship many times a physics step with the physics engine off, and Unity's clock never sees
it. Burn times, the autopilot, the predictor and CrewPlan read GameClock. Anything new that steps itself each physics
step must either skip on `TimeWarp.OnRails` and offer an `AdvanceOnRails(seconds)` (as PlanetRotation and SpinHabitat
do), or keep its own clock and be skipped forward (`AsteroidBelt.Skip`). Tests: `TimeWarp.Force(factor)`.

## Burns

`Burn.DeltaV` is radial, normal, prograde round the dominant body at the burn: prograde along the velocity relative
to the body, normal along r × v, radial square to prograde in the orbit's plane, outwards (so the three are at right
angles even on an eccentric orbit). `BurnVector` turns one into a world Δv, `BurnComponents` the other way,
`BurnAxes` gives the axes. What `Burn.Time` counts from: see Trajectory.cs (it may become an absolute clock). The
prediction applies each burn instantly and keeps two points at its moment (before and after; `BurnIndices` holds the
after one). `Apsides(r, v, mu, ...)` is Kepler from a state, for quick checks.

## Threading and refresh

- `Capture(ship, seconds, burns)` copies the scene: **main thread only**, about 0.25 ms. `Solve(snapshot)` uses only
  the copy: any thread. `Predict` is both on the calling thread.
- The runner refreshes `Current` every `RefreshInterval` (0.25 s) on a `Task.Run` while someone sits at the
  Navigation station or something has read `Current` in the last 2 s. The hologram reads it every few frames whenever
  the camera is near it, so it keeps refreshing while the astronaut is anywhere in the cabin.
- From an eval, statics are a copy: read the runner's fields (`FindFirstObjectByType<TrajectoryPredictorRunner>()`:
  `Refreshes`, `LastCaptureMs`, `AverageSolveMs`, `LastPoints`, `LastSteps`, `Latest`).

## Cost (editor, 14 bodies, 30 minutes from low orbit round Humble Abode)

About 18 ms on the worker per refresh (about 8.5 ms the bodies' paths, the rest the ship's 1,300 steps); about 675
points. 18 ms on the main thread would hitch: never call `Predict` every frame (previews while dragging a burn: Capture,
then Solve on a task). Each refresh allocates about 0.6 MB.

## Tests (deleted)

**Gone since 2026-10-31** (`e8272c1`; `461d43a` has them): `tools/trajectory-tests.sh` and `TrajectoryTests` no longer exist. No test is made or run without Majeric's express permission, an estimate and a 5-minute cap (testing rule, `CLAUDE.md`). The text below records what the old tests checked and the figures they reached, as targets if an approved test is ever set up.

(Old) `bash tools/trajectory-tests.sh [filter]` (part of a name; several joined by |). It holds the editor lock, compiles,
opens LargeSolarSystem if another unchanged scene is open (and puts it back), plays, runs `TrajectoryTests`, stops.
Each test sits the astronaut at Navigation at a standard site and lets the ship coast with nobody flying:

- low orbit round Humble Abode, 2 minutes against the prediction (0.15 m at 120 s; limit 1 m), apsides found, and a
  150 m/s slow-down predicted to hit the sea within 1 m of its radius;
- a 100 m/s prograde burn planned 5 s ahead and the same burn given to the real ship (0.0000°, 0.08 m at 120 s);
- deep space, the sun dominant (0.73 m at 120 s; limit 2 m);
- the refresh rule and its cost (worker refreshes, main thread under 1 ms, stops when unseated and unread).

Not physics tests either way: a predictor change would not have called for the physics suite.

## Rough edges

- Impact is at the sea radius (or the body's radius), not the terrain: on Humble Abode the ground is 200-300 m higher,
  so an impact is predicted a little late. Fair Weather can't be hit.
- Air drag uses a pressure-by-radius table sampled once per body from `Surroundings.AirPressure`; Fair Weather's
  inner air and water drag are not modelled.
- About 0.6 MB of garbage per refresh; a cache of the bodies' paths across refreshes would roughly halve the cost.
- Apsides of a near-circular orbit are real but jumpy as markers.
