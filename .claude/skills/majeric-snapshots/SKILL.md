---
name: majeric-snapshots
description: Find and read Majeric's latest F8 snapshots (picture, place, note), work out which cell they stand in, and find what causes what the picture shows - from the baked plan and from the running game, without playing it yourself. Use when Majeric says "check the last screenshots", "look at my snapshots", quotes a 4-character snapshot ID, or asks about something "here" or "in this area".
---

# Majeric's snapshots

"The last screenshots" means the game's F8 snapshots, not Windows' own (`Pictures\Screenshots` is other things).

## 1. Find them

`Snapshots/` in the project (ignored by git; a build writes to
`%USERPROFILE%\AppData\LocalLow\DefaultCompany\Heliopause\Snapshots`). Each is a pair: `<date>_<time>_<ID>.png` and
`.txt`. Newest first:

```
ls -t Snapshots/*.txt | head -4
```

Read the `.txt` and the `.png` of each (Read shows the picture). In the text:

- **`Note:`** (last line) is what Majeric typed: the question to answer. Typos are usual; read for the meaning.
- **`camera cell N`** on the line `cell loader on Humble Abode:` is the cell they stand in. Use that line, not the
  earlier `Loader, Humble Abode:` one, which is a stale copy from the HUD.
- `Camera in Humble Abode's frame: (position) looking (direction)` is the view, for a ray (step 3).
- "N m up" is height over the body's datum, not over the ground.
- The loader's lines say whether cells were still building when the picture was taken.

## 2. What the plan says should be there

Reading the plan needs no play and is not a test. With the editor open (playing or not):

```
python tools/unity.py eval 'return Layout.CellInspectorWindow.Text("Humble Abode", 14786);'
python tools/unity.py eval "$(cat tools/snapshot-evals/cells-near.cs)"      # the cell and three rings of neighbours
python tools/unity.py eval "$(cat tools/snapshot-evals/cells-planned.cs)"   # features each planner adds, planner by planner
```

Change the cell numbers at the top of a query first. `cells-planned.cs` shows which planner leaves a cell empty
(0 features after `town` in a cell with plots). A cell's role, where its settlement is laid out by role:
`Layout.CityRoles.Of(surface, cell)`.

## 3. What the running game holds

Majeric's game is usually still running where the snapshot was taken. Read-only evals are safe in play; saving
under `Assets/` is not (`python tools/unity.py playing`).

```
python tools/unity.py eval "$(cat tools/snapshot-evals/cells-built.cs)"     # loader and edge builder, cell by cell
python tools/unity.py eval "$(cat tools/snapshot-evals/ray-from-camera.cs)" # what a ray from the snapshot's camera hits
```

- `ray-from-camera.cs`: put the snapshot's camera position and direction (Humble Abode's frame) in. It prints every
  collider along the view with its hierarchy path, which names what built it (`Railways > Line 7 > Town 35 Station >
  Colliders > Hall`). Grep the last names in `Assets/Scripts` to find the graph.
- Buildings, trees, crops and woods are drawn as tiles in batches, not GameObjects: an empty `Layout Edges > Cell N`
  doesn't mean nothing is built. Count `features` and `entries` with `cells-built.cs`; woods with
  `LayoutWoods.Report` and its `built` dictionary.
- An eval that fails says only "Runtime Error": wrap the body in `try { ... } catch (System.Exception e) { return
  e.ToString(); }`. Private fields come by reflection.

## 4. Then

Say what each picture shows, where (cell number, for F7), and the cause in a line. A fault goes to the to-do list or
gets fixed (`bug-hunting` skill); a fix that needs a script saved waits for play to stop, so ask Majeric for the
editor at once.

## What was found this way

- 2026-11-21, WF7Q, cell 14786: the station's glass drum hall (`RailGraphs.Stations.cs`, `StationHall`) is a solid
  cylinder collider with no door; its glass barely reads, so it looks like an open shelter.
- 2026-11-21, WFKH, round cell 14786: town 34's cells have streets and 47 to 78 plots each but no buildings, because
  only the pilot settlements are built. The woods near by were standing; the view was the other way.
- 2026-11-21, HJY9, cell 10488: a lane z-fighting with a town's edge path laid along part of the same cell edge; the
  plan showed it (a `Lane` edge with open ends and an `Edge` path on the same line). Fixed in the bake (`CellPackBaker`,
  `LaneCovers`).
- 2026-11-28, XQLL and 9MJJ, cells 7533 and 7842: "the train tressels... aren't smoothly integrated". Planks across the
  deck on a climbing viaduct: a tall tower's head is the long girder under the deck, and the dual contouring world laid
  it level where the first world turns it up the line's grade (`GroundShapes.Pier`). Found by taking the snapshot's own
  view again in both worlds (`python tools/workshop-photos.py <folder> view:<x>:<y>:<z>:<dx>:<dy>:<dz>:<far>`, the
  numbers from the line "Camera in Humble Abode's frame") and laying the pairs side by side; then a closer view of the
  same thing. A first guess from the pictures alone (far stand-ins overlapping) was wrong: compare before explaining.
