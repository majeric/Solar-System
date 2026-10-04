#!/bin/bash
# Runs the physics regression tests (Assets/Scripts/Game/Debug/PhysicsTests.cs) in the open Unity Editor, in play
# mode in the open scene. usage: tools/physics-tests.sh [name filter: part of a name, or several joined by |]
cd "$(dirname "$0")/.."
# Hold the shared editor for the whole run (tools/unity.py's lock); others wait in line
[ -z "$EDITOR_LOCK_HELD" ] && exec python tools/unity.py locked "physics tests" -- bash "tools/physics-tests.sh" "$@"
# Never stop someone else's play: refuse unless the editor answers that nobody is playing (it used to stop
# play here unconditionally, which would have thrown a player out of the game)
python tools/unity.py playing >/dev/null || { echo "the editor is in play mode (or didn't answer): not running"; exit 1; }
sleep 3
# Auto-refresh is off: pick up changed files and compile first (refuses code that does not build)
python tools/unity.py compile >/dev/null || { python tools/unity.py compile; echo "not running physics tests: the editor did not compile"; exit 1; }
# In the game scene: after the network tests the editor was left on the Frontend, the tests found no ship and hung
# (2026-10-04)
GAME="Assets/Scenes/LargeSolarSystem.unity"
scene=$(python tools/unity.py eval 'return UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;')
if [ "$scene" != "$GAME" ]; then
	r=$(python tools/unity.py eval "if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) return \"unsaved\"; UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"$GAME\"); return \"opened\";")
	[ "$r" = "opened" ] || { echo "the open scene ($scene) has unsaved changes: not switching to $GAME"; exit 1; }
fi
unity command editor_play --no-banner >/dev/null 2>&1
for i in $(seq 1 60); do
	r=$(timeout 10 unity command eval --no-banner --code "return PhysicsTests.Run(\"$1\");" 2>&1 | grep -o '"result":"started"')
	[ -n "$r" ] && break; sleep 2
done
# Never started (the world didn't load, or every try timed out): say why and stop, rather than wait an hour for a result
if [ -z "$r" ]; then
	echo "physics tests didn't start; the last answer was:"
	timeout 10 unity command eval --no-banner --code "return PhysicsTests.Run(\"$1\");" 2>&1 | tail -3
	unity command editor_stop --no-banner >/dev/null 2>&1
	exit 1
fi
for i in $(seq 1 300); do
	s=$(timeout 10 unity command eval --no-banner --code 'return PhysicsTests.Status;' 2>&1 | grep -o '"result":"[^"]*"')
	case "$s" in *passed*|*failed*) break;; esac
	sleep 2
done
timeout 10 unity command eval --no-banner --format json --code 'return PhysicsTests.Report;' 2>&1 | python -c "import sys,json; d=json.load(sys.stdin); print(d['data']['result']['result'])" 2>/dev/null
echo "$s"
unity command editor_stop --no-banner >/dev/null 2>&1
case "$s" in *passed*) exit 0;; *) exit 1;; esac
