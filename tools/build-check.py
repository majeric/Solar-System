#!/usr/bin/env python
"""Make a Windows build in the open editor, run it unattended and report what it logged.

  python tools/build-check.py build [folder]        build to folder (default Builds/Check), waits for the editor
  python tools/build-check.py run sites out [folder] run the player with BuildProbe, print its log, deduped

Wrap build in the editor lock:
  python tools/unity.py --who <name> locked "build" -- python tools/build-check.py build
sites is comma separated TestSites names, e.g. humble-abode-town,pad-space-elevator. The player's log is shared with
Majeric's builds, so it passes its own with -logFile.
"""
import collections
import json
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STATUS = os.path.join(ROOT, "Temp", "build-check.txt")


def build(folder):
    exe = os.path.join(ROOT, folder, "Heliopause.exe").replace("\\", "/")
    status = STATUS.replace("\\", "/")
    if os.path.exists(STATUS):
        os.remove(STATUS)
    code = (
        'UnityEditor.EditorApplication.CallbackFunction f = null; f = () => { UnityEditor.EditorApplication.update -= f; string r;'
        'try { var o = new UnityEditor.BuildPlayerOptions { scenes = System.Array.ConvertAll(System.Array.FindAll(UnityEditor.EditorBuildSettings.scenes, s => s.enabled), s => s.path),'
        f'locationPathName = "{exe}", target = UnityEditor.BuildTarget.StandaloneWindows64, options = UnityEditor.BuildOptions.None }};'
        'var b = UnityEditor.BuildPipeline.BuildPlayer(o); r = b.summary.result + " " + b.summary.totalTime + " " + b.summary.totalSize + " errors " + b.summary.totalErrors; }'
        'catch (System.Exception e) { r = "error " + e; }'
        f'System.IO.File.WriteAllText("{status}", r); }}; UnityEditor.EditorApplication.update += f; UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); return "queued";'
    )
    print(subprocess.run([sys.executable, os.path.join(ROOT, "tools", "unity.py"), "eval", code], capture_output=True, text=True).stdout.strip())
    start = time.time()
    while not os.path.exists(STATUS):
        time.sleep(5)
        if time.time() - start > 3600:
            sys.exit("build: no result after an hour")
    print(open(STATUS).read(), f"({time.time() - start:.0f} s)")


def run(sites, out, folder):
    exe = os.path.join(ROOT, folder, "Heliopause.exe")
    log = os.path.join(out, "player.log")
    os.makedirs(out, exist_ok=True)
    wait = 120 + 60 * len(sites.split(","))
    process = subprocess.Popen([exe, "-screen-fullscreen", "0", "-screen-width", "1600", "-screen-height", "900", "-logFile", log, "-probe", sites, "-probe-out", out], cwd=out)
    try:
        process.wait(wait)
    except subprocess.TimeoutExpired:
        print(f"still running after {wait} s: stopped")
        process.kill()
    lines = collections.Counter(line.rstrip() for line in open(log, encoding="utf-8", errors="replace"))
    for line, count in lines.items():
        if line and not line.startswith(("[Physics", "[D3D12", "(Filename")):
            print(count, line[:300])


if __name__ == "__main__":
    args = sys.argv[1:]
    if args and args[0] == "build":
        build(args[1] if len(args) > 1 else "Builds/Check")
    elif len(args) >= 3 and args[0] == "run":
        run(args[1], args[2], args[3] if len(args) > 3 else "Builds/Check")
    else:
        print(__doc__)
