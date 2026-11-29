# Frame-rate governor plan: the loader holds 60 fps by itself

Written 2026-11-29 for Majeric, from a research round and a read of the loader's code. **Nothing here is built,
measured or run.** To-do: `perf-frame-rate-governor`.

Majeric (2026-11-29): "I don't know how to optimize the loading strategies for the assets in this world that makes
sense intuitively." And: could a neural network find the strategy that "maximizes visibility while maintaining a
minimum frame rate"?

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
    S0["0. The measuring rig<br/>and a baseline of today's game"] --> S1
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
| 0 | The measuring rig ("Architecture: the measuring rig"), pieces R1 to R3 | One baseline run of about 3 minutes | Medium |
| 1 | `FrameBudget` lends between 1 and 8 ms from the spare time of the last frames | The fixed flight, before and after | Small |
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
| What is seen | A picture-difference score between two saved pictures of the same view: 0 is identical. A standard measure (SSIM, or NVIDIA's FLIP, made for comparing rendered pictures) | A script over pictures from `tools/workshop-photos.py`; the Planet Workshop's sun follows the view, so a view repeats |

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

## Architecture: the measuring rig

This is built first. Until it exists nothing above can be judged, and its first product is a baseline: today's
game, measured, with nothing changed.

### The idea in one picture

A run is a list of **steps**. Each step sets some **dials**, goes to a **view**, waits for the land to settle, and
records **samples** and a **picture**. Afterwards the **scorer** turns the files into numbers and the **rules** turn
the numbers into pass or fail.

```mermaid
flowchart LR
    subgraph plan["What to measure (data)"]
        RP["Run plan<br/>steps: view, dials"]
        VW["Fixed views<br/>farm, town edge, air,<br/>one flight course"]
    end
    subgraph play["In play: Planet Workshop or a build"]
        MR["MeasureRun<br/>walks the steps,<br/>ends at 285 s"]
        DL["Dials<br/>one name, one value"]
        FR["FrameRecorder<br/>a row a frame"]
        VS["ViewShot<br/>a picture a step"]
    end
    subgraph out["On disk: Snapshots/measure/label"]
        TSV["frames.tsv"]
        PNG["pictures"]
        MAN["run.json<br/>what each step was"]
    end
    subgraph judge["After play: edit mode"]
        SC["MeasureScore<br/>frame figures,<br/>picture differences"]
        RL["MeasureRules<br/>pass or fail, and<br/>the table's new values"]
        RPT["report.json"]
    end
    RP --> MR
    VW --> MR
    MR --> DL
    MR --> FR --> TSV
    MR --> VS --> PNG
    MR --> MAN
    TSV --> SC
    PNG --> SC
    MAN --> SC
    SC --> RL --> RPT
    RPT --> WIN["Heliopause > Measure<br/>the window"]
    RPT --> HIS["docs/frame-rate-governor/history.tsv<br/>one line a run, kept in git"]
    RL -.->|"Write to table"| TT["Tuning table"]
```

### The parts

| Part | What it does | Where | Built on |
|---|---|---|---|
| Run plan | A run as data: its steps, each a view and the dials' values. One file per kind of run (baseline, stage 1, the sweep, the levels) | `Assets/Resources/Measure/` (so a build can load them) | new |
| Fixed views | The places: a cell, where the camera stands, where it looks; and the flight course | the same folder | `TestSites`, `CellJump`, the workshop's `cell:` step |
| `MeasureRun` | Walks the steps in play. Per step: set dials, move, wait for the loader's round to settle, record for a fixed time, take the picture. Ends at 285 s whatever state it is in and says how far it got | `Game/Debug` | `SpikeFlight`'s phases |
| Dials | Everything a run may change, each behind one name: `scale`, `governor` (on, off), `share` (fixed, lent), `levels` (as built, near only), `pixels.<class>`, `handover.<class>`, `reach` | `Game/Debug`, calling `DetailGovernor`, `FrameBudget` and the tuning table | new, small |
| `FrameRecorder` | A row a frame: frame time, CPU and GPU time, triangles, draw calls, the builders' time, the scale, and a mark on frames longer than twice the middle (hitches) | `Game/Debug` | `SpikeFlight`'s row a frame, `FrameBudget.SpentSoFar` |
| `ViewShot` | The picture of a view at a fixed size (1920 by 1080), whatever the window's size | `Game/Debug` | `SceneCapture`, `unity.py shoot` |
| `MeasureScore` | From the files: the frame figures for each step (middle, 95th, 99th, frames late, hitches left out), and each picture's difference from its step's reference picture | `Game/Debug/Editor` | new; SSIM written out in C#, so nothing is downloaded |
| `MeasureRules` | The one place the pass rules live ("How each stage is judged"): the noise floor, the threshold, each stage's gate, and the sweep's choice of each value | `Game/Debug/Editor` | new |
| The window | Heliopause > Measure: the last report, each stage's pass or fail, a cost-against-difference curve for each class, the table's values now and proposed, and a button that writes them | `Game/Debug/Editor` | as `TestQueueWindow` |
| The driver | For agents: takes the editor lock, plays the workshop unfocused, starts a run plan, waits, stops, asks for the score | `tools/measure.py` | `tools/workshop-measure.py`, which it replaces |

One owner each: the rules are in `MeasureRules` only, so the window, the driver and a build all give the same
answer. Python does no judging.

### One run, step by step

```mermaid
sequenceDiagram
    participant Q as Test Queue
    participant D as measure.py
    participant E as Editor
    participant R as MeasureRun
    participant S as MeasureScore and Rules
    Q->>D: an entry Majeric has OK'd
    D->>E: take the lock, play the workshop unfocused
    E->>R: start the run plan
    loop each step, until done or 285 s
        R->>R: set the dials
        R->>R: go to the view, wait for the land to settle
        R->>R: record frames for a fixed time
        R->>R: take the picture
    end
    R-->>D: finished, or cut short at step n
    D->>E: stop play
    D->>S: score the folder
    S-->>D: report.json, a line in history.tsv
    D-->>Q: pass or fail, in a sentence
```

### How the code hangs together

```mermaid
classDiagram
    class MeasurePlan {
        +string label
        +MeasureStep[] steps
        +float secondsEstimated
    }
    class MeasureStep {
        +string view
        +DialValue[] dials
        +string referenceStep
        +float recordSeconds
    }
    class MeasureView {
        +int cell
        +Vector3 back and up
        +Vector3 look
        +Course flight
    }
    class Dial {
        <<interface>>
        +string Name
        +Apply(float value)
        +float Current
    }
    class MeasureRun {
        +Begin(MeasurePlan)
        +int StepsDone
        +bool CutShort
    }
    class FrameRecorder {
        +Start(step)
        +Stop()
    }
    class ViewShot {
        +Take(view, path)
    }
    class MeasureScore {
        +Score(folder) Report
        +Difference(pictureA, pictureB) float
    }
    class MeasureRules {
        +float noiseFloor
        +float threshold
        +Judge(Report) Verdict
        +Propose(Report) TableValues
    }
    MeasurePlan "1" o-- "many" MeasureStep
    MeasureStep --> MeasureView
    MeasureStep --> Dial
    MeasureRun --> MeasurePlan
    MeasureRun --> FrameRecorder
    MeasureRun --> ViewShot
    MeasureRun --> Dial
    MeasureScore --> MeasureRules
    Dial <|.. ScaleDial
    Dial <|.. LevelsDial
    Dial <|.. PixelsDial
    Dial <|.. ShareDial
```

### What makes the numbers trustworthy

| Risk | The answer |
|---|---|
| The editor adds 8 to 10 ms a frame | In the editor only *before against after* is judged. Anything against 16.6 ms itself (stage 4) is run in a build: `MeasureRun` starts from the command line too, as `SpikeFlight` does |
| A picture differs by itself (dither, a dissolve under way) | Each run takes its reference view twice first: that is the noise floor. A step's picture is taken only after the last dissolve has ended |
| The land is still building | A step records only once the loader's round has settled, except on the flight course, where building is what is measured |
| A hitch skews a mean | Middles and hundredths, never means; hitches counted apart |
| The sun | The Planet Workshop's sun follows the view, so a view is lit the same every time |
| A run passes five minutes | The plan knows its estimate; the driver refuses one over 285 s and splits a sweep into runs that fit (a class of thing a run) |
| GPU time reads nought | Frame timing is switched off in the player settings today (`docs/performance-plan.md`); the rig needs it on. One setting |
| Two runs on different days cannot be compared | Each line of `history.tsv` carries the commit, the scene, the view and the machine, and the baseline plan is run again whenever a comparison is wanted |

### The order it is built in

| Piece | What it gives | Check |
|---|---|---|
| R1 | Views, `MeasureRun`, `FrameRecorder`, `ViewShot`, the driver, and the baseline plan | One baseline run, about 3 minutes: today's figures at the three views and on the flight |
| R2 | `MeasureScore` and `MeasureRules` | The baseline scored twice gives the same report; the noise floor is a number |
| R3 | The window and `history.tsv` | Opens on the baseline's report in edit mode |
| R4 | Dials, as each stage brings one (`share` with stage 1, `scale` and `pixels` with stage 2, `levels` with 3b) | Each dial's run plan |

R1 to R3 need nothing from the governor, so they can be built and run before any of it.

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
