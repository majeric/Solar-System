using UnityEditor;
using UnityEngine;

/// Opens the second light's settings in the Inspector, making the asset the first time
public static class NightLightMenu
{
	private const string Path = "Assets/Resources/Second Light.asset";

	[MenuItem("Heliopause/Night Light")]
	public static void Open()
	{
		SecondLightSettings settings = AssetDatabase.LoadAssetAtPath<SecondLightSettings>(Path);
		if (!settings)
		{
			settings = ScriptableObject.CreateInstance<SecondLightSettings>();
			AssetDatabase.CreateAsset(settings, Path);
		}
		Selection.activeObject = settings;
	}
}
