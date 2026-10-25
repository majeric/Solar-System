using System;
using System.Collections.Generic;

namespace World
{
	/// Layer 1, laid before anything else because rivers have to obey the ground. On the ground field: the sea is the
	/// one great body under sea level; every hollow fills until it spills (a priority flood), and a hollow filled deep
	/// enough is a lake; water then runs down the steepest descent of the filled ground, gathering rain by wetness,
	/// and where enough has gathered it is a river, ending in the sea, a lake or a bigger river.
	public static class WaterBuilder
	{
		/// Catchment (m² of wet ground) for a stream to count as a river on the plan
		public const double RiverCatchment = 120000;
		/// How deep a filled hollow must be (m), and how big (m²), to be a lake rather than a damp flat
		public const float LakeDepth = 4f;
		public const double LakeArea = 4000;

		private static readonly int[] Di = { 1, -1, 0, 0, 1, 1, -1, -1 };
		private static readonly int[] Dj = { 0, 0, 1, -1, 1, -1, 1, -1 };

		public static void Build(PlanContext ctx)
		{
			GroundField g = ctx.Ground;
			int w = g.Width, h = g.Height, n = g.Count;
			float[] height = g.Heights;
			byte[] water = new byte[n];

			// The sea: the largest connected body under sea level; smaller ones are inland hollows, filled below
			int[] component = new int[n];
			for (int k = 0; k < n; k++)
			{
				component[k] = -1;
			}

			int best = -1, bestSize = 0, label = 0;
			Stack<int> stack = new Stack<int>();
			for (int k = 0; k < n; k++)
			{
				if (height[k] > 0 || component[k] >= 0)
				{
					continue;
				}

				int size = 0;
				component[k] = label;
				stack.Push(k);
				while (stack.Count > 0)
				{
					int c = stack.Pop();
					size++;
					for (int d = 0; d < 4; d++)
					{
						int m = Neighbour(c, d, w, h);
						if (m >= 0 && height[m] <= 0 && component[m] < 0)
						{
							component[m] = label;
							stack.Push(m);
						}
					}
				}

				if (size > bestSize)
				{
					bestSize = size;
					best = label;
				}

				label++;
			}

			bool[] ocean = new bool[n];
			for (int k = 0; k < n; k++)
			{
				ocean[k] = component[k] == best && best >= 0;
				if (ocean[k])
				{
					water[k] = 1;
				}
			}

			// Priority flood from the sea: each sample is reached from the lowest spill point, and raised to it
			float[] filled = new float[n];
			bool[] done = new bool[n];
			MinHeap heap = new MinHeap();
			for (int k = 0; k < n; k++)
			{
				if (ocean[k])
				{
					filled[k] = Math.Min(0, height[k]);
					done[k] = true;
				}
			}

			for (int k = 0; k < n; k++)
			{
				if (!ocean[k])
				{
					continue;
				}

				for (int d = 0; d < 4; d++)
				{
					int m = Neighbour(k, d, w, h);
					if (m >= 0 && !done[m])
					{
						done[m] = true;
						filled[m] = Math.Max(height[m], 0);
						heap.Push(filled[m], m);
					}
				}
			}

			while (heap.Count > 0)
			{
				int c = heap.Pop(out double _);
				for (int d = 0; d < 8; d++)
				{
					int m = Neighbour(c, d, w, h);
					if (m < 0 || done[m])
					{
						continue;
					}

					done[m] = true;
					filled[m] = Math.Max(height[m], filled[c] + 0.0005f);
					heap.Push(filled[m], m);
				}
			}

			// Lakes: hollows filled deep and wide enough
			bool[] lake = new bool[n];
			int[] lakeOf = new int[n];
			for (int k = 0; k < n; k++)
			{
				lakeOf[k] = -1;
			}

			List<PlanLake> lakes = new List<PlanLake>();
			for (int k = 0; k < n; k++)
			{
				if (ocean[k] || lakeOf[k] != -1 || filled[k] - height[k] < LakeDepth)
				{
					continue;
				}

				List<int> members = new List<int>();
				lakeOf[k] = -2;
				stack.Push(k);
				while (stack.Count > 0)
				{
					int c = stack.Pop();
					members.Add(c);
					for (int d = 0; d < 8; d++)
					{
						int m = Neighbour(c, d, w, h);
						if (m >= 0 && !ocean[m] && lakeOf[m] == -1 && filled[m] - height[m] >= LakeDepth * 0.75f)
						{
							lakeOf[m] = -2;
							stack.Push(m);
						}
					}
				}

				double area = 0;
				Vec3 centre = new Vec3(0, 0, 0);
				foreach (int m in members)
				{
					double a = g.AreaOf(m / w);
					area += a;
					centre += g.Direction(m) * a;
				}

				if (area < LakeArea || g.Ice[k] > 128)
				{
					continue;
				}

				int id = lakes.Count;
				foreach (int m in members)
				{
					lake[m] = true;
					lakeOf[m] = id;
					water[m] = 2;
				}

				Vec3 c0 = centre.Normalised;
				lakes.Add(new PlanLake { id = id, x = (float)c0.X, y = (float)c0.Y, z = (float)c0.Z, area = (float)area });
			}

			// Steepest descent over the filled ground (the flood's epsilon guarantees a lower neighbour)
			int[] down = new int[n];
			for (int k = 0; k < n; k++)
			{
				down[k] = -1;
				if (ocean[k])
				{
					continue;
				}

				int j = k / w;
				double steepest = 0;
				for (int d = 0; d < 8; d++)
				{
					int m = Neighbour(k, d, w, h);
					if (m < 0)
					{
						continue;
					}

					double run = Math.Sqrt(Sq(Di[d] * Math.Max(1, g.StepX(j))) + Sq(Dj[d] * g.StepY));
					double drop = (filled[k] - filled[m]) / run;
					if (drop > steepest)
					{
						steepest = drop;
						down[k] = m;
					}
				}
			}

			// Rain gathers downhill, highest ground first
			float[] flow = new float[n];
			int[] order = new int[n];
			float[] keys = new float[n];
			for (int k = 0; k < n; k++)
			{
				order[k] = k;
				keys[k] = -filled[k];
				double rain = ocean[k] || g.Ice[k] > 128 ? 0 : g.AreaOf(k / w) * (g.Wet[k] / 255.0);
				flow[k] = (float)rain;
			}

			Array.Sort(keys, order);
			foreach (int k in order)
			{
				if (down[k] >= 0)
				{
					flow[down[k]] += flow[k];
				}
			}

			// Rivers: samples with enough catchment, traced from their heads down to where they end
			bool[] river = new bool[n];
			bool[] fed = new bool[n];
			for (int k = 0; k < n; k++)
			{
				river[k] = !ocean[k] && !lake[k] && g.Ice[k] < 128 && flow[k] >= RiverCatchment;
			}

			for (int k = 0; k < n; k++)
			{
				if (river[k] && down[k] >= 0 && river[down[k]])
				{
					fed[down[k]] = true;
				}
			}

			bool[] traced = new bool[n];
			List<PlanRiver> rivers = new List<PlanRiver>();
			for (int k = 0; k < n; k++)
			{
				if (!river[k] || fed[k])
				{
					continue;
				}

				List<float> points = new List<float>();
				List<float> heights = new List<float>();
				string end = "sea";
				int c = k;
				while (true)
				{
					Add(points, heights, g.Direction(c), filled[c]);
					traced[c] = true;
					water[c] = 3;
					int next = down[c];
					if (next < 0)
					{
						end = "sea";
						break;
					}

					if (ocean[next] || lake[next])
					{
						Add(points, heights, g.Direction(next), filled[next]);
						end = ocean[next] ? "sea" : "lake";
						break;
					}

					if (traced[next])
					{
						Add(points, heights, g.Direction(next), filled[next]);
						end = "river";
						break;
					}

					c = next;
				}

				if (points.Count >= 6)
				{
					rivers.Add(new PlanRiver
					{
						id = rivers.Count,
						points = points.ToArray(),
						heights = heights.ToArray(),
						end = end,
						flow = flow[c] / 1e6f,
					});
				}
			}

			ctx.Water = water;
			ctx.Filled = filled;
			ctx.Flow = flow;
			ctx.Plan.rivers = rivers.ToArray();
			ctx.Plan.lakes = lakes.ToArray();

			double riverKm = 0;
			foreach (PlanRiver r in rivers)
			{
				for (int p = 3; p < r.points.Length; p += 3)
				{
					Vec3 a = new Vec3(r.points[p - 3], r.points[p - 2], r.points[p - 1]);
					Vec3 b = new Vec3(r.points[p], r.points[p + 1], r.points[p + 2]);
					riverKm += a.Angle(b) * g.Radius / 1000;
				}
			}

			ctx.Log.Add($"Water: {rivers.Count} rivers ({riverKm:F1} km), {lakes.Count} lakes");
		}

		private static void Add(List<float> points, List<float> heights, Vec3 d, float height)
		{
			points.Add((float)d.X);
			points.Add((float)d.Y);
			points.Add((float)d.Z);
			heights.Add(height);
		}

		private static double Sq(double x) => x * x;

		/// A sample's neighbour in one of eight directions (the first four the plain ones), wrapping east-west; -1 past a pole
		public static int Neighbour(int k, int d, int w, int h)
		{
			int i = k % w + Di[d];
			int j = k / w + Dj[d];
			if (j < 0 || j >= h)
			{
				return -1;
			}

			i = (i + w) % w;
			return j * w + i;
		}
	}
}
