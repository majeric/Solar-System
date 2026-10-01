using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Flip Faces")]
	public class FlipFacesNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Mesh");
			InSelection();
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh");
			if (g.Mesh != null)
			{
				var sel = ctx.Field("Selection").Bools(new FieldContext(g, Domain.Face));
				for (var f = 0; f < g.Mesh.FaceCount; f++) if (sel[f]) g.Mesh.Flip(f);
			}

			ctx.Set("Mesh", g);
		}
	}
}
