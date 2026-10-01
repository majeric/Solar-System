using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Points in order become a poly spline (the curve of a scattered path, a mesh's outline)
	[GeoNode("Curve/Points to Curve")]
	public class PointsToCurveNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Points");
			InBool("Cyclic");
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Points");
			var c = new CurveData();
			var list = MeshOps.PointList(g);
			if (list != null && list.Count > 0) c.AddSpline(list, ctx.Bool("Cyclic"));
			ctx.Set("Curve", new Geometry { Curves = c });
		}
	}
}
