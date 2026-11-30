"""Measures the cell loading in the Planet Workshop: one play session, ended at 285 s (the testing rule's 5 minutes).
Needs Majeric's OK each time, like any test. What it reads: how long the land takes to settle after the view jumps to a
cell, the frame pacing standing there (PerfProbe), then the frame pacing with the view flown at a speed low over the land,
and the builders' own reports after each. Opens the workshop's scene if another clean scene is open, and opens that one again
at the end.
Usage: python tools/unity.py --who <name> locked "measure" -- python tools/workshop-measure.py <cell> [<speed m/s>] [<altitude m>] [fixed] [scale=<0.1 to 1>] [profile] [costs]
costs: after the land settles, writes what each kind costs to draw (KindCosts: Snapshots/kind-costs-as-built.txt), then draws
every kind with levels as its near model, samples the frames again and writes it again (kind-costs-near-only.txt); no flight.
profile: after the land settles, records the editor's profiler over 300 frames standing (FrameProfile) and stops there, with
no flight: what the main thread spends by marker and call path, in Temp/frameprofile-workshop-standing.txt.
fixed: the builders' time a frame as it was, 4 ms always (Layout.FrameBudget.FromSpare off), to set beside a run without it.
scale: the detail scale, how much of their range the smaller things are drawn to (Layout.DetailGovernor.Scale; 1 unless given).
The report is printed, and written to Snapshots/workshop-measure.txt (with -fixed and -scale-<n> in the name for such a run)."""
import json
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CELL = sys.argv[1] if len(sys.argv) > 1 else "10488"
SPEED = sys.argv[2] if len(sys.argv) > 2 else "200"
ALTITUDE = sys.argv[3] if len(sys.argv) > 3 else "140"
FIXED = "fixed" in sys.argv[4:]
SCALE = ([a[6:] for a in sys.argv[4:] if a.startswith("scale=")] or ["1"])[0]
float(SCALE)
PROFILE = "profile" in sys.argv[4:]
COSTS = "costs" in sys.argv[4:]
BEGUN = time.time()
LIMIT = 285
UNITY = [sys.executable, os.path.join(ROOT, "tools", "unity.py"), "--who", "claude"]
OWNER = os.path.join(ROOT, "Temp", "play-owner.json")
WORKSHOP = "Assets/Scenes/PlanetWorkshop.unity"
LINES = []


def left():
    return LIMIT - (time.time() - BEGUN)


def ev(code, mine=True):
    try:
        r = subprocess.run(UNITY + (["--mine"] if mine else []) + ["eval", code], capture_output=True, text=True, timeout=30, cwd=ROOT)
        return (r.stdout + r.stderr).strip()
    except subprocess.TimeoutExpired:
        return "(gave up after 30 s)"


def last(code, mine=True):
    out = ev(code, mine)
    return out.splitlines()[-1] if out else ""


def note(label, text):
    line = "[%3.0f s] %s: %s" % (time.time() - BEGUN, label, text)
    LINES.append(line)
    print(line, flush=True)


SCENE = "UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); return s.path + \"|\" + s.isDirty + \"|\" + UnityEditor.EditorApplication.isPlaying;"
PLACE = ("PlanetWorkshop workshop = UnityEngine.Object.FindFirstObjectByType<PlanetWorkshop>(); "
         "Transform planet = GameObject.Find(\"Humble Abode\").transform; ")
GO = (PLACE + "Layout.CellPlan plan; using (Layout.CellPack.Reader reader = new Layout.CellPack.Reader(Layout.CellPackBaker.PathFor(\"Humble Abode\"), Layout.LayoutSurfaces.For(\"Humble Abode\"))) { plan = reader.Read(%s); } "
      "workshop.GoTo(planet.TransformDirection(plan.ToWorld(Vector2.zero).normalized)); workshop.ViewAltitude = %s; return \"view moved\";")
SETTLED = ("string busy = \"\"; foreach (Layout.CellLoader loader in UnityEngine.Object.FindObjectsByType<Layout.CellLoader>(FindObjectsSortMode.None)) "
           "{ if (loader.CameraCell >= 0 && !loader.SettledForPlay) { busy += \"play \"; } else if (loader.CameraCell >= 0 && !loader.Settled) { busy += \"far \"; } } return busy == \"\" ? \"calm\" : busy;")
