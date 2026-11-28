"""Photographs in the Planet Workshop (Majeric, 2026-11-12: "You could use the Planet Workshop yourself to test Procedural
gen. It might test faster"): plays the workshop's scene as it stands, takes the view to a place, lets the builders
settle, and renders from beside it. The workshop's sun follows the view, so it is always day. Ended at 285 s.
Usage: python tools/workshop-photos.py <out folder> <step> [<step> ...]
       (wrap it in the editor lock: python tools/unity.py --who <name> locked "photographs" -- python tools/workshop-photos.py ...)
About 60 s to enter play (the solar system's scene takes about 150 s), then 10 to 40 s a picture.
Steps: crossing:<cell>:<along>:<up>   beside a cell's railway crossing of water: metres along the stream, metres up
       cell:<cell>:<back>:<up>        looking at a cell's middle from this far south of it and this far up
       tile:<cell>:<back>:<up>        looking at the first join tile the cell owns (DualContourMenu's dry run lists their cells)
       turnout:<cell>:<back>:<up>[:<ahead>]  looking at a cell's first turnout, this far ahead of its toe (nothing if left
                                      out; the tracks part ahead, 1.5 to 5 m apart at 25 to 55 m), from this far back
                                      along its line (less than nothing: from ahead of the toe) and this far over its
                                      track; says whether the railways had been read, since a deck laid before that
                                      keeps both its sides
       mouth:<railway>:<back>:<up>[:<which>]  a bore's mouth in the dual contouring world (the railway's corridor number,
                                      as DualContourMenu.Tunnels lists them; which: 0 its first mouth, 1 the next), from
                                      this far out along the line (less than nothing: from inside the bore) and this far
                                      over the track
       view:<x>:<y>:<z>:<dx>:<dy>:<dz>[:<far>]  one of Majeric's F8 snapshots taken again: the camera's place and the way it
                                      looks, both from the snapshot's line "Camera in Humble Abode's frame"; far: how
                                      far along that look the thing looked at lies (m, 300 unless given)
       deck:<cell>:<back>:<up>        a way's crossing in the dual contouring world (a bridge, a ford, a level crossing:
                                      the cell's first, as the dry run's "crossings:" line names the cells), from this
                                      far to its side and this far up, a little along the way"""
import json
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.abspath(sys.argv[1])
STEPS = sys.argv[2:]
BEGUN = time.time()
LIMIT = 285
# How many models had been drawn from Ada3D bakes at the last picture, so each picture names only the new ones
BAKED = [0]
UNITY = [sys.executable, os.path.join(ROOT, "tools", "unity.py"), "--who", "claude"]
OWNER = os.path.join(ROOT, "Temp", "play-owner.json")
os.makedirs(OUT, exist_ok=True)


def left():
    return LIMIT - (time.time() - BEGUN)


def run(args, timeout=30):
    try:
        r = subprocess.run(UNITY + args, capture_output=True, text=True, timeout=timeout, cwd=ROOT)
        return (r.stdout + r.stderr).strip()
    except subprocess.TimeoutExpired:
        return "(gave up after %d s)" % timeout


def ev(code, mine=True):
    out = run((["--mine"] if mine else []) + ["eval", code])
    return out.splitlines()[-1] if out else ""


def note(label, text):
    print("[%3.0f s] %s: %s" % (time.time() - BEGUN, label, text), flush=True)


PLACE = ("PlanetWorkshop workshop = UnityEngine.Object.FindFirstObjectByType<PlanetWorkshop>(); "
         "Transform planet = GameObject.Find(\"Humble Abode\").transform; ")
PLAN = ("Layout.CellPlan plan; using (Layout.CellPack.Reader reader = new Layout.CellPack.Reader(Layout.CellPackBaker.PathFor(\"Humble Abode\"), Layout.LayoutSurfaces.For(\"Humble Abode\"))) { plan = reader.Read(%s); } ")
CROSSING = (PLAN +
            "Vector3 p = Vector3.zero, eye = Vector3.zero; bool found = false; "
            "foreach (Layout.CellPiece rail in plan.pieces) { if (found || !Layout.WorldCorridors.IsRailway(rail.kind) || rail.track == null) { continue; } "
            "foreach (Layout.CellPiece river in plan.pieces) { if (found || river.kind != Layout.ClaimKind.River) { continue; } "
            "for (int a = 0; a + 1 < rail.points.Length && !found; a++) { for (int b = 0; b + 1 < river.points.Length && !found; b++) { "
            "Vector2 d = rail.points[a + 1] - rail.points[a], e = river.points[b + 1] - river.points[b], w = river.points[b] - rail.points[a]; float cross = d.x * e.y - d.y * e.x; if (Mathf.Abs(cross) < 1e-9f) { continue; } "
            "float s = (w.x * e.y - w.y * e.x) / cross, u = (w.x * d.y - w.y * d.x) / cross; if (s < 0 || s > 1 || u < 0 || u > 1) { continue; } "
            "Vector2 at = Vector2.Lerp(rail.points[a], rail.points[a + 1], s); float track = Mathf.Lerp(rail.track[a], rail.track[a + 1], s); "
            "Vector3 onBase = plan.ToWorld(at); float radius = onBase.magnitude; Vector3 up = onBase.normalized; p = up * (radius + track - 2); "
            "Vector3 flow = (plan.ToWorld(at + e.normalized * 10) - onBase).normalized; eye = up * (radius + track - 2 + %sf) + flow * %sf; found = true; } } } } "
            "if (!found) { return \"no crossing in that cell\"; } ")
