using HumbleAbode;
using UnityEngine;

namespace Layout
{
	/// Works out a body's climate per cell and saves it with a map (Assets/Generated/Layout, out of git). The climate's
	/// settings are the planet's layout settings (LayoutSettings.climate, in git); the radius and ice are filled in
	/// the way the wild scatter fills them in play (the sea's radius, the shading's ice)
	public static class WorldClimateBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Climate.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Climate Map.png";

		/// A copy of the planet's climate settings with its sea at a level, as the scatter would fill them in play
		public static ClimateSettings SettingsFor(string bodyName, float seaLevel)
		{
			ClimateSettings settings = JsonUtility.FromJson<ClimateSettings>(JsonUtility.ToJson(LayoutSettingsAssets.For(bodyName).climate));
			CelestialBody body = WorldHeightsBaker.Find(bodyName);
			BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
			CelestialBodyShading shading = placeholder && placeholder.bodySettings ? placeholder.bodySettings.shading : null;
			settings.planetRadius = body.radius + seaLevel;
			settings.iceLatitude = shading && shading.polarIce ? shading.iceLatitude : 91;
			return settings;
		}

		/// Work out, save and map; returns a line for the log
		public static string WorkAndSave(string bodyName)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null)
			{
				return "Make the cells and label the shoreline first";
			}
			WorldClimate climate = WorldClimate.Work(cells, shore, SettingsFor(bodyName, shore.Settings.SeaLevel));
			System.IO.File.WriteAllBytes(PathFor(bodyName), climate.ToBytes());
			Texture2D map = LayoutPictures.ClimateMap(WorldHeightsBaker.Load(bodyName), cells, shore, climate, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			int[] counts = climate.Counts(shore);
			return $"{bodyName}'s climate: land and shore cells {counts[0]:N0} tropical, {counts[1]:N0} warm, {counts[2]:N0} temperate, " +
			       $"{counts[3]:N0} boreal, {counts[4]:N0} polar, in {timer.ElapsedMilliseconds} ms";
		}

		public static WorldClimate Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldClimate.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
