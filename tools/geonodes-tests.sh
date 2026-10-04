#!/bin/bash
# Runs the Geometry Nodes EditMode tests (Assets/Scripts/GeometryNodes/Editor/GeometryNodesTests.cs) in the open
# Unity editor without the Test Runner window, as a queued job so the 5 s eval limit doesn't cut it off.
# usage: tools/geonodes-tests.sh ["filter"]   (filter: parts of test names, "Way|Terrace"; none runs all. Refuses while
#        someone is in play mode; type-check first: python tools/typecheck.py)
cd "$(dirname "$0")/.."
# Test-name filter (letters, digits, spaces and | only, as it goes into C#)
FILTER=$(printf "%s" "$1" | tr -cd "A-Za-z0-9 |")
# Hold the shared editor for the whole run (tools/unity.py's lock); others wait in line
[ -z "$EDITOR_LOCK_HELD" ] && exec python tools/unity.py locked "geometry node tests" -- bash "tools/geonodes-tests.sh" "$@"
# Exits 0 only when nobody is playing: True, or no answer, stops the run
python tools/unity.py playing >/dev/null || { echo "the editor is in play mode (or didn't answer): not running tests"; exit 1; }
# Auto-refresh is off: pick up changed files and compile first (refuses code that does not build)
python tools/unity.py compile >/dev/null || { python tools/unity.py compile; echo "not running tests: the editor did not compile"; exit 1; }
rm -f Temp/geonodes-tests.txt
python tools/unity.py eval 'UnityEditor.EditorApplication.CallbackFunction f = null; f = () => { UnityEditor.EditorApplication.update -= f; string r; try { r = GeometryNodes.Editor.GeometryNodesTests.RunAll("'"$FILTER"'"); } catch (System.Exception e) { r = "error " + e; } System.IO.File.WriteAllText("Temp/geonodes-tests.txt", r); }; UnityEditor.EditorApplication.update += f; UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); return "queued";' >/dev/null || { echo "eval failed (compile errors? run python tools/unity.py compile)"; exit 1; }
# The whole suite takes about a minute now (321 tests, 2026-10-04): wait up to five
for i in $(seq 1 300); do
	[ -f Temp/geonodes-tests.txt ] && break
	sleep 1
done
[ -f Temp/geonodes-tests.txt ] || { echo "no result after 300 s"; exit 1; }
cat Temp/geonodes-tests.txt
grep -q ", 0 failed" Temp/geonodes-tests.txt
