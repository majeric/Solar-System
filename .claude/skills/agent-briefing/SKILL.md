---
name: agent-briefing
description: Write the brief for a subagent working on Heliopause, and coordinate several agents at once - file ownership, the shared-editor protocol, what not to run, time-boxes, reporting. Use whenever spawning an agent (Agent tool) or running more than one at a time.
---

# Briefing agents

A subagent starts with none of this session's context except CLAUDE.md. Every brief must be self-contained and
cover the points below. Short beats vague: list facts with file paths.

## Every brief says

1. **The goal in Majeric's words**, quoted, plus what "done" looks like (renders, a passing check, a report). Name
   the area's visual target and live goals from `docs/visual-targets.md`, and tell it to start from that target.
   Name the area's entries in `docs/ARCHITECTURE_INDEX.md` (its authority, active plans and known conflicts).
2. **What's known:** the files involved with paths and what they do, findings so far, earlier dead ends.
3. **Ownership:** the files it may edit, and the files other agents own right now (name the agents). Two agents in
   one file is how work gets lost.
4. **The editor:** it shares the editor with Majeric and the named agents. Check `isPlaying` before any save into
   Assets, refresh, compile or play; take turns through `tools/unity.py`'s editor lock (compile and the test scripts queue themselves; wrap sequences in `locked`); type-check with
   `python tools/typecheck.py` first. Point it at the `unity-editor-ops` skill.
5. **Tests:** which physics tests it may run (only those its change touches; never the whole suite unless Majeric
   asked), and that test setups must be meaningful (a clear, representative spot).
6. **Limits:** time-box (stop and report after ~20 minutes stuck); side bugs to the to-do list via
   `tools/todo.py`; no commits; no downloads; no scene saves with unsaved changes; only real lights; art from code
   or CC0.
7. **The world check:** there is none for the current world (the layout) yet: the old World Check only drove the old
   streamers and was retired on 2026-10-29 (to-do `a-world-check-for-the`). Until it exists, world work names the
   layout tests it ran (`LayoutTests`, `CellPackTests` and the rest under Assets/Scripts/Game/Layout/Editor/).
8. **The report:** concise, with files changed, what was verified and how, what's still rough, tests run, to-do items
   added, render paths.

## Choosing agents

- Only one agent should hold the editor for long; give the others work that type-checks outside it.
- Fable (the big model) only for hard problems, and only with Majeric's yes.
- Pick the cheapest model that keeps the quality (CLAUDE.md, "Working with other agents"): Haiku and low effort for
  runs, checks and lookups; Sonnet and medium effort for investigations, catalogues and pattern-following code; Opus
  for new designs, hard algorithms and foundations. Note each agent's model, and whether its work needed redoing, in
  the to-do item `agent-model-trial`.
- Don't duplicate a running agent's topic; message it instead (SendMessage to its name).

## While they run

- Messages reach an agent only between its steps; a long test run delays them. For a status without waiting, read
  its transcript (subagents/agent-<id>.jsonl in the session folder) with a script that prints its last few actions
  and times, never the whole file.
- Stopping an agent loses its working memory, not its files: check `git status` and the editor state (still in
  play mode?) afterwards and tell Majeric what it left.
- Relay agents' reports to Majeric in short plain language: what changed, what needs their look or a test run,
  what's blocked on them.
