using UnityEngine;

namespace GeometryNodes
{
	/// One tier of a conifer at the origin: a star of drooping, jagged needle tips round the trunk, from an apex
	/// Height above down to the tips, with a darker underside. Graphs stack these (Group/Repeat) into a pine or a
	/// spruce. Colour paints it, a few percent lighter or darker per facet.
	[GeoNode("Plant/Jagged Skirt")]
	public class JaggedSkirtNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Radius", 0.3f);
			InFloat("Height", 0.25f);
			InInt("Points", 10);
			InFloat("Droop", 0.4f);
			InFloat("Notch", 0.55f);
			InInt("Seed");
			InColor("Colour", new Color(0.22f, 0.38f, 0.20f));
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var w = new TreeWriter(ctx.Int("Seed"));
			w.Skirt(0, Mathf.Max(0.001f, ctx.Float("Height")), Mathf.Max(0.001f, ctx.Float("Radius")), Mathf.Clamp(ctx.Int("Points"), 3, 64),
				ctx.Float("Droop"), Mathf.Clamp(ctx.Float("Notch"), 0.05f, 1), ctx.Color("Colour"), Vector3.zero);
			ctx.Set("Mesh", new Geometry { Mesh = w.Done() });
		}
	}
}
