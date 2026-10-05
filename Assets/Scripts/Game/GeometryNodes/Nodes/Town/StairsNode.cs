using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Stairs along a curve whose points carry the heights (FairWeatherStructures.Stairs): each segment that rises or
	/// falls is a flight of treads Riser high at most (0.18 m), each a closed slab; a level segment is a landing.
	/// Concrete stringers 0.12 m thick run up both sides from 0.3 m under the pitch line to 1 m over it, as a
	/// handrail wall. Width 2.5 m, as the skywalks' stairs.
	[GeoNode("Town/Stairs")]
	public class StairsNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Curve");
			InFloat("Width", 2.5f);
			InFloat("Riser", 0.18f);
			InFloat("Tread Depth", 0.18f);
			InColor("Tread Color", WayNode.Paving);
			InColor("Stringer Color", WayNode.Concrete);
			InBool("Colliders", true);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var half = Mathf.Max(0.2f, ctx.Float("Width") / 2);
			var riser = Mathf.Max(0.05f, ctx.Float("Riser"));
			var slab = Mathf.Max(0.02f, ctx.Float("Tread Depth"));
			var tread = ctx.Color("Tread Color");
			var stringer = ctx.Color("Stringer Color");
			var w = new PrismWriter();
			var withColliders = ctx.Bool("Colliders");
			var colliders = new System.Collections.Generic.List<IColliderData>();
			var curves = ctx.GeometryRead("Curve").Curves;
			for (var s = 0; curves != null && s < curves.SplineCount; s++)
			{
				var n = curves.SplineSize[s];
				for (var i = 0; i + 1 < n; i++)
				{
					var a = curves.Point(s, i);
					var b = curves.Point(s, i + 1);
					var plan = new Vector2(b.x - a.x, b.z - a.z);
					if (plan.sqrMagnitude < 1e-6f)
					{
						continue;
					}
					var dir = plan.normalized;
					var right = new Vector2(dir.y, -dir.x);
					var rise = b.y - a.y;
					var steps = Mathf.Abs(rise) < 0.01f ? 1 : Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(rise) / riser - 1e-4f));
					for (var k = 0; k < steps; k++)
					{
						var t0 = (float)k / steps;
						var t1 = (float)(k + 1) / steps;
						// Each tread at the lower of its two ends: a riser below the top, the last one on the foot
						var top = Mathf.Min(Mathf.Lerp(a.y, b.y, t0), Mathf.Lerp(a.y, b.y, t1));
						var p0 = new Vector2(a.x, a.z) + plan * t0;
						var p1 = new Vector2(a.x, a.z) + plan * t1;
						w.Prism(Rect(p0, p1, right, -half, half), top - slab, top, tread, tread, tread);
					}

					foreach (var side in new[] { -1f, 1f })
					{
						var x0 = side < 0 ? -half - 0.12f : half;
						var x1 = side < 0 ? -half : half + 0.12f;
						SlopedBox(w, new Vector2(a.x, a.z), new Vector2(b.x, b.z), right, x0, x1, a.y, b.y, -0.3f, 1.0f, stringer);
					}

					if (withColliders)
					{
						FlightColliders(a, b, half, colliders);
					}
				}
			}

			var result = new Geometry { Mesh = w.Finish(null) };
			result.Colliders.AddRange(colliders);
			ctx.Set("Mesh", result);
		}

		/// A flight's colliders (box colliders on what's walked on): a ramp under the treads, its top along the line of
		/// their fronts so feet climb smoothly instead of catching on each step, and the two stringer walls beside it
		private static void FlightColliders(Vector3 a, Vector3 b, float half, System.Collections.Generic.List<IColliderData> into)
		{
			var along = b - a;
			var length = along.magnitude;
			if (length < 1e-3f)
			{
				return;
			}
			var rotation = Quaternion.LookRotation(along / length, Vector3.up);
			var middle = (a + b) / 2;
			into.Add(new BoxColliderData { Centre = middle + rotation * new Vector3(0, -0.15f, 0), Rotation = rotation, Size = new Vector3(half * 2, 0.3f, length) });
			foreach (var side in new[] { -1f, 1f })
			{
				into.Add(new BoxColliderData { Centre = middle + rotation * new Vector3(side * (half + 0.06f), 0.35f, 0), Rotation = rotation, Size = new Vector3(0.12f, 1.3f, length) });
			}
		}

		private static System.Collections.Generic.List<Vector2> Rect(Vector2 p0, Vector2 p1, Vector2 right, float x0, float x1)
		{
			var rect = new System.Collections.Generic.List<Vector2> { p0 + right * x0, p0 + right * x1, p1 + right * x1, p1 + right * x0 };
			if (BuildingOps.SignedArea(rect) < 0)
			{
				rect.Reverse();
			}
			return rect;
		}

		/// A closed box from a to b across x0..x1, its bottom and top following the slope from ya to yb
		private static void SlopedBox(PrismWriter w, Vector2 a, Vector2 b, Vector2 right, float x0, float x1, float ya, float yb, float below, float above, Color colour)
		{
			Vector3 P(Vector2 p, float x, float y) => new(p.x + right.x * x, y, p.y + right.y * x);
			var along = new Vector3(b.x - a.x, 0, b.y - a.y).normalized;
			var r3 = new Vector3(right.x, 0, right.y);
			var up = Vector3.Cross(along + Vector3.up * (yb - ya) / Mathf.Max(1e-4f, (b - a).magnitude), r3);
			if (up.y < 0)
			{
				up = -up;
			}
			var a0 = new[] { P(a, x0, ya + below), P(a, x1, ya + below), P(a, x1, ya + above), P(a, x0, ya + above) };
			var b0 = new[] { P(b, x0, yb + below), P(b, x1, yb + below), P(b, x1, yb + above), P(b, x0, yb + above) };
			w.Polygon(a0, -along, colour);
			w.Polygon(b0, along, colour);
			w.Polygon(new[] { a0[0], a0[1], b0[1], b0[0] }, -up, colour);
			w.Polygon(new[] { a0[3], a0[2], b0[2], b0[3] }, up, colour);
			w.Polygon(new[] { a0[1], a0[2], b0[2], b0[1] }, r3, colour);
			w.Polygon(new[] { a0[0], a0[3], b0[3], b0[0] }, -r3, colour);
		}
	}
}
