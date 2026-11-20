using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The frame of a vast domed habitat, centred on the origin on the Ground (a mesh in the same frame; none: flat at
	/// 0): Ribs ribs springing from footings on a ring Radius out, each a quarter ellipse up to the oculus ring Rise
	/// over the ground's mean, tied by hoops at four heights; the glass long gone but for a few panes low down; some
	/// ribs broken off part way, their fallen lengths lying inside, and hoops rusted through between them; a broken
	/// stone wall round the foot with four gates, and a dry basin with a toppled column at the middle. The rib k
	/// springs at angle 2πk/Ribs from +x (so the plan knows where the footings are). Its floor is kept clear and mown
	/// (the plan keeps the wild off it; Majeric, 2026-10-08: no forest inside the dome).
	/// Rubble: blocks from the wall and the fallen ribs. Colliders: the footings, the wall, the ribs' lowest lengths,
	/// the fallen ribs, the basin.
	[GeoNode("Ruins/Arcology Frame")]
	public class ArcologyNode : GeoNode
	{
		public static readonly Color Rib = new(0.80f, 0.80f, 0.77f);
		public static readonly Color RibStained = new(0.60f, 0.60f, 0.56f);
		public static readonly Color Glass = new(0.38f, 0.62f, 0.86f, 0);

		/// Where the hoops are along a rib (0 the footing, 1 the oculus), the oculus ring's share of the radius
		private static readonly float[] Hoops = { 0.22f, 0.45f, 0.66f, 0.84f };
		private const float Oculus = 0.16f;
		private const int Segments = 12;

		public override void Define()
		{
			InGeometry("Ground");
			InFloat("Radius", 110);
			InFloat("Rise", 62);
			InInt("Ribs", 20);
			InInt("Seed");
			InBool("Colliders", true);
			InInt("Part", -1);
			OutGeometry("Mesh");
			OutGeometry("Rubble");
		}

		/// Where rib k of n springs, Radius out
		public static Vector2 Foot(int k, int n, float radius) => new(Mathf.Cos(k * 2 * Mathf.PI / n) * radius, Mathf.Sin(k * 2 * Mathf.PI / n) * radius);

		public override void Run(NodeContext ctx)
		{
			float radius = Mathf.Max(30, ctx.Float("Radius"));
			float rise = Mathf.Max(10, ctx.Float("Rise"));
			int n = Mathf.Clamp(ctx.Int("Ribs"), 6, 48);
			int seed = ctx.Int("Seed");
			WayNode.GroundSampler ground = new WayNode.GroundSampler(ctx);
			RuinWriter w = new RuinWriter(ctx.Bool("Colliders")) { Wanted = ctx.Int("Part") };
			PointCloud rubble = new PointCloud();
			int draw = 0;
			float R(float a, float b) => GeoRandom.Range(draw++, seed, a, b, 61);
			bool Chance(float p) => R(0, 1) < p;
			float Ground(float x, float z) => ground.Height(new Vector2(x, z), 0);

			float[] feet = new float[n];
			float mean = 0;
			for (int k = 0; k < n; k++)
			{
				Vector2 f = Foot(k, n, radius);
				feet[k] = Ground(f.x, f.y);
				mean += feet[k] / n;
			}
			float apex = mean + rise;
			float thick = Mathf.Clamp(radius * 0.011f, 0.8f, 1.6f);
			Vector3 Point(int k, float t)
			{
				float a = k * 2 * Mathf.PI / n;
				float r = radius * Oculus + radius * (1 - Oculus) * Mathf.Cos(t * Mathf.PI / 2);
				float y = feet[k] + (apex - feet[k]) * Mathf.Sin(t * Mathf.PI / 2);
				return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
			}

			// How far up each rib still stands: most whole, some broken off part way
			float[] reach = new float[n];
			for (int k = 0; k < n; k++)
			{
				reach[k] = Chance(0.3f) ? R(0.3f, 0.8f) : 1;
			}

			Color RibColour() => Color.Lerp(Rib, RibStained, R(0, 1));
			for (int k = 0; k < n; k++)
			{
				Vector2 f = Foot(k, n, radius);
				// The footing: a concrete block sunk into the ground
				Vector3 min = new Vector3(f.x - 2, feet[k] - 1.5f, f.y - 2), max = new Vector3(f.x + 2, feet[k] + 1.2f, f.y + 2);
				w.Block(min, max, RuinWallNode.StoneLight, Color.Lerp(RuinWallNode.StoneLight, RuinWriter.Weathering, R(0.3f, 0.7f)));
				w.Collide($"Footing {k + 1}", min, max);

				int standing = Mathf.CeilToInt(reach[k] * Segments);
				for (int s = 0; s < standing; s++)
				{
					float ta = s / (float)Segments, tb = Mathf.Min(reach[k], (s + 1) / (float)Segments);
					Vector3 a = Point(k, ta), b = Point(k, tb);
					w.Beam(a, b, thick, RibColour(), s < 2 ? $"Rib {k + 1}.{s + 1}" : null);
				}

				if (reach[k] < 1)
				{
					// The rest lies inside, in two or three lengths fallen inward from its foot, half sunk
					int lengths = 2 + Mathf.FloorToInt(R(0, 2));
					Vector2 inward = -f.normalized;
					Vector2 across = new Vector2(-inward.y, inward.x);
					float along = R(8, 18);
					for (int p = 0; p < lengths; p++)
					{
						float l = R(10, 20);
						Vector2 a2 = f + inward * along + across * R(-6, 6), b2 = a2 + (inward * Mathf.Cos(R(-0.5f, 0.5f)) + across * Mathf.Sin(R(-0.5f, 0.5f))) * l;
						Vector3 a = new Vector3(a2.x, Ground(a2.x, a2.y) + thick * 0.2f, a2.y), b = new Vector3(b2.x, Ground(b2.x, b2.y) + thick * 0.2f, b2.y);
						w.Beam(a, b, thick, RibStained, $"Fallen rib {k + 1}.{p + 1}");
						rubble.Add(new Vector3(b2.x, Ground(b2.x, b2.y), b2.y));
						along += l + R(1, 4);
					}
				}
			}

			// The hoops and the oculus ring between neighbouring ribs, where both still reach; some rusted through
			List<float> rings = new List<float>(Hoops) { 1 };
			foreach (float t in rings)
			{
				for (int k = 0; k < n; k++)
				{
					int m = (k + 1) % n;
					if (reach[k] < t || reach[m] < t || (t < 1 && Chance(0.12f)))
					{
						continue;
					}
					Vector3 a = Point(k, t), b = Point(m, t);
					Vector3 mid = (a + b) / 2;
					// The hoop sags a little between the ribs, in two lengths
					Vector3 sag = mid + Vector3.down * 0.25f;
					w.Beam(a, sag, thick * 0.7f, RibColour());
					w.Beam(sag, b, thick * 0.7f, RibColour());
				}
			}

			// A few panes of glass left low down between the first hoop and the ground
			int panes = 3 + Mathf.FloorToInt(R(0, 4));
			for (int p = 0; p < panes; p++)
			{
				int k = Mathf.FloorToInt(R(0, n));
				int m = (k + 1) % n;
				float t0 = R(0.02f, 0.1f), t1 = Hoops[0] - 0.02f;
				Vector3 a = Point(k, t0), b = Point(m, t0), c = Point(m, t1), d = Point(k, t1);
				Vector3 outward = (a + c) / 2;
				outward.y = 0;
				if (Chance(0.5f))
				{
					w.Slab(new[] { a, b, c, d }, outward, 0.04f, Glass, RuinWriter.Plain, 0.02f);
				}
				else
				{
					w.Slab(new[] { a, b, Vector3.Lerp(b, c, R(0.3f, 0.8f)) }, outward, 0.04f, Glass, RuinWriter.Plain, 0.02f);
				}
			}

			// The wall round the foot, a little inside the footings, in pieces; gates at the four quarters
			float wallR = radius - 5;
			int pieces = Mathf.RoundToInt(2 * Mathf.PI * wallR / 3);
			for (int p = 0; p < pieces; p++)
			{
				float a0 = p * 2 * Mathf.PI / pieces, a1 = (p + 1) * 2 * Mathf.PI / pieces;
				float am = (a0 + a1) / 2;
				float quarter = Mathf.Repeat(am, Mathf.PI / 2);
				if (quarter < 0.04f || quarter > Mathf.PI / 2 - 0.04f)
				{
					continue;
				}
				Vector2 p0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * wallR, p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * wallR;
				float g = Mathf.Min(Ground(p0.x, p0.y), Ground(p1.x, p1.y));
				if (Chance(0.18f))
				{
					rubble.Add(new Vector3((p0.x + p1.x) / 2, Ground((p0.x + p1.x) / 2, (p0.y + p1.y) / 2), (p0.y + p1.y) / 2));
					continue;
				}
				float h = Chance(0.25f) ? R(0.5f, 1.2f) : R(1.8f, 2.8f);
				Vector2 dir = (p1 - p0).normalized;
				Vector3 right = new Vector3(dir.x, 0, dir.y);
				Vector3 centre = new Vector3((p0.x + p1.x) / 2, g - 0.6f + (h + 0.6f) / 2, (p0.y + p1.y) / 2);
				Vector3 half = new Vector3((p1 - p0).magnitude / 2 + 0.05f, (h + 0.6f) / 2, 0.6f);
				Color stone = Color.Lerp(RuinWallNode.StoneLight, RuinWallNode.StoneDark, R(0.2f, 0.7f));
				w.Box(centre, right, Vector3.up, half, stone, Color.Lerp(stone, RuinWriter.Weathering, R(0.3f, 0.8f)));
				if (h > 1)
				{
					w.Collide($"Wall {p + 1}", centre, right, Vector3.up, half);
				}
			}

			// The middle: a dry round basin and its toppled column
			float bg = Ground(0, 0);
			const int BasinSides = 16;
			for (int s = 0; s < BasinSides; s++)
			{
				float a0 = s * 2 * Mathf.PI / BasinSides, a1 = (s + 1) * 2 * Mathf.PI / BasinSides;
				Vector2 p0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 8, p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 8;
				Vector2 dir = (p1 - p0).normalized;
				Vector3 centre = new Vector3((p0.x + p1.x) / 2, bg + 0.1f, (p0.y + p1.y) / 2);
				Vector3 half = new Vector3((p1 - p0).magnitude / 2 + 0.05f, 0.6f, 0.4f);
				w.Box(centre, new Vector3(dir.x, 0, dir.y), Vector3.up, half, RuinWallNode.StoneLight, Color.Lerp(RuinWallNode.StoneLight, RuinWallNode.Lichen, 0.5f));
				w.Collide($"Basin {s + 1}", centre, new Vector3(dir.x, 0, dir.y), Vector3.up, half);
			}
			float fall = R(0, Mathf.PI * 2);
			Vector3 c0 = new Vector3(0, bg + 0.8f, 0), c1 = c0 + new Vector3(Mathf.Cos(fall), 0, Mathf.Sin(fall)) * 7;
			c1.y = Mathf.Max(bg + 0.8f, Ground(c1.x, c1.z) + 0.8f);
			w.Beam(c0, c1, 1.4f, RuinWallNode.StoneLight, "Toppled column");
			w.Block(new Vector3(-1.2f, bg - 0.5f, -1.2f), new Vector3(1.2f, bg + 1.4f, 1.2f), RuinWallNode.StoneDark, Color.Lerp(RuinWallNode.StoneDark, RuinWriter.Weathering, 0.6f));

			ctx.Set("Mesh", w.Geometry());
			ctx.Set("Rubble", new Geometry { Points = rubble });
		}
	}
}
