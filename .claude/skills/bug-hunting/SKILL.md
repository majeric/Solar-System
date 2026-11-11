---
name: bug-hunting
description: Investigate a bug in Heliopause efficiently - ask Majeric first, use F8 snapshots and the editor log, time-box, reproduce minimally, suspect the usual culprits, and log side bugs instead of chasing them. Use when Majeric reports a bug.
---

# Hunting a bug

## First, ask

A short, specific question to Majeric (which station? what did the prompt say? how far away?) often beats an hour of
reproducing. Majeric's measurements are gold: "flickers from 250 km, a steady dot by 350 km" pointed straight at a
distance-dependent cause. If a quick check in play would settle it, ask them to try it.

## Evidence

- **F8** in the game saves `Snapshots/<date>_<ID>.txt` (position, body, target, state) and a screenshot, and shows a
  4-character ID in the HUD. When Majeric quotes an ID, the files are `Snapshots/*_<ID>.*`. Ask for one when
  a bug depends on where it happens. From a build (debug tools on in its settings, as for F7) they are in
  `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Heliopause\Snapshots` instead: look there if the ID isn't in the project.
- **The cell's plan**, as Majeric sees it in Heliopause > Cell Inspector:
  `python tools/unity.py eval 'return Layout.CellInspectorWindow.Text("Humble Abode", 10335);'`. Look for an existing
  window like this before writing a reader of your own.
- The editor log: `%LOCALAPPDATA%\Unity\Editor\Editor.log`. `PerfProbe` logs frame times.
- Measure in play with eval (positions, velocities, contacts) before changing code.

## Time-box

About 20 minutes on a simple fix. If it isn't converging, write down what you learned on the to-do item and move on
or ask. A side bug found on the way goes on the list, not into this fix. There are no automated tests now (deleted 2026-10-31); no test is made or run without Majeric's express permission
(testing rule, `CLAUDE.md`), so ask Majeric to try it instead.

## Usual culprits here

- **Two things answering one input:** overlapping trigger zones (the iris door toggled twice).
- **A distance threshold:** float precision, a level of detail switch, the camera split at 100 km.
- **Order-dependent state:** tests or systems relying on what ran before (seats still held, anchors, docking views).
- **A frame mismatch:** transform versus physics pose, a stale direction on a turning planet, a missing velocity match.
- **Renders lying:** a render can differ from the game view (resolution, a camera without the post effects); since
  2026-10-08 the sun aims at each camera as it renders (SunShadowCaster), so far render cameras are lit right, but
  still confirm a lighting bug in the game view before fixing it.
- **Shared code:** a change for one space breaking another.

## When fixed

Put what to try under that area's `test-<area>` item on the to-do list (no regression test unless Majeric allows one); set the item `fixed` with a note "awaiting Majeric's look"; a
render or measurement as proof.
