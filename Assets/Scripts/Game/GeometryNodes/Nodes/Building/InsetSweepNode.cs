using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A profile swept round a footprint, the way a leaning cob wall or a roof's rim is made: each point of the
	/// Profile (a curve in XY: x how far in from the outline, y how far up) becomes a ring, the footprint inset by x
	/// at its own height plus y, and bands of faces join the rings in order. A band faces out of the footprint where
	/// the profile rises, up where it steps in on the level and inwards where it comes down inside, so one profile
	/// can run up a wall, over a rim and down into a roof. Inner is the last ring as a curve (a roof to fill).
	[GeoNode("Building/Inset Sweep")]
	public class InsetSweepNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Footprint");
			InGeometry("Profile");
			OutGeometry("Mesh");
			OutGeometry("Inner");
		}

		public override void Run(NodeContext ctx)
		{
			var m = new MeshData();
			var inner = new CurveData();
			var profileCurves = ctx.GeometryRead("Profile").Curves;
			var profile = new List<Vector2>();
			if (profileCurves != null && profileCurves.SplineCount > 0)
			{
				for (var i = 0; i < profileCurves.SplineSize[0]; i++)
				{
					profile.Add(profileCurves.Point(0, i));
				}
			}

			if (profile.Count > 0)
			{
				foreach (var (poly, y) in RoofOps.Roofs(ctx.GeometryRead("Footprint")))
				{
					var n = poly.Count;
					var rings = new List<int[]>();
					List<Vector2> last = null;
					foreach (var p in profile)
					{
						last = BuildingOps.Inset(poly, p.x);
						var ids = new int[n];
						for (var k = 0; k < n; k++)
						{
							ids[k] = m.AddPoint(new Vector3(last[k].x, y + p.y, last[k].y));
						}
						rings.Add(ids);
					}

					// The outline runs anticlockwise in plan, so (a, b, b + 1, a + 1) faces away from the band's turn
					for (var j = 0; j + 1 < rings.Count; j++)
					{
						for (var k = 0; k < n; k++)
						{
							var k1 = (k + 1) % n;
							m.AddFace(rings[j][k], rings[j + 1][k], rings[j + 1][k1], rings[j][k1]);
						}
					}

					var top = y + profile[profile.Count - 1].y;
					var points = new List<Vector3>(n);
					foreach (var q in last)
					{
						points.Add(new Vector3(q.x, top, q.y));
					}
					inner.AddSpline(points, true);
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = m });
			ctx.Set("Inner", new Geometry { Curves = inner });
		}
	}
}
