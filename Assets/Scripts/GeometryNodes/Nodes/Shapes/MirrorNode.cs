using UnityEngine;

namespace GeometryNodes
{
	/// Reflects the geometry across a plane through the origin, optionally alongside the original: the way to
	/// build one side of something symmetric (a ship's legs, thrusters) and get the other for free.
	[GeoNode("Mesh/Mirror")]
	public class MirrorNode : GeoNode
	{
		public override void Define()
		{
			Setting("Axis", "X", "X", "Y", "Z");
			SettingToggle("Keep Original", true);
			InGeometry();
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var original = ctx.GeometryRead();
			var mirrored = original.Clone();
			var axis = ctx.Setting("Axis");
			var scale = new Vector3(axis == "X" ? -1 : 1, axis == "Y" ? -1 : 1, axis == "Z" ? -1 : 1);
			// MeshData.Transform turns the faces back out after a reflection, so the copy needs no flip here
			mirrored.Transform(Matrix4x4.Scale(scale));
			ctx.Set("Geometry", ctx.SettingBool("Keep Original") ? Geometry.Join(new[] { original, mirrored }) : mirrored);
		}
	}
}
