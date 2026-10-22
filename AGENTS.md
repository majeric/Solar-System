# Heliopause: working rules

The game is **Heliopause** (the repo keeps its old name). A Unity 6 space game built on Sebastian Lague's Solar
System: an n-body solar system, a ship with stations inside, an astronaut, the ring habitat **Fair Weather** (a
procedurally generated solarpunk garden city), and the home planet **Humble Abode** with its space elevator. The
developer is **Majeric**; credit them by that name in anything published (journal, docs).

These rules come from Majeric's corrections over many sessions. Follow them exactly; they apply to every agent,
including subagents.

## How Majeric likes to work

- **Check with Majeric before non-essential extras.** Before doing work beyond the explicit request that is not
  necessary to complete it, briefly explain the extra task and wait for approval. This includes optional features,
  refactors, documentation, tools, skills and additional validation. Keep essential implementation and proportionate
  verification within scope; do not use them to justify optional work. This rule takes precedence over guidance
  to proactively leave tools or other improvements behind.
- **Short answers.** No essays or option surveys in chat. Answer what was asked; offer at most one recommendation.
  Make one change at a time.
- **Suggestions go on the to-do list,** not done on the spot, unless Majeric says to do it now. Then keep working
  on the top priority without waiting to be told.
- **Side bugs go on the to-do list** unless they block the current fix. A small fix stays small: "20 minutes is too
  long for a simple UI fix."
- **Ask Majeric to test** when reproducing something yourself would be slow. A short, specific question ("which
  station? what did the prompt say?") often beats an hour of setup.
- **Commit only after Majeric has looked** and is happy, and only when asked. Never push unless asked.
- **Send screenshots** (SendUserFile) when a visible task is done.
- **Fable (the big model) only for hard problems, and ask Majeric first.**
- **Downloads need permission:** name the file, its source and size, and wait for a yes.

## The to-do list

`docs/todo.json` is the list (schema `docs/todo.schema.json`); `docs/todo.md` is generated from it. Change it only
with `python tools/todo.py` (list, show, add, set, note, done, now, render, validate): hand edits to either file are
lost. After changes: `python tools/todo.py render` and `validate`. Mark fixes `fixed` with a note ending "awaiting
Majeric's look"; only Majeric's check makes them done.

## The Unity editor is shared: never disturb a player

Majeric often plays while agents work, and several agents may share the one editor.

1. **Never save a script or shader under `Assets/`, refresh, compile or enter play mode while the editor is
   playing.** Check first, every time:
   `unity command eval --no-banner --format json --code 'return UnityEditor.EditorApplication.isPlaying.ToString();'`
   If it says True, or the check doesn't answer, stop. Saving a script mid-play recompiles the game under the
   player; it has happened several times, and Majeric was not pleased. Prepare changes as a patch in your scratch
   folder and apply them once play has stopped.
2. **Take turns.** When more than one agent is working, say "taking the editor: <what>, ~N min" to the others
   (SendMessage) before compiling or entering play mode, and "editor free" when you're done (out of play mode,
   compile clean). Don't compile other agents' half-finished edits.
3. **Type-check without the editor:** `python tools/typecheck.py` compiles both assemblies with Roslyn outside
   Unity, new files included. Use it before touching the editor.
4. See the `unity-editor-ops` skill for the eval limits, running long jobs, compiling, renders and play-mode tests.

## Testing

- Changes to physics, the player or the ship need the physics tests (`tools/physics-tests.sh`, tests in
  `Assets/Scripts/Game/Debug/PhysicsTests.cs`), but **run only the tests the change touches**, not the whole suite,
  unless Majeric asks. Add a test for each new behaviour or fixed bug.
- **Tests must be meaningful.** Set them up at a standard site: `TestSites.Place("<site>")`
  (`Assets/Scripts/Game/Debug/TestSites.cs`: fair-weather-pad, humble-abode-town, elevator-base, elevator-dock,
  humble-abode-orbit, deep-space), not wherever things happen to land. Dropping the ship onto trees tests nothing
  Majeric cares about. Add a site there rather than improvising one.
- Changes to shared assets, shaders or generation code: check every other space that uses them, not just the one
  you're working on (Fair Weather, Humble Abode, the other planets, the ship's cabin).
- Fair Weather's generator changes that are meant to be structural must regenerate byte for byte (see the
  `fair-weather-generator` skill).

## Look and art

- **Only real light sources.** No fake glows, fill lights or ambient boosts to make something readable; fix the real
  light (a lamp, a window, the sun's angle). Emissive surfaces are fine where there is a real lamp.
- **Art from code or CC0 packs only**; never AI model generators. The style is Quaternius's middle ground: low poly,
  flat colours, stylised but not toy-like. Textured realistic packs and chunky cartoon kits are both out. See the
  `asset-sourcing` skill.
- Organic surfaces use Humble Abode's dappled noise texturing (the Earth shader's look).
- Fair Weather's brief: a hard-SF megastructure holding a soft, optimistic solarpunk civilisation (white curved
  terraced buildings, planting everywhere, blue glass, cyan only for transit, lights and railings; paths, no roads).
- Humble Abode's setting: the solarpunk civilisation left recently (the players were asleep) after restoring the
  wilderness. Mostly wild; a few abandoned towns being reclaimed; older ruins; a few working stewardship posts.
  Decorations reflect latitude. Plan: `docs/humble-abode-decoration-plan.md`.

## Code

- **Code style follows Rider** (Majeric, 2026-10-04: clear the yellow): Rider's inspections are the standard, and code
  should leave no warnings in its Problems view. Tabs, Allman braces, and **braces on every `if`, `else`, `for`,
  `foreach` and `while` body**, even one line. **Explicit types, not `var`**, in new and edited code. `///` comments
  stay sparse plain British English that explain why, but must be valid XML doc text: write `&lt;` `&gt;` `&amp;` (or
  words) instead of `<`, `>`, `&`. No `#region`. Keep changes minimal and local.
- Files are CRLF; keep their line endings when editing with scripts.
- New `.cs` files need a `.meta` with a fresh GUID.

## Writing (journal and docs)

- The development journal is `docs/journal/` (one HTML page per article, a card on `index.html`, pager links).
  "Update the journal" means **new articles** for new work; only small additions go into an existing one.
- Tell problems as **stories with a setup** (what we were doing, what we expected, what happened, ideally in
  Majeric's words, what we tried, the cause, the fix, the lesson), not symptom/cause/fix lists.
- Tutorials: the `write-tutorial` skill.

## Skills (in .Codex/skills/)

Load the one that fits before starting: `unity-editor-ops` (driving the shared editor), `physics-tests`,
`bug-hunting`, `safe-file-edits`, `review-renders`, `todo-list`, `commits`, `explaining-to-majeric`,
`agent-briefing`, `real-lighting`, `shader-pitfalls`, `frames-and-origin`, `code-built-geometry`,
`performance-budgets`, `hud-ui`, `ship-model`, `fair-weather-generator`, `humble-abode-decoration`, `asset-sourcing`,
`journal-article`, `write-tutorial`, and `solar-system-facts` for quick numbers.

## Working with other agents

When you brief a subagent, use the `agent-briefing` skill: it lists what every brief must say (ownership of files,
the editor protocol, what not to run, time-boxes, how to report).

## The web

Be polite to small sites (OpenGameArt and similar): one request at a time with pauses, only the pages you need. Never
disguise scripted requests as a browser. If a site refuses, use the browser pane at a human pace or ask Majeric.
