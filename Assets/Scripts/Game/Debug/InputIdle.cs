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
		GameObject watcher = new GameObject("Input Idle") { hideFlags = HideFlags.HideInHierarchy };
		DontDestroyOnLoad(watcher);
		watcher.AddComponent<InputIdle>();
	}

	private void Update()
	{
		Vector3 mouse = Input.mousePosition;
		if (Input.anyKey || mouse != _lastMouse || Input.mouseScrollDelta != Vector2.zero || Input.GetAxisRaw("Mouse X") != 0 || Input.GetAxisRaw("Mouse Y") != 0)
		{
			_lastInput = Time.realtimeSinceStartup;
		}
		_lastMouse = mouse;
	}
}
