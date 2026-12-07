---
name: todo-list
description: Keep Heliopause's to-do list with tools/todo.py - adding Majeric's suggestions and bugs, statuses, notes, parents, "awaiting Majeric's look", rendering and validating. Use whenever Majeric says "todo", reports a bug, makes a suggestion, or work on an item starts, changes or finishes.
---

# The to-do list

`docs/todo.json` is the source (schema `docs/todo.schema.json`); `docs/todo.md` and the journal's to-do page are
generated from it. **Only `python tools/todo.py` changes it.** Read the top of `tools/todo.py` for its workflow.

## Commands

- `list` (id, status, title), `show <id>`.
- `add <section> --title ... --body ... [--status ...] [--requested-by Majeric|Claude] [--parent <id>]`, where the
  sections are next, design, bugs and done. Bugs: `add bugs --status bug`.
- `set <id> --status <status>`: todo, now, look, blocked, decided, idea, bug, fixed, checked, done.
- `set <id> --priority high|normal|low`: the tier at a glance (none is normal). The order within a list still says
  what comes first (`move <id> --top/--before/--after`).
- **Areas:** every open top-level item belongs to a project (`add ... --project <area>`, or `project <id> <area>`;
  `projects` lists them: flight, multiplayer, planets, humble-abode, railways, settlements, fair-weather, cats, ui, story, tools, journal,
  geometry-nodes). Next is one list in priority order with each item's area shown; the other sections gather by area.
- **Regrouping:** `move <id> --under <parent>` makes it a sub-item (related bugs under one, as the physics tests'
  flakes are under `bug-phystest-order-dependent`); `move <id> --to <section>` moves it to another section.
- `note <id> "..."`: a dated note appended to the item. Prefer notes to rewriting the body.
- `render`, then `validate`, after every change.

## When

- **Majeric says "todo" or makes a suggestion:** add it at once, in their words ("Majeric (date): ..."), with what
  you know that will help whoever does it: the files involved, the likely cause, what to check. Say so in one line
  and carry on with the current work.
- **A side bug turns up:** `add bugs --status bug --requested-by Claude`, and don't chase it.
- **Built work is ready:** `set <id> --status look` (it stays where it is, at the top of Next if it's there).
- **A fix is in:** `set <id> --status fixed` and `note <id> "Fixed, awaiting Majeric's look: <what and how>"`.
  Setting fixed or checked moves a top-level item into the Done section (marked "awaiting your look" or "checked");
  `tidy` moves any stragglers. Only Majeric's look makes it `checked` or `done`.
- **Majeric is to test something** (Majeric, 2026-10-31): a sub-item of the area's `test-<area>`, saying what to do and what
  to look for: `add next --parent test-<area> --status look --title ... --body ...`. Make the parent once, if it isn't
  there: `add next --id test-<area> --title "To test: <area>" --body ... --project <area>`, where `--project` is the
  list's nearest area (`projects`). Move an item already on the list with `move <id> --under test-<area>`.
- **Something is learned but not fixed:** a note with the evidence (numbers, what was ruled out), so the next
  person starts ahead.
- **A request belongs to an existing item:** use `--parent <id>` (it becomes 5b, 5c, ...) or a note, not a
  duplicate.

## Writing items

A title that says what's wrong or wanted in plain words ("Opening the ship's iris door doesn't always work"). A
body that stands alone: who asked and when, what they saw, what's suspected, the files, how to check. No jargon
Majeric didn't use.
