#!/bin/bash
# Runs the networking tests (Assets/Scripts/Game/Debug/NetworkTests.cs) in the open Unity Editor: it opens the
# Frontend scene, enters play mode, and NetworkTests hosts a game for bots (more FishNet clients in the same editor)
# through the lobby, the launch and the game. Multiplayer Play Mode's virtual players are switched off for the run
# (their quick start would join too) and back on after. usage: tools/network-tests.sh [name filter: part of a name, or several joined by |]
cd "$(dirname "$0")/.."
# Hold the shared editor for the whole run (tools/unity.py's lock); others wait in line
[ -z "$EDITOR_LOCK_HELD" ] && exec python tools/unity.py locked "network tests" -- bash "tools/network-tests.sh" "$@"
# Never stop someone else's play: refuse unless the editor answers that nobody is playing (it used to stop
# play here unconditionally, which would have thrown a player out of the game)
python tools/unity.py playing >/dev/null || { echo "the editor is in play mode (or didn't answer): not running"; exit 1; }
sleep 3
# Auto-refresh is off: pick up changed files and compile first (refuses code that does not build)
python tools/unity.py compile >/dev/null || { python tools/unity.py compile; echo "not running network tests: the editor did not compile"; exit 1; }
# The scene open before, put back at the end (it was left on the Frontend, and the next tests found no ship)
before=$(python tools/unity.py eval 'return UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;' 2>/dev/null | tail -1)
# (refusing a scene with unsaved changes: opening over it would throw them away; waited for, not timed out)
python tools/unity.py open-scene Assets/Scenes/Frontend.unity || { echo "not running network tests"; exit 1; }
# Multiplayer Play Mode's virtual players start their quick start with this editor: switch it off before playing
quick=$(python tools/unity.py eval 'return UnityEditor.EditorPrefs.GetBool("Heliopause.MultiplayerQuickStart", true).ToString();' 2>/dev/null | tail -1)
[ "$quick" = "False" ] || quick=True
python tools/unity.py eval 'UnityEditor.EditorPrefs.SetBool("Heliopause.MultiplayerQuickStart", false); return "off";' >/dev/null 2>&1
# The virtual players running now (2 to 4), switched off for the run
virtual=$(python tools/unity.py players 2>/dev/null | tr ';' '
' | grep -E '^ ?[2-4] .*: Launched$' | awk '{print $1}' | tr '
' ' ')
[ -n "$virtual" ] && { echo "switching off virtual players $virtual for the run"; python tools/unity.py players off $virtual >/dev/null; }
restore()
{
	unity command editor_stop --no-banner >/dev/null 2>&1
	sleep 2
	# Back to the scene that was open, dropping what the run changed in the Frontend (it was left dirty, and the next
	# tests refused to switch scenes: 2026-10-03)
	case "$before" in Assets/*.unity) [ "$before" != "Assets/Scenes/Frontend.unity" ] && python tools/unity.py open-scene "$before" --discard >/dev/null;; esac
	python tools/unity.py eval "UnityEditor.EditorPrefs.SetBool(\"Heliopause.MultiplayerQuickStart\", ${quick,,}); return \"restored\";" >/dev/null 2>&1
	if [ -n "$virtual" ]; then
		unity command editor_stop --no-banner >/dev/null 2>&1
		sleep 3
		python tools/unity.py players on $virtual | tail -1
	fi
}
trap restore EXIT
unity command eval --no-banner --code 'UnityEditor.PlayModeWindow.SetPlayModeFocused(false); return "unfocused";' >/dev/null 2>&1
unity command editor_play --no-banner >/dev/null 2>&1
for i in $(seq 1 60); do
	r=$(timeout 10 unity command eval --no-banner --code "return NetworkTests.Run(\"$1\");" 2>&1 | grep -o '"result":"started"')
	[ -n "$r" ] && break; sleep 2
done
# Never started: say why and stop, rather than wait for a result that won't come
if [ -z "$r" ]; then
	echo "network tests didn't start; the last answer was:"
	timeout 10 unity command eval --no-banner --code "return NetworkTests.Run(\"$1\");" 2>&1 | tail -3
	unity command editor_stop --no-banner >/dev/null 2>&1
	exit 1
fi
for i in $(seq 1 450); do
	s=$(timeout 10 unity command eval --no-banner --code 'return NetworkTests.Status;' 2>&1 | grep -o '"result":"[^"]*"')
	case "$s" in *passed*|*failed*) break;; esac
	sleep 2
done
timeout 10 unity command eval --no-banner --format json --code 'return NetworkTests.Report;' 2>&1 | python -c "import sys,json; d=json.load(sys.stdin); print(d['data']['result']['result'])" 2>/dev/null
echo "$s"
unity command editor_stop --no-banner >/dev/null 2>&1
case "$s" in *passed*) exit 0;; *) exit 1;; esac
