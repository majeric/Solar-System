using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Copies points into a point cloud from any geometry (instances' origins, curve points, mesh points)
	[GeoNode("Point/Geometry to Points")]
	public class GeometryToPointsNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			OutGeometry("Points");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead();
			var cloud = new PointCloud();
			var list = MeshOps.PointList(g);
			if (list != null)
			{
				foreach (var p in list) cloud.Add(p);
				var attrs = g.Attributes(Domain.Point);
				if (attrs != null) cloud.Attrs.CopyAll(attrs);
			}
			else if (g.Instances != null)
			{
				for (var i = 0; i < g.Instances.Count; i++) cloud.Add(g.Instances.Transforms[i].GetColumn(3));
				cloud.Attrs.CopyAll(g.Instances.Attrs);
			}

			ctx.Set("Points", new Geometry { Points = cloud });
		}
	}
}
