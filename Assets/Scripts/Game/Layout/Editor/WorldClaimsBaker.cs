using UnityEngine;

namespace Layout
{
	/// Gathers a body's claims and saves them with a map (Assets/Generated/Layout, out of git)
	public static class WorldClaimsBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Claims.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Claims Map.png";

		/// Gather, save and map; returns a line for the log
		public static string GatherAndSave(string bodyName, ClaimSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldRivers rivers = WorldRiversBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null || rivers == null || settlements == null)
			{
				return "Make every layer up to the settlements first";
			}
			WorldClaims claims = WorldClaims.Gather(cells, rivers, settlements, WorldRoutesBaker.Load(bodyName), WorldSpecialPlacesBaker.Load(bodyName), settings,
				WorldCorridorsBaker.Load(bodyName), WorldLanesBaker.Load(bodyName), WorldGroundEditsBaker.Load(bodyName), ReservedSpots.For(bodyName));
			System.IO.File.WriteAllBytes(PathFor(bodyName), claims.ToBytes());
			long gathered = timer.ElapsedMilliseconds;
			Texture2D map = LayoutPictures.ClaimsMap(WorldHeightsBaker.Load(bodyName), cells, shore, claims, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			return $"{bodyName}: {Summary(claims, cells)}; gathered in {gathered} ms, mapped in {timer.ElapsedMilliseconds - gathered} ms";
		}

		/// What is claimed, for reading
		public static string Summary(WorldClaims claims, WorldCells cells)
		{
			int rivers = 0;
			int railways = 0;
			int edges = 0;
			foreach (LineClaim line in claims.Lines)
			{
				rivers += line.kind == ClaimKind.River ? 1 : 0;
				railways += WorldCorridors.IsRailway(line.kind) ? 1 : 0;
				edges += line.kind >= ClaimKind.Lane && line.kind <= ClaimKind.Fence ? 1 : 0;
			}
			int crossings = 0;
			foreach (SpotClaim spot in claims.Spots)
			{
				crossings += spot.kind >= ClaimKind.Bridge ? 1 : 0;
			}
			int whole = 0;
			int crossed = 0;
			double claimed = 0;
			for (int c = 0; c < claims.Usable.Length; c++)
			{
				if (claims.WholeCell[c] != ClaimKind.None)
				{
					whole++;
				}
				else if (claims.Usable[c] < 1)
				{
					crossed++;
					if (cells != null && cells.Area != null)
					{
						claimed += cells.Area[c] * (1 - claims.Usable[c]);
					}
				}
			}
			return $"{rivers} river courses or stretches, {railways} railway lines or stretches, {edges:N0} lane and boundary edges, {crossings} crossings and {claims.Spots.Length - crossings} other spots claimed; {whole:N0} whole cells (settlements and lakes); " +
			       $"{crossed:N0} cells partly claimed, {claimed / 10000:F0} ha of them";
		}

		public static WorldClaims Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldClaims.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
