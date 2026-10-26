using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// Finds a planet's layout settings asset, making it beside the planet's shape the first time it is asked for
	public static class LayoutSettingsAssets
	{
		public static LayoutSettings For(string bodyName)
		{
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(LayoutSettings)))
			{
				LayoutSettings found = AssetDatabase.LoadAssetAtPath<LayoutSettings>(AssetDatabase.GUIDToAssetPath(guid));
				if (found && found.body == bodyName)
				{
					return found;
				}
			}

			CelestialBodyShape shape = WorldHeightsBaker.ShapeOf(WorldHeightsBaker.Find(bodyName));
			string folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(shape))?.Replace('\\', '/') ?? "Assets";
			LayoutSettings made = ScriptableObject.CreateInstance<LayoutSettings>();
			made.body = bodyName;
			// The sea starts where the planet's own ocean is
			if (System.IO.File.Exists(WorldHeightsBaker.PathFor(bodyName)))
			{
				made.shore.SeaLevel = WorldShoreBaker.PlanetSea(bodyName);
			}
			string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{bodyName} Layout.asset");
			AssetDatabase.CreateAsset(made, path);
			AssetDatabase.SaveAssets();
			Debug.Log($"World Layout: made {path} for {bodyName}'s settings");
			return made;
		}
	}
}
