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

		/// A station within this of the land's mean under its plinth (m) stands on the ground and stays where it is
		private const float OnTheLand = 3;

		/// How far along its line either way a station's line is held level (m): its platform's straight and its turnouts
		private const float LevelStretch = 110;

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

			// A station's whole ground, as the Pad Bridge stands (RailGraphs.Stations, StationSite.Grounds): its plinth and its end
			// slope as far along the line as the bench stands off the land, 25 m out either side (its bench and the far stair), and on its town's side
			// the walk and the forecourt out to 70 m (45 m either side where the town's side can't be told); how far off a
			// river's water it keeps (m: a culvert's Bank Face takes 15 m past the channel, and a river walk runs beside it)
			const float footSide = 25, footTown = 70, footEither = 45, plinthLength = 46, plinthWidth = 17, offRiver = 20, sampleEvery = 6;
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
			// How many of the station's ground's points are wet; how far its plinth would fall, along the line in full and across
			// at half (along is the bad case, a level platform in a cut at one end and on fill at the other); and how far the
			// routed station level stands from the land's mean under its plinth (a bench 15 m over the land is a mound: Majeric,
			// 2026-11-11, "favour stations that stay on the ground")
			(int wet, float fall, float over) Footprint(Vector3 at, Vector3 along)
			{
				Vector3 up = at.normalized, across = Vector3.Cross(up, along);
				float radius = at.magnitude;
				Vector3 On(float u, float v) => (at + along * u + across * v).normalized * radius;
				int cell = cells.CellAt(at), place = settlements.SettlementOf[cell];
				float town = place >= 0 ? World.StationMeasures.TownSide(cells.Seeds[settlements.Places[place].centre], at, across) : 0;
				int station = routes != null ? System.Array.IndexOf(routes.Stations, cell) : -1;
				float level = station >= 0 ? routes.StationLevels[station] : heights.HeightAt(at);
				// The graded slope runs out from the bench as far as the bench stands off the land (StationSite.Graded): a
				// stream past the plinth's end but under its slope was filled over
				float Reach(float u, float v) => StationSite.Graded(Mathf.Abs(level - heights.HeightAt(On(u, v))));
				float ahead = StationSite.HalfLength + Reach(plinthLength, 0), behind = StationSite.HalfLength + Reach(-plinthLength, 0);
				float right = Mathf.Max(footSide, StationSite.Half + Reach(0, plinthWidth)), left = Mathf.Max(footSide, StationSite.Half + Reach(0, -plinthWidth));
				float lowest = -(town < 0 ? Mathf.Max(footTown, left) : town > 0 ? left : Mathf.Max(footEither, left));
				float highest = town > 0 ? Mathf.Max(footTown, right) : town < 0 ? right : Mathf.Max(footEither, right);
				int wet = 0;
				for (float u = -behind; u <= ahead; u += sampleEvery)
				{
					for (float v = lowest; v <= highest; v += sampleEvery)
					{
						wet += Wet(On(u, v)) ? 1 : 0;
					}
				}
				float fall = Mathf.Abs(heights.HeightAt(On(plinthLength, 0)) - heights.HeightAt(On(-plinthLength, 0)))
					+ 0.5f * Mathf.Abs(heights.HeightAt(On(0, plinthWidth)) - heights.HeightAt(On(0, -plinthWidth)));
				float sum = 0;
				int count = 0;
				for (float u = -plinthLength; u <= plinthLength + 0.1f; u += plinthLength / 2)
				{
					for (float v = -plinthWidth; v <= plinthWidth + 0.1f; v += plinthWidth)
					{
						sum += heights.HeightAt(On(u, v));
						count++;
					}
				}
				float over = station >= 0 ? Mathf.Abs(level - sum / count) : 0;
				// A lake whose rim stands over the land within the station's level stretch holds the station up to it
				// (RailAlignment.LeastAtEnd): a station there stands raised, so the rim counts as height off the land
				float land = sum / count, rim = 0;
				for (float u = -LevelStretch; u <= LevelStretch; u += sampleEvery * 2)
				{
					float lake = LakeAt(On(u, 0), out float _);
					if (!float.IsNaN(lake))
					{
						rim = Mathf.Max(rim, lake - land);
					}
				}
				return (wet, fall, over + rim);
			}
			// A station stays at its cell's seed unless its ground there is wet, would fall too far or stands more than
			// OnTheLand off the land. Then it slides along its own line, then tries spots round the seed, within its cell: the
			// driest spot wins, then the one whose fall and height over the land add to least; a dry spot moves only for a much
			// better one
			Vector3 StationSpot(Vector3 at)
			{
				Vector3 along = Along(at);
				(int wet, float fall, float over) best = Footprint(at, along);
				if (best.wet == 0 && best.fall <= SteepSpot && best.over <= OnTheLand)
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
					(int wet, float fall, float over) here = Footprint(tried, along);
					float score = here.fall + here.over, had = best.fall + best.over;
					bool better = here.wet < best.wet || here.wet == best.wet && score < (best.wet > 0 ? had : had * BetterSpot);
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
