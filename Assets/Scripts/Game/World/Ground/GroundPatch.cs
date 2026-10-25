using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using HumbleAbode;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace World
{
	/// Fine ground over a ground edit: the planet's heights (edits included) read back on a grid (2 m unless asked
	/// otherwise) over the edit's map, made into a render mesh and a collider that take over from the planet's coarse
	/// ones inside a hole (TerrainHoles), as PatchGround does for settlements. The planet's own meshes are about 30 m
	/// apart, too coarse for a channel or a terrace; this is what shows them close to. Parented to the generator, so it
	/// turns with the planet.
	///
	/// Built over several frames (Begin, then Step every frame): the height read-back on the main thread in two short
	/// steps, the coarse surfaces and both meshes' arrays on a worker, the collider baked on a job, and only then the
	/// objects made and the hole cut, so the patch's collider is always in before the planet's ground goes. Taken
	/// away (Remove), it stays until the planet's own ground is back under it (CelestialBodyGenerator.WhenHolesCut).
	/// Built all at once on the main thread a lake's patch took seconds (two million collider triangles baked in place).
	public class GroundPatch
	{
		/// Margins of the hole round the edit: where the fine ground meets the coarse (one coarse triangle), then eases
		/// to its own (as PilotTown's)
		public const float Edge = 60, Blend = 30;

		/// Most grid nodes in a patch: a wider one (a big lake) is read on a coarser grid, so no patch costs more than
		/// about 180k triangles to read, mesh and bake
		public const int MostNodes = 90000;

		public readonly GroundEdit Edit;
		public PatchGround Ground { get; private set; }
		public PatchFrame Frame { get; private set; }
		public string Report { get; private set; } = "Not built";

		/// Built and in place (its hole cut, if it cuts its own)
		public bool Ready { get; private set; }

		/// Gave up (the reason in Report)
		public bool Failed { get; private set; }

		/// Being built (Step it every frame)
		public bool Building => _job != null;

		private readonly float _step;
		private readonly List<Object> _owned = new();
		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private IEnumerator _job;
		private bool _needsMain, _sync;
		private JobHandle _bake;
		private Mesh _bakingMesh;

		/// The hole the fine ground fills in the planet's own meshes (null until Ready)
		public TerrainHoles.Hole Hole { get; private set; }

		public GroundPatch(GroundEdit edit, float step = 2)
		{
			Edit = edit;
			_step = step;
		}

		/// Off: every patch is built all at once in the frame it starts, on the main thread, as before 2026-10-24 (a switch
		/// to rule the gradual build out when ground misbehaves)
		public static bool Gradual = true;

		/// The frame the last main-thread step of any patch ran in: patches take turns, one step a frame between them
		private static int _lastMainFrame = -1;

		/// Start building; Step every frame until Ready or Failed. With cut, the patch cuts its own hole when its ground
		/// is in; without, the caller cuts it (several at once) once Ready
		public void Begin(CelestialBody body, CelestialBodyGenerator generator, bool cut = true)
		{
			_body = body;
			_generator = generator;
			Ready = Failed = false;
			_needsMain = true;
			_job = BuildSteps(cut);
			if (!Gradual)
			{
				_sync = true;
				while (!Step())
				{
				}
				_sync = false;
			}
		}

		/// One step of the build, if it is this patch's turn; true once finished (Ready or Failed)
		public bool Step()
		{
			if (_job == null)
			{
				return Ready || Failed;
			}
			if (_needsMain && !_sync)
			{
				if (_lastMainFrame == Time.frameCount)
				{
					return false;
				}
				_lastMainFrame = Time.frameCount;
			}
			if (_job.MoveNext())
			{
				_needsMain = _job.Current is bool main && main;
				return false;
			}
			_job = null;
			return true;
		}

		/// Read, mesh and cut in all at once (tests, demos; or leave the cut to the caller); false (with the reason in
		/// Report) if the planet's meshes aren't there
		public bool Build(CelestialBody body, CelestialBodyGenerator generator, bool cut = true)
		{
			Begin(body, generator, cut);
			_sync = true;
			while (!Step())
			{
			}
			_sync = false;
			return Ready;
		}

		/// A render vertex as the planet's own: position, normal, tangent and the shading data in UV0
		[StructLayout(LayoutKind.Sequential)]
		private struct RenderVertex
		{
			public Vector3 position, normal;
			public Vector4 tangent, shading;
		}

		private static readonly VertexAttributeDescriptor[] RenderLayout =
		{
			new(VertexAttribute.Position), new(VertexAttribute.Normal), new(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
			new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
		};

		private static readonly VertexAttributeDescriptor[] ColliderLayout = { new(VertexAttribute.Position) };

		/// The steps of a build; each yields whether the next needs the main thread (true) or only waits (false)
		private IEnumerator BuildSteps(bool cut)
		{
			Stopwatch total = Stopwatch.StartNew();
			Stopwatch main = new Stopwatch();
			double worst = 0;
			void StartTimer()
			{
				main.Restart();
			}
			void StopTimer()
			{
				main.Stop();
				worst = System.Math.Max(worst, main.Elapsed.TotalMilliseconds);
			}

			StartTimer();
			Frame = new PatchFrame(Edit.centre, Edit.east, _body.radius);
			Rect bounds = Edit.Bounds();
			Rect hole = new Rect(bounds.xMin - Blend, bounds.yMin - Blend, bounds.width + 2 * Blend, bounds.height + 2 * Blend);
			// The edit must sit where the fine ground is all its own: inside Edge + Blend of the hole's edge
			hole = new Rect(hole.xMin - Edge, hole.yMin - Edge, hole.width + 2 * Edge, hole.height + 2 * Edge);
			float outerArea = (hole.width + 2 * Edge) * (hole.height + 2 * Edge);
			float step = Mathf.Max(_step, Mathf.Ceil(Mathf.Sqrt(outerArea / MostNodes) * 2) / 2);
			PatchGround ground = Ground = new PatchGround(Frame, hole, Edge, Blend, step);
			Mesh near = _generator.NearMesh;
			if (!near || !_generator.ColliderMesh)
			{
				Fail("No coarse mesh to meet");
				yield break;
			}
			// The planet's arrays, read once and shared (the first patch reads them here)
			Vector3[] nearVertices = _generator.NearVertices, nearNormals = _generator.NearNormals;
			Vector3[] colliderVertices = _generator.ColliderVertices, colliderNormals = _generator.ColliderNormals;
			List<Vector4> nearShading = _generator.NearShading, colliderShading = _generator.ColliderShading;
			int[] nearTriangles = _generator.UncutNearTriangles, colliderTriangles = _generator.UncutColliderTriangles;
			float scale = _generator.BodyScale;
			StopTimer();

			// The grid's directions, on a worker
			Task<Vector3[]> directions = Task.Run(() => Directions(ground));
			while (!directions.IsCompleted)
			{
				yield return false;
			}
			if (directions.IsFaulted)
			{
				Fail("Directions failed: " + directions.Exception);
				yield break;
			}

			// The true heights, then the shading data, read back from the GPU in two frames
			StartTimer();
			CelestialBodyShape shape = _generator.body.shape;
			CelestialBodyShading shading = _generator.body.shading;
			ComputeBuffer buffer = null;
			float[] heights;
			try
			{
				// The generator's workaround: the first dispatch after a while can read back zeros, so run one first
				ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.up });
				shape.CalculateHeights(buffer);
				ComputeHelper.CreateStructuredBuffer(ref buffer, directions.Result);
				heights = shape.CalculateHeights(buffer);
			}
			catch (System.Exception e)
			{
				ComputeHelper.Release(buffer);
				shape.ReleaseBuffers();
				Fail("Height read-back failed: " + e.Message);
				yield break;
			}
			StopTimer();
			yield return true;

			StartTimer();
			try
			{
				shading.Initialize(shape);
				ground.TrueShading = shading.GenerateShadingData(buffer);
			}
			finally
			{
				ComputeHelper.Release(buffer);
				shape.ReleaseBuffers();
				shading.ReleaseBuffers();
			}
			StopTimer();
			if (heights.Length == 0 || heights[0] <= 0.5f || ground.TrueShading == null || ground.TrueShading.Length != heights.Length)
			{
				Fail("Height read-back returned nothing");
				yield break;
			}

			// Everything else that needs no Unity objects on a worker: the coarse surfaces, both meshes' arrays
			Task<(RenderVertex[] render, Vector3[] collider, int[] triangles, Bounds renderBounds, Bounds colliderBounds)> work = Task.Run(() =>
			{
				ground.True = new float[heights.Length];
				for (int k = 0; k < heights.Length; k++)
				{
					ground.True[k] = heights[k] * scale;
				}
				ground.Graded = (float[])ground.True.Clone();
				Rect area = ground.CoarseArea;
				CoarseSurface renderSurface = new CoarseSurface(nearVertices, nearNormals, nearShading, nearTriangles, ground.Frame, area);
				CoarseSurface physicsSurface = new CoarseSurface(colliderVertices, colliderNormals, colliderShading, colliderTriangles, ground.Frame, area);
				ground.ReadCoarse(renderSurface, physicsSurface, scale);
				(Vector3[] vertices, Vector3[] normals, Vector4[] tangents, Vector4[] shadingData, int[] triangles) r = ground.RenderData();
				(Vector3[] colliderVerts, int[] _) = ground.ColliderData();
				RenderVertex[] packed = new RenderVertex[r.vertices.Length];
				for (int k = 0; k < packed.Length; k++)
				{
					packed[k] = new RenderVertex { position = r.vertices[k], normal = r.normals[k], tangent = r.tangents[k], shading = r.shadingData[k] };
				}
				// (both meshes are the same grid, so they share the triangles)
				return (packed, colliderVerts, r.triangles, BoundsOf(r.vertices), BoundsOf(colliderVerts));
			});
			while (!work.IsCompleted)
			{
				yield return false;
			}
			if (work.IsFaulted)
			{
				Fail("Meshing failed: " + work.Exception);
				yield break;
			}
			yield return true;

			// The collider's mesh, baked on a job
			StartTimer();
			(RenderVertex[] render, Vector3[] collider, int[] triangles, Bounds renderBounds, Bounds colliderBounds) arrays = work.Result;
			Mesh physics = MakeMesh(Edit.name + " Ground Collider", arrays.collider, ColliderLayout, arrays.triangles, arrays.colliderBounds);
			_owned.Add(physics);
			_bakingMesh = physics;
			_bake = new BakeJob(physics.GetInstanceID()).Schedule();
			JobHandle.ScheduleBatchedJobs();
			StopTimer();
			while (!_bake.IsCompleted)
			{
				if (_sync)
				{
					_bake.Complete();
				}
				yield return false;
			}
			_bake.Complete();
			_bakingMesh = null;
			yield return true;

			// The render mesh, the objects, and the hole
			StartTimer();
			Mesh render = MakeMesh(Edit.name + " Ground", arrays.render, RenderLayout, arrays.triangles, arrays.renderBounds);
			_owned.Add(render);
			GameObject groundObject = new GameObject(Edit.name + " Ground") { layer = _generator.gameObject.layer };
			groundObject.transform.SetParent(_generator.transform, false);
			groundObject.AddComponent<MeshFilter>().sharedMesh = render;
			groundObject.AddComponent<MeshRenderer>().sharedMaterial = _generator.TerrainMaterial;
			GameObject colliderObject = new GameObject(Edit.name + " Ground Collider") { layer = _generator.gameObject.layer };
			colliderObject.transform.SetParent(_generator.transform, false);
			colliderObject.AddComponent<MeshCollider>().sharedMesh = physics;
			_owned.Add(groundObject);
			_owned.Add(colliderObject);
			Hole = Frame.Hole(hole);
			if (cut)
			{
				TerrainHoles.Add(_body, Hole);
			}
			Physics.SyncTransforms();
			StopTimer();
			Ready = true;
			Report = $"{Edit.name}: {ground.Nx}x{ground.Ny} at {ground.Step} m, in {total.ElapsedMilliseconds} ms, worst main-thread step {worst:F1} ms, " +
			         $"coarse misses {ground.Missed}";
		}

		private void Fail(string reason)
		{
			Failed = true;
			Report = reason;
		}

		private static Vector3[] Directions(PatchGround ground)
		{
			Vector3[] directions = new Vector3[ground.Nx * ground.Ny];
			for (int j = 0; j < ground.Ny; j++)
			{
				for (int i = 0; i < ground.Nx; i++)
				{
					directions[ground.Index(i, j)] = ground.Frame.Direction(ground.X(i), ground.Y(j));
				}
			}

			return directions;
		}

		private static Bounds BoundsOf(Vector3[] vertices)
		{
			Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
			foreach (Vector3 v in vertices)
			{
				min = Vector3.Min(min, v);
				max = Vector3.Max(max, v);
			}
			Bounds b = new Bounds();
			b.SetMinMax(min, max);
			return b;
		}

		/// A mesh straight from packed arrays: one copy each, no validation or recalculation on the main thread
		private static Mesh MakeMesh<T>(string meshName, T[] vertices, VertexAttributeDescriptor[] layout, int[] triangles, Bounds bounds) where T : struct
		{
			const MeshUpdateFlags quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
			Mesh mesh = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
			mesh.SetVertexBufferParams(vertices.Length, layout);
			mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length, 0, quiet);
			mesh.SetIndexBufferParams(triangles.Length, IndexFormat.UInt32);
			mesh.SetIndexBufferData(triangles, 0, 0, triangles.Length, quiet);
			mesh.subMeshCount = 1;
			mesh.SetSubMesh(0, new SubMeshDescriptor(0, triangles.Length) { bounds = bounds, vertexCount = vertices.Length }, quiet);
			mesh.bounds = bounds;
			return mesh;
		}

		/// Take the fine ground away and close the hole (or leave closing it to the caller, in the same frame). The
		/// ground and collider stay until the planet's own are back under them
		public void Remove(bool uncut = true)
		{
			_job = null;
			if (_bakingMesh)
			{
				_bake.Complete();
				_bakingMesh = null;
			}
			if (uncut && Hole != null && _body)
			{
				TerrainHoles.Remove(_body, Hole);
			}
			bool wasCut = Hole != null;
			Hole = null;
			Ready = false;
			Object[] owned = _owned.ToArray();
			_owned.Clear();
			if (wasCut && _generator)
			{
				_generator.WhenHolesCut(() => DestroyAll(owned));
			}
			else
			{
				DestroyAll(owned);
			}
		}

		private static void DestroyAll(Object[] owned)
		{
			foreach (Object o in owned)
			{
				if (o)
				{
					Object.Destroy(o);
				}
			}
		}
	}
}
