using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A ruined castle on a hilltop, centred on the origin on the Ground (a mesh in the same frame; none: flat at 0),
	/// its gate towards +z: a curtain wall of seven sides about Radius out round the brow, Wall Height over the ground
	/// inside, 2.4 m thick with a wall walk and merlons on its outer edge, its feet sunk into the slope so it stands
	/// tall from below; round towers at the corners, hollow, some fallen to jagged stumps; a breach or two where a run
	/// of the wall has come down; a gatehouse of two square towers over the gate passage, and a ramp descending from it
	/// along +z down the hill (a causeway where the hill falls faster, its end fallen if it never reaches the ground);
	/// a square keep Keep Height tall at the back, one wall broken open; a stair up to the wall walk inside; the court
	/// kept clear and mown, nothing growing on the walls (Majeric, 2026-10-08: the ruins are looked after). Rubble:
	/// blocks down the slopes below the breaches and fallen towers, and round the court. Colliders: boxes for every
	/// wall block, its merlons' parapet, the towers' sides and
	/// decks, the gatehouse, the ramp, the stair and the keep.
	[GeoNode("Ruins/Hill Castle")]
	public class CastleNode : GeoNode
	{
		public static readonly Color Stone = new(0.62f, 0.59f, 0.52f);
		public static readonly Color StoneDeep = new(0.47f, 0.45f, 0.40f);
		public static readonly Color Inside = new(0.53f, 0.50f, 0.45f);
		public static readonly Color Opening = new(0.13f, 0.12f, 0.11f);

		/// The curtain's corners, its thickness, the merlons' height, width and gap, how deep the feet go in
		private const int Corners = 7, TowerSides = 12;
		private const float Batter = 0.025f, WallThick = 2.4f, MerlonHigh = 1.1f, MerlonWide = 0.9f, MerlonGap = 0.8f, MerlonThick = 0.6f, Sink = 1.5f;
		/// The gate passage's width and height, the ramp's width and fall (rise over run), its longest run
		private const float GateWide = 4, GateHigh = 4.5f, RampWide = 4.2f, RampFall = 0.4f, RampLongest = 90;

		public override void Define()
		{
			InGeometry("Ground");
			InFloat("Radius", 30);
			InFloat("Wall Height", 8);
			InFloat("Keep Height", 22);
			InInt("Seed");
			InBool("Colliders", true);
			InInt("Part", -1);
			OutGeometry("Mesh");
			OutGeometry("Rubble");
		}

		/// Where corner k of the curtain stands for a radius (before the seed's jitter): side 0, between corners 0 and 1,
		/// is centred on +z (the gate)
		public static float CornerAngle(int k) => Mathf.PI / 2 + (k - 0.5f) * 2 * Mathf.PI / Corners;

		public override void Run(NodeContext ctx)
		{
			float radius = Mathf.Clamp(ctx.Float("Radius"), 15, 60);
			float wallHeight = Mathf.Clamp(ctx.Float("Wall Height"), 4, 16);
			float keepHeight = Mathf.Clamp(ctx.Float("Keep Height"), 10, 40);
			int seed = ctx.Int("Seed");
			WayNode.GroundSampler ground = new WayNode.GroundSampler(ctx);
			RuinWriter w = new RuinWriter(ctx.Bool("Colliders")) { Wanted = ctx.Int("Part") };
			PointCloud rubble = new PointCloud();
			int draw = 0;
			float R(float a, float b) => GeoRandom.Range(draw++, seed, a, b, 91);
			bool Chance(float p) => R(0, 1) < p;
			float Ground(float x, float z) => ground.Height(new Vector2(x, z), 0);
			Color StoneShade() => Color.Lerp(Stone, StoneDeep, R(0, 0.5f));

			// ---- the curtain's corners, a little irregular; the gate side kept square to +z
			Vector2[] corner = new Vector2[Corners];
			for (int k = 0; k < Corners; k++)
			{
				float a = CornerAngle(k) + (k <= 1 ? 0 : R(-0.12f, 0.12f));
				float r = radius * (k <= 1 ? 1 : R(0.86f, 1.08f));
				corner[k] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
			}
			// The wall walk's height at each corner: the ground just inside it, plus the wall's height
			float[] walk = new float[Corners];
			for (int k = 0; k < Corners; k++)
			{
				Vector2 inside = corner[k] * 0.88f;
				walk[k] = Ground(inside.x, inside.y) + wallHeight;
			}

			// Which towers have fallen (never the two by the gate), which sides are breached (never the gate's, nor the
			// stair's)
			int stairSide = Corners / 2;
			bool[] fallen = new bool[Corners];
			for (int k = 2; k < Corners; k++)
			{
				fallen[k] = Chance(0.35f);
			}
			int breach = 1 + Mathf.FloorToInt(R(0, Corners - 1));
			if (breach == stairSide)
			{
				breach = breach % (Corners - 1) + 1;
			}
			float[] towerR = new float[Corners];
			for (int k = 0; k < Corners; k++)
			{
				towerR[k] = R(3.6f, 4.4f);
			}

			// ---- the curtain, side by side, in blocks about 3 m long
			for (int s = 0; s < Corners; s++)
			{
				int e = (s + 1) % Corners;
				Vector2 a = corner[s], b = corner[e];
				float length = (b - a).magnitude;
				Vector2 dir = (b - a) / length;
				Vector2 outward = new Vector2(dir.y, -dir.x);
				if (Vector2.Dot(outward, (a + b) / 2) < 0)
				{
					outward = -outward;
				}
				float t0 = (towerR[s] - 0.6f) / length, t1 = 1 - (towerR[e] - 0.6f) / length;
				int pieces = Mathf.Max(2, Mathf.RoundToInt((t1 - t0) * length / 3));
				int breachAt = pieces / 2 + Mathf.FloorToInt(R(-1, 1)), breachRun = 2 + Mathf.FloorToInt(R(0, 3));
				for (int p = 0; p < pieces; p++)
				{
					float ta = Mathf.Lerp(t0, t1, p / (float)pieces), tb = Mathf.Lerp(t0, t1, (p + 1) / (float)pieces);
					Vector2 p0 = Vector2.Lerp(a, b, ta), p1 = Vector2.Lerp(a, b, tb);
					Vector2 mid = (p0 + p1) / 2;
					// The gate's gap: the gatehouse stands there
					if (s == 0 && Mathf.Abs((ta + tb) / 2 - 0.5f) * length < GateWide / 2 + 5)
					{
						continue;
					}
					Vector2 o0 = p0 + outward * (WallThick / 2), o1 = p1 + outward * (WallThick / 2);
					float foot = Mathf.Min(Mathf.Min(Ground(o0.x, o0.y), Ground(o1.x, o1.y)), Ground(mid.x, mid.y)) - Sink;
					float full = Mathf.Lerp(walk[s], walk[e], (ta + tb) / 2);
					bool breached = s == breach && p >= breachAt && p < breachAt + breachRun;
					float r = R(0, 1);
					float top = breached ? Ground(mid.x, mid.y) + R(0.3f, 2.2f) : full - R(0, 0.35f);
					Color stone = StoneShade();
					RuinParts.Piece(w, p0, p1, outward, WallThick, foot, top, Batter, foot + 2, stone, r);
					RuinParts.PieceCollider(w, $"Curtain wall {s + 1}.{p + 1}", p0, p1, WallThick, foot, top);
					if (breached)
					{
						// Its stones down the slope below
						for (int k = 0; k < 4; k++)
						{
							Vector2 at = mid + outward * R(3, 22) + dir * R(-3, 3);
							rubble.Add(new Vector3(at.x, Ground(at.x, at.y), at.y));
						}
						continue;
					}
					// The merlons on its outer edge, some gone; a low parapet's collider along them
					if (r > 0.12f)
					{
						float span = (p1 - p0).magnitude;
						int merlons = Mathf.Max(1, Mathf.FloorToInt(span / (MerlonWide + MerlonGap)));
						for (int m = 0; m < merlons; m++)
						{
							if (Chance(0.25f))
							{
								continue;
							}
							float c = (m + 0.5f) / merlons;
							Vector2 m0 = Vector2.Lerp(p0, p1, c - MerlonWide / 2 / span) + outward * (WallThick / 2 - MerlonThick / 2 - 0.45f);
							Vector2 m1 = Vector2.Lerp(p0, p1, c + MerlonWide / 2 / span) + outward * (WallThick / 2 - MerlonThick / 2 - 0.45f);
							RuinParts.Piece(w, m0, m1, outward, MerlonThick, top - 0.05f, top + MerlonHigh * R(0.7f, 1), 0, 0, stone, R(0, 1));
						}
						Vector2 q0 = p0 + outward * (WallThick / 2 - MerlonThick / 2 - 0.45f), q1 = p1 + outward * (WallThick / 2 - MerlonThick / 2 - 0.45f);
						RuinParts.PieceCollider(w, $"Parapet {s + 1}.{p + 1}", q0, q1, MerlonThick, top, top + MerlonHigh);
					}
				}

				// The stair up to the wall walk, along this side's inner face
				if (s == stairSide)
				{
					Vector2 inward = -outward;
					float run = (wallHeight + 1) / 0.3f * 0.36f;
					float startT = Mathf.Clamp01(0.5f - run / 2 / length);
					Vector2 lane = inward * (WallThick / 2 + 0.75f);
					Vector2 s0 = Vector2.Lerp(a, b, startT) + lane, s1 = s0 + dir * run;
					float topY = Mathf.Lerp(walk[s], walk[e], startT + run / length) - 0.1f;
					RuinParts.Flight(w, $"Wall stair {s + 1}", new Vector3(s0.x, Ground(s0.x, s0.y), s0.y), new Vector3(s1.x, topY, s1.y), 1.5f, 0.36f, Ground,
						StoneShade(), Color.Lerp(Stone, RuinWallNode.Lichen, 0.4f));
				}
			}

			// ---- the towers at the corners: hollow, a deck at the wall walk with merlons round its top; or fallen
			for (int k = 0; k < Corners; k++)
			{
				Vector2 c = corner[k];
				float rt = towerR[k];
				float foot = float.MaxValue;
				for (int q = 0; q < 6; q++)
				{
					float a = q * Mathf.PI / 3;
					foot = Mathf.Min(foot, Ground(c.x + Mathf.Cos(a) * rt, c.y + Mathf.Sin(a) * rt));
				}
				foot -= Sink;
				float full = walk[k] + 4;
				float[] tops = new float[TowerSides];
				float low = fallen[k] ? R(0.3f, 0.55f) : 1;
				float highSide = R(0, TowerSides);
				for (int q = 0; q < TowerSides; q++)
				{
					if (!fallen[k])
					{
						tops[q] = full;
						continue;
					}
					// A fallen tower stands highest on one side, broken down round the rest
					float near = Mathf.Abs(Mathf.DeltaAngle(q * 360f / TowerSides, highSide * 360f / TowerSides)) / 180;
					tops[q] = foot + (full - foot) * Mathf.Lerp(Mathf.Min(1, low + 0.4f), low * 0.6f, near) - R(0, 1.2f);
				}
				RuinParts.Shell(w, $"Tower {k + 1}", c, rt, 1.2f, foot, tops, full, StoneShade(), Inside, seed, ref draw);
				if (!fallen[k])
				{
					// The deck at the wall walk, and its merlons round the top
					List<Vector3> deck = new List<Vector3>(), under = new List<Vector3>();
					for (int q = 0; q < TowerSides; q++)
					{
						float a = q * 2 * Mathf.PI / TowerSides;
						deck.Add(new Vector3(c.x + Mathf.Cos(a) * (rt - 1.15f), walk[k] - 0.1f, c.y + Mathf.Sin(a) * (rt - 1.15f)));
						under.Add(deck[q] + Vector3.down * 0.3f);
					}
					w.Prism(under, deck, Inside, Color.Lerp(Inside, RuinWriter.Weathering, R(0.15f, 0.4f)));
					w.Collide($"Tower {k + 1} deck", new Vector3(c.x, walk[k] - 0.35f, c.y), Vector3.right, Vector3.up, new Vector3(rt - 1.1f, 0.25f, rt - 1.1f));
					for (int q = 0; q < TowerSides; q += 2)
					{
						if (Chance(0.2f))
						{
							continue;
						}
						float a0 = q * 2 * Mathf.PI / TowerSides, a1 = a0 + 2 * Mathf.PI / TowerSides;
						Vector2 m0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * (rt - 0.6f), m1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * (rt - 0.6f);
						RuinParts.Piece(w, m0, m1, (m0 + m1) / 2 - c, 1.2f, full - 0.05f, full + MerlonHigh * R(0.7f, 1), 0, 0, Stone, R(0, 1));
					}
				}
				else
				{
					for (int q = 0; q < 7; q++)
					{
						float a = R(0, 2 * Mathf.PI);
						Vector2 at = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R(rt + 1, rt + 18);
						rubble.Add(new Vector3(at.x, Ground(at.x, at.y), at.y));
					}
				}
			}

			// ---- the gatehouse on side 0: two square towers either side of the passage, a block over it
			Vector2 gate = (corner[0] + corner[1]) / 2;
			Vector2 gDir = (corner[1] - corner[0]).normalized;
			Vector2 gOut = new Vector2(gDir.y, -gDir.x);
			if (Vector2.Dot(gOut, gate) < 0)
			{
				gOut = -gOut;
			}
			float gateFloor = Ground(gate.x, gate.y);
			float gateTop = Mathf.Lerp(walk[0], walk[1], 0.5f) + 5;
			for (int side = -1; side <= 1; side += 2)
			{
				Vector2 centre = gate + gDir * (side * (GateWide / 2 + 2.6f)) + gOut * 1.2f;
				Vector2 p0 = centre - gDir * 2.6f, p1 = centre + gDir * 2.6f;
				float foot = Mathf.Min(Ground(p0.x + gOut.x * 3, p0.y + gOut.y * 3), Ground(p1.x + gOut.x * 3, p1.y + gOut.y * 3)) - Sink;
				float top = gateTop - (side > 0 ? R(0, 2.5f) : 0);
				RuinParts.Piece(w, p0, p1, gOut, 6, foot, top, 0.03f, foot + 2, StoneShade(), R(0, 1));
				RuinParts.PieceCollider(w, $"Gatehouse tower {(side < 0 ? 1 : 2)}", p0, p1, 6, foot, top);
				// Arrow slits on its front
				for (int q = 0; q < 2; q++)
				{
					Vector2 slit = centre + gOut * 3.02f;
					float y = gateFloor + 4 + q * 3.5f;
					Vector3 n = new Vector3(gOut.x, 0, gOut.y);
					Vector3 along = new Vector3(gDir.x, 0, gDir.y) * 0.18f;
					Vector3 at = new Vector3(slit.x, y, slit.y);
					w.Slab(new[] { at - along, at + along, at + along + Vector3.up * 1.4f, at - along + Vector3.up * 1.4f }, n, 0.02f, Opening);
				}
				for (int q = 0; q < 4; q++)
				{
					float m = (q + 0.5f) / 4;
					Vector2 m0 = Vector2.Lerp(p0, p1, m - 0.1f) + gOut * 2.6f, m1 = Vector2.Lerp(p0, p1, m + 0.1f) + gOut * 2.6f;
					if (Chance(0.75f))
					{
						RuinParts.Piece(w, m0, m1, gOut, 0.7f, top - 0.05f, top + MerlonHigh, 0, 0, Stone, R(0, 1));
					}
				}
			}
			// Over the passage: the block between the towers, its underside the passage's dark vault
			{
				Vector2 p0 = gate - gDir * (GateWide / 2 + 0.1f) + gOut * 1.2f, p1 = gate + gDir * (GateWide / 2 + 0.1f) + gOut * 1.2f;
				RuinParts.Piece(w, p0, p1, gOut, 5.6f, gateFloor + GateHigh, gateTop - 1.5f, 0, 0, StoneShade(), R(0, 1));
				RuinParts.PieceCollider(w, "Gate arch", p0, p1, 5.6f, gateFloor + GateHigh, gateTop - 1.5f);
				Vector2 v = gate + gOut * 1.2f;
				Vector3 a = new Vector3(v.x, gateFloor + GateHigh - 0.02f, v.y);
				Vector3 x = new Vector3(gDir.x, 0, gDir.y) * (GateWide / 2), zz = new Vector3(gOut.x, 0, gOut.y) * 2.8f;
				w.Slab(new[] { a - x - zz, a + x - zz, a + x + zz, a - x + zz }, Vector3.down, 0.02f, Opening);
				// The gate's floor, worn flags across the passage
				float g0 = Ground(v.x, v.y);
				w.Block(new Vector3(v.x - 2.6f, g0 - 0.6f, v.y - 2.6f), new Vector3(v.x + 2.6f, Mathf.Max(g0, gateFloor) + 0.05f, v.y + 2.6f), StoneDeep,
					Color.Lerp(StoneDeep, RuinWallNode.Lichen, 0.4f));
			}

			// ---- the ramp from the gate down the hill along the gate's outward (+z), a causeway where the hill falls away
			{
				Vector2 start = gate + gOut * 4.2f;
				Vector3 across = new Vector3(gDir.x, 0, gDir.y) * (RampWide / 2);
				float deck0 = Mathf.Max(gateFloor, Ground(start.x, start.y)) + 0.05f;
				const float Segment = 2.5f;
				int segments = Mathf.CeilToInt(RampLongest / Segment);
				float ya = deck0;
				for (int s = 0; s < segments; s++)
				{
					Vector2 a = start + gOut * (s * Segment), b = start + gOut * ((s + 1) * Segment);
					float ga = Ground(a.x, a.y), gb = Ground(b.x, b.y);
					// Down the hill a little proud of the ground, never steeper than RampFall nor rising: built up where the hill
					// falls faster; done where the ground levels out under it, or rises to it
					float yb = Mathf.Min(ya, Mathf.Max(gb + 0.7f, ya - Segment * RampFall));
					bool reached = s >= 3 && ga - gb < Segment * 0.1f && yb - gb < 0.9f || gb > yb;
					// The far end broken off if it never came down to the ground
					if (s == segments - 1 && yb - gb > 1.5f)
					{
						for (int k = 0; k < 6; k++)
						{
							Vector2 at = b + gOut * R(0, 8) + gDir * R(-4, 4);
							rubble.Add(new Vector3(at.x, Ground(at.x, at.y), at.y));
						}
						break;
					}
					float foot = Mathf.Min(ga, gb) - 1;
					Vector3 A = new Vector3(a.x, ya, a.y), B = new Vector3(b.x, yb, b.y);
					Vector3[] c =
					{
						new Vector3(A.x, foot, A.z) - across, new Vector3(B.x, foot, B.z) - across, new Vector3(B.x, foot, B.z) + across, new Vector3(A.x, foot, A.z) + across,
						A - across, B - across, B + across, A + across,
					};
					RuinParts.Hexa(w, c, StoneShade(), Color.Lerp(StoneDeep, RuinWriter.Weathering, R(0.15f, 0.4f)));
					RuinParts.Slope(w, $"Ramp {s + 1}", A, B, RampWide);
					// Its low walls either side, broken here and there
					for (int side = -1; side <= 1; side += 2)
					{
						if (Chance(0.3f) || ya - ga < 0.4f)
						{
							continue;
						}
						Vector3 off = across * (side * 1.05f) - across.normalized * (side * 0.35f);
						Vector2 w0 = new Vector2(a.x + off.x, a.y + off.z), w1 = new Vector2(b.x + off.x, b.y + off.z);
						float wy = Mathf.Min(ya, yb);
						RuinParts.Piece(w, w0, w1, new Vector2(across.x, across.z) * side, 0.5f, wy - 0.1f, wy + R(0.5f, 0.9f), 0, 0, StoneShade(), R(0, 1));
						RuinParts.PieceCollider(w, $"Ramp wall {s + 1}.{(side < 0 ? 1 : 2)}", w0, w1, 0.5f, wy - 0.1f, wy + 0.9f);
					}
					if (reached)
					{
						break;
					}
					ya = yb;
				}
			}

			// ---- the keep at the back: four walls 2 m thick in strips, one broken open, a door towards the court
			{
				const float Half = 6, Thick = 2;
				Vector2 kc = new Vector2(R(-3, 3), -radius * 0.42f);
				float foot = float.MaxValue;
				for (int q = 0; q < 4; q++)
				{
					foot = Mathf.Min(foot, Ground(kc.x + (q % 2 == 0 ? -Half : Half), kc.y + (q < 2 ? -Half : Half)));
				}
				foot -= Sink;
				float ground0 = Ground(kc.x, kc.y);
				float top = ground0 + keepHeight;
				int broken = Mathf.FloorToInt(R(0, 3));
				Vector2[] kCorner = { kc + new Vector2(-Half, -Half), kc + new Vector2(Half, -Half), kc + new Vector2(Half, Half), kc + new Vector2(-Half, Half) };
				for (int side = 0; side < 4; side++)
				{
					Vector2 a = kCorner[side], b = kCorner[(side + 1) % 4];
					Vector2 dir = (b - a).normalized;
					Vector2 outward = new Vector2(dir.y, -dir.x);
					if (Vector2.Dot(outward, (a + b) / 2 - kc) < 0)
					{
						outward = -outward;
					}
					// Pulled in half the wall's thickness, so the faces meet at the corners
					a += -outward * (Thick / 2) - dir * (Thick / 2);
					b += -outward * (Thick / 2) + dir * (Thick / 2);
					const int Strips = 4;
					bool door = side == 2;
					for (int p = 0; p < Strips; p++)
					{
						Vector2 p0 = Vector2.Lerp(a, b, p / (float)Strips), p1 = Vector2.Lerp(a, b, (p + 1) / (float)Strips);
						float stripTop = side == broken
							? foot + (top - foot) * (p == 0 || p == Strips - 1 ? R(0.6f, 0.9f) : R(0.15f, 0.45f))
							: top - (Chance(0.3f) ? R(0.5f, 3) : 0);
						Color stone = StoneShade();
						float r = R(0, 1);
						if (door && p == 1)
						{
							RuinParts.Piece(w, p0, p1, outward, Thick, ground0 + 3.2f, stripTop, 0, 0, stone, r);
							RuinParts.PieceCollider(w, $"Keep wall {side + 1}.{p + 1}", p0, p1, Thick, ground0 + 3.2f, stripTop);
							// The doorway's dark inside, and its sill
							Vector3 n = new Vector3(outward.x, 0, outward.y);
							Vector2 m = (p0 + p1) / 2 + outward * (Thick / 2 + 0.02f);
							Vector3 along = new Vector3(p1.x - p0.x, 0, p1.y - p0.y) * 0.5f;
							Vector3 at = new Vector3(m.x, ground0 + 3.2f, m.y);
							w.Slab(new[] { at - along, at + along, at + along - n * (Thick + 0.04f), at - along - n * (Thick + 0.04f) }, Vector3.down, 0.02f, Opening);
							w.Block(new Vector3(Mathf.Min(p0.x, p1.x) - 0.9f, foot, Mathf.Min(p0.y, p1.y) - 0.9f), new Vector3(Mathf.Max(p0.x, p1.x) + 0.9f, ground0 + 0.1f,
								Mathf.Max(p0.y, p1.y) + 0.9f), StoneDeep, Color.Lerp(StoneDeep, RuinWallNode.Lichen, 0.4f));
							continue;
						}
						RuinParts.Piece(w, p0, p1, outward, Thick, foot, stripTop, 0.02f, foot + 2, stone, r);
						RuinParts.PieceCollider(w, $"Keep wall {side + 1}.{p + 1}", p0, p1, Thick, foot, stripTop);
						// Slit windows up the outer face
						if (stripTop - ground0 > 8 && (p == 1 || p == 2) && side != broken)
						{
							Vector2 m = (p0 + p1) / 2 + outward * (Thick / 2 + 0.02f);
							Vector3 along = new Vector3(dir.x, 0, dir.y) * 0.25f;
							for (float y = ground0 + 6; y < stripTop - 2; y += 6)
							{
								Vector3 at = new Vector3(m.x, y, m.y);
								w.Slab(new[] { at - along, at + along, at + along + Vector3.up * 1.6f, at - along + Vector3.up * 1.6f }, new Vector3(outward.x, 0, outward.y), 0.02f, Opening);
							}
						}
						if (side == broken && p > 0 && p < Strips - 1)
						{
							for (int k = 0; k < 5; k++)
							{
								Vector2 at = (p0 + p1) / 2 + outward * R(2, 12) + dir * R(-2, 2);
								rubble.Add(new Vector3(at.x, Ground(at.x, at.y), at.y));
							}
						}
					}
				}
			}

			// ---- the court: kept clear, a few fallen stones
			for (int k = 0; k < 10; k++)
			{
				float a = R(0, 2 * Mathf.PI), d = R(0.3f, 0.8f) * radius;
				Vector2 at = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
				rubble.Add(new Vector3(at.x, Ground(at.x, at.y), at.y));
			}

			ctx.Set("Mesh", w.Geometry());
			ctx.Set("Rubble", new Geometry { Points = rubble });
		}
	}
}
