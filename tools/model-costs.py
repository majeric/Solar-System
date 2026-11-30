"""Measures what each model costs to draw at each of its levels of detail, on its own, in the model cost bench's scene
(Assets/Scenes/ModelCostBench.unity, ModelCostBench): one play session, ended at 285 s (the testing rule's 5 minutes).
Needs Majeric's OK each time, like any test. Makes the scene the first time. Opens it if another clean scene is open, and
opens that one again at the end.
Usage: python tools/unity.py --who <name> locked "model costs" -- python tools/model-costs.py <filter>
filter: woods for the instance library's models (the woods' trees and bushes), or a piece of a levels graph's path under
Assets/GeometryNodes ("Trees/Levels", "Village Kit", "Farm"). About 0.3 s a level: keep a filter under about 600 levels.
The table is printed, and written to Snapshots/model-costs-<filter>.tsv: ms for every 1,000 copies over an empty frame."""
import json
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FILTER = sys.argv[1] if len(sys.argv) > 1 else "woods"
BEGUN = time.time()
LIMIT = 285
UNITY = [sys.executable, os.path.join(ROOT, "tools", "unity.py"), "--who", "claude"]
OWNER = os.path.join(ROOT, "Temp", "play-owner.json")
BENCH = "Assets/Scenes/ModelCostBench.unity"
TABLE = os.path.join(ROOT, "Snapshots", "model-costs-%s.tsv" % FILTER.replace("/", "-").replace(" ", "-"))


def last(code, mine=True):
    try:
        r = subprocess.run(UNITY + (["--mine"] if mine else []) + ["eval", code], capture_output=True, text=True, timeout=30, cwd=ROOT)
        out = (r.stdout + r.stderr).strip()
    except subprocess.TimeoutExpired:
        out = "(gave up after 30 s)"
    return out.splitlines()[-1] if out else ""


def note(label, text):
    print("[%3.0f s] %s: %s" % (time.time() - BEGUN, label, text), flush=True)


SCENE = "UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); return s.path + \"|\" + s.isDirty + \"|\" + UnityEditor.EditorApplication.isPlaying;"
before = last(SCENE, mine=False)
note("before", before)
if before.endswith("|True|False") or before.endswith("|True"):
    sys.exit("the open scene has unsaved changes, or the editor is playing: nothing done")
was = before.split("|")[0]
if os.path.exists(TABLE):
    os.remove(TABLE)
try:
    if not os.path.exists(os.path.join(ROOT, BENCH)):
        note("scene", "made " + last("return ModelCostBenchScene.Create();", mine=False))
    elif was != BENCH:
        note("scene", last("UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"%s\"); return \"bench opened\";" % BENCH, mine=False))
    last("UnityEditor.EditorPrefs.SetString(\"ModelCostBench.Filter\", \"%s\"); return \"\";" % FILTER, mine=False)
    with open(OWNER, "w", encoding="utf-8") as f:
        json.dump({"who": "claude", "pid": os.getpid(), "since": time.time()}, f)
    last("UnityEditor.PlayModeWindow.SetPlayModeFocused(false); UnityEditor.EditorApplication.isPlaying = true; return \"play\";", mine=False)
    done = False
    while time.time() - BEGUN < LIMIT - 20 and not done:
        time.sleep(5)
        if os.path.exists(TABLE):
            with open(TABLE, encoding="utf-8") as f:
                rows = f.read().splitlines()
            done = bool(rows) and rows[-1] == "DONE"
    note("bench", "finished" if done else "cut short at the limit: the table holds what it had")
finally:
    last("UnityEditor.EditorApplication.isPlaying = false; return \"stop\";")
    for _ in range(10):
        time.sleep(2)
        if last("return UnityEditor.EditorApplication.isPlaying.ToString();", mine=False).strip() == "False":
            break
    if os.path.exists(OWNER):
        os.remove(OWNER)
    if was and was != BENCH:
        time.sleep(3)
        note("scene", last("UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"%s\"); return \"opened again\";" % was, mine=False))
    note("done", "ran %.0f s" % (time.time() - BEGUN))
    if os.path.exists(TABLE):
        with open(TABLE, encoding="utf-8") as f:
            print(f.read())
