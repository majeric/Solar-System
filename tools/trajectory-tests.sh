#!/bin/bash
# Runs the trajectory predictor's tests (Assets/Scripts/Game/Debug/TrajectoryTests.cs) in the open Unity Editor, in play
# mode in LargeSolarSystem (opened for the run if another scene is open and unchanged, and put back after).
# usage: tools/trajectory-tests.sh [name filter: part of a name, or several joined by |]
cd "$(dirname "$0")/.."
# Hold the shared editor for the whole run (tools/unity.py's lock); others wait in line
[ -z "$EDITOR_LOCK_HELD" ] && exec python tools/unity.py locked "trajectory tests" -- bash "tools/trajectory-tests.sh" "$@"
[ "$(python tools/unity.py playing)" = "False" ] || { echo "someone is playing (or the editor didn't answer): not running"; exit 1; }
# Auto-refresh is off: pick up changed files and compile first (refuses code that does not build)
python tools/unity.py compile >/dev/null || { python tools/unity.py compile; echo "not running trajectory tests: the editor did not compile"; exit 1; }
GAME="Assets/Scenes/LargeSolarSystem.unity"
scene=$(python tools/unity.py eval 'return UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;')
if [ "$scene" != "$GAME" ]; then
	r=$(python tools/unity.py eval "if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) return \"unsaved\"; UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"$GAME\"); return \"opened\";")
	[ "$r" = "opened" ] || { echo "the open scene ($scene) has unsaved changes: not switching to $GAME"; exit 1; }
fi
unity command editor_play --no-banner >/dev/null 2>&1
for i in $(seq 1 60); do
	r=$(timeout 10 unity command eval --no-banner --code "return TrajectoryTests.Run(\"$1\");" 2>&1 | grep -o '"result":"started"')
	[ -n "$r" ] && break; sleep 2
done
if [ -n "$r" ]; then
	for i in $(seq 1 300); do
		s=$(timeout 10 unity command eval --no-banner --code 'return TrajectoryTests.Status;' 2>&1 | grep -o '"result":"[^"]*"')
		case "$s" in *passed*|*failed*) break;; esac
		sleep 2
	done
	timeout 10 unity command eval --no-banner --format json --code 'return TrajectoryTests.Report;' 2>&1 | python -c "import sys,json; d=json.load(sys.stdin); print(d['data']['result']['result'])" 2>/dev/null
	echo "$s"
else
	echo "trajectory tests didn't start"
fi
unity command editor_stop --no-banner >/dev/null 2>&1
# Back to the scene that was open
if [ "$scene" != "$GAME" ] && [ -n "$scene" ]; then
	for i in $(seq 1 15); do [ "$(python tools/unity.py playing)" = "False" ] && break; sleep 2; done
	python tools/unity.py eval "UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"$scene\"); return \"back\";" >/dev/null
fi
case "$s" in *passed*) exit 0;; *) exit 1;; esac
