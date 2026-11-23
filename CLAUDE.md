# Heliopause: working rules

The game is **Heliopause** (the repo keeps its old name). A Unity 6 space game built on Sebastian Lague's Solar
System: an n-body solar system, a ship with stations inside, an astronaut, the ring habitat **Fair Weather** (a
procedurally generated solarpunk garden city), and the home planet **Humble Abode** with its space elevator. The
developer is **Majeric**; credit them by that name in anything published (journal, docs).

These rules come from Majeric's corrections over many sessions. Follow them exactly; they apply to every agent,
including subagents.

## Evolve toward the visual targets

Majeric (2026-11-02): "My expectation is that everything that we do is an evolution towards a visual target. I
created that help shape these goals. I expect everything to be recorded and tracked and only until I explicitly
abandon an approach or goal do we set it aside." Majeric's visual targets (such as the Landscape scene,
`Assets/GeometryNodes/Landscape/`) and goals are listed by area in `docs/visual-targets.md`. Read the area's entry
before briefing or building, start from its target and reuse what it already has, and name it in every brief. A goal
or approach stays live until Majeric explicitly sets it aside; no agent drops or replaces one on its own judgement.
Record new targets, goals and Majeric's decisions there as they come. The first farms ignored the Landscape scene
and came out "awful".

## Research first, and solve the seams

Majeric (2026-10-25): "Before reinventing the wheel check to see if there's an existing solution." Before a
non-trivial fix or a new system, find how the real world and other games already solve it, itemise the options, then
pick one; show Majeric the options when the choice is big. And when work is split into layers or agents, visit
where the slices meet and solve that seam on purpose, with one owner per place. See the `research-before-solving` skill.

## Read the architecture index first

`docs/ARCHITECTURE_INDEX.md` maps each subsystem to its code, its authoritative plan and its state.

1. Before planning a substantial change, read the index.
2. Before changing a subsystem, read the plan or doc the index names as its authority.
3. Keep the decisions recorded there unless Majeric explicitly changes them; a better idea is a question for
   Majeric, not a change.
4. When a plan is created, completed or superseded, update its line in the index in the same piece of work.
5. Before implementing, check the change against the subsystem's plans and the index's "Known conflicts"; name any
   conflict to Majeric and wait for the call rather than picking a side.

Every subagent brief names the index entries for its area.

## Context and token efficiency

Use Majeric's subscription limits efficiently, never at the cost of correctness, required verification or architectural
consistency.

1. Start from the architecture index (above) and read only the plans it links for the task.
2. Search for the symbols and files you need before reading whole directories or large files.
3. Reuse findings already verified in the session or recorded in the docs; don't investigate the same thing twice.
4. Delegate selectively: a subagent for a focused, independent investigation that would otherwise fill the main
   session's context, returning a concise summary. No unnecessary parallel agents. Models per "Working with other
   agents" below.
5. Keep responses under about 150 words by default: conclusions, decisions and blockers first; expand when asked.
6. Before a major context reset, record active plans, decisions, progress and open issues in the right documents.
7. Update existing documents rather than creating duplicates; keep indexes short and link to the detail.

## The most important rule: leave tools behind

As you build new things, create the **skills** (`.claude/skills/`), **rules** (this file) and **tools** (`tools/`,
reusable classes like `TestSites`) that will help Majeric and every agent make similar content **faster, more
efficiently and with fewer errors** next time. Majeric ranks this above the other rules. After each piece of work,
ask what would have made it quicker or safer, build or update that, and say in your report what you added. Keep what
you add small, correct and up to date; fix it when it turns out wrong.

## How Majeric likes to work

**Two modes** (Majeric, 2026-10-27). Know which one you are in:

- **Interactive developer mode** (Majeric is here, talking with you): Majeric asks, you build it, **Majeric tests
  it**. Don't run your own tests, fly-overs or screenshots; implement, compile, say "ready to test" and what to look
  for.
- **Independent agent mode** (Majeric is away, e.g. asleep, and has left you work): build and compile, and leave testing until
  Majeric gives permission (see the testing rule under Testing).

- **Say when a decision works against Majeric's own goals, then offer a choice** (Majeric, 2026-11-11: "I know you
  defer to me... but I need you to tell me when I make decisions that work against my interest"). Before acting on or
  passing on a decision, check it against Majeric's broader goals (the visual targets, 60 fps, multiplayer, gameplay,
  the house rules). If it works against one, explain why in a line or two, with the cost, and offer a choice (keep it,
  or a better option) with the question tool. Then do what Majeric chooses, and don't argue twice.
