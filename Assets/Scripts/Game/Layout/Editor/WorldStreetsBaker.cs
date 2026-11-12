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
			WorldStreets streets = Lay(bodyName, settings, out CellRole[] roles, out WorldCells cells);
			if (streets == null)
			{
				return "Work out the ground edits and gather the claims first";
			}
			System.IO.File.WriteAllBytes(PathFor(bodyName), streets.ToBytes());
			System.IO.File.WriteAllBytes(CityRoles.PathFor(bodyName), CityRoles.ToBytes(roles));
			return $"{bodyName}: {Summary(streets, cells.Surface)}; {Roles(roles)}; laid out in {timer.ElapsedMilliseconds} ms";
		}

		/// Lays the paths and plots out from the saved layers and writes nothing: for LayAndSave, and for trying a change to
		/// the layer before baking it (MeetingsReport.DryRun). Null where a layer it needs is missing
		public static WorldStreets Lay(string bodyName, StreetSettings settings, out CellRole[] roles, out WorldCells cells)
		{
			roles = null;
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			cells = WorldCellsBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			WorldClaims claims = WorldClaimsBaker.Load(bodyName);
			WorldGroundEdits edits = WorldGroundEditsBaker.Load(bodyName);
			if (heights == null || cells == null || settlements == null || claims == null || edits == null)
			{
				return null;
			}
			// (the cities laid out by role first: their roles say where streets and plots go)
			WorldRoutes routes = WorldRoutesBaker.Load(bodyName);
			roles = CityRoles.Work(cells, settlements, WorldRiversBaker.Load(bodyName), routes, out int[] squareOf);
			return WorldStreets.Lay(heights, cells, settlements, claims, edits, routes, settings,
				LayoutSettingsAssets.For(bodyName).claimRules, WorldLanesBaker.Load(bodyName), WorldCorridorsBaker.Load(bodyName), roles, squareOf);
		}

		/// How many cells have each role, for the log
		private static string Roles(CellRole[] roles)
		{
			int[] counts = new int[System.Enum.GetValues(typeof(CellRole)).Length];
			foreach (CellRole role in roles)
			{
				counts[(int)role]++;
			}
			System.Text.StringBuilder line = new System.Text.StringBuilder("city cells by role:");
			for (int r = 1; r < counts.Length; r++)
			{
				line.Append($" {(CellRole)r} {counts[r]}");
			}
			return line.ToString();
		}

		/// The paths and plots, for reading
		public static string Summary(WorldStreets streets, ISurface surface = null)
		{
			surface ??= SphereSurface.Instance;
			float[] metres = new float[System.Enum.GetValues(typeof(PathKind)).Length];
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
			return $"{metres[(int)PathKind.Street] / 1000:F1} km of streets, {metres[(int)PathKind.Edge] / 1000:F1} km of edge paths, {metres[(int)PathKind.Park] / 1000:F1} km of park paths, {metres[(int)PathKind.RiverWalk] / 1000:F1} km of river walks, {metres[(int)PathKind.Terrace] / 1000:F1} km of terrace paths; " +
			       $"{streets.Plots.Length:N0} plots (the old cores' {coreArea / Mathf.Max(1, core):F0} m² on average, the outer rings' {outerArea / Mathf.Max(1, outer):F0} m²)";
		}

		public static WorldStreets Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldStreets.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
