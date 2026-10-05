using UnityEngine;

namespace GeometryNodes
{
	public sealed class MeshColliderData : ColliderData<MeshCollider>
	{
		public MeshData Mesh;
		public bool Convex;
		protected override Bounds LocalBounds => new Geometry { Mesh = Mesh }.Bounds();
		protected override void Validate(GameObject target)
		{
			var body = target.GetComponentInParent<Rigidbody>();
			if (!Convex && body != null && !body.isKinematic)
			{
				throw new System.InvalidOperationException("Non-convex Mesh Collider requires a static object or a kinematic Rigidbody");
			}
		}
		protected override void Configure(MeshCollider collider)
		{
			var mesh = new Mesh { name = "Geometry Nodes Collider" };
			collider.gameObject.AddComponent<GeneratedColliderMesh>().Mesh = mesh;
			if (Mesh.PointCount > 65000)
			{
				mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
			}
			mesh.SetVertices(Mesh.Positions);
			var triangles = new System.Collections.Generic.List<int>();
			for (var f = 0; f < Mesh.FaceCount; f++)
			{
				for (var i = 1; i + 1 < Mesh.FaceSize[f]; i++)
				{
					triangles.Add(Mesh.Corner(f, 0));
					triangles.Add(Mesh.Corner(f, i));
					triangles.Add(Mesh.Corner(f, i + 1));
				}
			}
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			collider.convex = Convex;
			collider.sharedMesh = mesh;
		}
	}
}
