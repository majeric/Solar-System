using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The two plants the instance library hasn't got, made in code when the woods start: a bamboo clump and a stilt-rooted
	/// mangrove, each a metre tall (scaled up where it stands), flat shaded and vertex coloured like the baked trees, the
	/// colour's alpha 1 on leaves so they dapple and 0 on stems. Each has a near mesh and a far stand-in
	public static class WoodKit
	{
		public const string Bamboo = "Wood_Bamboo", Mangrove = "Wood_Mangrove";

		private static readonly Color Culm = new Color(0.56f, 0.62f, 0.26f, 0), BambooLeaf = new Color(0.36f, 0.56f, 0.18f, 1);
		private static readonly Color Root = new Color(0.30f, 0.23f, 0.17f, 0), MangroveLeaf = new Color(0.13f, 0.31f, 0.17f, 1);

		private class Facets
		{
			public readonly List<Vector3> vertices = new List<Vector3>();
			public readonly List<Vector3> normals = new List<Vector3>();
			public readonly List<Color> colours = new List<Color>();
			public readonly List<int> triangles = new List<int>();

			public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color colour)
			{
				Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
				int start = vertices.Count;
				vertices.Add(a);
				vertices.Add(b);
				vertices.Add(c);
				for (int k = 0; k < 3; k++)
				{
					normals.Add(normal);
					colours.Add(colour);
					triangles.Add(start + k);
				}
			}

			/// A tapering stem through its points, sides-sided
			public void Stem(IReadOnlyList<Vector3> points, float from, float to, int sides, Color colour)
			{
				for (int s = 0; s + 1 < points.Count; s++)
				{
					float r0 = Mathf.Lerp(from, to, s / (points.Count - 1f)), r1 = Mathf.Lerp(from, to, (s + 1) / (points.Count - 1f));
					for (int k = 0; k < sides; k++)
					{
						Vector3 a = Spoke(k, sides), b = Spoke(k + 1, sides);
						Quad(points[s] + a * r0, points[s + 1] + a * r1, points[s + 1] + b * r1, points[s] + b * r0, colour);
					}
				}
			}

			public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour)
			{
				Triangle(a, b, c, colour);
				Triangle(a, c, d, colour);
			}

			private static Vector3 Spoke(int k, int sides)
			{
				float angle = k * 2 * Mathf.PI / sides;
				return new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
			}

			/// A faceted lump (an octahedron cut once), each face tilted a little by its number so it reads as foliage
			public void Lump(Vector3 centre, Vector3 size, Color colour, int seed)
			{
				Vector3[] tips = { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
				for (int k = 0; k < 4; k++)
				{
					Vector3 a = tips[k], b = tips[(k + 1) % 4];
					foreach (Vector3 pole in new[] { Vector3.up, Vector3.down })
					{
						Vector3 ab = (a + b).normalized, ap = (a + pole).normalized, bp = (b + pole).normalized;
						bool up = pole.y > 0;
						Face(a, ab, ap, up);
						Face(ab, b, bp, up);
						Face(ap, bp, pole, up);
						Face(ab, bp, ap, up);
					}
				}

				void Face(Vector3 p, Vector3 q, Vector3 r, bool up)
				{
					Vector3 At(Vector3 v) => centre + Vector3.Scale(v, size);
					float shade = 0.92f + 0.16f * Mathf.Repeat(triangles.Count * 0.37f + seed * 0.61f, 1);
					Color tinted = new Color(colour.r * shade, colour.g * shade, colour.b * shade, colour.a);
					if (up)
					{
						Triangle(At(p), At(r), At(q), tinted);
					}
					else
					{
						Triangle(At(p), At(q), At(r), tinted);
					}
				}
			}

			public Mesh Mesh(string name)
			{
				Mesh mesh = new Mesh { name = name };
				mesh.SetVertices(vertices);
				mesh.SetNormals(normals);
				mesh.SetColors(colours);
				mesh.SetTriangles(triangles, 0);
				mesh.RecalculateBounds();
				return mesh;
			}
		}

		/// A clump of 7 culms arching out from one root, thin leaf tufts up their top third
		public static void MakeBamboo(out Mesh near, out Mesh far)
		{
			const int Culms = 7;
			Facets facets = new Facets();
			for (int c = 0; c < Culms; c++)
			{
				float turn = c * 2.4f;
				Vector3 lean = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * (0.05f + 0.022f * c);
				float tall = 0.72f + 0.28f * Mathf.Repeat(c * 0.618f, 1);
				List<Vector3> points = new List<Vector3>();
				for (int k = 0; k <= 3; k++)
				{
					float t = k / 3f;
					points.Add(lean * (0.5f + t * t * 1.4f) + Vector3.up * (t * tall));
				}
				facets.Stem(points, 0.011f, 0.004f, 4, Culm);
				for (int k = 0; k < 3; k++)
				{
					Vector3 at = Vector3.Lerp(points[2], points[3], k / 2f) + lean.normalized * 0.05f;
					facets.Lump(at, new Vector3(0.055f, 0.075f, 0.055f) * (1 - k * 0.15f), BambooLeaf, c + k);
				}
			}
			near = facets.Mesh("Bamboo Clump");
			Facets stand = new Facets();
			stand.Lump(Vector3.up * 0.62f, new Vector3(0.2f, 0.38f, 0.2f), BambooLeaf, 1);
			stand.Stem(new[] { Vector3.zero, Vector3.up * 0.35f }, 0.06f, 0.05f, 3, Culm);
			far = stand.Mesh("Bamboo Clump Far");
		}

		/// A stilt-rooted tree: arched roots from a short trunk down to the mud, a wide low crown
		public static void MakeMangrove(out Mesh near, out Mesh far)
		{
			const int Roots = 7;
			Facets facets = new Facets();
			Vector3 fork = Vector3.up * 0.3f;
			facets.Stem(new[] { fork, Vector3.up * 0.62f }, 0.035f, 0.022f, 5, Root);
			for (int r = 0; r < Roots; r++)
			{
				float turn = r * 2 * Mathf.PI / Roots + 0.3f;
				Vector3 out1 = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn));
				float reach = 0.26f + 0.07f * (r % 3);
				List<Vector3> points = new List<Vector3> { fork + Vector3.down * 0.02f, fork + out1 * reach * 0.42f + Vector3.up * 0.0f, out1 * reach * 0.82f + Vector3.up * 0.14f, out1 * reach + Vector3.down * 0.06f };
				facets.Stem(points, 0.016f, 0.009f, 3, Root);
			}
			facets.Lump(Vector3.up * 0.76f, new Vector3(0.46f, 0.2f, 0.46f), MangroveLeaf, 1);
			facets.Lump(new Vector3(0.2f, 0.84f, 0.12f), new Vector3(0.26f, 0.15f, 0.26f), MangroveLeaf, 2);
			facets.Lump(new Vector3(-0.16f, 0.82f, -0.2f), new Vector3(0.28f, 0.14f, 0.28f), MangroveLeaf, 3);
			near = facets.Mesh("Mangrove");
			Facets stand = new Facets();
			stand.Lump(Vector3.up * 0.76f, new Vector3(0.52f, 0.24f, 0.52f), MangroveLeaf, 1);
			stand.Stem(new[] { Vector3.zero, Vector3.up * 0.6f }, 0.16f, 0.04f, 3, Root);
			far = stand.Mesh("Mangrove Far");
		}

		/// The far stand-in for the palm trees, in place of the cone the instance library bakes for every tree: a thin
		/// leaning trunk and a wide, flat-topped crown of six drooping fronds, a low-poly umbrella. height, crown (the
		/// crown's centre over the trunk's foot) and spread (the crown's reach) are the near model's own measures in
		/// metres, so the cross-fade doesn't pop. Built in the model's space through toMesh. variant turns the fronds
		public static Mesh MakePalmFar(string name, float height, Vector2 crown, float spread, int variant, Matrix4x4 toMesh)
		{
			const int Fronds = 6;
			Color leaf = HumbleAbode.WildPalette.Map("PalmTree", new Color(0.82f, 0.96f, 0.74f, 1));
			Color under = new Color(leaf.r * 0.8f, leaf.g * 0.8f, leaf.b * 0.8f, 1);
			Color trunk = HumbleAbode.WildPalette.Map("PalmTree", new Color(1, 0.81f, 0.77f, 1));
			trunk.a = 0;
			Facets facets = new Facets();
			Vector3 top = new Vector3(crown.x, height * 0.8f, crown.y);
			Vector3 middle = new Vector3(crown.x * 0.3f - crown.y * 0.06f, height * 0.4f, crown.y * 0.3f + crown.x * 0.06f);
			facets.Stem(new[] { Vector3.zero, middle, top }, height * 0.026f, height * 0.015f, 3, trunk);
			float phase = variant * 0.52f;
			for (int f = 0; f < Fronds; f++)
			{
				float turn = phase + f * 2 * Mathf.PI / Fronds + 0.15f * Mathf.Sin(f * 2.3f + variant);
				Vector3 out1 = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)), side = new Vector3(-out1.z, 0, out1.x);
				float reach = spread * (0.9f + 0.1f * Mathf.Repeat(f * 0.618f + variant * 0.31f, 1));
				Vector3 mid = top + out1 * reach * 0.55f + Vector3.up * height * 0.2f;
				Vector3 tip = top + out1 * reach + Vector3.down * height * 0.1f;
				Vector3 left = mid + side * reach * 0.2f, right = mid - side * reach * 0.2f;
				TwoSided(facets, top, left, right, leaf, under);
				TwoSided(facets, left, tip, right, leaf, under);
			}
			Mesh mesh = facets.Mesh(name);
			Vector3[] vertices = mesh.vertices;
			for (int v = 0; v < vertices.Length; v++)
			{
				vertices[v] = toMesh.MultiplyPoint3x4(vertices[v]);
			}
			mesh.vertices = vertices;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		/// A triangle seen from both sides: the top in one colour, the underside darker
		private static void TwoSided(Facets facets, Vector3 a, Vector3 b, Vector3 c, Color top, Color under)
		{
			if (Vector3.Cross(b - a, c - a).y < 0)
			{
				(b, c) = (c, b);
			}
			facets.Triangle(a, b, c, top);
			facets.Triangle(a, c, b, under);
		}
	}
}
