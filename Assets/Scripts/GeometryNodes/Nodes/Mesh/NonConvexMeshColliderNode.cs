using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Non-convex Mesh Collider")]
	public class NonConvexMeshColliderNode : MeshColliderNodeBase
	{
		protected override bool IsConvex(NodeContext ctx) => false;
	}
}
