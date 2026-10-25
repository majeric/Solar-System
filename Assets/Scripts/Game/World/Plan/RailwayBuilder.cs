using System;
using System.Collections.Generic;

namespace World
{
	/// Layer 7: the railway. Cities are joined first (the cheapest tree between them), then each town to the
	/// nearest part of the network, then villages on branches where a branch is worth it. Routes run over the cells
	/// on gentle ground and along valleys; a climb too steep goes through a tunnel, water is crossed on bridges, and
	/// the sea in glass-walled undersea tunnels. Each step is marked by what it is, from a grade-limited profile of
	/// the line against the ground. Every settlement on the network has a station.
	public static class RailwayBuilder
	{
		/// The line's steepest grade, for the profile that decides cuttings, tunnels and viaducts
		public const double MaxGrade = 0.05;
		/// Ground this far above the line (m) is tunnelled; this far below it, bridged on a viaduct
		public const double TunnelDepth = 22, ViaductHeight = 26;
		/// A village's branch is built only if it costs less than this (m of easy line)
		public const double BranchLimit = 3500;

		public static void Build(PlanContext ctx)
		{
			PlanCell[] cells = ctx.Cells;
			PlanSettlement[] settlements = ctx.Plan.settlements;
			List<PlanRail> rails = new List<PlanRail>();
			bool[] network = new bool[cells.Length];

			// Cities: the cheapest tree over every pair's route
			List<PlanSettlement> cities = new List<PlanSettlement>();
			foreach (PlanSettlement s in settlements)
			{
				if (s.Kind == SettlementKind.City)
				{
					cities.Add(s);
				}
			}

			int[][] prevs = new int[cities.Count][];
			double[][] dists = new double[cities.Count][];
			for (int a = 0; a < cities.Count; a++)
			{
				dists[a] = Dijkstra(ctx, new[] { Hub(cities[a]) }, out prevs[a]);
			}

			List<(double Cost, int A, int B)> pairs = new List<(double, int, int)>();
			for (int a = 0; a < cities.Count; a++)
			{
				for (int b = a + 1; b < cities.Count; b++)
				{
					pairs.Add((dists[a][Hub(cities[b])], a, b));
				}
			}

			pairs.Sort((x, y) => x.Cost.CompareTo(y.Cost));
			int[] group = new int[cities.Count];
			for (int a = 0; a < group.Length; a++)
			{
				group[a] = a;
			}

			foreach ((double cost, int a, int b) in pairs)
			{
				if (double.IsInfinity(cost) || Find(group, a) == Find(group, b))
				{
					continue;
				}

				group[Find(group, a)] = Find(group, b);
				List<int> path = Path(prevs[a], Hub(cities[b]));
				rails.Add(Line(ctx, path, "main", cities[a].id, cities[b].id, rails.Count));
				Mark(network, path);
			}

			foreach (PlanSettlement c in cities)
			{
				network[Hub(c)] = true;
			}

			// Towns, then villages and stations on branches: each joins the nearest part of the network
			Join(ctx, rails, network, SettlementKind.Town, "line", double.MaxValue);
			Join(ctx, rails, network, SettlementKind.Village, "branch", BranchLimit);
			Join(ctx, rails, network, SettlementKind.ResearchStation, "branch", BranchLimit * 0.7);

			// Stations: every settlement the network reaches, at the cell where the line meets it
			int stations = 0;
			foreach (PlanSettlement s in settlements)
			{
				foreach (int c in s.cells)
				{
					if (network[c])
					{
						s.station = c;
						break;
					}
				}

				if (s.station >= 0)
				{
					s.stationName = s.elevator ? "Central Station" : s.name + (s.Kind == SettlementKind.ResearchStation ? " Halt" : " Station");
					stations++;
				}
			}

			ctx.Plan.rails = rails.ToArray();
			double[] metres = new double[4];
			int[] runs = new int[4];
			const string Kinds = "SBTU";
			foreach (PlanRail r in rails)
			{
				for (int i = 0; i < r.kinds.Length; i++)
				{
					int k = Kinds.IndexOf(r.kinds[i]);
					metres[k] += ctx.Metres(r.cells[i], r.cells[i + 1]);
					if (i == 0 || r.kinds[i - 1] != r.kinds[i])
					{
						runs[k]++;
					}
				}
			}

			int unconnected = settlements.Length - stations;
			ctx.Log.Add($"Railways: {rails.Count} lines, {(metres[0] + metres[1] + metres[2] + metres[3]) / 1000:F1} km " +
			            $"(surface {metres[0] / 1000:F1}, bridges {runs[1]} / {metres[1] / 1000:F1} km, mountain tunnels {runs[2]} / " +
			            $"{metres[2] / 1000:F1} km, undersea glass tunnels {runs[3]} / {metres[3] / 1000:F1} km), {stations} stations, " +
			            $"{unconnected} places off the railway");
		}

		private static int Hub(PlanSettlement s) => s.cells[0];

		private static int Find(int[] group, int a)
		{
			while (group[a] != a)
			{
				a = group[a] = group[group[a]];
			}

			return a;
		}

		private static void Mark(bool[] network, List<int> path)
		{
			foreach (int c in path)
			{
				network[c] = true;
			}
		}

