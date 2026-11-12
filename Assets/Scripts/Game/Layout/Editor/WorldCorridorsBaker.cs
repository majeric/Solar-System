using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Shapes a body's rivers and railways into curves and finds their crossings (Assets/Generated/Layout, out of git)
	public static class WorldCorridorsBaker
	{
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
			WorldCorridors corridors = Shape(bodyName, settings);
			if (corridors == null)
			{
				return "Make every layer up to the railways first";
			}
			System.IO.File.WriteAllBytes(PathFor(bodyName), corridors.ToBytes());
			return $"{bodyName}: {Summary(corridors)}{corridors.LakeNotes}; {RailAlignment.LastTurnouts}; shaped in {timer.ElapsedMilliseconds} ms";
		}

		/// Shapes the curves and crossings from the saved layers and writes nothing: for ShapeAndSave, and for trying a change
		/// to the layer before baking it (MeetingsReport.DryRunRailway). Null where a layer it needs is missing
		public static WorldCorridors Shape(string bodyName, CorridorSettings settings)
		{
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldRivers rivers = WorldRiversBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			if (cells == null || rivers == null || settlements == null)
			{
				return null;
			}
			// The rivers' courses traced on the height grid (through the lakes) when they have been found; else cell to cell
			WorldLakes lakes = WorldLakesBaker.Load(bodyName);
			// The track is fitted to the ground it really crosses, not the cells' means; over the sea or a lake, to the water
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			float seaLevel = WorldShoreBaker.Load(bodyName).Settings.SeaLevel;
			WorldRoutes routes = WorldRoutesBaker.Load(bodyName);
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
			float RailGround(Vector3 at)
			{
				float lake = LakeAt(at, out float nearest);
				return Mathf.Max(heights.HeightAt(at), seaLevel, nearest < InWater ? lake : seaLevel);
			}

			// How much a station's footprint would fall: the plinth's 92 m along the line in full, its 34 m across at half (a
			// fall along the line is the bad case, a level platform standing in a cut at one end and on fill at the other),
			// averaged over four ways the line could run; a spot by the water counted out
			float Fall(Vector3 at)
			{
				const float halfLength = 46, halfWidth = 17;
				if (lakes != null && !float.IsNaN(lakes.SurfaceAt(at, SpotOffWater)))
				{
					return float.PositiveInfinity;
				}
				Vector3 east = Vector3.Cross(at.normalized, Vector3.up).normalized;
				Vector3 north = Vector3.Cross(at.normalized, east);
				float Height(Vector3 offset) => heights.HeightAt((at + offset).normalized * at.magnitude);
				float sum = 0;
				for (int k = 0; k < 4; k++)
				{
					float angle = k * Mathf.PI / 4;
					Vector3 along = east * Mathf.Cos(angle) + north * Mathf.Sin(angle);
					Vector3 across = Vector3.Cross(at.normalized, along);
					sum += Mathf.Abs(Height(along * halfLength) - Height(-along * halfLength)) + 0.5f * Mathf.Abs(Height(across * halfWidth) - Height(-across * halfWidth));
				}
				return sum / 4;
			}
			// A station stays at its cell's seed unless its footprint there would fall too far or be wet, and then takes the
			// best spot near it
			Vector3 StationSpot(Vector3 at)
			{
				float best = Fall(at);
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
						float relief = cells.CellAt(tried) == cell ? Fall(tried) : float.PositiveInfinity;
						if (relief < needed)
						{
							needed = relief;
							spot = tried;
						}
					}
				}
				return spot;
			}

			return WorldCorridors.Shape(cells, rivers, routes, settlements, settings, lakes?.Rivers, RailGround, RailLake, StationSpot, RailBare,
				LayoutSettingsAssets.For(bodyName).groundEdits.ChannelDepth);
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