- **Finish what was agreed** (Majeric, 2026-11-17: "complete all the [work] that we agree on and not partially
  complete work"). When Majeric and you have agreed a piece of work, do all of it: every part named, built, compiled,
  checked in proportion and recorded, before reporting it or moving to something else. Don't stop at a first slice
  and offer the rest as a follow-up, and don't hand back "compiles, not run" where running it was part of the work.
  The only ways out are Majeric's: if finishing turns out to be wrong, impossible or much larger than agreed (the
  Town Kit, which the world doesn't place), stop at once, say what is done and what is not, and ask whether to
  finish, change or drop it; then do what Majeric chooses. Work left part-done by Majeric's choice goes on the to-do
  list as unfinished, never in a report as done. Agree the scope small enough to finish: short, iterative work still
  holds, as whole pieces. What only Majeric can do (a look, a test, a decision) is not yours to finish: name it.
- **Check with Majeric before non-essential extras.** Before doing work beyond the explicit request that is not
  necessary to complete it, briefly explain the extra task and wait for approval. This includes optional features,
  refactors, documentation, tools, skills and additional validation. Keep essential implementation and proportionate
  verification within scope; do not use them to justify optional work. This rule takes precedence over guidance
  to proactively leave tools or other improvements behind.
- **Short answers.** No essays or option surveys in chat. Answer what was asked; offer at most one recommendation.
  Make one change at a time.
- **Suggestions go on the to-do list,** not done on the spot, unless Majeric says to do it now. Then keep working
  on the top priority without waiting to be told.
- **Bugs you come across go on the to-do list, and you carry on.** Finish the task, then tell Majeric about the
  deficiencies. Fix a bug straight away only if it directly stops you completing the task. A small fix stays small:
  "20 minutes is too long for a simple UI fix."
- **Short, iterative work Majeric can evaluate personally**, not long runs or planning: "focus on progress, not
  planning progress." Deliver a small visible result, show it, let Majeric steer.
- **Ask Majeric to test** when reproducing something yourself would be slow. A short, specific question ("which
  station? what did the prompt say?") often beats an hour of setup.
- **Commits are free; ask before pushing** (Majeric, 2026-11-04). Commit checkpoints whenever useful, grouped by
  subject; never push without asking Majeric first.
- **Send screenshots** (SendUserFile) when a visible task is done.
- **Fable (the big model) only for hard problems, and ask Majeric first.**
- **Downloads need permission:** name the file, its source and size, and wait for a yes.

## The to-do list

`docs/todo.json` is the list (schema `docs/todo.schema.json`); `docs/todo.md` is generated from it. Change it only
with `python tools/todo.py` (list, show, add, set, note, done, now, render, validate): hand edits to either file are
lost. After changes: `python tools/todo.py render` and `validate`. Mark fixes `fixed` and built work `look`, with a note ending
"awaiting Majeric's look"; only Majeric's check makes them done. Give every item an area (`--project`) and, where it
stands out, a priority (`--priority high|low`): see the `todo-list` skill.

## The Unity editor is shared: never disturb a player

Majeric often plays while agents work, and several agents may share the one editor.

1. **Never save a script or shader under `Assets/`, refresh, compile or enter play mode while the editor is
   playing.** Check first, every time:
   `unity command eval --no-banner --format json --code 'return UnityEditor.EditorApplication.isPlaying.ToString();'`
   If it says True, or the check doesn't answer, stop. Saving a script mid-play recompiles the game under the
   player; it has happened several times, and Majeric was not pleased. Prepare changes as a patch in your scratch
   folder and apply them once play has stopped. **Exception** (Majeric, 2026-10-07): if a game no agent started has
   had no input for 5 minutes, Majeric is doing something else: stop the play and carry on. `python tools/unity.py`
   does this for you (`playing` and every editor command check `InputIdle.Seconds`); agents' own sessions, started
   with `unity.py play`, are never stopped this way. **Blocked by play? Ask at once** (Majeric, 2026-11-11: "If you are blocked by
   the editor being in play mode.... ASK SOONER if you can use it"): as soon as work is waiting on the editor, the coordinating
   session asks Majeric whether it may stop play and use it, saying what is waiting. A subagent doesn't wait either: it stages
   its change as a patch, reports, and the coordinator applies it.
2. **Take turns through the editor lock, not messages** (Majeric, 2026-09-30). `python tools/unity.py compile`,
   `gn-examples`, `tools/geonodes-tests.sh` and `tools/physics-tests.sh` hold `Temp/editor.lock` only while they
   run; anyone else waits in line automatically. For a sequence, wrap it once:
   `python tools/unity.py --who <name> locked "<what>" -- bash -c "python tools/unity.py compile && bash tools/geonodes-tests.sh"`.
   `lock-status` shows who has it. compile type-checks first and never compiles code that doesn't build. Keep files
   under Assets building at all times (write, then type-check straight away), since anyone's compile takes them.
3. **Use `python tools/unity.py`** (playing, eval, compile, play, stop, site, sun, wait-sun, shoot, sheet,
   gn-examples, locked, lock-status) rather than hand-written eval loops: it checks play mode for you.
   **Auto-refresh is off** (Majeric, 2026-10-01): the editor doesn't see changed files until refreshed. The test scripts,
   `gn-examples` and `play` refresh and compile first by themselves; before anything else (a render, an eval of new
   code), run `python tools/unity.py compile`. If the editor doesn't answer, it may be busy, not playing: wait and ask again.
4. **Agents play unfocused** (Majeric, 2026-10-31): entering play mode, set Play Unfocused first (`UnityEditor.PlayModeWindow.SetPlayModeFocused(false)`), so the editor doesn't take the keyboard from whatever Majeric is doing. `unity.py play` does this; anything else that enters play must too.
5. **Type-check without the editor:** `python tools/typecheck.py` compiles every assembly (the Geometry Nodes package's GeometryNodes and GeometryNodes.Editor, the game's Heliopause.GeometryNodes and .Editor, and Assembly-CSharp and -Editor) with Roslyn outside
   Unity, new files included. Use it before touching the editor.
   For Geometry Nodes, `python tools/geonodes-harness.py <file.cs>` also runs node code outside Unity for real
   numbers (see the `geometry-nodes` skill).
6. See the `unity-editor-ops` skill for the eval limits, running long jobs, compiling, renders and play-mode tests.

## Testing

**The testing rule** (Majeric, 2026-10-31; it overrides everything else in this file and every skill, and binds every agent):

1. **No new test and no test run without Majeric's express permission.** Each time. A brief or a to-do item doesn't count.
   Majeric can give that OK by turning on Auto in Heliopause > Test Queue, for the entries and total time shown at that moment;
   entries added later wait for the next OK (Majeric, 2026-11-01: "Only entries I've seen"). The 5-minute limit stays, per test,
   and nothing else in this rule changes.
2. **Give an estimate of how long it will take when asking,** whether creating a test or running one.
3. **No test or test run takes longer than 5 minutes.** Split tests into compartments so each fits. A test still going at
   5 minutes is ended there and then, whatever state it's in, and reported as cut short with what it had shown.
4. **A new feature gets at most a test that takes 5 minutes to run.**

**Why:** testing was eating Majeric's time and machine without moving the game forward. One rail agent ran for over 90
minutes, much of it repeated play sessions, for fixes much smaller than that. There's one shared editor, so every run
blocked Majeric and the other agents. Majeric was there to look, yet briefs gave agents long lists of proof to meet, which
kept them running. A flaky test took much of that time and was probably a false alarm, while Majeric found the real
problems faster by riding the train and looking. Majeric asked for faster testing twice, and it took "stop" to end it.
So these rules put the decision with Majeric: they choose what gets tested, they know the cost up front, and nothing can
run away for hours.

All automated tests and their scripts were deleted at Majeric's request on 2026-10-31 (`e8272c1`; `461d43a` has them). Lines
below and in skills that call for them no longer apply: they describe how to set up a test once Majeric has allowed one.
Compiling and `python tools/typecheck.py` are not tests. Agents may run `python tools/layer-scan.py` freely, without asking
(Majeric, 2026-10-31): it's read-only and takes seconds.

**What the rule is for, and what it doesn't stop** (Majeric, 2026-11-11): "My issue with you testing and why I created the
rule was that you weren't testing proportional to the change." And: "The testing rule doesn't prevent you from looking at
prefabs or scenes." So looking is not testing: open a scene or a prefab, read what's in it, read the baked data, look at
what a window shows. Don't build for hours blind and then say the rule stopped you looking; that has happened, and it
annoyed Majeric as much as the long test runs did. Where a check is wanted, size it to the change and say what it is and
how long.

**Test in the lightest place that shows it** (Majeric, 2026-11-21: "when testing, use lighter weight environments over heavier
weight environments. model workshop, planet workshop then the Large Solar System only when absolutely necessary"). In order:
a model workshop (the model bench `ModelBench.unity`, the Building, Geometry Nodes and Solar Array workshops: one model or
graph, in edit mode where it can be); then the Planet Workshop (`PlanetWorkshop.unity`, `python tools/workshop-photos.py`: the
planet's surface, railways and cells, about 40 to 60 s to play); and `LargeSolarSystem.unity` only when the check truly needs
what only it has (the astronaut, the ship, a ride, orbits, the whole game). Say in the request which place and why; asking
for the solar system means saying why the lighter ones can't show it. The testing rule above still holds in every one of them.

**Part of the work is making the next check faster** (Majeric, 2026-11-12: "part of development, should be dedicated to reducing
test time"). Whenever a piece of work needed a check, spend some of it on the check itself: a count that reads the baked plan
instead of a bake, a dry run in memory, a picture rendered in edit mode, a faster place to play. What exists: the Planet Workshop
plays in about 60 s where the solar system's scene takes about 150 s, and its sun follows the view, so use it for anything that
needs no astronaut or ship (`python tools/workshop-photos.py`: several pictures in one session, aimed at a cell or at a railway's
crossing); `GraphLibrary.Start` renders any graph's picture in edit mode in under a second; `MeetingsReport` (`Write`, `DryRun`,
`DryRunRailway`, `Variants`), `StubsReport` and `RiverSeamCheck` count from the plans without baking. Say in your report what you
made faster, and how long the check took.

**Asking Majeric to test** (Majeric, 2026-10-31: "When an agent wants me to test something, it should add it to a new
subcategory in the todo list associated with it's area."): each area has one parent item, id `test-<area>`, titled "To test:
<area>". Each thing to test is a sub-item under it (`--parent test-<area>`) saying what to do and what to look for. See the
`todo-list` skill.

- Physics tests are for changes to **how physics works** (the player, the ship, vehicles, frames, gravity, contacts
  code). New geometry, colliders, places or visuals are not a physics change: no physics test (Majeric, 2026-09-30).
- Changes to physics, the player or the ship need the physics tests (`tools/physics-tests.sh`, tests in
  `Assets/Scripts/Game/Debug/PhysicsTests.cs`), but **run only the tests the change touches**, not the whole suite,
  unless Majeric asks. Add a test for each new behaviour or fixed bug.
- **Tests must be meaningful.** Set them up at a standard site: `TestSites.Place("<site>")`
  (`Assets/Scripts/Game/Debug/TestSites.cs`: fair-weather-pad, elevator-base, pad-space-elevator,
  elevator-dock, humble-abode-orbit, deep-space, terrain-seam (across the planet collider's tiles), and
  and `layout-cell-<n>` for any cell of the world layout; the old settlements', pads' and ruins' sites went with them
  on 2026-11-11), not wherever things
  happen to land. Dropping the ship onto trees tests nothing
  Majeric cares about. Add a site there rather than improvising one.
- **Geometry Nodes work: unit tests only** (`tools/geonodes-tests.sh`), no screenshots or visual checks, and no
  thinking time on extras: Majeric wants fast iteration there (2026-09-30).
- Changes to shared assets, shaders or generation code: check every other space that uses them, not just the one
  you're working on (Fair Weather, Humble Abode, the other planets, the ship's cabin).
- Changes to the shared builder must leave Humble Abode's baked files and planning checksum matching
  (`tools/layout-checksums.py`, `tools/plan-checksum.py`), unless they change Humble Abode on purpose, which gets its own
  commit and a fresh baseline (Majeric, 2026-11-01).

## Look and art

- **Only real light sources.** No fake glows, fill lights or ambient boosts to make something readable; fix the real
  light (a lamp, a window, the sun's angle). Emissive surfaces are fine where there is a real lamp.
- **Art from code or CC0 packs only**; never AI model generators. The style is Quaternius's middle ground: low poly,
  flat colours, stylised but not toy-like. Textured realistic packs and chunky cartoon kits are both out. See the
  `asset-sourcing` skill.
- **Places have hero items, not every cell** (Majeric, 2026-10-31: "I think I over stated my 'hero' rule given that Voronoi cells are as small as they are. They all don't have to have hero items. Only some."). A hero item is one thing that answers "why am I here?" (2026-10-01). In a forest, an
  unusual tree; in a city, a stand-out building. Generated places pick theirs on purpose, not by chance.
- Organic surfaces use Humble Abode's dappled noise texturing (the Earth shader's look).
- Fair Weather's brief: a hard-SF megastructure holding a soft, optimistic solarpunk civilisation (white curved
  terraced buildings, planting everywhere, blue glass, cyan only for transit, lights and railings; paths, no roads).
- **The solarpunk aesthetic is the house style everywhere, not just on the ring** (Majeric, 2026-10-22: "Don't
  forget our solarpunk aesthetic for the buildings"). Humble Abode's villages, towns and cities are built in it too:
  white curved terraces, planting on roofs and terraces, blue glass, cyan only for transit. The managed landscape
  below says the country is looked after; solarpunk is what stands in it. Hedges and stone walls in the landscape are
  wanted; what a BUILDING is made of is the open question (see the roof below).
- **Humble Abode's setting: nothing is completely wild** (Majeric, 2026-10-22: "Let go of the wild concept... I think it's continued to block my
  efforts in creating an interesting and compelling procedurally generated environment. I want forests and trees and wild lands yes. I want
  cities and settlements. I want to look across the landscape and see that it's lived in"). He pointed at England as
  shorthand and then said plainly what he meant: "'English Landscape' is just a reference to the idea that nothing is
  completely wild. Even their forests look manicured. It's not about the English aesthetic." So the rule is
  **everything reads as looked after**, forests included — not a style. A managed wood has tended edges rather than
  ragged fringes, thinned and evenly spaced stands, a clear understorey with no tangle or deadfall, rides and paths
  through it, and deliberate boundaries where it meets open ground. The wild is one region among several, not the
  matrix everything else sits in. Boundaries and the network between places (walls, shelterbelts, lanes with verges,
  copses in field corners, footpaths) are what make country read as looked after from a distance. **Hedges and stone
  walls are wanted** (Majeric, 2026-10-22: "I do like the hedges and stone walls etc. that would look cool") — not
  because they are English, but because they look good and they are the enclosure pattern that reads as managed. **Fields are an extension of a settlement and take up more room than it does**
  (Majeric, 2026-10-22), grading outward — gardens and allotments by the houses, then worked fields, then rougher
  pasture and coppice, then wild. Towns are built in layers over time, so an old core sits inside later, more regular
  building. **But no clutter** (Majeric, 2026-10-22): "Items would have been tidied away by robots. It would be clean
  pristine environments but empty." So lived-in reads at the LANDSCAPE scale and pristine at the PROP scale — the
  fields, hedges, walls, gates and lanes say the place is worked; the close-up has nothing lying about. Build the
  structure of use (walls, gates, hedges, outbuildings, lean-tos, signs, awnings) and not the litter of it (gear in
  yards, tools, crates, washing, bins left out). Clean, swept and empty.
  Decorations reflect latitude and rainfall. Plan: `docs/humble-abode-decoration-plan.md` (written to the
  old premise in places), `docs/city-generation.html`.

## Code

- **Generated objects get meaningful, human-readable names** (Majeric, 2026-10-01): never "Mesh 0" or "Light 9".
  Name what a thing is and group it under what made it (City > Core > Lamps > Lamp 3), so the hierarchy reads like
  the place.

- **Every generator asks and reserves** (Majeric, 2026-11-11: "Every procedural gen system needs to use the reservation
  system"). Anything a generator places in the world asks the claims first (`WorldClaims`, `ClaimRules`) whether it may
  stand there, and records its own claim so others see it; nothing is placed by its own arithmetic alone. Where two
  things share a place, one owner decides that meeting. See `docs/world-plan.md`, "Four layers, one claims map".
- **Graphs stay small and grouped** (Majeric, 2026-10-11): every Geometry Nodes graph must be well organised and
  readable. A graph of more than about **25 nodes** (one screen) gets split into named node groups, nested as deep
  as needed, each a meaningful part (Shuttle > Engine > Cowl and Intake). Build them with a `Part(b, name, build)`
  helper, as `ShipGraph` and `ShuttleGraph` do; it forwards only the inputs a part uses. Check a graph's counts after
  building it.
- **Build models modularly** (Majeric, 2026-10-28): look for ways to make a model from a kit of shared parts that are
  mixed, scaled and turned — tree variants on the same trunk, buildings from blocks mixed and matched — rather than a
  one-off mesh each. Batched drawing costs by the number of distinct parts in view, not of objects, so variety stays
  cheap. Keep the parts as instances drawn in batches per area (as `LayoutWoods` does), not a GameObject per part.
- **Solid models are closed and manifold** (Majeric, 2026-11-06): buildings, bridges and every other solid kit part
  have no open edges, flipped faces or faces passing through each other, and parts that meet (stacked tiers, joined
  rows) meet on shared edges rather than overlapping. Check with `python tools/manifold-report.py` (under the editor
  lock) before committing a new or changed part. Trees and plants are exempt (open stems are cheaper; 2026-11-02).
- **The game is on URP** (Majeric, 2026-11-01: "DO the URP conversion"). Forward+, gamma, Render Graph, on 6000.3. New shaders are plain
  vertex/fragment shaders with `UniversalForward`, `ShadowCaster` and `DepthOnly` passes, lit through `UrpLit`, their properties inside
  `UnityPerMaterial`, with their maths in shared `.hlsl` includes. Surface shaders and `ForwardBase` passes draw pink. These never run:
  `OnRenderImage`, `OnPreRender` / `OnPostRender`, `Camera.onPreCull`, camera command buffers, `GrabPass`. Use `CameraEvents` and a pass in
  `CameraSplitFeature`, and draw only in a pass's render function, never while recording. See the `shader-pitfalls` and `real-lighting` skills.
- **Code style follows Rider** (Majeric, 2026-10-04: clear the yellow): Rider's inspections are the standard, and code
  should leave no warnings in its Problems view. Tabs, Allman braces, and **braces on every `if`, `else`, `for`,
  `foreach` and `while` body**, even one line. **Explicit types, not `var`**, in new and edited code. `///` comments
  stay sparse plain British English that explain why, but must be valid XML doc text: write `&lt;` `&gt;` `&amp;` (or
  words) instead of `<`, `>`, `&`. No `#region`. Check a file with Rider's `lint_files` or `get_file_problems` (the
  `rider` MCP server) after editing it. Keep changes minimal and local.
- Files are CRLF; keep their line endings when editing with scripts.
- New `.cs` files need a `.meta` with a fresh GUID.

## Writing (journal and docs)

- The development journal is `docs/journal/` (one HTML page per article, a card on `index.html`, pager links).
  "Update the journal" means **new articles** for new work; only small additions go into an existing one.
- Tell problems as **stories with a setup** (what we were doing, what we expected, what happened, ideally in
  Majeric's words, what we tried, the cause, the fix, the lesson), not symptom/cause/fix lists.
- Tutorials: the `write-tutorial` skill.

## Skills (in .claude/skills/)

Load the one that fits before starting: `research-before-solving` (find existing solutions, solve the seams
between layers), `unity-editor-ops` (driving the shared editor), `physics-tests`,
`bug-hunting`, `majeric-snapshots` (Majeric's F8 snapshots: find, read, trace to the cause), `safe-file-edits`, `review-renders`, `todo-list`, `commits`, `explaining-to-majeric`,
`agent-briefing`, `real-lighting`, `shader-pitfalls`, `frames-and-origin`, `code-built-geometry`,
`performance-budgets`, `hud-ui`, `ship-model`, `fair-weather-generator`, `humble-abode-decoration`, `asset-sourcing`,
`journal-article`, `write-tutorial`, `trajectory-predictor` (the navigation predictor), `character-animation` (the
astronaut's poses, avatar and clips), `dual-contour-ground` (shaping and texturing the dual contouring world's
ground, and checking it), and `solar-system-facts` for quick numbers.

## Working with other agents

When you brief a subagent, use the `agent-briefing` skill: it lists what every brief must say (ownership of files,
the editor protocol, what not to run, time-boxes, how to report).

**Use the cheapest model that keeps the quality** (Majeric, 2026-10-22, on trial; review its effectiveness with him):
- **Haiku, low effort:** running tests or scripts and reporting results, lookups, and collecting screenshots.
- **Sonnet, medium effort:** read-only investigations, catalogues, carrying out a written design, and code that
  follows an existing pattern.
- **Opus, the default:** new designs, hard algorithms, and work other agents build on.

Quality comes from the brief: exact files, a definition of done, and the checks the agent must run. Review a cheaper
agent's work before reporting it to Majeric.

## The web

Be polite to small sites (OpenGameArt and similar): one request at a time with pauses, only the pages you need. Never
disguise scripted requests as a browser. If a site refuses, use the browser pane at a human pace or ask Majeric.
