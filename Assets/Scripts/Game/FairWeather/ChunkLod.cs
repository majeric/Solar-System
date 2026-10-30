using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Far levels of detail for Fair Weather's chunk meshes (the town's buildings, the raised ways). Each chunk keeps
	/// its full mesh, which also carries its collider, always, wherever the camera is; beside it a simplified mesh
	/// with a renderer only. Each camera, just before it culls, sees the simplified one in the chunks over FarDistance
	/// away. Hysteresis: a chunk goes far past FarDistance and comes back only inside FarDistance - Hysteresis, so a
	/// camera standing at the edge doesn't make it flicker.
	public class ChunkLod
	{
		/// Off: every chunk full detail (to compare, or to look for the switch)
		public static bool Enabled = true;
		public static float FarDistance = 1000;
		public static float Hysteresis = 100;

		public class Chunk
		{
			public int Index;
			public MeshRenderer Near, Far;
			/// The full mesh's bounds, in the owner's (Fair Weather's local) frame
			public Bounds Bounds;
			public bool IsFar;
			public int NearTriangles, FarTriangles;
		}

		public readonly List<Chunk> Chunks = new();
		private readonly Transform _owner;

		public ChunkLod(Transform owner) => _owner = owner;

		public void Clear() => Chunks.Clear();

		public void Add(int index, MeshRenderer near, MeshRenderer far)
		{
			var nearMesh = near.GetComponent<MeshFilter>().sharedMesh;
			var farMesh = far ? far.GetComponent<MeshFilter>().sharedMesh : null;
			if (far)
			{
				far.enabled = false;
			}
			Chunks.Add(new Chunk
			{
				Index = index,
				Near = near,
				Far = far,
				Bounds = nearMesh.bounds,
				NearTriangles = Triangles(nearMesh),
				FarTriangles = far ? Triangles(farMesh) : Triangles(nearMesh),
			});
		}

		/// Distance (m) from a point in the owner's frame to a chunk's full mesh
		public static float Distance(Chunk chunk, Vector3 local) => Mathf.Sqrt(chunk.Bounds.SqrDistance(local));

		/// Chooses each chunk's level for a camera (CameraEvents.PreCull)
		public void Apply(Camera cam)
		{
			if (!cam || !_owner || cam.cameraType is CameraType.Preview or CameraType.Reflection)
			{
				return;
			}
			var local = _owner.InverseTransformPoint(cam.transform.position);
			foreach (var chunk in Chunks)
			{
				if (!chunk.Near)
				{
					continue;
				}
				if (!Enabled || !chunk.Far)
				{
					chunk.IsFar = false;
				}
				else
				{
					var d = Distance(chunk, local);
					if (chunk.IsFar ? d < FarDistance - Hysteresis : d > FarDistance)
					{
						chunk.IsFar = !chunk.IsFar;
					}
				}

				if (chunk.Near.enabled == chunk.IsFar)
				{
					chunk.Near.enabled = !chunk.IsFar;
				}
				if (chunk.Far && chunk.Far.enabled != chunk.IsFar)
				{
					chunk.Far.enabled = chunk.IsFar;
				}
			}
		}

		/// The far renderer for a chunk: a child of the chunk (so it goes with it), no collider
		public static MeshRenderer MakeFar(GameObject chunk, Mesh mesh, Material material)
		{
			var far = new GameObject(chunk.name + "_Far") { hideFlags = chunk.hideFlags, layer = chunk.layer };
			far.transform.SetParent(chunk.transform, false);
			far.AddComponent<MeshFilter>().sharedMesh = mesh;
			var renderer = far.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = material;
			renderer.enabled = false;
			return renderer;
		}

		public static int Triangles(Mesh mesh)
		{
			if (!mesh)
			{
				return 0;
			}
			long indices = 0;
			for (var s = 0; s < mesh.subMeshCount; s++)
			{
				indices += mesh.GetIndexCount(s);
			}
			return (int)(indices / 3);
		}
	}
}
