using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The grammar's doors (TownGrammar.Door): a dark glass door under a white frame and a small canopy, standing
	/// Offset out from each footprint outline (clear of the slab rim). Front: one door at the outline's point furthest
	/// towards Front. Along Front: a door every Spacing along the runs of the outline that face Front (shops 12 m,
	/// city 18 m, houses 8 m). With Face Towards connected (curves: the paths), Front is the way from each footprint's
	/// middle to the nearest of them. Doors outputs a point at each door's foot, facing out, for paths to run to.
	/// Stoop: on falling ground a stone step under each threshold, from the wall out past the door and down into the
	/// ground (read as Foundation reads it: the Ground mesh, else the scene's colliders), so no door hangs in the air.
	/// Only for doors built where they stand: a building made at the origin and moved after would read the ground
	/// at the origin.
	[GeoNode("Building/Doors")]
	public class DoorsNode : GeoNode
	{
		public static readonly Color DarkGlass = new(0.13f, 0.27f, 0.45f);

		public override void Define()
		{
			Setting("Mode", "Front", "Front", "Along Front");
			InGeometry("Footprint");
			InFloat("Base Height");
			InVector("Front", Vector3.forward);
			InGeometry("Face Towards");
			InFloat("Width", 1.8f);
			InFloat("Height", 2.8f);
			InFloat("Spacing", 12);
			InFloat("Offset", 0.4f);
			InColor("Frame Color", FloorsNode.White);
			InColor("Glass Color", DarkGlass);
			InBool("Stoop");
			InGeometry("Ground");
			OutGeometry("Mesh");
			OutGeometry("Doors");
		}

		public override void Run(NodeContext ctx)
		{
			bool along = ctx.Setting("Mode") == "Along Front";
			Vector3 front3 = ctx.Vector("Front");
			Vector2 front = new Vector2(front3.x, front3.z);
			front = front.sqrMagnitude > 1e-8f ? front.normalized : Vector2.up;
			float width = Mathf.Max(0.3f, ctx.Float("Width"));
			float height = Mathf.Max(0.5f, ctx.Float("Height"));
			float spacing = Mathf.Max(1, ctx.Float("Spacing"));
			float y0 = ctx.Float("Base Height");
			Color frame = ctx.Color("Frame Color");
			Color glass = ctx.Color("Glass Color");
			PrismWriter w = new PrismWriter();
			PointCloud doors = new PointCloud();
			List<Vector3> rotations = new List<Vector3>();
			CurveData towards = ctx.GeometryRead("Face Towards").Curves;
			Stoops stoop = ctx.Bool("Stoop") ? new Stoops(ctx) : null;
			float offset = ctx.Float("Offset");
			foreach (List<Vector2> footprint in BuildingOps.Outlines(ctx.GeometryRead("Footprint")))
			{
				List<Vector2> poly = BuildingOps.Inset(footprint, -offset);
				if (towards != null && towards.PointCount > 1)
				{
					front = Towards(towards, RoofOps.Centre(footprint), front);
				}
				foreach ((Vector2 at, Vector2 normal) in along ? AlongFront(poly, front, spacing, width / 2 + 0.6f) : new List<(Vector2, Vector2)> { FrontMost(poly, front) })
				{
					Door(w, footprint, at, normal, y0, width, height, frame, glass);
					stoop?.Add(w, at, normal, y0, width + 0.6f, offset);
					doors.Add(new Vector3(at.x, y0, at.y));
					rotations.Add(new Vector3(0, Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg, 0));
				}
			}

			doors.Attrs.Set("rotation", rotations.ToArray());
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Doors", new Geometry { Points = doors });
		}

		/// Stone steps under thresholds over falling ground
		private sealed class Stoops
		{
			private readonly ProximityTree _tree;
			private readonly Matrix4x4 _toWorld;
			private readonly Matrix4x4 _toLocal;

			public Stoops(NodeContext ctx)
			{
				Geometry ground = ctx.GeometryRead("Ground");
				if (ground.Mesh != null && ground.Mesh.FaceCount > 0)
				{
					ProximityPrimitives prims = new ProximityPrimitives();
					prims.AddFaces(ground.Mesh);
					_tree = new ProximityTree(prims);
				}

				_toWorld = ctx.Evaluator?.LocalToWorld ?? Matrix4x4.identity;
				_toLocal = _toWorld.inverse;
			}

			/// A block from the wall (offset back from the door) to 0.8 m in front of it, wide across, its top just under
			/// the threshold, down to 0.3 m below the lowest ground under it; none where the ground doesn't fall away
			public void Add(PrismWriter w, Vector2 at, Vector2 normal, float y0, float wide, float offset)
			{
				Vector2 across = new Vector2(normal.y, -normal.x) * wide / 2;
				Vector2 back = at - normal * offset;
				Vector2 front = at + normal * 0.8f;
				List<Vector2> outline = new List<Vector2> { back - across, front - across, front + across, back + across };
				if (BuildingOps.SignedArea(outline) < 0)
				{
					outline.Reverse();
				}
				float low = float.MaxValue;
				foreach (Vector2 p in outline)
				{
					if (FoundationNode.Ground(p, y0 + 100, _tree, _toWorld, _toLocal, -1, out float y))
					{
						low = Mathf.Min(low, y);
					}
				}

				if (low == float.MaxValue || low > y0 - 0.05f)
				{
					return;
				}
				w.Prism(outline, low - 0.3f, y0 - 0.01f, FoundationNode.Stone, FoundationNode.Stone, FoundationNode.Stone);
			}
		}

		/// The direction in plan from p to the nearest point of the curves (fallback when p is on them)
		public static Vector2 Towards(CurveData c, Vector2 p, Vector2 fallback)
		{
			float best = float.MaxValue;
			Vector2 nearest = p;
			for (int s = 0; s < c.SplineCount; s++)
			{
				int n = c.SplineSize[s];
				int count = c.Cyclic[s] ? n : n - 1;
				for (int k = 0; k < count; k++)
				{
					Vector3 a3 = c.Point(s, k);
					Vector3 b3 = c.Point(s, (k + 1) % n);
					Vector2 a = new Vector2(a3.x, a3.z);
					Vector2 seg = new Vector2(b3.x, b3.z) - a;
					float t = seg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, seg) / seg.sqrMagnitude) : 0;
					Vector2 q = a + seg * t;
					if ((q - p).sqrMagnitude < best)
					{
						best = (q - p).sqrMagnitude;
						nearest = q;
					}
				}
			}

			return (nearest - p).sqrMagnitude > 1e-6f ? (nearest - p).normalized : fallback;
		}

		/// The point furthest towards front, facing out along the outline's normal there
		private static (Vector2, Vector2) FrontMost(List<Vector2> poly, Vector2 front)
		{
			int best = 0;
			for (int k = 1; k < poly.Count; k++)
			{
				if (Vector2.Dot(poly[k], front) > Vector2.Dot(poly[best], front) + 1e-4f)
				{
					best = k;
				}
			}

			// A flat front (two points level with the best): the door goes in the middle of that edge
			int n = poly.Count;
			foreach (int other in new[] { (best + 1) % n, (best - 1 + n) % n })
			{
				if (Vector2.Dot(poly[other] - poly[best], front) < -1e-3f)
				{
					continue;
				}
				Vector2 edge = poly[other] - poly[best];
				Vector2 flat = new Vector2(edge.y, -edge.x).normalized;
				return ((poly[best] + poly[other]) / 2, Vector2.Dot(flat, front) < 0 ? -flat : flat);
			}

			Vector2 tangent = (poly[(best + 1) % n] - poly[(best - 1 + n) % n]).normalized;
			Vector2 normal = new Vector2(tangent.y, -tangent.x);
			if (Vector2.Dot(normal, front) < 0)
			{
				normal = -normal;
			}
			return (poly[best], normal);
		}

		/// Along each run of edges facing front (outward normal within 45 degrees of it): a door every spacing from half a spacing in,
		/// none nearer a run's end than clear (half a door and its frame), so no door hangs past the end of its wall (Majeric's review)
		private static List<(Vector2, Vector2)> AlongFront(List<Vector2> poly, Vector2 front, float spacing, float clear)
		{
			List<(Vector2, Vector2)> result = new List<(Vector2, Vector2)>();
			int n = poly.Count;
			bool Faces(int k)
			{
				Vector2 e = poly[(k + 1) % n] - poly[k];
				return e.sqrMagnitude > 1e-8f && Vector2.Dot(new Vector2(e.y, -e.x).normalized, front) > 0.7f;
			}

			// Start after an edge that doesn't face front, so no run is split at the outline's first point
			int start = 0;
			while (start < n && Faces(start))
			{
				start++;
			}
			if (start == n)
			{
				return result;
			}

			List<int> run = new List<int>();
			for (int i = 1; i <= n + 1; i++)
			{
				int k = (start + i) % n;
				if (i <= n && Faces(k))
				{
					run.Add(k);
					continue;
				}
				if (run.Count == 0)
				{
					continue;
				}

				float total = 0;
				foreach (int e in run)
				{
					total += (poly[(e + 1) % n] - poly[e]).magnitude;
				}
				// (a run whose one door would stand too near its end takes it at its middle instead)
				List<float> places = new List<float>();
				for (float d = spacing / 2; d <= total - clear; d += spacing)
				{
					if (d >= clear)
					{
						places.Add(d);
					}
				}
				if (places.Count == 0 && total >= 2 * clear && spacing / 2 < total)
				{
					places.Add(total / 2);
				}
				foreach (float d in places)
				{
					float left = d;
					foreach (int e in run)
					{
						Vector2 a = poly[e];
						Vector2 b = poly[(e + 1) % n];
						float length = (b - a).magnitude;
						if (left <= length)
						{
							result.Add((Vector2.Lerp(a, b, left / length), new Vector2(b.y - a.y, -(b.x - a.x)) / length));
							break;
						}
						left -= length;
					}
				}
				run.Clear();
			}

			return result;
		}

		/// How far back from p along dir the outline's nearest edge lies (m); none crossed: fallback
		private static float Behind(List<Vector2> poly, Vector2 p, Vector2 dir, float fallback)
		{
			float best = float.MaxValue;
			for (int k = 0; k < poly.Count; k++)
			{
				Vector2 a = poly[k];
				Vector2 e = poly[(k + 1) % poly.Count] - a;
				float den = dir.x * e.y - dir.y * e.x;
				if (Mathf.Abs(den) < 1e-8f)
				{
					continue;
				}
				Vector2 ap = a - p;
				float t = (ap.x * e.y - ap.y * e.x) / den;
				float u = (ap.x * dir.y - ap.y * dir.x) / den;
				if (t >= -0.01f && u >= 0 && u <= 1)
				{
					best = Mathf.Min(best, t);
				}
			}

			return best == float.MaxValue ? fallback : Mathf.Max(0, best);
		}

		/// The door: a thin glass leaf 0.12 m out, white posts and lintel round it, a canopy above. The posts, lintel and canopy reach
		/// back past the footprint's outline into the wall, however far out the door stands (Offset) and however the wall curves
		/// behind it, so no gap opens between frame and wall (Majeric's review: "doors and windows aren't flush with the building")
		private static void Door(PrismWriter w, List<Vector2> footprint, Vector2 at, Vector2 normal, float y0, float width, float height, Color frame, Color glass)
		{
			Vector2 t = new Vector2(-normal.y, normal.x);
			Vector2 foot = at + normal * 0.12f;
			float side = width / 2 + 0.1f;
			float Back(Vector2 p) => Mathf.Min(3, Behind(footprint, p, -normal, 0.12f) + 0.1f);
			float left = Back(foot - t * side), right = Back(foot + t * side), deepest = Mathf.Max(Mathf.Max(left, right), Back(foot));
			Box(w, foot, t, normal, width / 2, 0.025f, y0, y0 + height, glass);
			// The posts run on into the lintel, so the two are solids that overlap rather than meet edge to edge
			Post(w, foot - t * side, t, normal, 0.1f, 0.15f, left, y0, y0 + height + 0.1f, frame);
			Post(w, foot + t * side, t, normal, 0.1f, 0.15f, right, y0, y0 + height + 0.1f, frame);
			Post(w, foot, t, normal, width / 2 + 0.2f, 0.15f, deepest, y0 + height, y0 + height + 0.2f, frame);
			Post(w, foot, t, normal, width / 2 + 0.5f, 1.25f, deepest, y0 + height + 0.27f, y0 + height + 0.43f, frame);
		}

		/// A closed box centred across at c, from front out along n to back behind it
		private static void Post(PrismWriter w, Vector2 c, Vector2 t, Vector2 n, float ht, float front, float back, float y0, float y1, Color colour) =>
			Box(w, c + n * ((front - back) / 2), t, n, ht, (front + back) / 2, y0, y1, colour);

		/// A closed box standing from y0 to y1, half widths along t and n
		private static void Box(PrismWriter w, Vector2 c, Vector2 t, Vector2 n, float ht, float hn, float y0, float y1, Color colour)
		{
			List<Vector2> rect = new List<Vector2> { c + t * ht - n * hn, c + t * ht + n * hn, c - t * ht + n * hn, c - t * ht - n * hn };
			if (BuildingOps.SignedArea(rect) < 0)
			{
				rect.Reverse();
			}
			w.Prism(rect, y0, y1, colour, colour, colour);
		}
	}
}
