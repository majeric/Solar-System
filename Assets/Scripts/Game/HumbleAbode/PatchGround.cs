using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	/// Fine ground for a patch of a planet: the planet's own heights read back from its height compute on a 2 m grid,
	/// graded where people build (plots levelled, paths smoothed), and made into a render mesh and a collider that take
	/// over from the planet's coarse ones inside a hole (TerrainHoles).
	///
	/// The seam: the hole leaves out every coarse triangle whose centre is inside the hole's rectangle, so its edge is
	/// ragged by up to a triangle (about 30 m near, 47 m for the collider, plus the render mesh's jitter). The fine grid
	/// covers the hole and a band one triangle wider all round (Edge), and near the hole's edge, where coarse triangles
	/// may still be left or may be gone, it lies exactly on the coarse surface: the render mesh on the near mesh (a few
	/// centimetres under it, so the coarse triangles still there win), the collider on the coarse collider. Inside
	/// that, over Blend metres, it eases from the coarse surface to the true one. So the seam is a line where the
	/// fine ground and the planet's own mesh are the same surface, with the same normals and shading data.
	///
	/// Everything here is in the planet's own space. Meshes are in the generator's unit space (it is scaled by the
	/// radius), so the planet's Earth shader, which reads object-space positions, shades them exactly like the planet.
	public class PatchGround
	{
		public readonly PatchFrame Frame;
		public readonly Rect Hole, Outer;
		public readonly float Step, Edge, Blend;
		public readonly int Nx, Ny;

		/// Radii (metres from the planet's centre) at each grid node: the planet's true height, the graded ground,
		/// and the coarse render and collider surfaces
		public float[] True, Graded, CoarseRender, CoarseCollider;

		public Vector4[] TrueShading, CoarseShading;
		public Vector3[] CoarseNormal;

		/// How far under the near mesh the fine ground lies where the two overlap near the hole's edge (m)
		public float Under = 0.03f;

		public PatchGround(PatchFrame frame, Rect hole, float edge, float blend, float step = 2)
		{
			Frame = frame;
			Hole = hole;
			Edge = edge;
			Blend = blend;
			Step = step;
			Outer = new Rect(hole.xMin - edge, hole.yMin - edge, hole.width + 2 * edge, hole.height + 2 * edge);
			Nx = Mathf.CeilToInt(Outer.width / step) + 1;
			Ny = Mathf.CeilToInt(Outer.height / step) + 1;
		}

		public float X(int i) => Outer.xMin + i * Step;
		public float Y(int j) => Outer.yMin + j * Step;
		public int Index(int i, int j) => j * Nx + i;

		/// 0 near the hole's edge (on the coarse surface), 1 well inside it (the fine ground's own)
		public float EdgeWeight(float x, float y)
		{
			float inside = Mathf.Min(Mathf.Min(x - Hole.xMin, Hole.xMax - x), Mathf.Min(y - Hole.yMin, Hole.yMax - y));
			float t = Mathf.Clamp01((inside - Edge) / Blend);
			return t * t * (3 - 2 * t);
		}

		/// The rectangle where the fine ground is all its own (graded things must stay inside it)
		public Rect Inner => new(Hole.xMin + Edge + Blend, Hole.yMin + Edge + Blend, Hole.width - 2 * (Edge + Blend),
			Hole.height - 2 * (Edge + Blend));

		/// Read the planet's heights and shading data at every node, on the GPU, back to the CPU
		public bool ReadTrue(CelestialBodyGenerator generator)
		{
			CelestialBodyShape shape = generator.body.shape;
			CelestialBodyShading shading = generator.body.shading;
			Vector3[] directions = new Vector3[Nx * Ny];
			for (int j = 0; j < Ny; j++)
			{
				for (int i = 0; i < Nx; i++)
				{
					directions[Index(i, j)] = Frame.Direction(X(i), Y(j));
				}
			}

			ComputeBuffer buffer = null;
			try
			{
				// The generator's workaround: the first dispatch after a while can read back zeros, so run one first
				ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.up });
				shape.CalculateHeights(buffer);
				ComputeHelper.CreateStructuredBuffer(ref buffer, directions);
				float[] heights = shape.CalculateHeights(buffer);
				shading.Initialize(shape);
				TrueShading = shading.GenerateShadingData(buffer);
				True = new float[heights.Length];
				float scale = generator.BodyScale;
				for (int k = 0; k < heights.Length; k++)
				{
					True[k] = heights[k] * scale;
				}
				Graded = (float[])True.Clone();
				return heights.Length > 0 && heights[0] > 0.5f;
			}
			finally
			{
				ComputeHelper.Release(buffer);
				shape.ReleaseBuffers();
				shading.ReleaseBuffers();
			}
		}

		/// Sample the planet's coarse near mesh and collider at every node (before the hole is cut, or from the
		/// generator's uncut triangle lists)
		public bool ReadCoarse(CelestialBodyGenerator generator)
		{
			Mesh near = generator.NearMesh;
			Mesh collider = generator.ColliderMesh;
			if (!near || !collider)
			{
				return false;
			}
			Rect area = CoarseArea;
			// (from the generator's shared copies of the arrays: reading a mesh's millions of vertices for every patch filled
			// the managed heap)
			CoarseSurface render = new CoarseSurface(generator.NearVertices, generator.NearNormals, generator.NearShading, generator.UncutNearTriangles, Frame, area);
			CoarseSurface physics = new CoarseSurface(generator.ColliderVertices, generator.ColliderNormals, generator.ColliderShading, generator.UncutColliderTriangles, Frame,
				area);
			ReadCoarse(render, physics, generator.BodyScale);
			return true;
		}

		/// The area the coarse surfaces must cover for ReadCoarse
		public Rect CoarseArea => new(Outer.xMin - 60, Outer.yMin - 60, Outer.width + 120, Outer.height + 120);

		/// Sample coarse surfaces already made (over CoarseArea) at every node; scale is the generator's BodyScale.
		/// Needs no Unity objects, so it can run on a worker thread
		public void ReadCoarse(CoarseSurface render, CoarseSurface physics, float scale)
		{
			int n = Nx * Ny;
			CoarseRender = new float[n];
			CoarseCollider = new float[n];
			CoarseNormal = new Vector3[n];
			CoarseShading = new Vector4[n];
			int missed = 0;
			for (int j = 0; j < Ny; j++)
			{
				for (int i = 0; i < Nx; i++)
				{
					int k = Index(i, j);
					Vector3 d = Frame.Direction(X(i), Y(j));
					if (render.Sample(d, out float t, out Vector3 normal, out Vector4 uv))
					{
						CoarseRender[k] = t * scale;
						CoarseNormal[k] = normal;
						CoarseShading[k] = uv;
					}
					else
					{
						missed++;
						CoarseRender[k] = True[k];
						CoarseNormal[k] = d;
						CoarseShading[k] = TrueShading[k];
					}

					CoarseCollider[k] = physics.Sample(d, out float tc, out _, out _) ? tc * scale : CoarseRender[k];
				}
			}

			Missed = missed;
		}

		/// Nodes where the coarse mesh wasn't found (should be 0)
		public int Missed { get; private set; }

		/// The graded ground's radius at a map point (bilinear)
		public float Height(float x, float y) => Bilinear(Graded, x, y);

		/// The planet's own true radius at a map point (bilinear)
		public float TrueHeight(float x, float y) => Bilinear(True, x, y);

		private float Bilinear(float[] grid, float x, float y)
		{
			float fx = Mathf.Clamp((x - Outer.xMin) / Step, 0, Nx - 1.001f);
			float fy = Mathf.Clamp((y - Outer.yMin) / Step, 0, Ny - 1.001f);
			int i = (int)fx, j = (int)fy;
			fx -= i;
			fy -= j;
			float a = Mathf.Lerp(grid[Index(i, j)], grid[Index(i + 1, j)], fx);
			float b = Mathf.Lerp(grid[Index(i, j + 1)], grid[Index(i + 1, j + 1)], fx);
			return Mathf.Lerp(a, b, fy);
		}

		// ------------------------------------------------------------------------------------------------------------
		// Grading

		/// Level a rectangle (map, axis-aligned) at the mean of the ground in it, easing back to the ground over the
		/// shoulder; returns the level
		public float Level(Rect plot, float shoulder)
		{
			float sum = 0;
			int count = 0;
			for (int j = 0; j < Ny; j++)
			{
				for (int i = 0; i < Nx; i++)
				{
					if (!plot.Contains(new Vector2(X(i), Y(j))))
					{
						continue;
					}
					sum += Graded[Index(i, j)];
					count++;
				}
			}

			float level = count > 0 ? sum / count : TrueHeight(plot.center.x, plot.center.y);
			for (int j = 0; j < Ny; j++)
			{
				for (int i = 0; i < Nx; i++)
				{
					float dx = Mathf.Max(0, Mathf.Max(plot.xMin - X(i), X(i) - plot.xMax));
					float dy = Mathf.Max(0, Mathf.Max(plot.yMin - Y(j), Y(j) - plot.yMax));
					float distance = Mathf.Sqrt(dx * dx + dy * dy);
					if (distance >= shoulder)
					{
						continue;
					}
					float t = 1 - distance / shoulder;
					int k = Index(i, j);
					Graded[k] = Mathf.Lerp(Graded[k], level, t * t * (3 - 2 * t));
				}
			}

			return level;
		}

		/// Level a turned rectangle (a plot whose front faces along a map direction: half.x along its front, half.y
		/// front to back) at the mean of the ground in it, easing back over the shoulder; returns the level
		public float Level(Vector2 centre, Vector2 front, Vector2 half, float shoulder)
		{
			front = front.normalized;
			Vector2 side = new Vector2(front.y, -front.x);
			float reach = half.magnitude + shoulder;
			int i0 = Mathf.Max(0, Mathf.FloorToInt((centre.x - reach - Outer.xMin) / Step));
			int i1 = Mathf.Min(Nx - 1, Mathf.CeilToInt((centre.x + reach - Outer.xMin) / Step));
			int j0 = Mathf.Max(0, Mathf.FloorToInt((centre.y - reach - Outer.yMin) / Step));
			int j1 = Mathf.Min(Ny - 1, Mathf.CeilToInt((centre.y + reach - Outer.yMin) / Step));
			float sum = 0;
			int count = 0;
			for (int j = j0; j <= j1; j++)
			{
				for (int i = i0; i <= i1; i++)
				{
					Vector2 d = new Vector2(X(i), Y(j)) - centre;
					if (Mathf.Abs(Vector2.Dot(d, side)) > half.x || Mathf.Abs(Vector2.Dot(d, front)) > half.y)
					{
						continue;
					}
					sum += Graded[Index(i, j)];
					count++;
				}
			}

			float level = count > 0 ? sum / count : TrueHeight(centre.x, centre.y);
			for (int j = j0; j <= j1; j++)
			{
				for (int i = i0; i <= i1; i++)
				{
					Vector2 d = new Vector2(X(i), Y(j)) - centre;
					float dx = Mathf.Max(0, Mathf.Abs(Vector2.Dot(d, side)) - half.x);
					float dy = Mathf.Max(0, Mathf.Abs(Vector2.Dot(d, front)) - half.y);
					float distance = Mathf.Sqrt(dx * dx + dy * dy);
					if (distance >= shoulder)
					{
						continue;
					}
					float t = 1 - distance / shoulder;
					int k = Index(i, j);
					Graded[k] = Mathf.Lerp(Graded[k], level, t * t * (3 - 2 * t));
				}
			}

			return level;
		}

		/// Grade a path along a polyline (map): its bed follows the ground smoothed over smoothing metres, flat across
		/// its width, easing back to the ground over the shoulder. Returns the bed's level at every 2 m along it.
		public List<Vector3> Path(IReadOnlyList<Vector2> line, float halfWidth, float shoulder, float smoothing)
		{
			// The line sampled every 2 m, with the ground under it
			List<Vector3> samples = new List<Vector3>();
			for (int s = 0; s < line.Count - 1; s++)
			{
				Vector2 a = line[s];
				Vector2 b = line[s + 1];
				int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 2));
				for (int k = 0; k < n; k++)
				{
					Vector2 p = Vector2.Lerp(a, b, k / (float)n);
					samples.Add(new Vector3(p.x, p.y, Height(p.x, p.y)));
				}
			}

			Vector2 last = line[^1];
			samples.Add(new Vector3(last.x, last.y, Height(last.x, last.y)));
			int reach = Mathf.Max(1, Mathf.RoundToInt(smoothing / 2));
			List<Vector3> bed = new List<Vector3>(samples.Count);
			for (int k = 0; k < samples.Count; k++)
			{
				float sum = 0;
				int count = 0;
				for (int m = Mathf.Max(0, k - reach); m <= Mathf.Min(samples.Count - 1, k + reach); m++)
				{
					sum += samples[m].z;
					count++;
				}

				// The ends keep the ground's own level (so a path meets one graded before it without a step)
				float pin = Mathf.Clamp01(Mathf.Min(k, samples.Count - 1 - k) / (float)reach);
				bed.Add(new Vector3(samples[k].x, samples[k].y, Mathf.Lerp(samples[k].z, sum / count, pin)));
			}

			// Only the nodes within reach of the line
			Vector2 min = Vector2.positiveInfinity;
			Vector2 max = Vector2.negativeInfinity;
			foreach (Vector3 p in bed)
			{
				min = Vector2.Min(min, p);
				max = Vector2.Max(max, p);
			}

			float margin = halfWidth + shoulder;
			int i0 = Mathf.Max(0, Mathf.FloorToInt((min.x - margin - Outer.xMin) / Step));
			int i1 = Mathf.Min(Nx - 1, Mathf.CeilToInt((max.x + margin - Outer.xMin) / Step));
			int j0 = Mathf.Max(0, Mathf.FloorToInt((min.y - margin - Outer.yMin) / Step));
			int j1 = Mathf.Min(Ny - 1, Mathf.CeilToInt((max.y + margin - Outer.yMin) / Step));
			for (int j = j0; j <= j1; j++)
			{
				for (int i = i0; i <= i1; i++)
				{
					Vector2 p = new Vector2(X(i), Y(j));
					float best = float.MaxValue;
					float level = 0f;
					for (int k = 0; k < bed.Count - 1; k++)
					{
						Vector2 a = bed[k];
						Vector2 ab = (Vector2)bed[k + 1] - a;
						float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
						float distance = (a + ab * t - p).magnitude;
						if (distance < best)
						{
							best = distance;
							level = Mathf.Lerp(bed[k].z, bed[k + 1].z, t);
						}
					}

					if (best >= halfWidth + shoulder)
					{
						continue;
					}
					float w = best <= halfWidth ? 1 : 1 - (best - halfWidth) / shoulder;
					int kk = Index(i, j);
					Graded[kk] = Mathf.Lerp(Graded[kk], level, w * w * (3 - 2 * w));
				}
			}

			return bed;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Meshes

		/// The render mesh (in the generator's unit space): positions, normals, the planet's shading data, crude
		/// tangents as the planet's mesh has
		public Mesh RenderMesh()
		{
			(Vector3[] vertices, Vector3[] normals, Vector4[] tangents, Vector4[] shading, int[] triangles) data = RenderData();
			Mesh mesh = new Mesh { name = "Patch Ground", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			mesh.vertices = data.vertices;
			mesh.normals = data.normals;
			mesh.tangents = data.tangents;
			mesh.SetUVs(0, data.shading);
			mesh.SetTriangles(data.triangles, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// The render mesh's arrays, which need no Unity objects (a worker thread can make them)
		public (Vector3[] vertices, Vector3[] normals, Vector4[] tangents, Vector4[] shading, int[] triangles) RenderData()
		{
			int n = Nx * Ny;
			float[] radii = new float[n];
			float[] weights = new float[n];
			for (int j = 0; j < Ny; j++)
			{
				for (int i = 0; i < Nx; i++)
				{
					int k = Index(i, j);
					weights[k] = EdgeWeight(X(i), Y(j));
					radii[k] = Mathf.Lerp(CoarseRender[k] - Under, Graded[k], weights[k]);
				}
			}

			// Normals from the grid itself, in metres about the patch centre (unit space is too coarse to difference)
			Vector3 Metres(int i, int j)
			{
				i = Mathf.Clamp(i, 0, Nx - 1);
				j = Mathf.Clamp(j, 0, Ny - 1);
				return Frame.Direction(X(i), Y(j)) * radii[Index(i, j)] - Frame.Centre * Frame.Radius;
			}

			Vector3[] vertices = new Vector3[n];
			Vector3[] normals = new Vector3[n];
			Vector4[] shading = new Vector4[n];
			Vector4[] tangents = new Vector4[n];
			for (int j = 0; j < Ny; j++)
			{
				for (int i = 0; i < Nx; i++)
				{
					int k = Index(i, j);
					Vector3 d = Frame.Direction(X(i), Y(j));
					vertices[k] = d * (radii[k] / Frame.Radius);
					Vector3 own = Vector3.Cross(Metres(i, j + 1) - Metres(i, j - 1), Metres(i + 1, j) - Metres(i - 1, j)).normalized;
					if (Vector3.Dot(own, d) < 0)
					{
						own = -own;
					}
					Vector3 normal = Vector3.Slerp(CoarseNormal[k], own, weights[k]).normalized;
					normals[k] = normal;
					shading[k] = Vector4.Lerp(CoarseShading[k], TrueShading[k], weights[k]);
					tangents[k] = new Vector4(-normal.z, 0, normal.x, 1);
				}
			}

			return (vertices, normals, tangents, shading, Triangles(vertices));
		}

		/// The collider's mesh (unit space): the graded ground, easing to the planet's coarse collider at the edge
		public Mesh ColliderMesh()
		{
			(Vector3[] vertices, int[] triangles) = ColliderData();
			Mesh mesh = new Mesh { name = "Patch Ground Collider", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			mesh.vertices = vertices;
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// The collider's arrays (a worker thread can make them)
		public (Vector3[] vertices, int[] triangles) ColliderData()
		{
			Vector3[] vertices = new Vector3[Nx * Ny];
			for (int j = 0; j < Ny; j++)
			{
				for (int i = 0; i < Nx; i++)
				{
					int k = Index(i, j);
					float r = Mathf.Lerp(CoarseCollider[k], Graded[k], EdgeWeight(X(i), Y(j)));
					vertices[k] = Frame.Direction(X(i), Y(j)) * (r / Frame.Radius);
				}
			}

			return (vertices, Triangles(vertices));
		}

		/// The grid's triangles, wound to face out from the planet
		private int[] Triangles(Vector3[] vertices)
		{
			int[] triangles = new int[(Nx - 1) * (Ny - 1) * 6];
			// Which way round faces out: test the first cell
			Vector3 a = vertices[Index(0, 0)];
			bool outward = Vector3.Dot(Vector3.Cross(vertices[Index(1, 1)] - a, vertices[Index(1, 0)] - a), a) > 0;
			int t = 0;
			for (int j = 0; j < Ny - 1; j++)
			{
				for (int i = 0; i < Nx - 1; i++)
				{
					int k00 = Index(i, j), k10 = Index(i + 1, j), k01 = Index(i, j + 1), k11 = Index(i + 1, j + 1);
					if (outward)
					{
						triangles[t++] = k00; triangles[t++] = k11; triangles[t++] = k10;
						triangles[t++] = k00; triangles[t++] = k01; triangles[t++] = k11;
					}
					else
					{
						triangles[t++] = k00; triangles[t++] = k10; triangles[t++] = k11;
						triangles[t++] = k00; triangles[t++] = k11; triangles[t++] = k01;
					}
				}
			}

			return triangles;
		}
	}
}
