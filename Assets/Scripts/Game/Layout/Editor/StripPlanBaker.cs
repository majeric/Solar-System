using FairWeather;
using UnityEngine;

namespace Layout
{
	/// Works a ring's layout layers and saves each where the planet's bakers do (Assets/Generated/Layout, out of git), with
	/// the same maps
	public static class StripPlanBaker
	{
		/// Label the cells by the water, save and map; returns a line for the log
		public static string ShoreAndSave(string bodyName, ShoreSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			if (cells == null || cells.Mean == null)
			{
				return "Make the cells first";
			}
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			WorldShore shore = StripPlanner.Shore(cells, ((StripGrid)heights.Grid).Space, settings);
			System.IO.File.WriteAllBytes(WorldShoreBaker.PathFor(bodyName), shore.ToBytes());
			Texture2D map = LayoutPictures.ShoreMap(heights, cells, shore, 4096);
			System.IO.File.WriteAllBytes(WorldShoreBaker.MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			int[] counts = shore.Counts();
			return $"{bodyName}, water at {shore.Settings.SeaLevel:F1} m: {counts[0]:N0} land, {counts[1]:N0} shore, {counts[2]:N0} water (the river's row and the lakes) " +
			       $"and {counts[3]:N0} wall cells, in {timer.ElapsedMilliseconds} ms";
		}

		/// Claim the spine's ground, save and map; returns a line for the log
		public static string SpineClaimsAndSave(string bodyName, ClaimSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null)
			{
				return "Make the cells and label them first";
			}
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			Networks networks = Networks.FromJson(System.IO.File.ReadAllText(FairWeather.Generation.NetworkNode.JsonPath));
			WorldClaims claims = StripPlanner.SpineClaims(cells, shore, ((StripGrid)heights.Grid).Space, networks, settings);
			System.IO.File.WriteAllBytes(WorldClaimsBaker.PathFor(bodyName), claims.ToBytes());
			Texture2D map = LayoutPictures.ClaimsMap(heights, cells, shore, claims, 4096);
			System.IO.File.WriteAllBytes(WorldClaimsBaker.MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			int touched = 0;
			float usable = 0;
			int land = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] == CellKind.Land)
				{
					land++;
					usable += claims.Usable[c] * cells.Area[c];
					touched += claims.Usable[c] < 1 ? 1 : 0;
				}
			}
			return $"{bodyName}: {claims.Lines.Length} strips claimed; {touched:N0} of {land:N0} land cells give up some ground, {usable / 10000:F1} ha of land left usable, in {timer.ElapsedMilliseconds} ms";
		}
	}
}
