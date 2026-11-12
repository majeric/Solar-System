using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// Measures where a river's water fails to make one closed whole with its bed (Majeric, 2026-11-12: "Rivers need to be
	/// manifold with their beds"), from the baked plans and the ground as the game edits it (LayoutGround: channels, railways,
	/// pads, terraces and the ways' seats), without play. The drawn ground is the fine ground's 2 m triangles, so the
	/// ground under each probe is read off a lattice that size in the cell's frame (its corners' edited heights, between
	/// them in a line), as the player sees it rather than as the edit says. Counted along every station of every run:
	/// an edge left in the air (ground under the water's edge lower than the water), the bed standing through the water at
	/// its middle, water carrying on past a dry rise over lower ground beyond, a way (lane, street, path, tile, its seat)
	/// under the water other than at a crossing or ford, and at the runs' ends: a step between one cell's water and the
	/// next's, an end open over a lower bed, and confluences where two rivers' sheets overlap. Read only.
	/// Heliopause &gt; World &gt; Check Rivers Against Their Beds, or RiverSeamCheck.Run(body, cells, fitted) from an eval
	public static class RiverSeamCheck
	{
		/// The fine ground's triangles' size (m), and how far off the water the ground may stand before it counts (m)
		private const float Lattice = 2.1f, Tolerance = 0.03f;

		/// Points across the water at each station, edge to edge
		private const int Across = 20;

		[MenuItem("Heliopause/World/Check Rivers Against Their Beds")]
		private static void Menu() => Debug.Log(Run("Humble Abode", null, false) + "\n" + Run("Humble Abode", null, true) + "\n" + Run("Fair Weather", null, true));

		private class Tally
		{
			public int stations, runs;
			public readonly Dictionary<string, int> count = new Dictionary<string, int>();
			public readonly Dictionary<string, Dictionary<int, float>> worst = new Dictionary<string, Dictionary<int, float>>();

			/// Where each was found, when only a few cells are looked at
			public List<string> notes;

			public void Add(string kind, int cell, float amount, string where = "")
			{
				notes?.Add($"{kind} in {cell} at {where}: {amount:0.00} m");
				count[kind] = (count.TryGetValue(kind, out int n) ? n : 0) + 1;
				if (!worst.TryGetValue(kind, out Dictionary<int, float> cells))
				{
					worst[kind] = cells = new Dictionary<int, float>();
				}
				cells[cell] = Mathf.Max(cells.TryGetValue(cell, out float was) ? was : 0, amount);
			}
		}

		/// The edited ground at a lattice in one cell's frame, its corners asked in batches
		private class LatticeGround
		{
			private readonly CellPlan plan;
			private readonly System.Func<Vector3[], float[]> edited;
			private readonly Dictionary<long, float> known = new Dictionary<long, float>();
			private readonly HashSet<long> wanted = new HashSet<long>();
			private static readonly Vector2 E1 = new Vector2(Lattice, 0), E2 = new Vector2(Lattice / 2, Lattice * 0.8660254f);

			public LatticeGround(CellPlan plan, System.Func<Vector3[], float[]> edited)
			{
				this.plan = plan;
				this.edited = edited;
			}

			private static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

			private Vector2 Corner(long key) => E1 * (int)(key >> 32) + E2 * (int)(uint)(key & 0xffffffff);

			/// The lattice triangle a point lies in: its three corners and its weights
			private static void Triangle(Vector2 q, out long a, out long b, out long c, out Vector3 weights)
			{
				float v = q.y / E2.y;
				float u = (q.x - v * E2.x) / E1.x;
				int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
				float fu = u - i, fv = v - j;
				if (fu + fv <= 1)
				{
					a = Key(i, j);
					b = Key(i + 1, j);
					c = Key(i, j + 1);
					weights = new Vector3(1 - fu - fv, fu, fv);
				}
				else
				{
					a = Key(i + 1, j + 1);
					b = Key(i, j + 1);
					c = Key(i + 1, j);
					weights = new Vector3(fu + fv - 1, 1 - fu, 1 - fv);
				}
			}

			public void Want(Vector3 point)
			{
				Triangle(plan.ToLocal(point), out long a, out long b, out long c, out Vector3 _);
				foreach (long key in new[] { a, b, c })
				{
					if (!known.ContainsKey(key))
					{
						wanted.Add(key);
					}
				}
			}

			public void Resolve()
			{
				if (wanted.Count == 0)
				{
					return;
				}
				long[] keys = new long[wanted.Count];
				wanted.CopyTo(keys);
				Vector3[] points = new Vector3[keys.Length];
				for (int i = 0; i < keys.Length; i++)
				{
					points[i] = plan.ToWorld(Corner(keys[i]));
				}
				float[] heights = edited(points);
				for (int i = 0; i < keys.Length; i++)
				{
					known[keys[i]] = heights[i];
				}
				wanted.Clear();
			}

			public float At(Vector3 point)
			{
				Triangle(plan.ToLocal(point), out long a, out long b, out long c, out Vector3 w);
				return known[a] * w.x + known[b] * w.y + known[c] * w.z;
			}
		}

		/// A run's end, for matching it with the next cell's start
		private struct End
		{
			public int cell;
			public bool first;
			public Vector3 at, leftEdge, rightEdge;
			public float level, mouth, beyond;
			public bool rises;
		}

		public static string Run(string body, int[] only = null, bool fitted = true, int worstShown = 6)
		{
			WorldHeights heights = WorldHeightsBaker.Load(body);
			LayoutGround ground = LayoutGround.Read(body, 1);
			if (heights == null || ground == null || !System.IO.File.Exists(CellPackBaker.PathFor(body)))
			{
				return $"{body}: not baked";
			}
			string lakesPath = GameAssets.Data($"Assets/Generated/Layout/{body} Lakes.bytes");
			WorldLakes lakes = System.IO.File.Exists(lakesPath) ? WorldLakes.FromBytes(System.IO.File.ReadAllBytes(lakesPath)) : null;
			ISurface surface = LayoutSurfaces.For(body);
			float[] Edited(Vector3[] points)
			{
				float[] h = new float[points.Length];
				for (int i = 0; i < points.Length; i++)
				{
					h[i] = 1 + heights.HeightAt(points[i]);
				}
				ground.Edit(points, h);
				for (int i = 0; i < h.Length; i++)
				{
					h[i] -= 1;
				}
				return h;
			}
			Tally tally = new Tally { notes = only != null ? new List<string>() : null };
			List<End> ends = new List<End>();
			List<(int cell, Vector3 at)> confluences = new List<(int, Vector3)>();
			bool was = LayoutRivers.FitToGround;
			LayoutRivers.FitToGround = fitted;
			using CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(body), surface);
			try
			{
				IEnumerable<int> cells = only != null ? WithNeighbours(reader, only) : Every(reader.Count);
				Dictionary<int, List<Vector3>> laidWays = new Dictionary<int, List<Vector3>>();
				foreach (int c in cells)
				{
					CellPlan plan = reader.Read(c);
					if (!plan.pieces.Exists(p => p.kind == ClaimKind.River))
					{
						continue;
					}
					foreach (CellSpot spot in plan.spots)
					{
						if (spot.kind == ClaimKind.Confluence && WorldStreets.Inside(plan.corners, spot.centre))
						{
							confluences.Add((c, plan.ToWorld(spot.centre)));
						}
					}
					List<LayoutRivers.WaterSection[]> runs = LayoutRivers.Sections(plan, fitted ? Edited : (System.Func<Vector3[], float[]>)null, lakes);
					if (runs.Count == 0)
					{
						continue;
					}
					LatticeGround drawn = new LatticeGround(plan, Edited);
					List<Vector3> wayPoints = new List<Vector3>(WaysOf(reader, c, laidWays));
					foreach (int n in plan.neighbours)
					{
						if (n >= 0)
						{
							wayPoints.AddRange(WaysOf(reader, n, laidWays));
						}
					}
					foreach (LayoutRivers.WaterSection[] run in runs)
					{
						for (int i = 0; i < run.Length; i++)
						{
							foreach (Vector3 p in Samples(run[i]))
							{
								drawn.Want(p);
							}
						}
						drawn.Want(Beyond(run, true));
						drawn.Want(Beyond(run, false));
					}
					drawn.Resolve();
					foreach (LayoutRivers.WaterSection[] run in runs)
					{
						tally.runs++;
						for (int i = 0; i < run.Length; i++)
						{
							Station(plan, c, run[i], drawn, wayPoints, tally);
						}
						for (int e = 0; e < 2; e++)
						{
							bool first = e == 0;
							LayoutRivers.WaterSection s = run[first ? 0 : run.Length - 1];
							ends.Add(new End
							{
								cell = c, first = first, at = s.at, leftEdge = s.at + s.across * s.left, rightEdge = s.at - s.across * s.right, level = s.level, mouth = s.mouth,
								rises = s.rises, beyond = drawn.At(Beyond(run, first)) - s.level,
							});
						}
					}
				}
			}
			finally
			{
				LayoutRivers.FitToGround = was;
			}

			// The runs' ends: each matched with another cell's at the same place, else what it ends at
			Dictionary<Vector3Int, List<int>> byPlace = new Dictionary<Vector3Int, List<int>>();
			for (int i = 0; i < ends.Count; i++)
			{
				Vector3Int key = Vector3Int.RoundToInt(ends[i].at * 20);
				(byPlace.TryGetValue(key, out List<int> list) ? list : byPlace[key] = new List<int>()).Add(i);
			}
			for (int i = 0; i < ends.Count; i++)
			{
				End end = ends[i];
				int match = -1;
				Vector3Int key = Vector3Int.RoundToInt(end.at * 20);
				for (int x = -1; x <= 1 && match < 0; x++)
				{
					for (int y = -1; y <= 1 && match < 0; y++)
					{
						for (int z = -1; z <= 1 && match < 0; z++)
						{
							if (byPlace.TryGetValue(key + new Vector3Int(x, y, z), out List<int> list))
							{
								foreach (int k in list)
								{
									if (k != i && ends[k].cell != end.cell && ends[k].first != end.first && (ends[k].at - end.at).magnitude < 0.05f)
									{
										match = k;
									}
								}
							}
						}
					}
				}
				if (match >= 0)
				{
					if (end.first)
					{
						continue;
					}
					End next = ends[match];
					float step = Mathf.Abs(next.level - end.level);
					float edges = Mathf.Max((next.leftEdge - end.leftEdge).magnitude, (next.rightEdge - end.rightEdge).magnitude);
					tally.Add("seams", end.cell, 0);
					if (step > 0.01f)
					{
						tally.Add("seam: step in level", end.cell, step);
					}
					if (edges > 0.05f)
					{
						tally.Add("seam: edges apart", end.cell, edges);
					}
					continue;
				}
				string kind = end.mouth > 0.98f ? "sea" : confluences.Exists(f => (f.at - end.at).magnitude < 4) ? "confluence" :
					lakes != null && !float.IsNaN(lakes.SurfaceAt(end.at, 22)) ? "lake" : end.rises ? "spring" : "other";
				tally.Add($"end at {kind}", end.cell, 0);
				if (end.beyond < -Tolerance && (kind == "spring" || kind == "other"))
				{
					tally.Add($"end at {kind}: open over a lower bed", end.cell, -end.beyond, $"({end.at.x:0}, {end.at.y:0}, {end.at.z:0})");
				}
			}
			foreach ((int cell, Vector3 _) in confluences)
			{
				tally.Add("confluence: two sheets overlap", cell, 0);
			}

			System.Text.StringBuilder text = new System.Text.StringBuilder();
			text.Append($"{body}{(fitted ? ", water fitted to the ground" : ", water as laid before")}: {tally.runs} runs, {tally.stations} stations");
			List<string> kinds = new List<string>(tally.count.Keys);
			kinds.Sort();
			foreach (string kind in kinds)
			{
				List<KeyValuePair<int, float>> cells = new List<KeyValuePair<int, float>>(tally.worst[kind]);
				cells.Sort((a, b) => b.Value.CompareTo(a.Value));
				string shown = string.Join(" ", cells.GetRange(0, Mathf.Min(worstShown, cells.Count)).ConvertAll(p => p.Value > 0 ? $"{p.Key} ({p.Value:0.00} m)" : $"{p.Key}"));
				text.Append($"\n  {kind}: {tally.count[kind]} in {cells.Count} cells; worst {shown}");
			}
			if (tally.notes != null)
			{
				text.Append("\n" + string.Join("\n", tally.notes));
			}
			return text.ToString();
		}

		private static IEnumerable<int> Every(int count)
		{
			for (int c = 0; c < count; c++)
			{
				yield return c;
			}
		}

		/// A station's points across its water, right edge to left
		private static IEnumerable<Vector3> Samples(LayoutRivers.WaterSection s)
		{
			for (int k = 0; k <= Across; k++)
			{
				yield return s.at + s.across * Mathf.Lerp(-s.right, s.left, k / (float)Across);
			}
		}

		/// A metre past a run's end, down its middle
		private static Vector3 Beyond(LayoutRivers.WaterSection[] run, bool first)
		{
			Vector3 end = first ? run[0].at : run[run.Length - 1].at;
			Vector3 before = first ? run[1].at : run[run.Length - 2].at;
			return end + (end - before).normalized;
		}

		private static void Station(CellPlan plan, int cell, LayoutRivers.WaterSection s, LatticeGround drawn, List<Vector3> ways, Tally tally)
		{
			tally.stations++;
			Vector2 here = plan.ToLocal(s.at);
			string where = $"({here.x:0.0}, {here.y:0.0}) level {s.level:0.00} bed {s.bed:0.00} edges {s.left:0.0}/{s.right:0.0}";
			// (a mouth thins into the sea, and a stretch held to a lake's level is cut where the lake's own water takes over: in play only)
			if (s.mouth > 0 || s.left + s.right < 0.01f || s.held)
			{
				return;
			}
			float[] g = new float[Across + 1];
			int k = 0;
			foreach (Vector3 p in Samples(s))
			{
				g[k++] = drawn.At(p);
			}
			float level = s.level;
			float air = Mathf.Max(level - g[0], level - g[Across]);
			if (air > Tolerance)
			{
				tally.Add("edge in the air", cell, air, $"{where} ground {g[0]:0.00}/{g[Across]:0.00}");
			}
			int middle = Mathf.Clamp(Mathf.RoundToInt(s.right / (s.left + s.right) * Across), 0, Across);
			if (g[middle] > level + Buried)
			{
				tally.Add("buried under an embankment or deck", cell, g[middle] - level, where);
				return;
			}
			if (g[middle] > level + Tolerance)
			{
				tally.Add("bed through the water at its middle", cell, g[middle] - level, where);
			}
			// Outward from the middle each way: once the ground has risen over the water, water further out lies over lower
			// ground behind a dry rise
			for (int sign = -1; sign <= 1; sign += 2)
			{
				bool risen = false;
				float past = 0;
				for (int j = middle; j >= 0 && j <= Across; j += sign)
				{
					risen |= g[j] > level + Tolerance;
					if (risen)
					{
						past = Mathf.Max(past, level - g[j]);
					}
				}
				if (past > Tolerance)
				{
					tally.Add("water past a dry rise", cell, past, where);
				}
			}
			// A way under the water (not at a crossing or a ford, where it is meant to be)
			float under = 0;
			k = 0;
			foreach (Vector3 p in Samples(s))
			{
				// (on the banks: a way over the channel itself crosses it, on a bridge or a ford, whichever cell plans the crossing)
				float x = Mathf.Lerp(-s.right, s.left, k / (float)Across);
				float depth = level - g[k++];
				if (depth > Tolerance && Mathf.Abs(x) > s.channelHalf && OnWay(plan, p, ways))
				{
					under = Mathf.Max(under, depth);
				}
			}
			if (under > 0)
			{
				tally.Add("way under the water", cell, under, $"{where} across [{string.Join(" ", System.Array.ConvertAll(g, h => (h - level).ToString("0.0")))}]");
			}
		}

		/// The ground over the water's middle this far or more is a railway's bank or a seat over a culvert, whose own faces close it (m)
		private const float Buried = 1.5f;

		/// A way's laid lines this near a point put it on the way (m)
		private const float OnWayWithin = 1;

		/// The cells to look at and those next to them, so each run's ends meet the next cell's
		private static IEnumerable<int> WithNeighbours(CellPack.Reader reader, int[] only)
		{
			SortedSet<int> all = new SortedSet<int>(only);
			foreach (int c in only)
			{
				foreach (int n in reader.Read(c).neighbours)
				{
					if (n >= 0)
					{
						all.Add(n);
					}
				}
			}
			return all;
		}

		/// The points along every lane, street, path and verge a cell lays, as LayoutEdges lays them (the bed's KeepBedOffWays reads the same)
		private static List<Vector3> WaysOf(CellPack.Reader reader, int cell, Dictionary<int, List<Vector3>> laid)
		{
			if (laid.TryGetValue(cell, out List<Vector3> found))
			{
				return found;
			}
			found = new List<Vector3>();
			LayoutEdges.Prepared prepared = LayoutEdges.Prepare(reader, cell);
			float radius = prepared.plan.seed.magnitude;
			foreach ((string what, EdgeKind kind, int from, int count, float _) in prepared.pieces)
			{
				if (kind == EdgeKind.Lane && what != "" && !what.Contains("unction"))
				{
					for (int i = 0; i < count; i++)
					{
						found.Add(prepared.directions[from + i] * radius);
					}
				}
			}
			laid[cell] = found;
			return found;
		}

		private static bool OnWay(CellPlan plan, Vector3 point, List<Vector3> ways)
		{
			Vector2 local = plan.ToLocal(point);
			if (!ways.Exists(w => (w - point).sqrMagnitude < OnWayWithin * OnWayWithin))
			{
				return false;
			}
			foreach (CellCrossing crossing in plan.crossings)
			{
				if ((crossing.centre - local).magnitude < crossing.span / 2 + 4)
				{
					return false;
				}
			}
			foreach (CellTile tile in plan.tiles)
			{
				if (tile.depth > 0 && (tile.at - point).magnitude < tile.clear + 2)
				{
					return false;
				}
			}
			return true;
		}
	}
}
