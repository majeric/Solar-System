using UnityEngine;

/// Interaction prompts ("Press F to fly"), shown by GameOverlay in UI Toolkit. The component itself holds nothing: it
/// stays in the game scenes as the marker GameOverlay installs itself beside. (Its TextMeshPro prompt is gone.)
public class GameUI : MonoBehaviour
{
	public static void DisplayInteractionInfo(string info)
	{
		if (GameOverlay.Instance)
		{
			GameOverlay.Instance.ShowPrompt(info);
		}
		else if (!PlanetWorkshop.Say(info))
		{
			Debug.Log($"{info} (no game overlay)");
		}
	}

	public static void CancelInteractionDisplay()
	{
		if (GameOverlay.Instance)
		{
			GameOverlay.Instance.HidePrompt();
		}
	}
}