REPORTS = ("System.Text.StringBuilder sb = new System.Text.StringBuilder(); "
           "foreach (Layout.CellLoader loader in UnityEngine.Object.FindObjectsByType<Layout.CellLoader>(FindObjectsSortMode.None)) { if (loader.CameraCell >= 0) { sb.Append(\"LOADER \" + loader.Report + \" ## \"); } } "
           "Layout.LayoutCellGround ground = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutCellGround>(); if (ground) { sb.Append(\"GROUND \" + ground.Report + \" ## \"); } "
           "Layout.LayoutEdges edges = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutEdges>(); if (edges) { sb.Append(\"EDGES \" + edges.Report + \" ## TILES \" + edges.TileReport + \" ## \"); } "
           "Layout.LayoutRivers rivers = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutRivers>(); if (rivers) { sb.Append(\"RIVERS \" + rivers.Report + \" ## \"); } "
           "Layout.LayoutWoods woods = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutWoods>(); if (woods) { sb.Append(\"WOODS \" + woods.Report + \" ## \"); } "
           "sb.Append(\"BUDGET \" + (Layout.FrameBudget.FromSpare ? \"from spare\" : \"fixed\") + \", now \" + Layout.FrameBudget.Now.ToString(\"F1\") + \" ms, the frame's other work \" + Layout.FrameBudget.Other.ToString(\"F1\") + \" ms, worst \" + Layout.FrameBudget.Worst.ToString(\"F1\") + \" ms by \" + Layout.FrameBudget.WorstBy); return sb.ToString().Replace(\"\\n\", \" \");")
# (PerfProbe needs the solar system's bodies and throws in the workshop, so the frames are sampled here)
PROBE = ("System.Collections.Generic.List<float> frames = new System.Collections.Generic.List<float>(4096); float until = Time.realtimeSinceStartup + %s; "
         "UnityEditor.EditorApplication.CallbackFunction sample = null; "
         "sample = () => { if (!UnityEditor.EditorApplication.isPlaying || Time.realtimeSinceStartup > until) { UnityEditor.EditorApplication.update -= sample; return; } frames.Add(Time.unscaledDeltaTime * 1000); }; "
         "System.AppDomain.CurrentDomain.SetData(\"measure-frames\", frames); UnityEditor.EditorApplication.update += sample; return \"sampling\";")
PROBED = ("System.Collections.Generic.List<float> frames = System.AppDomain.CurrentDomain.GetData(\"measure-frames\") as System.Collections.Generic.List<float>; "
          "if (frames == null || frames.Count < 2) { return \"\"; } float[] f = frames.ToArray(); System.Array.Sort(f); float sum = 0; int over33 = 0, over50 = 0, over100 = 0; "
          "foreach (float ms in f) { sum += ms; over33 += ms > 33.3f ? 1 : 0; over50 += ms > 50 ? 1 : 0; over100 += ms > 100 ? 1 : 0; } "
          "return f.Length + \" frames, mean \" + (sum / f.Length).ToString(\"F1\") + \" ms (\" + (1000 * f.Length / sum).ToString(\"F0\") + \" fps), median \" + f[f.Length / 2].ToString(\"F1\") + \", 95th \" + f[(int)(f.Length * 0.95f)].ToString(\"F1\") "
          "+ \", 99th \" + f[(int)(f.Length * 0.99f)].ToString(\"F1\") + \", worst \" + f[f.Length - 1].ToString(\"F1\") + \" ms; over 33 ms: \" + over33 + \", over 50: \" + over50 + \", over 100: \" + over100;")
FLY = ("PlanetWorkshop workshop = UnityEngine.Object.FindFirstObjectByType<PlanetWorkshop>(); Vector3 start = workshop.ViewDirection; "
       "Vector3 axis = Vector3.Cross(start, Vector3.up).normalized; float radius = workshop.planet.radius; float[] angle = new float[1]; "
       "UnityEditor.EditorApplication.CallbackFunction move = null; "
       "move = () => { if (!UnityEditor.EditorApplication.isPlaying || !workshop || System.AppDomain.CurrentDomain.GetData(\"measure-stop\") != null) { UnityEditor.EditorApplication.update -= move; return; } "
       "angle[0] += %sf * Time.unscaledDeltaTime / radius * Mathf.Rad2Deg; workshop.LookDownOn(Quaternion.AngleAxis(angle[0], axis) * start); }; "
       "System.AppDomain.CurrentDomain.SetData(\"measure-stop\", null); UnityEditor.EditorApplication.update += move; return \"flying, radius \" + radius;")
LAND = "System.AppDomain.CurrentDomain.SetData(\"measure-stop\", \"stop\"); return \"stopped flying\";"


def reports(label):
    for part in last(REPORTS).split(" ## "):
        note(label, part[:1500])


def settle(label, most):
    began = time.time()
    until = began + min(most, max(5, left() - 30))
    play = None
    state = ""
    while time.time() < until:
        time.sleep(2)
        state = last(SETTLED).strip()
        if play is None and "play" not in state:
            play = time.time() - began
        if state == "calm":
            note(label, "settled for play after %.0f s, everything after %.0f s" % (play, time.time() - began))
            return
    note(label, "settled for play after %s, still building at %.0f s: %s" % ("%.0f s" % play if play is not None else "never", time.time() - began, state))


