using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Transform")]
	public class TransformNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			InVector("Translation");
			InVector("Rotation");
			InVector("Scale", Vector3.one);
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			g.Transform(Matrix4x4.TRS(ctx.Vector("Translation"), Quaternion.Euler(ctx.Vector("Rotation")), ctx.Vector("Scale")));
			ctx.Set("Geometry", g);
		}
	}
}
