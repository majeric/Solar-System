using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// Labels a body's cells by the sea and saves them with a map (Assets/Generated/Layout, out of git). The sea level
	/// has one owner: the planet's own ocean (its shading's ocean level, which the game draws), read from it here and
	/// written to it only by SetPlanetSea, so the planned sea and the drawn sea never disagree
	public static class WorldShoreBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Shore.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Shore Map.png";

		public const float DefaultDeepBelow = 100;

		/// The lowest ground (m): the generator's sea runs from here (ocean level 0) to the radius (ocean level 1)
		public static float Lowest(WorldHeights heights)
		{
			float low = float.PositiveInfinity;
			foreach (float m in heights.Metres)
			{
				low = Mathf.Min(low, m);
			}
			return low;
		}

		/// The sea's height (m) for an ocean level, as CelestialBodyGenerator.OceanRadius has it, and back
		public static float SeaLevelFor(float lowest, float oceanLevel) => Mathf.Lerp(lowest, 0, oceanLevel);

		public static float OceanLevelFor(float lowest, float seaLevel) => Mathf.InverseLerp(lowest, 0, seaLevel);

		private static CelestialBodyShading ShadingOf(string bodyName)
		{
			BodyPlaceholder placeholder = WorldHeightsBaker.Find(bodyName).GetComponentInChildren<BodyPlaceholder>(true);
			return placeholder && placeholder.bodySettings ? placeholder.bodySettings.shading : null;
		}

		/// The sea the game draws now (m)
		public static float PlanetSea(string bodyName)
		{
			return WorldCellsBaker.SeaLevelNow(bodyName);
		}

		/// Moves the planet's own ocean to a sea level (m, from the lowest ground up to the radius): changes the
		/// shading asset, with undo. Edit mode only
		public static string SetPlanetSea(string bodyName, float seaLevel)
		{
			if (EditorApplication.isPlayingOrWillChangePlaymode)
			{
				return "Not while playing: the ocean is set in edit mode";
			}
			CelestialBodyShading shading = ShadingOf(bodyName);
			if (!shading)
			{
				return $"{bodyName} has no shading to hold its ocean";
			}
			float lowest = Lowest(WorldHeightsBaker.Load(bodyName));
			Undo.RecordObject(shading, "Set the sea level");
			shading.oceanLevel = OceanLevelFor(lowest, seaLevel);
			EditorUtility.SetDirty(shading);
			AssetDatabase.SaveAssetIfDirty(shading);
			return $"{bodyName}'s ocean set to {SeaLevelFor(lowest, shading.oceanLevel):F1} m (ocean level {shading.oceanLevel:F4})";
		}

		public static ShoreSettings DefaultsFor(string bodyName)
		{
			return new ShoreSettings { SeaLevel = PlanetSea(bodyName), DeepBelow = DefaultDeepBelow };
		}

		/// Label, save and map; returns a line for the log
		public static string LabelAndSave(string bodyName, ShoreSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			if (cells == null || cells.Mean == null)
			{
				return "Make the cells first";
			}
			WorldShore shore = WorldShore.Label(cells, settings);
			System.IO.File.WriteAllBytes(PathFor(bodyName), shore.ToBytes());
			Texture2D map = LayoutPictures.ShoreMap(WorldHeightsBaker.Load(bodyName), cells, shore, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			int[] counts = shore.Counts();
			float planet = PlanetSea(bodyName);
			string differs = Mathf.Abs(planet - settings.SeaLevel) > 0.05f ? $" (the planet's ocean is at {planet:F1} m: set it to match)" : "";
			return $"{bodyName}, sea at {settings.SeaLevel:F1} m{differs}: {counts[0]:N0} land, {counts[1]:N0} shore, {counts[2]:N0} sea and " +
			       $"{counts[3]:N0} deep sea cells (deeper than {settings.DeepBelow:F0} m), in {timer.ElapsedMilliseconds} ms";
		}

		public static WorldShore Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldShore.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
