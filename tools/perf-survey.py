"""Drives World.PerfSurvey (Assets/Scripts/Game/World/Editor/PerfSurvey.cs) in a play session you started.

    python tools/perf-survey.py list                       # settlements and cells by use
    python tools/perf-survey.py view NAME "<C# that puts the astronaut there>" [--settle 60] [--seconds 10] [--no-ablate]
    python tools/perf-survey.py watch NAME SECONDS         # record hitches while the world streams (teleport first)

Results land in Temp/perf/NAME.json (and a render in the scratch folder given by PERF_SHOTS)."""
import json
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import unity  # noqa: E402

ROOT = unity.ROOT
SHOTS = os.environ.get("PERF_SHOTS", os.path.join(ROOT, "Temp", "perf"))


def ev(code):
    return unity.ev(code)


def settled(timeout):
    """Wait until the countryside's queue and the settlements are idle (or the timeout)"""
    end = time.time() + timeout
    quiet = 0
    while time.time() < end:
        report = ev("return World.PerfSurvey.BuiltState();") or ""
        busy = "built False failed False" in report or " queued" in report and not " 0 queued" in report
        quiet = 0 if busy else quiet + 1
        if quiet >= 3:
            return report
        time.sleep(3)
    return "settle timeout: " + report


def wait_file(name, timeout):
    path = os.path.join(ROOT, "Temp", "perf", name + ".json")
    end = time.time() + timeout
    while time.time() < end:
        if os.path.exists(path) and time.time() - os.path.getmtime(path) < 600:
            time.sleep(0.5)
            try:
                return json.load(open(path))
            except ValueError:
                pass
        time.sleep(2)
    return None


def main():
    cmd = sys.argv[1]
    if cmd == "list":
        print(ev("return World.PerfSurvey.Settlements();"))
    elif cmd == "view":
        name, setup = sys.argv[2], sys.argv[3]
        settle = int(sys.argv[sys.argv.index("--settle") + 1]) if "--settle" in sys.argv else 60
        seconds = sys.argv[sys.argv.index("--seconds") + 1] if "--seconds" in sys.argv else "10"
        ablate = "false" if "--no-ablate" in sys.argv else "true"
        old = os.path.join(ROOT, "Temp", "perf", name + ".json")
        if os.path.exists(old):
            os.remove(old)
        print("setup:", ev(setup))
        print("settled:", settled(settle)[:300])
        print(ev(f'return World.PerfSurvey.Measure("{name}", "{name}", {seconds}f, {ablate});'))
        res = wait_file(name, 400)
        print(json.dumps(res)[:300] if res else "no result")
        os.makedirs(SHOTS, exist_ok=True)
        if res:
            shot = os.path.join(SHOTS, f"{name}_{res['avgMs']:.0f}ms_{res['triangles'] / 1e6:.2f}Mtri_{res['drawCalls']:.0f}dc.png").replace("\\", "/")
            print(ev(f'var c = UnityEngine.Camera.main; return SceneCapture.CaptureFrom(c.transform.position, c.transform.rotation, "{shot}", c.fieldOfView);'))
    elif cmd == "watch":
        name, seconds = sys.argv[2], sys.argv[3]
        print(ev(f'return World.PerfSurvey.Watch("{name}", {seconds}f, 30f);'))
        res = wait_file(name, float(seconds) + 120)
        print(json.dumps(res, indent=1)[:6000] if res else "no result")


main()
