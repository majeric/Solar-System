using UnityEditor;

/// Tools &gt; Multiplayer &gt; Quick start: Frontend.QuickStart's switch (on by default)
public static class MultiplayerQuickStartMenu
{
	private const string Item = "Tools/Multiplayer/Quick start";

	[MenuItem(Item)]
	private static void Toggle()
	{
		EditorPrefs.SetBool(Frontend.QuickStartKey, !Frontend.QuickStartOn);
	}

	[MenuItem(Item, true)]
	private static bool Validate()
	{
		Menu.SetChecked(Item, Frontend.QuickStartOn);
		return true;
	}
}
