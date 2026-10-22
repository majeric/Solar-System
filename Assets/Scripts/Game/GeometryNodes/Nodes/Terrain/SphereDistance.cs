using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// How far every cell of a cube-sphere grid lies from the nearest marked cell, over the whole sphere rather than one
	/// face at a time. A step off a face's edge is taken as a direction and looked up again (CubeSphereGrid), so a shore
	/// on the far side of a seam is as near as one on this side: that matters for Humble Abode's distance to the sea
	/// (CoastMap), which runs over kilometres, where the woodland edge band's per-face chamfer (WoodlandEdge.Distance)
	/// only ever reaches a few cells and can treat a seam as open country without anyone noticing.
	public static class SphereDistance
	{
		/// A cell's eight neighbours, as steps in i and j
		private static readonly (int di, int dj)[] Steps = { (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1) };

		/// The cell a step from (face, i, j) lands in, the seams crossed: within the face it is the plain neighbour,
		/// and off its edge the direction through where the cell would be says which face and cell it really is
		public static int Neighbour(int face, int i, int j, int di, int dj, int resolution)
		{
			int ni = i + di, nj = j + dj;
			if (ni >= 0 && ni < resolution && nj >= 0 && nj < resolution)
			{
				return (face * resolution + nj) * resolution + ni;
			}

			return CubeSphereGrid.Cell(CubeSphereGrid.CellDirection(face, ni, nj, resolution), resolution, out _, out _, out _);
		}

		/// Each cell's distance (m) to the nearest marked cell on a sphere of this radius: 0 on a marked cell, cap
		/// where none lies within it. A shortest path out from every marked cell at once, each step between two cells
		/// the angle between their middles times the radius; cells are numbered as CubeSphereGrid numbers them.
		/// Stepping cell to cell can only overstate the distance (a path over a grid cuts no corners), by about a
		/// twelfth at worst, which is well inside what a coastline's own wandering does to it anyway.
		public static float[] Metres(int resolution, float radius, bool[] marked, float cap)
		{
			int perFace = resolution * resolution;
			int count = CubeSphereGrid.FaceCount * perFace;
			Vector3[] middles = new Vector3[count];
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 0; j < resolution; j++)
				{
					for (int i = 0; i < resolution; i++)
					{
						middles[(f * resolution + j) * resolution + i] = CubeSphereGrid.CellDirection(f, i, j, resolution);
					}
				}
			}

			float[] distance = new float[count];
			List<(float key, int cell)> heap = new List<(float key, int cell)>();
			for (int c = 0; c < count; c++)
			{
				distance[c] = marked[c] ? 0 : cap;
				if (marked[c])
				{
					Push(heap, 0, c);
				}
			}

			while (heap.Count > 0)
			{
				(float key, int cell) = Pop(heap);
				if (key > distance[cell])
				{
					// A stale entry: the cell was reached again by a shorter path after this one went in
					continue;
				}
				int face = cell / perFace;
				int rest = cell - face * perFace;
				int j = rest / resolution, i = rest - j * resolution;
				foreach ((int di, int dj) in Steps)
				{
					int next = Neighbour(face, i, j, di, dj, resolution);
					float step = Vector3.Angle(middles[cell], middles[next]) * Mathf.Deg2Rad * radius;
					float reached = key + step;
					if (reached >= distance[next] || reached >= cap)
					{
						continue;
					}
					distance[next] = reached;
					Push(heap, reached, next);
				}
			}

			return distance;
		}

		/// A binary heap on a list, smallest key first: the cell with the nearest marked one comes out next
		private static void Push(List<(float key, int cell)> heap, float key, int cell)
		{
			heap.Add((key, cell));
			int k = heap.Count - 1;
			while (k > 0)
			{
				int parent = (k - 1) / 2;
				if (heap[parent].key <= heap[k].key)
				{
					break;
				}
				(heap[parent], heap[k]) = (heap[k], heap[parent]);
				k = parent;
			}
		}

		private static (float key, int cell) Pop(List<(float key, int cell)> heap)
		{
			(float key, int cell) top = heap[0];
			heap[0] = heap[heap.Count - 1];
			heap.RemoveAt(heap.Count - 1);
			int k = 0;
			while (true)
			{
				int left = k * 2 + 1, right = left + 1, least = k;
				if (left < heap.Count && heap[left].key < heap[least].key)
				{
					least = left;
				}
				if (right < heap.Count && heap[right].key < heap[least].key)
				{
					least = right;
				}
				if (least == k)
				{
					return top;
				}
				(heap[least], heap[k]) = (heap[k], heap[least]);
				k = least;
			}
		}
	}
}
