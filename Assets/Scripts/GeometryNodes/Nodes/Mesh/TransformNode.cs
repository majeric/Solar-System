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
			// Baking: a Live value moving geometry makes what it moves a piece of its own, frozen once and moved
			// by its transform at runtime
			if (ctx.Evaluator.Tracking != null && (ctx.IsLive("Translation") || ctx.IsLive("Rotation") || ctx.IsLive("Scale")))
				ctx.Evaluator.Tracking.MakePiece(ctx, g);
			g.Transform(Matrix4x4.TRS(ctx.Vector("Translation"), Quaternion.Euler(ctx.Vector("Rotation")), ctx.Vector("Scale")));
			ctx.Set("Geometry", g);
		}
	}
}
