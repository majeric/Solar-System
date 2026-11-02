# Testing plan, if the tests come back

A plan, written 2026-11-01 at Majeric's request. Nothing is restored. The tests are in `461d43a`; their timings are in
`docs/deleted-tests.md`. The testing rule in `CLAUDE.md` still applies: nothing runs without Majeric's OK and a time
estimate, and nothing runs past 5 minutes.

## The idea

A test is worth having only if it checks something Majeric can't check faster by looking. So the tests take the things
nobody can see: orbits against predictions, what a second player's game does, whether every rail point clears every lake.
Majeric keeps what only eyes can judge: how a place looks, jitter, how a ride feels.

The old set took about 32 minutes in all (28.5 in play, 3.5 in the editor), before setup. This plan brings the regular set
to about 12 minutes of play tests in five compartments, and most days only one or two named tests run.

## Five levels, cheapest first

| Level | What | Time | Runs when |
|---|---|---|---|
| 0. No editor | `typecheck.py`, `layer-scan.py`, read-only checks of baked files | Seconds | Agents, freely (`typecheck.py` and `layer-scan.py` already are; a new check needs Majeric's OK) |
| 1. Maths outside Unity | Pure code run with Roslyn, as `geonodes-harness.py` does: rail alignment, junctions, way keys | Seconds, no lock | From the Test Queue |
| 2. Editor tests | NUnit tests on the baked world and Geometry Nodes | 1 to 30 s, plus a 10-15 s reload | From the Test Queue |
| 3. Play tests | The real scene, one compartment of 5 minutes at most | Minutes | From the Test Queue |
| 4. Majeric | The To test lists: looks and feel | Majeric's time | Majeric's choice |

Always use the lowest level that can catch the fault. A test at level 3 needs a reason it can't be lower.

## What comes back

### Play tests: five regular compartments

Times are the recorded medians, without setup. Setup was 10-15 s of reload, 9-13 s entering play, 30 s or more of fixed waits
and a world load nobody measured.

| Compartment | Tests | Time | Why it can't be left to looking |
|---|---|---|---|
| Network | All 17 bot tests: lobby, seats, door, clock, flight plan, follow, voice, crewmate, leave, warp | 62 s | Majeric can't be two players |
| Predictions | Coast matches, planned burn matches, warp on rails, navigation stays fresh, transfer planned, prograde burn, retrograde and normal burn | 174 s | Errors of a few metres in orbit can't be seen |
| Walking and seats | Stand still on a planet and on the pad; leave the seat parked, in orbit and travelling; roll in the cabin; walk out and climb the ladder; shuttle stair; sit by looking; fly from the chair; fall time | 137 s | Each of these starts and ends in a different frame, and these are the faults that recur |
| Flight and ground | Take off steers; park on the ground; a jump leaves the shuttle steerable; wall and turning; air drag; wing lift; hard landing; tile seam; fine ground's hole | 177 s | Numbers such as drag and lift |
| Docking and transit | Dock the shuttle; autopilot holds at the airlock and off the pad; monorail; choose a destination; run a train along its line, cut at 60 s | 180 s | Long to reach by hand |

Total: about 12 minutes for 50 tests.

### On request only

Too long for regular use, and Majeric rides these anyway: ride the elevator (3 min), ride the train to the next station
(2.3 min), the ship's airlock dock (1.1 min), landing on the elevator pad (32 s). Two long prediction runs: a low orbit and a
planned capture (4 min), and time warp around burns (2.7 min).

### Left out as redundant

| Test | Why |
|---|---|
| Cross a tile seam, sliding and walking | Same ground as the seam test kept |
| Dock at the space elevator | Covered by the shuttle dock and the autopilot tests |
| Fly from the chair taken by looking | Same path as "Sit by looking" and "fly from the chair" |
| Walk out and down the gangplank | Same door as the ladder test; the gangplank is what's left, and Majeric walks it every session |
| Land on Tansyport Pad | The old settlements are off, so it's skipped today |
| `name` and the misspelled "Follow" row | Not real tests: faults in the log the timings came from |

### Editor tests: by bake step, not by compile

Most world layout tests check baked files, so a code change alone can't alter their answer. They belong after the bake that
changes those files.

| Group | Runs after | Time |
|---|---|---|
| Heights, cells, climate, regions | That bake step only | 20 s |
| Rivers, lakes, shore | That bake step only | 3 s |
| Rail, corridors, tunnels, tiles | Rail bake or rail code | 35 s |
| Lanes, streets, seams, joins | Ways bake or ways code | 15 s |
| `ClaimRules` | A full re-plan only: one test takes 2.1 of the 3.4 minutes | 2.1 min |
| Geometry Nodes engine (194 tests) | Engine code changes | 4 s |
| Rail, train and tile parts (46 tests) | Their graphs change | 1 s |

Group times are rough sums of the file times in `docs/deleted-tests.md`. Of the 207 Geometry Nodes content tests, bring back
the rules (grounding, walkable, colliders, boundaries). Leave out tests that pin a model's numbers, such as most of the 34
ship tests: they fail whenever the art changes, and Majeric's eye is the check there. Restore one when its area is being
reworked and needs it.

## How a test gets picked

1. **Start from the feature.** Every run answers one question: "we just solved X; does it hold?" The Test Queue entry says
   so: its goal, and the feature it covers.
2. **The smallest test that answers it.** One named test first. A compartment only for shared code, such as the player
   controller or floating origin. This is coarse selection by area: a small map from folders to tests is enough, without
   code-coverage tooling.
3. **Fall back on the compartment run.** Selecting tests can miss a fault, so Majeric can run all five now and then.
   About 12 minutes, in five sittings or fewer.
4. **Don't test what Majeric is about to look at.** If it's a To test item, it isn't also a test.

| What changed | Test |
|---|---|
| `Game/Controllers` player or ship code | The named test for the behaviour; Walking and seats if it's shared |
| `Navigation` | Predictions |
| Networking | Network |
| Baked layout | That bake step's group |
| Geometry Nodes engine | The engine tests |
| New geometry, colliders, places, visuals | None: To test list (Majeric, 2026-09-30) |
| Shaders, lighting, looks | None: To test list |

## Rules that keep it cheap

- **Agents queue, Majeric runs.** An agent adds an entry and moves on. It doesn't wait, and it doesn't run anything.
- **One failure, one look.** A failed test gets read once and either fixed or put on the to-do list. No rerunning to see if it
  passes this time.
- **Flaky tests come out at once.** A test that fails with no change goes on a quarantine list with an owner and a date, and
  doesn't run until fixed. If nobody has fixed it by the date, delete it. A flaky test ate much of the 90-minute rail run.
- **A new test must say what fault it catches and why looking won't.** One test for a feature, under 60 s as a target, 5
  minutes at most.
- **A test that changes whenever the content does gets deleted.**

## Before anything is restored

1. **Fourteen open bugs are in the tests or their sites.** Restore a test only once it passes on today's world; otherwise
   rewrite it or leave it out:
   `bug-test-site-moves-dont-stick`, `bug-testsites-flatclear-underwater`, `bug-pad-tansyport-site-stale`,
   `bug-tansyport-pad-test-stale`, `bug-layout-tests-ground-and-plot-fronts`, `bug-three-layout-tests-failing-not`,
   `bug-layout-tests-failing-with-join`, `layout-tests-after-rail`, `rail-new-way-joins`,
   `bug-network-test-the-pilot-goes`, `bug-pad-seat-speed-spike`, `bug-ship-live-ladder-section`,
   `gn-tests-envelope-live`, `bug-seam-walk-on-fine-ground`.
2. **Cut the setup.** It often costs more than the tests. Run a compartment in one play session and drop the fixed sleeps
   (`test-speed-persistent-session`), and move maths out of Unity (`test-speed-pure-dotnet`).

## Order

Each step is Majeric's call, and each stops if it doesn't pay.

1. Test Queue window (built; see below).
2. Network compartment: nobody can check it by hand, and it's a minute long.
3. Predictions compartment.
4. Editor groups for rail and ways, as bakes are where faults land most.
5. Walking and seats, then Flight and ground. These could shorten the shuttle stops of Majeric's hand run.
6. Docking and transit, last.

## The Test Queue

**Options looked at:**

| Option | Gives | Lacks |
|---|---|---|
| Unity's Test Runner window alone | Ticks, Run Selected, results | Goals, order, a queue from agents, Auto, play tests of ours |
| The to-do list | Goals and order | Can't run anything |
| A small window on top of Unity's test runner, fed by agents | All of it | About 300 lines to keep |

Picked the third: Unity runs the tests, and the window only holds the list.

**How it works:** Heliopause > Test Queue. Agents add with `python tools/test-queue.py add`, and each entry must give its
goal, the feature just solved, the tests and a time. Majeric drags to re-order, deletes one, or clears the list.

- **Manual:** tick tests, press Run ticked.
- **Auto:** turning it on first shows what's waiting and the total time. Agreeing is Majeric's OK for those entries only
  (Majeric, 2026-11-01: "Only entries I've seen"), as the testing rule now says. Anything added later shows as held and
  waits for the next OK. While the window is open, Auto runs the agreed entries from the top, one at a time, whenever nobody
  is playing, compiling or holding the editor lock. It stops at the first failure, goes back to Manual when the agreed
  entries are done, and starts in Manual after every editor restart.
- **Limits:** the 5 minutes is per test: no entry over 5 minutes is accepted, and each is cut at 5 minutes. A single test
  that hangs can't be cut until it returns, because editor tests share the editor's thread.
- **Play tests:** they can queue but won't run until a play compartment is restored; the window says so.

## Sources

- [Automated Testing of Gameplay Features in 'Sea of Thieves' (GDC 2019)](https://gdcvault.com/play/1026366/Automated-Testing-of-Gameplay-Features): Rare built the game with automated gameplay tests, and the talk covers how much coverage to aim for and how to keep tests reliable. Only the listing was read, not the talk.
- [Unity Test Framework: TestRunnerApi](https://docs.unity3d.com/Packages/com.unity.test-framework%402.0/api/UnityEditor.TestTools.TestRunner.Api.TestRunnerApi.html) and [Filter](https://docs.unity3d.com/Packages/com.unity.test-framework%402.0/api/UnityEditor.TestTools.TestRunner.Api.Filter.html): running tests from code by name, pattern or category.
- [Regression test selection research](https://arxiv.org/pdf/1810.05286.pdf): selecting by module is coarse but workable, and selection can miss faults.
- [KubeVirt: squash the flakes](https://sfscon.it/wp-content/uploads/2023/11/1699290781662squash-the-flakes-SFSCon-2023-Bolzano-Italy.pdf): quarantine flaky tests early, and only for as long as needed.
- [Flaky test quarantine and test impact analysis guide](https://qaskills.sh/blog/flaky-test-quarantine-test-impact-analysis-guide-2026): a tracked quarantine list with owner and expiry, with full runs kept up.
