using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Box Collider")]
	public class BoxColliderNode : ColliderNode<BoxColliderData>
	{
		protected override void DefineCollider() => InVector("Padding");
		protected override BoxColliderData CreateCollider(NodeContext ctx, Geometry geometry)
		{
			if (geometry.IsEmpty)
			{
				return null;
			}
			var bounds = geometry.Bounds();
			return new BoxColliderData { Centre = bounds.center,
				Size = Vector3.Max(Vector3.one * 0.001f, bounds.size + ctx.Vector("Padding") * 2) };
		}
	}
}
