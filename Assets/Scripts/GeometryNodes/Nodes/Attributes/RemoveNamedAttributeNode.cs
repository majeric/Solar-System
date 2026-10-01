using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Attribute/Remove Named Attribute")]
	public class RemoveNamedAttributeNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			InString("Name");
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var name = ctx.String("Name");
			g.Mesh?.PointAttrs.Remove(name);
			g.Mesh?.FaceAttrs.Remove(name);
			g.Mesh?.CornerAttrs.Remove(name);
			g.Points?.Attrs.Remove(name);
			g.Curves?.PointAttrs.Remove(name);
			g.Curves?.SplineAttrs.Remove(name);
			g.Instances?.Attrs.Remove(name);
			ctx.Set("Geometry", g);
		}
	}
}
