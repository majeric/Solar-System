using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A building's footprint outline, the town grammar's shapes: a cyclic curve on the ground, counter-clockwise,
	/// centred, width along x and depth along z (the front is +z). With a Plot connected (a rectangle, such as a
	/// region from Plots Along Way) the shape is fitted inside it instead, Plot Margin in from its edges: its width
	/// along the plot's longer side, centred on it and at its height.
	[GeoNode("Building/Footprint")]
	public class FootprintNode : GeoNode
	{
		public override void Define()
		{
			Setting("Shape", "Rounded Rect", "Rounded Rect", "Circle", "Superellipse", "Capsule", "Band");
			InFloat("Width", 20);
			InFloat("Depth", 14);
			InFloat("Corner Radius", 3);
			InFloat("Exponent", 3);
			InFloat("Sag", 4);
			InInt("Resolution", 24);
			InFloat("Rotation");
			InGeometry("Plot");
			InFloat("Plot Margin", 0.5f);
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			float hx = Mathf.Max(0.05f, ctx.Float("Width") / 2);
			float hy = Mathf.Max(0.05f, ctx.Float("Depth") / 2);
			float a = ctx.Float("Rotation") * Mathf.Deg2Rad;
			Vector3 centre = Vector3.zero;
			List<List<Vector2>> plots = BuildingOps.Outlines(ctx.GeometryRead("Plot"));
			if (plots.Count > 0 && plots[0].Count >= 4)
			{
				List<Vector2> plot = plots[0];
				float margin = ctx.Float("Plot Margin");
				Vector2 e0 = plot[1] - plot[0];
				Vector2 e1 = plot[2] - plot[1];
				if (e1.sqrMagnitude > e0.sqrMagnitude)
				{
					(e0, e1) = (e1, e0);
				}
				hx = Mathf.Max(0.05f, e0.magnitude / 2 - margin);
				hy = Mathf.Max(0.05f, e1.magnitude / 2 - margin);
				// Local x along the first edge: the turn below maps (1, 0) to (cos a, -sin a)
				a = Mathf.Atan2(-e0.y, e0.x);
				Vector2 mid = Vector2.zero;
				foreach (Vector2 p in plot)
				{
					mid += p;
				}
				mid /= plot.Count;
				CurveData curves0 = ctx.GeometryRead("Plot").Curves;
				centre = new Vector3(mid.x, curves0 != null && curves0.PointCount > 0 ? curves0.Positions[0].y : 0, mid.y);
			}

			int res = Mathf.Clamp(ctx.Int("Resolution"), 4, 256);
			List<Vector2> poly = ctx.Setting("Shape") switch
			{
				"Circle" => BuildingOps.Superellipse(hx, hx, 2, res),
				"Superellipse" => BuildingOps.Superellipse(hx, hy, ctx.Float("Exponent"), res),
				"Capsule" => BuildingOps.Capsule(hx, hy, Mathf.Max(2, res / 2)),
				"Band" => BuildingOps.Band(hx, hy * 2, ctx.Float("Sag"), Mathf.Max(2, res / 2)),
				_ => BuildingOps.RoundedRect(hx, hy, ctx.Float("Corner Radius"), Mathf.Max(0, res / 8)),
			};
			// Turned about y without a Quaternion, so the node's maths also runs outside Unity (the harness)
			float cos = Mathf.Cos(a);
			float sin = Mathf.Sin(a);
			Vector3[] points = new Vector3[poly.Count];
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = centre + new Vector3(poly[i].x * cos + poly[i].y * sin, 0, -poly[i].x * sin + poly[i].y * cos);
			}
			CurveData curves = new CurveData();
			curves.AddSpline(points, true);
			ctx.Set("Curve", new Geometry { Curves = curves });
		}
	}
}
