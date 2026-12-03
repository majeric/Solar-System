using UnityEngine;
using UnityEngine.Rendering;

namespace DualContour
{
	/// One box of dual contoured ground: its drawn mesh, written on the GPU and never seen by the CPU, and its
	/// collider's meshes. From the Terraforming fork's Chunk, less the marching cubes.
	public class GroundChunk
	{
		/// The layout the mesher writes: position, normal and how far inside a bed (m), 28 bytes (DualContouring.compute's
		/// CopyToMesh)
		public static readonly VertexAttributeDescriptor[] VertexLayout =
		{
			new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
			new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, 0),
			new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 1, 0),
			// (a farmed cell's field at the vertex, as FarmPlan.TintAt gives it and CropRows.hlsl draws it: the crop, how far
			// in from the field's edge, and the place across its rows; nought off any field)
			new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4, 0),
		};

		/// A vertex's bytes and its floats in that layout
		public const int VertexBytes = 44, VertexFloats = 11;

		/// Which box of the lattice
		public readonly Vector3Int Id;

		/// The box's low corner and its size in the space it is drawn in (the generator's, where the radius is 1)
		public readonly Vector3 Origin;

		public readonly float Size;

		/// The surface passes through these faces of the box (GroundRecipe.Fill's bits)
		public int Faces;

		public readonly GameObject Holder;

		public Mesh Mesh { get; private set; }

		/// The density waiting to be meshed (the mesher gives it back once it is on the GPU)
		public float[] Density;

		// The mesher's bookkeeping
		public bool Queued;
		public bool InFlight;
		public bool WantCollider;

		/// Counts up each time new mesh data lands
		public int MeshVersion;

		/// The MeshVersion the collider was made from; -1 for none
		public int ColliderVersion = -1;

		public int PendingColliderWork;

		/// Set once the chunk is let go, so work still in flight for it is dropped
		public bool Released { get; private set; }

		public int VertexCount { get; private set; }

		public int IndexCount { get; private set; }

		public GraphicsBuffer GpuVertexBuffer { get; private set; }

		public GraphicsBuffer GpuIndexBuffer { get; private set; }

		public int GpuIndexCapacity { get; private set; }

		private readonly MeshRenderer renderer;
		private readonly MeshCollider collider;
		private bool gpuMeshReady;
		private int vertexCapacity;

		// Two collision meshes, so the one the collider holds is never written (that would cook it again on the main
		// thread)
		private readonly Mesh[] collisionMeshes = new Mesh[2];
		private int activeCollisionMesh = -1;

		/// The bounds where the mesher moves the box's vertices (the ring's, bent onto its floor); null, the box itself
		private readonly Bounds? bent;

		/// size: the box's side in the parent's space. The name ends as the fine ground's colliders do, which is how
		/// the game knows ground that isn't the planet's own (CellJump). bounds: where its vertices end up, when that
		/// isn't the box
		public GroundChunk(Vector3Int id, float size, Transform parent, Material material, int layer, Bounds? bounds = null)
		{
			Id = id;
			Size = size;
			Origin = new Vector3(id.x, id.y, id.z) * size;
			bent = bounds;

			Holder = new GameObject($"Contoured {id.x} {id.y} {id.z} Ground Collider")
			{
				layer = layer,
				hideFlags = HideFlags.DontSave,
			};
			Holder.transform.SetParent(parent, false);

			Mesh = new Mesh
			{
				name = Holder.name,
				indexFormat = IndexFormat.UInt32,
				hideFlags = HideFlags.DontSave,
			};
			Holder.AddComponent<MeshFilter>().sharedMesh = Mesh;
			renderer = Holder.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = material;
			renderer.enabled = false;
			collider = Holder.AddComponent<MeshCollider>();
		}

		/// The box, and a little over for the layer of cells below it
		private Bounds LocalBounds => bent ?? new Bounds(Origin + Vector3.one * (Size / 2), Vector3.one * (Size * 1.15f));

		public MeshColliderCookingOptions CookingOptions => collider.cookingOptions;

		public bool HasCollider => collider.sharedMesh != null;

		/// Makes sure the drawn mesh's GPU buffers hold the counts. They grow with headroom and never shrink. Every
		/// CPU-side change to the Mesh happens here, only on growing, and is uploaded at once; after that the GPU owns
		/// the contents. The sub-mesh spans the whole index capacity and CopyToMesh pads with degenerate triangles, so
		/// no later change can mark the buffers dirty and upload the CPU's empty copy over the GPU's data.
		public void EnsureGpuCapacity(int vertexCount, int indexCount)
		{
			bool grow = !gpuMeshReady || vertexCount > vertexCapacity || indexCount > GpuIndexCapacity;
			if (!grow)
			{
				return;
			}

			if (!gpuMeshReady)
			{
				Mesh.Clear();
				Mesh.vertexBufferTarget |= GraphicsBuffer.Target.Raw;
				Mesh.indexBufferTarget |= GraphicsBuffer.Target.Raw;
				gpuMeshReady = true;
			}

			vertexCapacity = Mathf.Max(vertexCapacity, 256, Mathf.CeilToInt(vertexCount * 1.25f));
			int indexCapacity = Mathf.Max(GpuIndexCapacity, 768, Mathf.CeilToInt(indexCount * 1.25f));
			GpuIndexCapacity = indexCapacity - indexCapacity % 3;

			const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
			Mesh.SetVertexBufferParams(vertexCapacity, VertexLayout);
			Mesh.SetIndexBufferParams(GpuIndexCapacity, IndexFormat.UInt32);
			Mesh.subMeshCount = 1;
			Mesh.SetSubMesh(0, new SubMeshDescriptor(0, GpuIndexCapacity)
			{
				bounds = LocalBounds,
				firstVertex = 0,
				vertexCount = vertexCapacity,
			}, flags);
			// The CPU never sees the vertices, so the bounds are the box
			Mesh.bounds = LocalBounds;
			Mesh.UploadMeshData(false);

			GpuVertexBuffer?.Dispose();
			GpuIndexBuffer?.Dispose();
			GpuVertexBuffer = Mesh.GetVertexBuffer(0);
			GpuIndexBuffer = Mesh.GetIndexBuffer();
			if (GpuVertexBuffer == null || GpuIndexBuffer == null)
			{
				Debug.LogError($"{Mesh.name}: the mesh gave no GPU buffers for the dual contouring to write");
			}
		}

		/// What the mesher found: a chunk with no surface is not drawn
		public void SetCounts(int vertexCount, int indexCount)
		{
			VertexCount = vertexCount;
			IndexCount = indexCount;
			renderer.enabled = indexCount > 0;
		}

		/// The collision mesh the collider is not holding, safe to write
		public Mesh BackCollisionMesh()
		{
			int back = activeCollisionMesh == 0 ? 1 : 0;
			if (collisionMeshes[back] == null)
			{
				collisionMeshes[back] = new Mesh
				{
					name = $"{Mesh.name} (collision {back})",
					indexFormat = IndexFormat.UInt32,
					hideFlags = HideFlags.DontSave,
				};
			}
			return collisionMeshes[back];
		}

		/// Gives the collider the back mesh, baked already, or clears it when the chunk is empty
		public void PresentBackCollisionMesh(bool empty, int version)
		{
			int back = activeCollisionMesh == 0 ? 1 : 0;
			collider.sharedMesh = null;
			if (!empty)
			{
				collider.sharedMesh = collisionMeshes[back];
				activeCollisionMesh = back;
			}
			ColliderVersion = version;
		}

		public void Release()
		{
			Released = true;
			GpuVertexBuffer?.Dispose();
			GpuIndexBuffer?.Dispose();
			GpuVertexBuffer = null;
			GpuIndexBuffer = null;

			// Meshes made with new are not collected
			Remove(Mesh);
			Mesh = null;
			for (int i = 0; i < collisionMeshes.Length; i++)
			{
				Remove(collisionMeshes[i]);
				collisionMeshes[i] = null;
			}
			Remove(Holder);
		}

		private static void Remove(Object thing)
		{
			if (thing == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				Object.Destroy(thing);
			}
			else
			{
				Object.DestroyImmediate(thing);
			}
		}
	}
}
