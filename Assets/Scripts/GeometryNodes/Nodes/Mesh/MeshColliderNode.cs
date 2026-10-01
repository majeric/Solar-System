using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Mesh Collider")]
	public class MeshColliderNode : MeshColliderNodeBase
	{
		protected override void DefineCollider() => InBool("Convex");
		protected override bool IsConvex(NodeContext ctx) => ctx.Bool("Convex");
	}
}
