using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// How far each baked model stands above its root (m), known before anything is built: the cell loading's height index
	/// (docs/cell-loading-plan.md, "Cells: a height index, not layers") sorts a cell's things by it and builds the tallest
	/// first. The numbers are the Ada3D bakes' own measured bounds, written to one generated file after a bake
	/// (Ada3DVariants.WriteHeights; tools/model-heights.py makes the same file from the bakes on disk without the editor), by
	/// each bake's path under Assets/Ada3D/Baked. A kit's own height is otherwise known only once its mesh is made
	/// (LayoutTiles' Kit.sized), which is too late to decide whether to make it. Holds heights only: how far a height is
	/// drawn is LayoutTiles.RangeOf, never a second table
	public static class HeightTable
	{
		/// The table's file, among the layout's generated files so a build carries it (GameAssetsBuildStep copies the folder's json)
		public const string Path = "Assets/Generated/Layout/Model Heights.json";

		/// A thing with no measured height: taken as tall as anything, so it is built first and from furthest. A thing built
		/// that could not be seen costs a little; one seen and not built is a hole in the world
		public const float Unknown = float.PositiveInfinity;

		private const string BakedRoot = "Assets/Ada3D/Baked/", Extension = ".asset";

		private static Dictionary<string, float> tops;
		private static readonly ConcurrentDictionary<string, float> Asked = new ConcurrentDictionary<string, float>();
		private static readonly object Loading = new object();

		[System.Serializable]
		private class Model
		{
			public string path;
			public float top;
		}

		[System.Serializable]
		private class File
		{
			public List<Model> models = new List<Model>();
		}

		/// The table as the file's text: one model a line, sorted, so the bake and the script write the same file
		public static string Text(IEnumerable<KeyValuePair<string, float>> models)
		{
			List<KeyValuePair<string, float>> sorted = new List<KeyValuePair<string, float>>(models);
			sorted.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
			System.Text.StringBuilder text = new System.Text.StringBuilder("{\"models\":[\n");
			for (int i = 0; i < sorted.Count; i++)
			{
				string path = sorted[i].Key.Replace("\\", "\\\\").Replace("\"", "\\\"");
				text.Append("{\"path\":\"").Append(path).Append("\",\"top\":").Append(sorted[i].Value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(i < sorted.Count - 1 ? "},\n" : "}\n");
			}

			return text.Append("]}\n").ToString();
		}

		/// A bake's name in the table: its path under the baked folder, without its extension
		public static string NameOf(string bakedPath)
		{
			string name = bakedPath.StartsWith(BakedRoot) ? bakedPath.Substring(BakedRoot.Length) : bakedPath;
			return name.EndsWith(Extension) ? name.Substring(0, name.Length - Extension.Length) : name;
		}

		/// Read once. Called on the main thread before any worker asks (LayoutEdges.Start), since a build's file paths are
		/// found there (GameAssets.Data); a table that can't be read is an empty one, and everything is Unknown
		public static void Load()
		{
			lock (Loading)
			{
				if (tops != null)
				{
					return;
				}

				Dictionary<string, float> read = new Dictionary<string, float>();
				try
				{
					string path = GameAssets.Data(Path);
					if (System.IO.File.Exists(path))
					{
						foreach (Model model in JsonUtility.FromJson<File>(System.IO.File.ReadAllText(path)).models)
						{
							read[model.path] = model.top;
						}
					}
				}
				catch (System.Exception e)
				{
					Debug.LogWarning($"Height table: {Path} couldn't be read ({e.Message}); every model is taken as tall");
				}

				if (read.Count == 0)
				{
					Debug.LogWarning($"Height table: {Path} holds no heights (Tools > Ada3D > Write the models' heights, or python tools/model-heights.py); every model is taken as tall");
				}

				tops = read;
				Asked.Clear();
			}
		}

		/// How far one variant of a graph stands above its root at a scale of one (m): its own bake's where it has one, else
		/// the graph's plain bake's (the order Ada3DBaked.SwapVariant draws them in), else Unknown. key is the tiles' key for
		/// the kind (LayoutEdges.FeatureKey). May be asked from a worker once Load has run
		public static float Top(string graphName, string key)
		{
			if (Asked.TryGetValue(key, out float known))
			{
				return known;
			}

			if (tops == null)
			{
				Load();
			}

			float top = Unknown;
			string variant = Ada3DBaked.VariantPathFor(graphName, key), plain = Ada3DBaked.PathFor(graphName);
			if (variant == null || !tops.TryGetValue(NameOf(variant), out top))
			{
				if (plain == null || !tops.TryGetValue(NameOf(plain), out top))
				{
					top = Unknown;
				}
			}

			Asked[key] = top;
			return top;
		}
	}
}
