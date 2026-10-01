using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Merge by Distance")]
	public class MergeByDistanceNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			InSelection();
			InFloat("Distance", 0.001f);
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var d = ctx.Float("Distance");
			if (g.Mesh != null && g.Mesh.PointCount > 0)
			{
				var sel = ctx.Field("Selection").Bools(new FieldContext(g, Domain.Point, g.Mesh.PointCount));
				MeshOps.MergeByDistance(g.Mesh, d, sel);
			}

			if (g.Points != null && g.Points.Count > 0)
			{
				var sel = ctx.Field("Selection").Bools(new FieldContext(g, Domain.Point, g.Points.Count));
				MeshOps.MergeByDistance(g.Points, d, sel);
			}

			ctx.Set("Geometry", g);
		}
	}
}
