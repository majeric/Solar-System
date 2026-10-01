using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Inset Faces")]
	public class InsetFacesNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Mesh");
			InSelection();
			InFloat("Thickness", 0.1f);
			InFloat("Depth", 0);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh");
			var m = g.Mesh;
			if (m != null && m.FaceCount > 0)
			{
				var fc = new FieldContext(g, Domain.Face);
				var sel = ctx.Field("Selection").Bools(fc);
				MeshOps.InsetFaces(m, sel, ctx.Field("Thickness").Floats(fc), ctx.Field("Depth").Floats(fc), out var top);
				var tag = "_top_" + (Data?.id ?? 0);
				m.FaceAttrs.Set(tag, top);
				ctx.Set("Top", MeshOps.AttributeField(tag, ValueKind.Bool));
			}

			ctx.Set("Mesh", g);
		}
	}
}
