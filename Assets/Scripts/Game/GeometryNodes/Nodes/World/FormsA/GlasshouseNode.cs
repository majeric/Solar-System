using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Wintermarch's geodesic glasshouse (the geothermal domes that glow in the snow): one or a row of low geodesic
	/// domes, each a white frame with a pane set in every triangle, standing on a stone plinth (Storeys 2 adds a glazed
	/// drum), with an entry box, a soil floor and planting inside. It fills Width along x by Depth along z, front towards
	/// +z. Lamps lists a point under each dome's crown, for a Point Light node: the glow is a real lamp inside, and the
	/// panes are only glass.
	[GeoNode("World/Glasshouse")]
	public class GlasshouseNode : GeoNode
	{
		public const float Plinth = 0.6f;
		public const float DrumHeight = 2.2f;
		public static readonly Color Soil = new(0.36f, 0.27f, 0.19f);

		public override void Define()
		{
			InFloat("Width", 16);
			InFloat("Depth", 12);
			InInt("Storeys", 1);
			InInt("Seed");
			OutGeometry("Mesh");
			OutGeometry("Lamps");
		}

		public override void Run(NodeContext ctx)
		{
			float width = Mathf.Max(7, ctx.Float("Width"));
			float depth = Mathf.Max(7, ctx.Float("Depth"));
			int storeys = Mathf.Clamp(ctx.Int("Storeys"), 1, 2);
			PrismWriter w = new PrismWriter();
			PointCloud lamps = new PointCloud();
			Build(w, lamps, width, depth, storeys, ctx.Int("Seed"));
			ctx.Set("Mesh", new Geometry { Mesh = FormMesh.Finish(w) });
			ctx.Set("Lamps", new Geometry { Points = lamps });
		}

		/// How many domes a block takes, and their radius
		public static (int Count, float Radius) Layout(float width, float depth)
		{
			int n = Mathf.Clamp(Mathf.FloorToInt(width / (depth * 0.85f)), 1, 4);
			float r = Mathf.Min((depth - 1.6f) / 2, width / (2 * n) - 0.15f);
			return (n, Mathf.Max(1.5f, r));
		}

		private static void Build(PrismWriter w, PointCloud lamps, float width, float depth, int storeys, int seed)
		{
			(int n, float r) = Layout(width, depth);
			float ph = Plinth + (storeys > 1 ? DrumHeight : 0);
			float zc = depth / 2 - 1.4f - r;
			for (int i = 0; i < n; i++)
			{
				float xc = -width / 2 + (i + 0.5f) * width / n;
				Dome(w, new Vector3(xc, 0, zc), r, storeys, seed + i);
				lamps.Add(new Vector3(xc, ph + r * 0.55f, zc));
			}
		}

		private static void Dome(PrismWriter w, Vector3 centre, float r, int storeys, int seed)
		{
			float ph = Plinth + (storeys > 1 ? DrumHeight : 0);
			// Plinth, a glazed drum if tall, a soil floor
			FormKit.Cylinder(w, centre, r + 0.1f, Plinth, 16, FormKit.StoneGrey);
			if (storeys > 1)
			{
				const int bays = 16;
				for (int k = 0; k < bays; k++)
				{
					float a0 = Mathf.PI * 2 * k / bays, a1 = Mathf.PI * 2 * (k + 1) / bays;
					Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
					Vector3 mid = (d0 + d1).normalized;
					Vector3 b0 = centre + d0 * r + Vector3.up * Plinth, b1 = centre + d1 * r + Vector3.up * Plinth;
					Vector3 up = Vector3.up * DrumHeight;
					FormMesh.Poly(w, new[] { b0, b1, b1 + up, b0 + up }, mid, FormKit.Lime);
					Vector3 m = (b0 + b1) / 2 + up / 2;
					Vector3 s0 = m + (b0 - m) * 0.82f + mid * 0.04f, s1 = m + (b1 - m) * 0.82f + mid * 0.04f;
					Vector3 s2 = m + (b1 + up - m) * 0.88f + mid * 0.04f, s3 = m + (b0 + up - m) * 0.88f + mid * 0.04f;
					FormMesh.Poly(w, new[] { s0, s1, s2, s3 }, mid, FormKit.Glass);
				}
			}

			List<Vector3> floor = new List<Vector3>();
			for (int k = 0; k < 16; k++)
			{
				float a = Mathf.PI * 2 * k / 16;
				floor.Add(centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (r - 0.05f) + Vector3.up * (ph + 0.02f));
			}

			FormMesh.Poly(w, floor, Vector3.up, Soil);

			// The dome: a frame triangle with a pane set in it, for every cell above the equator
			int frequency = r < 4.5f ? 2 : 3;
			foreach ((Vector3 a, Vector3 b, Vector3 c) in Cells(frequency))
			{
				Vector3 mid = (a + b + c) / 3;
				if (mid.y < -0.02f)
				{
					continue;
				}

				Vector3 pa = centre + Vector3.up * ph + a * r, pb = centre + Vector3.up * ph + b * r, pc = centre + Vector3.up * ph + c * r;
				pa.y = Mathf.Max(pa.y, ph);
				pb.y = Mathf.Max(pb.y, ph);
				pc.y = Mathf.Max(pc.y, ph);
				FormMesh.Poly(w, new[] { pa, pb, pc }, mid, FormKit.Lime);
				Vector3 m = (pa + pb + pc) / 3;
				Vector3 lift = mid.normalized * 0.05f;
				// (each pane a plate 4 cm thick standing off its frame, not a sheet: Majeric, 2026-11-20, "not have any planes")
				FormMesh.Slab(w, new[] { m + (pa - m) * 0.82f + lift, m + (pb - m) * 0.82f + lift, m + (pc - m) * 0.82f + lift }, mid, 0.04f, FormKit.Glass, FormKit.Glass);
			}

			// The entry: a white box on the front with a glass door and a solar roof
			Vector3 front = centre + new Vector3(0, 0, r - 0.1f);
			FormKit.Box(w, front + new Vector3(-1.1f, 0, 0), front + new Vector3(1.1f, 2.7f, 1.35f), FormKit.Lime);
			FormKit.WallBox(w, front + new Vector3(0, 0, 1.35f), Vector3.forward, 1.2f, 2.1f, 0.08f, FormKit.DarkTimber);
			FormKit.WallQuad(w, front + new Vector3(0, 0, 1.35f), Vector3.forward, 0.95f, 1.95f, 0.092f, FormKit.Glass);
			// (the solar roof a panel 8 cm thick, its frame colour round its edges and under it; it was a sheet, Majeric's review: "The
			// solarpanel is a single plane. It should have volume")
			FormMesh.Slab(w, new[]
			{
				front + new Vector3(-1.2f, 3.0f, 0), front + new Vector3(1.2f, 3.0f, 0),
				front + new Vector3(1.2f, 2.75f, 1.45f), front + new Vector3(-1.2f, 2.75f, 1.45f),
			}, new Vector3(0, 1.45f, 0.25f), 0.08f, FormKit.Solar, FormKit.SolarFrame);

			// Planting inside: beds of bushes and a small tree, seen through the panes
			for (int k = 0; k < 7; k++)
			{
				float a = FormKit.Hash(seed, k) * Mathf.PI * 2;
				float d = (0.15f + 0.5f * FormKit.Hash(seed, 20 + k)) * r;
				float s = 0.45f + 0.5f * FormKit.Hash(seed, 40 + k);
				FormKit.Blob(w, centre + new Vector3(Mathf.Cos(a) * d, ph + 0.4f * s + (k == 0 ? 0.9f : 0), Mathf.Sin(a) * d),
					new Vector3(s, s * (k == 0 ? 1.4f : 0.8f), s), k % 3 == 0 ? FormKit.Leaf : k % 3 == 1 ? FormKit.LeafDark : FormKit.Olive, seed + k);
			}
		}

		/// The cells of a geodesic sphere of the given frequency, on the unit sphere
		private static IEnumerable<(Vector3, Vector3, Vector3)> Cells(int frequency)
		{
			float t = (1 + Mathf.Sqrt(5)) / 2;
			Vector3[] v =
			{
				new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
				new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
			};
			int[] f =
			{
				0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
				3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
			};
			for (int q = 0; q < f.Length; q += 3)
			{
				Vector3 a = v[f[q]], b = v[f[q + 1]], c = v[f[q + 2]];
				Vector3 P(int i, int j) => (a + (b - a) * i / frequency + (c - a) * j / frequency).normalized;
				for (int i = 0; i < frequency; i++)
				{
					for (int j = 0; j < frequency - i; j++)
					{
						yield return (P(i, j), P(i + 1, j), P(i, j + 1));
						if (j < frequency - i - 1)
						{
							yield return (P(i + 1, j), P(i + 1, j + 1), P(i, j + 1));
						}
					}
				}
			}
		}
	}
}
