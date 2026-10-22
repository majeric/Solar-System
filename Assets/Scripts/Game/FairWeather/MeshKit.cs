using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// A mesh being built from flat-shaded faces in Fair Weather's local space: quads, boxes, and sweeps of a
	/// rectangle along a ring-space polyline. Vertex colours carry the look (alpha 0 marks glass); uv.x carries a
	/// per-face random for which windows are lit at night.
	public class MeshKit
	{
		/// The chart this mesh is built in: every point given as (s, a, h) is placed through it
		public readonly GroundSpace Space;

		public MeshKit(GroundSpace space)
		{
			Space = space;
		}

		public readonly List<Vector3> Vertices = new();
		public readonly List<Color> Colours = new();
		public readonly List<Vector2> Uvs = new();
		public readonly List<int> Triangles = new();

		public int Count => Vertices.Count;

		/// The window light's tint for the faces added now (uv.y): 0 warm yellow, 0.35 amber, 0.6 white, 0.85 cool blue
		public float Tint;

		/// A far level of detail (see ChunkLod): sweeps leave out their undersides, which face away from anyone more
		/// than a kilometre off across the ring's curve (they look down on everything from there)
		public bool Far;

		/// A face p0 p1 p2 p3 (in order round it), turned to face outward
		public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outward, Color colour, float lit = 1)
		{
			if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), outward) < 0)
			{
				(p1, p3) = (p3, p1);
			}

			int k = Vertices.Count;
			Vertices.Add(p0);
			Vertices.Add(p1);
			Vertices.Add(p2);
			Vertices.Add(p3);
			for (int n = 0; n < 4; n++)
			{
				Colours.Add(colour);
				Uvs.Add(new Vector2(lit, Tint));
			}

			Triangles.Add(k);
			Triangles.Add(k + 1);
			Triangles.Add(k + 2);
			Triangles.Add(k);
			Triangles.Add(k + 2);
			Triangles.Add(k + 3);
		}

		public void Triangle(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 outward, Color colour, float lit = 1)
		{
			if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), outward) < 0)
			{
				(p1, p2) = (p2, p1);
			}
			int k = Vertices.Count;
			Vertices.Add(p0);
			Vertices.Add(p1);
			Vertices.Add(p2);
			for (int n = 0; n < 3; n++)
			{
				Colours.Add(colour);
				Uvs.Add(new Vector2(lit, Tint));
			}

			Triangles.Add(k);
			Triangles.Add(k + 1);
			Triangles.Add(k + 2);
		}

		/// A box from its centre and three half-axes
		public void Box(Vector3 centre, Vector3 x, Vector3 y, Vector3 z, Color colour, bool bottom = true, float lit = 1)
		{
			Vector3 P(int i, int j, int k) => centre + x * i + y * j + z * k;
			Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), y, colour, lit);
			if (bottom)
			{
				Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), -y, colour, lit);
			}
			Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), x, colour, lit);
			Quad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), -x, colour, lit);
			Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), z, colour, lit);
			Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), -z, colour, lit);
		}

		/// A post standing on the floor at a ring-space point, from h0 to h1, square of the given size
		public void Post(float s, float a, float h0, float h1, float size, Color colour, float lit = 1)
		{
			Vector3 up = Space.Up(s);
			Vector3 along = Space.Along(s);
			Vector3 centre = Space.ToLocal(s, a, (h0 + h1) / 2);
			Box(centre, along * size / 2, up * (h1 - h0) / 2, Space.Across(s, a) * size / 2, colour, false, lit);
		}

		/// Sweep a rectangle along a polyline in ring space (x = s, y = a, z = h). The rectangle spans x0..x1 across
		/// the way (to its right) and y0..y1 up from the line. side: a fixed direction across (for arches, whose
		/// line runs up and down); otherwise it lies level across the way.
		public void Sweep(IReadOnlyList<Vector3> ring, float x0, float x1, float y0, float y1, Color colour, bool loop = false,
			bool caps = true, Vector3? side = null, int from = 0, int to = -1, float lit = 1)
		{
			int n = ring.Count;
			if (n < 2)
			{
				return;
			}
			Vector3[] points = new Vector3[n];
			for (int k = 0; k < n; k++)
			{
				points[k] = Space.ToLocal(ring[k].x, ring[k].y, ring[k].z);
			}

			Vector3[] right = new Vector3[n];
			Vector3[] upward = new Vector3[n];
			float[] scale = new float[n];
			for (int k = 0; k < n; k++)
			{
				Vector3 prev = loop ? points[(k - 1 + n) % n] : points[Mathf.Max(0, k - 1)];
				Vector3 next = loop ? points[(k + 1) % n] : points[Mathf.Min(n - 1, k + 1)];
				Vector3 tangent = (next - prev).normalized;
				Vector3 up = Space.Up(ring[k].x);
				Vector3 r = side ?? Vector3.Cross(up, tangent);
				if (r.sqrMagnitude < 1e-6f)
				{
					r = Vector3.Cross(up, Space.Along(ring[k].x));
				}
				r = r.normalized;
				Vector3 u = Vector3.Cross(tangent, r).normalized;
				if (Vector3.Dot(u, up) < 0 && side == null)
				{
					u = -u;
				}
				right[k] = r;
				upward[k] = u;

				// Mitre the corners: widen where the line turns
				Vector3 seg = (next - points[k]).sqrMagnitude > 1e-6f ? (next - points[k]).normalized : tangent;
				scale[k] = 1 / Mathf.Max(0.5f, Vector3.Dot(tangent, seg));
			}

			Vector3 C(int k, float x, float y) => points[k] + right[k] * x * scale[k] + upward[k] * y;
			int last = to < 0 ? (loop ? n : n - 1) : to;
			for (int k = from; k < last; k++)
			{
				int m = (k + 1) % n;
				Vector3 r = (right[k] + right[m]).normalized;
				Vector3 u = (upward[k] + upward[m]).normalized;
				Quad(C(k, x0, y1), C(k, x1, y1), C(m, x1, y1), C(m, x0, y1), u, colour, lit);
				if (!Far)
				{
					Quad(C(k, x0, y0), C(k, x1, y0), C(m, x1, y0), C(m, x0, y0), -u, colour, lit);
				}
				Quad(C(k, x1, y0), C(k, x1, y1), C(m, x1, y1), C(m, x1, y0), r, colour, lit);
				Quad(C(k, x0, y0), C(k, x0, y1), C(m, x0, y1), C(m, x0, y0), -r, colour, lit);
			}

			if (loop || !caps)
			{
				return;
			}
			if (from == 0)
			{
				Vector3 t0 = points[0] - points[1];
				Quad(C(0, x0, y0), C(0, x1, y0), C(0, x1, y1), C(0, x0, y1), t0, colour, lit);
			}

			if (last == n - 1)
			{
				Vector3 t1 = points[n - 1] - points[n - 2];
				Quad(C(n - 1, x0, y0), C(n - 1, x1, y0), C(n - 1, x1, y1), C(n - 1, x0, y1), t1, colour, lit);
			}
		}

		public Mesh ToMesh(string name)
		{
			Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
			mesh.indexFormat = Vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
			mesh.SetVertices(Vertices);
			mesh.SetColors(Colours);
			mesh.SetUVs(0, Uvs);
			mesh.SetTriangles(Triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}
	}
}
