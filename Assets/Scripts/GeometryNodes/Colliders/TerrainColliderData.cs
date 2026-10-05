using UnityEngine;

namespace GeometryNodes
{
	public sealed class TerrainColliderData : ColliderData<TerrainCollider>
	{
		public TerrainData Terrain;
		protected override Bounds LocalBounds => Terrain.bounds;
		protected override void Validate(GameObject target)
		{
			// Heightfields use the TerrainData dimensions, not a scaled or rotated mesh.
			var matrix = target.transform.parent != null ? target.transform.parent.localToWorldMatrix * Transform : Transform;
			for (var axis = 0; axis < 3; axis++)
			{
				var expected = Vector3.zero;
				expected[axis] = 1;
				if (((Vector3)matrix.GetColumn(axis) - expected).sqrMagnitude > 0.000001f)
				{
					throw new System.InvalidOperationException("Terrain Collider requires unit scale and no rotation; set dimensions on TerrainData");
				}
			}
		}
		protected override void Configure(TerrainCollider collider) => collider.terrainData = Terrain;
	}
}
