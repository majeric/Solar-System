using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Convex Mesh Collider")]
	public class ConvexMeshColliderNode : MeshColliderNodeBase
	{
		protected override bool IsConvex(NodeContext ctx) => true;
	}
}
