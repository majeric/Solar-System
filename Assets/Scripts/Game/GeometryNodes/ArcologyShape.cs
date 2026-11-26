using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The arcology's shape and its layout on a cell (Majeric, 2026-11-25: "I like the idea of it fitting the cell size and shape, and so
	/// the generated building is unique to the cell"). Shared by its graph (LandmarkGraphs.Arcology, which draws the solids) and the
	/// layout (Layout.Heroes, which hands it a cell's outline): the plinth follows the cell's outline a little in from its edges, the
	/// great spire and its dome stand at the middle sized to the room there, a lesser spire stands in each corner with room for one,
	/// sized to it, and the arches between neighbouring lesser spires, the skybridges from each to the great one and the buttresses
	/// from the great spire down to the plinth between them are laid as whiplash curves. Metres, in the arcology's own frame: x
	/// across, y up, z its front, the origin at its middle on the ground
	public static class ArcologyShape
	{
		/// The plinth's top, and the deck everything stands on (the planting over the plinth's top)
		public const float Floor = 3, Planting = 0.9f, Hair = 0.01f;

		public const float Deck = Floor + Planting + Hair;

		/// The great spire's tip, and its foot's radius at full size; the dome's radius at its foot and its crown's height over the deck
		public const float GreatTip = 250, GreatRadius = 34, DomeRadius = 62, DomeCrown = 30.5f;

		/// A lesser spire at full size: its tip over its foot and its foot's radius; how far its blades' roots reach from its middle
		public const float LesserTip = 177, LesserRadius = 19, LesserReach = 36;

		/// How far in from the cell's edges the plinth stands
		public const float Margin = 6;

		/// The least and most a lesser spire is scaled by, the dome's least, and the most lesser spires
		private const float LeastSpire = 0.45f, MostSpire = 0.9f, LeastDome = 0.45f;

		private const int MostSpires = 7;

		/// The whiplash curves' points each, and the joining pieces' heights on a lesser spire (fractions of its height)
		private const int CurvePoints = 24;

		private const float ArchAt = 0.39f, BridgeAt = 0.6f;

		/// Where the needle begins (a fraction of a spire's height) and the terraces stand
		public const float NeedleFrom = 0.9f;

		public static readonly float[] TerraceAt = { 0.18f, 0.36f, 0.54f, 0.72f };

		/// A spire's radius over its foot's at a fraction of its height: flared at the foot like a trumpet's bell, slender, then
		/// swelling a little into a bud under the needle (Majeric, 2026-11-25: "More organic. Art nouveau?")
		public static float Taper(float u) => 0.2f + 0.8f * Mathf.Pow(1 - u, 2.6f) + 0.1f * Mathf.Exp(-Mathf.Pow((u - 0.7f) / 0.12f, 2));

		/// A spire's radius at a fraction of its height, the needle's taper over the top
		public static float RadiusAt(float radius, float u)
		{
			u = Mathf.Clamp01(u);
			return u >= NeedleFrom ? radius * Taper(NeedleFrom) * (1 - u) / (1 - NeedleFrom) : radius * Taper(u);
		}

		/// A lesser spire placed: where it stands (on the deck), how much it is scaled by and its turn about up (degrees)
		public struct Spire
		{
			public Vector3 at;
			public float scale, yaw;
		}

		/// The arcology laid on a cell: the plinth's outline, the dome's scale in plan, the lesser spires and the curves joining them
		public sealed class Plan
		{
			public readonly List<Vector3> outline = new List<Vector3>();
			public float dome = 1;
			public readonly List<Spire> spires = new List<Spire>();
			public readonly List<Vector3[]> curves = new List<Vector3[]>();
		}

		/// The arcology laid on a cell's outline (its corners in the arcology's frame, x and z), the seed choosing the spires' sizes
		public static Plan Lay(IList<Vector2> corners, int seed)
		{
			Plan plan = new Plan();
			List<Vector2> outline = Inset(corners, Margin);
			foreach (Vector2 p in outline)
			{
				plan.outline.Add(new Vector3(p.x, 0, p.y));
			}
			float room = EdgeDistance(outline, Vector2.zero);
			plan.dome = Mathf.Clamp(0.42f * room / DomeRadius, LeastDome, 1);
			float dome = DomeRadius * plan.dome;

			// A lesser spire in each corner with room for one, as large as fits, kept off the dome and the others
			List<(Vector2 at, float scale)> spires = new List<(Vector2, float)>();
			for (int i = 0; i < outline.Count; i++)
			{
				float wanted = Mathf.Lerp(0.6f, MostSpire, Hash(seed, i));
				for (float scale = wanted; scale >= LeastSpire - 0.001f; scale -= 0.05f)
				{
					float reach = LesserReach * scale + 2;
					bool placed = false;
					for (float t = 0.95f; t >= 0.3f; t -= 0.02f)
					{
						Vector2 at = outline[i] * t;
						if (EdgeDistance(outline, at) >= reach && at.magnitude >= dome + reach && !spires.Exists(s => (s.at - at).magnitude < (LesserReach * s.scale + reach) * 0.85f))
						{
							spires.Add((at, scale));
							placed = true;
							break;
						}
					}
					if (placed)
					{
						break;
					}
				}
			}
			spires.Sort((a, b) => Mathf.Atan2(a.at.y, a.at.x).CompareTo(Mathf.Atan2(b.at.y, b.at.x)));
			while (spires.Count > MostSpires)
			{
				int least = 0;
				for (int i = 1; i < spires.Count; i++)
				{
					if (spires[i].scale < spires[least].scale)
					{
						least = i;
					}
				}
				spires.RemoveAt(least);
			}
			for (int i = 0; i < spires.Count; i++)
			{
				plan.spires.Add(new Spire { at = new Vector3(spires[i].at.x, Deck, spires[i].at.y), scale = spires[i].scale, yaw = Hash(seed, 100 + i) * 360 });
			}

			// The arches between neighbouring lesser spires, looping up and out
			for (int i = 0; i < spires.Count && spires.Count > 1; i++)
			{
				int j = (i + 1) % spires.Count;
				if (spires.Count == 2 && i == 1)
				{
					break;
				}
				(Vector2 a, float sa) = spires[i];
				(Vector2 c, float sc) = spires[j];
				if ((a - c).magnitude > 220)
				{
					continue;
				}
				Vector2 between = (a + c) / 2;
				Vector3 out1 = Flat(between.sqrMagnitude > 1 ? between.normalized : Vector2.up);
				float ya = Deck + LesserTip * sa * ArchAt, yc = Deck + LesserTip * sc * ArchAt;
				Vector3 from = OnLesser(a, sa, ya, c - a), to = OnLesser(c, sc, yc, a - c);
				float lift = 95 * Mathf.Min(sa, sc) / 0.9f, out2 = 28 * Mathf.Min(sa, sc) / 0.9f;
				plan.curves.Add(Whip(from, from + out1 * out2 + Vector3.up * lift, to + out1 * out2 + Vector3.up * lift, to));
			}

			// A skybridge from each lesser spire to the great one, rising a little to its middle
			foreach ((Vector2 at, float scale) in spires)
			{
				float y = Deck + LesserTip * scale * BridgeAt;
				Vector3 start = OnLesser(at, scale, y, -at), end = OnGreat(y + 8, at, plan.dome);
				plan.curves.Add(Whip(start, Vector3.Lerp(start, end, 0.33f) + Vector3.up * 16, Vector3.Lerp(start, end, 0.66f) - Vector3.up * 6, end));
			}

			// A buttress from high on the great spire down to the plinth between each two neighbouring lesser spires (or four, round, if
			// there are too few spires to go between)
			List<float> ways = new List<float>();
			if (spires.Count >= 3)
			{
				for (int i = 0; i < spires.Count; i++)
				{
					Vector2 a = spires[i].at.normalized, c = spires[(i + 1) % spires.Count].at.normalized;
					Vector2 middle = a + c;
					ways.Add(middle.sqrMagnitude > 0.01f ? Mathf.Atan2(middle.y, middle.x) : Mathf.Atan2(a.y, a.x) + Mathf.PI / 2);
				}
			}
			else
			{
				for (int k = 0; k < 4; k++)
				{
					ways.Add(k * Mathf.PI / 2 + Mathf.PI / 4);
				}
			}
			foreach (float way in ways)
			{
				Vector2 dir = new Vector2(Mathf.Cos(way), Mathf.Sin(way));
				float reach = RayToEdge(outline, dir) - 5;
				if (reach < dome + 10)
				{
					continue;
				}
				Vector3 out1 = Flat(dir);
				plan.curves.Add(Whip(OnGreat(85, dir, plan.dome), out1 * Mathf.Max(dome * 0.9f, reach * 0.5f) + Vector3.up * 112, out1 * reach * 1.02f + Vector3.up * 50,
					out1 * reach + Vector3.up * (Deck + 1.6f)));
			}
			return plan;
		}

		/// The outline of a regular hexagon of a radius: the shape the graph is drawn with where no cell gives it one
		public static List<Vector2> Hexagon(float radius)
		{
			List<Vector2> corners = new List<Vector2>();
			for (int k = 0; k < 6; k++)
			{
				float a = (30 + 60 * k) * Mathf.Deg2Rad;
				corners.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
			}
			return corners;
		}

		private static Vector3 Flat(Vector2 v) => new Vector3(v.x, 0, v.y);

		/// A point on a lesser spire's glass at height y facing a way in plan, a little inside its facets so a joining piece meets it
		private static Vector3 OnLesser(Vector2 at, float scale, float y, Vector2 toward) =>
			Flat(at + toward.normalized * (RadiusAt(LesserRadius * scale, (y - Deck) / (LesserTip * scale)) * 0.96f)) + Vector3.up * y;

		/// The same on the great spire, its plan scaled with the dome's
		private static Vector3 OnGreat(float y, Vector2 toward, float dome) =>
			Flat(toward.normalized * (RadiusAt(GreatRadius * dome, (y - Deck - DomeCrown) / (GreatTip - Deck - DomeCrown)) * 0.96f)) + Vector3.up * y;

		/// A cubic curve as points: the whiplash line Art Nouveau draws its sweeps in
		private static Vector3[] Whip(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
		{
			Vector3[] points = new Vector3[CurvePoints + 1];
			for (int i = 0; i <= CurvePoints; i++)
			{
				float t = i / (float)CurvePoints, s = 1 - t;
				points[i] = s * s * s * p0 + 3 * s * s * t * p1 + 3 * s * t * t * p2 + t * t * t * p3;
			}
			return points;
		}

		/// A number from 0 to 1 from a seed and a salt
		private static float Hash(int seed, int salt)
		{
			uint h = (uint)(seed * 73856093) ^ (uint)(salt * 19349663) ^ 0x9E3779B9u;
			h ^= h >> 16;
			h *= 0x85EBCA6Bu;
			h ^= h >> 13;
			h *= 0xC2B2AE35u;
			h ^= h >> 16;
			return (h & 0xFFFFFF) / (float)0x1000000;
		}

		/// A convex outline moved in by a distance: each edge moved in along its normal, the corners where the moved edges meet
		private static List<Vector2> Inset(IList<Vector2> corners, float by)
		{
			int n = corners.Count;
			float area = 0;
			for (int i = 0; i < n; i++)
			{
				Vector2 a = corners[i], b = corners[(i + 1) % n];
				area += a.x * b.y - b.x * a.y;
			}
			float turn = area > 0 ? 1 : -1;
			List<Vector2> moved = new List<Vector2>();
			for (int i = 0; i < n; i++)
			{
				Vector2 p = corners[(i + n - 1) % n], a = corners[i], c = corners[(i + 1) % n];
				Vector2 e0 = (a - p).normalized, e1 = (c - a).normalized;
				Vector2 n0 = new Vector2(-e0.y, e0.x) * turn, n1 = new Vector2(-e1.y, e1.x) * turn;
				Vector2 p0 = a + n0 * by, p1 = a + n1 * by;
				float cross = e0.x * e1.y - e0.y * e1.x;
				if (Mathf.Abs(cross) < 1e-3f)
				{
					moved.Add(p1);
					continue;
				}
				float t = ((p1 - p0).x * e1.y - (p1 - p0).y * e1.x) / cross;
				moved.Add(p0 + e0 * t);
			}
			// (a corner whose short edges vanish when moved in is dropped)
			List<Vector2> kept = new List<Vector2>();
			foreach (Vector2 p in moved)
			{
				if (kept.Count == 0 || (kept[kept.Count - 1] - p).magnitude > 2)
				{
					kept.Add(p);
				}
			}
			if (kept.Count > 3 && (kept[0] - kept[kept.Count - 1]).magnitude <= 2)
			{
				kept.RemoveAt(kept.Count - 1);
			}
			return kept;
		}

		/// How far a point lies from the nearest edge of an outline
		private static float EdgeDistance(IList<Vector2> outline, Vector2 p)
		{
			float nearest = float.PositiveInfinity;
			for (int i = 0; i < outline.Count; i++)
			{
				Vector2 a = outline[i], ab = outline[(i + 1) % outline.Count] - a;
				float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
				nearest = Mathf.Min(nearest, (a + ab * t - p).magnitude);
			}
			return nearest;
		}

		/// How far from the middle a ray along dir meets the outline
		private static float RayToEdge(IList<Vector2> outline, Vector2 dir)
		{
			float nearest = float.PositiveInfinity;
			for (int i = 0; i < outline.Count; i++)
			{
				Vector2 a = outline[i], b = outline[(i + 1) % outline.Count], e = b - a;
				float denom = dir.x * e.y - dir.y * e.x;
				if (Mathf.Abs(denom) < 1e-6f)
				{
					continue;
				}
				float t = (a.x * e.y - a.y * e.x) / denom, u = (a.x * dir.y - a.y * dir.x) / denom;
				if (t > 0 && u >= 0 && u <= 1)
				{
					nearest = Mathf.Min(nearest, t);
				}
			}
			return float.IsInfinity(nearest) ? 0 : nearest;
		}
	}
}
