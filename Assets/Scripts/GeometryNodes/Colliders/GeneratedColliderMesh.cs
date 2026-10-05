using UnityEngine;

namespace GeometryNodes
{
	/// The collider owns its cooked source mesh; rebuilding or deleting the child releases it.
	[ExecuteAlways]
	[AddComponentMenu("")]
	public sealed class GeneratedColliderMesh : MonoBehaviour
	{
		public Mesh Mesh;
		private void OnDestroy()
		{
			if (!Mesh)
			{
				return;
			}

			if (Application.isPlaying)
			{
				Destroy(Mesh);
			}
			else
			{
				DestroyImmediate(Mesh);
			}
		}
	}
}
