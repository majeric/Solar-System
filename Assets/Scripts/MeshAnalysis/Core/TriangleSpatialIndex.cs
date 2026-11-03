using System;
using System.Collections.Generic;

namespace Heliopause.MeshAnalysis
{
	/// A bounding volume hierarchy over boxes (one per triangle), built top down by splitting each node's boxes at the median
	/// of their centres along the node's longest axis. A BVH rather than a spatial hash because procedural models mix very
	/// large triangles (ground, walls) with very small ones (trim, leaves), and a hash's one cell size suits neither. Built
	/// once, then read by any number of threads
	public sealed class TriangleSpatialIndex
	{
		private const int LeafSize = 4;

		private struct Node
		{
			public Double3 Min, Max;
			/// A leaf's first item in Order and how many; an inner node has Count 0 and its children at Left and Left + 1
			public int Start, Count, Left;
		}

		private readonly Double3[] mins, maxs;
		private readonly int[] order;
		private readonly List<Node> nodes = new List<Node>();

		/// Boxes by item; items with Skip set are left out
		public TriangleSpatialIndex(Double3[] boxMins, Double3[] boxMaxs, bool[] skip)
		{
			mins = boxMins;
			maxs = boxMaxs;
			List<int> kept = new List<int>(boxMins.Length);
			for (int i = 0; i < boxMins.Length; i++)
			{
				if (skip == null || !skip[i])
				{
					kept.Add(i);
				}
			}

			order = kept.ToArray();
			if (order.Length == 0)
			{
				return;
			}

			double[] keys = new double[order.Length];
			nodes.Add(new Node());
			Stack<(int Node, int Start, int Count)> work = new Stack<(int, int, int)>();
			work.Push((0, 0, order.Length));
			while (work.Count > 0)
			{
				(int at, int start, int count) = work.Pop();
				Double3 min = mins[order[start]], max = maxs[order[start]];
				Double3 centreMin = Centre(order[start]), centreMax = centreMin;
				for (int i = start + 1; i < start + count; i++)
				{
					min = Double3.Min(min, mins[order[i]]);
					max = Double3.Max(max, maxs[order[i]]);
					centreMin = Double3.Min(centreMin, Centre(order[i]));
					centreMax = Double3.Max(centreMax, Centre(order[i]));
				}

				Double3 spread = centreMax - centreMin;
				int axis = spread.X >= spread.Y && spread.X >= spread.Z ? 0 : spread.Y >= spread.Z ? 1 : 2;
				if (count <= LeafSize || spread[axis] <= 0)
				{
					nodes[at] = new Node { Min = min, Max = max, Start = start, Count = count };
					continue;
				}

				for (int i = start; i < start + count; i++)
				{
					keys[i] = Centre(order[i])[axis];
				}

				Array.Sort(keys, order, start, count);
				int half = count / 2;
				int left = nodes.Count;
				nodes.Add(new Node());
				nodes.Add(new Node());
				nodes[at] = new Node { Min = min, Max = max, Left = left };
				work.Push((left, start, half));
				work.Push((left + 1, start + half, count - half));
			}
		}

		public int Items => order.Length;

		/// Every item whose box overlaps the given one, added to results
		public void Query(Double3 min, Double3 max, List<int> results, Stack<int> scratch)
		{
			if (nodes.Count == 0)
			{
				return;
			}

			scratch.Clear();
			scratch.Push(0);
			while (scratch.Count > 0)
			{
				Node node = nodes[scratch.Pop()];
				if (!Overlaps(node.Min, node.Max, min, max))
				{
					continue;
				}

				if (node.Count == 0)
				{
					scratch.Push(node.Left);
					scratch.Push(node.Left + 1);
					continue;
				}

				for (int i = node.Start; i < node.Start + node.Count; i++)
				{
					int item = order[i];
					if (Overlaps(mins[item], maxs[item], min, max))
					{
						results.Add(item);
					}
				}
			}
		}

		public static bool Overlaps(Double3 aMin, Double3 aMax, Double3 bMin, Double3 bMax) =>
			aMin.X <= bMax.X && aMax.X >= bMin.X && aMin.Y <= bMax.Y && aMax.Y >= bMin.Y && aMin.Z <= bMax.Z && aMax.Z >= bMin.Z;

		private Double3 Centre(int item) => (mins[item] + maxs[item]) * 0.5;
	}
}
