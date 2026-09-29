using UnityEngine;

/// Whether the debug tools are on: the number keys that jump the ship into orbit round each planet (Shift + number
/// stands the astronaut on it), Enter to jump to the locked body, Tab's gravity readout and O to freeze the astronaut.
/// A checkbox in the frontend's settings; remembered between sessions. On by default in the editor, off in builds.
public static class DebugTools
{
	private const string Key = "Settings.DebugTools";
	private static int _state = -1;

	public static bool Enabled
	{
		get
		{
			if (_state < 0)
			{
				_state = PlayerPrefs.GetInt(Key, Application.isEditor ? 1 : 0) != 0 ? 1 : 0;
			}

			return _state == 1;
		}
		set
		{
			_state = value ? 1 : 0;
			PlayerPrefs.SetInt(Key, _state);
			PlayerPrefs.Save();
		}
	}
}
