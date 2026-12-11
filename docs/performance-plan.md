# Performance plan: a solid 60 fps (2026-11-10)

Majeric, 2026-11-10: "I shouldn't be hitting these rendering performance walls... I want you do a deep dive into finding
ways of improving this game so that I can get a solid consistent 60fps out of the game."

This is the result of that deep dive: six research passes (the draw path, the GPU's frame, the main thread and hitches,
other games, Unity 6, and the project's own history), merged and checked. **Nothing was run for it**: no play, no
profile, no build. Every saving is an estimate unless it carries a date, when it is an earlier measurement. The detail
behind each line is in the session notes folder, files `perf-deep-A` to `perf-deep-F`.

It sits beside `docs/rendering-architecture-review.md`, which stays the authority for how things are drawn. This plan
orders the work across rendering, the main thread and settings.

## Results

1. **Why a game like WoW doesn't hit these walls.** Its world is fixed and prepared ahead of time: the models, their
   far levels and what can be seen from where are all worked out before the game ships, so each frame does very little
   thinking. Heliopause builds its world as you move, and then works much of it out again every frame. The fix is one
   habit applied everywhere: **work a thing out once when a cell is built, not once every frame.**
2. **Part of the wall is the editor, not the game.** The editor ran 20.1 ms where the built game ran 10.9 ms at the
   same view (2026-11-03). In the editor's dips over the last three days, the main thread was the limit in 305 of 307
   captures. With the Scene view showing, the editor also walks and draws the landscape a second time (inferred from a
   profile's call counts).
3. **The built game was inside 60 fps when last measured** (8.9 and 10.9 ms at a farm, 2026-11-03, held by the graphics
   card). Nothing since is measured: not the 1 km rule, not a city, not the towers. A city centre is my estimate of the
   worst place, at 3 to 4 million triangles.
4. **There is real waste to remove, most of it cheap.** The ten changes in stages 1 and 2 need no change to the look
   and no new technology. The costly options (GPU-driven drawing, far proxies) come last and may not be needed.
5. **"Consistent" needs its own work.** Hitches are separate from the average: cell swaps of 24, 30, 55 and 408 ms were
   logged, and physics spikes to 45 ms.

## Measured: M1, the built game at city 8 (2026-11-10)

One run with Majeric's OK, cut at its 5 minute limit after the flight was written. Built game, 1920x1080, vSync off, camera
over cell 6776. **It ran at night** (sun -0.72): the logger's wait for the sun fell short, so the sun's shadows are not in
these numbers. The pictures are too dark to show the city; the tile counts say it was there.

| View | Frame mean (95th, worst) | Main thread | GPU | Draws | Triangles | Tiles drawn |
|---|---|---|---|---|---|---|
| The low hold (asked for 3 m up; the day run's picture shows it far higher, see below) | 10.5 ms (12.0, 33) | 9.9 | 7.9 | 433 | 3.31M | 11,620 in 511 calls |
| 150 m up, 15 degrees down | 8.7 ms (9.8, 12) | 7.7 | 4.9 | 316 | 3.05M | 5,467 in 178 calls |
| Flying 20 s at 60 m/s | 10.8 ms (15.8, 114) | 9.7 | 6.8 | 373 | 2.41M | |

- **The city holds 60 fps on average in the built game, at night.** By day the sun's shadow pass comes on top (1.5 ms of
  GPU at a bare pad, 2026-11-03; unmeasured here).
- **The main thread is now the limit, not the graphics card**: 9.9 ms against 7.9. At the farm on 2026-11-03 it was 6.1
  against 8.6. So the stage 3 pixel options would gain nothing here yet; stage 2 comes first.
- **Not consistent when flying:** 74 of 1,858 frames (4%) ran over 16.7 ms, 9 over 33 ms, the worst 114 ms. Standing
  still, 14 of 1,436 ran over.
- 191 cells were built round the camera. The builders' own report: 16.3 ms a cell on average, walls the largest part
  (6.8 ms), and one step of 227 ms (cell 9259, "Track 2").
- Estimates against this: triangles (3 to 4M) held at 3.3M; GPU (10 to 13 ms) was too high, at least at night; cells in
  reach (140) was low. What the main thread's 9.9 ms is made of is not measured; standing drew twice the tiles of the
  150 m view and cost 2.2 ms more, which fits the tile walk without proving it.

Files: session notes folder, `perf-m1` (`m1.tsv` a row per frame, `player.log`).

## Measured: the same run by day, the old walk against the new (2026-11-11)

One run with Majeric's OK, 269 s, not cut. Built game, 1920x1080, vSync off, over cell 6776, sun 0.28 and daylight. Each
view was held with the new walk, then with the old one (`LayoutTiles.Legacy`), so the pairs share the place and the sun.

| View | Walk | Frame mean (95th) | Main thread | GPU | Draws | Triangles | Tiles |
|---|---|---|---|---|---|---|---|
| Low hold | old | 10.6 ms (11.9) | 9.5 | 9.1 | 684 | 4.42M | 11,606 |
| Low hold | new | 9.6 ms (10.9) | 7.7 | 8.2 | 684 | 4.43M | 11,606 |
| 150 m up | old | 8.6 ms (9.5) | 7.3 | 4.9 | 355 | 3.44M | 5,497 |
| 150 m up | new | 8.2 ms (9.0) | 6.5 | 5.7 | 358 | 3.48M | 5,497 |
| Flying 15 s at 60 m/s | new | 9.4 ms (13.2; 99th 25; worst 47) | 8.4 | 6.2 | 439 | 2.88M | |

- **The walk itself: 2.59 ms down to 1.26 ms at the low hold, and 1.36 down to 0.75 ms at 150 m** (the stopwatch,
  `LayoutTiles.WalkMs`). The frame followed: 10.6 to 9.6 ms, and 8.6 to 8.2 ms. What is left of the walk is not the
  per-tile sums but about 500 calls handed to the engine, each copying its matrices (inferred). The shader route would
  not remove those calls either; fewer, larger calls or lists kept on the graphics card would.
- **By day the low hold draws 4.4M triangles**, over the 3M budget, against 3.3M at night: the sun's shadow pass adds
  about 1.1M triangles and 250 draws. The frame still holds: 9.6 ms.
- **Which place this is, I can't confirm.** The pictures show open country with a hamlet from well above the ground at
  both holds: no towers in frame, and the "3 m" hold is not at street level (it may be standing on the tallest tower's
  roof, looking out of the city). The tile counts match the night run's, so both runs measured the same views.
  The landscaping session has since checked the plan: 6776 is city 8's tower park, with five sky towers. So both runs
  most likely looked north out of the park with the towers beside or behind the camera, which means **the heaviest view,
  towers in frame, is still unmeasured**, as is a true street-level one. The next run takes pictures facing each way.
- **Flying: 42 of 1,593 frames (2.6%) over 16.7 ms, 2 over 33 ms, the worst 47 ms.** The night run had 4%, 9 and 114 ms,
  with 28,936 warnings on the main thread; this run logged none.
- **The slow flying frames are not the builders' budgeted steps.** Each is 22 to 47 ms of main thread with the four
  builders' own time near nothing in that frame. They come two to four together, a few frames apart, in the second or so
  before each ground swap, about every 100 m flown. Something the ground's round sets going runs outside the budget's
  count. Not yet named: it needs one profiled flight.
- The builders' own report: 13.4 ms a cell on average (16.3 at night with the warnings), walls still the largest part
  (5.5 ms); slowest single step 30 ms (a rail bore), where the night run had one of 227 ms.

Files: session notes folder, `perf-m1day` (`m1day.tsv`, two pictures, `player.log`).

## Measured: the capital, with the flight profiled (2026-11-11)

Majeric: "The city around the space elevator base is a pretty good test location." One run, 232 s, a development build
with the Profiler recording the flight, so its frame times run higher than a normal build's and are not for comparing
with the runs above. Camera over park cell 10047 (126 m from the elevator's base), facing 212 degrees, sun near noon.
The first try, at the `elevator-base` test site, was cut at 5 minutes with nothing recorded: the site found no flat,
clear ground, and the logger now gives up on a place after half a minute.

| View | Frame mean (95th, worst) | Main thread | GPU | Draws | Triangles | Tiles |
|---|---|---|---|---|---|---|
| The low hold: 3 m over the elevator base's roof (it stands at cell 10047's middle), terraces ahead | 9.1 ms (10.0, 18) | 9.0 | 6.4 | 650 | 3.12M | 9,934 |
| 150 m up, over the city | 8.4 ms (9.1, 10) | 8.2 | 6.0 | 504 | 2.91M | 9,041 |
| Flying 12 s over the city at 60 m/s | 11.6 ms (17.6, 73) | 11.5 | 6.2 | 533 | 3.46M | |

- **The towers draw in a built game**: the picture facing south shows them. That settles the doubt from the 6776 runs.
- **Standing still, the city holds 60 fps with room**, even in a development build.
- The low hold stood on the elevator base's roof and ramp, not in a street (landscaping: the base is a landmark of its
  own, outside the cell plan). A true street-level view between terraces is still unmeasured.
- In the picture facing south the nearest tower has a dithered second outline beside its upper part. Not explained: it
  may be a far level or stand-in mid-dissolve (rendering's distance rules), and the tiles' new walk isn't ruled out
  until it is compared with `LayoutTiles.Legacy` on.
- **Flying, the slow frames have several owners, not one.** Of the 30 frames over 20 ms in the recording (`SlowFrames`):

| What led the frame | Frames | Size |
|---|---|---|
| Physics (`PxScene.simulate`) | 8 | 10 to 18 ms each, where a usual frame spends 0.6 ms |
| Garbage collection | 6 | 5 to 8 ms |
| A builder step past its budget (`LayoutEdges.Step`) | 4 | two of 20 and 22 ms |
| The main thread waiting on a job (`WaitForJobGroupID`) | 2 | 10 and 25 ms |
| One-offs: the tile walk (15 ms, once), a tile dissolve-in (8 ms), the clouds (7 ms), the origin shift (4 ms) | 5 | |
| No single cause over 3 ms | 5 | |

- **Physics is the largest single owner**, and it is outside the builders' budget, which is why the earlier run showed
  slow frames with the builders idle. What makes the physics step jump is not yet known; the likely cause is new cells'
  colliders joining the scene (inferred).

Files: session notes folder, `perf-capital2` (`capital.tsv`, `slowframes-capital.txt`, seven pictures, `capital-fly.raw`).

## The flying stalls: what they are and the proposed order (2026-11-11)

From two read-only investigations (Majeric: "Can you do both with 2 agents?"), one on which colliders exist and when, one
on how a round of cells is built and shown, and from the capital flight's recording. Nothing was changed for this. Their
full plans are in the session notes folder: `perf-colliders-plan.md` and `perf-swaps-plan.md`.

**Findings**

1. **The swap itself is small.** Under 2 ms over the capital, 3.2 ms median in the editor. The slow frames come about one
   per fine cell while a round builds, with the ground builder at 0.2 ms in them. The cost is work outside the builders'
   budget.
2. **Every streamed collider is a shape on one moving body, the planet** (it is moved and turned every physics step:
   `CelestialBody.cs:94`, `PlanetRotation.cs:89`). When a cell's colliders come in together, the next physics step pays:
   10 to 18 ms in 8 frames of the flight. In those frames the worker threads were idle, so it is the main thread's own
   work inside the step. What exactly it does there is inferred, not proven.
3. **Garbage collection**, 5 to 8 ms in 6 frames: the cells' worker threads allocate 6 to 10 MB a cell.
4. **The planet re-cuts whole collider tiles after every swap** (24 tiles, each a twenty-fourth of the planet), their
   meshes made on the main thread: 1 to 2.7 ms a frame, several frames.
5. **Border cells' colliders are baked on the main thread**, about 4 ms each; edge colliders are cooked as they are
   added, the likely cause of the two builder steps of 20 and 22 ms.
6. **The main thread waited 10 and 25 ms on a job in two frames** with no worker showing work. Not named; it fits a
   collection stopping every thread.
7. **Colliders today:** about 140 fine-cell ground colliders out to 1 km and about 50 border cells; everything standing
   within 300 m has its collider (a farm cell roughly 20 to 150, a city cell roughly 100 to 400, an estimate); 48 trunk
   capsules within 40 m of the player and the crew ship.

**Proposed order, one change at a time, each measured with the capital flight**

Stage A changes no behaviour:

| # | Change | Saves (estimate unless said) | Whose | Check |
|---|---|---|---|---|
| A1 | Border cells' colliders baked on a job, as fine cells' are | About 4 ms a border cell (measured) | Shared builder | The flight |
| A2 | Automatic mass and inertia off on the planets' bodies, which are moved by hand and never need them | Perhaps the 10 to 18 ms physics jumps; perhaps nothing | Planets | Stand at a town, land at a pad |
| A3 | Colliders brought in a slice a frame, nearest first, not a cell's worth at once; the edges' gather after a swap spread the same way | The rest of the physics jumps | Shared builder | The flight |
| A4 | Less garbage: the cells' workers reuse their arrays; log strings built only when logging | The 5 to 8 ms collections | Shared builder | The flight |
| A5 | The planet swaps one re-cut tile a frame, its mesh made on the worker; later 96 tiles in place of 24 | 1 to 2.7 ms a frame, then about a quarter of each re-bake | Planets | Park across a tile seam |
| A6 | Edge colliders baked on jobs | The 20 ms builder steps | Shared builder, Geometry Nodes output | The flight |

Stage B is Majeric's collider rules (2026-11-11), a change in behaviour, so each step names its physics checks:

| # | Change | Notes |
|---|---|---|
| B1 | Every collider tagged large or small (3 m, the distance rules' class) | No behaviour change on its own |
| B2 | Flying: only large colliders, within 300 m of the craft. On foot: small ones within 250 m | Proposed switch: flying is over 30 m up or over 25 m/s; everything comes back under 20 m and 20 m/s, or with the gear out |
| B3 | Flying: a capsule on each trunk within 150 m of every craft | Today 48 capsules within 40 m of the player and crew ship only |
| B4 | Ground collision only under, and a few seconds ahead of, what can collide. Other fine cells are drawn while the planet's tile under them does the colliding; the collider and its hole go in together when something comes near | Reopens `perf-near-colliders` (set aside 2026-11-01) on a design where nothing can fall through: the tile under a cell stays whole until the cell's own collider is in. A floor that catches falls goes in first. Trains run on rails by sums and never touch the ground, so they could be left out of the look-ahead: Majeric's call |

Stage C, last and Majeric's call: capping physics catch-up. Not on its own. Machines in multiplayer agree by taking the
same number of physics steps (`docs/multiplayer-physics-strategy.md`), so a cap must let the step clock recover the missed
steps over the next second or two, never drop them.

**Multiplayer and stage B:** each machine would build colliders round its own player and craft. A remote player's craft
is simulated on its owner's machine, with that machine's colliders, so step counts still agree; what a remote craft
collides with on this machine is to be settled in B4's design.

## Stage A, first results (2026-11-11): no gain yet, and what the flights showed instead

Majeric: "Yes, start stage A". A1 (border colliders baked on jobs, `80203df1`) and A2 (automatic mass and inertia off on
the planets' bodies, `cb395b86`) are built. Two more capital flights followed, each a development build with the Profiler
recording, 12 s at 60 m/s from cell 10047.

| Flight | Code | Frames over 20 ms | Mean | Worst |
|---|---|---|---|---|
| `perf-capital2` | before stage A | 30 of 1,038 | 11.6 ms | 73 ms |
| `perf-capital3` | A1 and A2 | 28 of 1,010 | 11.9 ms | 79 ms |
| `perf-capital4` | A1 and A2, plus two logging calls a frame | 60 of 914 | 13.1 ms | 79 ms |

- **A1 and A2 made no measurable difference.** Physics steps of 9 to 22 ms were still there (4 led a slow frame, against
  8). Both changes are harmless and stay, but neither is the cause.
- **One flight can't judge a small change.** The same code gave 28 slow frames, then 60. A steadier measure is needed
  before any before and after is believed: a longer flight, and more than one of them.
- **Garbage collection is real but not the main cause.** 8 collections in the 12 s; 7 of the 8 were followed by a slow
  frame; that is 8 of the 60. The game allocates 57 MB a second while flying over the city, on a managed heap of
  1.9 GB, and each collection frees about 70 MB.
- **Most stalls are still unnamed.** They land in unrelated places at similar sizes (10 to 25 ms): the physics step, the
  renderers' bounds, the lights' set-up, a blit, waits on jobs, idle time. Many of those are points where the main
  thread waits on the engine's worker threads, and they cluster while a round of cells is building. The reading that
  fits, not yet tested: the cells' own worker tasks compete with the engine's workers for the processor, so the main
  thread waits its turn. The flights also ran with the game's window unfocused, which may make Windows favour it less.

Next, to test that reading: the cells' worker tasks run at a lower priority than the engine's own threads, and the
flight is flown longer and more than once. If the stalls fall away, that names the cause.

## Built so far

| Date | Change | State |
|---|---|---|
| 2026-11-10 | Change 8, first half (`d3d19993`): the tiles' walk reads each cell's matrices from one list, with the product written out, the time read once and the dissolve worked out only for a cell still inside its 1.5 s. The second half, one planet matrix applied in the shaders as the woods do, waits on what this leaves: it would touch every shader a kit draws with | Measured 2026-11-11: the walk 2.59 to 1.26 ms, the frame 10.6 to 9.6 ms. `LayoutTiles.Legacy` stays until Majeric has looked (to-do `test-rendering-tile-walk`): it switches the old walk back on in play if something looks wrong, then goes |
| 2026-11-10 | Built games (`6ee62d98`): the paths' material was missing from the build's catalogue, so a built game drew every path in the default material and logged a warning at each ask, 28,936 times in M1's five minutes, on the main thread while cells were built | Confirmed in the day run's log: no warnings. The paths' look in a build is still for Majeric's eye |
| 2026-12-10 | Change 1, where heights are known (the dual contouring world's tiles and the woods there): what the ground hides is left out (`GroundHorizon`). Hills are the horizon here, not the planet's curve: within 1 km the planned ground runs hundreds of metres up and down, and a view on foot has two thirds of the spots 300 m to 1 km away behind a hill, a third from 85 m up (ten viewpoints, edit mode). The class errs towards drawing and catches less: about 4 in 10 of single things on foot, a quarter of whole cells, under 1 in 10 from 85 m. Not in the first world, which loads no heights at run time (about 60 MB to add: Majeric's call) | Checked in edit mode against plain sight lines: never hid what was in view. Not played: the saving in the frame is unmeasured (`LayoutTiles.GroundHid`, `LayoutWoods.GroundHid` count what is left out; `GroundHorizon.Enabled` switches it off to compare) |
| 2026-12-10 | The physics step's cost found and cut at its source (`FarColliders`). Measured in the editor in the dual contouring solar system, standing where the game starts: a step cost 2.0 ms, 1.7 of it the engine, 2 or 3 steps a frame. Nothing near the astronaut was the cost (contacts, ships, trains, the planet's boxes and the orbits each made no difference); three quarters was colliders on far bodies already left out with `detectCollisions`, which the engine still moved every step: the Ark's four rings (3,940 boxes, 2,000 km away) 1.0 ms, Fair Weather and its lifts and monorail 0.2 ms. A body left out now has its colliders switched off too, and on again as it comes in; small bodies moved by hand (lifts, monorail cars, far trains and elevator cars) are looked after the same way. With those colliders switched off by hand the engine's step was 0.42 ms. Measured with the fix (one play, same place, two 25 s recordings): the engine's step 1.65 to 0.43 ms, the whole physics step 1.97 to 0.64 ms, physics a frame 4.7 to 1.3 ms, the frame 23.6 to 19.6 ms in the editor. Arrivals at the Ark, Fair Weather and far stations not played. A body's colliders all come back on in one frame as it is approached (the Ark's 3,940): a hitch to look for |

Next: the worker-priority experiment in "Stage A, first results" above, flown longer and more than once.

## What costs the frame

| Kind | What happens | Evidence |
|---|---|---|
| Worked out every frame | Every building piece in reach gets its position matrix recomputed each frame, and each shared part again (`LayoutTiles.cs:572, 634`). Only the planet's own matrix changes. The woods already avoid this | Measured 1.9 to 3.3 ms in the editor at a 600 m reach (2026-11-03); about 2.8 times the cells now |
| Worked out every frame | Physics steps at 100 times a second (`NBodySimulation` sets 0.01 s), so most frames run two steps | Measured 3.6 ms median in the editor's dips, spikes to 45 ms |
| Worked out every frame | The HUD repaints its whole surface every frame, in five panels, each line stroked three times | About 1 to 2 ms in the editor; not measured in a build |
| Worked out every frame | The woods' draw lists are rebuilt from every plant after 15 m or 12 degrees of camera movement | Read in code; a periodic spike when flying |
| Drawn but unseeable | Nothing is culled by the horizon. On a planet 6 km in radius the horizon is 155 m away at eye height: a 10 m building is hidden past about 500 m | Read in code; arithmetic |
| Drawn but unseeable | Everything within 150 m casts shadows, in view or not, in calls up to 100 m wide, so the nearest shadow cascade (about 22 m) is sent it all | Shadows measured at 1.5 ms of GPU at a bare pad (2026-11-03); more near towers |
| Full price per pixel | MSAA 2x on a 64-bit HDR picture at full resolution; the atmosphere reads about 50 texture samples per pixel across the screen | Read in settings and shaders; unmeasured |
| Hitches | A cell swap switches many objects on in one frame; border cells bake their colliders on the main thread (about 4 ms each); merged meshes are built on the main thread | Swaps measured: median 3.2 ms, worst 408 ms |
| Hitches | A slow frame lets physics run up to a third of a second of steps to catch up (Maximum Allowed Timestep 0.333 s) | Read in settings |
| Foundations | The built game runs on Mono; IL2CPP is usually faster for maths-heavy code. Burst is installed and unused. Frame timing is off in the player settings, so a build can't report its CPU and GPU split | Read in settings |

## The plan

Each change is one step, shown to Majeric with before and after numbers. Sizes: S is under a day, M a few days, L a
week or more. `LayoutTiles` and the far drawing belong to the rendering session, the kits and planners to landscaping;
each change in their files is agreed with them first.

### Stage 0: measure (needs Majeric's OK; about 15 minutes of the machine, each run under 5)

| Run | What it settles |
|---|---|
| Built game at city 8's tower park (F7 cell 6776): standing, at 150 m, flying | Whether the game is inside 16.7 ms at its worst place, and whether the CPU or the graphics card is the limit there |
| The same at farm cell 3849 | The cost of the 1 km rule, against the 8.9 ms of 2026-11-03 |
| One of those again at half render scale | Whether the graphics card's time goes on triangles or on pixels, which decides stage 3 |

It needs frame timing switched on in the player settings first (one setting). The tool is `SpikeFlight` in a player
build (`-spikeCell`), not the stale `tools/perf-flight/run_player.py`.

### Stage 1: remove waste (no change to the look)

| # | Change | Saves (estimate) | Size |
|---|---|---|---|
| 1 | Cull tiles and woods by the horizon, per cell, by each kind's height | On the ground, about three quarters of the far cells for 4 to 10 m kinds; nothing at 150 m up | S |
| 2 | Shadows: send only what can reach the shadowed ground (by height and the sun's angle), in tighter calls; draw what is out of view into the shadow pass only | Part of the 1.5 ms, more in cities | S to M |
| 3 | Border cells' colliders baked on a job, as the other cells' already are | A 4 ms spike per border cell | S |
| 4 | Cell swaps spread over frames, nearest first | The 24 to 408 ms spikes | M |
| 5 | Cap physics catch-up (Maximum Allowed Timestep from 0.333 s to about 0.05 to 0.1 s) | Stops slow frames snowballing. **Majeric's call**: under heavy load the game slows a little in place of stuttering | S |
| 6 | Ship lights and street lamps updated on change, not every frame; one camera turn per frame in `LODHandler` | About 1 ms | S |
| 7 | Try the built game on IL2CPP | Perhaps 10 to 40% of script time; longer builds; the network libraries need checking | S to try |

### Stage 2: once per cell, not once per frame

| # | Change | Saves (estimate) | Size |
|---|---|---|---|
| 8 | Tiles keep their matrices in the planet's frame and the shader applies one planet-to-world matrix, as the woods do (`_HabitatToWorld`, `FairWeatherInstanced.shader`) | The tile walk from 2 to 5 ms down to under 1 ms in the editor. It also makes a longer reach affordable | S to M |
| 9 | Woods' plants sorted once when a cell is built, so the lists need no rebuild | The periodic spike when flying | S to M |
| 10 | The HUD repaints what changed: fewer panels, fixed parts drawn once | About 1 ms | M |
| 11 | Physics at 60 steps a second with the n-body sums sub-stepped | About half of physics' 3.6 ms. **Majeric's call**: it touches how physics behaves, so it needs the physics checks | M |

### Stage 3: the graphics card's pixels (each changes the picture slightly; Majeric judges each by eye)

Only worth doing if stage 0 shows pixels, not triangles, are the cost.

| # | Change | Saves (estimate) | What it costs the picture |
|---|---|---|---|
| 12 | MSAA 2x off, SMAA or FXAA in its place | 0.5 to 1.5 ms | A little more shimmer on thin edges |
| 13 | Render scale 0.85 with FSR sharpening | 1 to 2 ms, far more on a 4K screen | A slightly softer picture |
| 14 | The atmosphere drawn at half resolution | 0.2 to 0.7 ms | Should be invisible; soft by nature |

### Stage 4: far geometry (only if triangles at range still lead after stages 1 to 3)

- **Far proxies per block of cells** (the rendering review's phase 2): past the near rings, a block's far levels merged
  into one mesh per material. Size M to L.
- **Majeric's ground paint for far cells** (to-do `ground-painting-lod`, a live goal): the far ground painted from the
  plan, real things fading in nearer.
- **Towers:** what their far level weighs, and whether they can cast shadows from it.

### Stage 5: only if the main thread is still the limit

GPU-held instance lists with culling on the graphics card (`RenderMeshIndirect`, as the asteroid belt already uses).
Size L. Change 8 gets most of the same saving for a fraction of the work, so this waits on a measurement.

## Not proposed, and why

| Idea | Why not |
|---|---|
| One camera in place of the near and far pair | Tested 2026-11-02; Majeric kept the split |
| Unity's GPU Resident Drawer, GPU occlusion culling, BatchRendererGroup | Tried: no gain, and it hid the ground. They suit scenes of ordinary objects, not ours |
| Nanite-style geometry, Unity's Mesh LOD | For dense, pre-made models; ours are light and built as you play |
| Impostor cards for trees and the middle range | Majeric replaced that tier on 2026-11-03; the style has no textures |
| Colliders near the player only | Set aside by Majeric, 2026-11-01 |
| Painting lanes into the ground | "Keep the strips" |
| STP upscaling, deferred rendering, D3D12 | STP needs motion data we don't have; deferred loses MSAA; D3D12 has reported stalls with two cameras on 6000.3 |

## Something to do today

Play with the Game view maximised, so the Scene view isn't drawn. The editor then walks and draws the landscape once a
frame, not twice. For a true reading of the frame rate, judge it in a build: the editor adds 8 to 10 ms of its own.

## Not known

- Every saving above, until stage 0 is run.
- How much hills reduce the horizon saving.
- The screen resolution the built game runs at.
- Which builder step is the 18 to 20 ms one, and what causes three editor hitches of 104 to 248 ms with no builder
  running.
- Whether drawing 1,023 tiles a call is being split in two by the engine (the kit shader lacks the uniform-scaling
  option the woods' shader has). A small check.
- One research note said tower cells may be culled wrongly because a cell's bounds allow 40 m of height. I read the
  code and think the bounds do cover towers, since their pieces are placed up the tower. Not confirmed either way.
