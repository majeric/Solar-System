using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A way paved in slabs and left to the grass, as Humble Abode's abandoned towns are (SettlementBuild.Paving):
	/// slabs Slab Length long, split across the width into two strips (three over 4 m), each clean, mossy or gone
	/// by noise, the edge strips wearing first; Wear adds to it (0 as the towns, 0.3 long gone). A slab's top stands
	/// 0.08 m over the ground, its sides go 0.3 m down into it. Tufts: points where the paving has cracked (a quarter
	/// of the slab rows), for grass. Layer Mask limits which scene colliders count as the ground (the terrain's layer,
	/// not trees or buildings standing on it).
	[GeoNode("Town/Worn Paving")]
	public class WornPavingNode : GeoNode
	{
		public static readonly Color Paved = new(0.80f, 0.78f, 0.72f);
		public static readonly Color Moss = new(0.52f, 0.60f, 0.38f);
		public static readonly Color Grass = new(0.38f, 0.52f, 0.26f);

		public override void Define()
		{
			InGeometry("Curve");
			InGeometry("Ground");
			InFloat("Width", 4);
			InFloat("Slab Length", 2);
			InFloat("Wear");
			InInt("Seed");
			InInt("Layer Mask", -1);
			OutGeometry("Mesh");
			OutGeometry("Tufts");
		}

		public override void Run(NodeContext ctx)
		{
			float half = Mathf.Max(0.2f, ctx.Float("Width") / 2);
			float slab = Mathf.Max(0.25f, ctx.Float("Slab Length"));
			float wear = ctx.Float("Wear");
			int seed = ctx.Int("Seed");
			WayNode.GroundSampler ground = new WayNode.GroundSampler(ctx);
			PrismWriter w = new PrismWriter();
			PointCloud tufts = new PointCloud();
			int strips = half > 2 ? 3 : 2;
			int draw = 0;
			CurveData curves = ctx.GeometryRead("Curve").Curves;
			for (int s = 0; curves != null && s < curves.SplineCount; s++)
			{
				int n = curves.SplineSize[s];
				int count = curves.Cyclic[s] ? n : n - 1;
				for (int i = 0; i < count; i++)
				{
					Vector3 a3 = curves.Point(s, i);
					Vector3 b3 = curves.Point(s, (i + 1) % n);
					Vector2 a = new Vector2(a3.x, a3.z);
					Vector2 b = new Vector2(b3.x, b3.z);
					float length = (b - a).magnitude;
					if (length < 1e-3f)
					{
						continue;
					}
					Vector2 along = (b - a) / length;
					Vector2 across = new Vector2(-along.y, along.x);
					int pieces = Mathf.Max(1, Mathf.RoundToInt(length / slab));
					for (int k = 0; k < pieces; k++)
					{
						Vector2 p = a + (b - a) * ((float)k / pieces);
						Vector2 q = a + (b - a) * ((float)(k + 1) / pieces);
						float fallback = Mathf.Lerp(a3.y, b3.y, (k + 0.5f) / pieces);
						for (int t = 0; t < strips; t++)
						{
							float w0 = -half + 2 * half * t / strips;
							float w1 = -half + 2 * half * (t + 1) / strips;
							float edge = t == 0 || t == strips - 1 ? 0.12f : 0;
							Vector2 centre = (p + q) / 2 + across * ((w0 + w1) / 2);
							if (!Worn(centre, GeoRandom.Value(draw++, seed, 11), edge + wear, out Color colour))
							{
								continue;
							}
							Slab(w, ground, fallback, p + across * w0, p + across * w1, q + across * w1, q + across * w0, colour);
						}

						// Tufts where the paving has cracked
						if (GeoRandom.Value(draw++, seed, 12) < 0.25f)
						{
							Vector2 at = (p + q) / 2 + across * GeoRandom.Range(draw++, seed, -half, half, 13);
							tufts.Add(new Vector3(at.x, ground.Height(at, fallback), at.y));
						}
					}
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Tufts", new Geometry { Points = tufts });
		}

		/// Clean paving, mossy, or (where the grass has taken it) no slab at all
		public static bool Worn(Vector2 at, float random, float extra, out Color colour)
		{
			float noise = Noise.Perlin(new Vector3(at.x * 0.09f + 311, at.y * 0.09f + 97, 0)) * 0.5f + 0.5f;
			float n = noise * 0.75f + random * 0.25f + extra;
			colour = n < 0.55f ? Paved : n < 0.7f ? Color.Lerp(Paved, Moss, (n - 0.55f) / 0.15f) : Color.Lerp(Moss, Grass, Mathf.Clamp01((n - 0.7f) / 0.1f));
			return n < 0.8f;
		}

		/// A slab: its top 0.08 m over the ground at each corner, its four sides 0.3 m down into it
		private static void Slab(PrismWriter w, WayNode.GroundSampler ground, float fallback, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color colour)
		{
			Vector2[] corners = new[] { p0, p1, p2, p3 };
			Vector3[] top = new Vector3[4];
			for (int i = 0; i < 4; i++)
			{
				top[i] = new Vector3(corners[i].x, ground.Height(corners[i], fallback) + 0.08f, corners[i].y);
			}
			w.Polygon(top, Vector3.up, colour);
			Vector2 centre = (p0 + p1 + p2 + p3) / 4;
			for (int i = 0; i < 4; i++)
			{
				Vector3 a = top[i];
				Vector3 b = top[(i + 1) % 4];
				Vector2 mid = (corners[i] + corners[(i + 1) % 4]) / 2 - centre;
				w.Polygon(new[] { a, b, b + Vector3.down * 0.3f, a + Vector3.down * 0.3f }, new Vector3(mid.x, 0, mid.y), colour);
			}
		}
	}
}
