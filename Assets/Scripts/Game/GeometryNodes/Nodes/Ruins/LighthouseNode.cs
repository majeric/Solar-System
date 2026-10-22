using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A lighthouse on a sea cliff, its foot at the origin on the Ground (a mesh in the same frame; none: flat at 0),
	/// the sea towards +z: a sixteen-sided tower Height tall tapering from Base Radius to Top Radius, white with a
	/// faded red band, its upper wall fallen away on the seaward side down to about half its height so the spiral
	/// stair round its newel shows inside; the gallery and the lamp room's frame (mullions, a ring, the cupola's ribs,
	/// no glass) open to the sky over the wall still standing; a roofless keeper's cottage landward of it, gabled,
	/// with a chimney stack, its floor kept clear; a broken boundary wall round them on the landward sides.
	/// Rubble: the blocks fallen from the tower towards the sea, and from the walls. Colliders: boxes for the tower's
	/// sides, its steps and newel, the gallery, the cottage's and the boundary's walls.
	[GeoNode("Ruins/Sea Lighthouse")]
	public class LighthouseNode : GeoNode
	{
		public static readonly Color Limewash = new(0.88f, 0.86f, 0.80f);
		public static readonly Color FadedRed = new(0.63f, 0.30f, 0.25f);
		public static readonly Color Iron = new(0.30f, 0.28f, 0.27f);
		public static readonly Color Doorway = new(0.16f, 0.15f, 0.14f);

		/// The tower's sides and wall, the steps' rise and how many make a turn
		private const int Sides = 16, StepsPerTurn = 20;
		private const float WallThick = 0.8f, Rise = 0.22f, Newel = 0.45f, Sink = 1.5f;

		public override void Define()
		{
			InGeometry("Ground");
			InFloat("Height", 28);
			InFloat("Base Radius", 4.6f);
			InFloat("Top Radius", 3.3f);
			InInt("Seed");
			InBool("Colliders", true);
			OutGeometry("Mesh");
			OutGeometry("Rubble");
		}

		public override void Run(NodeContext ctx)
		{
			float height = Mathf.Max(10, ctx.Float("Height"));
			float r0 = Mathf.Max(2.5f, ctx.Float("Base Radius")), r1 = Mathf.Clamp(ctx.Float("Top Radius"), 1.5f, r0);
			int seed = ctx.Int("Seed");
			WayNode.GroundSampler ground = new WayNode.GroundSampler(ctx);
			RuinWriter w = new RuinWriter(ctx.Bool("Colliders"));
			PointCloud rubble = new PointCloud();
			int draw = 0;
			float R(float a, float b) => GeoRandom.Range(draw++, seed, a, b, 41);
			bool Chance(float p) => R(0, 1) < p;
			float Ground(float x, float z) => ground.Height(new Vector2(x, z), 0);

			// The tower's foot: the lowest ground round it
			float g = float.MaxValue;
			for (int k = 0; k < 8; k++)
			{
				float a = k * Mathf.PI / 4;
				g = Mathf.Min(g, Ground(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0));
			}
			g = Mathf.Min(g, Ground(0, 0));
			float top = g + height;
			float Radius(float y) => Mathf.Lerp(r0, r1, Mathf.Clamp01((y - g) / height));
			float breakLow = R(0.38f, 0.55f);
			float bandLow = g + height * 0.58f, bandHigh = g + height * 0.70f;

			// ---- the tower's sides, each to its own broken top
			float[] tops = new float[Sides];
			for (int k = 0; k < Sides; k++)
			{
				float a = (k + 0.5f) * 2 * Mathf.PI / Sides;
				float seaward = Mathf.Sin(a);
				float fall = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.05f, 0.85f, seaward));
				tops[k] = seaward < 0.05f ? top : g + height * Mathf.Lerp(1, breakLow, fall) - (fall > 0 ? R(0, 2.2f) : 0);
			}
			int door = Sides * 3 / 4;
			for (int k = 0; k < Sides; k++)
			{
				float a0 = k * 2 * Mathf.PI / Sides, a1 = (k + 1) * 2 * Mathf.PI / Sides;
				Vector3 P(float a, float y, float inset) => new(Mathf.Cos(a) * (Radius(y) - inset), y, Mathf.Sin(a) * (Radius(y) - inset));
				float yb = g - Sink, yt = tops[k];
				bool broken = yt < top - 0.01f;
				// The outside in bands: limewash, the faded red band, limewash; flaking to bare stone here and there
				float[] cuts = { yb, Mathf.Min(bandLow, yt), Mathf.Min(bandHigh, yt), yt };
				for (int c = 0; c < 3; c++)
				{
					if (cuts[c + 1] - cuts[c] < 0.01f)
					{
						continue;
					}
					Color paint = c == 1 ? FadedRed : Limewash;
					paint = Chance(0.15f) ? Color.Lerp(paint, RuinWallNode.StoneLight, 0.6f) : RuinWriter.Shade(paint, R(0.93f, 1.02f));
					Vector3 mid = P((a0 + a1) / 2, cuts[c], 0);
					w.Polygon(new[] { P(a0, cuts[c], 0), P(a1, cuts[c], 0), P(a1, cuts[c + 1], 0), P(a0, cuts[c + 1], 0) }, new Vector3(mid.x, 0, mid.z), paint);
				}
				Vector3 inMid = P((a0 + a1) / 2, g, WallThick);
				Color inside = Color.Lerp(RuinWallNode.StoneLight, RuinWallNode.StoneDark, R(0.2f, 0.6f));
				w.Polygon(new[] { P(a0, yb, WallThick), P(a1, yb, WallThick), P(a1, yt, WallThick), P(a0, yt, WallThick) }, new Vector3(-inMid.x, 0, -inMid.z), inside);
				w.Polygon(new[] { P(a0, yt, 0), P(a1, yt, 0), P(a1, yt, WallThick), P(a0, yt, WallThick) }, Vector3.up, broken ? Color.Lerp(inside, RuinWriter.Weathering, R(0.25f, 0.5f)) : inside);
				foreach (float a in new[] { a0, a1 })
				{
					Vector3 side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * (a == a0 ? -1 : 1);
					w.Polygon(new[] { P(a, yb, 0), P(a, yb, WallThick), P(a, yt, WallThick), P(a, yt, 0) }, side, inside);
				}
				if (k == door)
				{
					Vector3 d0 = P(a0 + 0.08f, g, -0.03f), d1 = P(a1 - 0.08f, g, -0.03f);
					Vector3 mid = (d0 + d1) / 2;
					w.Polygon(new[] { d0, d1, d1 + Vector3.up * 2.3f, d0 + Vector3.up * 2.3f }, new Vector3(mid.x, 0, mid.z), Doorway);
				}
				// Its collider: a box along the side's chord, as thick as the wall, up to its top
				Vector3 c0 = P(a0, g, WallThick / 2), c1 = P(a1, g, WallThick / 2);
				Vector3 along = (c1 - c0).normalized;
				w.Collide($"Tower side {k + 1}", (c0 + c1) / 2 + Vector3.up * ((yt - yb) / 2 - (g - yb)), along, Vector3.up,
					new Vector3((c1 - c0).magnitude / 2 + 0.1f, (yt - yb) / 2, WallThick / 2));
			}

			// ---- the newel and the spiral stair
			float stairTop = top - 1.2f;
			List<Vector2> newel = Circle(Newel, 8);
			w.Material = RuinWriter.Stone;
			PrismWriterWalls(w, newel, g - 0.5f, stairTop, RuinWallNode.StoneLight);
			w.Collide("Newel", new Vector3(-Newel, g - 0.5f, -Newel), new Vector3(Newel, stairTop, Newel));
			int steps = Mathf.FloorToInt((stairTop - g) / Rise);
			float turn = 2 * Mathf.PI / StepsPerTurn;
			for (int i = 0; i < steps; i++)
			{
				float y = g + (i + 1) * Rise;
				float a0 = i * turn - Mathf.PI / 2, a1 = a0 + turn * 1.05f;
				// Steps on the broken side, high up, fell with the wall
				float seaward = Mathf.Sin(a0 + turn / 2);
				int side = Mathf.FloorToInt(Mathf.Repeat(a0 + turn / 2, 2 * Mathf.PI) / (2 * Mathf.PI) * Sides) % Sides;
				if (y > tops[side] + 1 && seaward > 0.2f && Chance(0.6f))
				{
					continue;
				}
				float outer = Radius(y) - WallThick - 0.03f;
				Vector3 Q(float a, float r, float h) => new(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
				Vector3[] t = { Q(a0, Newel, y), Q(a0, outer, y), Q(a1, outer, y), Q(a1, Newel, y) };
				Vector3[] b = { Q(a0, Newel, y - 0.2f), Q(a0, outer, y - 0.2f), Q(a1, outer, y - 0.2f), Q(a1, Newel, y - 0.2f) };
				Color stone = RuinWriter.Shade(RuinWallNode.StoneLight, R(0.85f, 1.0f));
				w.Polygon(t, Vector3.up, stone);
				w.Polygon(b, Vector3.down, stone);
				w.Polygon(new[] { b[0], b[1], t[1], t[0] }, new Vector3(Mathf.Sin(a0), 0, -Mathf.Cos(a0)), stone);
				w.Polygon(new[] { b[3], b[2], t[2], t[3] }, new Vector3(-Mathf.Sin(a1), 0, Mathf.Cos(a1)), stone);
				w.Polygon(new[] { b[1], b[2], t[2], t[1] }, Q((a0 + a1) / 2, 1, 0), stone);
				Vector3 mid = Q((a0 + a1) / 2, (Newel + outer) / 2, y - 0.1f);
				Vector3 radial = Q((a0 + a1) / 2, 1, 0);
				w.Collide($"Step {i + 1}", mid, radial, Vector3.up, new Vector3((outer - Newel) / 2, 0.1f, Mathf.Tan(turn / 2) * (outer + Newel) / 2));
			}

			// ---- the gallery and the lamp room's frame, over the wall still standing
			float gr = Radius(top);
			for (int k = 0; k < Sides; k++)
			{
				if (tops[k] < top - 0.01f)
				{
					continue;
				}
				float a0 = k * 2 * Mathf.PI / Sides, a1 = (k + 1) * 2 * Mathf.PI / Sides;
				Vector3 G(float a, float r, float y) => new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
				Vector3[] slab = { G(a0, 0.6f, top), G(a0, gr + 0.9f, top), G(a1, gr + 0.9f, top), G(a1, 0.6f, top) };
				Vector3[] under = { G(a0, gr - WallThick, top - 0.3f), G(a0, gr + 0.9f, top - 0.3f), G(a1, gr + 0.9f, top - 0.3f), G(a1, gr - WallThick, top - 0.3f) };
				Color slabStone = Color.Lerp(RuinWallNode.StoneLight, RuinWallNode.Lichen, R(0.2f, 0.6f));
				w.Polygon(slab, Vector3.up, slabStone);
				w.Polygon(under, Vector3.down, RuinWallNode.StoneDark);
				w.Polygon(new[] { under[1], under[2], slab[2], slab[1] }, G((a0 + a1) / 2, 1, 0), Limewash);
				Vector3 gc = G((a0 + a1) / 2, (gr + 0.9f + 0.6f) / 2, top - 0.15f);
				w.Collide($"Gallery {k + 1}", gc, G((a0 + a1) / 2, 1, 0), Vector3.up, new Vector3((gr + 0.3f) / 2, 0.15f, Mathf.Sin(Mathf.PI / Sides) * (gr + 0.9f)));
				// The railing: a post at each corner, a rail round
				w.Beam(G(a0, gr + 0.8f, top), G(a0, gr + 0.8f, top + 1.05f), 0.07f, Iron);
				if (Chance(0.8f))
				{
					w.Beam(G(a0, gr + 0.8f, top + 1.0f), G(a1, gr + 0.8f, top + 1.0f), 0.06f, Iron);
				}
				// The lamp room: a mullion over every other side, the ring over them, the cupola's ribs to its finial
				if (k % 2 == 0)
				{
					float lr = r1 - 0.6f;
					w.Beam(G(a0, lr, top), G(a0, lr, top + 3.2f), 0.12f, Iron);
					w.Beam(G(a0, lr, top + 3.2f), G(a0 + 4 * Mathf.PI / Sides, lr, top + 3.2f), 0.12f, Iron);
					if (Chance(0.75f))
					{
						w.Beam(G(a0, lr, top + 3.2f), G(a0, lr * 0.55f, top + 4.4f), 0.1f, Iron);
						w.Beam(G(a0, lr * 0.55f, top + 4.4f), new Vector3(0, top + 5.0f, 0), 0.1f, Iron);
					}
				}
			}
			// The lens's pedestal, the lens long gone, and the finial ball over the cupola
			w.Block(new Vector3(-0.45f, top, -0.45f), new Vector3(0.45f, top + 1.1f, 0.45f), Iron, RuinWriter.Shade(Iron, 1.2f));
			w.Block(new Vector3(-0.25f, top + 4.95f, -0.25f), new Vector3(0.25f, top + 5.5f, 0.25f), Iron, Iron);

			// ---- the keeper's cottage, roofless, landward
			float cx = R(-5, 5), cz = -r0 - R(9, 13);
			Cottage(w, rubble, cx, cz, Ground, seed, ref draw);

			// ---- the boundary wall on the landward sides, a gate in the back
			float bx = 13, bz0 = cz - 8, bz1 = r0 + 2;
			Wall(w, rubble, new Vector2(-bx, bz1), new Vector2(-bx, bz0), Ground, seed, ref draw, "Boundary west");
			Wall(w, rubble, new Vector2(-bx, bz0), new Vector2(-1.5f, bz0), Ground, seed, ref draw, "Boundary south");
			Wall(w, rubble, new Vector2(1.5f, bz0), new Vector2(bx, bz0), Ground, seed, ref draw, "Boundary south");
			Wall(w, rubble, new Vector2(bx, bz0), new Vector2(bx, bz1), Ground, seed, ref draw, "Boundary east");

			// ---- the fallen wall towards the sea: blocks on the ground there and down the cliff
			int blocks = 26 + Mathf.FloorToInt(R(0, 14));
			for (int k = 0; k < blocks; k++)
			{
				float a = R(0.15f, 0.85f) * Mathf.PI;
				float d = r0 + R(0.5f, 11);
				float x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d;
				rubble.Add(new Vector3(x, Ground(x, z), z));
			}

			ctx.Set("Mesh", w.Geometry());
			ctx.Set("Rubble", new Geometry { Points = rubble });
		}

		private static List<Vector2> Circle(float r, int n)
		{
			List<Vector2> c = new List<Vector2>();
			for (int k = 0; k < n; k++)
			{
				float a = k * 2 * Mathf.PI / n;
				c.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
			}
			return c;
		}

		/// An upright prism's sides round an outline (no caps), through the writer's faces
		private static void PrismWriterWalls(RuinWriter w, List<Vector2> poly, float y0, float y1, Color colour)
		{
			for (int k = 0; k < poly.Count; k++)
			{
				Vector2 p0 = poly[k], p1 = poly[(k + 1) % poly.Count];
				Vector2 mid = (p0 + p1) / 2;
				w.Polygon(new[] { new Vector3(p0.x, y0, p0.y), new Vector3(p1.x, y0, p1.y), new Vector3(p1.x, y1, p1.y), new Vector3(p0.x, y1, p0.y) }, new Vector3(mid.x, 0, mid.y), colour);
			}
		}

		/// The keeper's cottage: 8 x 6 m, walls 0.5 m thick in pieces about a metre long, to the eaves at 3 m and up
		/// the gables to a 5 m ridge, windows in the long walls and a door in front (towards the tower), some pieces
		/// fallen low; a chimney stack on the west gable; no roof but one purlin; nothing growing inside
		private static void Cottage(RuinWriter w, PointCloud rubble, float cx, float cz, System.Func<float, float, float> ground, int seed, ref int draw)
		{
			int id = draw;
			float R(float a, float b) => GeoRandom.Range(id++, seed, a, b, 43);
			const float Hx = 4, Hz = 3, T = 0.5f, Eaves = 3, Ridge = 5;
			float g = Mathf.Min(Mathf.Min(ground(cx - Hx, cz - Hz), ground(cx + Hx, cz - Hz)), Mathf.Min(ground(cx - Hx, cz + Hz), ground(cx + Hx, cz + Hz)));
			Color stone = Color.Lerp(RuinWallNode.StoneLight, RuinWallNode.StoneDark, R(0.2f, 0.7f));
			(Vector2 a, Vector2 b, bool gable, string name)[] walls =
			{
				(new Vector2(cx - Hx, cz + Hz), new Vector2(cx + Hx, cz + Hz), false, "Cottage front"),
				(new Vector2(cx + Hx, cz - Hz), new Vector2(cx - Hx, cz - Hz), false, "Cottage back"),
				(new Vector2(cx - Hx, cz - Hz), new Vector2(cx - Hx, cz + Hz), true, "Cottage west gable"),
				(new Vector2(cx + Hx, cz + Hz), new Vector2(cx + Hx, cz - Hz), true, "Cottage east gable"),
			};
			foreach ((Vector2 a, Vector2 b, bool gable, string name) in walls)
			{
				float length = (b - a).magnitude;
				int pieces = Mathf.RoundToInt(length);
				Vector2 dir = (b - a) / length;
				for (int k = 0; k < pieces; k++)
				{
					float t0 = k / (float)pieces, t1 = (k + 1) / (float)pieces;
					Vector2 p0 = Vector2.Lerp(a, b, t0), p1 = Vector2.Lerp(a, b, t1);
					float mid = (t0 + t1) / 2;
					float full = gable ? Eaves + (Ridge - Eaves) * (1 - Mathf.Abs(mid - 0.5f) * 2) : Eaves;
					bool doorway = !gable && name == "Cottage front" && k == pieces / 2;
					bool window = !gable && !doorway && (k == 1 || k == pieces - 2);
					if (doorway)
					{
						rubble.Add(new Vector3((p0.x + p1.x) / 2, ground((p0.x + p1.x) / 2, (p0.y + p1.y) / 2 + 1.5f), (p0.y + p1.y) / 2 + 1.5f));
						continue;
					}
					float roll = R(0, 1);
					float h = roll < 0.18f ? R(0.4f, 1.4f) : full - R(0, 0.6f);
					Piece(w, p0, p1, T, g - 0.6f, window && roll >= 0.18f ? g + 1.0f : g + h, stone, R(0, 1), name, k);
					if (window && roll >= 0.18f)
					{
						Piece(w, p0, p1, T, g + 2.2f, g + h, stone, R(0, 1), name + " lintel", k);
					}
					if (roll < 0.18f)
					{
						Vector2 out1 = (p0 + p1) / 2 + new Vector2(dir.y, -dir.x) * R(1, 3);
						rubble.Add(new Vector3(out1.x, ground(out1.x, out1.y), out1.y));
					}
				}
			}

			// The chimney stack on the west gable, standing above the ridge
			w.Block(new Vector3(cx - Hx - 0.2f, g - 0.6f, cz - 0.5f), new Vector3(cx - Hx + 0.7f, g + Ridge + 1.3f, cz + 0.5f), RuinWriter.Shade(stone, 0.92f),
				Color.Lerp(stone, RuinWriter.Weathering, 0.35f));
			w.Collide("Cottage chimney", new Vector3(cx - Hx - 0.2f, g - 0.6f, cz - 0.5f), new Vector3(cx - Hx + 0.7f, g + Ridge + 1.3f, cz + 0.5f));
			// One purlin left, gable to gable at the ridge, sagging
			w.Material = RuinWriter.Plants;
			w.Beam(new Vector3(cx - Hx + 0.3f, g + Ridge - 0.2f, cz), new Vector3(cx + Hx - 0.3f, g + Ridge - 0.9f, cz + 0.2f), 0.22f, RuinWriter.Bark);
			w.Material = RuinWriter.Stone;
			draw = id;
		}

		/// A broken boundary wall a to b: pieces a metre and a half long, 0.5-1.2 m high, one in five fallen
		private static void Wall(RuinWriter w, PointCloud rubble, Vector2 a, Vector2 b, System.Func<float, float, float> ground, int seed, ref int draw, string name)
		{
			int id = draw;
			float R(float lo, float hi) => GeoRandom.Range(id++, seed, lo, hi, 47);
			float length = (b - a).magnitude;
			int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 1.5f));
			Color stone = Color.Lerp(RuinWallNode.StoneLight, RuinWallNode.StoneDark, R(0.3f, 0.8f));
			for (int k = 0; k < pieces; k++)
			{
				Vector2 p0 = Vector2.Lerp(a, b, k / (float)pieces), p1 = Vector2.Lerp(a, b, (k + 1) / (float)pieces);
				Vector2 mid = (p0 + p1) / 2;
				float g = Mathf.Min(ground(p0.x, p0.y), ground(p1.x, p1.y));
				if (R(0, 1) < 0.2f)
				{
					rubble.Add(new Vector3(mid.x + R(-1, 1), ground(mid.x, mid.y), mid.y + R(-1, 1)));
					continue;
				}
				Piece(w, p0, p1, 0.5f, g - 0.5f, g + R(0.5f, 1.2f), stone, R(0, 1), name, k);
			}
			draw = id;
		}

		/// A block of wall from p0 to p1, thick across, from foot to top, its top weathered or lichened; a box collider
		private static void Piece(RuinWriter w, Vector2 p0, Vector2 p1, float thick, float foot, float top, Color stone, float r, string name, int k)
		{
			Vector2 dir = (p1 - p0).normalized;
			Vector3 right = new Vector3(dir.x, 0, dir.y);
			Vector3 centre = new Vector3((p0.x + p1.x) / 2, (foot + top) / 2, (p0.y + p1.y) / 2);
			Vector3 half = new Vector3((p1 - p0).magnitude / 2, (top - foot) / 2, thick / 2);
			Color cap = r < 0.3f ? Color.Lerp(stone, RuinWallNode.Lichen, 0.5f) : Color.Lerp(stone, RuinWriter.Weathering, 0.2f + 0.3f * r);
			w.Box(centre, right, Vector3.up, half, RuinWriter.Shade(stone, 0.94f + 0.1f * r), cap);
			if (top - foot > 1)
			{
				w.Collide($"{name} {k + 1}", centre, right, Vector3.up, half);
			}
		}
	}
}
