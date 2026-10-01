using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Sphere Collider")]
	public class SphereColliderNode : ColliderNode<SphereColliderData>
	{
		protected override void DefineCollider()
		{
			InBool("Fit Bounds", true);
			InFloat("Radius", 0.5f);
			InFloat("Padding");
			InVector("Offset");
		}
		protected override SphereColliderData CreateCollider(NodeContext ctx, Geometry geometry)
		{
			var bounds = geometry.Bounds();
			var radius = ctx.Bool("Fit Bounds") ? bounds.extents.magnitude : ctx.Float("Radius");
			return new SphereColliderData { Centre = bounds.center + ctx.Vector("Offset"),
				Radius = Mathf.Max(0.001f, radius + ctx.Float("Padding")) };
		}
	}
}
