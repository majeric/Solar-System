using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The arcology's shape and its layout on a cell, after Majeric's brief (docs/visual-targets/arcology-brief.md, 2026-11-26): five
	/// towers grown from one habitable podium, a white exoskeleton of broad ribbons over blue glass, planted skybridges, generous space
	/// between the towers; and fitted to its cell (Majeric, 2026-11-25: "I like the idea of it fitting the cell size and shape, and so
	/// the generated building is unique to the cell"). Shared by its graph (LandmarkGraphs.Arcology, which draws the solids) and the
	/// layout (Layout.Heroes, which hands it a cell's outline). The plinth follows the cell's outline a little in from its edges; the
	/// podium stands a park's width in from that; the central tower at the middle, two flanking towers at about 80% of its height to
	/// either side and a little forward, two smaller ones behind, each as far out as its room allows; the ribbons, skybridges, the
	/// podium's ribs, its arched entrances and the trees are laid from them. Metres, in the arcology's own frame: x across, y up, z its
	/// front, the origin at its middle on the ground
	public static class ArcologyShape
	{
		/// The plinth's top, and the deck everything stands on (the planting over the plinth's top)
		public const float Floor = 3, Planting = 0.9f, Hair = 0.01f;

		public const float Deck = Floor + Planting + Hair;

		/// How far in from the cell's edges the plinth stands, and the park's width between the plinth's edge and the podium
		public const float Margin = 6, Park = 10;

		/// The podium's section (m): its glazed ground floor, the white slab over it, how far in and up its sloping roof runs (solar
		/// panels below, planting above), the clerestory's height over the slope and the white rim round the roof garden at its top
		public const float Wall = 9, Slab = 1.5f, SlopeIn = 12, SlopeUp = 6, Clerestory = 5, Rim = 1.5f;

		/// The podium's roof garden, which the towers stand on, over the deck
		public const float PodiumTop = Wall + Slab + SlopeUp + Clerestory;

		/// A tower at full size (the graph's own): its foot's radius and its glass's top over its foot. Every tower is this scaled
		/// alike, so its height goes with its radius; its plan is drawn in across its front, its fins at its sides
		public const float TowerRadius = 20, TowerTip = 140, Elongate = 0.78f;

		/// The towers' sizes against the central one's: the flanking pair, the pair behind
		private const float Flanking = 0.8f, Behind = 0.58f;

		/// Where the planted terraces stand on a tower (fractions of its height)
		public static readonly float[] TerraceAt = { 0.32f, 0.58f };

		/// How a tower turns to the line from the middle (a share of that line's bearing), so the flanking and rear towers lean their
		/// faces in a little
		public const float TurnIn = 0.15f;

		/// The ribbons' breadth and depth (m), and how far over a skybridge's middle line its planting runs
		public const float RibbonBreadth = 11, RibbonDepth = 2.5f;

		public const float BridgeGardenLift = RibbonDepth / 2 + 0.45f + Hair;

		/// A tower's radius over its foot's at a fraction of its height: broad and grounded at the foot, drawn in to a slender top
		public static float Taper(float u) => 0.14f + 0.86f * Mathf.Pow(1 - u, 1.6f);

		/// A tower's radius at a fraction of its height
		public static float RadiusAt(float radius, float u) => radius * Taper(Mathf.Clamp01(u));

		/// A tower placed: where its foot stands (on the roof garden) and its foot's radius (its scale is radius / TowerRadius)
		public struct Tower
		{
			public Vector3 at;
			public float radius;

			public float Height => TowerTip * radius / TowerRadius;

			/// Its turn about up (degrees), as the graph works it out from where it stands
			public float Yaw => TurnIn * Mathf.Atan2(at.x, at.z) * Mathf.Rad2Deg;
		}

		/// The arcology laid on a cell
		public sealed class Plan
		{
			/// The plinth's outline, and the podium's (a park's width in)
			public readonly List<Vector3> outline = new List<Vector3>(), podium = new List<Vector3>();

			/// The towers, the central one first
			public readonly List<Tower> towers = new List<Tower>();

			/// The broad white limbs sweeping down to the deck, the skybridges, the planting along the skybridges' tops, and the ribs over
			/// the podium's walls and slope
			public readonly List<Vector3[]> ribbons = new List<Vector3[]>(), bridges = new List<Vector3[]>(), gardens = new List<Vector3[]>(), ribs = new List<Vector3[]>();

			/// The arched entrances (each at the podium's wall, facing away from the middle), and the trees
			public readonly List<Vector3> entrances = new List<Vector3>(), trees = new List<Vector3>();
		}

		/// The curves' points each
		private const int CurvePoints = 24;

		/// The arcology laid on a cell's outline (its corners in the arcology's frame, x and z), the seed choosing its small variations
		public static Plan Lay(IList<Vector2> corners, int seed)
		{
			Plan plan = new Plan();
			List<Vector2> outline = Inset(corners, Margin);
			List<Vector2> podium = Simplify(Inset(outline, Park), 2.4f * (SlopeIn + Rim));
			List<Vector2> roof = Inset(podium, SlopeIn + Rim);
			foreach (Vector2 p in outline)
			{
				plan.outline.Add(new Vector3(p.x, 0, p.y));
			}
			foreach (Vector2 p in podium)
			{
				plan.podium.Add(new Vector3(p.x, 0, p.y));
			}
			float top = Deck + PodiumTop;

			// The five towers: sized to the roof's room, each pushed as far out its way as it fits, kept apart so space shows between them
			float room = EdgeDistance(roof, Vector2.zero);
			float central = Mathf.Clamp(room * 0.5f, 12, 30);
			List<(Vector2 at, float radius)> towers = new List<(Vector2, float)> { (Vector2.zero, central) };
			float lean = Mathf.Lerp(-0.08f, 0.08f, Hash(seed, 1));
			Vector2[] ways = { new(-0.96f, 0.28f + lean), new(0.96f, 0.28f - lean), new(-0.55f, -0.84f), new(0.55f, -0.84f) };
			float[] sizes = { Flanking, Flanking, Behind, Behind };
			// (each tries its own way first, then turned a little either side, before it is made smaller)
			float[] turns = { 0, 12, -12, 24, -24 };
			for (int i = 0; i < ways.Length; i++)
			{
				bool placed = false;
				for (float radius = central * sizes[i]; radius >= central * sizes[i] * 0.45f && !placed; radius *= 0.92f)
				{
					foreach (float turn in turns)
					{
						Vector2 way = (Vector2)(Quaternion.Euler(0, 0, turn) * ways[i].normalized);
						float reach = RayToEdge(roof, way);
						for (float t = 0.95f; t >= 0.2f && !placed; t -= 0.025f)
						{
							Vector2 at = way * (reach * t);
							float size = radius;
							if (EdgeDistance(roof, at) >= size * 1.05f && towers.TrueForAll(o => (o.at - at).magnitude >= (o.radius + size) * 1.35f))
							{
								towers.Add((at, size));
								placed = true;
							}
						}
						if (placed)
						{
							break;
						}
					}
				}
			}
			foreach ((Vector2 at, float radius) in towers)
			{
				plan.towers.Add(new Tower { at = new Vector3(at.x, top, at.y), radius = radius });
			}
			Tower middle = plan.towers[0];
			float big = central * 0.7f;

			// Two limbs from the central tower's sides sweeping forward and down to the deck before the podium, and one from each flanking
			// tower sweeping out: the broad ribbons, with rounded triangular openings under them
			Limb(plan, middle, -1, new Vector2(-0.62f, 0.78f), podium);
			Limb(plan, middle, 1, new Vector2(0.62f, 0.78f), podium);
			for (int i = 1; i < plan.towers.Count; i++)
			{
				Tower tower = plan.towers[i];
				if (tower.radius >= big)
				{
					float side = Mathf.Sign(tower.at.x);
					Limb(plan, tower, side, new Vector2(side, -0.1f).normalized, podium);
				}
			}

			// Skybridges, arching a little: the central tower to each flanking one, and each flanking one to the tower behind it
			for (int i = 1; i < plan.towers.Count; i++)
			{
				Tower tower = plan.towers[i];
				if (tower.radius < big)
				{
					continue;
				}
				Bridge(plan, middle, tower, 0.42f);
				for (int j = 1; j < plan.towers.Count; j++)
				{
					Tower back = plan.towers[j];
					if (back.radius < big && Mathf.Approximately(Mathf.Sign(back.at.x), Mathf.Sign(tower.at.x)))
					{
						Bridge(plan, tower, back, 0.5f);
					}
				}
			}

			// Ribs from the deck up the podium's glass and over its slope, about every 13 m along its edges, clear of its corners
			for (int i = 0; i < podium.Count; i++)
			{
				Vector2 a = podium[i], c = podium[(i + 1) % podium.Count], edge = c - a;
				float length = edge.magnitude;
				Vector2 inward = Inward(podium, i);
				int count = Mathf.FloorToInt((length - 8) / 13);
				for (int k = 1; k <= count; k++)
				{
					Vector2 at = a + edge * ((4 + (length - 8) * k / (count + 1)) / length);
					List<Vector3> rib = new List<Vector3>();
					for (int s = 0; s <= 5; s++)
					{
						rib.Add(Flat(at - inward * 0.5f) + Vector3.up * (Deck + Wall * s / 5f));
					}
					for (int s = 1; s <= 6; s++)
					{
						float f = s / 6f;
						rib.Add(Flat(at + inward * (SlopeIn * f - 0.5f * (1 - f))) + Vector3.up * (Deck + Wall + Slab + SlopeUp * f + 0.6f));
					}
					plan.ribs.Add(rib.ToArray());
				}
			}

			// Arched entrances at the podium's wall: the front, each side and the back
			foreach (Vector2 way in new[] { Vector2.up, Vector2.left, Vector2.right, Vector2.down })
			{
				float reach = RayToEdge(podium, way);
				if (reach > 0)
				{
					plan.entrances.Add(Flat(way * reach) + Vector3.up * Deck);
				}
			}

			// Trees: clusters in the park round the podium, and a few on the roof garden clear of the towers
			for (int i = 0; i < outline.Count; i++)
			{
				Vector2 a = outline[i], c = outline[(i + 1) % outline.Count];
				Vector2 inward = Inward(outline, i);
				for (float f = 0.2f; f <= 0.81f; f += 0.3f)
				{
					Vector2 at = Vector2.Lerp(a, c, f) + inward * (Park * 0.5f);
					for (int k = 0; k < 3; k++)
					{
						float h = Hash(seed, 200 + i * 10 + k);
						Vector2 near = at + new Vector2(Mathf.Cos(h * 6.283f), Mathf.Sin(h * 6.283f)) * 3.5f;
						if (!Inside(podium, near) && EdgeDistance(podium, near) > 3 && EdgeDistance(outline, near) > 2.5f)
						{
							plan.trees.Add(Flat(near) + Vector3.up * Deck);
						}
					}
				}
			}
			for (int k = 0; k < 24; k++)
			{
				float angle = Hash(seed, 300 + k) * 6.283f, t = Mathf.Lerp(0.3f, 0.9f, Hash(seed, 400 + k));
				Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
				Vector2 at = way * (RayToEdge(roof, way) * t);
				if (EdgeDistance(roof, at) > 3 && plan.towers.TrueForAll(o => (new Vector2(o.at.x, o.at.z) - at).magnitude > o.radius * 1.5f + 4))
				{
					plan.trees.Add(Flat(at) + Vector3.up * top);
				}
			}
			return plan;
		}

		/// A limb: from a tower's side (side -1 its left, 1 its right) a third of the way up, sweeping out and down along a way in plan to
		/// land on the deck just before the podium's wall
		private static void Limb(Plan plan, Tower tower, float side, Vector2 way, List<Vector2> podium)
		{
			Vector2 foot = new Vector2(tower.at.x, tower.at.z);
			float y = tower.at.y + tower.Height * 0.3f;
			Vector3 start = OnTower(tower, side, y);
			float reach = RayToEdge(podium, way, foot);
			if (reach <= 0)
			{
				return;
			}
			Vector3 end = Flat(foot + way * (reach + 4)) + Vector3.up * (Deck + 1.2f);
			Vector3 outward = Flat(way);
			float span = (end - start).magnitude;
			plan.ribbons.Add(Whip(start, start + outward * span * 0.35f + Vector3.up * span * 0.1f, end + Vector3.up * (PodiumTop + 10) - outward * 3, end));
		}

		/// A skybridge between two towers at a share of the lower one's height over the roof, arching up to its middle, and its planting
		private static void Bridge(Plan plan, Tower a, Tower b, float share)
		{
			float y = a.at.y + Mathf.Min(a.Height, b.Height) * share;
			Vector3 start = OnAxis(a, b.at, y), end = OnAxis(b, a.at, y);
			Vector3[] whole = Whip(start, Vector3.Lerp(start, end, 0.33f) + Vector3.up * 9, Vector3.Lerp(start, end, 0.66f) + Vector3.up * 9, end);
			plan.bridges.Add(whole);
			List<Vector3> garden = new List<Vector3>();
			for (int i = 3; i <= whole.Length - 4; i++)
			{
				garden.Add(whole[i] + Vector3.up * BridgeGardenLift);
			}
			plan.gardens.Add(garden.ToArray());
		}

		/// A point on a tower's glass at height y on one of its sides (its fins'), a little inside so a ribbon meets it
		private static Vector3 OnTower(Tower tower, float side, float y)
		{
			float r = RadiusAt(tower.radius, (y - tower.at.y) / tower.Height) * 0.9f;
			Quaternion turn = Quaternion.Euler(0, tower.Yaw, 0);
			return tower.at + turn * new Vector3(side * r, 0, 0) + Vector3.up * (y - tower.at.y);
		}

		/// A point on a tower's glass at height y facing another point in plan, a little inside its facets
		private static Vector3 OnAxis(Tower tower, Vector3 toward, float y)
		{
			Vector3 way = Vector3.ProjectOnPlane(toward - tower.at, Vector3.up).normalized;
			float r = RadiusAt(tower.radius, (y - tower.at.y) / tower.Height) * Elongate * 0.85f;
			return new Vector3(tower.at.x, y, tower.at.z) + way * r;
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

		/// A cubic curve as points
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

		/// The inward normal of an outline's edge from corner i
		private static Vector2 Inward(IList<Vector2> outline, int i)
		{
			float area = 0;
			for (int k = 0; k < outline.Count; k++)
			{
				Vector2 a = outline[k], b = outline[(k + 1) % outline.Count];
				area += a.x * b.y - b.x * a.y;
			}
			Vector2 e = (outline[(i + 1) % outline.Count] - outline[i]).normalized;
			return new Vector2(-e.y, e.x) * (area > 0 ? 1 : -1);
		}

		/// A convex outline with its short edges taken out (a corner dropped where an edge beside it is shorter than least), so the
		/// podium's section, swept round it far in, doesn't cross itself at a cramped corner; still convex, a little smaller
		private static List<Vector2> Simplify(List<Vector2> outline, float least)
		{
			List<Vector2> kept = new List<Vector2>(outline);
			while (kept.Count > 4)
			{
				int shortest = -1;
				float length = least;
				for (int i = 0; i < kept.Count; i++)
				{
					float edge = (kept[(i + 1) % kept.Count] - kept[i]).magnitude;
					if (edge < length)
					{
						length = edge;
						shortest = i;
					}
				}
				if (shortest < 0)
				{
					break;
				}
				// drop whichever end of the short edge loses the less area
				int a = shortest, c = (shortest + 1) % kept.Count;
				kept.RemoveAt(Corner(kept, a) < Corner(kept, c) ? a : c);
			}
			return kept;
		}

		/// The area a corner adds to an outline (the triangle it makes with its neighbours)
		private static float Corner(List<Vector2> outline, int i)
		{
			Vector2 p = outline[(i + outline.Count - 1) % outline.Count], a = outline[i], c = outline[(i + 1) % outline.Count];
			return Mathf.Abs((a.x - p.x) * (c.y - p.y) - (c.x - p.x) * (a.y - p.y)) / 2;
		}

		/// Whether a point lies inside a convex outline
		private static bool Inside(IList<Vector2> outline, Vector2 p)
		{
			for (int i = 0; i < outline.Count; i++)
			{
				if (Vector2.Dot(p - outline[i], Inward(outline, i)) < 0)
				{
					return false;
				}
			}
			return true;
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

		/// How far from a point (the middle by default) a ray along dir meets the outline
		private static float RayToEdge(IList<Vector2> outline, Vector2 dir, Vector2 from = default)
		{
			float nearest = float.PositiveInfinity;
			for (int i = 0; i < outline.Count; i++)
			{
				Vector2 a = outline[i] - from, b = outline[(i + 1) % outline.Count] - from, e = b - a;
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
