using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// The grammar's doors (TownGrammar.Door): a dark glass door under a white frame and a small canopy, standing
	/// Offset out from each footprint outline (clear of the slab rim). Front: one door at the outline's point furthest
	/// towards Front. Along Front: a door every Spacing along the runs of the outline that face Front (shops 12 m,
	/// city 18 m, houses 8 m). With Face Towards connected (curves: the paths), Front is the way from each footprint's
	/// middle to the nearest of them. Doors outputs a point at each door's foot, facing out, for paths to run to.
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
			InFloat("Height", 2.5f);
			InFloat("Spacing", 12);
			InFloat("Offset", 0.4f);
			InColor("Frame Color", FloorsNode.White);
			InColor("Glass Color", DarkGlass);
			OutGeometry("Mesh");
			OutGeometry("Doors");
		}

		public override void Run(NodeContext ctx)
		{
			var along = ctx.Setting("Mode") == "Along Front";
			var front3 = ctx.Vector("Front");
			var front = new Vector2(front3.x, front3.z);
			front = front.sqrMagnitude > 1e-8f ? front.normalized : Vector2.up;
			var width = Mathf.Max(0.3f, ctx.Float("Width"));
			var height = Mathf.Max(0.5f, ctx.Float("Height"));
			var spacing = Mathf.Max(1, ctx.Float("Spacing"));
			var y0 = ctx.Float("Base Height");
			var frame = ctx.Color("Frame Color");
			var glass = ctx.Color("Glass Color");
			var w = new PrismWriter();
			var doors = new PointCloud();
			var rotations = new List<Vector3>();
			var towards = ctx.GeometryRead("Face Towards").Curves;
			foreach (var footprint in BuildingOps.Outlines(ctx.GeometryRead("Footprint")))
			{
				var poly = BuildingOps.Inset(footprint, -ctx.Float("Offset"));
				if (towards != null && towards.PointCount > 1) front = Towards(towards, RoofOps.Centre(footprint), front);
				foreach (var (at, normal) in along ? AlongFront(poly, front, spacing) : new List<(Vector2, Vector2)> { FrontMost(poly, front) })
				{
					Door(w, at, normal, y0, width, height, frame, glass);
					doors.Add(new Vector3(at.x, y0, at.y));
					rotations.Add(new Vector3(0, Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg, 0));
				}
			}

			doors.Attrs.Set("rotation", rotations.ToArray());
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Doors", new Geometry { Points = doors });
		}

		/// The direction in plan from p to the nearest point of the curves (fallback when p is on them)
		public static Vector2 Towards(CurveData c, Vector2 p, Vector2 fallback)
		{
			var best = float.MaxValue;
			var nearest = p;
			for (var s = 0; s < c.SplineCount; s++)
			{
				var n = c.SplineSize[s];
				var count = c.Cyclic[s] ? n : n - 1;
				for (var k = 0; k < count; k++)
				{
					var a3 = c.Point(s, k);
					var b3 = c.Point(s, (k + 1) % n);
					var a = new Vector2(a3.x, a3.z);
					var seg = new Vector2(b3.x, b3.z) - a;
					var t = seg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, seg) / seg.sqrMagnitude) : 0;
					var q = a + seg * t;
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
			var best = 0;
			for (var k = 1; k < poly.Count; k++)
			{
				if (Vector2.Dot(poly[k], front) > Vector2.Dot(poly[best], front) + 1e-4f) best = k;
			}

			// A flat front (two points level with the best): the door goes in the middle of that edge
			var n = poly.Count;
			foreach (var other in new[] { (best + 1) % n, (best - 1 + n) % n })
			{
				if (Vector2.Dot(poly[other] - poly[best], front) < -1e-3f) continue;
				var edge = poly[other] - poly[best];
				var flat = new Vector2(edge.y, -edge.x).normalized;
				return ((poly[best] + poly[other]) / 2, Vector2.Dot(flat, front) < 0 ? -flat : flat);
			}

			var tangent = (poly[(best + 1) % n] - poly[(best - 1 + n) % n]).normalized;
			var normal = new Vector2(tangent.y, -tangent.x);
			if (Vector2.Dot(normal, front) < 0) normal = -normal;
			return (poly[best], normal);
		}

		/// Every spacing along each run of edges facing front (outward normal within 45 degrees of it), from half a
		/// spacing in
		private static List<(Vector2, Vector2)> AlongFront(List<Vector2> poly, Vector2 front, float spacing)
		{
			var result = new List<(Vector2, Vector2)>();
			var n = poly.Count;
			bool Faces(int k)
			{
				var e = poly[(k + 1) % n] - poly[k];
				return e.sqrMagnitude > 1e-8f && Vector2.Dot(new Vector2(e.y, -e.x).normalized, front) > 0.7f;
			}

			// Start after an edge that doesn't face front, so no run is split at the outline's first point
			var start = 0;
			while (start < n && Faces(start)) start++;
			if (start == n) return result;
			var travelled = spacing / 2;
			for (var i = 1; i <= n; i++)
			{
				var k = (start + i) % n;
				if (!Faces(k))
				{
					travelled = spacing / 2;
					continue;
				}

				var a = poly[k];
				var b = poly[(k + 1) % n];
				var length = (b - a).magnitude;
				var normal = new Vector2(b.y - a.y, -(b.x - a.x)) / length;
				while (travelled < length)
				{
					result.Add((Vector2.Lerp(a, b, travelled / length), normal));
					travelled += spacing;
				}

				travelled -= length;
			}

			return result;
		}

		/// The door: a thin glass leaf 0.12 m out, white posts and lintel round it, a canopy above
		private static void Door(PrismWriter w, Vector2 at, Vector2 normal, float y0, float width, float height, Color frame, Color glass)
		{
			var t = new Vector2(-normal.y, normal.x);
			var foot = at + normal * 0.12f;
			Box(w, foot, t, normal, width / 2, 0.025f, y0, y0 + height, glass);
			Box(w, foot - t * (width / 2 + 0.1f) + normal * 0.05f, t, normal, 0.1f, 0.1f, y0, y0 + height, frame);
			Box(w, foot + t * (width / 2 + 0.1f) + normal * 0.05f, t, normal, 0.1f, 0.1f, y0, y0 + height, frame);
			Box(w, foot + normal * 0.05f, t, normal, width / 2 + 0.2f, 0.1f, y0 + height, y0 + height + 0.2f, frame);
			Box(w, foot + normal * 0.6f, t, normal, width / 2 + 0.5f, 0.65f, y0 + height + 0.27f, y0 + height + 0.43f, frame);
		}

		/// A closed box standing from y0 to y1, half widths along t and n
		private static void Box(PrismWriter w, Vector2 c, Vector2 t, Vector2 n, float ht, float hn, float y0, float y1, Color colour)
		{
			var rect = new List<Vector2> { c + t * ht - n * hn, c + t * ht + n * hn, c - t * ht + n * hn, c - t * ht - n * hn };
			if (BuildingOps.SignedArea(rect) < 0) rect.Reverse();
			w.Prism(rect, y0, y1, colour, colour, colour);
		}
	}
}
