using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Pieces the castle, the pyramid and the mountain temple share: blocks from eight corners (battered walls, tiers,
	/// steps that follow the ground), broken wall runs with their tops mossed, sloping walkway colliders, and a ring of
	/// upright sides (a tower's shell). All through RuinWriter, so they also run outside Unity.
	public static class RuinParts
	{
		/// A solid from eight corners: the bottom four anticlockwise seen from above, then the top four over them;
		/// each face turned away from the middle, the top in its own colour (and material; -1 the writer's)
		public static void Hexa(RuinWriter w, IList<Vector3> c, Color side, Color top, int topMaterial = -1)
		{
			Vector3 mid = Vector3.zero;
			for (int k = 0; k < 8; k++)
			{
				mid += c[k] / 8;
			}
			w.Polygon(new[] { c[0], c[1], c[2], c[3] }, Vector3.down, side);
			w.Polygon(new[] { c[4], c[5], c[6], c[7] }, Vector3.up, top, topMaterial < 0 ? w.Material : topMaterial);
			for (int k = 0; k < 4; k++)
			{
				int m = (k + 1) % 4;
				Vector3[] face = { c[k], c[m], c[m + 4], c[k + 4] };
				Vector3 centre = (face[0] + face[1] + face[2] + face[3]) / 4;
				w.Polygon(face, centre - mid, side);
			}
		}

		/// A wall's block from p0 to p1 in plan, thick across, from foot to top; its outer face (towards outward)
		/// leaning in by batter metres for every metre over lean0 (0: upright); the top mossed or lichened by the
		/// seed's draw r (0..1), or the snow colour where given
		public static void Piece(RuinWriter w, Vector2 p0, Vector2 p1, Vector2 outward, float thick, float foot, float top, float batter, float lean0,
			Color stone, float r, Color? cap = null)
		{
			Vector2 dir = (p1 - p0).normalized;
			Vector2 n = new Vector2(dir.y, -dir.x);
			if (Vector2.Dot(n, outward) < 0)
			{
				n = -n;
			}
			float inFoot = Mathf.Max(0, foot - lean0) * batter, inTop = Mathf.Max(0, top - lean0) * batter;
			Vector3 P(Vector2 p, float across, float y) => new(p.x + n.x * across, y, p.y + n.y * across);
			float half = thick / 2;
			Vector3[] c =
			{
				P(p0, half - inFoot, foot), P(p1, half - inFoot, foot), P(p1, -half, foot), P(p0, -half, foot),
				P(p0, half - inTop, top), P(p1, half - inTop, top), P(p1, -half, top), P(p0, -half, top),
			};
			Color topColour = cap ?? (r < 0.3f ? Color.Lerp(stone, RuinWallNode.Lichen, 0.5f) : Color.Lerp(stone, RuinWriter.Weathering, 0.25f + 0.5f * r));
			Hexa(w, c, RuinWriter.Shade(stone, 0.94f + 0.1f * r), topColour);
		}

		/// The box collider of a wall's block from p0 to p1 (as Piece, upright, the batter ignored)
		public static void PieceCollider(RuinWriter w, string name, Vector2 p0, Vector2 p1, float thick, float foot, float top)
		{
			Vector2 dir = (p1 - p0).normalized;
			Vector3 right = new Vector3(dir.x, 0, dir.y);
			Vector3 centre = new Vector3((p0.x + p1.x) / 2, (foot + top) / 2, (p0.y + p1.y) / 2);
			w.Collide(name, centre, right, Vector3.up, new Vector3((p1 - p0).magnitude / 2 + 0.02f, (top - foot) / 2, thick / 2));
		}

		/// A walkway's collider: a slab 0.5 m deep whose top runs from a to b (its middle line), width across
		public static void Slope(RuinWriter w, string name, Vector3 a, Vector3 b, float width)
		{
			Vector3 along = b - a;
			float length = along.magnitude;
			if (length < 1e-3f)
			{
				return;
			}
			along /= length;
			Vector3 right = Vector3.Cross(Vector3.up, along).normalized;
			Vector3 up = Vector3.Cross(along, right).normalized;
			w.Collide(name, (a + b) / 2 - up * 0.25f, right, up, new Vector3(width / 2, 0.25f, length / 2 + 0.02f));
		}

		/// A flight of steps from a to b (the treads' middle line at the nosings' heights a.y and b.y), width across,
		/// each step a block down to the ground under it less a metre (from ground), its tread in the cap colour; the
		/// rises even. One sloping collider under the treads (Slope), and a flat one for the last half tread unless
		/// flatTop is false. Returns the steps made.
		public static int Flight(RuinWriter w, string name, Vector3 a, Vector3 b, float width, float tread, System.Func<float, float, float> ground,
			Color stone, Color cap, bool flatTop = true)
		{
			Vector3 flat = new Vector3(b.x - a.x, 0, b.z - a.z);
			float run = flat.magnitude;
			if (run < 0.1f)
			{
				return 0;
			}
			int steps = Mathf.Max(1, Mathf.RoundToInt(run / tread));
			Vector3 along = flat / run;
			Vector3 across = new Vector3(along.z, 0, -along.x) * (width / 2);
			float t = run / steps;
			for (int s = 0; s < steps; s++)
			{
				float y = Mathf.Lerp(a.y, b.y, (s + 1) / (float)steps);
				Vector3 p0 = a + along * (s * t), p1 = a + along * ((s + 1) * t);
				float g = Mathf.Min(Mathf.Min(ground(p0.x - across.x, p0.z - across.z), ground(p0.x + across.x, p0.z + across.z)),
					Mathf.Min(ground(p1.x - across.x, p1.z - across.z), ground(p1.x + across.x, p1.z + across.z)));
				float foot = Mathf.Min(g, y) - 1;
				Vector3[] c =
				{
					new(p0.x - across.x, foot, p0.z - across.z), new(p1.x - across.x, foot, p1.z - across.z), new(p1.x + across.x, foot, p1.z + across.z),
					new(p0.x + across.x, foot, p0.z + across.z),
					new(p0.x - across.x, y, p0.z - across.z), new(p1.x - across.x, y, p1.z - across.z), new(p1.x + across.x, y, p1.z + across.z),
					new(p0.x + across.x, y, p0.z + across.z),
				};
				Hexa(w, c, stone, cap);
			}
			// The collider: one slope from a (flush with whatever it starts from: a ledge at a flight's foot stopped the
			// astronaut) under the steps to b less half a tread, then flat for the last half tread onto a floor; or, for
			// flights chained one after another (flatTop false), straight to b, as the little flat box's edge between two
			// slopes caught the astronaut too
			Vector3 end = new Vector3(b.x, b.y, b.z);
			Vector3 last = flatTop ? end - along * (t / 2) : end;
			Slope(w, name, a, last, width);
			if (flatTop)
			{
				Slope(w, name + " top", last, end, width);
			}
			return steps;
		}

		/// An upright ring of Sides sides round centre (plan), radius r, wall thick, each side from foot to its own top
		/// (tops[k]; full where whole); outer faces in paint, a shade apart side by side, inner faces in inside; broken
		/// tops mossed. A box collider per side, named name + side.
		public static void Shell(RuinWriter w, string name, Vector2 centre, float r, float thick, float foot, float[] tops, float full, Color paint, Color inside,
			int seed, ref int draw)
		{
			int sides = tops.Length;
			for (int k = 0; k < sides; k++)
			{
				float a0 = k * 2 * Mathf.PI / sides, a1 = (k + 1) * 2 * Mathf.PI / sides;
				Vector3 P(float a, float y, float inset) => new(centre.x + Mathf.Cos(a) * (r - inset), y, centre.y + Mathf.Sin(a) * (r - inset));
				float yt = tops[k];
				bool broken = yt < full - 0.01f;
				float shade = GeoRandom.Range(draw++, seed, 0.92f, 1.04f, 81);
				Vector3 mid = P((a0 + a1) / 2, foot, 0) - new Vector3(centre.x, foot, centre.y);
				w.Polygon(new[] { P(a0, foot, 0), P(a1, foot, 0), P(a1, yt, 0), P(a0, yt, 0) }, new Vector3(mid.x, 0, mid.z), RuinWriter.Shade(paint, shade));
				w.Polygon(new[] { P(a0, foot, thick), P(a1, foot, thick), P(a1, yt, thick), P(a0, yt, thick) }, new Vector3(-mid.x, 0, -mid.z), inside);
				Color cap = broken ? Color.Lerp(inside, RuinWriter.Weathering, GeoRandom.Range(draw++, seed, 0.3f, 0.8f, 82)) : Color.Lerp(paint, RuinWallNode.Lichen, 0.4f);
				w.Polygon(new[] { P(a0, yt, 0), P(a1, yt, 0), P(a1, yt, thick), P(a0, yt, thick) }, Vector3.up, cap);
				// The ends, where a neighbour is lower
				foreach ((float a, int other) in new[] { (a0, (k + sides - 1) % sides), (a1, (k + 1) % sides) })
				{
					if (tops[other] < yt - 0.01f)
					{
						Vector3 side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * (a == a0 ? -1 : 1);
						w.Polygon(new[] { P(a, tops[other], 0), P(a, tops[other], thick), P(a, yt, thick), P(a, yt, 0) }, side, inside);
					}
				}
				Vector3 c0 = P(a0, foot, thick / 2), c1 = P(a1, foot, thick / 2);
				Vector3 along = (c1 - c0).normalized;
				w.Collide($"{name} side {k + 1}", (c0 + c1) / 2 + Vector3.up * ((yt - foot) / 2), along, Vector3.up,
					new Vector3((c1 - c0).magnitude / 2 + 0.1f, (yt - foot) / 2, thick / 2));
			}
		}
	}
}
