using GeometryNodes;
using UnityEditor;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// The shuttle's colour themes (ShuttleGraph.Themes) on the selected shuttle, from Tools > Shuttle > Theme
	public static class ShuttleThemes
	{
		[MenuItem("Tools/Shuttle/Theme/Teal")]
		private static void Teal() => Apply(0);

		[MenuItem("Tools/Shuttle/Theme/Amber")]
		private static void Amber() => Apply(1);

		[MenuItem("Tools/Shuttle/Theme/Fern")]
		private static void Fern() => Apply(2);

		[MenuItem("Tools/Shuttle/Theme/Violet")]
		private static void Violet() => Apply(3);

		[MenuItem("Tools/Shuttle/Theme/Midnight")]
		private static void Midnight() => Apply(4);

		private static void Apply(int theme)
		{
			GeometryGraphRenderer renderer = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInChildren<GeometryGraphRenderer>() : null;
			if (!renderer || !renderer.graph || renderer.graph.Input("Trim Glow") == null)
			{
				Debug.LogWarning("Shuttle themes: select a shuttle (an object showing the shuttle's graph)");
				return;
			}

			Undo.RecordObject(renderer, "Shuttle theme " + ShuttleGraph.Themes[theme].Name);
			ShuttleGraph.ApplyTheme(renderer, theme);
			EditorUtility.SetDirty(renderer);
		}
	}
}
