using System.Collections.Generic;
using Heliopause.GeometryNodes;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The picker's work, asked of what LayoutEdges lays out (docs/world-tiles.md, step 2): every lane ends at a socket, a
	/// patch, a crossing or a lone node of its own; sockets match to the millimetre; nothing stands on a tile; the ground
	/// under one is its plane. Needs the cell plans made with the tiles on
	public class TileWorldTests
	{
		private const string Body = "Humble Abode";

		/// A socket and a strip's end may lie this far apart, and two strips' ends that join (m). The plans hold single
		/// floats 6 km from the planet's middle, half a millimetre a step, so a few millimetres is the most they can say
		private const float SocketOff = 0.005f, Joint = 0.02f;

		/// A strip's end stands this near a patch or a crossing's end, or a lone node (m)
		private const float Near = 2, Lone = 6;

		/// How far short of a crossing that can't be made a way may stop (m)
		private const float Refused = 40;

		/// No lane bends tighter than this (m)
		private const float TightestBend = 15;

		private class Strip
		{
			public string what;
			public Vector3 left0, middle0, right0, left1, middle1, right1;
			public Vector3[] line;
		}

		private static List<CellTile> tiles;
		private static List<Strip> strips;
		private static List<Vector3> joints;
		private static List<CellPlan> plans;
		private static WorldCells cells;
		private static float radius;

		private static void Load()
		{
			if (tiles != null)
			{
				return;
			}
			string pack = CellPackBaker.PathFor(Body);
			if (!System.IO.File.Exists(pack))
			{
				Assert.Ignore("the cell plans aren't made");
			}
			tiles = new List<CellTile>();
			strips = new List<Strip>();
			joints = new List<Vector3>();
			plans = new List<CellPlan>();
			cells = WorldCellsBaker.Load(Body);
			using CellPack.Reader reader = new CellPack.Reader(pack);
			for (int c = 0; c < reader.Count; c++)
			{
				LayoutEdges.Prepared prepared = LayoutEdges.Prepare(reader, c);
				CellPlan plan = prepared.plan;
				plans.Add(plan);
				radius = plan.seed.magnitude;
				tiles.AddRange(plan.tiles.FindAll(t => t.own));
				foreach (CellJunction junction in plan.junctions)
				{
					foreach (Vector2 point in junction.points)
					{
						joints.Add(plan.ToWorld(point));
					}
				}
				List<Vector3> d = prepared.directions;
				foreach ((string _, LaneCrossing _, int from, int count, float _, float _) in prepared.crossings)
				{
					joints.Add(d[from] * radius);
					joints.Add(d[from + count - 1] * radius);
				}
				foreach (Vector3 deadEnd in prepared.deadEnds)
				{
					joints.Add(deadEnd.normalized * radius);
				}
				List<(string what, EdgeKind kind, int from, int count, float length)> pieces = prepared.pieces;
				for (int p = 0; p + 2 < pieces.Count; p++)
				{
					(string what, EdgeKind kind, int from, int n, float _) = pieces[p];
					if (kind != EdgeKind.Lane || !what.StartsWith("Lane "))
					{
						continue;
					}
					int mid = pieces[p + 1].from, last = pieces[p + 2].from;
					strips.Add(new Strip
					{
						line = d.GetRange(mid, n).ConvertAll(v => v * radius).ToArray(), what = $"{what} of cell {c}", left0 = d[from] * radius, middle0 = d[mid] * radius, right0 = d[last] * radius, left1 = d[from + n - 1] * radius, middle1 = d[mid + n - 1] * radius,
						right1 = d[last + n - 1] * radius,
					});
				}
			}
			if (tiles.Count == 0)
			{
				Assert.Ignore("no tiles in the plans: the layout settings' Join tiles are off");
			}
		}

		private static IEnumerable<(Vector3 socket, Vector3 across, CellTile tile, int side)> Sockets()
		{
			foreach (CellTile tile in tiles)
			{
				TileDefinition kind = TileKit.All[tile.kind];
				Vector3 up = tile.at.normalized;
				for (int side = 0; side < TileShape.Sides; side++)
				{
					if (kind.Sockets[side] == null || kind.Sockets[side].Kind != SocketKind.Lane)
					{
						continue;
					}
					Vector3 facing = Quaternion.AngleAxis(side * 45, up) * tile.forward;
					yield return ((tile.at + facing * kind.Shape.Apothem).normalized * radius, Vector3.Cross(up, facing).normalized, tile, side);
				}
			}
		}

		private static void Report(List<string> bad, string what) => Assert.IsEmpty(bad, $"{bad.Count} {what}, e.g. {string.Join("; ", bad.GetRange(0, Mathf.Min(6, bad.Count)))}");

		[Test]
		public void SocketsMatchToTheMillimetre()
		{
			Load();
			int count = 0;
			float worst = 0;
			List<string> bad = new List<string>();
			foreach ((Vector3 socket, Vector3 across, CellTile tile, int side) in Sockets())
			{
				float best = float.MaxValue;
				string how = "no strip";
				foreach (Strip strip in strips)
				{
					foreach ((Vector3 left, Vector3 middle, Vector3 right) in new[] { (strip.left0, strip.middle0, strip.right0), (strip.left1, strip.middle1, strip.right1) })
					{
						if ((middle - socket).sqrMagnitude > 1)
						{
							continue;
						}
						Vector3 edge = across * Socket.Lane.HalfWay;
						float oneWay = Mathf.Max((left - socket - edge).magnitude, (right - socket + edge).magnitude);
						float otherWay = Mathf.Max((right - socket - edge).magnitude, (left - socket + edge).magnitude);
						float apart = Mathf.Max((middle - socket).magnitude, Mathf.Min(oneWay, otherWay));
						if (apart < best)
						{
							best = apart;
							how = $"middle {(middle - socket).magnitude:F4}, along {Vector3.Dot(middle - socket, Vector3.Cross(across, socket.normalized)):F4}, across {Vector3.Dot(middle - socket, across):F4}, up {Vector3.Dot(middle - socket, socket.normalized):F4}, edges {Mathf.Min(oneWay, otherWay):F4}, {(strip.left0 == left ? "start" : "end")} of {strip.what}";
						}
					}
				}
				count++;
				worst = Mathf.Max(worst, best);
				if (best > SocketOff)
				{
					bad.Add($"{TileKit.All[tile.kind].Name} side {side} at {socket}: {best:F4} m ({how})");
				}
			}
			Debug.Log($"Tile sockets: {count} checked, {bad.Count} off, the worst {worst:F4} m");
			Report(bad, "sockets off");
		}

		[Test]
		public void EveryWayEndsAtASocketOrAJoin()
		{
			Load();
			List<Vector3> sockets = new List<Vector3>();
			foreach ((Vector3 socket, Vector3 _, CellTile _, int _) in Sockets())
			{
				sockets.Add(socket);
			}
			Dictionary<Vector3Int, int> ends = new Dictionary<Vector3Int, int>();
			void Mark(Vector3 end)
			{
				Vector3Int key = Vector3Int.RoundToInt(end * 20);
				ends[key] = ends.TryGetValue(key, out int n) ? n + 1 : 1;
			}
			foreach (Strip strip in strips)
			{
				Mark(strip.middle0);
				Mark(strip.middle1);
			}
			List<string> bad = new List<string>();
			int province = LayoutSettingsAssets.For(Body).tiles.Province;
			List<Vector3> crossings = new List<Vector3>();
			foreach (CellPlan plan in plans)
			{
				crossings.AddRange(plan.crossings.ConvertAll(c => plan.ToWorld(c.centre)));
			}
			foreach (Strip strip in strips)
			{
				foreach (Vector3 end in new[] { strip.middle0, strip.middle1 })
				{
					// (other provinces keep today's joins)
					if (plans[cells.CellAt(end)].region != province)
					{
						continue;
					}
					bool met = ends[Vector3Int.RoundToInt(end * 20)] > 1 || sockets.Exists(s => (s - end).sqrMagnitude < Joint * Joint) || joints.Exists(j => (j - end).sqrMagnitude < Near * Near)
						|| crossings.Exists(c => (c - end).sqrMagnitude < Refused * Refused);
					if (!met && LoneNode(end) > Lone)
					{
						bad.Add($"{strip.what} at {end}, {LoneNode(end):F1} m from a node");
					}
				}
			}
			Report(bad, "ways end at nothing");
		}

		/// How far a point lies from the nearest node of its cell (a way may stop at a lone node of its own, where no tile fits)
		private static float LoneNode(Vector3 point)
		{
			CellPlan plan = plans[cells.CellAt(point)];
			float nearest = float.MaxValue;
			for (int k = 0; k < plan.corners.Length; k++)
			{
				nearest = Mathf.Min(nearest, (plan.ToWorld(plan.NodeAt(k)) - point).magnitude);
			}
			return nearest;
		}

		[Test]
		public void NothingStandsOnATile()
		{
			Load();
			List<string> bad = new List<string>();
			foreach (CellPlan plan in plans)
			{
				foreach (CellTile tile in plan.tiles)
				{
					string name = TileKit.All[tile.kind].Name;
					float footprint = TileKit.All[tile.kind].Shape.Radius;
					Vector2 middle = CellPlan.ToLocal(plan.seed, tile.at);
					foreach (CellFeature feature in plan.features)
					{
						if ((feature.at - middle).magnitude < footprint)
						{
							bad.Add($"a {feature.kind} on a {name} in cell {plan.cell}");
						}
					}
					foreach (CellPlot plot in plan.plots)
					{
						if (WorldStreets.Inside(plot.corners, middle))
						{
							bad.Add($"a plot on a {name} in cell {plan.cell}");
						}
					}
					for (int k = 0; k < plan.corners.Length; k++)
					{
						EdgeSide side = plan.sides[k];
						if (side == null || side.kind == EdgeKind.None || !LaneSides.BorderLine(plan, k, out Vector2 start, out Vector2 end))
						{
							continue;
						}
						foreach (Vector2 run in side.runs)
						{
							for (float t = run.x; t <= run.y; t += 0.5f / Mathf.Max(1, (end - start).magnitude))
							{
								if ((Vector2.Lerp(start, end, t) - middle).magnitude < footprint)
								{
									bad.Add($"a {side.kind} across a {name} in cell {plan.cell}");
									break;
								}
							}
						}
					}
				}
			}
			for (int i = 0; i < tiles.Count; i++)
			{
				for (int j = i + 1; j < tiles.Count; j++)
				{
					if ((tiles[i].at - tiles[j].at).magnitude < TileKit.All[tiles[i].kind].Shape.Apothem + TileKit.All[tiles[j].kind].Shape.Apothem)
					{
						bad.Add($"{TileKit.All[tiles[i].kind].Name} on {TileKit.All[tiles[j].kind].Name} at {tiles[i].at}");
					}
				}
			}
			Report(bad, "things on tiles");
		}

		/// A way mustn't look wiggly: the tightest a lane bends anywhere, its ease onto a socket included
		[Test]
		public void NoLaneKinksOntoASocket()
		{
			Load();
			List<string> bad = new List<string>();
			float tightest = float.MaxValue;
			foreach (Strip strip in strips)
			{
				for (int i = 2; i + 2 < strip.line.Length; i++)
				{
					Vector3 a = strip.line[i - 2], b = strip.line[i], c = strip.line[i + 2];
					float turn = Vector3.Angle(b - a, c - b) * Mathf.Deg2Rad;
					float bend = turn < 1e-3f ? float.MaxValue : ((b - a).magnitude + (c - b).magnitude) / 2 / turn;
					tightest = Mathf.Min(tightest, bend);
					if (bend < TightestBend)
					{
						bad.Add($"{strip.what} bends at {bend:F1} m at {b}");
						break;
					}
				}
			}
			Debug.Log($"Tile lanes: {strips.Count} strips, the tightest bend {tightest:F1} m");
			Report(bad, "lanes kinked");
		}

		/// The graphs the world draws are saved assets that only Create Tile Graphs makes (not gn-examples): without them
		/// every tile silently draws nothing while the tests of the kit, built in memory, still pass
		[Test]
		public void EveryTileTheWorldDrawsHasItsSavedGraph()
		{
			foreach (TileDefinition tile in TileKit.All)
			{
				string path = $"Assets/GeometryNodes/World/Tiles/{tile.Name}{TileKit.WorldSuffix}.asset";
				global::GeometryNodes.GeometryGraph graph = UnityEditor.AssetDatabase.LoadAssetAtPath<global::GeometryNodes.GeometryGraph>(path);
				Assert.IsNotNull(graph, $"{path} is missing: Tools > Geometry Nodes > Create Tile Graphs");
				global::GeometryNodes.GraphResult result = graph.Evaluate(null);
				Assert.IsTrue(result.Ok, $"{path}: {string.Join("; ", result.Errors)}");
				global::GeometryNodes.GeometryOutput output = global::GeometryNodes.GeometryOutput.From(result, realiseInstances: false);
				Assert.Greater(output.Meshes.Count + output.Parts.Count, 0, $"{path} draws nothing");
			}
		}

		[Test]
		public void AFullHoldWinsOverABlendReachingIt()
		{
			Vector3 at = Vector3.up * 6000, beside = at + Vector3.right * 25;
			List<WaySeat> seats = new List<WaySeat>
			{
				new WaySeat { a = beside, b = beside, half = 2, sides = 40, levelA = 8, levelB = 8, endA = 40, endB = 40, firm = true, flatOn = beside },
				new WaySeat { a = at, b = at, half = 10, sides = 40, levelA = 5, levelB = 5, endA = 40, endB = 40, firm = true, flatOn = at },
			};
			Assert.AreEqual(5, WaySeats.Apply(at, 0, 0, seats), 0.001f);
		}

		[Test]
		public void ATilesBlendGivesWayToAnotherEdit()
		{
			Vector3 at = Vector3.up * 6000, along = at + Vector3.right * 22;
			List<WaySeat> seats = new List<WaySeat> { new WaySeat { a = at, b = at, half = 10, sides = 24, levelA = 5, levelB = 5, endA = 24, endB = 24, firm = true, flatOn = at } };
			Assert.Greater(WaySeats.Apply(along, 0, 0, seats), 1, "open ground blends");
			Assert.AreEqual(-2, WaySeats.Apply(along, -2, 0, seats), 0.05f, "a channel stays");
			Assert.AreEqual(5, WaySeats.Apply(at, -2, 0, seats), 0.01f, "the tile's own ground stays level");
		}

		[Test]
		public void TheGroundUnderATileIsItsPlane()
		{
			Load();
			List<WaySeat>[] byCell = WaySeatsBaker.Load(Body).ByCell(cells);
			WorldHeights heights = WorldHeightsBaker.Load(Body);
			List<string> bad = new List<string>();
			foreach (CellTile tile in tiles)
			{
				TileDefinition kind = TileKit.All[tile.kind];
				if (kind.Channel != null)
				{
					continue;
				}
				foreach (int side in new[] { 0, 2, 4, 6 })
				{
					Vector3 facing = Quaternion.AngleAxis(side * 45, tile.at.normalized) * tile.forward;
					Vector3 point = (tile.at + facing * kind.Shape.Apothem).normalized * radius;
					float rise = (point - tile.at).sqrMagnitude / (2 * radius);
					float ground = WaySeats.Apply(point, heights.HeightAt(point), heights.HeightAt(point), byCell[cells.CellAt(point)] ?? new List<WaySeat>());
					if (Mathf.Abs(ground - (tile.level + rise)) > 0.005f)
					{
						string near = string.Join(", ", (byCell[cells.CellAt(point)] ?? new List<WaySeat>()).FindAll(s => Vector3.Distance(s.a, tile.at) < 60).ConvertAll(s => $"[{(s.a - tile.at).magnitude:F1}m {s.levelA - tile.level:F2}/{s.levelB - tile.level:F2} half {s.half:F1} sides {s.sides:F1} firm {s.firm}]"));
						bad.Add($"{kind.Name} at {tile.at} side {side}: {ground - tile.level - rise:F3} m off; seats {near}");
					}
				}
			}
			Report(bad, "off their plane");
		}
	}
}