		/// Joins every settlement of a kind to the network, the cheapest first, re-reckoning after each since the
		/// network grows
		private static void Join(PlanContext ctx, List<PlanRail> rails, bool[] network, SettlementKind kind, string grade, double limit)
		{
			List<PlanSettlement> waiting = new List<PlanSettlement>();
			foreach (PlanSettlement s in ctx.Plan.settlements)
			{
				if (s.Kind == kind)
				{
					waiting.Add(s);
				}
			}

			while (waiting.Count > 0)
			{
				List<int> sources = new List<int>();
				for (int c = 0; c < network.Length; c++)
				{
					if (network[c])
					{
						sources.Add(c);
					}
				}

				double[] dist = Dijkstra(ctx, sources.ToArray(), out int[] prev);
				int best = -1, bestCell = -1;
				double bestCost = double.MaxValue;
				for (int w = 0; w < waiting.Count; w++)
				{
					foreach (int c in waiting[w].cells)
					{
						if (dist[c] < bestCost)
						{
							bestCost = dist[c];
							best = w;
							bestCell = c;
						}
					}
				}

				if (best < 0 || bestCost > limit)
				{
					return;
				}

				PlanSettlement s = waiting[best];
				waiting.RemoveAt(best);
				if (bestCost <= 0)
				{
					continue;
				}

				List<int> path = Path(prev, bestCell);
				path.Reverse();
				rails.Add(Line(ctx, path, grade, s.id, -1, rails.Count));
				Mark(network, path);
			}
		}

		/// What one step of line costs: easy ground at its length, a climb more, a tunnel or a bridge a set
		/// multiple, the sea most of all
		private static double Step(PlanContext ctx, int a, int b)
		{
			PlanCell from = ctx.Cells[a], to = ctx.Cells[b];
			double d = ctx.Metres(a, b);
			if (from.sea || to.sea)
			{
				return d * 9;
			}

			if (to.lake)
			{
				return d * 3;
			}

			double grade = Math.Abs(to.height - from.height) / d;
			double surface = d * (1 + Math.Max(0, grade - 0.02) * 90 + to.slope / 40) + (to.river > 0 ? d * 0.4 : 0);
			double cost = Math.Min(surface, d * 4.5);
			if ((Biome)to.biome == Biome.Ice)
			{
				cost *= 2.5;
			}

			return cost;
		}

		private static double[] Dijkstra(PlanContext ctx, int[] sources, out int[] prev)
		{
			int n = ctx.Cells.Length;
			double[] dist = new double[n];
			prev = new int[n];
			for (int i = 0; i < n; i++)
			{
				dist[i] = double.PositiveInfinity;
				prev[i] = -1;
			}

			MinHeap heap = new MinHeap();
			foreach (int s in sources)
			{
				dist[s] = 0;
				heap.Push(0, s);
			}

			while (heap.Count > 0)
			{
				int c = heap.Pop(out double d);
				if (d > dist[c])
				{
					continue;
				}

				foreach (int m in ctx.Cells[c].neighbours)
				{
					double nd = d + Step(ctx, c, m);
					if (nd < dist[m])
					{
						dist[m] = nd;
						prev[m] = c;
						heap.Push(nd, m);
					}
				}
			}

			return dist;
		}

		/// The cells from the source to a target, source first
		private static List<int> Path(int[] prev, int target)
		{
			List<int> path = new List<int>();
			for (int c = target; c >= 0; c = prev[c])
			{
				path.Add(c);
			}

			path.Reverse();
			return path;
		}

		/// A line over a path of cells, each step marked surface, bridge, tunnel or undersea from a profile that
		/// keeps to the railway's grade
		private static PlanRail Line(PlanContext ctx, List<int> path, string grade, int from, int to, int id)
		{
			PlanCell[] cells = ctx.Cells;
			int n = path.Count;
			double[] ground = new double[n];
			double[] profile = new double[n];
			for (int i = 0; i < n; i++)
			{
				ground[i] = cells[path[i]].sea ? 0 : cells[path[i]].height;
			}

			for (int i = 0; i < n; i++)
			{
				double sum = 0;
				int count = 0;
				for (int k = Math.Max(0, i - 2); k <= Math.Min(n - 1, i + 2); k++)
				{
					sum += ground[k];
					count++;
				}

				profile[i] = sum / count;
			}

			profile[0] = ground[0];
			profile[n - 1] = ground[n - 1];
			for (int pass = 0; pass < 2; pass++)
			{
				for (int i = 1; i < n; i++)
				{
					double rise = MaxGrade * ctx.Metres(path[i - 1], path[i]);
					profile[i] = Math.Max(profile[i - 1] - rise, Math.Min(profile[i - 1] + rise, profile[i]));
				}

				for (int i = n - 2; i >= 0; i--)
				{
					double rise = MaxGrade * ctx.Metres(path[i + 1], path[i]);
					profile[i] = Math.Max(profile[i + 1] - rise, Math.Min(profile[i + 1] + rise, profile[i]));
				}
			}

			char[] kinds = new char[Math.Max(0, n - 1)];
			double length = 0;
			for (int i = 0; i < n - 1; i++)
			{
				PlanCell a = cells[path[i]], b = cells[path[i + 1]];
				length += ctx.Metres(path[i], path[i + 1]);
				double above = (ground[i] + ground[i + 1]) / 2 - (profile[i] + profile[i + 1]) / 2;
				if (a.sea || b.sea)
				{
					kinds[i] = 'U';
				}
				else if (a.lake || b.lake || b.river > 0 && a.river == 0 || above < -ViaductHeight)
				{
					kinds[i] = 'B';
				}
				else if (above > TunnelDepth)
				{
					kinds[i] = 'T';
				}
				else
				{
					kinds[i] = 'S';
				}
			}

			return new PlanRail
			{
				id = id,
				grade = grade,
				from = from,
				to = to,
				cells = path.ToArray(),
				kinds = new string(kinds),
				length = (float)length,
			};
		}
	}
}
