---
name: unity-editor-ops
description: Drive Heliopause's shared Unity editor safely from the CLI - checking play mode before any save, taking turns with other agents, the 5 s eval limit and long jobs, compiling, play-mode checks, renders from any viewpoint, placing the player, waiting for daylight on Humble Abode. Use before any compile, asset refresh, play mode, render or test in the editor.
---

# Driving the shared editor

**Use `python tools/unity.py`** for the common steps: `playing`, `eval "<C#>"`, `compile` (refuses while playing,
prints errors), `play` (waits until the world is ready), `stop`, `site <name>`, `sun`, `wait-sun <min> <max>`,
`shoot <png> [right up forward fov]` (a render from the ship's frame), `sheet <png> <images...> --labels ...`. It still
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
2. **Other agents?** No messages needed: the lock queues you (`python tools/unity.py lock-status` shows who has it).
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

## Compiling

`UnityEditor.AssetDatabase.Refresh();` then poll
`return (EditorApplication.isCompiling || EditorApplication.isUpdating) + " " + EditorUtility.scriptCompilationFailed;`
every few seconds until the first word is False. Second word True means errors: read them from the Editor log
(`%LOCALAPPDATA%\Unity\Editor\Editor.log`). The Pipeline can't connect at all if the project is in Safe Mode after
compile errors: `unity pipeline list`.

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

## Placing the player

For tests and renders, use a standard site first: `TestSites.Place("<site>", ship: true, player: true)` (see the
`physics-tests` skill for the list). By hand:

Find the ground by raycasting down from well above (e.g. 1 km above the planet's radius along the local up); never
place by a fixed radius (the ground on Humble Abode is 200-300 m above its 6 km sea level, and a fixed radius put the
player underground). Set the rigidbody's position and give it the ground's velocity
(`planetRigidbody.GetPointVelocity(p)`), or the turning planet flings them.

## Waiting for daylight (Humble Abode)

The day is 600 s. Poll the sun's height at the spot, `dot(up, (sun.Position - spot).normalized)`, every ~8 s from a
shell loop until it's between about 0.35 and 0.85 (day) or below -0.3 (night). Don't sleep blindly; don't re-save
positions between polls. A time scale (Time.timeScale) would speed it up but changes physics for everything running.

## Physics tests

`tools/physics-tests.sh` (read its usage: it can run a subset). Run only the tests your change touches. Set tests up in
sensible, representative places (the pad, a clear flat patch checked for obstacles, the dock), never on whatever the
ship lands on.