CELL = (PLAN +
        "Vector3 onBase = plan.ToWorld(Vector2.zero); float radius = onBase.magnitude; Vector3 up = onBase.normalized; "
        "Vector3 north = (plan.ToWorld(new Vector2(0, 10)) - onBase).normalized; Transform body = GameObject.Find(\"Humble Abode\").transform; "
        "Vector3 high = body.TransformPoint(up * (radius + 3000) / body.lossyScale.x); float ground = Physics.Raycast(high, -body.TransformDirection(up), out RaycastHit hit, 6000) ? 3000 - hit.distance : 250; "
        "Vector3 p = up * (radius + ground); Vector3 eye = p + up * %sf - north * %sf; ")
TURNOUT = (PLAN +
           "if (plan.turnouts.Count == 0) { return \"no turnout in that cell\"; } Layout.CellTurnout turnout = plan.turnouts[0]; "
           "Vector3 onBase = plan.ToWorld(turnout.centre); float radius = onBase.magnitude; Vector3 up = onBase.normalized; "
           "Vector3 along = Vector3.ProjectOnPlane(plan.ToWorld(turnout.centre + turnout.along * 10) - onBase, up).normalized; "
           "Vector3 toe = up * (radius + turnout.level); Vector3 p = toe + along * %sf; Vector3 eye = toe + up * %sf - along * %sf; ")
TILE = (PLAN +
        "Layout.CellTile tile = plan.tiles.Find(t => t.own); if (tile == null) { return \"no join tile of its own in that cell\"; } "
        "Vector3 up = tile.at.normalized; float radius = plan.ToWorld(Vector2.zero).magnitude; Transform body = GameObject.Find(\"Humble Abode\").transform; "
        "Vector3 high = body.TransformPoint(up * (radius + 3000) / body.lossyScale.x); float ground = Physics.Raycast(high, -body.TransformDirection(up), out RaycastHit hit, 6000) ? 3000 - hit.distance : 250; "
        "Vector3 p = up * (radius + ground); Vector3 eye = p + up * %sf - Vector3.ProjectOnPlane(tile.forward, up).normalized * %sf; ")
MOUTH = ("Vector3 at, from; if (!DualContour.DualContourWorld.Mouth(%s, %s, %sf, out at, out from)) { return \"no such mouth\"; } "
         "Vector3 p = at + at.normalized * 2.5f; Vector3 eye = from + from.normalized * %sf; ")
DECK = ("Vector3 p, along; if (!DualContour.DualContourWorld.Crossing(%s, out p, out along)) { return \"no crossing planned in that cell\"; } "
        "Vector3 eye = p + p.normalized * %sf + Vector3.Cross(p.normalized, along) * %sf + along * (%sf * 0.5f); ")
VIEW = "Vector3 eye = new Vector3(%sf, %sf, %sf); Vector3 p = eye + new Vector3(%sf, %sf, %sf).normalized * %sf; "
GO = PLACE + "workshop.GoTo(planet.TransformDirection(p.normalized)); workshop.ViewAltitude = 140; return \"view moved\";"
SHOT = (PLACE + "Vector3 eyeWorld = planet.TransformPoint(eye / planet.lossyScale.x), target = planet.TransformPoint(p / planet.lossyScale.x); "
        "return SceneCapture.CaptureFrom(eyeWorld, Quaternion.LookRotation(target - eyeWorld, planet.TransformDirection(p.normalized)), \"%s\", 60);")