def probe(label, seconds):
    seconds = int(min(seconds, max(5, left() - 30)))
    note(label, last(PROBE % seconds))
    time.sleep(seconds + 2)
    for _ in range(5):
        told = last(PROBED)
        if told:
            for part in told.split(" ## "):
                note(label, part[:600])
            return
        time.sleep(1)
    note(label, "no report from the probe")


before = last(SCENE, mine=False)
note("before", before)
if before.endswith("|True|False") or before.endswith("|True"):
    sys.exit("the open scene has unsaved changes, or the editor is playing: nothing done")
was = before.split("|")[0]
if was != WORKSHOP:
    note("scene", last("UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"%s\"); return \"workshop opened\";" % WORKSHOP, mine=False))
try:
    with open(OWNER, "w", encoding="utf-8") as f:
        json.dump({"who": "claude", "pid": os.getpid(), "since": time.time()}, f)
    last("UnityEditor.PlayModeWindow.SetPlayModeFocused(false); UnityEditor.EditorApplication.isPlaying = true; return \"play\";", mine=False)
    for _ in range(40):
        time.sleep(3)
        if last("return (UnityEngine.Time.time > 4).ToString();").strip() == "True":
            break
    note("play", "in play after %.0f s" % (time.time() - BEGUN))
    note("budget", last("Layout.FrameBudget.FromSpare = %s; return (Layout.FrameBudget.FromSpare ? \"from spare\" : \"fixed\");" % ("false" if FIXED else "true")))
    note("detail", last("Layout.DetailGovernor.Scale = %sf; return \"detail scale \" + Layout.DetailGovernor.Scale;" % SCALE))
    note("jump", last(GO % (CELL, ALTITUDE))[-100:])
    settle("after the jump to cell " + CELL, 60)
    reports("standing")
    probe("standing", 12)
    if COSTS:
        note("costs", last("return KindCosts.Write(\"as-built\");"))
        note("woods", last("Layout.LayoutWoods w = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutWoods>(); System.Reflection.BindingFlags f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; "
                           "System.Func<string, object> g = n => typeof(Layout.LayoutWoods).GetField(n, f)?.GetValue(w); Camera c = Camera.main; "
                           "return \"main camera \" + (c ? c.name : \"none\") + \", enabled \" + w.isActiveAndEnabled + \", blocks \" + (g(\"blocks\") != null) + \", tree end \" + g(\"treeEnd\") + \", seed level \" + g(\"seedLevel\") + \", lists stale \" + g(\"listsStale\") + \", listing \" + ((System.Collections.ICollection)g(\"listing\")).Count + \", built \" + w.CellsBuilt;"))
        note("levels", last("Layout.LayoutTiles.NearModelsOnly = true; return \"near models only\";"))
        time.sleep(4)
        probe("near models only", 12)
        note("costs", last("return KindCosts.Write(\"near-only\");"))
        last("Layout.LayoutTiles.NearModelsOnly = false; return \"\";")
        raise SystemExit(0)
    if PROFILE:
        told = os.path.join(ROOT, "Temp", "frameprofile-workshop-standing.txt")
        note("profile", last("FrameProfile.Begin(\"workshop-standing\", 300); return \"recording 300 frames\";"))
        until = time.time() + min(90, max(5, left() - 30))
        while time.time() < until:
            time.sleep(3)
            if os.path.exists(told) and open(told, encoding="utf-8", errors="replace").read(7) != "running":
                break
        note("profile", "written to Temp/frameprofile-workshop-standing.txt" if time.time() < until else "not finished in time")
        raise SystemExit(0)
    note("fly", last(FLY % SPEED)[-100:])
    time.sleep(4)
    probe("flying at %s m/s" % SPEED, 20)
    reports("flying")
    note("land", last(LAND))
    settle("after stopping", 40)
    reports("stopped")
finally:
    last("UnityEditor.EditorApplication.isPlaying = false; return \"stop\";")
    for _ in range(10):
        time.sleep(2)
        if last("return UnityEditor.EditorApplication.isPlaying.ToString();", mine=False).strip() == "False":
            break
    if os.path.exists(OWNER):
        os.remove(OWNER)
    if was and was != WORKSHOP:
        time.sleep(3)
        note("scene", last("UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"%s\"); return \"opened again\";" % was, mine=False))
    note("done", "ran %.0f s" % (time.time() - BEGUN))
    os.makedirs(os.path.join(ROOT, "Snapshots"), exist_ok=True)
    with open(os.path.join(ROOT, "Snapshots", "workshop-measure%s%s.txt" % ("-fixed" if FIXED else "", "-scale-" + SCALE if SCALE != "1" else "")), "w", encoding="utf-8") as f:
        f.write("\n".join(LINES) + "\n")
