"""The dual contouring world's dry run, from the command line: the ground round a cell worked out and meshed in
edit mode (no play), and what DualContourMenu.DryRun counts of it: the densities' and the meshing's time, the
triangles, rivers in their beds, buildings on their plots. A few seconds.

    python tools/dual-contour-dry-run.py [cell] [reach in metres] [body]

The body is Humble Abode unless named: "Fair Weather" runs it on the ring (its chart anchored at the cell, the
meshes bent onto the floor as the game bends them), with a cell of the ring's own layout.

It asks the editor through tools/unity.py (so it waits its turn and refuses a playing editor), runs the job from an
update callback since an eval is cut off at 5 s, and prints the report the job writes.
"""
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RESULT = os.path.join(ROOT, "Temp", "dual-contour-job.txt")


def main():
    cell = int(sys.argv[1]) if len(sys.argv) > 1 else 8431
    reach = float(sys.argv[2]) if len(sys.argv) > 2 else 200
    body = sys.argv[3] if len(sys.argv) > 3 else "Humble Abode"
    if os.path.exists(RESULT):
        os.remove(RESULT)
    code = (
        "UnityEditor.EditorApplication.CallbackFunction f = null; "
        "f = () => { UnityEditor.EditorApplication.update -= f; string r; "
        "try { r = DualContour.DualContourMenu.DryRun(%d, %gf, \"%s\"); } catch (System.Exception e) { r = \"error \" + e; } "
        "System.IO.File.WriteAllText(\"Temp/dual-contour-job.txt\", r); }; "
        "UnityEditor.EditorApplication.update += f; UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); return \"queued\";"
    ) % (cell, reach, body.replace('"', ''))
    asked = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "unity.py"), "--who", "dual-contour", "eval", code], cwd=ROOT, capture_output=True, text=True)
    if "queued" not in asked.stdout:
        print(asked.stdout + asked.stderr)
        return 1
    for _ in range(100):
        if os.path.exists(RESULT):
            time.sleep(0.2)
            print(open(RESULT, encoding="utf-8").read())
            return 0
        time.sleep(3)
    print("no answer in 300 s")
    return 1


if __name__ == "__main__":
    sys.exit(main())
