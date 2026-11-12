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

		/// How far a station may slide along its line from its cell's seed (m): LayoutRailway.StationReach finds it within this
		private const float LayoutRailwayReach = 60;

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

			// A station's footprint, as the Pad Bridge stands (RailGraphs.Stations): its plinth and its end flights 58 m either
			// way along the line, its forecourt and street flight up to 45 m out on either side (the platform's side is chosen
			// when the railway is built), and how far off a river's water it keeps (m: past its channel's banks)
			const float footLength = 58, footWidth = 45, plinthLength = 46, plinthWidth = 17, offRiver = 12, sampleEvery = 6;
			// The rivers' courses by the block, each point with how near it a station may come
			Dictionary<Vector3Int, List<(Vector3 at, float reach)>> streams = new Dictionary<Vector3Int, List<(Vector3, float)>>();
			if (lakes != null)
			{
				foreach (RiverCourse course in lakes.Rivers)
				{
					for (int i = 0; i < course.points.Length; i++)
					{
						float width = course.widths != null && i < course.widths.Length ? course.widths[i] : 4;
						Vector3Int block = Vector3Int.FloorToInt(course.points[i] / FloorReach);
						if (!streams.TryGetValue(block, out List<(Vector3 at, float reach)> list))
						{
							streams[block] = list = new List<(Vector3, float)>();
						}
						list.Add((course.points[i], width / 2 + offRiver));
					}
				}
			}
			bool Wet(Vector3 point)
			{
				if (heights.HeightAt(point) < seaLevel + 0.5f || lakes != null && !float.IsNaN(lakes.SurfaceAt(point, 0)))
				{
					return true;
				}
				Vector3Int block = Vector3Int.FloorToInt(point / FloorReach);
				for (int x = -1; x <= 1; x++)
				{
					for (int y = -1; y <= 1; y++)
					{
						for (int z = -1; z <= 1; z++)
						{
							if (streams.TryGetValue(block + new Vector3Int(x, y, z), out List<(Vector3 at, float reach)> list) && list.Exists(r => (r.at - point).sqrMagnitude < r.reach * r.reach))
							{
								return true;
							}
						}
					}
				}
				return false;
			}
			// The way the station's line runs: from the station's cell towards the next cell of each route it ends, the two
			// most nearly opposite for a through station (east where no route is known)
			Vector3 Along(Vector3 at)
			{
				int cell = cells.CellAt(at);
				List<Vector3> ways = new List<Vector3>();
				foreach (Route route in routes != null ? routes.Routes : System.Array.Empty<Route>())
				{
					if (route.cells == null || route.cells.Length < 2)
					{
						continue;
					}
					int next = route.cells[0] == cell ? route.cells[1] : route.cells[route.cells.Length - 1] == cell ? route.cells[route.cells.Length - 2] : -1;
					if (next >= 0)
					{
						ways.Add(Vector3.ProjectOnPlane(cells.Seeds[next] - at, at).normalized);
					}
				}
				Vector3 along = ways.Count > 0 ? ways[0] : Vector3.Cross(at.normalized, Vector3.up).normalized;
				float opposite = 1;
				for (int i = 0; i < ways.Count; i++)
				{
					for (int j = i + 1; j < ways.Count; j++)
					{
						if (Vector3.Dot(ways[i], ways[j]) < opposite)
						{
							opposite = Vector3.Dot(ways[i], ways[j]);
							along = (ways[i] - ways[j]).normalized;
						}
					}
				}
				return along;
			}
			// How many of the footprint's points are wet, and how far its plinth would fall: along the line in full, across
			// at half (a fall along the line is the bad case, a level platform in a cut at one end and on fill at the other)
			(int wet, float fall) Footprint(Vector3 at, Vector3 along)
			{
				Vector3 up = at.normalized, across = Vector3.Cross(up, along);
				float radius = at.magnitude;
				Vector3 On(float u, float v) => (at + along * u + across * v).normalized * radius;
				int wet = 0;
				for (float u = -footLength; u <= footLength; u += sampleEvery)
				{
					for (float v = -footWidth; v <= footWidth; v += sampleEvery)
					{
						wet += Wet(On(u, v)) ? 1 : 0;
					}
				}
				float fall = Mathf.Abs(heights.HeightAt(On(plinthLength, 0)) - heights.HeightAt(On(-plinthLength, 0)))
					+ 0.5f * Mathf.Abs(heights.HeightAt(On(0, plinthWidth)) - heights.HeightAt(On(0, -plinthWidth)));
				return (wet, fall);
			}
			// A station stays at its cell's seed unless its footprint there is wet or would fall too far. Then it slides along
			// its own line, then tries spots round the seed, within its cell: the driest spot wins, then the flattest; a dry
			// spot moves only for a much flatter one
			Vector3 StationSpot(Vector3 at)
			{
				Vector3 along = Along(at);
				(int wet, float fall) best = Footprint(at, along);
				if (best.wet == 0 && best.fall <= SteepSpot)
				{
					return at;
				}
				Vector3 spot = at;
				int cell = cells.CellAt(at);
				Vector3 east = Vector3.Cross(at.normalized, Vector3.up).normalized;
				Vector3 north = Vector3.Cross(at.normalized, east);
				List<Vector3> tries = new List<Vector3>();
				for (float slide = 10; slide <= LayoutRailwayReach; slide += 10)
				{
					tries.Add(along * slide);
					tries.Add(-along * slide);
				}
				foreach (float reach in new[] { SpotReach / 2, SpotReach })
				{
					for (int k = 0; k < 8; k++)
					{
						float angle = k * Mathf.PI / 4;
						tries.Add((east * Mathf.Cos(angle) + north * Mathf.Sin(angle)) * reach);
					}
				}
				foreach (Vector3 offset in tries)
				{
					Vector3 tried = (at + offset).normalized * at.magnitude;
					if (cells.CellAt(tried) != cell)
					{
						continue;
					}
					(int wet, float fall) here = Footprint(tried, along);
					bool better = here.wet < best.wet || here.wet == best.wet && here.fall < (best.wet > 0 ? best.fall : best.fall * BetterSpot);
					if (better)
					{
						best = here;
						spot = tried;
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
