using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A stepped temple pyramid in the rainforest, centred on the origin on the Ground (a mesh in the same frame; none:
	/// flat at 0), its stair up the +z face: Tiers tiers of battered limestone from a square Base wide at the lowest
	/// ground up to the top platform Height over it (a third of the base or so across), each tier's face in blocks,
	/// some slumped or fallen at the corners, its terrace weathered and kept clear (Majeric, 2026-10-08: the ruins are
	/// looked after, nothing grows on them); a stair of even steps between two sloping balustrades from the ground to the top tier,
	/// a few steps broken; on the platform a shrine with three doorways under a flat roof and a pierced roof comb over
	/// its back, the comb's top broken and a corner of the shrine fallen. Rubble: the fallen casing round the foot, on
	/// the terraces and the platform. Colliders: a box for every tier (its terrace on top), the stair's slope, its top
	/// landing, the balustrades, the platform, the shrine's walls and roof.
	[GeoNode("Ruins/Step Pyramid")]
	public class PyramidNode : GeoNode
	{
		public static readonly Color Limestone = new(0.75f, 0.71f, 0.61f);
		public static readonly Color Weathered = new(0.57f, 0.56f, 0.50f);
		public static readonly Color Stained = new(0.43f, 0.43f, 0.38f);
		public static readonly Color Opening = new(0.11f, 0.11f, 0.09f);

		/// How much of a tier's inset its face leans (the rest is its terrace), the face blocks' length (m), how deep the
		/// lowest tier goes into the ground
		private const float Lean = 0.35f, BlockLength = 6, Sink = 1.2f;
		/// The stair: its width, its steps' tread (and rise, about the same: 45 degrees), the balustrades' width
		private const float StairWide = 9, Tread = 0.33f, Balustrade = 1.2f;

		public override void Define()
		{
			InGeometry("Ground");
			InFloat("Height", 36);
			InFloat("Base", 72);
			InInt("Tiers", 9);
			InInt("Seed");
			InBool("Colliders", true);
			InInt("Part", -1);
			OutGeometry("Mesh");
			OutGeometry("Rubble");
			OutGeometry("Rubble On");
		}

		public override void Run(NodeContext ctx)
		{
			float height = Mathf.Clamp(ctx.Float("Height"), 12, 70);
			float half0 = Mathf.Clamp(ctx.Float("Base"), 30, 140) / 2;
			int tiers = Mathf.Clamp(ctx.Int("Tiers"), 3, 14);
			int seed = ctx.Int("Seed");
			WayNode.GroundSampler ground = new WayNode.GroundSampler(ctx);
			RuinWriter w = new RuinWriter(ctx.Bool("Colliders")) { Wanted = ctx.Int("Part") };
			PointCloud rubble = new PointCloud(), rubbleOn = new PointCloud();
			int draw = 0;
			float R(float a, float b) => GeoRandom.Range(draw++, seed, a, b, 101);
			bool Chance(float p) => R(0, 1) < p;
			float Ground(float x, float z) => ground.Height(new Vector2(x, z), 0);

			// The base on the lowest ground under the footprint
			float low = float.MaxValue;
			for (int j = -2; j <= 2; j++)
			{
				for (int i = -2; i <= 2; i++)
				{
					low = Mathf.Min(low, Ground(i * half0 / 2, j * half0 / 2));
				}
			}
			float baseY = low - Sink;
			float topHalf = Mathf.Max(6, half0 * 0.25f);
			float inset = (half0 - topHalf) / tiers, th = (height + Sink) / tiers;
			float lean = inset * Lean;
			float topY = baseY + height + Sink;
			float S(int k) => half0 - k * inset;
			float Y(int k) => baseY + k * th;

			Color Face(int k)
			{
				Color c = Color.Lerp(Limestone, Weathered, R(0, 0.7f));
				// Damp staining low down, more on the lower tiers
				float damp = Mathf.Clamp01(1.1f - k / (float)tiers) * R(0, 0.8f);
				return Chance(0.12f) ? Color.Lerp(c, Stained, R(0.4f, 0.8f)) : Color.Lerp(c, RuinWriter.Weathering, damp * 0.4f);
			}
			Color Terrace() => Color.Lerp(Color.Lerp(Limestone, RuinWriter.Weathering, R(0.15f, 0.4f)), RuinWallNode.Lichen, R(0, 0.3f));

			// The four faces' frames: outward and along (along x outward cross up)
			Vector2[] outs = { new(0, 1), new(1, 0), new(0, -1), new(-1, 0) };

			// ---- the tiers, face by face in blocks mitred at the corners
			for (int k = 0; k < tiers; k++)
			{
				float s0 = S(k), s1 = S(k + 1), sTop = s0 - lean;
				float yb = k == 0 ? baseY - 0.5f : Y(k), yt = Y(k + 1);
				for (int f = 0; f < 4; f++)
				{
					Vector2 n = outs[f], t = new Vector2(n.y, -n.x);
					int blocks = Mathf.Max(3, Mathf.RoundToInt(2 * s0 / BlockLength));
					for (int b = 0; b < blocks; b++)
					{
						float u0 = -1 + 2f * b / blocks, u1 = -1 + 2f * (b + 1) / blocks;
						bool corner = b == 0 || b == blocks - 1;
						bool front = f == 0 && Mathf.Abs((u0 + u1) / 2 * s0) < StairWide / 2 + Balustrade;
						// Fallen at the corners now and then, slumped here and there; settled a little everywhere
						float drop = corner && Chance(0.3f) ? R(0.8f, th * 0.7f) : Chance(0.08f) ? R(0.5f, 1.6f) : R(0, 0.25f);
						if (front)
						{
							drop = 0;
						}
						float top = yt - drop;
						Vector3 P(float u, float s, float y) => new(n.x * s + t.x * u * s, y, n.y * s + t.y * u * s);
						// The face leans in from s0 at the foot to sTop at the tier's top; a lowered block's top is lower on it
						float sAt = Mathf.Lerp(s0, sTop, (top - yb) / (yt - yb));
						Vector3[] c =
						{
							P(u0, s0, yb), P(u1, s0, yb), P(u1, s1, yb), P(u0, s1, yb),
							P(u0, sAt, top), P(u1, sAt, top), P(u1, s1, top), P(u0, s1, top),
						};
						RuinParts.Hexa(w, c, Face(k), Terrace());
						if (drop > 0.5f && !front)
						{
							for (int q = 0; q < 2; q++)
							{
								float u = R(u0, u1);
								Vector2 at = n * (s0 + R(1, 6)) + t * (u * s0);
								if (k == 0)
								{
									rubble.Add(new Vector3(at.x, Ground(at.x, at.y), at.y));
								}
								else
								{
									rubbleOn.Add(new Vector3(at.x, Y(Mathf.Max(0, k - 1)) + th, at.y));
								}
							}
						}
					}
				}
				// The tier's collider: its terrace on top, its sides at the middle of the face's lean
				float hs = s0 - lean / 2;
				w.Collide($"Tier {k + 1}", new Vector3(0, (yb + yt) / 2, 0), Vector3.right, Vector3.up, new Vector3(hs, (yt - yb) / 2, hs));
			}

			// ---- the top platform, paved over the last tier
			float pl = S(tiers);
			w.Block(new Vector3(-pl, topY - 1, -pl), new Vector3(pl, topY, pl), Weathered, Color.Lerp(Limestone, RuinWallNode.Lichen, 0.45f));
			w.Collide("Platform", new Vector3(-pl, topY - 1, -pl), new Vector3(pl, topY, pl));

			// ---- the stair up the +z face, from the ground to the top tier's edge, and its balustrades
			float stairTopZ = pl + inset;
			// Where the stair meets the ground: about as far out as it rises
			float footZ = stairTopZ + (topY - Ground(0, half0)) * 1.0f;
			for (int q = 0; q < 3; q++)
			{
				footZ = stairTopZ + (topY - Ground(0, footZ)) * 1.0f;
			}
			float footY = Ground(0, footZ);
			Color stairStone = Color.Lerp(Limestone, Weathered, 0.35f);
			RuinParts.Flight(w, "Stair", new Vector3(0, footY, footZ), new Vector3(0, topY, stairTopZ), StairWide, Tread, Ground, stairStone,
				Color.Lerp(Limestone, RuinWallNode.Lichen, 0.35f));
			// The landing at its top, over the top tier's lean
			w.Block(new Vector3(-StairWide / 2, topY - th, pl - 0.5f), new Vector3(StairWide / 2, topY, stairTopZ + 0.2f), stairStone, Color.Lerp(Limestone, RuinWallNode.Lichen, 0.3f));
			w.Collide("Stair landing", new Vector3(-StairWide / 2, topY - th, pl - 0.5f), new Vector3(StairWide / 2, topY, stairTopZ + 0.2f));
			// Broken steps: a fallen block or two on them, never a gap (the stair stays walkable)
			for (int q = 0; q < 5; q++)
			{
				float along = R(0.1f, 0.8f);
				Vector3 at = Vector3.Lerp(new Vector3(0, footY, footZ), new Vector3(0, topY, stairTopZ), along) + new Vector3(R(-3, 3), 0.15f, 0);
				rubbleOn.Add(at);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				float x0 = side * StairWide / 2, x1 = side * (StairWide / 2 + Balustrade);
				float xa = Mathf.Min(x0, x1), xb = Mathf.Max(x0, x1);
				float lift = 0.6f;
				float gf = Mathf.Min(Ground(xa, footZ), Ground(xb, footZ));
				Vector3[] c =
				{
					new(xa, gf - 1, footZ + 0.4f), new(xb, gf - 1, footZ + 0.4f), new(xb, topY - th, stairTopZ), new(xa, topY - th, stairTopZ),
					new(xa, footY + lift, footZ + 0.4f), new(xb, footY + lift, footZ + 0.4f), new(xb, topY + lift, stairTopZ), new(xa, topY + lift, stairTopZ),
				};
				RuinParts.Hexa(w, c, Color.Lerp(Limestone, Weathered, R(0.2f, 0.6f)), Color.Lerp(Limestone, RuinWriter.Weathering, R(0.15f, 0.35f)));
				RuinParts.Slope(w, $"Balustrade {(side < 0 ? 1 : 2)}", new Vector3((xa + xb) / 2, footY + lift, footZ + 0.4f), new Vector3((xa + xb) / 2, topY + lift, stairTopZ), Balustrade);
			}

			// ---- the shrine on the platform: walls in pieces, three doorways at the front, a flat roof, the roof comb
			{
				const float Hx = 5.5f, Hz = 4, Thick = 1, Wall = 6, Door = 1.4f, DoorHigh = 3.2f;
				float cz = -pl * 0.25f;
				float y0 = topY;
				int corner = Mathf.FloorToInt(R(0, 2));
				Vector2[] k4 = { new(-Hx, cz - Hz), new(Hx, cz - Hz), new(Hx, cz + Hz), new(-Hx, cz + Hz) };
				Color lime = Color.Lerp(Limestone, Weathered, 0.25f);
				for (int side = 0; side < 4; side++)
				{
					Vector2 a = k4[side], b = k4[(side + 1) % 4];
					Vector2 dir = (b - a).normalized;
					Vector2 outward = new Vector2(dir.y, -dir.x);
					if (Vector2.Dot(outward, (a + b) / 2 - new Vector2(0, cz)) < 0)
					{
						outward = -outward;
					}
					// The back and front run through the corners; the sides stop against them (overlapping there, a side's
					// corner and a back piece's lined up and welded, and the shell was no longer closed)
					float reach = side % 2 == 0 ? Thick / 2 : -Thick / 2;
					a += -outward * (Thick / 2) - dir * reach;
					b += -outward * (Thick / 2) + dir * reach;
					float length = (b - a).magnitude;
					// The front in seven, so its three doorways each take one
					int pieces = side == 2 ? 7 : Mathf.RoundToInt(length / 1.6f);
					for (int p = 0; p < pieces; p++)
					{
						float t0 = p / (float)pieces, t1 = (p + 1) / (float)pieces;
						Vector2 p0 = Vector2.Lerp(a, b, t0), p1 = Vector2.Lerp(a, b, t1);
						float mid = ((t0 + t1) / 2 - 0.5f) * length;
						bool front = side == 2;
						// Three doorways in the front, at the middle and a third out either way
						bool door = front && (Mathf.Abs(mid) < Door / 2 + 0.2f || Mathf.Abs(Mathf.Abs(mid) - 3.4f) < Door / 2 + 0.2f);
						// The fallen corner: the front's first or last pieces down low
						bool fallen = front && p == (corner == 0 ? 0 : pieces - 1);
						float top = fallen ? y0 + R(0.4f, 1.6f) : y0 + Wall;
						float foot = door ? y0 + DoorHigh : y0 - 0.2f;
						RuinParts.Piece(w, p0, p1, outward, Thick, foot, top, 0, 0, lime, R(0, 1));
						RuinParts.PieceCollider(w, $"Shrine wall {side + 1}.{p + 1}", p0, p1, Thick, foot, top);
						if (door)
						{
							// The lintel's underside, dark
							Vector2 o = outward * (Thick / 2);
							float y = y0 + DoorHigh - 0.01f;
							w.Slab(new[] { new Vector3(p0.x + o.x, y, p0.y + o.y), new Vector3(p1.x + o.x, y, p1.y + o.y), new Vector3(p1.x - o.x, y, p1.y - o.y),
								new Vector3(p0.x - o.x, y, p0.y - o.y) }, Vector3.down, 0.02f, Opening);
						}
						if (fallen)
						{
							for (int q = 0; q < 3; q++)
							{
								rubbleOn.Add(new Vector3(p0.x + R(-1, 1), y0, p0.y + outward.y * R(1, 3)));
							}
						}
					}
				}
				// The roof: four slabs over the quarters, the one over the fallen corner gone; their undersides dark
				for (int q = 0; q < 4; q++)
				{
					bool left = q % 2 == 0, back = q < 2;
					if (!back && left == (corner == 0))
					{
						continue;
					}
					float xa = left ? -Hx : 0, xb = left ? 0 : Hx, za = back ? cz - Hz : cz, zb = back ? cz : cz + Hz;
					Vector3 min = new Vector3(xa - 0.2f, y0 + Wall, za - 0.2f), max = new Vector3(xb + 0.2f, y0 + Wall + 0.7f, zb + 0.2f);
					w.Block(min, max, lime, Color.Lerp(Limestone, RuinWriter.Weathering, R(0.2f, 0.4f)));
					w.Slab(new[] { new Vector3(xa, y0 + Wall - 0.01f, za), new Vector3(xb, y0 + Wall - 0.01f, za), new Vector3(xb, y0 + Wall - 0.01f, zb),
						new Vector3(xa, y0 + Wall - 0.01f, zb) }, Vector3.down, 0.02f, Opening);
					w.Collide($"Shrine roof {q + 1}", min, max);
				}
				// The roof comb over the back half: posts and bands, pierced, its top broken
				float combY = y0 + Wall + 0.7f, combZ = cz - Hz * 0.4f;
				const int Posts = 7;
				float combHigh = R(5, 6.5f);
				for (int p = 0; p < Posts; p++)
				{
					float x = Mathf.Lerp(-Hx + 0.8f, Hx - 0.8f, p / (float)(Posts - 1));
					float top = combY + combHigh * (Mathf.Abs(p - Posts / 2) < 2 ? R(0.7f, 1) : R(0.35f, 0.9f));
					w.Block(new Vector3(x - 0.35f, combY, combZ - 0.5f), new Vector3(x + 0.35f, top, combZ + 0.5f), lime, Color.Lerp(lime, RuinWriter.Weathering, 0.35f));
					for (float y = combY + 1.6f; y < top - 0.4f; y += 1.8f)
					{
						if (p < Posts - 1 && Chance(0.8f))
						{
							float x1 = Mathf.Lerp(-Hx + 0.8f, Hx - 0.8f, (p + 1) / (float)(Posts - 1));
							w.Block(new Vector3(x + 0.35f, y, combZ - 0.4f), new Vector3(x1 - 0.35f, y + 0.5f, combZ + 0.4f), lime, Color.Lerp(lime, RuinWallNode.Lichen, 0.4f));
						}
					}
				}
				w.Collide("Roof comb", new Vector3(-Hx + 0.4f, combY, combZ - 0.5f), new Vector3(Hx - 0.4f, combY + combHigh * 0.7f, combZ + 0.5f));
			}

			// ---- the casing fallen round the foot
			for (int q = 0; q < 50; q++)
			{
				int f = Mathf.FloorToInt(R(0, 4));
				Vector2 n = outs[f], t = new Vector2(n.y, -n.x);
				float u = R(-1, 1);
				if (f == 0 && Mathf.Abs(u * half0) < StairWide / 2 + Balustrade + 1)
				{
					continue;
				}
				Vector2 at = n * (half0 + R(0.5f, 9)) + t * (u * half0);
				rubble.Add(new Vector3(at.x, Ground(at.x, at.y), at.y));
			}

			ctx.Set("Mesh", w.Geometry());
			ctx.Set("Rubble", new Geometry { Points = rubble });
			ctx.Set("Rubble On", new Geometry { Points = rubbleOn });
		}
	}
}
