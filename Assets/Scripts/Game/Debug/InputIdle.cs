using UnityEngine;

/// How long the game has gone without input from a player (a key, a mouse button, the mouse moving or its wheel), for
/// the agents sharing the editor (Majeric, 2026-10-07: "If the game has received no input longer than 5 minutes, assume
/// I'm doing something else and stop the play"): tools/unity.py asks Seconds before it waits on a play session it didn't
/// start.
public class InputIdle : MonoBehaviour
{
	private static float _lastInput;
	private Vector3 _lastMouse;

	/// Seconds since the last input (since play began, if there's been none)
	public static float Seconds => Time.realtimeSinceStartup - _lastInput;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Begin()
	{
		_lastInput = Time.realtimeSinceStartup;
		GameObject watcher = new("Input Idle") { hideFlags = HideFlags.HideInHierarchy };
		DontDestroyOnLoad(watcher);
		watcher.AddComponent<InputIdle>();
	}

	private void Update()
	{
		Vector3 mouse = GameInput.MousePosition;
		if (GameInput.AnyKey || mouse != _lastMouse || GameInput.Wheel != 0 || GameInput.Look != Vector2.zero)
		{
			_lastInput = Time.realtimeSinceStartup;
		}
		_lastMouse = mouse;
	}
}
