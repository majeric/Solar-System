using UnityEngine;

namespace GeometryNodes
{
	/// Chamfers (Segments 1) or rounds every edge of a mesh by Width (see Bevel)
	[GeoNode("Mesh/Bevel")]
	public class BevelNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Mesh");
			InFloat("Width", 0.1f);
			InInt("Segments", 1);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh");
			if (g.Mesh != null && g.Mesh.FaceCount > 0) g.Mesh = Bevel.Apply(g.Mesh, ctx.Float("Width"), ctx.Int("Segments"));
			ctx.Set("Mesh", g);
		}
	}
}
