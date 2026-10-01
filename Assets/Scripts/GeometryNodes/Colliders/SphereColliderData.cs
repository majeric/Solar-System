using UnityEngine;

namespace GeometryNodes
{
	public sealed class SphereColliderData : ColliderData<SphereCollider>
	{
		public Vector3 Centre;
		public float Radius;
		protected override Bounds LocalBounds => new(Centre, Vector3.one * Radius * 2);
		protected override void Configure(SphereCollider collider)
		{
			collider.center = Centre;
			collider.radius = Radius;
		}
		public override void DrawGizmos(Matrix4x4 parent)
		{
			Gizmos.matrix = parent * Transform;
			Gizmos.DrawWireSphere(Centre, Radius);
		}
	}
}
