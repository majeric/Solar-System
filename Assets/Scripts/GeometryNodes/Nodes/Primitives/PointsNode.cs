using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A single point cloud point (or several, with Count) at a position: the start of an instancing chain
	[GeoNode("Mesh/Points")]
	public class PointsNode : GeoNode
	{
		public override void Define()
		{
			InInt("Count", 1);
			InVector("Position");
			OutGeometry("Points");
		}

		public override void Run(NodeContext ctx)
		{
			var count = Mathf.Max(0, ctx.Int("Count"));
			var cloud = new PointCloud();
			for (var i = 0; i < count; i++) cloud.Add(Vector3.zero);
			var g = new Geometry { Points = cloud };
			var pos = ctx.Field("Position").Vectors(new FieldContext(g, Domain.Point));
			for (var i = 0; i < count; i++) cloud.Positions[i] = pos[i];
			ctx.Set("Points", g);
		}
	}
}
