using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Set Material")]
	public class SetMaterialNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			InSelection();
			InInt("Material Index", 0);
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			if (g.Mesh != null && g.Mesh.FaceCount > 0)
			{
				var fc = new FieldContext(g, Domain.Face);
				var sel = ctx.Field("Selection").Bools(fc);
				var idx = ctx.Field("Material Index").Ints(fc);
				var a = g.Mesh.FaceAttrs.Get("material")?.Ints() ?? new int[g.Mesh.FaceCount];
				for (var f = 0; f < a.Length; f++) if (sel[f]) a[f] = idx[f];
				g.Mesh.FaceAttrs.Set("material", a);
			}

			ctx.Set("Geometry", g);
		}
	}
}
