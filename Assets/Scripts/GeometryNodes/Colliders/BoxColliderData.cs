using UnityEngine;

namespace GeometryNodes
{
	public sealed class BoxColliderData : ColliderData<BoxCollider>
	{
		public Vector3 Centre, Size;
		public Quaternion Rotation = Quaternion.identity;
		protected override Bounds LocalBounds => new(Centre, Size);

		protected override void Configure(BoxCollider collider)
		{
			collider.transform.localPosition = Transform.MultiplyPoint3x4(Centre);
			collider.transform.localRotation *= Rotation;
			collider.size = Size;
		}

		public override void DrawGizmos(Matrix4x4 parent)
		{
			Gizmos.matrix = parent * Transform * Matrix4x4.TRS(Centre, Rotation, Vector3.one);
			Gizmos.DrawWireCube(Vector3.zero, Size);
		}
	}
}
