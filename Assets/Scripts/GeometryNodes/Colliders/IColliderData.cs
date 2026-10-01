using UnityEngine;

namespace GeometryNodes
{
	/// Collider descriptions stay in graph space until the output creates Unity components.
	public interface IColliderData
	{
		IColliderData Transformed(Matrix4x4 matrix);
		Collider Build(GameObject target);
		void DrawGizmos(Matrix4x4 parent);
	}
}
