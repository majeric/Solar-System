#!/bin/bash
# Runs the world layout EditMode tests (Assets/Scripts/Game/Layout/Editor, every [Test] in namespace Layout) in the open
# Unity editor without the Test Runner window, as a queued job so the 5 s eval limit doesn't cut it off.
# usage: tools/layout-tests.sh ["filter"]   (filter: parts of test names, "Guess|Jitter"; none runs all. Refuses while
#        someone is in play mode; type-check first: python tools/typecheck.py)
cd "$(dirname "$0")/.."
# Test-name filter (letters, digits, spaces and | only, as it goes into C#)
FILTER=$(printf "%s" "$1" | tr -cd "A-Za-z0-9 |")
# Hold the shared editor for the whole run (tools/unity.py's lock); others wait in line
[ -z "$EDITOR_LOCK_HELD" ] && exec python tools/unity.py locked "layout tests" -- bash "tools/layout-tests.sh" "$@"
# Exits 0 only when nobody is playing: True, or no answer, stops the run
python tools/unity.py playing >/dev/null || { echo "the editor is in play mode (or didn't answer): not running tests"; exit 1; }
# Auto-refresh is off: pick up changed files and compile first (refuses code that does not build)
python tools/unity.py compile >/dev/null || { python tools/unity.py compile; echo "not running tests: the editor did not compile"; exit 1; }
rm -f Temp/layout-tests.txt
python tools/unity.py eval 'UnityEditor.EditorApplication.CallbackFunction f = null; f = () => { UnityEditor.EditorApplication.update -= f; string r; try { r = Layout.LayoutTests.RunAll("'"$FILTER"'"); } catch (System.Exception e) { r = "error " + e; } System.IO.File.WriteAllText("Temp/layout-tests.txt", r); }; UnityEditor.EditorApplication.update += f; UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); return "queued";' >/dev/null || { echo "eval failed (compile errors? run python tools/unity.py compile)"; exit 1; }
# Wait up to five minutes
for i in $(seq 1 300); do
	[ -f Temp/layout-tests.txt ] && break
	sleep 1
done
[ -f Temp/layout-tests.txt ] || { echo "no result after 300 s"; exit 1; }
cat Temp/layout-tests.txt
grep -q ", 0 failed" Temp/layout-tests.txt
