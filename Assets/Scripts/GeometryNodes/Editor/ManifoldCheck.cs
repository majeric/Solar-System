using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Whether a graph's output is closed and manifold (Majeric, 2026-11-03: "make sure that it's manifold"). Flat shading keeps each
	/// face's corners apart, so vertices are welded by position first (to a tenth of a millimetre); then every edge must be shared by
	/// exactly two faces running it in opposite directions, no face may have zero area, every vertex must be used, and every closed
	/// shell must enclose a positive volume (its faces turned outward). Overlapping shells that cut through each other are not looked
	/// for: each shell is checked on its own terms
	public static class ManifoldCheck
	{
		public struct Result
		{
			public int Triangles, Shells, OpenEdges, NonManifoldEdges, FlippedEdges, ZeroArea, Stray, InsideOut;

			public bool Manifold => OpenEdges == 0 && NonManifoldEdges == 0 && FlippedEdges == 0 && ZeroArea == 0 && Stray == 0 && InsideOut == 0;

			public override string ToString() => Manifold
				? $"manifold ({Triangles} tris, {Shells} shells)"
				: $"NOT manifold ({Triangles} tris, {Shells} shells): {OpenEdges} open, {NonManifoldEdges} non-manifold, {FlippedEdges} flipped edges, " +
				  $"{ZeroArea} zero-area faces, {Stray} stray vertices, {InsideOut} inside-out shells";
		}

		private const float Weld = 1e-4f;

		/// A shell enclosing less than this share of its bounds' diagonal cubed is flat, and can't be inside out
		private const double FlatShare = 1e-6;

		/// One mesh, or several taken as one (a graph's output split by material)
		public static Result Check(IEnumerable<Mesh> meshes)
		{
			List<Vector3> positions = new List<Vector3>();
			List<int> triangles = new List<int>();
			int stray = 0;
			foreach (Mesh mesh in meshes)
			{
				Vector3[] vertices = mesh.vertices;
				int[] tris = mesh.triangles;
				HashSet<int> used = new HashSet<int>(tris);
				stray += vertices.Length - used.Count;
				int offset = positions.Count;
				positions.AddRange(vertices);
				triangles.AddRange(tris.Select(t => t + offset));
			}

			return Check(positions, triangles, stray);
		}

		/// A graph built with its defaults (or the inputs given): every mesh of its first level of detail
		public static Result Check(GeometryGraph graph, Dictionary<string, object> inputs = null) => Check(graph.Build(inputs ?? new Dictionary<string, object>()));

		/// Everything an output builds, each piece checked on its own (Pieces) and the counts added up; leave out (by part, object or
		/// placement name) whatever skip says, such as plants
		public static Result Check(GeometryOutput output, System.Func<string, bool> skip = null)
		{
			Result sum = new Result();
			foreach ((string _, Mesh[] meshes) in Pieces(output, skip))
			{
				Result r = Check(meshes);
				sum.Triangles += r.Triangles;
				sum.Shells += r.Shells;
				sum.OpenEdges += r.OpenEdges;
				sum.NonManifoldEdges += r.NonManifoldEdges;
				sum.FlippedEdges += r.FlippedEdges;
				sum.ZeroArea += r.ZeroArea;
				sum.Stray += r.Stray;
				sum.InsideOut += r.InsideOut;
			}

			return sum;
		}

		/// What an output builds, as the pieces that stand apart, each its level-0 meshes: the loose meshes and the node groups'
		/// parts together (""), each named object ("object Villa 3"), and each instanced shape once however many copies it has
		/// ("instance Farmland/Barns/Barn", its meshes of every material). Parts, objects and placements whose names skip picks are left out
		public static IEnumerable<(string Name, Mesh[] Meshes)> Pieces(GeometryOutput output, System.Func<string, bool> skip = null)
		{
			skip ??= _ => false;
			yield return ("", output.Meshes.Concat(output.Parts.Where(p => !skip(p.Name)).SelectMany(p => p.Meshes)).Where(p => p.Level == 0 && p.Mesh != null)
				.Select(p => p.Mesh).ToArray());
			foreach ((string name, List<GeometryOutput.MeshPart> meshes, GeometryGraph _) in output.Objects.Where(o => !skip(o.Name)))
			{
				yield return ("object " + name, meshes.Where(p => p.Level == 0 && p.Mesh != null).Select(p => p.Mesh).ToArray());
			}

			// A copy is its entries (one a material) under one placement and number; copies made of the same meshes are one shape
			HashSet<string> seen = new HashSet<string>();
			foreach (IGrouping<(string, int), GeometryOutput.Instance> copy in output.Instances.Where(i => i.Mesh != null && !skip(i.Placement ?? i.Mesh.name))
				.GroupBy(i => (i.Placement ?? i.Mesh.name, i.Copy)))
			{
				Mesh[] meshes = copy.Select(i => i.Mesh).Distinct().OrderBy(m => m.GetInstanceID()).ToArray();
				if (seen.Add(string.Join(",", meshes.Select(m => m.GetInstanceID()))))
				{
					yield return ("instance " + copy.Key.Item1, meshes);
				}
			}
		}

		private static Result Check(List<Vector3> positions, List<int> triangles, int stray)
		{
			Result result = new Result { Triangles = triangles.Count / 3, Stray = stray };
			Dictionary<(long, long, long), int> keys = new Dictionary<(long, long, long), int>();
			int[] welded = new int[positions.Count];
			List<Vector3> points = new List<Vector3>();
			for (int i = 0; i < positions.Count; i++)
			{
				Vector3 p = positions[i];
				(long, long, long) key = ((long)Mathf.Round(p.x / Weld), (long)Mathf.Round(p.y / Weld), (long)Mathf.Round(p.z / Weld));
				if (!keys.TryGetValue(key, out int id))
				{
					id = points.Count;
					keys[key] = id;
					points.Add(p);
				}

				welded[i] = id;
			}

			// Each edge's faces, and which way each runs it
			Dictionary<(int, int), (int Count, int Forward)> edges = new Dictionary<(int, int), (int, int)>();
			int[] parent = Enumerable.Range(0, points.Count).ToArray();
			int Root(int v)
			{
				while (parent[v] != v)
				{
					v = parent[v] = parent[parent[v]];
				}

				return v;
			}

			for (int t = 0; t < triangles.Count; t += 3)
			{
				int a = welded[triangles[t]], b = welded[triangles[t + 1]], c = welded[triangles[t + 2]];
				if (Vector3.Cross(points[b] - points[a], points[c] - points[a]).sqrMagnitude < 1e-14f)
				{
					result.ZeroArea++;
				}

				foreach ((int from, int to) in new[] { (a, b), (b, c), (c, a) })
				{
					if (from == to)
					{
						continue;
					}

					(int, int) key = from < to ? (from, to) : (to, from);
					edges.TryGetValue(key, out (int Count, int Forward) seen);
					edges[key] = (seen.Count + 1, seen.Forward + (from < to ? 1 : 0));
					parent[Root(from)] = Root(to);
				}
			}

			foreach ((int count, int forward) in edges.Values)
			{
				if (count == 1)
				{
					result.OpenEdges++;
				}
				else if (count > 2)
				{
					result.NonManifoldEdges++;
				}
				else if (forward != 1)
				{
					result.FlippedEdges++;
				}
			}

			// Each shell's volume, negative if it's turned inside out: summed in doubles from one of its own corners, so a small shell far from
			// the origin doesn't come out negative from rounding. A shell whose volume is under a millionth of the cube of its bounds'
			// diagonal is flat (a plate, a strip) and has no inside to turn out
			Dictionary<int, (Vector3 Origin, double Volume, Bounds Bounds)> shells = new Dictionary<int, (Vector3, double, Bounds)>();
			for (int t = 0; t < triangles.Count; t += 3)
			{
				int a = welded[triangles[t]], b = welded[triangles[t + 1]], c = welded[triangles[t + 2]];
				int shell = Root(a);
				if (!shells.TryGetValue(shell, out (Vector3 Origin, double Volume, Bounds Bounds) s))
				{
					s = (points[a], 0, new Bounds(points[a], Vector3.zero));
				}

				double ax = points[a].x - s.Origin.x, ay = points[a].y - s.Origin.y, az = points[a].z - s.Origin.z;
				double bx = points[b].x - s.Origin.x, by = points[b].y - s.Origin.y, bz = points[b].z - s.Origin.z;
				double cx = points[c].x - s.Origin.x, cy = points[c].y - s.Origin.y, cz = points[c].z - s.Origin.z;
				s.Volume += (ax * (by * cz - bz * cy) + ay * (bz * cx - bx * cz) + az * (bx * cy - by * cx)) / 6.0;
				s.Bounds.Encapsulate(points[b]);
				s.Bounds.Encapsulate(points[c]);
				shells[shell] = s;
			}

			result.Shells = shells.Count;
			result.InsideOut = shells.Values.Count(s => s.Volume < -FlatShare * System.Math.Pow(s.Bounds.size.magnitude, 3));
			return result;
		}

		[MenuItem("Assets/Geometry Nodes/Check Manifold")]
		private static void Menu()
		{
			foreach (GeometryGraph graph in Selection.GetFiltered<GeometryGraph>(SelectionMode.Assets))
			{
				Debug.Log($"{graph.name}: {Check(graph)}", graph);
			}
		}
	}
}
