using UnityEngine;

namespace GeometryNodes
{
	public sealed class CapsuleColliderData : ColliderData<CapsuleCollider>
	{
		public Vector3 Centre;
		public float Radius, Height;
		public int Direction = 1;
		protected override Bounds LocalBounds
		{
			get
			{
				var size = Vector3.one * Radius * 2;
				size[Direction] = Height;
				return new Bounds(Centre, size);
			}
		}
		protected override void Configure(CapsuleCollider collider)
		{
			collider.center = Centre;
			collider.direction = Direction;
			collider.radius = Radius;
			collider.height = Height;
		}
	}
}
