using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// Curves and crossings over Humble Abode: railways still run station to station and stay near the cells they were
	/// routed through, their curves gentler than the raw cell-to-cell path's, rivers keep their length, and every bridge
	/// stands on both a river and a railway. Needs every layer up to the railways made
	public class WorldCorridorsTests
	{
		private static WorldCells cells;
		private static WorldRivers rivers;
		private static WorldRoutes routes;
		private static WorldSettlements settlements;
		private static WorldCorridors corridors;

		private static void Load()
		{
			if (corridors != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			rivers = WorldRiversBaker.Load("Humble Abode");
			routes = WorldRoutesBaker.Load("Humble Abode");
			settlements = WorldSettlementsBaker.Load("Humble Abode");
			corridors = WorldCorridors.Shape(cells, rivers, routes, settlements, CorridorSettings.Default);
		}

		private static float DistanceToLine(Vector3 point, Vector3[] line)
		{
			float nearest = float.PositiveInfinity;
			for (int s = 0; s < line.Length - 1; s++)
			{
				Vector3 a = line[s];
				Vector3 ab = line[s + 1] - a;
				float along = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
				nearest = Mathf.Min(nearest, Vector3.Distance(a + ab * along, point));
			}
			return nearest;
		}

		/// The merged network still serves every route: each route's cells lie on a railway stretch (within the stray
		/// limit, and the spacing a curve cutting a corner can add), and every station is a stretch's end
		[Test]
		public void RailwaysKeepToTheirRoutes()
		{
			Load();
			System.Collections.Generic.List<Corridor> railways = new System.Collections.Generic.List<Corridor>();
			foreach (Corridor corridor in corridors.Corridors)
			{
				if (WorldCorridors.IsRailway(corridor.kind))
				{
					railways.Add(corridor);
					Assert.AreEqual(corridor.points.Length, corridor.track.Length, "the track's height carried along");
				}
			}
			foreach (Route route in routes.Routes)
			{
				foreach (int c in route.cells)
				{
					float nearest = float.PositiveInfinity;
					foreach (Corridor railway in railways)
					{
						nearest = Mathf.Min(nearest, DistanceToLine(cells.Seeds[c], railway.points));
					}
					// Within the stray limit, the spacing and the push that keeps it off a river, and half as much again as a
					// radius: a line takes up its node's direction and cuts its path's corners by about that
					Assert.LessOrEqual(nearest, CorridorSettings.Default.MaxStray + CorridorSettings.Default.Spacing + 20 + 1.5f * CorridorSettings.Default.MainRadius, $"line {route.from}-{route.to}, cell {c} is served");
				}
				foreach (int station in new[] { route.cells[0], route.cells[route.cells.Length - 1] })
				{
					bool ends = false;
					foreach (Corridor railway in railways)
					{
						// A station on a river stands beside it, moved off its cell's seed by up to the clearance
						ends |= Vector3.Distance(railway.points[0], cells.Seeds[station]) < 30 || Vector3.Distance(railway.points[railway.points.Length - 1], cells.Seeds[station]) < 30;
					}
					Assert.IsTrue(ends, $"station at cell {station} ends a stretch");
				}
			}
		}

		/// Lines sharing cells share a corridor, so railways cross each other only rarely, out where they truly cross
		[Test]
		public void SharedStretchesDoNotWeave()
		{
			Load();
			int[] counts = corridors.Counts();
			Assert.Less(counts[(int)NodeKind.GradeCrossing], 15, "grade crossings");
		}

		/// Smoothing makes far more of each railway meet its kind's radius than the raw path through the cell centres,
		/// which turns sharply at every centre: measured as the share of points along the line whose curve is gentle enough
		[Test]
		public void CurvesAreGentlerThanTheRawPath()
		{
			Load();
			double smoothShare = 0;
			int lines = 0;
			foreach (Corridor corridor in corridors.Corridors)
			{
				if (!WorldCorridors.IsRailway(corridor.kind) || corridor.points.Length < 3)
				{
					continue;
				}
				float allowed = corridor.kind == ClaimKind.MainLine ? CorridorSettings.Default.MainRadius : CorridorSettings.Default.BranchRadius;
				smoothShare += Share(corridor.points, allowed);
				lines++;
			}
			double rawShare = 0;
			int raw = 0;
			foreach (Route route in routes.Routes)
			{
				if (route.cells.Length < 3)
				{
					continue;
				}
				float allowed = route.main ? CorridorSettings.Default.MainRadius : CorridorSettings.Default.BranchRadius;
				rawShare += Share(Resampled(System.Array.ConvertAll(route.cells, c => cells.Seeds[c]), CorridorSettings.Default.Spacing), allowed);
				raw++;
			}
			Assert.Greater(smoothShare / lines, 0.9, "share of each stretch within its radius, smoothed");
			Assert.Greater(smoothShare / lines, rawShare / raw, "smoothed against raw");
		}

		private static float Share(Vector3[] points, float allowed)
		{
			int gentle = 0;
			for (int i = 1; i < points.Length - 1; i++)
			{
				gentle += WorldCorridors.CurveRadius(points[i - 1], points[i], points[i + 1]) >= allowed * 0.99f ? 1 : 0;
			}
			return gentle / (float)Mathf.Max(1, points.Length - 2);
		}

		private static Vector3[] Resampled(Vector3[] path, float spacing)
		{
			System.Collections.Generic.List<Vector3> points = new System.Collections.Generic.List<Vector3>();
			for (int i = 0; i < path.Length - 1; i++)
			{
				int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(path[i], path[i + 1]) / spacing));
				for (int k = 0; k < steps; k++)
				{
					points.Add(Vector3.Lerp(path[i], path[i + 1], k / (float)steps));
				}
			}
			points.Add(path[path.Length - 1]);
			return points.ToArray();
		}

		/// The rivers keep their length through the rounding, near enough
		[Test]
		public void RiversKeepTheirLength()
		{
			Load();
			double stretches = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (rivers.IsRiver(c))
				{
					stretches += Vector3.Distance(cells.Seeds[c], cells.Seeds[rivers.Downstream[c]]);
				}
			}
			double courses = 0;
			foreach (Corridor corridor in corridors.Corridors)
			{
				if (corridor.kind == ClaimKind.River)
				{
					for (int i = 0; i < corridor.points.Length - 1; i++)
					{
						courses += Vector3.Distance(corridor.points[i], corridor.points[i + 1]);
					}
				}
			}
			Assert.AreEqual(1, courses / stretches, 0.2, "the courses' length against the stretches'");
		}

		/// Every bridge stands on a river and a railway, and there are bridges
		[Test]
		public void BridgesStandOnBoth()
		{
			Load();
			int bridges = 0;
			foreach (Node node in corridors.Nodes)
			{
				if (node.kind != NodeKind.Bridge)
				{
					continue;
				}
				bridges++;
				Corridor a = corridors.Corridors[node.first];
				Corridor b = corridors.Corridors[node.second];
				Assert.AreNotEqual(WorldCorridors.IsRailway(a.kind), WorldCorridors.IsRailway(b.kind), "a railway and a river");
				Assert.Less(DistanceToLine(node.centre, a.points), 1, "on the first");
				Assert.Less(DistanceToLine(node.centre, b.points), 1, "on the second");
			}
			Assert.Greater(bridges, 0);
		}

		/// Railways keep clear of rivers (both widths and the clearance) except at the bridges where they truly cross:
		/// all but a few points (0.16% on Humble Abode, 2026-10-25: beside crossings that moved as the lines were pushed;
		/// it was 2% before the lines were kept off)
		[Test]
		public void RailwaysKeepOffRivers()
		{
			Load();
			int checkedPoints = 0;
			int tooClose = 0;
			foreach (Corridor railway in corridors.Corridors)
			{
				if (!WorldCorridors.IsRailway(railway.kind))
				{
					continue;
				}
				for (int i = 0; i < railway.points.Length; i += 3)
				{
					Vector3 p = railway.points[i];
					bool atBridge = false;
					foreach (Node node in corridors.Nodes)
					{
						atBridge |= node.kind == NodeKind.Bridge && Vector3.Distance(node.centre, p) < node.radius + 40;
					}
					if (atBridge)
					{
						continue;
					}
					bool close = false;
					foreach (Corridor river in corridors.Corridors)
					{
						if (river.kind != ClaimKind.River || (river.points[river.points.Length / 2] - p).sqrMagnitude > 4e6f && (river.points[0] - p).sqrMagnitude > 4e6f)
						{
							continue;
						}
						for (int j = 0; j < river.points.Length - 1 && !close; j++)
						{
							float needed = river.widths[j] / 2 + railway.widths[i] / 2 + CorridorSettings.Default.RiverClearance;
							Vector3 a = river.points[j];
							Vector3 ab = river.points[j + 1] - a;
							float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
							close = Vector3.Distance(a + ab * t, p) < needed - 0.5f;
						}
					}
					tooClose += close ? 1 : 0;
					checkedPoints++;
				}
			}
			Assert.Greater(checkedPoints, 1000);
			Assert.Less(tooClose, checkedPoints * 0.005f, $"{tooClose} of {checkedPoints} railway points on a river's ground");
		}

		[Test]
		public void CorridorsRoundTripThroughBytes()
		{
			Load();
			WorldCorridors copy = WorldCorridors.FromBytes(corridors.ToBytes());
			Assert.AreEqual(corridors.Corridors.Length, copy.Corridors.Length);
			Assert.AreEqual(corridors.Corridors[0].points, copy.Corridors[0].points);
			Assert.AreEqual(corridors.Nodes.Length, copy.Nodes.Length);
		}
	}
}
