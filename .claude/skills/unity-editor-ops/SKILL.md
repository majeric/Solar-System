---
name: unity-editor-ops
description: Drive Heliopause's shared Unity editor safely from the CLI - checking play mode before any save, taking turns with other agents, the 5 s eval limit and long jobs, compiling, play-mode checks, renders from any viewpoint, placing the player, waiting for daylight on Humble Abode. Use before any compile, asset refresh, play mode, render or test in the editor.
---

# Driving the shared editor

**Use `python tools/unity.py`** for the common steps: `playing`, `eval "<C#>"`, `compile` (refuses while playing,
prints errors), `play` (waits until the world is ready), `stop`, `site <name>`, `sun`, `wait-sun <min> <max>`,
`shoot <png> [right up forward fov]` (a render from the ship's frame), `sheet <png> <images...> --labels ...` (needs Pillow: re-runs itself under python3 or py if the default python lacks it). It still
takes turns through its editor lock (Temp/editor.lock): compile, gn-examples and the test scripts wait in line for
whoever holds it; wrap a sequence (or a play-mode session) in `python tools/unity.py --who <name> locked "<what>" -- ...`.

The editor is reached with `unity command eval --no-banner --format json --code '<C#>'` (the Pipeline package).
Parse the JSON: the value is at `data.result.result`; `success: false` carries compile errors of your snippet.

## Before anything that changes the editor

1. **Is anyone playing?** `return UnityEditor.EditorApplication.isPlaying.ToString();`. True, or no answer: don't
   save into `Assets/`, don't refresh, compile or enter play. Wait, or prepare a patch in your scratch folder.
   Exception: a game no agent started with no input for 5 minutes (`InputIdle.Seconds`) is Majeric away;
   `unity.py playing` and the editor commands stop it for you. Start your own sessions with `unity.py play` (it
   records you in Temp/play-owner.json, so nobody stops yours) and end them with `unity.py stop`.
   (If *you* entered play mode, you may leave it: `UnityEditor.EditorApplication.isPlaying = false;`.)
2. **Other agents?** No messages needed: the lock queues you, first come, first served (tickets in
   `Temp/editor-queue`, so a long job isn't starved by short ones), and nobody gets in while another agent's play
   session runs (`Temp/play-owner.json`; your own session, or `--mine`, is not held up). `play` takes its turn in the
   line too, then lets go once play has begun. `python tools/unity.py lock-status` shows the holder, the play
   session and who is waiting. Name yourself with `--who`, the same every call, or the play owner can't be told from
   the others. (Callers of older copies of the tool still just race for the lock file.)
3. **Type-check first** outside Unity: `python tools/typecheck.py`.

## The eval limit

eval runs on the main thread with a **5 s timeout**; longer work is cut off half done (a generator run cut off this
way left nodes stale). Run long jobs from a one-shot update callback that writes a result file, then poll the file:

```csharp
UnityEditor.EditorApplication.CallbackFunction f = null;
f = () => {
  UnityEditor.EditorApplication.update -= f;
  string r;
  try { /* the long job */ r = "done"; } catch (System.Exception e) { r = "error " + e; }
  System.IO.File.WriteAllText("Temp/job.txt", r);
};
UnityEditor.EditorApplication.update += f;
UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
return "queued";
```

`EditorApplication.delayCall` proved unreliable when the editor is in the background; use `update`.

**Long bakes report their progress** (Majeric, 2026-11-01). A bake holds the main thread, so the Bake Progress window
(Heliopause > Bake Progress) shows only what it's told. Put `BakeProgress.Report(i, count, "what")` as the first line of
any new long bake loop, and wrap a new kind of bake in `Begin`, `Started`, `Finished` and `End` or `Fail`, as
`WorldLayoutBakeAll` does. Report does nothing between redraws and can't stop a bake. It's editor code, so call it only
from editor classes.

## Compiling

`UnityEditor.AssetDatabase.Refresh();` then poll
`return (EditorApplication.isCompiling || EditorApplication.isUpdating) + " " + EditorUtility.scriptCompilationFailed;`
every few seconds until the first word is False. Second word True means errors: read them from the Editor log
(`%LOCALAPPDATA%\Unity\Editor\Editor.log`). The Pipeline can't connect at all if the project is in Safe Mode after
compile errors: `unity pipeline list`.

**Stopping a task does not stop its script.** TaskStop (or a killed shell) ends the shell, but a Python child keeps running, with no editor
lock, and `--mine` passes for any agent's session. On 2026-10-30 an orphaned fly-over kept moving the camera and evaluating for 8 minutes under
another agent's test run. After any stop, look for leftovers (`tasklist`, or `Get-CimInstance Win32_Process` for the script's name) and kill them
before handing the editor on.

## Play-mode checks

- Enter: `EditorApplication.isPlaying = true;`, then wait ~30 s and poll for what you need
  (`SpaceElevator.Instance.Built`, `HumbleAbode.PilotTown.Instance.Built`, ...).
- **Leave play mode when you're done**, before reporting or handing over.
- Things turn: planets rotate (Humble Abode's day is 600 s), so a direction you saved a minute ago is stale. Compute
  positions and camera rotations in the same eval that uses them.

## Renders

`SceneCapture.CaptureFrom(worldPosition, rotation, path, fov = 70, width = 1600, height = 900)` (play mode) renders
from any viewpoint through a copy of the main camera, both halves of the camera split included. Save into your
scratch folder, look at them (Read), stack before/after pairs with PIL, and send the good ones to Majeric.

Caveats:
- The sun's shadow-casting directional light (`SunShadowCaster`) aims at `Camera.main`, so a render camera far from
  the player (hundreds of km) is lit from a slightly wrong direction. Keep render cameras near the player, or move
  the player there first.
- `SkyLight` (sky and ground light under an atmosphere) follows `Camera.main` too.
- The browser pane's screenshots can time out when the app window is hidden; for docs pages, headless Chrome
  (`chrome --headless=new --screenshot=... --window-size=1280,5600 <url>`) is reliable.

## The fastest look: the Planet Workshop, and pictures without play

Majeric (2026-11-12): "You could use the Planet Workshop yourself to test Procedural gen. It might test faster", and the rule
"part of development, should be dedicated to reducing test time". In order of cost:

- **No play at all.** A graph's picture: write `Temp/graph-library/job.txt` (a line each: the graph asset's path, a tab, where the
  JPEG goes), then `python tools/unity.py eval 'return GraphLibrary.Start();'` and wait for `Temp/graph-library/progress.txt` to say
  `done`; `records.jsonl` beside it has each graph's triangles, size and any error. Under a second a graph. A cell's plan as a
  picture: `Layout.LayoutPictures.CellFromPlan(plan, metres, size, settings.lanes)`. Counts from the baked plans:
  `Layout.MeetingsReport` (`Write`, `DryRun`, `DryRunRailway`, `Variants`), `Layout.StubsReport.DryRun`, `RiverSeamCheck.Run`.
- **Play in the Planet Workshop** (`Assets/Scenes/PlanetWorkshop.unity`): about 60 s to enter play, against about 150 s for the
  solar system's scene; the layout's builders run there as in the game, and the sun follows the view, so it is always day.
  `python tools/unity.py --who <name> locked "photographs" -- python tools/workshop-photos.py <out folder> <step> ...` takes
  several pictures in one session (ended at 285 s): `crossing:<cell>:<along>:<up>` stands beside a cell's railway crossing of
  water (metres along the stream from it, metres up, looking at it); `cell:<cell>:<back>:<up>` looks at a cell's middle from that
  far south of it and that far up. The workshop's scene must be the open one, unchanged. No astronaut, ship or trains there.
- **Play in the solar system's scene** only for what needs the astronaut, the ship, the trains or the elevator.

## Placing the player

For renders (and any test Majeric has allowed), use a standard site first: `TestSites.Place("<site>", ship: true, player: true)` (see the
`physics-tests` skill for the list). By hand:

Find the ground by raycasting down from well above (e.g. 1 km above the planet's radius along the local up); never
place by a fixed radius (the ground on Humble Abode is 200-300 m above its 6 km sea level, and a fixed radius put the
player underground). Set the rigidbody's position and give it the ground's velocity
(`planetRigidbody.GetPointVelocity(p)`), or the turning planet flings them.

## The test camera (looking round without physics)

`python tools/unity.py --mine cam over 80 0 30` takes the game's own camera off the astronaut (who is held still in the
planet's frame) and holds it 80 m over them, heading 0 (north), 30 degrees down; it turns with the planet and the
floating origin follows it. `cam fly <heading> <metres> <m/s> <height> <pitch>` flies a straight line at a height over
the ground, the same every time (`cam wait` until it's done); `cam shot out.png`, `cam where`, `cam release`. Your own
session only. With `Temp/refresh.log` (RefreshLog: who rebuilt what, and why) a fly-over shows the streaming's
refreshes in order: cut the log from the line "test camera flying".

## Waiting for daylight (Humble Abode)

The day is 600 s. `python tools/unity.py sun` gives the sun's height at the ship (-1 midnight .. 1 noon); daylight for
renders is about 0.35 to 0.85, night below -0.3. Don't sleep blindly; don't re-save positions between polls.

**Speed time up in your own session** (Majeric, 2026-10-26: use time acceleration for debugging, "like accelerate
time to have daylight come around faster"): `python tools/unity.py --mine wait-sun 0.35 0.85` runs the clock 20x
(`Time.timeScale`) until the sun is there, so any time of day is at most 30 s away, then puts it back to 1. A third
number sets the rate. `--mine` only after your own `play` succeeded: the tool refuses it in a session no agent's
`play` started (2026-10-26: an agent pressed on after `play` got no answer, and its `--mine` moved Majeric's ship,
sped up his clock and stopped his game). Only with `--mine`: never in Majeric's game (without it, wait-sun just waits). The game's own
TimeWarp (`.` and `,`) can't be used for this: it runs on rails and refuses within 1 km of a surface, since a landed
ship would be left behind; the time scale steps the same physics more often per frame, so the parked ship and the
planet's spin stay right. Near the poles the sun may never reach the range (pick a site within about 30 degrees of the equator), and a wait
that is killed leaves the clock fast: put it back with `--mine eval 'Time.timeScale = 1; return "";'`. The same trick serves any wait on game time (a train's round, a day's lights coming on).

## Physics tests

Deleted 2026-10-31: `tools/physics-tests.sh` and the other test scripts are gone, and no test is made or run without
Majeric's express permission (testing rule, `CLAUDE.md`). If one is allowed, set it up in
sensible, representative places (the pad, a clear flat patch checked for obstacles, the dock), never on whatever the
ship lands on.
