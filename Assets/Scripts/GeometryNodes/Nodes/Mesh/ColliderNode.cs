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
			// The collider's own object: a name the game can find it by, and whether it's a trigger zone
			InString("Name");
			InBool("Is Trigger");
			OutGeometry();
		}
		protected abstract void DefineCollider();
		protected abstract TData CreateCollider(NodeContext ctx, Geometry geometry);
		public sealed override void Run(NodeContext ctx)
		{
			var geometry = ctx.Geometry();
			var collider = CreateCollider(ctx, geometry);
			if (collider != null)
			{
				collider.Name = ctx.String("Name");
				collider.Trigger = ctx.Bool("Is Trigger");
				geometry.Colliders.Add(collider);
			}
			ctx.Set("Geometry", geometry);
		}
	}
}
