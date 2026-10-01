using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A closed four-sided curve in the XY plane (Curve to Mesh's profile plane), centred: a rectangle, or a
	/// trapezoid with different top and bottom widths. Swept along a circle it makes a ring with that section.
	[GeoNode("Curve/Quadrilateral")]
	public class QuadrilateralNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Rectangle", "Rectangle", "Trapezoid");
			InFloat("Width", 2);
			InFloat("Height", 2);
			InFloat("Bottom Width", 4);
			InFloat("Top Width", 2);
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var h = ctx.Float("Height") * 0.5f;
			var trapezoid = ctx.Setting("Mode") == "Trapezoid";
			var bottom = (trapezoid ? ctx.Float("Bottom Width") : ctx.Float("Width")) * 0.5f;
			var top = (trapezoid ? ctx.Float("Top Width") : ctx.Float("Width")) * 0.5f;
			// Clockwise seen from +Z: swept by Curve to Mesh, the faces then point out of the tube
			var pts = new List<Vector3> { new(-bottom, -h, 0), new(-top, h, 0), new(top, h, 0), new(bottom, -h, 0) };
			var c = new CurveData();
			c.AddSpline(pts, true);
			ctx.Set("Curve", new Geometry { Curves = c });
		}
	}
}
