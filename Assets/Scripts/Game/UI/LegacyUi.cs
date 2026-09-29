using UnityEngine;
using UnityEngine.SceneManagement;

/// The game scenes still hold Lague's uGUI interface under "User Interface": a screen-space canvas (the old ship HUD's
/// aim dot and planet info, the prompt panel, the gravity readout, the FPS counter, the old settings panel) and the
/// "Ship HUD" object that drew into it. Everything it showed is UI Toolkit now (Hud, GameOverlay, DebugOverlay,
/// Frontend), so it is switched off whenever a scene loads, until those objects are deleted from the scenes.
public static class LegacyUi
{
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
		Retire();
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Retire();

	private static void Retire()
	{
		foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
		{
			if (canvas.isRootCanvas)
			{
				canvas.gameObject.SetActive(false);
			}
		}

		// Its scripts are gone; what's left of it (the old velocity arrows' renderers) is switched off with it
		var shipHud = GameObject.Find("/User Interface/Ship HUD");
		if (shipHud)
		{
			shipHud.SetActive(false);
		}
	}
}
