using UnityEngine;
using UnityEngine.UIElements;

/// The game's own UI Toolkit panels (the HUD, the prompts, the debug overlay). They all scale with the screen's
/// height from a 1920x1080 reference, like the frontend, so a reference pixel is the same size everywhere.
/// Sorting: HUD 10, debug overlay 20, prompts 50, frontend 100.
public static class GamePanels
{
	public const float ReferenceHeight = 1080;

	public static PanelSettings Create(string name, int sortingOrder)
	{
		var settings = ScriptableObject.CreateInstance<PanelSettings>();
		settings.name = name;
		settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Frontend/FrontendTheme");
		settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
		settings.referenceResolution = new Vector2Int(1920, (int)ReferenceHeight);
		settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
		settings.match = 1;   // scale with the height
		settings.sortingOrder = sortingOrder;
		return settings;
	}

	/// Adds a UIDocument showing a UXML file from Resources. The object must be inactive, so the document is set up
	/// before its OnEnable builds the tree; activate it afterwards.
	public static UIDocument AddDocument(GameObject inactive, PanelSettings settings, string uxmlResource)
	{
		var document = inactive.AddComponent<UIDocument>();
		document.panelSettings = settings;
		document.visualTreeAsset = Resources.Load<VisualTreeAsset>(uxmlResource);
		return document;
	}
}
