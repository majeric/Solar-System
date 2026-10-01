using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A circle in the XZ plane (so it lies on the ground); the profile for Curve to Mesh wants XY, see "Plane"
	[GeoNode("Curve/Curve Circle")]
	public class CurveCircleNode : GeoNode
	{
		public override void Define()
		{
			Setting("Plane", "XZ", "XZ", "XY");
			InInt("Resolution", 16);
			InFloat("Radius", 1);
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var n = Mathf.Max(3, ctx.Int("Resolution"));
			var r = ctx.Float("Radius");
			var xy = ctx.Setting("Plane") == "XY";
			var pts = new List<Vector3>();
			for (var i = 0; i < n; i++)
			{
				var a = i * Mathf.PI * 2 / n;
				pts.Add(xy ? new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0) : new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
			}

			var c = new CurveData();
			c.AddSpline(pts, true);
			ctx.Set("Curve", new Geometry { Curves = c });
		}
	}
}