def settle(seconds):
    until = time.time() + min(seconds, max(5, left() - 25))
    calm = 0
    while time.time() < until:
        time.sleep(3)
        busy = ev("string busy = \"\"; Layout.LayoutEdges edges = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutEdges>(); Layout.LayoutRivers rivers = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutRivers>(); "
                  "if (edges && !edges.Settled) { busy += \"edges \"; } if (rivers && !rivers.Settled) { busy += \"rivers \"; } "
                  # (the dual contouring world's scene, DualContourPlanetWorkshop: its ground, with colliders and the planet's hole)
                  "if (DualContour.DualContourWorld.Instance && !DualContour.DualContourWorld.Instance.Settled) { busy += \"contoured ground \"; } return busy == \"\" ? \"calm\" : busy;").strip()
        calm = calm + 1 if busy == "calm" else 0
        if calm >= 2:
            return "calm"
    return "still building: " + busy


state = ev("UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); return s.path + \"|\" + s.isDirty + \"|\" + UnityEditor.EditorApplication.isPlaying;", mine=False)
note("before", state)
if not state.endswith("PlanetWorkshop.unity|False|False"):
    sys.exit("the workshop's scene isn't the open one, or it has unsaved changes, or the editor is playing: nothing done")
try:
    with open(OWNER, "w", encoding="utf-8") as f:
        json.dump({"who": "claude", "pid": os.getpid(), "since": time.time()}, f)
    ev("UnityEditor.PlayModeWindow.SetPlayModeFocused(false); UnityEditor.EditorApplication.isPlaying = true; return \"play\";", mine=False)
    for _ in range(40):
        time.sleep(3)
        if ev("return (UnityEngine.Time.time > 4).ToString();").strip() == "True":
            break
    note("play", "in play after %.0f s" % (time.time() - BEGUN))
    for step in STEPS:
        if left() < 40:
            note(step, "left out: no time")
            continue
        parts = step.split(":")
        path = os.path.join(OUT, "workshop-" + step.replace(":", "-") + ".png").replace("\\", "/")
        find = (CROSSING if parts[0] == "crossing" else CELL) % (parts[1], parts[3], parts[2])
        if parts[0] == "tile":
            find = TILE % (parts[1], parts[3], parts[2])
        if parts[0] == "view":
            find = VIEW % (parts[1], parts[2], parts[3], parts[4], parts[5], parts[6], parts[7] if len(parts) > 7 else "300")
        if parts[0] == "mouth":
            find = MOUTH % (parts[1], parts[4] if len(parts) > 4 else "0", parts[2], parts[3])
        if parts[0] == "turnout":
            find = TURNOUT % (parts[1], parts[4] if len(parts) > 4 else "0", parts[3], parts[2])
            note(step + " railways", ev("return World.RailNetwork.Instance && World.RailNetwork.Instance.Ready ? \"read\" : \"not read yet\";"))
        note(step + " view", ev(find + GO)[-100:])
        note(step + " builders", settle(30))
        if parts[0] == "deck":
            # (the view went to the cell's middle; its crossing is planned by now)
            find = DECK % (parts[1], parts[3], parts[2], parts[2])
        note(step, ev(find + SHOT % path)[-140:])
        contoured = ev("return DualContour.DualContourWorld.Instance ? DualContour.DualContourWorld.Instance.Report + \"; \" + DualContour.DualContourWorld.Instance.Carried : \"\";")
        if contoured:
            note(step + " contoured", contoured)
        # (anything else to ask of the running game at each place: a file of C# in WORKSHOP_EVAL, its answer noted)
        if os.environ.get("WORKSHOP_EVAL"):
            note(step + " asked", ev(open(os.environ["WORKSHOP_EVAL"], encoding="utf-8").read())[-6000:])
        # (how many models so far were drawn from their Ada3D bakes, and a few of their names)
        told = ev("return Ada3DBaked.Swapped + \" drawn from bakes so far; new: \" + string.Join(\", \", System.Linq.Enumerable.Skip(Ada3DBaked.Names, %d));" % BAKED[0])
        BAKED[0] = int(told.split(" ")[0]) if told.split(" ")[0].isdigit() else BAKED[0]
        # (the count is at the front, so a long list loses its middle, not its ends)
        note(step + " baked", told if len(told) < 1600 else told[:800] + " ... " + told[-800:])
finally:
    ev("UnityEditor.EditorApplication.isPlaying = false; return \"stop\";")
    for _ in range(10):
        time.sleep(2)
        if ev("return UnityEditor.EditorApplication.isPlaying.ToString();", mine=False).strip() == "False":
            break
    if os.path.exists(OWNER):
        os.remove(OWNER)
    note("done", "ran %.0f s" % (time.time() - BEGUN))
