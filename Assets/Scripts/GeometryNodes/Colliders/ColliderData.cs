using UnityEngine;

namespace GeometryNodes
{
	/// Copy on transform keeps joined and instanced branches independent.
	public abstract class ColliderData<TCollider> : IColliderData where TCollider : Collider
	{
		public Matrix4x4 Transform = Matrix4x4.identity;
		public string Name { get; set; } = "";
		public bool Trigger { get; set; }
		public int Piece { get; set; }
		protected abstract Bounds LocalBounds { get; }
		protected abstract void Configure(TCollider collider);

		public IColliderData Transformed(Matrix4x4 matrix)
		{
			var copy = (ColliderData<TCollider>)MemberwiseClone();
			copy.Transform = matrix * Transform;
			return copy;
		}

		public Collider Build(GameObject target)
		{
			Validate(target);
			target.transform.localPosition = Transform.GetColumn(3);
			var scale = Transform.lossyScale;
			// Keep reflections when decomposing a TRS matrix for Unity's transform.
			if (Transform.determinant < 0)
			{
				scale.x = -scale.x;
			}
			var forward = (Vector3)Transform.GetColumn(2);
			var up = (Vector3)Transform.GetColumn(1);
			target.transform.localRotation = forward.sqrMagnitude > 0 && up.sqrMagnitude > 0
				? Quaternion.LookRotation(forward, up) : Quaternion.identity;
			target.transform.localScale = scale;
			if (!string.IsNullOrEmpty(Name))
			{
				target.name = Name;
			}
			var collider = target.AddComponent<TCollider>();
			Configure(collider);
			if (Trigger)
			{
				// Unity only lets convex mesh colliders be triggers
				if (collider is MeshCollider mesh)
				{
					mesh.convex = true;
				}
				collider.isTrigger = true;
			}

			return collider;
		}

		protected virtual void Validate(GameObject target) { }

		public virtual void DrawGizmos(Matrix4x4 parent)
		{
			Gizmos.matrix = parent * Transform;
			var bounds = LocalBounds;
			Gizmos.DrawWireCube(bounds.center, bounds.size);
		}
	}
}
