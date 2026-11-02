using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Shapes a body's rivers and railways into curves and finds their crossings (Assets/Generated/Layout, out of git)
	public static class WorldCorridorsBaker
	{
		/// How far over the ground the track stands at the elevator's base, and how far from Central Station that holds (m):
		/// over the drum's top and past its edge (SpaceElevator's Base Station)
		private const float OverBase = 14, OverBaseReach = 120;

		/// How far Central Station may move from that height (m): the elevator's base was built round it, 186.8 m at the last
		/// look, and a climb on a line out of it lifted it 15 m with no rule broken
		private const float CentralOff = 6;

		/// How far from the elevator's axis Central Station stands (m): its line, straight past the station, then clears the
		/// foot of the roof's sloped step (SpaceElevator's Base Station, 60 m) by more than a deck's half width. From the cell's
		/// seed, 61 m out, it ran 56.6 m from the axis: 30 m of rails under the step, and a car standing in it
		private const float BaseClear = 72;

		/// How far over a lake's surface a line in its water stands, and how near its water it counts as in it (m: the height
		/// grid's corners lie 18 m apart). Out to LakeReach a cutting's bed stays over that too, or it would be cut below the
		/// water; past that the least height falls a metre for a metre out, as a cutting's face rises, so a face can't reach
		/// through the rim; FloorReach is as far as anything looks
		private const float OverLake = 2, InWater = 14, LakeReach = 40, FloorReach = 100;

		/// A station's cell is steep enough for its spot to matter past this much change in the ground, 100 m out on average
		/// (m); how far from the cell's seed a station may stand (m: LayoutRailway.StationReach finds it from the seed); how
		/// much better a spot must be to be worth moving to; and how near water a platform shouldn't stand (m)
		private const float SteepSpot = 12, SpotReach = 45, BetterSpot = 0.8f, SpotOffWater = 30;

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
			// The lakes' water, by the block, for the least height a cutting's bed may stand at, and how near the water it is
			Dictionary<Vector3Int, List<(Vector3 at, float surface)>> water = Water(lakes);
			float LakeAt(Vector3 at, out float nearest)
			{
				nearest = float.PositiveInfinity;
				float least = float.NaN;
				Vector3Int block = Vector3Int.FloorToInt(at / FloorReach);
				for (int x = -1; x <= 1; x++)
				{
					for (int y = -1; y <= 1; y++)
					{
						for (int z = -1; z <= 1; z++)
						{
							if (!water.TryGetValue(block + new Vector3Int(x, y, z), out List<(Vector3 at, float surface)> list))
							{
								continue;
							}
							foreach ((Vector3 point, float surface) in list)
							{
								float d = Vector3.Distance(point, at);
								nearest = Mathf.Min(nearest, d);
								if (d < FloorReach && !(least >= surface + OverLake - Mathf.Max(0, d - LakeReach)))
								{
									least = surface + OverLake - Mathf.Max(0, d - LakeReach);
								}
							}
						}
					}
				}
				return least;
			}
			float RailLake(Vector3 at) => LakeAt(at, out float _);
			float RailBare(Vector3 at) => heights.HeightAt(at);
			float RailMostOff(Vector3 at) => (at - capital).sqrMagnitude < OverBaseReach * OverBaseReach ? CentralOff : RailAlignment.MostOffGround;
			float RailGround(Vector3 at)
			{
				float lake = LakeAt(at, out float nearest);
				float ground = Mathf.Max(heights.HeightAt(at), seaLevel, nearest < InWater ? lake : seaLevel);
				return ground + ((at - capital).sqrMagnitude < OverBaseReach * OverBaseReach ? OverBase : 0);
			}

			Vector3 axis = WorldSettlementsBaker.CapitalDirection(bodyName, LayoutSettingsAssets.For(bodyName).settlements).normalized * capital.magnitude;
			Vector3 ClearOfBase(Vector3 at)
			{
				Vector3 away = Vector3.ProjectOnPlane(at - axis, axis.normalized);
				return axis != Vector3.zero && away.sqrMagnitude < BaseClear * BaseClear ? (axis + away.normalized * BaseClear).normalized * at.magnitude : at;
			}

			// How much the ground changes 100 m out from a spot, on average, and a spot by the water counted out
			float Relief(Vector3 at)
			{
				if (lakes != null && !float.IsNaN(lakes.SurfaceAt(at, SpotOffWater)))
				{
					return float.PositiveInfinity;
				}
				Vector3 east = Vector3.Cross(at.normalized, Vector3.up).normalized;
				Vector3 north = Vector3.Cross(at.normalized, east);
				float here = heights.HeightAt(at);
				float sum = 0;
				for (int k = 0; k < 8; k++)
				{
					float angle = k * Mathf.PI / 4;
					Vector3 out100 = at + (east * Mathf.Cos(angle) + north * Mathf.Sin(angle)) * 100;
					sum += Mathf.Abs(heights.HeightAt(out100.normalized * at.magnitude) - here);
				}
				return sum / 8;
			}
			// A station stays at its cell's seed unless the ground there is steep or wet, and then takes the best spot near it
			Vector3 StationSpot(Vector3 at)
			{
				if ((at - capital).sqrMagnitude < OverBaseReach * OverBaseReach)
				{
					return ClearOfBase(at);
				}
				float best = Relief(at);
				if (best <= SteepSpot)
				{
					return at;
				}
				float needed = best * BetterSpot;
				Vector3 spot = at;
				int cell = cells.CellAt(at);
				Vector3 east = Vector3.Cross(at.normalized, Vector3.up).normalized;
				Vector3 north = Vector3.Cross(at.normalized, east);
				foreach (float reach in new[] { SpotReach / 2, SpotReach })
				{
					for (int k = 0; k < 8; k++)
					{
						float angle = k * Mathf.PI / 4;
						Vector3 tried = (at + (east * Mathf.Cos(angle) + north * Mathf.Sin(angle)) * reach).normalized * at.magnitude;
						float relief = cells.CellAt(tried) == cell ? Relief(tried) : float.PositiveInfinity;
						if (relief < needed)
						{
							needed = relief;
							spot = tried;
						}
					}
				}
				return spot;
			}

			WorldCorridors corridors = WorldCorridors.Shape(cells, rivers, routes, settlements, settings, lakes?.Rivers, RailGround, RailLake, StationSpot, RailBare, RailMostOff);
			System.IO.File.WriteAllBytes(PathFor(bodyName), corridors.ToBytes());
			// The routes' levels came from the cells' means; the track was fitted since, and it's the track a station stands on
			KeepStationLevels(routes, cells, corridors);
			System.IO.File.WriteAllBytes(WorldRoutesBaker.PathFor(bodyName), routes.ToBytes());
			return $"{bodyName}: {Summary(corridors)}{corridors.LakeNotes}; shaped in {timer.ElapsedMilliseconds} ms";
		}

		/// The lakes' wet points by block, for what looks further than WorldLakes.SurfaceAt does
		private static Dictionary<Vector3Int, List<(Vector3 at, float surface)>> Water(WorldLakes lakes)
		{
			Dictionary<Vector3Int, List<(Vector3 at, float surface)>> blocks =
				new Dictionary<Vector3Int, List<(Vector3 at, float surface)>>();
			foreach (Lake lake in lakes != null ? lakes.Lakes : new Lake[0])
			{
				for (int i = 0; i < lake.points.Length; i++)
				{
					if (lake.ground[i] >= lake.surface)
					{
						continue;
					}
					Vector3Int block = Vector3Int.FloorToInt(lake.points[i] / FloorReach);
					if (!blocks.TryGetValue(block, out List<(Vector3 at, float surface)> list))
					{
						blocks[block] = list = new List<(Vector3 at, float surface)>();
					}
					list.Add((lake.points[i], lake.surface));
				}
			}
			return blocks;
		}

		/// Each station's level from the track at its meeting: the station nearest each line's end that is one
		private static void KeepStationLevels(WorldRoutes routes, WorldCells cells, WorldCorridors corridors)
		{
			foreach (Corridor line in corridors.Corridors)
			{
				if (!WorldCorridors.IsRailway(line.kind) || line.track == null)
				{
					continue;
				}
				int n = line.points.Length;
				foreach ((bool station, int i) in new[] { (line.startStation, 0), (line.endStation, n - 1) })
				{
					int nearest = -1;
					float best = float.PositiveInfinity;
					for (int s = 0; station && s < routes.Stations.Length; s++)
					{
						float d = routes.Stations[s] >= 0 ? (cells.Seeds[routes.Stations[s]] - line.points[i]).sqrMagnitude : float.PositiveInfinity;
						if (d < best)
						{
							best = d;
							nearest = s;
						}
					}
					if (nearest >= 0)
					{
						routes.StationLevels[nearest] = line.track[i];
					}
				}
			}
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
