# Frame-rate governor plan: the loader holds 60 fps by itself

Written 2026-11-29 for Majeric, from a research round and a read of the loader's code. **Nothing here is built,
measured or run.** To-do: `perf-frame-rate-governor`.

Majeric (2026-11-29): "I don't know how to optimize the loading strategies for the assets in this world that makes
sense intuitively." And: could a neural network find the strategy that "maximizes visibility while maintaining a
minimum frame rate"?

## What is built

| Date | What | State |
|---|---|---|
| 2026-11-29 | **Lever 1** (stage 1): `FrameBudget` lends the builders between 1 and 8 ms a frame from what the main thread has spare (`FromSpare`, `Now`, `Other`, `Govern`), read from the engine's frame timings so a frame held to the screen's rate still counts. `FromSpare` off gives the fixed 4 ms as before. `tools/workshop-measure.py` takes `fixed` as a fourth word, for the run to set beside it | Measured 2026-11-29: **no gain shown, no harm shown** (below). A release build gets no main-thread time from the engine until Frame Timing Stats is switched on in the player settings (off today), and falls back to 4 ms |
| 2026-11-29 | **The detail scale as a hand knob** (stage 2, its smallest form): `Layout.DetailGovernor.Scale`, 0.1 to 1, set by hand in play. `LayoutTiles` draws a kind under 3 m to that share of its range, and the walls', hedges' and fences' materials fade at that share. Drawing only; nothing is built or taken down by it, and it cannot go above 1. `tools/workshop-measure.py` takes `scale=<n>` | Measured 2026-11-29 at half scale: **no saving shown** (below), so the stage's gate is not met and lever 2 stops here. Not seen by eye in play. Not in it: the tuning table (the ranges are still the constants), the levels' hand-overs, the woods' small plants. The merged walls, hedges and fences are cut pixel by pixel, so their triangles are still sent: only their pixels are saved |

**Lever 1 measured** (2026-11-29, Planet Workshop in the editor, cell 10488, then flown at 200 m/s; one run each way, 154 s and 148 s):

| What | Fixed 4 ms | Lent from spare |
|---|---|---|
| Land settled after the jump | 44 s | 44 s |
| Standing: middle, 95th, 99th frame (ms) | 16.9, 23.1, 32.9 | 16.4, 20.6, 28.6 |
| Standing: frames over 33 ms, of about 700 | 5 | 6 |
| Flying: middle, 95th, 99th frame (ms) | 13.3, 21.7, 33.0 | 13.1, 21.4, 31.1 |
| Flying: frames over 33 ms and over 50 ms, of about 1,400 | 12 and 3 | 12 and 5 |
| Edges waiting while flying | 67 cells | 69 cells |
| Land settled after stopping | 7 s | 7 s |
| The share it gave | 4 ms | 1.0 ms standing, 5.6 ms flying, 6.7 ms stopped |

The stage's gate asked for the land to settle sooner, and it did not. What the runs say:

- **The builders' share of the main thread is not what the land waits on.** Standing, the lever cut the share to
  1 ms and the land still settled in the same 44 s; flying, it raised the share to 5.6 ms and as many cells waited.
  The wait is elsewhere: the workers and jobs the builders hand their work to.
- **In the editor the frame has little to spare.** The main thread's other work read 9 to 16.6 ms, so standing still
  at this cell the frame is at 60 fps or under it before a builder runs.
- The standing frames were a little steadier lent (95th 20.6 against 23.1 ms), which is what cutting the share
  should do, but one run each way cannot tell that from chance.
- One step by the railway's builder took 51.6 ms in the lent run (the worst in the fixed run was 10.9 ms, by the
  edges). Not explained; one run cannot say whether the lever had a part in it.

It stays in, switched on: it costs nothing that showed, and a build with more spare time is where it should lend
more. No more is spent on it.

**The knob measured** (2026-11-29, the same flight, lent from spare both times; scale 1 is the lent run above, half
scale one run of 155 s):

| What | Scale 1 | Scale 0.5 |
|---|---|---|
| Tiles drawn standing, and draws | 4,596 in 73 | 3,924 in 70 |
| The tiles' walk a frame | 0.54 ms | 0.59 ms |
| Standing: middle, 95th, 99th frame (ms) | 16.4, 20.6, 28.6 | 16.9, 20.1, 26.5 |
| Standing: frames over 33 ms, of about 700 | 6 | 4 |
| Flying: middle, 95th, 99th frame (ms) | 13.1, 21.4, 31.1 | 13.3, 22.0, 34.7 |
| Flying: frames over 33 ms and over 50 ms, of about 1,400 | 12 and 5 | 15 and 1 |
| Land settled after the jump, and after stopping | 44 s, 7 s | 45 s, 7 s |

The gate asked for half scale to save 2 ms or more a frame at the heaviest view. It saved nothing that one run can
tell from chance. What the run says:

- **Halving the smaller things' range took away 15% of the tiles and 3 of 73 draws.** From 177 m up most of what is
  drawn is large or already within half its range, and the tiles' whole walk is about half a millisecond: there is
  little here to save.
