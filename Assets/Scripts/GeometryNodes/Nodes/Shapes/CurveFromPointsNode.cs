using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GeometryNodes
{
	/// A poly curve through points typed as text ("x,y,z; x,y,z; ..."), so an outline or a path with known
	/// coordinates (a hull section, a loft's spine) needs one node rather than a chain of Points nodes. A fourth
	/// number on a point is its radius (Curve to Mesh scales its profile by it); two numbers mean z = 0.
	[GeoNode("Curve/Curve From Points")]
	public class CurveFromPointsNode : GeoNode
	{
		public override void Define()
		{
			SettingToggle("Cyclic", false);
			InString("Points", "0,0,0; 1,0,0; 1,0,1");
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var pts = new List<Vector3>();
			var radii = new List<float>();
			var anyRadius = false;
			foreach (var token in ctx.String("Points").Split(';', '\n'))
			{
				var parts = token.Split(',');
				var v = new float[4];
				var n = 0;
				foreach (var p in parts)
				{
					var s = p.Trim();
					if (s.Length == 0)
					{
						continue;
					}
					if (n < 4 && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
					{
						v[n++] = f;
					}
				}

				if (n < 2)
				{
					continue;
				}
				pts.Add(new Vector3(v[0], v[1], n > 2 ? v[2] : 0));
				radii.Add(n > 3 ? v[3] : 1);
				if (n > 3)
				{
					anyRadius = true;
				}
			}

			var c = new CurveData();
			if (pts.Count > 0)
			{
				c.AddSpline(pts, ctx.SettingBool("Cyclic") && pts.Count > 2);
				if (anyRadius)
				{
					c.PointAttrs.Set("radius", radii.ToArray());
				}
			}

			ctx.Set("Curve", new Geometry { Curves = c });
		}
	}
}
