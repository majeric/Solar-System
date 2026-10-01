using UnityEngine;

namespace GeometryNodes
{
	/// Adds a collider description without changing the incoming visible geometry.
	public abstract class ColliderNode<TData> : GeoNode where TData : class, IColliderData
	{
		public sealed override void Define()
		{
			InGeometry();
			DefineCollider();
			OutGeometry();
		}
		protected abstract void DefineCollider();
		protected abstract TData CreateCollider(NodeContext ctx, Geometry geometry);
		public sealed override void Run(NodeContext ctx)
		{
			var geometry = ctx.Geometry();
			var collider = CreateCollider(ctx, geometry);
			if (collider != null) geometry.Colliders.Add(collider);
			ctx.Set("Geometry", geometry);
		}
	}
}
