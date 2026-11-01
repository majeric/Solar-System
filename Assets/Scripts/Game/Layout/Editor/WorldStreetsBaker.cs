using UnityEngine;

namespace Layout
{
	/// Lays out the paths and plots inside a body's settlements and saves them (Assets/Generated/Layout, out of git)
	public static class WorldStreetsBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Streets.bytes";

		/// Lay out and save; returns a line for the log
		public static string LayAndSave(string bodyName, StreetSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			WorldClaims claims = WorldClaimsBaker.Load(bodyName);
			WorldGroundEdits edits = WorldGroundEditsBaker.Load(bodyName);
			if (heights == null || cells == null || settlements == null || claims == null || edits == null)
			{
				return "Work out the ground edits and gather the claims first";
			}
			WorldStreets streets = WorldStreets.Lay(heights, cells, settlements, claims, edits, WorldRoutesBaker.Load(bodyName), settings,
				LayoutSettingsAssets.For(bodyName).claimRules, WorldLanesBaker.Load(bodyName), WorldCorridorsBaker.Load(bodyName));
			System.IO.File.WriteAllBytes(PathFor(bodyName), streets.ToBytes());
			return $"{bodyName}: {Summary(streets, cells.Surface)}; laid out in {timer.ElapsedMilliseconds} ms";
		}

		/// The paths and plots, for reading
		public static string Summary(WorldStreets streets, ISurface surface = null)
		{
			surface ??= SphereSurface.Instance;
			float[] metres = new float[4];
			foreach (StreetPath path in streets.Paths)
			{
				metres[(int)path.kind] += Vector3.Distance(path.a, path.b);
			}
			float coreArea = 0;
			int core = 0;
			float outerArea = 0;
			int outer = 0;
			foreach (Plot plot in streets.Plots)
			{
				Vector2[] local = new Vector2[plot.corners.Length];
				for (int i = 0; i < local.Length; i++)
				{
					local[i] = surface.ToLocal(plot.corners[0], plot.corners[i]);
				}
				float area = WorldStreets.Area(local);
				if (plot.ring == 0)
				{
					coreArea += area;
					core++;
				}
				else if (plot.ring >= streets.Settings.OuterRing)
				{
					outerArea += area;
					outer++;
				}
			}
			return $"{metres[(int)PathKind.Street] / 1000:F1} km of streets, {metres[(int)PathKind.Edge] / 1000:F1} km of edge paths, {metres[(int)PathKind.Terrace] / 1000:F1} km of terrace paths; " +
			       $"{streets.Plots.Length:N0} plots (the old cores' {coreArea / Mathf.Max(1, core):F0} m² on average, the outer rings' {outerArea / Mathf.Max(1, outer):F0} m²)";
		}

		public static WorldStreets Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldStreets.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
