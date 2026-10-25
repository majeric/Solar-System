using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace World
{
	/// The clearance check against the terrain as it is drawn, not as it is defined: the planet's ground is a mesh of
	/// triangles 20 to 100 m across (each level of detail coarser), so between its corners it can stand over a cutting
	/// that the heights cut cleanly, or sag into a bore under a hill. Every level is tested whole and uncut (as seen from
	/// afar, where no fine ground is), the fine ground's heights everywhere (what a patch shows wherever one is built:
	/// the planet's heights with every edit, read on the GPU), and the view near the camera as it is now (the near level
	/// outside the holes, the fine ground inside them). A coarse level can't hold both a cutting and the hill over a
	/// bore within one of its triangles: there (at a portal, or where another line runs beside a bore) only fine ground
	/// shows it right, and fine ground is always built there near the camera with that open line's, so a level's bore
	/// samples that near open line aren't counted; and only the near level is tested over bores, as only it is ever
	/// drawn round someone inside one.
	public static partial class RailClearance
	{
		/// The top of a bore's lining over the top of the ballast (m): ground lower than this over a tunnel shows inside it
		public const float BoreCrown = 5.6f;

		/// One drawn surface's result: probes it covers, hits and the worst (m into the gauge or the bore)
		public sealed class Surface
		{
			public string Name;
			public int Covered, Hits;
			public float Worst;
			public string WorstAt;
			public override string ToString() => $"{Name} {Hits}" + (Hits > 0 ? $" (worst {Worst:F1} m at {WorstAt})" : "") + $" of {Covered}";
		}

		/// The drawn terrain at every sample of the lines (or one line's stretch): open line, viaducts and tubes must have
		/// no terrain over the top of the ballast (beyond the margin) across the gauge; tunnels no terrain under the bore's
		/// crown. Hits are reported on the layers "lod0", "lod1", "lod2", "fine" and "near" (the view now, where fine
		/// ground is loaded).
		public static List<Hit> SweepRendered(RailNetwork network, out string summary, out List<Surface> surfaces, string lineName = null, float from = 0,
			float to = float.MaxValue)
		{
			List<Hit> hits = new List<Hit>();
			surfaces = new List<Surface>();
			float radius = network.Radius;
			CelestialBodyGenerator generator = network.Body.GetComponentInChildren<CelestialBodyGenerator>();
			if (!generator || !generator.NearMesh)
			{
				summary = "Rendered terrain: no planet meshes";
				return hits;
			}

			// Probes: the gauge's middle and both edges (a tunnel: its middle), as directions in the generator's space
			Matrix4x4 bodyToGenerator = generator.transform.worldToLocalMatrix * network.Body.transform.localToWorldMatrix;
			List<(RailLine Line, int Sample, int Probes)> where = new List<(RailLine, int, int)>();
			List<Vector3> probes = new List<Vector3>(), own = new List<Vector3>();
			foreach (RailLine line in network.Lines)
			{
				if (lineName != null && line.Name != lineName)
				{
					continue;
				}

				for (int i = 0; i < line.Count; i++)
				{
					float s = i * RailLine.Spacing;
					if (s < from || s > to)
					{
						continue;
					}

					Vector3 p = line.Point(i, radius);
					bool bore = line.Kind[i] == 'T';
					where.Add((line, i, bore ? 1 : 3));
					own.Add(p.normalized);
					if (!bore)
					{
						Vector3 side = Vector3.Cross(line.Up[i], line.Tangent(i, radius)) * (HalfWidth + Margin);
						own.Add((p + side).normalized);
						own.Add((p - side).normalized);
					}
				}
			}

			foreach (Vector3 d in own)
			{
				probes.Add(bodyToGenerator.MultiplyVector(d).normalized);
			}

			Vector3[] dirs = probes.ToArray();
			float[] trueHeights = dirs.Length > 0 ? GroundEdits.Sample(generator.body.shape, radius, own.ToArray()) : new float[0];
			float scale = generator.BodyScale;
			float[][] levels = new float[3][];
			for (int level = 0; level < 3; level++)
			{
				Mesh mesh = generator.LodMesh(level);
				if (!mesh || !mesh.isReadable)
				{
					continue;
				}

				levels[level] = level == 0
					? Heights(generator.NearVertices, generator.UncutNearTriangles, Matrix4x4.identity, dirs, scale, radius)
					: Heights(mesh.vertices, mesh.triangles, Matrix4x4.identity, dirs, scale, radius);
			}

			// The fine ground now: every readable mesh hung under the generator (rail and settlement patches)
			float[] fine = new float[dirs.Length];
			System.Array.Fill(fine, float.NaN);
			foreach (MeshFilter filter in generator.GetComponentsInChildren<MeshFilter>())
			{
				Mesh mesh = filter.sharedMesh;
				if (!mesh || !mesh.isReadable || filter.transform == generator.transform || mesh == generator.LodMesh(0) || filter.name.EndsWith("Collider"))
				{
					continue;
				}

				float[] h = Heights(mesh.vertices, mesh.triangles, generator.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix, dirs, scale, radius);
				for (int k = 0; k < h.Length; k++)
				{
					if (!float.IsNaN(h[k]) && (float.IsNaN(fine[k]) || h[k] > fine[k]))
					{
						fine[k] = h[k];
					}
				}
			}

			// The view now where fine ground is loaded: the fine meshes wherever a hole lets them take over
			IReadOnlyList<TerrainHoles.Hole> holes = TerrainHoles.For(network.Body);
			float[] near = new float[dirs.Length];
			System.Array.Fill(near, float.NaN);
			for (int k = 0; k < dirs.Length; k++)
			{
				foreach (TerrainHoles.Hole hole in holes)
				{
					if (hole.Contains(own[k]))
					{
						near[k] = fine[k];
						break;
					}
				}
			}

			// Every sample out of a bore (track, viaducts, tubes) of every line, hashed: within a coarse triangle of one,
			// a bore is in that line's fine ground whenever anyone is near
			Dictionary<Vector3Int, List<Vector3>> open = new Dictionary<Vector3Int, List<Vector3>>();
			foreach (RailLine line in network.Lines)
			{
				for (int i = 0; i < line.Count; i++)
				{
					if (line.Kind[i] != 'T')
					{
						Vector3 p = line.Up[i] * radius;
						Vector3Int key = Vector3Int.FloorToInt(p / OpenCell);
						if (!open.TryGetValue(key, out List<Vector3> list))
						{
							list = new List<Vector3>();
							open[key] = list;
						}

						list.Add(p);
					}
				}
			}

			string[] names = { "lod0", "lod1", "lod2", "fine", "near" };
			float[][] all = { levels[0], levels[1], levels[2], trueHeights, near };
			// Each level's triangles' reach (m): its bore samples that near a portal are left to the fine ground
			float[] spans = new float[all.Length];
			for (int level = 0; level < 3; level++)
			{
				Mesh mesh = generator.LodMesh(level);
				if (mesh && mesh.isReadable)
				{
					int[] tri = level == 0 ? generator.UncutNearTriangles : mesh.triangles;
					Vector3[] v = level == 0 ? generator.NearVertices : mesh.vertices;
					// (a coarse cutting's floor runs on the vertex spacing and half again past its end, its side slope
					// rising to a bore's crown some 20 m further: GroundEdits, RailBeds)
					spans[level] = (v[tri[0]] - v[tri[1]]).magnitude * scale * 2.5f + 15;
					if (level == 0)
					{
						spans[level] = Mathf.Max(spans[level], GroundEdits.NearSpacingOf(generator.body.shape) + 25);
					}
				}
			}

			for (int layer = 0; layer < all.Length; layer++)
			{
				float[] h = all[layer];
				if (h == null)
				{
					continue;
				}

				Surface surface = new Surface { Name = names[layer] };
				float span = spans[layer];
				surfaces.Add(surface);
				int at = 0;
				foreach ((RailLine line, int i, int count) in where)
				{
					float worst = float.NegativeInfinity;
					bool covered = false;
					for (int k = at; k < at + count; k++)
					{
						if (!float.IsNaN(h[k]))
						{
							covered = true;
							worst = Mathf.Max(worst, h[k]);
						}
					}

					at += count;
					if (!covered)
					{
						continue;
					}

					bool bore = line.Kind[i] == 'T';
					// (a portal's own sample is its face: the bore begins behind it. Only the near level is drawn round
					// anyone inside a bore: the coarse levels stand in only beyond 8 km and from space, so a bore isn't
					// theirs to keep clear)
					if (bore && (layer == 1 || layer == 2))
					{
						continue;
					}
					// (a portal's own sample is its face: the bore begins behind it)
					if (bore && (span > 0 && NearOpen(line.Up[i] * radius, Mathf.Min(span, OpenCell), open) || i > 0 && line.Kind[i - 1] != 'T' || i + 1 < line.Count && line.Kind[i + 1] != 'T'))
					{
						continue;
					}

					surface.Covered++;
					// Into the gauge (open line) or into the bore (tunnel), in metres
					float into = bore ? line.Level[i] + BoreCrown - MinOf(h, at - count, count) : worst - line.Level[i] - (Floor - Margin);
					if (into <= 0)
					{
						continue;
					}

					surface.Hits++;
					if (into > surface.Worst)
					{
						surface.Worst = into;
						surface.WorstAt = $"{line.Name} {i * RailLine.Spacing:F0} m ({line.Kind[i]})";
					}

					hits.Add(new Hit
					{
						Line = line.Name, S = i * RailLine.Spacing, Kind = line.Kind[i], Layer = surface.Name,
						What = bore ? $"terrain {into:F1} m into the bore" : $"terrain {into:F1} m into the gauge",
					});
				}
			}

			StringBuilder text = new StringBuilder($"Rendered terrain: {where.Count} samples; hits ");
			text.Append(string.Join(", ", surfaces));
			summary = text.ToString();
			return hits;
		}

		private const float OpenCell = 100;

		/// Whether a bore sample is within reach (m, at most OpenCell) of open line: its own portal's cutting, or another
		/// line beside it, whose fine ground covers it near the camera
		private static bool NearOpen(Vector3 p, float reach, Dictionary<Vector3Int, List<Vector3>> open)
		{
			Vector3Int key = Vector3Int.FloorToInt(p / OpenCell);
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (!open.TryGetValue(key + new Vector3Int(x, y, z), out List<Vector3> list))
						{
							continue;
						}

						foreach (Vector3 q in list)
						{
							if ((q - p).sqrMagnitude < reach * reach)
							{
								return true;
							}
						}
					}
				}
			}

			return false;
		}

		private static float MinOf(float[] h, int first, int count)
		{
			float least = float.PositiveInfinity;
			for (int k = first; k < first + count; k++)
			{
				if (!float.IsNaN(h[k]))
				{
					least = Mathf.Min(least, h[k]);
				}
			}

			return least;
		}

		/// The height (m above the radius) where a ray out from the planet's centre along each direction (generator space)
		/// meets a mesh's triangles (their vertices taken through toGenerator), the highest if several; NaN where none
		public static float[] Heights(Vector3[] vertices, int[] triangles, Matrix4x4 toGenerator, Vector3[] dirs, float scale, float radius)
		{
			float[] heights = new float[dirs.Length];
			System.Array.Fill(heights, float.NaN);
			if (vertices == null || triangles == null || triangles.Length < 3 || dirs.Length == 0)
			{
				return heights;
			}

			bool moved = toGenerator != Matrix4x4.identity;
			Vector3 V(int index) => moved ? toGenerator.MultiplyPoint3x4(vertices[index]) : vertices[index];

			// Cells of the unit sphere at least as wide as the longest edge, so a triangle over a probe has a corner in the
			// probe's cell or one beside it
			float edge = 0;
			for (int t = 0; t + 2 < triangles.Length && t < 3 * 4000; t += 3)
			{
				Vector3 a = V(triangles[t]).normalized, b = V(triangles[t + 1]).normalized, c = V(triangles[t + 2]).normalized;
				edge = Mathf.Max(edge, Mathf.Max((a - b).magnitude, Mathf.Max((b - c).magnitude, (c - a).magnitude)));
			}

			float cell = Mathf.Max(edge * 1.3f, 1e-5f);
			Dictionary<long, List<int>> wanted = new Dictionary<long, List<int>>();
			foreach (Vector3 d in dirs)
			{
				Vector3Int k = Vector3Int.FloorToInt(d / cell);
				for (int x = -1; x <= 1; x++)
				{
					for (int y = -1; y <= 1; y++)
					{
						for (int z = -1; z <= 1; z++)
						{
							long key = Key(k.x + x, k.y + y, k.z + z);
							if (!wanted.ContainsKey(key))
							{
								wanted[key] = new List<int>();
							}
						}
					}
				}
			}

			for (int t = 0; t + 2 < triangles.Length; t += 3)
			{
				long first = long.MinValue;
				for (int s = 0; s < 3; s++)
				{
					Vector3 p = V(triangles[t + s]);
					float m = p.magnitude;
					if (m <= 0)
					{
						continue;
					}

					Vector3Int k = Vector3Int.FloorToInt(p / (m * cell));
					long key = Key(k.x, k.y, k.z);
					if (key != first && wanted.TryGetValue(key, out List<int> list))
					{
						list.Add(t);
						first = key;
					}
				}
			}

			HashSet<int> tried = new HashSet<int>();
			for (int n = 0; n < dirs.Length; n++)
			{
				Vector3 d = dirs[n];
				Vector3Int k = Vector3Int.FloorToInt(d / cell);
				float best = float.NegativeInfinity;
				tried.Clear();
				for (int x = -1; x <= 1; x++)
				{
					for (int y = -1; y <= 1; y++)
					{
						for (int z = -1; z <= 1; z++)
						{
							if (!wanted.TryGetValue(Key(k.x + x, k.y + y, k.z + z), out List<int> list))
							{
								continue;
							}

							foreach (int t in list)
							{
								if (tried.Add(t) && Ray(d, V(triangles[t]), V(triangles[t + 1]), V(triangles[t + 2]), out float distance))
								{
									best = Mathf.Max(best, distance);
								}
							}
						}
					}
				}

				if (best > float.NegativeInfinity)
				{
					heights[n] = best * scale - radius;
				}
			}

			return heights;
		}

		private static long Key(int x, int y, int z) => ((long)(x & 0x1FFFFF) << 42) | ((long)(y & 0x1FFFFF) << 21) | (long)(z & 0x1FFFFF);

		/// Where a ray from the origin along d meets the triangle (either side), as a distance along d
		private static bool Ray(Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float distance)
		{
			distance = 0;
			Vector3 e1 = b - a, e2 = c - a;
			Vector3 p = Vector3.Cross(d, e2);
			float det = Vector3.Dot(e1, p);
			if (Mathf.Abs(det) < 1e-14f)
			{
				return false;
			}

			float inv = 1 / det;
			Vector3 s = -a;
			float u = Vector3.Dot(s, p) * inv;
			if (u < -1e-6f || u > 1 + 1e-6f)
			{
				return false;
			}

			Vector3 q = Vector3.Cross(s, e1);
			float v = Vector3.Dot(d, q) * inv;
			if (v < -1e-6f || u + v > 1 + 1e-6f)
			{
				return false;
			}

			distance = Vector3.Dot(e2, q) * inv;
			return distance > 0;
		}
	}
}
