---
name: physics-tests
description: Run, read and write Heliopause's play-mode physics tests (tools/physics-tests.sh, PhysicsTests.cs) - running only the tests a change touches, telling a real failure from a known flaky one, and writing meaningful new tests. Use when a change touches physics, the player, the ship, vehicles or frames, or when adding a regression test.
---

# Physics tests

`tools/physics-tests.sh [name filter]` runs the tests in `Assets/Scripts/Game/Debug/PhysicsTests.cs` in the open
editor, in play mode, and prints each test's notes and PASS/FAIL. The filter is a substring of the test names listed
at the top of the class (`"ladder"`, `"Land hard"`, `"each station"`). Check nobody is playing and take the editor
first (`unity-editor-ops`). A test takes 7-40 s; the whole suite several minutes.

## When not to run them

Only when how physics works has changed: the player, the ship, vehicles, frames, gravity or contact code. New
buildings, pads, colliders, scenery or visuals are not a physics change, so no test (Majeric: "We don't need a
physics test if we haven't changed anything about how the physics works").

## Run only what the change touches

Majeric dislikes long runs. Pick the tests by what the code touches:
- the ship's door, ladder or parking: the walk-out/ladder test, the hard landing, leaving the pilot's seat on the pad
- stations or seats: "Sit at and leave each station"
- the elevator: the ride test, the dock autopilot, the airlock docking
- frames and gravity: the stand-still tests, the monorail, leaving the seat in orbit or travelling

Run the whole suite only when Majeric asks.

## Reading results

- Some tests are **known to be order-dependent or flaky**: check the to-do list's open bugs before blaming your
  change. "Land hard on a roof pad" fails when run alone, on committed code too; the pilot-seat test on the pad jolts
  about 5 s in now and then. Rerun a surprising failure once. Compare with the commit before your change if it still
  fails.
- A failure you didn't cause is a side bug: note it on the to-do list and move on.
- Report failures honestly, with the test's own numbers.

## Writing a test

- A coroutine added to the list with a plain-language name. `Note(...)` records measurements; `Check(cond, "what went
  wrong")` fails it. Measure against the frame that matters (the ship's, the habitat's `ToLocal`), not world space.
- **Set up at a standard site:** `TestSites.Place("fair-weather-pad" | "humble-abode-town" | "elevator-base" |
  "elevator-dock" | "humble-abode-orbit" | "deep-space", ship, player)` places the ship and/or astronaut on checked
  ground (no steeper than 12 degrees, nothing standing in the ship's space), moving with it; `TestSites.Report` says
  what it did. Most ship tests use Fair Weather's pad (the start). Never test on whatever the ship lands on (an agent
  kept dropping the ship onto trees; Majeric stopped it). Need a new place? Add a site to TestSites.
- Set up your own starting state (stand up from any seat, turn off the docking view, release anchors) so the test
  doesn't depend on the ones before it.
- Every bug fixed in physics, the player or the ship gets a test that would have caught it.
