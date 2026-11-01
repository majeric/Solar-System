#!/bin/bash
# Runs the physics regression tests (Assets/Scripts/Game/Debug/PhysicsTests.cs) in the open Unity Editor, in play
# mode in the open scene.
#   usage: tools/physics-tests.sh [--verbose] [name filter: part of a name, or several joined by |]
# Prints a line a test as each one finishes (PASS/FAIL, its time), with its notes only when it fails; --verbose prints
# every test's notes. Each test starts from the same known state (PhysicsTests.Reset), so a test runs the same alone.
cd "$(dirname "$0")/.."
VERBOSE=false
if [ "$1" = "--verbose" ] || [ "$1" = "-v" ]; then VERBOSE=true; shift; fi
# Hold the shared editor for the whole run (tools/unity.py's lock); others wait in line
if [ -z "$EDITOR_LOCK_HELD" ]; then
	if [ "$VERBOSE" = true ]; then
		exec python tools/unity.py locked "physics tests" -- bash "tools/physics-tests.sh" --verbose "$@"
	fi
	exec python tools/unity.py locked "physics tests" -- bash "tools/physics-tests.sh" "$@"
fi
# Never stop someone else's play: refuse unless the editor answers that nobody is playing (it used to stop
# play here unconditionally, which would have thrown a player out of the game)
python tools/unity.py playing >/dev/null || { echo "the editor is in play mode (or didn't answer): not running"; exit 1; }
sleep 3
# Auto-refresh is off: pick up changed files and compile first (refuses code that does not build)
# (asked twice: the first can fail while the editor is still busy from the last user; the second prints why)
python tools/unity.py compile >/dev/null || python tools/unity.py compile || { echo "not running physics tests: the editor did not compile"; exit 1; }
# In the game scene: after the network tests the editor was left on the Frontend, the tests found no ship and hung
# (2026-10-04)
GAME="Assets/Scenes/LargeSolarSystem.unity"
# (opened in a queued job and waited for: a big scene outlasts an eval, which once read as "unsaved changes")
python tools/unity.py open-scene "$GAME" || exit 1
unity command eval --no-banner --code 'UnityEditor.PlayModeWindow.SetPlayModeFocused(false); return "unfocused";' >/dev/null 2>&1
unity command editor_play --no-banner >/dev/null 2>&1
for i in $(seq 1 60); do
	r=$(timeout 10 unity command eval --no-banner --code "return PhysicsTests.Run(\"$1\", $VERBOSE);" 2>&1 | grep -o '"result":"started"')
	[ -n "$r" ] && break; sleep 2
done
# Never started (the world didn't load, or every try timed out): say why and stop, rather than wait an hour for a result
if [ -z "$r" ]; then
	echo "physics tests didn't start; the last answer was:"
	timeout 10 unity command eval --no-banner --code "return PhysicsTests.Run(\"$1\", $VERBOSE);" 2>&1 | tail -3
	unity command editor_stop --no-banner >/dev/null 2>&1
	exit 1
fi
# Each test's line as it finishes (the eval unescapes \n in its code into real newlines, so the separator is a char). Stops waiting when play stops under the run (it used to poll for ten minutes holding
# the lock), or after 90 minutes
python - <<'PY'
import json, subprocess, sys, time

def ask(code):
    try:
        r = subprocess.run(["unity", "command", "eval", "--no-banner", "--format", "json", "--code", code],
                           capture_output=True, text=True, timeout=20)
        data = json.loads(r.stdout)
    except Exception:
        return None
    if not data.get("success"):
        # A snippet that doesn't compile never will: say so, rather than wait on it
        print("the status check failed:", data.get("errors"))
        sys.exit(1)
    return data["data"]["result"]["result"]

shown = 0
start = time.time()
heard = time.time()
while True:
    time.sleep(3)
    answer = ask('char n = (char)10; return PhysicsTests.Status + n + UnityEditor.EditorApplication.isPlaying + n + PhysicsTests.Report;')
    if answer is None:
        # (busy: an eval can time out while something builds on the main thread; only a long silence is given up on)
        if time.time() - heard > 15 * 60:
            print("the editor hasn't answered for 15 minutes: giving up")
            sys.exit(1)
        continue
    heard = time.time()
    status, playing, report = (answer.split("\n", 2) + ["", ""])[:3]
    if len(report) > shown:
        sys.stdout.write(report[shown:])
        sys.stdout.flush()
        shown = len(report)
    if status.startswith("passed"):
        print(status)
        sys.exit(0)
    if status.startswith("failed"):
        print(status)
        sys.exit(1)
    if playing != "True":
        print(f"play stopped during the run ({status})")
        sys.exit(1)
    if time.time() - start > 90 * 60:
        print(f"still {status} after 90 minutes: giving up")
        sys.exit(1)
PY
result=$?
unity command editor_stop --no-banner >/dev/null 2>&1
exit $result
