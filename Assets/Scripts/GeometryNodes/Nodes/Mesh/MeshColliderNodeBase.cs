namespace GeometryNodes
{
	public abstract class MeshColliderNodeBase : ColliderNode<MeshColliderData>
	{
		protected virtual bool IsConvex(NodeContext ctx) => false;
		protected override void DefineCollider() { }
		protected override MeshColliderData CreateCollider(NodeContext ctx, Geometry geometry)
		{
			var realised = RealizeInstancesNode.Realize(geometry, 0);
			if (realised.Instances != null && realised.Instances.Count > 0)
			{
				throw new System.InvalidOperationException("Mesh Collider cannot bake prefab instances; use Object Info without As Instance");
			}
			if (realised.Mesh == null || realised.Mesh.FaceCount == 0)
			{
				return null;
			}
			return new MeshColliderData { Mesh = realised.Mesh.Clone(), Convex = IsConvex(ctx) };
		}
	}
}