- **The frame's cost is not in how far the small things are drawn.** Standing, the main thread's other work read
  16.9 ms with the builders at 1 ms; that work is what holds the frame at 60 fps or under, and neither lever touches
  it.

So by the stages' own rule the cost is elsewhere: the tuning table, the sweep and the controller (stages 2 to 4) are
not built on this evidence. The next step is finding what the 9 to 17 ms of other main-thread work is (a profiler
capture of the standing view), which is a different piece of work from this plan. The knob stays in at 1, where it
changes nothing.

**The standing view profiled** (2026-11-29, the same cell, 300 frames by `FrameProfile`, the land settled and the
builders idle; `tools/workshop-measure.py ... profile`, 134 s). The main thread took 21.5 ms a frame with the profiler
on (about 19 ms without):

| Where | ms a frame | Whose |
|---|---|---|
| The editor's Game view repainting itself | about 8.4 | The editor's: not in a build |
| The before-camera callbacks (`CameraEvents.PreCull`), two cameras | 7.0, of which the tiles' draw is 0.6 | Mostly the workshop's own tool (below) |
| `PlanetRenderLayers.Update` | 3.0 | The workshop's tool |
| `TectonicPlateDebug.Update` | 1.1 | The workshop's tool |
| The rest of the scripts' updates and fixed updates | about 2.2 | The game |
| Culling, the render graph and submitting, both cameras | about 4 | The game |
| The profiler itself | about 2.2 | The measuring |

- **About 10 ms of the frame is the Planet Workshop's own inspection tools, not the game.** `PlanetRenderLayers`
  (only in the two workshop scenes) searches every renderer under the planet, with all the cells' land among them,
  each frame in its `Update` and again before each camera renders. `TectonicPlateDebug` writes its settings out as
  text every frame to see whether they changed.
- **Another 8 ms is the editor drawing its Game view.** A build pays neither.
- So the frames measured above for both levers were taken with roughly 18 ms of a 19 ms frame spent on things the
  game doesn't have. The settle times and the tiles' counts stand; the frame times said little either way, because
  nothing the levers move was a visible share of that frame.
- The game's own share at this view is small: about 6 ms of main thread, 2.5 ms of render thread and 5.5 ms of GPU
  (1.9 million triangles in 538 draws).

**The workshop's tools fixed, and profiled again** (2026-11-29, `cc27851b`; the same cell and capture, 112 s).
`PlanetRenderLayers` searches only while the surface is switched off, `TectonicPlateDebug` finds its generator once:

| What, standing at cell 10488 | Before | After |
|---|---|---|
| Frame: mean, middle, 95th, 99th (ms) | 19.2, 18.6, 21.8, 28.8 | 8.2, 8.2, 9.8, 11.0 |
| Frames a second | 52 | 121 |
| Main thread by the engine's timings (profiler on) | 18.9 ms | 7.7 ms |
| The before-camera callbacks | 7.0 ms | 1.5 ms |
| The scripts' updates | 5.1 ms | 0.9 ms |
| The editor's Game view | 8.4 ms | 5.0 ms |
| Land settled after the jump | 45 s | 35 s |
| The share lever 1 lends, standing | 1.0 ms | 6.5 ms |

- **The workshop's frame is now mostly the game's**, with about 5 ms of the editor's Game view on top.
- **Lever 1 has room to lend now**: 6.5 ms standing where it was pinned at the least, and the land settled 10 s
  sooner in this run. One run, and the fix and the lever are not told apart by it; the fixed-against-lent comparison
  above was made with no spare time to lend, so it wants one more pair of runs before lever 1 is judged.
- The knob's result is not changed by this: the tiles' walk is still about half a millisecond.

**Lever 1 measured again, with time to lend** (2026-11-29, the same flight after the workshop's fix; one run each
way, 180 s and 138 s):

| What | Fixed 4 ms | Lent from spare |
|---|---|---|
| The share it gave | 4 ms | 7.1 ms standing, 8.0 ms flying and stopped |
| Land settled after the jump | 34 s | 35 s |
| Standing: middle, 95th, 99th frame (ms) | 8.2, 9.8, 10.6 | 8.1, 9.7, 10.7 |
| Flying: middle, 95th, 99th frame (ms) | 7.5, 11.7, 16.0 | 7.5, 11.8, 16.4 |
| Flying: frames over 33 ms, of about 2,500 | 3 | 2 |
| Edges waiting while flying | 18 cells | 19 cells |
| Land settled after stopping | not in 41 s | 4 s |
| The slowest builder's step | 14.6 ms (Rail) | 26.0 ms (Edges) |

- **Given twice the time, the builders did no more with it.** The land settled after the jump in the same 35 s and
  as many edges waited in flight. The verdict of the first pair holds with spare time in the frame: the builders'
  share of the main thread is not what the land waits on.
