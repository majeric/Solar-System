using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Capsule Collider")]
	public class CapsuleColliderNode : ColliderNode<CapsuleColliderData>
	{
		protected override void DefineCollider()
		{
			Setting("Direction", "Y", "X", "Y", "Z");
			InBool("Fit Bounds", true);
			InFloat("Radius", 0.5f);
			InFloat("Height", 2);
			InFloat("Padding");
			InVector("Offset");
		}
		protected override CapsuleColliderData CreateCollider(NodeContext ctx, Geometry geometry)
		{
			var bounds = geometry.Bounds();
			var axis = ctx.Setting("Direction") == "X" ? 0 : ctx.Setting("Direction") == "Z" ? 2 : 1;
			var radial = bounds.extents;
			radial[axis] = 0;
			var fit = ctx.Bool("Fit Bounds");
			var radius = Mathf.Max(0.001f, (fit ? radial.magnitude : ctx.Float("Radius")) + ctx.Float("Padding"));
			var height = fit ? bounds.size[axis] + radius * 2 : ctx.Float("Height") + ctx.Float("Padding") * 2;
			return new CapsuleColliderData { Centre = bounds.center + ctx.Vector("Offset"), Direction = axis,
				Radius = radius, Height = Mathf.Max(radius * 2, height) };
		}
	}
}
