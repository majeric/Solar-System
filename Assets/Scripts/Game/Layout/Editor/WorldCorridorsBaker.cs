using UnityEngine;

namespace Layout
{
	/// Shapes a body's rivers and railways into curves and finds their crossings (Assets/Generated/Layout, out of git)
	public static class WorldCorridorsBaker
	{
		/// How far over the ground the track stands at the elevator's base, and how far from Central Station that holds (m):
		/// over the drum's top and past its edge (SpaceElevator's Base Station)
		private const float OverBase = 14, OverBaseReach = 120;

		/// How far from the elevator's axis Central Station stands (m): its line, straight past the station, then clears the
		/// foot of the roof's sloped step (SpaceElevator's Base Station, 60 m) by more than a deck's half width. From the cell's
		/// seed, 61 m out, it ran 56.6 m from the axis: 30 m of rails under the step, and a car standing in it
		private const float BaseClear = 72;

		/// How far over a lake's surface the track stands, and how far from its water that holds (m): a line whose bed lay
		/// under the surface beside a lake would be cut below the water
		private const float OverLake = 2, LakeReach = 40;

		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Corridors.bytes";

		/// Shape and save; returns a line for the log
		public static string ShapeAndSave(string bodyName, CorridorSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldRivers rivers = WorldRiversBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			if (cells == null || rivers == null || settlements == null)
			{
				return "Make every layer up to the railways first";
			}
			// The rivers' courses traced on the height grid (through the lakes) when they have been found; else cell to cell
			WorldLakes lakes = WorldLakesBaker.Load(bodyName);
			// The track is fitted to the ground it really crosses, not the cells' means; over the sea or a lake, to the water;
			// and over the space elevator's base at the capital, whose drum stands round Central Station
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			float seaLevel = WorldShoreBaker.Load(bodyName).Settings.SeaLevel;
			WorldRoutes routes = WorldRoutesBaker.Load(bodyName);
			Vector3 capital = default;
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				capital = settlements.Places[s].kind == SettlementKind.Capital ? cells.Seeds[routes.Stations[s]] : capital;
			}
			float RailLake(Vector3 at) => lakes != null ? lakes.SurfaceAt(at, LakeReach) + OverLake : float.NaN;
			float RailGround(Vector3 at)
			{
				float water = RailLake(at);
				float ground = Mathf.Max(heights.HeightAt(at), seaLevel, float.IsNaN(water) ? seaLevel : water);
				return ground + ((at - capital).sqrMagnitude < OverBaseReach * OverBaseReach ? OverBase : 0);
			}

			Vector3 axis = WorldSettlementsBaker.CapitalDirection(bodyName, LayoutSettingsAssets.For(bodyName).settlements).normalized * capital.magnitude;
			Vector3 ClearOfBase(Vector3 at)
			{
				Vector3 away = Vector3.ProjectOnPlane(at - axis, axis.normalized);
				return axis != Vector3.zero && away.sqrMagnitude < BaseClear * BaseClear ? (axis + away.normalized * BaseClear).normalized * at.magnitude : at;
			}

			WorldCorridors corridors = WorldCorridors.Shape(cells, rivers, routes, settlements, settings, lakes?.Rivers, RailGround, RailLake, ClearOfBase);
			System.IO.File.WriteAllBytes(PathFor(bodyName), corridors.ToBytes());
			return $"{bodyName}: {Summary(corridors)}; shaped in {timer.ElapsedMilliseconds} ms";
		}

		/// The curves and crossings, for reading
		public static string Summary(WorldCorridors corridors)
		{
			int rivers = 0;
			int railways = 0;
			int tight = 0;
			foreach (Corridor corridor in corridors.Corridors)
			{
				if (corridor.kind == ClaimKind.River)
				{
					rivers++;
					continue;
				}
				railways++;
				float allowed = corridor.kind == ClaimKind.MainLine ? corridors.Settings.MainRadius : corridors.Settings.BranchRadius;
				tight += WorldCorridors.TightestCurve(corridor.points) < allowed * 0.99f ? 1 : 0;
			}
			int[] counts = corridors.Counts();
			string held = tight > 0 ? $"; {tight} stretches keep a curve tighter than their kind allows, over the limit" : "; every railway's curves within its kind's radius";
			return $"{rivers} river courses and {railways} railway stretches shaped; {counts[0]} bridges, {counts[1]} grade crossings, {counts[2]} confluences, {counts[3]} junctions, {counts[5]} turnouts, {counts[4]} springs{held}";
		}

		public static WorldCorridors Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldCorridors.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
