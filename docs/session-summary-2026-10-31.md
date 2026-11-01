# Session summary, 2026-10-31

For other sessions picking up this work. Branch `larger-solar-system`; nothing pushed. Read the testing rule in `CLAUDE.md`
first: it changed how everyone works.

## The rule that changed everything

No test is created or run without Majeric's express permission and a time estimate. Nothing runs past 5 minutes; a test
still going at 5 minutes is ended and reported as cut short. A new feature gets at most a 5-minute test. Compiling and
`python tools/typecheck.py` are not tests (my reading, offered to Majeric, not yet confirmed). All 122 test files and the five test scripts
(`tools/*-tests.sh`) were deleted at Majeric's request. Timings: `docs/deleted-tests.md`. To restore any, use `461d43a`. Skills
still describe the old tests and need updating.

## Commits

| Commit | What |
|---|---|
| `461d43a` | Checkpoint of today's work, with every test still in it |
| `e8272c1` | The tests deleted |
| `cd93200` | The pause page's check for running tests removed |
| `e541bea`, `cd39477`, `428e7c5` | The testing rule, why it exists, and the 5-minute cut-off |

## Done, awaiting Majeric's look

- **Shuttle start:** berths on the pad beside the ship; the game starts on foot behind it (`ShuttleBerth`, `TestSites.StandBehind`).
- **Train windows:** 1.30 to 2.80 m, racks raised, walk-in train remade. Not viewed.
- **Boxes on the track:** the deck's sweep capped a concave shape, leaving a wall across the track at each run's end.
  `RailGraphs.ViaductDeck` is now a slab and two parapets. Low stretches still show two low walls with no ends.
- **Woods:** nine kinds built at run time (`LayoutWoods`, `WoodStands`, `WoodRecipes`, `WoodKit`). Sites: `wood-<kind>`.
- **Cell plans:** moved to `docs/journal/cells/`, with a journal page, `cell-plans.html`. Journal artifact not republished.
- Earlier items, each with a `look` or `fixed` to-do entry: shuttle landing, jetpack, auto-save, orbit caption, debug
  loading list, doors, destinations, seat targeting, Build and Run.

## Uncommitted

- **Night display** (`NightVision.cs`, `Hud.cs`): only the ground contour grid now; jitter cause found by reading the code:
  it mixed the physics position with the smoothed one. Unverified in play. To-do 86.
- **Navigation hologram** (`NavHologram.cs`): in the shuttle, only while the seat is on navigation (key 3). Compiled 22:03,
  not yet confirmed by Majeric.
- **Distant palms** (`WoodKit.cs`, `LayoutWoods.cs`): a code-built far palm in the woods only; Fair Weather and wild scatter
  keep cones. To-do 87.
- **Sun in the glass** (`SunShadowCaster.cs`, `VertexGlass.shader`, `bug-sun-in-glass-at-night`): `_SunHidden` dims the sun's two lights on
  the train's and shuttle's glass as it sets behind a body. Compiled, shader has no errors, not yet seen by Majeric.
- **`docs/deleted-tests.md`**, this file, and the to-do changes.

## Open problems

- **Thrown off the train** (`bug-thrown-off-train`): most likely the ground standing above the line near a river, which pushes
  the astronaut through the car. `RailTrain.Shield` now reaches 150 m. Boarding at a standstill at S 3530 still puts the
  astronaut out.
- **Ground over the line:** 41 of 9,105 surface rail points in 15 cells were over 1 m above the rails, worst 26 m. The bake
  treats points near a river bridge as a structure at any height, so a bridge in a cutting never gets its ground cut. The
  rail agent was stopped part way through this: **check what it changed before relying on it**, and whether a rebake finished.
- **River crossing, Cell 9303:** the deck is restored, but mostly buried until the ground above is cut.

## Waiting for Majeric

- Cell tuning step 1 (an edits file; the clipped station as the test case); which station clipped.
- Test speed: run maths tests outside Unity, a persistent play session, Enter Play Mode without a reload, a second
  headless Unity. Partly moot now the tests are gone. On the to-do list as `test-speed-*`.
- Clouds: `clouds-real-sky-light`. Recommended option 1, the real sky in place of the constant fill.
- Woods next: `woods-ground-cover`, `woods-far-ladder`, `woods-building-heroes`, `woods-rides-and-floors`, `woods-bamboo-leaves`,
  `woods-shadow-cost`.

## Leave out of commits

41 changed files in `Assets/GeometryNodes/Examples`: a `gn-examples` rebuild rewrote them, and the diff looks like
line-ending noise, though that's unverified. Also strays: `Assets/New Terrain*`, `Assets/Cats/LowPolyCat*`, `Downloaded/`,
`Reference/`, `.agents/`.

## What Majeric said about working

Hours went on testing and not progress. Build, compile, say "ready to test", and let Majeric look. They're interactive and
find real problems faster by playing than agents do by proving. Keep briefs short, with no lists of proof. Check an agent's
compile actually ran before saying a change is in: the hologram wasn't, and Majeric lost a relaunch to it.
