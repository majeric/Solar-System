using UnityEngine;

namespace GeometryNodes
{
	/// A named point the game finds a part by (a seat's eye, a trigger zone's centre, the ladder's top), carried with
	/// the geometry without adding to it: transforms move it with its part, and the output builds it as an empty
	/// object with that name. On a moving part it becomes that part's child, so it moves too.
	[GeoNode("Geometry/Anchor")]
	public class AnchorNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			InString("Name", "Anchor");
			InVector("Translation");
			InVector("Rotation");
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			g.Anchors.Add(new AnchorData(ctx.String("Name"), Matrix4x4.TRS(ctx.Vector("Translation"), Quaternion.Euler(ctx.Vector("Rotation")), Vector3.one)));
			ctx.Set("Geometry", g);
		}
	}
}
