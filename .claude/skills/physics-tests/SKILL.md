---
name: physics-tests
description: How Heliopause's play-mode physics tests were set up (the tests and tools/physics-tests.sh were deleted on 2026-10-31, so nothing runs today) - for setting up an approved test: standard sites, the reset, helpers, meaningful checks. Use only when Majeric has allowed a physics test; otherwise follow the testing rule in CLAUDE.md.
---

# Physics tests

**The tests are gone.** All automated tests and their scripts were deleted on 2026-10-31 (commit `e8272c1`; `461d43a` has them). Under the testing rule in `CLAUDE.md` no test is made or run without Majeric's express permission, an estimate, and a 5-minute cap. `tools/physics-tests.sh` and `PhysicsTests.cs` no longer exist (`git show 461d43a:<path>` has them). Ask Majeric before writing or running one; for changes to physics, put what to try under `test-<area>` on the to-do list instead. Everything below describes how the old suite worked, kept as a guide for setting up an approved test.

`tools/physics-tests.sh [--verbose] [name filter]` runs the tests in `Assets/Scripts/Game/Debug/PhysicsTests.cs` in
the open editor, in play mode. It prints one line per test as each finishes (`PASS name (12 s)`, or `FAIL name (12 s):
why` followed by that test's notes); `--verbose` prints every test's notes. The filter is a substring of the test names
listed at the top of the class (`"ladder"`, `"Land hard"`, `"each station|Dock"`). It takes the editor lock itself and
refuses while anyone is playing (`unity-editor-ops`). A test takes 10-60 s with its reset; the elevator ride and the
train only run when the filter names them.

## When not to run them

Only when how physics works has changed: the player, the ship, vehicles, frames, gravity or contact code. New
buildings, pads, colliders, scenery or visuals are not a physics change, so no test (Majeric: "We don't need a
physics test if we haven't changed anything about how the physics works").

## Run only what the change touches

Majeric dislikes long runs. Pick the tests by what the code touches:
- the ship's door, ladder or parking: the walk-out/ladder test, the hard landing, leaving the pilot's seat on the pad
- stations or seats: "Sit at and leave each station"
- the elevator: the ride test, the dock autopilot, the airlock docking
- the shuttle: "shuttle" (its docking, wings, jump and stair)
- frames and gravity: the stand-still tests, the monorail, leaving the seat in orbit or travelling

Run the whole suite only when Majeric asks.

## How a test starts (the reset)

Before every test the runner calls `Reset()`, wherever the last test left off or failed: everyone stood up from every
seat (`TestSites.StandUp`: both craft, elevator and train seats), docking views off, anchors released, the test camera
released, time at 1x, things a test made destroyed, the shuttle stowed out of the world (`ShuttleBerth.Stow`), the crew
ship parked on Fair Weather's pad with its door shut and the astronaut on foot beside it. It also waits for the game's
own start (`GameSetUp.Done`: the start seats the astronaut in the shuttle seconds in). So a test passes the same alone
and in the suite; if one doesn't, that's a bug in the reset or the game, not "flakiness".

## Reading results

- `SKIP` means what the test exercises is switched off today (`Skip("why")`), so it neither passed nor failed.
- The reset and `ParkAt` retry parking, so a ship that won't park is hidden from them on purpose: if you are working on
  parking, test it directly (the ladder and pad tests still wait once).
- A failure prints the test's notes under it: measurements, traces of walks that stalled, parking readings over time.
- Rerun a surprising failure once, alone. If it passes alone and fails in the suite, the reset is missing something:
  find what the earlier test left behind and add it to `Reset()`.
- A failure you didn't cause is a side bug: note it on the to-do list and move on.
- Report failures honestly, with the test's own numbers.

## Writing a test

A coroutine added to the `Tests` list with a plain-language name, written as set-up, act, check:

- **Set up at a standard site** with `yield return PlaceAt("<site>")` (TestSites: `fair-weather-pad`, `elevator-base`,
  `elevator-base`, `pad-space-elevator`, `layout-cell-<n>`, `terrain-seam`, `deep-space`, ...; it retries while a place builds and
  stops the test if it never can). The astronaut goes with the ship unless `player: false`: left on Fair Weather while
  the ship parks on Humble Abode, the floating origin stays with the astronaut, and the ship didn't park at the seam
  site that way. But the fine ground builds round the astronaut, over the planet's collider tiles. Never test on
  whatever the ship lands on (an agent kept dropping the ship onto trees; Majeric stopped it). Need a new place? Add a
  site to TestSites.
- **Helpers:** `ParkAt(site)` (PlaceAt, then waits for the crew ship to park, setting it down again up to twice: for
  tests that start from a parked ship rather than test parking), `Pilot(ship)` (into a craft's seat, from any other), `StandInCabin(ship)`, `PutPlayer(position, rotation,
  velocity)`, `Walk(target, up, seconds, name)` (fails with a trace if not reached), `Until(condition, seconds)`,
  `Seconds(s)`, `InShip`/`ShipLocal`/`UpOf` for ship space, `Shuttle`, `Planet`.
- **Checks:** `Check(cond, "what went wrong")` records a failure and the test stops at its next wait;
  `Require(cond, ...)` stops it at once (use it when the rest can't run without it). No `if (_failed) yield break`
  needed: the runner drives nested coroutines itself and stops at the first failure. `Note(...)` records measurements
  (shown on failure). Measure against the frame that matters (the ship's, the habitat's `ToLocal`), not world space.
- Don't tidy up at the end: the next test's reset does it. Anything a test creates goes in `_made` so the reset clears
  it even after a failure.
- Every bug fixed in physics, the player or the ship gets a test that would have caught it.
