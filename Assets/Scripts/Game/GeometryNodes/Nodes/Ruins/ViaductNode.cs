using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A collapsed stone viaduct along x, centred on the origin, across a valley in the Ground (a mesh in the same
	/// frame; none: flat ground at the origin's level, which is where whoever places it sets the ground, so its
	/// fallen blocks lie on it and its piers reach it): Length between its abutments in round arches of about
	/// Span, its deck at Deck Level (falling away x²/2R with Planet Radius, so it stays level on a planet), Width
	/// across. Tall tapering piers with pilasters and string courses, voussoir rings in their own shades, a weathered
	/// stone deck with broken parapets. A run of Fallen spans over the deepest ground is gone: the piers inside it
	/// broken off low, the deck ends ragged, great pieces of deck and arch lying on the valley floor. Nothing grows on
	/// it (kept clear, as a heritage site is). Rubble: points on the ground for fallen blocks
	/// (under the gap, below the parapets' gaps). Colliders: boxes for the piers, the deck, the arches' haunches,
	/// the parapets, the abutments and the big fallen pieces.
	[GeoNode("Ruins/Viaduct")]
	public class ViaductNode : GeoNode
	{
		public static readonly Color Sandstone = new(0.80f, 0.75f, 0.65f);
		public static readonly Color SandstoneDark = new(0.66f, 0.61f, 0.53f);

		/// The deck slab's thickness, the voussoir ring's depth, the deck's overhang and the pilasters' stand (m)
		public const float DeckThick = 1.0f, Ring = 0.9f, Overhang = 0.3f, Pilaster = 0.35f;

		/// How far the piers and abutments go below the ground, so a slope never shows under them (m)
		public const float Sink = 1.5f;

		/// The arch's segments
		private const int Segments = 12;

		public override void Define()
		{
			InGeometry("Ground");
			InFloat("Length", 220);
			InFloat("Deck Level", 30);
			InFloat("Span", 18);
			InFloat("Width", 7);
			InInt("Fallen", 2);
			InFloat("Planet Radius", 0);
			InInt("Seed");
			InBool("Colliders", true);
			InInt("Part", -1);
			OutGeometry("Mesh");
			OutGeometry("Rubble");
		}

		public override void Run(NodeContext ctx)
		{
			float length = Mathf.Max(20, ctx.Float("Length"));
			float level = ctx.Float("Deck Level");
			int spans = Mathf.Max(2, Mathf.RoundToInt(length / Mathf.Max(8, ctx.Float("Span"))));
			float s = length / spans;
			float hw = Mathf.Max(3, ctx.Float("Width")) / 2;
			float radius = ctx.Float("Planet Radius");
			int seed = ctx.Int("Seed");
			WayNode.GroundSampler ground = new WayNode.GroundSampler(ctx);
			RuinWriter w = new RuinWriter(ctx.Bool("Colliders")) { Wanted = ctx.Int("Part") };
			PointCloud rubble = new PointCloud();
			int draw = 0;
			float R(float a, float b) => GeoRandom.Range(draw++, seed, a, b, 31);
			bool Chance(float p) => R(0, 1) < p;
			float Deck(float x) => level - (radius > 0 ? x * x / (2 * radius) : 0);
			float Ground(float x, float z) => ground.Height(new Vector2(x, z), 0);
			float Lowest(float x, float z, float hx, float hz) =>
				Mathf.Min(Mathf.Min(Ground(x, z), Ground(x - hx, z - hz)), Mathf.Min(Mathf.Min(Ground(x + hx, z - hz), Ground(x - hx, z + hz)), Ground(x + hx, z + hz)));

			float pierW = Mathf.Clamp(s * 0.18f, 2.2f, 3.6f);
			float a = (s - pierW) / 2;
			float x0 = -length / 2;
			float across = hw + Pilaster;
			Color stone = Color.Lerp(Sandstone, SandstoneDark, R(0, 0.5f));
			Color ringStone = RuinWriter.Shade(stone, 0.9f);

			float[] foot = new float[spans + 1];
			for (int i = 0; i <= spans; i++)
			{
				foot[i] = Lowest(x0 + i * s, 0, pierW / 2 + 1, across + 1);
			}

			// The fallen run: Fallen spans together over the deepest ground, never an end span
			int fallen = Mathf.Clamp(ctx.Int("Fallen"), 0, Mathf.Max(0, spans - 2));
			int deepest = 1;
			float depth = float.MinValue;
			for (int j = 1; j < spans - 1; j++)
			{
				float d = Deck(x0 + (j + 0.5f) * s) - Mathf.Min(foot[j], foot[j + 1]);
				if (d > depth)
				{
					depth = d;
					deepest = j;
				}
			}
			int start = Mathf.Clamp(deepest - fallen / 2 + Mathf.RoundToInt(R(-1, 1)), 1, Mathf.Max(1, spans - 1 - fallen));
			bool Gone(int j) => fallen > 0 && j >= start && j < start + fallen;

			// ---- piers and abutments
			for (int i = 0; i <= spans; i++)
			{
				float x = x0 + i * s;
				float top = Deck(x) - DeckThick;
				if (i == 0 || i == spans)
				{
					float outward = i == 0 ? -1 : 1;
					float near = x - outward * pierW / 2, far = x + outward * 9;
					float low = Mathf.Min(Lowest(x + outward * 4.5f, 0, 5, across), foot[i]) - Sink;
					Vector3 min = new Vector3(Mathf.Min(near, far), low, -across);
					Vector3 max = new Vector3(Mathf.Max(near, far), top, across);
					w.Block(min, max, stone, stone);
					w.Collide($"Abutment {(i == 0 ? 1 : 2)}", min, max);
					continue;
				}

				bool stump = Gone(i - 1) && Gone(i);
				float bottom = foot[i] - Sink;
				float height = top - bottom;
				float pierTop = stump ? foot[i] + (top - foot[i]) * R(0.25f, 0.65f) : top;
				Pier(w, x, bottom, pierTop, pierW, across, height * 0.02f, stone, stump, R(0, 1));
				w.Collide($"Pier {i}", new Vector3(x - pierW / 2, bottom, -across), new Vector3(x + pierW / 2, pierTop, across));

				// A string course round the tall ones, a third of the way down from the springing
				float course = top - Ring - a - (top - Ring - a - foot[i]) * 0.35f;
				if (top - foot[i] > 16 && course < pierTop - 1)
				{
					float batter = (pierTop - course) / height * height * 0.02f;
					w.Block(new Vector3(x - pierW / 2 - 0.2f - batter, course, -across - 0.2f - batter), new Vector3(x + pierW / 2 + 0.2f + batter, course + 0.45f, across + 0.2f + batter), ringStone,
						RuinWriter.Shade(Color.Lerp(stone, RuinWriter.Weathering, 0.4f), 1));
				}
			}

			// ---- spans
			for (int j = 0; j < spans; j++)
			{
				float cx = x0 + (j + 0.5f) * s;
				float deckY = Deck(cx);
				float under = deckY - DeckThick;
				if (Gone(j))
				{
					Fallen(w, rubble, cx, s, hw, Ground, stone, seed, ref draw);
					continue;
				}

				// The deck: from pier centre to pier centre, ragged where it meets the fallen run
				float left = cx - s / 2, right = cx + s / 2;
				if (Gone(j - 1))
				{
					left -= R(-0.5f, 1.6f);
				}
				if (Gone(j + 1))
				{
					right += R(-0.5f, 1.6f);
				}
				Color deckTop = Color.Lerp(RuinWriter.Shade(stone, 0.95f), RuinWriter.Weathering, R(0, 0.25f));
				w.Block(new Vector3(left, under, -hw - Overhang), new Vector3(right, deckY, hw + Overhang), stone, deckTop);
				w.Collide($"Deck {j + 1}", new Vector3(left, under, -hw - Overhang), new Vector3(right, deckY, hw + Overhang));
				if (Gone(j - 1) || Gone(j + 1))
				{
					// A stub of half the deck's width reaching a little further into the gap
					float side = Gone(j - 1) ? -1 : 1;
					float edge = side < 0 ? left : right;
					float zc = R(-hw * 0.4f, hw * 0.4f);
					w.Block(new Vector3(Mathf.Min(edge, edge + side * R(0.6f, 1.8f)), under + 0.25f, zc - hw * 0.45f),
						new Vector3(Mathf.Max(edge, edge + side * R(0.6f, 1.8f)), deckY - 0.2f, zc + hw * 0.45f), stone, deckTop);
				}

				// The arch, or a solid wall where the ground comes up close under the deck
				float spring = under - Ring - a;
				float groundMid = Lowest(cx, 0, a * 0.6f, hw);
				if (spring - groundMid < 1.5f)
				{
					float low = Mathf.Min(groundMid, Mathf.Min(foot[j], foot[j + 1])) - Sink;
					w.Block(new Vector3(cx - a, low, -hw), new Vector3(cx + a, under, hw), stone, stone);
					w.Collide($"Arch {j + 1}", new Vector3(cx - a, low, -hw), new Vector3(cx + a, under, hw));
				}
				else
				{
					Arch(w, cx, spring, under, a, hw, stone, ringStone, seed + j);
					// The haunches as five boxes across, each from the arch's highest point under it up to the deck
					float[] bands = { -1, -0.75f, -0.4f, 0.4f, 0.75f, 1 };
					for (int k = 0; k + 1 < bands.Length; k++)
					{
						float inner = Mathf.Min(Mathf.Abs(bands[k]), Mathf.Abs(bands[k + 1]));
						float y = spring + a * Mathf.Sqrt(Mathf.Max(0, 1 - inner * inner));
						w.Collide($"Arch {j + 1} haunch {k + 1}", new Vector3(cx + bands[k] * a, y, -hw), new Vector3(cx + bands[k + 1] * a, under, hw));
					}
				}

				// Parapets: broken lengths of low wall along both edges, a block fallen below now and then
				foreach (float sideZ in new[] { -1f, 1f })
				{
					float z = sideZ * (hw + Overhang - 0.22f);
					int pieces = Mathf.Max(1, Mathf.RoundToInt((right - left) / 2.2f));
					for (int k = 0; k < pieces; k++)
					{
						float p0 = Mathf.Lerp(left, right, k / (float)pieces), p1 = Mathf.Lerp(left, right, (k + 1) / (float)pieces);
						if (Chance(0.3f))
						{
							if (Chance(0.35f))
							{
								float fx = (p0 + p1) / 2 + R(-1, 1), fz = sideZ * (hw + R(1.5f, 5));
								rubble.Add(new Vector3(fx, Ground(fx, fz), fz));
							}
							continue;
						}
						float h = R(0.25f, 1.05f);
						Color top = Chance(0.6f) ? Color.Lerp(stone, RuinWriter.Weathering, R(0.2f, 0.45f)) : Color.Lerp(stone, RuinWallNode.Lichen, 0.4f);
						Vector3 min = new Vector3(p0 + 0.04f, deckY - 0.05f, z - 0.22f), max = new Vector3(p1 - 0.04f, deckY + h, z + 0.22f);
						w.Block(min, max, RuinWriter.Shade(stone, R(0.92f, 1.04f)), top);
						if (h > 0.45f)
						{
							w.Collide($"Parapet {j + 1}.{k + 1}", min, max);
						}
					}
				}
			}

			Geometry mesh = w.Geometry();
			ctx.Set("Mesh", mesh);
			ctx.Set("Rubble", new Geometry { Points = rubble });
		}

		/// A pier tapering from its foot (batter wider each side) up to its top, broken and weathered there if a stump
		private static void Pier(RuinWriter w, float x, float bottom, float top, float width, float across, float batter, Color stone, bool stump, float r)
		{
			float hx = width / 2;
			Vector3[] b = { new(x - hx - batter, bottom, -across - batter), new(x + hx + batter, bottom, -across - batter), new(x + hx + batter, bottom, across + batter), new(x - hx - batter, bottom, across + batter) };
			// A stump breaks on a slant, one corner higher
			float lift = stump ? 1.2f + 1.8f * r : 0;
			Vector3[] t = { new(x - hx, top + lift, -across), new(x + hx, top, -across), new(x + hx, top + lift * 0.4f, across), new(x - hx, top + lift * 0.8f, across) };
			Color shaded = RuinWriter.Shade(stone, 0.95f + 0.08f * r);
			w.Prism(b, t, shaded, stump ? Color.Lerp(stone, RuinWriter.Weathering, 0.5f) : shaded);
		}

		/// A round arch from cx-a to cx+a springing at spring, the ring of voussoirs (each its own shade) out to Ring,
		/// the spandrel walls above it up to the deck's underside, and the soffit under it: each voussoir and the
		/// spandrel over it a closed block through the arch from face to face
		private static void Arch(RuinWriter w, float cx, float spring, float under, float a, float hw, Color stone, Color ringStone, int seed)
		{
			Vector2 P(float r, int k)
			{
				float t = Mathf.PI * (1 - k / (float)Segments);
				return new Vector2(cx + r * Mathf.Cos(t), Mathf.Min(under, spring + r * Mathf.Sin(t)));
			}

			Vector3[] Ring2(Vector2[] outline, float z)
			{
				Vector3[] ring = new Vector3[outline.Length];
				for (int i = 0; i < outline.Length; i++)
				{
					ring[i] = new Vector3(outline[i].x, outline[i].y, z);
				}
				return ring;
			}
			Color soffit = RuinWriter.Shade(ringStone, 0.85f);
			for (int k = 0; k < Segments; k++)
			{
				Vector2 p0 = P(a, k), p1 = P(a, k + 1), q0 = P(a + Ring, k), q1 = P(a + Ring, k + 1);
				Color voussoir = RuinWriter.Shade(ringStone, GeoRandom.Range(k, seed, 0.9f, 1.08f, 33));
				// The voussoir: its faces on the arch's two faces, the soffit under it (p0 to p1)
				Vector2[] stoneOutline = { p0, p1, q1, q0 };
				w.Prism(Ring2(stoneOutline, -hw), Ring2(stoneOutline, hw), voussoir, voussoir, -1, null, new[] { soffit, voussoir, voussoir, voussoir });
				// The spandrel over it, up to the deck's underside
				if (under - Mathf.Max(q0.y, q1.y) > 0.01f)
				{
					Vector2[] wall = { q0, q1, new(q1.x, under), new(q0.x, under) };
					w.Prism(Ring2(wall, -hw), Ring2(wall, hw), stone, stone);
				}
			}
		}

		/// A fallen span: great pieces of deck and arch on the valley floor under it, tipped and half sunk, weathered on
		/// top, and a spill of rubble points round them
		private static void Fallen(RuinWriter w, PointCloud rubble, float cx, float s, float hw, System.Func<float, float, float> ground, Color stone, int seed, ref int draw)
		{
			int id = draw;
			float R(float lo, float hi) => GeoRandom.Range(id++, seed, lo, hi, 35);
			int chunks = 2 + Mathf.FloorToInt(R(0, 3));
			for (int k = 0; k < chunks; k++)
			{
				float x = cx + R(-s * 0.35f, s * 0.35f), z = R(-hw * 0.6f, hw * 0.6f);
				Vector3 half = new Vector3(R(1.5f, 3.2f), R(0.5f, 1.0f), R(1.2f, hw * 0.9f));
				RuinWriter.Tipped(R(-35, 35), R(-25, 25), R(-18, 18), out Vector3 right, out Vector3 up);
				Vector3 centre = new Vector3(x, ground(x, z) + half.y * 0.35f, z);
				Color top = Color.Lerp(stone, RuinWriter.Weathering, R(0.3f, 0.6f));
				w.Box(centre, right, up, half, RuinWriter.Shade(stone, R(0.85f, 1.0f)), top);
				w.Collide($"Fallen piece {k + 1}", centre, right, up, half);
			}

			int blocks = 18 + Mathf.FloorToInt(R(0, 18));
			for (int k = 0; k < blocks; k++)
			{
				float x = cx + R(-s * 0.65f, s * 0.65f), z = R(-hw * 1.6f, hw * 1.6f);
				rubble.Add(new Vector3(x, ground(x, z), z));
			}
			draw = id;
		}
	}
}
