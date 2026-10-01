---
name: commits
description: Commit Heliopause's work the way Majeric wants - only when asked and after their look, grouped by subject, messages in the project's plain descriptive style, and nothing temporary committed. Use when Majeric says "commit".
---

# Committing

## When

Only when Majeric asks, and only work they've looked at and are happy with. Never push unless asked. Never amend or
rewrite pushed history. Work is on the branch in use (e.g. `larger-solar-system`); the main branch is `Development`.

## Grouping

"Commit in groups": one commit per subject (the ladder; the elevator's lights; the generator split; a journal
article), not one commit of everything. Stage by path (`git add <files>`), check `git diff --cached --stat`, and leave
out work Majeric hasn't seen (say what you left out).

## Messages

Match the log (`git log --oneline`): a plain sentence or two of what changed, in British English, e.g. "Rideable glass
space elevator with seats and stations; Fair Weather far level of detail and budget hooks". To-do-only commits start
"To-do:". End with the attribution line the session asks for.

## Never commit

Scratch and temporary files: `Temp/`, `Snapshots/`, `*.blend1`, `__pycache__/`, root zips, debug scripts marked
temporary (delete them first). The generated `docs/todo.md` goes in with `docs/todo.json`. Generated Fair Weather data
goes in with the generator change that produced it.

## Before committing

`python tools/typecheck.py` clean, the editor compiled clean, the relevant tests' results known (and stated in the
message or to Majeric if something fails for a known reason).
