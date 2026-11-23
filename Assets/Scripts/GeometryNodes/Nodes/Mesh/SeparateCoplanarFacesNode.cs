using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// BoxSeparation's rule for any mesh (Majeric, 2026-11-15: "Both, kits first"): where a face of one solid lies in a
	/// face of another, facing the same way and of another look, the later solid is squashed a little so that its face
	/// stands inside the earlier one's and the two no longer fight. The squash is along the face's normal, nothing at
	/// the solid's far side and the full move at the face, so the solid stays closed and keeps its far side where it was.
	/// A solid is the faces joined edge to edge (the same two corners), wherever their points are; the earlier of two
	/// faces is the one made first. It looks at every pair of faces in a plane, so it is for parts, not landscapes.
	/// It can't tell a face that shows from one set against something: two fittings whose backs lie together on a wall
	/// count, and the later one's back is pulled 12 mm off the wall, a slit where it reaches past the other. So it is
	/// a node to put in a graph where its result has been looked at, not something the kits run on every part
	public static class CoplanarSeparation
	{
		/// Meshes of more faces are left alone (Apply returns -1): the work grows with the faces sharing a plane
		public const int MostFaces = 20000;
		/// Faces this near one another's plane count as in it (m): kits slide their solids apart by fractions of a millimetre
		private const float Near = 0.005f;
		/// Corners this close are one corner
		private const float Weld = 1e-4f;

		/// Squashes what must yield, in place. Returns how many squashes were made, or -1 for a mesh too large to look at
		public static int Apply(MeshData mesh, float inset = BoxSeparation.Inset)
		{
			int faces = mesh.FaceCount;
			if (faces < 2)
			{
				return 0;
			}

			if (faces > MostFaces)
			{
				return -1;
			}

			int[] solid = Solids(mesh);
			Color[] colours = mesh.FaceAttrs.Has("color") ? mesh.FaceAttrs.Get("color").Colors() : null;
			int[] materials = mesh.FaceAttrs.Has("material") ? mesh.FaceAttrs.Get("material").Ints() : null;
			int squashes = 0;
			// A squashed solid can come to lie in a third: a few passes settle it
			for (int pass = 0; pass < 4; pass++)
			{
				List<(int Solid, Vector3 Normal, float From, float To)> wanted = Conflicts(mesh, solid, colours, materials, inset);
				int made = 0;
				foreach ((int which, Vector3 normal, float from, float to) in wanted)
				{
					if (Squash(mesh, solid, which, normal, from, to, inset))
					{
						made++;
					}
				}

				squashes += made;
				if (made == 0)
				{
					break;
				}
			}

			return squashes;
		}

		/// How far LiftDetails stands a detail off what it lies in (m)
		public const float Lift = 0.02f;

		/// For a model simplified for distance (Majeric, 2026-11-15: "Windows are the worse offender of z-fighting..
		/// particularly at a distance"). Simplifying snaps corners to a grid, and a window standing 3 cm proud of its wall
		/// lands in the wall's own plane, glass in stone, flickering from the distance where that level takes over. Here
		/// the smaller of two such faces, the detail, is cut loose on corners of its own and stood Lift off the larger; a
		/// detail on a detail (a glazing bar on its glass) is lifted again. The simplified model is no longer one closed
		/// surface, which at its distance nobody can see. Returns how many faces were lifted, or -1 for a mesh too large
		public static int LiftDetails(MeshData mesh, float lift = Lift)
		{
			int faces = mesh.FaceCount;
			if (faces < 2)
			{
				return 0;
			}

			if (faces > MostFaces)
			{
				return -1;
			}

			Color[] colours = mesh.FaceAttrs.Has("color") ? mesh.FaceAttrs.Get("color").Colors() : null;
			int[] materials = mesh.FaceAttrs.Has("material") ? mesh.FaceAttrs.Get("material").Ints() : null;
			int lifted = 0;
			// A pass a layer: wall, band, frame, glass, bar (Oast Barn's front has four layers, and three passes left one flat)
			for (int pass = 0; pass < 6; pass++)
			{
				Vector3[] normal = new Vector3[faces];
				float[] at = new float[faces], area = new float[faces];
				Dictionary<Vector3Int, List<int>> byFacing = new Dictionary<Vector3Int, List<int>>();
				for (int f = 0; f < faces; f++)
				{
					area[f] = mesh.FaceSize[f] < 3 ? 0 : mesh.FaceArea(f);
					if (area[f] < 1e-6f)
					{
						continue;
					}

					normal[f] = mesh.FaceNormal(f);
					at[f] = Vector3.Dot(normal[f], mesh.Positions[mesh.Corner(f, 0)]);
					Vector3 n = normal[f] * 500;
					Vector3Int key = new Vector3Int(Mathf.RoundToInt(n.x), Mathf.RoundToInt(n.y), Mathf.RoundToInt(n.z));
					if (!byFacing.TryGetValue(key, out List<int> list))
					{
						list = new List<int>();
						byFacing[key] = list;
					}

					list.Add(f);
				}

				HashSet<int> details = new HashSet<int>();
				foreach (List<int> list in byFacing.Values)
				{
					list.Sort((x, y) => at[x].CompareTo(at[y]));
					for (int i = 0; i < list.Count; i++)
					{
						for (int j = i + 1; j < list.Count && at[list[j]] - at[list[i]] <= Near; j++)
						{
							int a = list[i], b = list[j];
							if (Vector3.Dot(normal[a], normal[b]) < 0.9999f || Alike(a, b, colours, materials))
							{
								continue;
							}

							// The larger is cut by the smaller only when it is convex; either way round finds an overlap
							if (Overlapping(mesh, a, b, normal[a]) || Overlapping(mesh, b, a, normal[b]))
							{
								details.Add(area[a] < area[b] || (area[a] == area[b] && a > b) ? a : b);
							}
						}
					}
				}

				if (details.Count == 0)
				{
					break;
				}

				foreach (int f in details)
				{
					for (int i = 0; i < mesh.FaceSize[f]; i++)
					{
						int own = mesh.AddPoint(mesh.Positions[mesh.Corner(f, i)] + normal[f] * lift);
						mesh.Corners[mesh.FaceStart[f] + i] = own;
					}
				}

				lifted += details.Count;
			}

			return lifted;
		}

		/// Each face's solid: faces that share an edge, corner for corner, are one solid
		private static int[] Solids(MeshData mesh)
		{
			Dictionary<Vector3Int, int> byPlace = new Dictionary<Vector3Int, int>();
			int[] corner = new int[mesh.PointCount];
			for (int p = 0; p < mesh.PointCount; p++)
			{
				Vector3 at = mesh.Positions[p] / Weld;
				Vector3Int key = new Vector3Int(Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.y), Mathf.RoundToInt(at.z));
				if (!byPlace.TryGetValue(key, out int id))
				{
					id = byPlace.Count;
					byPlace[key] = id;
				}

				corner[p] = id;
			}

			int[] parent = new int[mesh.FaceCount];
			for (int f = 0; f < parent.Length; f++)
			{
				parent[f] = f;
			}

			int Find(int f)
			{
				while (parent[f] != f)
				{
					parent[f] = parent[parent[f]];
					f = parent[f];
				}

				return f;
			}

			Dictionary<long, int> byEdge = new Dictionary<long, int>();
			for (int f = 0; f < mesh.FaceCount; f++)
			{
				int size = mesh.FaceSize[f];
				for (int i = 0; i < size; i++)
				{
					int a = corner[mesh.Corner(f, i)], b = corner[mesh.Corner(f, (i + 1) % size)];
					if (a == b)
					{
						continue;
					}

					long edge = (long)Mathf.Min(a, b) << 32 | (uint)Mathf.Max(a, b);
					if (byEdge.TryGetValue(edge, out int other))
					{
						// The later face joins the earlier one's solid, so a solid is known by its first face
						int x = Find(other), y = Find(f);
						if (x != y)
						{
							parent[Mathf.Max(x, y)] = Mathf.Min(x, y);
						}
					}
					else
					{
						byEdge[edge] = f;
					}
				}
			}

			int[] solid = new int[mesh.FaceCount];
			for (int f = 0; f < solid.Length; f++)
			{
				solid[f] = Find(f);
			}

			return solid;
		}

		/// The solids that must yield this pass: each with the normal of its face, where that face is along the normal, and
		/// where it should be (inset behind the face it lies in)
		private static List<(int Solid, Vector3 Normal, float From, float To)> Conflicts(MeshData mesh, int[] solid, Color[] colours, int[] materials, float inset)
		{
			int faces = mesh.FaceCount;
			Vector3[] normal = new Vector3[faces];
			float[] at = new float[faces];
			Dictionary<Vector3Int, List<int>> byFacing = new Dictionary<Vector3Int, List<int>>();
			for (int f = 0; f < faces; f++)
			{
				if (mesh.FaceSize[f] < 3 || mesh.FaceArea(f) < 1e-6f)
				{
					continue;
				}

				normal[f] = mesh.FaceNormal(f);
				at[f] = Vector3.Dot(normal[f], mesh.Positions[mesh.Corner(f, 0)]);
				Vector3 n = normal[f] * 500;
				Vector3Int key = new Vector3Int(Mathf.RoundToInt(n.x), Mathf.RoundToInt(n.y), Mathf.RoundToInt(n.z));
				if (!byFacing.TryGetValue(key, out List<int> list))
				{
					list = new List<int>();
					byFacing[key] = list;
				}

				list.Add(f);
			}

			List<(int, Vector3, float, float)> wanted = new List<(int, Vector3, float, float)>();
			HashSet<int> asked = new HashSet<int>();
			foreach (List<int> list in byFacing.Values)
			{
				list.Sort((x, y) => at[x].CompareTo(at[y]));
				for (int i = 0; i < list.Count; i++)
				{
					for (int j = i + 1; j < list.Count && at[list[j]] - at[list[i]] <= Near; j++)
					{
						int earlier = Mathf.Min(list[i], list[j]), later = Mathf.Max(list[i], list[j]);
						if (solid[earlier] == solid[later] || asked.Contains(solid[later]) || Vector3.Dot(normal[earlier], normal[later]) < 0.9999f
							|| Alike(earlier, later, colours, materials) || !Overlapping(mesh, earlier, later, normal[earlier]))
						{
							continue;
						}

						asked.Add(solid[later]);
						wanted.Add((solid[later], normal[later], at[later], at[earlier] - inset));
					}
				}
			}

			return wanted;
		}

		/// Drawn alike: one material and, as near as can be told, one colour. Nothing shows where two such faces overlap
		private static bool Alike(int a, int b, Color[] colours, int[] materials)
		{
			if (materials != null && materials[a] != materials[b])
			{
				return false;
			}

			if (colours == null)
			{
				return true;
			}

			Color x = colours[a], y = colours[b];
			// (3 in 255 a channel: inside the 4 the Z-fighting validator allows, so what it would fail is never passed here)
			const float same = 3f / 255;
			return Mathf.Abs(x.r - y.r) < same && Mathf.Abs(x.g - y.g) < same && Mathf.Abs(x.b - y.b) < same && Mathf.Abs(x.a - y.a) < same;
		}

		/// Whether two faces in one plane overlap by more than BoxSeparation.LeastOverlap each way. The second is cut
		/// by the first's edges, which is exact when the first is convex (quads and triangles are)
		private static bool Overlapping(MeshData mesh, int a, int b, Vector3 normal)
		{
			Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(normal, u);
			// (three lists a thread, used again for every pair of faces: thousands of pairs are tried a frame while the world
			// is built, and each made its own; docs/gc-recycling-study.md, option D)
			List<Vector2> first = flatFirst ??= new List<Vector2>(), cut = flatCut ??= new List<Vector2>(), kept = flatKept ??= new List<Vector2>();
			Flat(mesh, a, u, v, first);
			Flat(mesh, b, u, v, cut);
			float turn = 0;
			for (int i = 0; i < first.Count; i++)
			{
				Vector2 p = first[i], q = first[(i + 1) % first.Count];
				turn += p.x * q.y - q.x * p.y;
			}

			if (turn < 0)
			{
				first.Reverse();
			}

			for (int i = 0; i < first.Count && cut.Count > 0; i++)
			{
				Vector2 p = first[i], edge = first[(i + 1) % first.Count] - p;
				kept.Clear();
				for (int k = 0; k < cut.Count; k++)
				{
					Vector2 c = cut[k], d = cut[(k + 1) % cut.Count];
					float sideC = edge.x * (c.y - p.y) - edge.y * (c.x - p.x), sideD = edge.x * (d.y - p.y) - edge.y * (d.x - p.x);
					if (sideC >= 0)
					{
						kept.Add(c);
					}

					if (sideC >= 0 != sideD >= 0)
					{
						kept.Add(Vector2.Lerp(c, d, sideC / (sideC - sideD)));
					}
				}

				(cut, kept) = (kept, cut);
			}

			if (cut.Count < 3)
			{
				return false;
			}

			Vector2 min = cut[0], max = cut[0];
			float area = 0;
			for (int k = 0; k < cut.Count; k++)
			{
				min = Vector2.Min(min, cut[k]);
				max = Vector2.Max(max, cut[k]);
				Vector2 q = cut[(k + 1) % cut.Count];
				area += cut[k].x * q.y - q.x * cut[k].y;
			}

			return max.x - min.x >= BoxSeparation.LeastOverlap && max.y - min.y >= BoxSeparation.LeastOverlap && Mathf.Abs(area) / 2 >= 1e-4f;
		}

		[System.ThreadStatic] private static List<Vector2> flatFirst, flatCut, flatKept;

		private static void Flat(MeshData mesh, int face, Vector3 u, Vector3 v, List<Vector2> flat)
		{
			flat.Clear();
			for (int i = 0; i < mesh.FaceSize[face]; i++)
			{
				Vector3 p = mesh.Positions[mesh.Corner(face, i)];
				flat.Add(new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)));
			}
		}

		/// Moves a solid's face from one place along its normal to another, further in, carrying the rest of the solid by
		/// its share: nothing at its far side. Not done to a solid thinner than three insets, which would all but vanish
		private static bool Squash(MeshData mesh, int[] solid, int which, Vector3 normal, float from, float to, float inset)
		{
			if (to >= from)
			{
				return false;
			}

			bool[] mine = new bool[mesh.PointCount];
			float far = float.MaxValue;
			for (int f = 0; f < mesh.FaceCount; f++)
			{
				if (solid[f] != which)
				{
					continue;
				}

				for (int i = 0; i < mesh.FaceSize[f]; i++)
				{
					int p = mesh.Corner(f, i);
					mine[p] = true;
					far = Mathf.Min(far, Vector3.Dot(mesh.Positions[p], normal));
				}
			}

			if (from - far < 3 * inset)
			{
				return false;
			}

			for (int p = 0; p < mine.Length; p++)
			{
				if (mine[p])
				{
					float share = Mathf.Clamp01((Vector3.Dot(mesh.Positions[p], normal) - far) / (from - far));
					mesh.Positions[p] -= normal * ((from - to) * share);
				}
			}

			return true;
		}
	}

	/// Squashes solids a little so that no face of one is drawn in a face of another (CoplanarSeparation). For a part,
	/// before its output; a mesh of more than CoplanarSeparation.MostFaces faces passes through unchanged
	[GeoNode("Mesh/Separate Coplanar Faces")]
	public class SeparateCoplanarFacesNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Mesh");
			InFloat("Inset", BoxSeparation.Inset);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			Geometry g = ctx.Geometry("Mesh");
			if (g.Mesh != null)
			{
				CoplanarSeparation.Apply(g.Mesh, Mathf.Max(0.001f, ctx.Float("Inset")));
			}

			ctx.Set("Mesh", g);
		}
	}
}
