using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A launch gantry from the rocket age before the elevator, its pad centred on the origin on the Ground (a mesh in
	/// the same frame; none: flat at 0): a raised hardstand Pad Size square, its top just over the highest ground under
	/// it, cracked into slabs, a few gone, weathered, round a blast pit going down 9 m; a rusted square
	/// lattice tower Height tall on its base block at the pad's -z edge, its levels braced, platforms every third level,
	/// a lightning mast on top, two service arms swung out over the pit and a third fallen across the pad; and the
	/// crawlerway, two gravel lanes running Crawlerway metres off along +x from a ramp down off the pad, following the
	/// ground, weathered. Nothing grows on it (Majeric, 2026-10-08: the ruins are looked after). Rubble: spalled
	/// concrete round the pad and the tower's foot. Colliders: the pad round
	/// the pit, the pit's floor, the tower's base, legs and platforms, the fallen arm.
	[GeoNode("Ruins/Launch Gantry")]
	public class GantryNode : GeoNode
	{
		public static readonly Color Concrete = new(0.72f, 0.71f, 0.67f);
		public static readonly Color Grout = new(0.30f, 0.30f, 0.28f);
		public static readonly Color Scorch = new(0.24f, 0.22f, 0.21f);
		public static readonly Color Rust = new(0.50f, 0.28f, 0.17f);
		public static readonly Color RustDark = new(0.36f, 0.22f, 0.15f);
		public static readonly Color OldPaint = new(0.66f, 0.34f, 0.22f);
		public static readonly Color Gravel = new(0.60f, 0.58f, 0.53f);

		/// The tower's side, a level's height, the slabs' size, the blast pit's half sizes and depth (m)
		private const float Side = 8, Level = 6, Slab = 4, PitX = 5, PitZ = 7, PitDepth = 9;

		public override void Define()
		{
			InGeometry("Ground");
			InFloat("Height", 80);
			InFloat("Pad Size", 56);
			InFloat("Crawlerway", 200);
			InInt("Seed");
			InBool("Colliders", true);
			OutGeometry("Mesh");
			OutGeometry("Rubble");
		}

		public override void Run(NodeContext ctx)
		{
			float height = Mathf.Max(30, ctx.Float("Height"));
			float half = Mathf.Max(30, ctx.Float("Pad Size")) / 2;
			float crawl = Mathf.Max(0, ctx.Float("Crawlerway"));
			int seed = ctx.Int("Seed");
			WayNode.GroundSampler ground = new WayNode.GroundSampler(ctx);
			RuinWriter w = new RuinWriter(ctx.Bool("Colliders"));
			PointCloud rubble = new PointCloud();
			int draw = 0;
			float R(float a, float b) => GeoRandom.Range(draw++, seed, a, b, 51);
			bool Chance(float p) => R(0, 1) < p;
			float Ground(float x, float z) => ground.Height(new Vector2(x, z), 0);

			// ---- the pad: its top just over the highest ground under it, down to below the lowest
			float high = float.MinValue, low = float.MaxValue;
			for (float x = -half; x <= half + 0.01f; x += half / 4)
			{
				for (float z = -half; z <= half + 0.01f; z += half / 4)
				{
					float y = Ground(x, z);
					high = Mathf.Max(high, y);
					low = Mathf.Min(low, y);
				}
			}
			float top = high + 0.5f;
			float baseY = top - 0.15f;
			float foot = low - 1.2f;
			// The plinth in four blocks round the pit
			(Vector3 min, Vector3 max)[] blocks =
			{
				(new Vector3(-half, foot, -half), new Vector3(half, baseY, -PitZ)),
				(new Vector3(-half, foot, PitZ), new Vector3(half, baseY, half)),
				(new Vector3(-half, foot, -PitZ), new Vector3(-PitX, baseY, PitZ)),
				(new Vector3(PitX, foot, -PitZ), new Vector3(half, baseY, PitZ)),
			};
			for (int k = 0; k < blocks.Length; k++)
			{
				w.Block(blocks[k].min, blocks[k].max, RuinWriter.Shade(Concrete, 0.88f), Grout);
				w.Collide($"Pad {k + 1}", blocks[k].min, blocks[k].max + new Vector3(0, 0.15f, 0));
			}

			// The slabs, cracked apart, a little askew, weathered; a few gone, the plinth's grout showing
			int cells = Mathf.RoundToInt(2 * half / Slab);
			float cell = 2 * half / cells;
			for (int i = 0; i < cells; i++)
			{
				for (int j = 0; j < cells; j++)
				{
					float x0 = -half + i * cell, z0 = -half + j * cell;
					float cx = x0 + cell / 2, cz = z0 + cell / 2;
					if (Mathf.Abs(cx) < PitX && Mathf.Abs(cz) < PitZ)
					{
						continue;
					}
					float roll = R(0, 1);
					if (roll < 0.07f)
					{
						continue;
					}
					bool weathered = roll < 0.3f;
					Color colour = weathered ? Color.Lerp(Concrete, RuinWriter.Weathering, R(0.2f, 0.4f)) : RuinWriter.Shade(Concrete, R(0.86f, 1.04f));
					float lift = R(-0.04f, 0.06f);
					float g = R(0.06f, 0.14f);
					Vector3 c = new Vector3(cx, baseY + 0.075f + lift, cz);
					RuinWriter.Tipped(R(-1.5f, 1.5f), R(-0.6f, 0.6f), R(-0.6f, 0.6f), out Vector3 right, out Vector3 up);
					w.Box(c, right, up, new Vector3(cell / 2 - g, 0.075f, cell / 2 - g), RuinWriter.Shade(Concrete, 0.8f), colour);
				}
			}

			// The blast pit: scorched walls down to a scorched floor
			float pitFloor = top - PitDepth;
			Vector3[] rim = { new(-PitX, top, -PitZ), new(PitX, top, -PitZ), new(PitX, top, PitZ), new(-PitX, top, PitZ) };
			for (int k = 0; k < 4; k++)
			{
				Vector3 a = rim[k], b = rim[(k + 1) % 4];
				Vector3 inward = -((a + b) / 2 - new Vector3(0, top, 0));
				w.Polygon(new[] { a, b, new Vector3(b.x, pitFloor, b.z), new Vector3(a.x, pitFloor, a.z) }, new Vector3(inward.x, 0, inward.z),
					Color.Lerp(Scorch, Concrete, R(0, 0.35f)));
			}
			w.Polygon(new[] { new Vector3(-PitX, pitFloor, -PitZ), new Vector3(PitX, pitFloor, -PitZ), new Vector3(PitX, pitFloor, PitZ), new Vector3(-PitX, pitFloor, PitZ) },
				Vector3.up, Color.Lerp(Scorch, Concrete, 0.3f), RuinWriter.Stone);
			w.Collide("Pit floor", new Vector3(-PitX, pitFloor - 1, -PitZ), new Vector3(PitX, pitFloor, PitZ));
			// The flame deflector: a wedge across the pit's floor, rusted
			w.Polygon(new[] { new Vector3(-PitX, pitFloor, -PitZ * 0.6f), new Vector3(PitX, pitFloor, -PitZ * 0.6f), new Vector3(PitX, pitFloor + 4, 0), new Vector3(-PitX, pitFloor + 4, 0) },
				new Vector3(0, 1, -1), RustDark, RuinWriter.Stone);
			w.Polygon(new[] { new Vector3(-PitX, pitFloor, PitZ * 0.6f), new Vector3(PitX, pitFloor, PitZ * 0.6f), new Vector3(PitX, pitFloor + 4, 0), new Vector3(-PitX, pitFloor + 4, 0) },
				new Vector3(0, 1, 1), Rust, RuinWriter.Stone);

			// ---- the tower on its base block at the pad's -z edge
			float tz = -PitZ - 2 - Side / 2;
			Vector3 tc = new Vector3(0, top, tz);
			w.Block(new Vector3(-Side / 2 - 2, top - 0.2f, tz - Side / 2 - 2), new Vector3(Side / 2 + 2, top + 1.2f, tz + Side / 2 + 2), Concrete,
				Color.Lerp(Concrete, RuinWallNode.Lichen, 0.4f));
			w.Collide("Tower base", new Vector3(-Side / 2 - 2, top - 0.2f, tz - Side / 2 - 2), new Vector3(Side / 2 + 2, top + 1.2f, tz + Side / 2 + 2));
			float t0 = top + 1.2f;
			int levels = Mathf.Max(3, Mathf.RoundToInt((height - 1.2f) / Level));
			float lh = (height - 1.2f) / levels;
			Vector3 Leg(int corner, float y)
			{
				float sx = corner == 0 || corner == 3 ? -1 : 1, sz = corner < 2 ? -1 : 1;
				return new Vector3(sx * Side / 2, y, tz + sz * Side / 2);
			}
			Color Steel() => R(0, 1) < 0.15f ? OldPaint : Color.Lerp(Rust, RustDark, R(0, 1));
			for (int corner = 0; corner < 4; corner++)
			{
				w.Beam(Leg(corner, t0), Leg(corner, t0 + height - 1.2f), 0.55f, Steel());
				Vector3 lc = Leg(corner, t0 + (height - 1.2f) / 2);
				w.Collide($"Tower leg {corner + 1}", new Vector3(lc.x - 0.3f, t0, lc.z - 0.3f), new Vector3(lc.x + 0.3f, t0 + height - 1.2f, lc.z + 0.3f));
			}
			for (int l = 0; l < levels; l++)
			{
				float y0 = t0 + l * lh, y1 = y0 + lh;
				// Higher up, more of the bracing has rusted through and gone
				float gone = Mathf.Lerp(0.02f, 0.22f, l / (float)levels);
				for (int f = 0; f < 4; f++)
				{
					int g2 = (f + 1) % 4;
					if (!Chance(gone))
					{
						w.Beam(Leg(f, y1), Leg(g2, y1), 0.3f, Steel());
					}
					if (!Chance(gone))
					{
						w.Beam(Leg(f, y0), Leg(g2, y1), 0.22f, Steel());
					}
					if (!Chance(gone))
					{
						// Some diagonals broken off half way
						Vector3 a = Leg(g2, y0), b = Leg(f, y1);
						w.Beam(a, Chance(0.15f) ? Vector3.Lerp(a, b, R(0.35f, 0.65f)) : b, 0.22f, Steel());
					}
				}
				// A grating platform every third level
				if (l % 3 == 2)
				{
					Vector3 min = new Vector3(-Side / 2, y1 - 0.2f, tz - Side / 2), max = new Vector3(Side / 2, y1, tz + Side / 2);
					w.Block(min, max, RustDark, Color.Lerp(RustDark, Rust, 0.5f));
					w.Collide($"Tower platform {l / 3 + 1}", min, max);
				}
			}
			// The lightning mast over the top
			float roof = t0 + height - 1.2f;
			w.Beam(new Vector3(0, roof, tz), new Vector3(0, roof + 14, tz), 0.35f, RustDark);
			w.Beam(Leg(0, roof), new Vector3(0, roof + 4, tz), 0.2f, RustDark);
			w.Beam(Leg(2, roof), new Vector3(0, roof + 4, tz), 0.2f, RustDark);

			// ---- the service arms: two swung out over the pit, one fallen across the pad
			foreach (float at in new[] { 0.55f, 0.76f })
			{
				float y = t0 + (height - 1.2f) * at;
				Vector3 a = new Vector3(0, y, tz + Side / 2), b = new Vector3(R(-1.5f, 1.5f), y - R(0, 1.5f), PitZ - 1);
				Arm(w, a, b, Steel(), false, "");
				w.Block(new Vector3(b.x - 1.6f, b.y - 1.4f, b.z - 2.5f), new Vector3(b.x + 1.6f, b.y + 1.4f, b.z), Color.Lerp(OldPaint, Concrete, 0.4f), RustDark);
			}
			{
				Vector3 a = new Vector3(Side / 2 + 1, top + 1.2f, tz + 2), knee = new Vector3(Side / 2 + 9, top + 0.9f, tz + 9), b = new Vector3(Side / 2 + 13, top + 0.4f, tz + 20);
				Arm(w, a, knee, RustDark, true, "Fallen arm 1");
				Arm(w, knee, b, Rust, true, "Fallen arm 2");
				for (int k = 0; k < 6; k++)
				{
					Vector3 p = Vector3.Lerp(a, b, R(0, 1)) + new Vector3(R(-3, 3), 0, R(-3, 3));
					rubble.Add(new Vector3(p.x, top, p.z));
				}
			}

			// ---- spalled concrete round the pad's edges and the tower's foot
			int spalls = 30 + Mathf.FloorToInt(R(0, 20));
			for (int k = 0; k < spalls; k++)
			{
				float a = R(0, Mathf.PI * 2);
				float x = Mathf.Clamp(Mathf.Cos(a) * half * 1.4f, -half - 4, half + 4) + R(-2, 2), z = Mathf.Clamp(Mathf.Sin(a) * half * 1.4f, -half - 4, half + 4) + R(-2, 2);
				rubble.Add(new Vector3(x, Mathf.Abs(x) < half && Mathf.Abs(z) < half ? top : Ground(x, z), z));
			}

			// ---- the crawlerway: two lanes off along +x, down a ramp from the pad, following the ground, weathered further out
			if (crawl > 0)
			{
				const float LaneHalf = 3.2f, Median = 3.5f, Seg = 8, Ramp = 32;
				int segs = Mathf.CeilToInt(crawl / Seg);
				foreach (float lane in new[] { -1f, 1f })
				{
					float zc = lane * (Median + LaneHalf);
					for (int s = 0; s < segs; s++)
					{
						float xa = half + s * Seg, xb = xa + Seg;
						float Y(float x)
						{
							float g = Ground(x, zc) + 0.15f;
							float t = Mathf.Clamp01((x - half) / Ramp);
							return Mathf.Lerp(top, g, Mathf.SmoothStep(0, 1, t));
						}
						float ya = Y(xa), yb = Y(xb);
						float along = s / (float)segs;
						bool weathered = R(0, 1) < 0.25f + 0.6f * along;
						Color colour = weathered ? Color.Lerp(Gravel, RuinWriter.Weathering, R(0.15f, 0.35f)) : RuinWriter.Shade(Gravel, R(0.88f, 1.05f));
						Vector3[] q = { new(xa, ya, zc - LaneHalf), new(xb, yb, zc - LaneHalf), new(xb, yb, zc + LaneHalf), new(xa, ya, zc + LaneHalf) };
						w.Polygon(q, Vector3.up, colour, RuinWriter.Stone);
						// Kerbs down to the ground on both edges, so a lane never floats
						foreach (float e in new[] { -1f, 1f })
						{
							float ze = zc + e * LaneHalf;
							w.Polygon(new[] { new Vector3(xa, ya, ze), new Vector3(xb, yb, ze), new Vector3(xb, Ground(xb, ze) - 0.3f, ze), new Vector3(xa, Ground(xa, ze) - 0.3f, ze) },
								new Vector3(0, 0, e), RuinWriter.Shade(Gravel, 0.8f));
						}
						if (xa < half + Ramp)
						{
							w.Collide($"Crawlerway ramp {(lane < 0 ? 1 : 2)}.{s + 1}", (q[0] + q[2]) / 2 - new Vector3(0, 0.3f, 0), new Vector3(xb - xa, yb - ya, 0).normalized, Vector3.Cross(Vector3.forward, new Vector3(xb - xa, yb - ya, 0).normalized),
								new Vector3(Seg / 2 + 0.1f, 0.3f, LaneHalf));
						}
					}
				}
			}

			ctx.Set("Mesh", w.Geometry());
			ctx.Set("Rubble", new Geometry { Points = rubble });
		}

		/// A service arm's truss from a to b: two chords and their zigzag, a collider along it if named
		private static void Arm(RuinWriter w, Vector3 a, Vector3 b, Color colour, bool fallen, string collider)
		{
			Vector3 along = (b - a).normalized;
			Vector3 side = Vector3.Cross(Vector3.up, along).normalized * 0.9f;
			Vector3 lift = Vector3.up * (fallen ? 0.5f : 1.4f);
			w.Beam(a - side, b - side, 0.22f, colour);
			w.Beam(a + side + lift, b + side + lift, 0.22f, colour);
			int bays = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / 2));
			for (int k = 0; k < bays; k++)
			{
				Vector3 p = Vector3.Lerp(a, b, k / (float)bays), q = Vector3.Lerp(a, b, (k + 1) / (float)bays);
				w.Beam(p - side, q + side + lift, 0.14f, colour);
			}
			if (fallen && collider != "")
			{
				Vector3 up = Vector3.Cross(along, Vector3.Cross(Vector3.up, along)).normalized;
				w.Collide(collider, (a + b) / 2 + lift / 2, along, up, new Vector3((b - a).magnitude / 2, 0.6f, 1.0f));
			}
		}
	}
}