- **It did no harm to the frames**: the two runs' frame times are the same to a tenth of a millisecond.
- The settling after stopping is not a fair comparison: the fixed run's loader counted a second jump in flight
  (the lent run's did not) and was still building 41 s later with 6 cells' edges waiting. Whether that is the
  flight's path or a fault of the loader's is not known (to-do `bug-loader-second-jump-workshop`).
- The slowest single step was longer lent (26.0 against 14.6 ms): a builder given more may take more in one step.
  One run each; noted, not shown.

Lever 1 is judged: harmless, and no gain in the editor. It stays on. What the land waits on is the builders'
work off the main thread, which this plan does not reach.

**Majeric's decision** (2026-11-29, with both levers measured and neither showing a gain): "Let's keep the levers.
We can build on it and then simplify later." Both stay in, and the later stages stay live: the framework is built
on as levers that do cost frame time are found (the models' levels of detail are the next place to look,
`perf-model-lod-evaluation`), and what turns out not to earn its place is taken out afterwards, not now.

## The short of it

The loader already decides *what* to build and in what order (`docs/cell-loading-plan.md`). What it cannot do is
notice that the frame rate has fallen. About fifteen numbers are fixed and tuned by eye, so the same settings run on
a quiet farm and over the capital.

The plan adds one small part, the **governor**. It reads the frame time and moves two levers:

1. **The builders' share of the frame** (4 ms today, fixed): lent from whatever the frame has spare.
2. **A detail scale** (1.0 today, in effect): shortens how far *small* things are drawn when frames run late. It
   changes drawing only; what is built stays as the loader decided.

That is the goal Majeric gave the neural network, reached with a feedback loop: the method Unity's Adaptive
Performance, Unreal's unified streaming budget and dynamic resolution all use. No training, the same on every
machine, and its two numbers can be shown on screen.

```mermaid
flowchart LR
    F["Frame time<br/>each frame"] --> S["Smoothed<br/>hitches left out"]
    S --> G{"Governor<br/>target 16.6 ms"}
    G -->|"lever 1"| B["Builders' share<br/>1 to 8 ms"]
    G -->|"lever 2"| D["Detail scale<br/>0.5 to 1.0"]
    B --> L["Cell loader<br/>builds the land"]
    D --> T["Tiles and edges<br/>draw small things"]
    L --> F
    T --> F
```

## What must not change

These are decisions on record. The governor works inside them.

| Decision | Where | What it means here |
|---|---|---|
| "3 m and up would extend out to 1km" (Majeric, 2026-11-05) | `docs/visual-targets.md`, distance rules | Buildings, trees and anything 3 m or taller are **never governed** |
| 0.3 to 3 m: "a measured range distance and then just fade in and out" | the same | The range is still measured and still fades; the measure itself is tuned (the next row) |
| "LOD and distance should be tuned rather that statically defined" (Majeric, 2026-11-29) | the same | Every distance and every hand-over between a model's levels is a tuned value in one table, not a constant in code. See "Tuned, not fixed" |
| "Can we fade dynamically loaded things in so they don't harshly pop in?" (2026-10-26) | the same; Majeric, 2026-11-29: "This is still important and should apply to anything that dynamically loads" | Everything the governor adds or removes dissolves in and out, whatever kind it is; nothing pops. A kind that cannot dissolve yet is not governed until it can |
| **"My target is 60fps"** (2026-10-26). Majeric, 2026-11-29, of this row: "This is important" | `docs/visual-targets.md` | **The governor's target, 16.6 ms, and its first duty.** Where the frame rate and small things' detail pull against each other, the frame rate wins, inside the guards below |

**What 60 fps first means for the design:**

- The governor gives detail up to hold the frame rate, never the other way round.
- If it is at its floor and frames are still late, it has nothing more to give. It says so on the overlay, with the
  frame time, so the cost that remains is seen and named, not hidden.
- The floor of 0.5 is a guess. The sweep in stage 3 sets it from what is seen, and may put it lower.
- A stall (a physics step, garbage collection, one long build step) is outside its reach. Those stay with
  `docs/performance-plan.md`.

**Two guards:**

| Guard | Why |
|---|---|
| Nothing is drawn further than it is built | Otherwise the picture has holes: the range says a thing shows and it isn't there. Building further than is drawn is allowed |
| Colliders are never governed | A missing collider is a fall through the ground or a walk through a wall, and in multiplayer two players' physics must agree |

The scale governs **drawing only**, in the player's own cell too. So the governor never builds anything and never
tears anything down.

## Tuned, not fixed

Today the distances are constants written into the code, each chosen once by sums or by eye:

| Constant | Value | Where |
|---|---|---|
| Range for each metre a small thing stands | 468 m (two pixels tall) | `LayoutTiles.RangePerMetre` |
| Crops and wild plants | 120 m | `LayoutTiles.PaintedReach` |
| "Large", drawn to the ground's reach | 3 m and up | `LayoutTiles.LargeHeight` |
| "Near only" | 0.3 m and under | `LayoutTiles.NearHeight` |
| A tree hands over to its far model | 150 m | `LayoutWoods.TreeNear` |
| Small woodland plants hand over, and end | 85 m, 950 m | `LayoutWoods.SmallNear`, `SmallEnd` |
| Each graph's own level distances | per graph | its Level of Detail node |

They become one **tuning table**: an asset edited in a Unity window, holding for each class of thing how many
pixels tall it stands when it goes, and how many when it hands over to its far model. Pixels, not metres, so one
number serves every size of thing and every screen.

Two layers then set what is drawn, and neither is a fixed number in code:

```mermaid
flowchart LR
    SW["The sweep<br/>offline, on fixed views:<br/>cost against visible difference"] --> EYE{{"The rule:<br/>least detail whose difference<br/>stays under the threshold"}}
    EYE --> TB["Tuning table<br/>the base: pixels tall<br/>per class of thing"]
    TB --> LD["Loader builds<br/>to the base"]
    TB --> MUL(("x"))
    GV["Governor's scale<br/>in play, 0.5 to 1.0<br/>this machine, this place"] --> MUL
    MUL --> DR["Drawing: ranges and<br/>level hand-overs"]
```

- **The sweep sets the base** by rule, with no one choosing: for each class of thing, the least detail whose picture
  stays within the threshold of the fullest one. It is run again whenever the models or the drawing change, so the
  numbers follow the game.
- **The governor moves around the base in play**, for the machine it finds itself on and the place the player is in.

The building side reads the base from the same table, so nothing is drawn further than it is built.

### Reach

Majeric (2026-11-29): "The reach should be dictated by performance.... I think."

The reach is how far the fine ground is made: 1 km in the first world (`LayoutCellGround.Reach`), and the dual
contouring world's own round of chunks. It is the biggest number of all, since everything 3 m and taller is drawn
as far as the ground goes. So it goes in the tuning table too, and performance sets it.

**Proposed: set by the sweep and held for the session, not moved by the governor in play.** Ground is the slowest
thing to make, and the stand-ins' hand-over, the colliders and the loading screen all hang on where it ends. A reach
that moved second by second would remake ground and shift the horizon as the player watched. A reach chosen once,
from what the machine can hold at 60 fps, gives the same gain without that. A slower machine gets a nearer horizon
with the stand-ins and painted ground carrying on past it, as they do today.

That leaves the governor the fast, cheap things (small things' ranges, the levels' hand-overs, the builders' share)
and gives the sweep the slow, large one.

## Lever 1: the builders' share

`FrameBudget.Milliseconds` is 4, always. On a light frame, time goes unused and the land fills in slower than it
could. On a heavy frame the builders push it late.

![The builders' share of a frame](frame-rate-governor/budget.svg)

The rule: the share is what the last frames left spare, less 1 ms kept back, between a floor of 1 ms (the land must
always arrive) and a ceiling of 8 ms. `FrameBudget` already counts what the builders spend, so "the frame without
the builders" is one subtraction.

This lever changes nothing in the picture, only how soon the land fills in. It is the safe one, so it comes first.

## Lever 2: the detail scale

One number between 0.5 and 1.0, multiplied into the tuning table's base where things are **drawn**: how far a small
thing shows (today's 468 m for each metre of height and the crops' 120 m), and how far out a model keeps its near
level before handing over to its far one. The loader goes on building to the base, so when the scale rises again the
things are already there and only dissolve back in.

The cost of that: under load, some small things stand built and undrawn. They take memory and their share of
building time, and little or no frame time (the sweep in stage 3 confirms it).

![How far each kind is drawn at scale 1.0 and 0.5](frame-rate-governor/ranges.svg)

At 0.5 a wall is drawn to 234 m, where it stands four pixels tall, not two. The ground's own colours carry the
fields on past the crops, as they do today.

**What it does not touch:** anything 3 m or taller, the ground, lanes, water, the railway, the woods' canopy, the
stand-ins past 1 km, and every collider.

## How the governor decides

![The governor's behaviour over time](frame-rate-governor/behaviour.svg)

```mermaid
stateDiagram-v2
    [*] --> Holding
    Holding --> Lowering: over 16 ms for half a second
    Lowering --> Holding: back inside the band
    Lowering --> Lowering: a step down each half second
    Holding --> Raising: under 14 ms for two seconds
    Raising --> Holding: back inside the band
    Raising --> Raising: a step up every two seconds
    Holding --> Paused: jump, loading screen, game paused
    Paused --> Holding: land settled
```

- **Down fast, up slowly.** A late frame is seen at once; detail returning a few seconds later is not.
- **A quiet band** (14 to 16 ms) where nothing moves, so the scale does not hunt up and down.
- **Hitches are left out.** A single long frame (a build step, garbage collection) is not load. The governor reads
  the middle of the last half second, so one 60 ms frame does not move it.
- **Lever 1 first.** Late frames cut the builders' share first; the detail scale drops only when the share is at
  its floor and frames are still late. Rising, the scale recovers first.
- **Off in the editor by default.** The editor adds 8 to 10 ms of its own (`docs/performance-plan.md`), so in the
  editor it would sit at the floor for ever. A switch turns it on there.

Proposed starting numbers, all settable in play. Stage 4's metrics tune them:

| Number | Start |
|---|---|
| Target | 16.6 ms |
| Quiet band | 14 to 16 ms |
| Step | 0.05 of the scale |
| Step down | every 0.5 s |
| Step up | every 2 s, after 2 s under the band |
| Scale's floor | 0.5 |
| Builders' share | 1 to 8 ms, 1 ms kept back |

## The seams

With drawing only governed, the scale is read where things are drawn and nowhere else. The loader, its index, the
keep rule and the rivers' building never see it; they read only the table's base.

```mermaid
flowchart TB
    G["DetailGovernor.Scale<br/>the one owner"]
    G --> T["LayoutTiles<br/>how far a small kind's tiles are drawn"]
    G --> M["Walls, hedges, fences, river dressing<br/>their materials' fade distance"]
    L["Cell loader, index, keep rule<br/>build to the full range, as today"]
    T -.->|"never past"| L
    M -.->|"never past"| L
```

| Seam | The risk | The answer |
|---|---|---|
| Draw against build | Drawn where it is not built: a hole | The scale is never above 1.0, so the drawn range is never past the built one |
| The scale moving | Small things vanish or appear in a blink | The shaders already dissolve a kind out at its range; the fade distance follows the scale, so they dissolve both ways |
| The loading screen | The picture changes as the screen lifts | The governor is paused, at 1.0, until the land has settled |
| Multiplayer | Two players see different detail | Only how far small things are drawn differs; nothing built and no collider does |
| The dual contouring world | Its ground is slow to make (a round of about 3 s), so a reach that moves in play would remake ground again and again | Its reach is tuned by the sweep and held for the session (see "Reach"); its small things follow the scale through the same tiles and materials |

One more seam comes with the tuning table: `RangePerMetre` and `PaintedReach` are read in about a dozen places
(`CellLoader`, the index, `LayoutRivers`, `CitySkyline`), and some keep a range once at `Prepare`. All of them must
read the table's base, and a change to the table in play must reach the ranges already kept. Only the drawing side
multiplies the governor's scale in.

## Stages

Each stage is whole in itself and passes or fails on numbers ("How each stage is judged").

```mermaid
flowchart TB
    S1["1. Builders' share from spare time<br/>no change to the picture"] --> L1{{"Metric gate"}}
    L1 --> S2["2. The tuning table and the hand knob<br/>constants out of the code"]
    S2 --> S3["3. The sweep: tune the table<br/>and measure the levels of detail"]
    S3 --> Q{"Does half scale save<br/>2 ms or more?"}
    Q -->|"yes"| S4["4. Close the loop<br/>the governor moves the knob"]
    Q -->|"no"| X["Stop: the cost is elsewhere.<br/>Keep stage 1, find the real lever"]
    S4 --> S5["5. Show it: overlay line,<br/>a setting"]
```

| Stage | What is built | Check | Size |
|---|---|---|---|
| 1 | `FrameBudget` lends between 1 and 8 ms from the spare time of the last frames | The fixed flight with the switch off, then on: one session | Small |
| 2 | The tuning table and its window, holding today's values, read by building and drawing alike; `DetailGovernor.Scale` set by hand in play, on the drawing side | Checksums, and pictures at the fixed views before and after | Medium |
| 3 | The sweep tool. At three fixed views (a farm, a town's edge, from the air) each class of thing is tried at 2, 3, 4, 6 and 8 pixels: frame time, triangles, draws and a picture at each, the picture scored by how much it differs from the fullest | One Planet Workshop session of about 4 minutes. The rule picks each value and the table is written | Medium |
| 3b | The models' levels of detail: the report from the bakes, then levels on against near models only, then the hand-overs swept (the section below) | Edit mode for the report; the play part rides in stage 3's session or one more of about 4 minutes | Small |
| 4 | The controller: smoothing, band, steps, pause | The fixed flight into a city, governor off and on | Small |
| 5 | A line on the debug overlay and a switch in Settings | Compiles; the line shows the stage 4 figures | Small |

**Stage 3 is the honest gate.** Nobody has measured what small things cost. The tiles' walk was 0.5 ms standing
still (2026-11-22), and the performance plan's stalls are physics steps and garbage collection, which no loading
strategy reaches. If halving the scale buys under 2 ms, lever 2 is not worth its seams and the work stops there with
lever 1 kept.

## How each stage is judged

Every stage passes or fails on numbers a script reports. Nobody has to look.

**The two measures.** They are the two halves of the goal: the most seen, at 60 fps.

| Measure | What it is | From |
|---|---|---|
| Cost | Frame time (middle, 95th and 99th of a hundred), frames over 16.6 ms, triangles, draw calls, the builders' time | `tools/workshop-measure.py`, which already flies a fixed course and samples frames |
| What is seen | A picture-difference score between two saved pictures of the same view: 0 is identical (SSIM, a standard measure) | A small script over pictures from `tools/workshop-photos.py`; the Planet Workshop's sun follows the view, so a view repeats |

Before anything is judged, the same view is taken twice with nothing changed. That difference is the noise floor
(the dither moves); a score under it counts as nought.

| Stage | Passes when |
|---|---|
| 1 | On the fixed flight, the land settles sooner after stopping (6 s before), and the 99th frame time and the count of frames over 16.6 ms are no worse |
| 2 | The planning checksum and the bakes are unchanged. At scale 1.0 every fixed view scores under the noise floor against its picture from before. Stepping the scale 1.0, 0.5, 1.0, no frame differs from the one before it by more than a dissolve allows (a pop is a spike in that) |
| 3 | The table is written by the rule. The gate: at the heaviest view, half scale saves 2 ms or more |
| 3b | A far level is kept if it saves frame time at the fixed views and its picture stays under the threshold; a hand-over is set to the furthest distance that does |
| 4 | Flying into a city, the share of frames over 16.6 ms falls against the governor switched off, hitches left out; the scale turns round no more than a few times a minute; and the mean scale is reported, since the most seen is the other half of the goal |
| 5 | Nothing to measure: it shows the figures above |

**The threshold** is the one number the measures cannot supply: how much difference from the fullest picture is
acceptable. Proposed: start at twice the noise floor. It is one number in the tuning table, and changing it is one
more run of the sweep.

**Where Majeric still comes in, and why:**

| What | Why it cannot be a metric |
|---|---|
| An OK for the measuring runs | The testing rule: no run without express permission and a time. One OK can cover the whole named set (Heliopause > Test Queue, Auto): about five runs of 2.5 to 4 minutes |
| The threshold, if the start is wrong | It is a taste, not a fact. Playing the game as usual shows whether it is |
| Changing a recorded rule | Dropping a kind's far level, or the reach: those are decisions on record, so the measurement reports and Majeric decides |

## Measuring, kept small

Measuring serves the building, never the other way round.

- **One run before and one after each stage**, each under 5 minutes. A second round only if a number fails.
- **The script that exists** (`tools/workshop-measure.py`: a fixed flight in the Planet Workshop, frame times and the
  builders' figures) does stages 1 and 4 as it stands. Each lever has a switch, so before and after are the same
  game with the switch off and on, in one session.
- **The least script that answers the question** for the sweep and the levels of detail, written when their turn
  comes: a setting, a picture and a frame figure at three views, and a picture-difference score. No window, no
  history file and no framework until something is seen to need one.
- **In the editor only before against after is judged**: it adds 8 to 10 ms a frame of its own. A figure against
  16.6 ms itself is taken in a build.

## Also measured: do the models' levels of detail pay?

Majeric (2026-11-29): "I would also like to evaluate and tune model LOD so we know if they provide performance cost
savings." To-do: `perf-model-lod-evaluation`.

A kind with levels (a tree, a tower, a farm building) is drawn as its near model close by and its far model beyond a
hand-over distance. A far level saves triangles. It also costs something: drawing here is paid per distinct part in
view, and a far level is one more distinct part. So a far level that saves few triangles can cost more than it saves.
Nobody has measured which kinds are which.

```mermaid
flowchart TB
    A["A. Count from the baked models<br/>edit mode, seconds, no play"] --> B{"Far level under<br/>half the near's triangles?"}
    B -->|"no"| W["Listed as doubtful:<br/>little to save"]
    B -->|"yes"| P["Listed as promising"]
    W --> C["B. Compare in play<br/>levels on, then near models only<br/>about 4 minutes"]
    P --> C
    C --> D{"Per kind: does the far<br/>level save frame time?"}
    D -->|"yes"| T["Keep it; tune its hand-over<br/>distance with the same sweep"]
    D -->|"no"| M["Majeric's call:<br/>drop it, or remodel it lighter"]
```

| Step | What | Cost |
|---|---|---|
| A | A report read from the baked meshes: for every kind with levels, each level's triangles, the hand-over distance, and how many pixels tall the model stands there | Edit mode, seconds; no play, so it needs no test OK |
| B | In the Planet Workshop, the three fixed views drawn twice: levels as they are, then every kind at its near model. Frame time, triangles and draw calls for each | One session, about 4 minutes |
| C | For each kind worth keeping, the hand-over distance swept nearer and further, each scored against the near model's picture, the rule picking the furthest hand-over under the threshold | The same session as the pixel sweep |

Step A is the cheap one and comes first: it shows which far levels cannot pay before any play is spent on them. It
needs a switch that does not exist yet ("near models only"), built with stage 2's knob.

What is known today: the woods hand trees over at 150 m and small plants at 85 m (`LayoutWoods`); the tiles hand
over at each graph's own distances, dissolving across a 20 m band (`LayoutTiles.LevelBand`); the towers' levels
cross at 300 m and show a dark shell there (`bug-tower-level-shell`).

Dropping a kind's far level is Majeric's decision, not the measurement's: the distance rules ask for large things'
far models out to 1 km.

### Measured, 2026-11-29: steps A and B

Majeric: "I look at trees and think a slightly more detailed low poly tree isn't that much more expensive than a
slightly less detailed one." Built to find out: `KindCosts.Write(name)` (each tile kind's and each wood model's
triangles a level and how many are drawn, then the scene's renderers in view, to `Snapshots/kind-costs-NAME.txt`),
the switch `Layout.LayoutTiles.NearModelsOnly` (every kind with levels drawn as its near model, the woods too), and
`costs` on `tools/workshop-measure.py`, which samples the frames as built and then with the switch on.

**What the levels hold** (triangles a model):

| Kind | Near | Middle | Far |
|---|---|---|---|
| The woods' trees (birch, pine, maple, palm: 45 models) | 500 to 2,400 | none | 36 to 78 |
| The woods' bushes | 250 to 500 | none | 36 |
| The lanes' and gardens' trees (palm, acacia, jacaranda tiles) | 880 to 1,330 | 670 to 930 | 130 to 520 |
| A village's parts (storey, terrace, roof, shell) | 90 to 680 | 30 to 280 | 4 to 100 |
| A farm's buildings | 270 to 1,200 | 130 to 510 | 90 to 180 |

**The three views, as built and then near models only** (Planet Workshop, editor, standing, about 1,500 frames
each; three sessions of about 2 minutes):

| View | Triangles | Draws | Set passes | Mean frame |
|---|---|---|---|---|
| Farmland, cell 10488, 177 m up | 1.91 M, then 1.87 M | 495, then 448 | 147, then 71 | 8.3 ms, then 7.6 ms |
| The same, 77 m up | 1.75 M, then 1.73 M | 431, then 422 | 103, then 72 | 7.8 ms, then 7.7 ms |
| Over a wood, cell 1279, 180 m up (154 trees and 1,554 bushes, all at their far level) | 1.53 M, then 2.22 M | 387, then 306 | 156, then 82 | 8.1 ms, then 7.3 ms |

- **In no view did the levels save frame time; in two they cost it.** Over the wood, drawing every tree and bush
  at full detail added 700,000 triangles (45% more) and the frame was 0.8 ms *shorter*.
- **What a level costs is its draws and its materials, not its triangles.** With the levels off the set passes fell
  by a third to a half each time: a far level is another mesh with another material, drawn as well as the near one
  in every cell that straddles the hand-over. On this machine a triangle is nearly free beside that.
- **Majeric's reading of the trees holds, and further than said**: even the woods' far level, which is twenty to
  sixty times lighter than its near one, did not pay here.

What this does not show:

- **One machine, in the editor**, with a GPU that takes about 5 ms a frame. A weaker one runs out of triangles
  sooner; nothing here says where.
- **Small numbers of trees.** The wood in view held 154 trees. A forest of thousands at their near level is
  millions of triangles, and shadows draw them again; that view is not measured.
- **The near-only half always ran second** in a session. The same view measured twice as built has stayed within
  0.1 ms, so the order is unlikely to be the 0.7 ms, but it is not ruled out.
- The far levels that reach past where a near model is built (a sky tower's, `SetFar`) were left alone.

What to do with it is Majeric's decision (the distance rules ask for far models out to 1 km). The cheaper course
it points at, short of dropping levels: give a far level its near level's material, so it costs no set pass of
its own.

### Each model's cost at each level, measured alone

Majeric (2026-11-29): "Can we get a per model cost at each level? You can create a test scene." Built: the scene
`Assets/Scenes/ModelCostBench.unity` (a camera, a sun and `ModelCostBench`; it plays in seconds), run by
`python tools/model-costs.py <filter>`, and `python tools/model-costs-report.py`, which writes the whole table to
**`docs/model-costs.md`**: 427 models, 1,142 levels, in six sessions of 27 to 112 s. Each level is drawn alone as
2,046 instanced copies and the frame timed against an empty one.

| Group | Level | Triangles (median) | CPU ms / 1,000 copies | GPU ms / 1,000 copies |
|---|---|---|---|---|
| The woods' models (123) | near, far | 840, 36 | 0.25, 0.18 | 0.53, 0.18 |
| The lanes' and orchards' trees (17) | near, middle, far | 932, 568, 110 | 0.61, 0.58, 0.46 | 0.92, 0.77, 0.38 |
| Farm and other buildings (42) | near, middle, far | 1,218, 509, 169 | 0.64, 0.61, 0.54 | 0.80, 0.64, 0.50 |
| The village kit's parts (238) | near, middle, far | 171, 75, 36 | 0.39, 0.38, 0.36 | 0.36, 0.31, 0.27 |

- **A middle level saves almost nothing.** It has 36 to 54% fewer triangles and costs 11 to 20% less on the GPU and
  2 to 3% less on the CPU: for a tree, 0.15 ms saved in every 1,000 copies. That is Majeric's "slightly less
  detailed" tree, and it is not much cheaper.
- **A far level does save, a copy at a time**: a tree's costs about 60% less on the GPU and a third less on the
  CPU, 0.5 to 0.7 ms in every 1,000 copies.
- **So a far level pays only in numbers.** The wood measured in play held about 1,700 plants: at most about 1 ms
  to save, against the extra draws and materials the levels bring, which is why the frame was shorter without
  them. A view holding many thousands of trees is where a far level earns its place.
- **The village kit's levels save least**: its parts are already light (171 triangles), and their far level saves
  0.1 ms in 1,000 copies.
- **Triangles are a poor guide to cost.** A level with a tenth of the triangles costs a half to two thirds as
  much: what is paid is mostly by the draw and by the pixel.

The same cautions as above: one machine, the editor, and every level filling the same share of the screen (in the
game a far level is further off and covers fewer pixels, so it is cheaper still than shown).

### The middle levels, 2026-11-30

Majeric: "Drop the middle levels." The tiles had not drawn a middle level since 2026-11-03 (`LayoutTiles.Range`),
and the woods have none, so there was nothing to stop drawing; the meshes were still made for every kind and held.
Now the game's kits don't make them: `GeometryOutput.From(..., middleLevel: false)` at every caller that feeds
`LayoutTiles.AddKit`. The graphs and their distances are untouched, so a kind under 3 m still ends where its
middle distance is, and the workshops, the Landscape scene and the cost bench keep their middle levels. Things
built as objects with a LODGroup (`GeometryOutput.Build`) keep theirs too.

Checked over wood cell 1279 (Planet Workshop, 111 s): the same 60 kinds, 1,531,425 triangles and 387 draws as
before, every kind's near, far and whole triangles and distances the same; 37 kinds no longer hold a middle mesh.
The saving is small: those 37 held 8,137 middle triangles between them.

2026-12-01, Majeric: "Stop the graphs working out the middle level too." A node may now leave a linked input
unevaluated (`GeoNode.Skips`), and Level of Detail leaves its Middle input so in the context
`LevelOfDetailNode.WithoutMiddle()`, which the kits' graph jobs start in (`LayoutEdges`' parts, features and
towers, `DualContourWorld`'s kits): nothing upstream of Middle alone is worked out, and Middle Distance stays as
it was. Timed in edit mode, the best of three: Beech 15.4 to 3.1 ms, Birch 3.2 to 2.2, Oast Barn 18.0 to 12.5,
Einhof 18.2 to 13.3. This is worker time when a kind is first made, not frame time. Over cell 1279 the view
drew the same (1,531,439 triangles, 387 draws). One difference, in 3 of the 328 levels graphs (Earth House, the
Town Kit's Pier, the Village Kit's Lavender): their middle and far levels come out empty, so they had no levels,
and now carry a middle distance of 120 m. All three are drawn as large kinds, which never end at it, so nothing
changes on screen; a small kind like that would end at 120 m.

## Decisions for Majeric

1. **Is the reach set once a session, or moved in play?** Majeric: "The reach should be dictated by performance....
   I think." Proposed: tuned by the sweep and held for the session (see "Reach"). With it, "3 m and up would extend
   out to 1km" becomes "3 m and up extend out to the reach", whatever the sweep finds the reach should be.
2. **What may it never touch?** Proposed: the 1 km rule, colliders, what is built, and the woods.
3. **A setting for players?** Proposed: on by default in a build, with a switch in Settings.

## Set beside it, not proposed now

| Idea | Why not now |
|---|---|
| A measured cost for each kind, choosing the best set that fits (Funkhouser and Séquin, 1993) | Predicts where the governor reacts. Worth it only if the governor is seen to lag |
| An offline tuner that flies a fixed route and searches the fifteen numbers | The workable form of the neural network. Dozens of runs of about 2.5 minutes each; the governor may leave little to tune |
| A neural network deciding in play | No shipped game or solid paper found; cannot be explained when it is wrong |
| Render scale lowered under load (dynamic resolution) | In the performance plan's stage 3, waiting on its own measurement; the governor could drive it later as a third lever |

## Sources

- `docs/loading-strategies.md` (the survey of 2026-10-25), `docs/cell-loading-plan.md`, `docs/performance-plan.md`
- [Funkhouser and Séquin, adaptive display algorithm](https://pixl.cs.princeton.edu/gfx/pubs/Funkhouser_1993_ADA/index.php)
- [Unreal Engine streaming settings](https://dev.epicgames.com/documentation/en-us/unreal-engine/streaming-settings-of-the-unreal-engine-project-settings) and its [unified streaming time budget](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Engine/UEngine/GetUnifiedTimeBudgetForStreaming)
- [Unity Adaptive Performance user guide](https://docs.unity3d.com/Packages/com.unity.adaptiveperformance@5.1/manual/user-guide.html)
- [Cesium Native tile selection](https://cesium.com/learn/cesium-native/ref-doc/selection-algorithm-details.html)
