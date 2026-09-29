using UnityEngine;

/// Retired: Lague's uGUI pause menu, replaced by the frontend (Frontend/), which keeps the mouse settings itself
/// (GameSettings). All that is left is the panel reference Frontend.RetireOldMenu still switches off; delete this file
/// with the scene's "User Interface/SettingsMenu" object once that call is gone.
public class SettingsMenu : MonoBehaviour
{
	public GameObject menuPanel;

	private void Awake()
	{
		enabled = false;
		if (menuPanel)
		{
			menuPanel.SetActive(false);
		}
	}
}
