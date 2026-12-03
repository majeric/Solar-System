using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace DualContour
{
	/// The dual contouring pipeline for chunks of ground, from the Terraforming fork's DualContouringMesher.
	///
	/// A chunk goes through three stages, and none of them holds the main thread in play:
	///   1. Dispatch: its density goes up as a small 3D texture, then ResetCounters, CellVertices and EdgeQuads run
	///      into a set of scratch buffers lent from a pool, and the two counts are asked back.
	///   2. Counts in: the chunk Mesh's GPU buffers grow if they must and CopyToMesh copies the scratch results
	///      straight into them. The drawn mesh never touches the CPU.
	///   3. Collider, for chunks that want one: the scratch vertices and indices are read back, made a collision
	///      mesh, cooked by Physics.BakeMesh in a job and then given to the MeshCollider.
	/// Flush runs it all to the end, blocking (edit mode, and a placement that can't wait).
	///
	/// Changed for Heliopause: density a chunk rather than one texture of the planet, the pending records kept and
	/// used again rather than made anew for every chunk, and chunks that are let go while in flight.
	public class GroundMesher : IDisposable
	{
		private class ScratchSet
		{
			public Texture3D Density;
			public ComputeBuffer Vertices;
			public ComputeBuffer CellIndices;
			public ComputeBuffer Indices;
			public ComputeBuffer Counters;
		}

		private class Pending
		{
			public GroundChunk Chunk;
			public ScratchSet Scratch;
			public bool WantCollider;
			public int Version;
			public int VertexCount;
			public int IndexCount;
			public bool Empty;
			public AsyncGPUReadbackRequest CountRequest;
			public AsyncGPUReadbackRequest VertexRequest;
			public AsyncGPUReadbackRequest IndexRequest;
			public JobHandle Bake;
		}

		/// Cooks a mesh's physics data on a worker thread. Giving the mesh to a MeshCollider with the same cooking
		/// options afterwards uses the baked data rather than cooking on the main thread.
		private struct BakeJob : IJob
		{
			public EntityId Mesh;
			public MeshColliderCookingOptions Options;

			public void Execute()
			{
				Physics.BakeMesh(Mesh, false, Options);
			}
		}

		/// The pull toward a cell's mass point: 0 is the pure QEF (sharpest), higher is smoother and safer
		public float QefBias = 0.05f;

		/// Raised at most once a Tick or Flush, after one or more colliders changed
		public event Action CollidersUpdated;

		/// Given a chunk's density array back once it is on the GPU
		public Action<float[]> DensityDone;

		public int MeshedChunks { get; private set; }

		public long MeshedVertices { get; private set; }

		public long MeshedIndices { get; private set; }

		public readonly int Cells;

		public readonly float VoxelSize;

		/// A metre in the space the meshes are drawn in (the generator's, where the planet's radius is 1)
		public readonly float MetreScale;

		/// On the ring, its floor's radius and the angle each flat facet of it spans: the lattice is the ring's unrolled
		/// chart, and the GPU bends each vertex onto the floor (DualContouring.compute, ringPlace). Nought on a planet
		public float RingRadius, RingStep;

		private readonly ComputeShader compute;
		private readonly int resetKernel, cellKernel, quadKernel, copyKernel;
		private readonly int gridSide;

		private readonly Stack<ScratchSet> freeScratch = new Stack<ScratchSet>();
		private readonly List<ScratchSet> allScratch = new List<ScratchSet>();
		private readonly Stack<Pending> freePending = new Stack<Pending>();
		private readonly Queue<GroundChunk> queue = new Queue<GroundChunk>();
		private readonly List<Pending> generations = new List<Pending>();
		private readonly List<Pending> colliderData = new List<Pending>();
		private readonly List<Pending> bakes = new List<Pending>();
		private readonly Dictionary<GroundChunk, Pending> bakeByChunk = new Dictionary<GroundChunk, Pending>();
		private bool collidersChanged;

		private static readonly int DensityId = Shader.PropertyToID("Density");
		private static readonly int VerticesId = Shader.PropertyToID("vertices");
		private static readonly int CellIndicesId = Shader.PropertyToID("cellIndices");
		private static readonly int IndicesId = Shader.PropertyToID("indices");
		private static readonly int CountersId = Shader.PropertyToID("counters");
		private static readonly int MeshVerticesId = Shader.PropertyToID("meshVertices");
		private static readonly int MeshIndicesId = Shader.PropertyToID("meshIndices");

		/// The length of a chunk's density array, for so many cells a side: points -2 to cells + 1 each way, and two
		/// numbers a point (its density, and how far it is inside a bed)
		public static int DensityLength(int cells)
		{
			int side = cells + 4;
			return side * side * side * PointFloats;
		}

		/// The numbers a lattice point carries to the mesher: its density, how far it is inside a bed, and a farmed
		/// cell's field there, packed (GroundRecipe.Fill), with the place across the field's rows
		public const int PointFloats = 4;

		public GroundMesher(ComputeShader compute, int cells, float voxelSize, float metreScale, int chunksInFlight)
		{
			this.compute = compute;
			Cells = cells;
			VoxelSize = voxelSize;
			MetreScale = metreScale;
			gridSide = cells + 4;

			resetKernel = compute.FindKernel("ResetCounters");
			cellKernel = compute.FindKernel("CellVertices");
			quadKernel = compute.FindKernel("EdgeQuads");
			copyKernel = compute.FindKernel("CopyToMesh");

			// Cells run from -1, so (cells + 1) cubed of them with at most a vertex each; at most 3 quads (18 indices)
			// for each point the chunk owns
			int cellCount = (cells + 1) * (cells + 1) * (cells + 1);
			int indexCount = cells * cells * cells * 18;
			for (int i = 0; i < Mathf.Max(1, chunksInFlight); i++)
			{
				ScratchSet set = new ScratchSet
				{
					Density = new Texture3D(gridSide, gridSide, gridSide, TextureFormat.RGBAFloat, false)
					{
						name = "Ground density",
						filterMode = FilterMode.Point,
						wrapMode = TextureWrapMode.Clamp,
						hideFlags = HideFlags.DontSave,
					},
					Vertices = new ComputeBuffer(cellCount, GroundChunk.VertexBytes),
					CellIndices = new ComputeBuffer(cellCount, sizeof(int)),
					Indices = new ComputeBuffer(indexCount, sizeof(uint)),
					Counters = new ComputeBuffer(2, sizeof(uint)),
				};
				allScratch.Add(set);
				freeScratch.Push(set);
			}
		}

		public bool Idle => queue.Count == 0 && generations.Count == 0 && colliderData.Count == 0 && bakes.Count == 0;

		public int Waiting => queue.Count + generations.Count + colliderData.Count + bakes.Count;

		/// Asks for a chunk to be meshed from chunk.Density. One request a chunk at a time: a chunk already waiting or
		/// in flight is left as it is.
		public void Request(GroundChunk chunk, bool wantCollider)
		{
			chunk.WantCollider |= wantCollider;
			if (chunk.Queued || chunk.InFlight)
			{
				return;
			}
			chunk.Queued = true;
			queue.Enqueue(chunk);
		}

		/// Once a frame: takes in what the GPU and the jobs have finished, then dispatches what waits
		public void Tick()
		{
			Generations(false);
			ColliderData(false);
			Bakes(false);
			DispatchQueued();
			RaiseColliders();
		}

		/// Runs everything to the end, blocking
		public void Flush()
		{
			while (!Idle)
			{
				DispatchQueued();
				Generations(true);
				ColliderData(true);
				Bakes(true);
			}
			RaiseColliders();
		}

		private void DispatchQueued()
		{
			while (queue.Count > 0 && freeScratch.Count > 0)
			{
				GroundChunk chunk = queue.Dequeue();
				chunk.Queued = false;
				if (chunk.Released || chunk.Density == null)
				{
					GiveBack(chunk);
					continue;
				}
				Dispatch(chunk, freeScratch.Pop());
			}
		}

		private void GiveBack(GroundChunk chunk)
		{
			if (chunk.Density != null)
			{
				DensityDone?.Invoke(chunk.Density);
				chunk.Density = null;
			}
		}

		private void Dispatch(GroundChunk chunk, ScratchSet scratch)
		{
			scratch.Density.SetPixelData(chunk.Density, 0);
			scratch.Density.Apply(false, false);
			GiveBack(chunk);

			compute.SetInt("cellsPerAxis", Cells);
			compute.SetInts("chunkCell", chunk.Id.x * Cells, chunk.Id.y * Cells, chunk.Id.z * Cells);
			compute.SetFloat("positionScale", VoxelSize * MetreScale);
			compute.SetFloat("isoLevel", 0);
			compute.SetFloat("qefBias", QefBias);
			// (set every time: the planet's world and the ring's share the one compute shader)
			compute.SetInt("ringBend", RingRadius > 0 ? 1 : 0);
			compute.SetFloat("ringRadius", RingRadius);
			compute.SetFloat("ringStep", RingStep);

			compute.SetTexture(cellKernel, DensityId, scratch.Density);
			compute.SetTexture(quadKernel, DensityId, scratch.Density);
			Bind(resetKernel, scratch);
			Bind(cellKernel, scratch);
			Bind(quadKernel, scratch);

			compute.Dispatch(resetKernel, 1, 1, 1);
			// One vertex for each cell the surface passes through, the cells one layer below the chunk included
			Groups(cellKernel, Cells + 1);
			// One quad for each edge the surface crosses that this chunk owns
			Groups(quadKernel, Cells);

			chunk.InFlight = true;
			Pending pending = Take(chunk, scratch);
			pending.WantCollider = chunk.WantCollider;
			chunk.WantCollider = false;
			pending.CountRequest = AsyncGPUReadback.Request(scratch.Counters);
			generations.Add(pending);
		}

		private void Groups(int kernel, int side)
		{
			compute.GetKernelThreadGroupSizes(kernel, out uint x, out uint y, out uint z);
			compute.Dispatch(kernel, Mathf.CeilToInt(side / (float)x), Mathf.CeilToInt(side / (float)y), Mathf.CeilToInt(side / (float)z));
		}

		private void Bind(int kernel, ScratchSet scratch)
		{
			compute.SetBuffer(kernel, VerticesId, scratch.Vertices);
			compute.SetBuffer(kernel, CellIndicesId, scratch.CellIndices);
			compute.SetBuffer(kernel, IndicesId, scratch.Indices);
			compute.SetBuffer(kernel, CountersId, scratch.Counters);
		}

		private Pending Take(GroundChunk chunk, ScratchSet scratch)
		{
			Pending pending = freePending.Count > 0 ? freePending.Pop() : new Pending();
			pending.Chunk = chunk;
			pending.Scratch = scratch;
			pending.WantCollider = false;
			pending.Empty = false;
			pending.Bake = default;
			return pending;
		}

		private void Done(Pending pending, bool scratchToo)
		{
			if (scratchToo && pending.Scratch != null)
			{
				freeScratch.Push(pending.Scratch);
			}
			pending.Chunk = null;
			pending.Scratch = null;
			freePending.Push(pending);
		}

		// Stage 2: the counts, then the copy into the drawn mesh

		private void Generations(bool block)
		{
			// Oldest first, so requests finish in the order they were made
			for (int i = 0; i < generations.Count; i++)
			{
				Pending pending = generations[i];
				if (!Ready(ref pending.CountRequest, block))
				{
					continue;
				}
				generations.RemoveAt(i);
				i--;
				Generated(pending);
			}
		}

		private void Generated(Pending pending)
		{
			GroundChunk chunk = pending.Chunk;
			chunk.InFlight = false;
			if (chunk.Released)
			{
				Done(pending, true);
				return;
			}
			if (pending.CountRequest.hasError)
			{
				Debug.LogWarning($"Dual contouring: the counts of {chunk.Holder.name} were not read back; its ground is missing");
				Done(pending, true);
				return;
			}

			NativeArray<uint> counts = pending.CountRequest.GetData<uint>();
			int vertexCount = (int)counts[0];
			int indexCount = (int)counts[1];

			// Always, an empty chunk too, so old triangles are written over with degenerate ones
			chunk.EnsureGpuCapacity(vertexCount, indexCount);
			if (chunk.GpuVertexBuffer != null && chunk.GpuIndexBuffer != null)
			{
				int capacity = chunk.GpuIndexCapacity;
				compute.SetBuffer(copyKernel, VerticesId, pending.Scratch.Vertices);
				compute.SetBuffer(copyKernel, IndicesId, pending.Scratch.Indices);
				compute.SetBuffer(copyKernel, MeshVerticesId, chunk.GpuVertexBuffer);
				compute.SetBuffer(copyKernel, MeshIndicesId, chunk.GpuIndexBuffer);
				compute.SetInt("copyVertexCount", vertexCount);
				compute.SetInt("copyIndexCount", indexCount);
				compute.SetInt("meshIndexCapacity", capacity);
				compute.Dispatch(copyKernel, Mathf.CeilToInt(Mathf.Max(vertexCount, capacity) / 64f), 1, 1);
			}
			chunk.SetCounts(vertexCount, indexCount);
			chunk.MeshVersion++;
			MeshedChunks++;
			MeshedVertices += vertexCount;
			MeshedIndices += indexCount;

			if (!pending.WantCollider)
			{
				Done(pending, true);
				return;
			}

			// The scratch stays lent until its data has been read back for the collider
			pending.Version = chunk.MeshVersion;
			pending.VertexCount = vertexCount;
			pending.IndexCount = indexCount;
			pending.Empty = vertexCount == 0 || indexCount == 0;
			if (!pending.Empty)
			{
				pending.VertexRequest = AsyncGPUReadback.Request(pending.Scratch.Vertices, vertexCount * GroundChunk.VertexBytes, 0);
				pending.IndexRequest = AsyncGPUReadback.Request(pending.Scratch.Indices, indexCount * sizeof(uint), 0);
			}
			chunk.PendingColliderWork++;
			colliderData.Add(pending);
		}

		// Stage 3: the collider's data, then the bake's job

		private void ColliderData(bool block)
		{
			for (int i = 0; i < colliderData.Count; i++)
			{
				Pending pending = colliderData[i];
				if (!pending.Empty && !(Ready(ref pending.VertexRequest, block) & Ready(ref pending.IndexRequest, block)))
				{
					continue;
				}
				colliderData.RemoveAt(i);
				i--;

				GroundChunk chunk = pending.Chunk;
				bool stale = chunk.Released || pending.Version != chunk.MeshVersion;
				bool failed = !pending.Empty && (pending.VertexRequest.hasError || pending.IndexRequest.hasError);
				if (stale || failed)
				{
					chunk.PendingColliderWork--;
					if (failed && !chunk.Released)
					{
						Debug.LogWarning($"Dual contouring: the collider's data of {chunk.Holder.name} was not read back");
					}
					Done(pending, true);
					continue;
				}

				// The back collision mesh may still be baking from an earlier round: that is finished first
				if (bakeByChunk.TryGetValue(chunk, out Pending earlier))
				{
					earlier.Bake.Complete();
					bakes.Remove(earlier);
					Present(earlier);
				}

				if (!pending.Empty)
				{
					Mesh collision = chunk.BackCollisionMesh();
					Fill(collision, pending.VertexRequest.GetData<float>(), pending.VertexCount, pending.IndexRequest.GetData<uint>());
					pending.Bake = new BakeJob { Mesh = collision.GetEntityId(), Options = chunk.CookingOptions }.Schedule();
				}
				freeScratch.Push(pending.Scratch);
				pending.Scratch = null;
				bakes.Add(pending);
				bakeByChunk[chunk] = pending;
			}
			JobHandle.ScheduleBatchedJobs();
		}

		/// The collision mesh from the scratch data as it came back: a vertex's floats one after another, as VertexLayout
		private static void Fill(Mesh mesh, NativeArray<float> interleaved, int vertexCount, NativeArray<uint> indices)
		{
			const MeshUpdateFlags flags = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontRecalculateBounds;
			mesh.Clear();
			mesh.SetVertexBufferParams(vertexCount, GroundChunk.VertexLayout);
			mesh.SetVertexBufferData(interleaved, 0, 0, vertexCount * GroundChunk.VertexFloats, 0, flags);
			mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
			mesh.SetIndexBufferData(indices, 0, 0, indices.Length, flags);
			mesh.subMeshCount = 1;
			mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length), MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers);
			mesh.RecalculateBounds();
		}

		private void Bakes(bool block)
		{
			for (int i = 0; i < bakes.Count; i++)
			{
				Pending pending = bakes[i];
				if (!pending.Empty && !block && !pending.Bake.IsCompleted)
				{
					continue;
				}
				pending.Bake.Complete();
				bakes.RemoveAt(i);
				i--;
				Present(pending);
			}
		}

		private void Present(Pending pending)
		{
			GroundChunk chunk = pending.Chunk;
			if (bakeByChunk.TryGetValue(chunk, out Pending current) && current == pending)
			{
				bakeByChunk.Remove(chunk);
			}
			chunk.PendingColliderWork--;
			if (!chunk.Released)
			{
				chunk.PresentBackCollisionMesh(pending.Empty, pending.Version);
				collidersChanged = true;
			}
			Done(pending, false);
		}

		private void RaiseColliders()
		{
			if (collidersChanged)
			{
				collidersChanged = false;
				CollidersUpdated?.Invoke();
			}
		}

		private static bool Ready(ref AsyncGPUReadbackRequest request, bool block)
		{
			if (block)
			{
				request.WaitForCompletion();
				return true;
			}
			if (!request.done)
			{
				request.Update();
			}
			return request.done;
		}

		public void Dispose()
		{
			foreach (Pending pending in bakes)
			{
				pending.Bake.Complete();
			}
			foreach (Pending pending in generations)
			{
				pending.CountRequest.WaitForCompletion();
			}
			foreach (Pending pending in colliderData)
			{
				if (!pending.Empty)
				{
					pending.VertexRequest.WaitForCompletion();
					pending.IndexRequest.WaitForCompletion();
				}
			}
			bakes.Clear();
			generations.Clear();
			colliderData.Clear();
			bakeByChunk.Clear();
			queue.Clear();
			foreach (ScratchSet set in allScratch)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(set.Density);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(set.Density);
				}
				set.Vertices.Release();
				set.CellIndices.Release();
				set.Indices.Release();
				set.Counters.Release();
			}
			allScratch.Clear();
			freeScratch.Clear();
		}
	}
}
