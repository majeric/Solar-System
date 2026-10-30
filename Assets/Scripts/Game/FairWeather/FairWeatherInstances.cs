using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FairWeather
{
	/// Draws everything Fair Weather's generator scattered (trees, shrubs, props) with GPU instancing, per ring chunk:
	/// the full meshes near the camera, cheap stand-ins further out, nothing beyond the far limit (the far side of the
	/// ring is overhead, so the far tier reaches right across it). Matrices stay in the habitat's frame; the shader
	/// carries them into the world with the habitat's current transform. Instanced things have no GameObjects, so
	/// colliders are spawned only in the chunks around the player and the ship.
	[ExecuteAlways]
	public class FairWeatherInstances : MonoBehaviour
	{
		/// The chart this builds in: Fair Weather's ring (see GroundSpace). Set it before the object is
		/// enabled to build into another ground.
		public GroundSpace Space { get; set; } = GroundSpace.Ring;

		public InstancePrototypes prototypes;
		public List<TextAsset> layers = new();
		[Tooltip("Within this distance (m) the full meshes are drawn; beyond it the stand-ins")]
		public float nearDistance = 320;
		[Tooltip("Nothing is drawn beyond this distance (m); the ring is 3 km across")]
		public float farDistance = 3400;
		[Tooltip("Small things (under smallHeight metres: bushes, rocks) are not drawn beyond this distance (m)")]
		public float smallFarDistance = 700;
		public float smallHeight = 3;
		[Tooltip("In the chunks near the camera, small things are drawn within this distance (m), and not at all beyond")]
		public float smallNearDistance = 110;
		[Tooltip("Instances cast shadows within this distance (m)")]
		public float shadowDistance = 160;
		[Tooltip("Colliders are kept for chunks within this distance (m) of the player or ship")]
		public float colliderDistance = 110;

		private static readonly int HabitatToWorld = Shader.PropertyToID("_HabitatToWorld");
		private const int Batch = 1023;

		private class Bucket
		{
			public Matrix4x4[] matrices;
		}

		// Per chunk, per prototype: the instance matrices (habitat frame, including the model's own transform)
		private Bucket[][] _buckets;
		private Bounds[] _chunkBounds;
		private List<Instance>[] _instances;
		private MaterialPropertyBlock _block;
		private readonly Dictionary<int, GameObject> _colliderChunks = new();
		private readonly List<Matrix4x4> _shadowList = new(), _nearList = new(), _farList = new();

		// HLOD: per chunk, every tree (and every small thing) merged into one mesh of little canopies, in the
		// habitat's frame, drawn in one call with an identity matrix when the chunk is far away
		private Mesh[] _hlodTrees, _hlodSmall;
		private Material _hlodMaterial;
		private static readonly Matrix4x4[] Identity = { Matrix4x4.identity };
		private float _nextColliderCheck;
		private Transform _player, _ship;

		private void OnEnable()
		{
			Reload();
			CameraEvents.PreCull -= Draw;
			CameraEvents.PreCull += Draw;
		}

		private void OnDisable()
		{
			CameraEvents.PreCull -= Draw;
			ClearColliders();
			ClearHlod();
		}

		private void ClearHlod()
		{
			foreach (Mesh[] meshes in new[] { _hlodTrees, _hlodSmall })
			{
				if (meshes == null)
				{
					continue;
				}
				foreach (Mesh mesh in meshes)
				{
					if (mesh)
					{
						DestroyImmediate(mesh);
					}
				}
			}

			_hlodTrees = _hlodSmall = null;
		}

		/// A tree far away: a canopy of six points (a top, a ring of four, a bottom) in its leaves' colour
		private static void Canopy(List<Vector3> vertices, List<Vector3> normals, List<Color> colours, List<int> triangles,
			Matrix4x4 m, float height, float radius, float ringAt, float bottomAt, Color colour)
		{
			int k = vertices.Count;
			Vector3 centre = m.MultiplyPoint3x4(new Vector3(0, height * (ringAt + 1) / 2, 0));
			void Add(Vector3 local)
			{
				Vector3 p = m.MultiplyPoint3x4(local);
				vertices.Add(p);
				normals.Add((p - centre).normalized);
				colours.Add(colour);
			}

			Add(new Vector3(0, height, 0));
			for (int i = 0; i < 4; i++)
			{
				float angle = i * Mathf.PI / 2 + 0.4f;
				Add(new Vector3(Mathf.Cos(angle) * radius, height * ringAt, Mathf.Sin(angle) * radius));
			}

			Add(new Vector3(0, height * bottomAt, 0));
			for (int i = 0; i < 4; i++)
			{
				int a = k + 1 + i;
				int b = k + 1 + (i + 1) % 4;
				triangles.Add(k); triangles.Add(b); triangles.Add(a);
				triangles.Add(k + 5); triangles.Add(a); triangles.Add(b);
			}
		}

		private void BuildHlod()
		{
			ClearHlod();
			_hlodTrees = new Mesh[Space.Chunks];
			_hlodSmall = new Mesh[Space.Chunks];
			_hlodMaterial = null;
			Color[] leaf = new Color[prototypes.prototypes.Count];
			float[] radius = new float[prototypes.prototypes.Count];
			for (int p = 0; p < prototypes.prototypes.Count; p++)
			{
				List<InstancePrototypes.Part> far = prototypes.prototypes[p].far;
				if (far.Count == 0 || !far[0].mesh)
				{
					continue;
				}
				_hlodMaterial ??= far[0].material;
				// The stand-in's topmost vertex colour is its leaves'; its widest point its canopy
				Mesh mesh = far[0].mesh;
				Vector3[] vs = mesh.vertices;
				Color[] cs = mesh.colors;
				int top = 0;
				for (int i = 1; i < vs.Length; i++)
				{
					if (vs[i].y > vs[top].y)
					{
						top = i;
					}
					radius[p] = Mathf.Max(radius[p], new Vector2(vs[i].x, vs[i].z).magnitude);
				}

				leaf[p] = cs.Length > top ? cs[top] : Color.green;
			}

			for (int c = 0; c < Space.Chunks; c++)
			{
				foreach (bool small in new[] { false, true })
				{
					List<Vector3> vertices = new List<Vector3>();
					List<Vector3> normals = new List<Vector3>();
					List<Color> colours = new List<Color>();
					List<int> triangles = new List<int>();
					for (int p = 0; p < _buckets[c].Length; p++)
					{
						Bucket bucket = _buckets[c][p];
						if (bucket == null)
						{
							continue;
						}
						InstancePrototypes.Prototype prototype = prototypes.prototypes[p];
						if (prototype.height * 1.5f < smallHeight != small)
						{
							continue;
						}
						// The model matrix maps the model into the instance: scale the canopy in model units
						float h = prototype.height / Mathf.Max(1e-3f, prototype.model.lossyScale.y);
						float r = radius[p];
						bool cone = prototype.far.Count > 0 && prototype.far[0].mesh && prototype.name.StartsWith("Pine");
						foreach (Matrix4x4 m in bucket.matrices)
						{
							Canopy(vertices, normals, colours, triangles, m, h, r, cone ? 0.2f : 0.55f, cone ? 0.15f : 0.3f, leaf[p]);
						}
					}

					if (vertices.Count == 0)
					{
						continue;
					}
					Mesh merged = new Mesh { name = $"HLOD_{c:00}{(small ? "_small" : "")}", hideFlags = HideFlags.DontSave };
					merged.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
					merged.SetVertices(vertices);
					merged.SetNormals(normals);
					merged.SetColors(colours);
					merged.SetTriangles(triangles, 0);
					merged.RecalculateBounds();
					(small ? _hlodSmall : _hlodTrees)[c] = merged;
				}
			}
		}

		private void ClearColliders()
		{
			foreach (GameObject chunk in _colliderChunks.Values)
			{
				if (chunk)
				{
					DestroyImmediate(chunk);
				}
			}

			_colliderChunks.Clear();
		}

		/// Reload the layers (the generator calls this after it writes them)
		public void Reload()
		{
			ClearColliders();
			_block ??= new MaterialPropertyBlock();
			_buckets = new Bucket[Space.Chunks][];
			_chunkBounds = new Bounds[Space.Chunks];
			_instances = new List<Instance>[Space.Chunks];
			if (!prototypes)
			{
				return;
			}

			List<Matrix4x4>[][] lists = new List<Matrix4x4>[Space.Chunks][];
			for (int c = 0; c < Space.Chunks; c++)
			{
				lists[c] = new List<Matrix4x4>[prototypes.prototypes.Count];
				_instances[c] = new List<Instance>();
				float mid = Space.ChunkStart(c) + Space.ChunkLength / 2;
				_chunkBounds[c] = new Bounds(Space.ToLocal(mid, 0, 0), Vector3.zero);
			}

			foreach (TextAsset layer in layers)
			{
				if (!layer)
				{
					continue;
				}
				InstanceData data = InstanceData.Load(Space, layer.bytes);
				for (int c = 0; c < Space.Chunks; c++)
				{
					foreach (Instance instance in data.Chunk(c))
					{
						if (instance.prototype >= prototypes.prototypes.Count)
						{
							continue;
						}
						InstancePrototypes.Prototype prototype = prototypes.prototypes[instance.prototype];
						Matrix4x4 matrix = instance.Matrix(Space) * prototype.model;
						(lists[c][instance.prototype] ??= new List<Matrix4x4>()).Add(matrix);
						_instances[c].Add(instance);
						Vector3 top = Space.ToLocal(instance.s, instance.a, instance.h + prototype.height * instance.scale);
						_chunkBounds[c].Encapsulate(matrix.GetColumn(3));
						_chunkBounds[c].Encapsulate(top);
					}
				}
			}

			for (int c = 0; c < Space.Chunks; c++)
			{
				_buckets[c] = new Bucket[prototypes.prototypes.Count];
				for (int p = 0; p < prototypes.prototypes.Count; p++)
				{
					if (lists[c][p] != null)
					{
						_buckets[c][p] = new Bucket { matrices = lists[c][p].ToArray() };
					}
				}

				_chunkBounds[c].Expand(12);
			}

			BuildHlod();
		}

		private void Update()
		{
			if (Application.isPlaying && Time.time >= _nextColliderCheck && _buckets != null)
			{
				_nextColliderCheck = Time.time + 0.25f;
				UpdateColliders();
			}
		}

		/// Each camera, just before it renders, gets its own levels of detail and culling
		private void Draw(Camera cam)
		{
			if (_buckets == null || !prototypes || !cam || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection)
			{
				return;
			}
			// Cameras of other scenes (an editor render's own scene) see only their own, as the Geometry Nodes renderer's
			if (cam.scene.IsValid() && cam.scene != gameObject.scene)
			{
				return;
			}

			Matrix4x4 toWorld = transform.localToWorldMatrix;
			_block.SetMatrix(HabitatToWorld, toWorld);
			Vector3 camLocal = transform.InverseTransformPoint(cam.transform.position);
			Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);

			for (int c = 0; c < Space.Chunks; c++)
			{
				Bounds bounds = _chunkBounds[c];
				float distance = Mathf.Sqrt(bounds.SqrDistance(camLocal));
				if (distance > farDistance)
				{
					continue;
				}
				Bounds worldBounds = TransformBounds(toWorld, bounds);
				if (!GeometryUtility.TestPlanesAABB(planes, worldBounds))
				{
					continue;
				}
				bool nearChunk = distance < nearDistance;
				bool shadows = distance < shadowDistance;

				// Far away: the chunk's merged canopies, in one call (the small things only within their reach)
				if (!nearChunk && _hlodMaterial)
				{
					RenderParams rp = new RenderParams(_hlodMaterial)
					{
						worldBounds = worldBounds,
						matProps = _block,
						shadowCastingMode = ShadowCastingMode.Off,
						receiveShadows = true,
						layer = gameObject.layer,
						camera = cam,
					};
					if (_hlodTrees[c])
					{
						Graphics.RenderMeshInstanced(rp, _hlodTrees[c], 0, Identity, 1);
					}
					if (_hlodSmall[c] && distance < smallFarDistance)
					{
						Graphics.RenderMeshInstanced(rp, _hlodSmall[c], 0, Identity, 1);
					}
					continue;
				}

				for (int p = 0; p < _buckets[c].Length; p++)
				{
					Bucket bucket = _buckets[c][p];
					if (bucket == null)
					{
						continue;
					}
					InstancePrototypes.Prototype prototype = prototypes.prototypes[p];
					if (!nearChunk)
					{
						continue;
					}

					// A chunk within reach: near or far, tree by tree
					// (shadows tree by tree too: every cascade draws its casters again)
					_shadowList.Clear();
					_nearList.Clear();
					_farList.Clear();
					// Small things (bushes, rocks) only close by: past smallNearDistance they are not drawn at all
					bool small = prototype.height * 1.5f < smallHeight;
					float nearSq = small ? smallNearDistance * smallNearDistance : nearDistance * nearDistance;
					// Only trees cast shadows (every cascade draws its casters again); bushes and rocks don't
					float shadowSq = shadows && prototype.castShadows && prototype.height * 1.5f >= smallHeight ? shadowDistance * shadowDistance : -1;
					foreach (Matrix4x4 m in bucket.matrices)
					{
						float d = (camLocal - (Vector3)m.GetColumn(3)).sqrMagnitude;
						(d < shadowSq ? _shadowList : d < nearSq ? _nearList : _farList).Add(m);
					}

					if (_shadowList.Count > 0)
					{
						Submit(cam, worldBounds, prototype.near, _shadowList, true);
					}
					if (_nearList.Count > 0)
					{
						Submit(cam, worldBounds, prototype.near, _nearList, false);
					}
					if (_farList.Count > 0 && !small)
					{
						Submit(cam, worldBounds, prototype.far, _farList, false);
					}
				}
			}
		}

		private void Submit(Camera cam, Bounds worldBounds, List<InstancePrototypes.Part> parts, IList<Matrix4x4> matrices, bool shadows)
		{
			foreach (InstancePrototypes.Part part in parts)
			{
				if (!part.mesh || !part.material)
				{
					continue;
				}
				RenderParams rp = new RenderParams(part.material)
				{
					worldBounds = worldBounds,
					matProps = _block,
					shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
					receiveShadows = true,
					layer = gameObject.layer,
					camera = cam,
				};
				for (int start = 0; start < matrices.Count; start += Batch)
				{
					int count = Mathf.Min(Batch, matrices.Count - start);
					if (matrices is Matrix4x4[] array)
					{
						Graphics.RenderMeshInstanced(rp, part.mesh, part.submesh, array, count, start);
					}
					else
					{
						Graphics.RenderMeshInstanced(rp, part.mesh, part.submesh, (List<Matrix4x4>)matrices, count, start);
					}
				}
			}
		}

		private static Bounds TransformBounds(Matrix4x4 m, Bounds b)
		{
			Vector3 centre = m.MultiplyPoint3x4(b.center);
			Vector3 e = b.extents;
			Vector3 x = m.MultiplyVector(new Vector3(e.x, 0, 0));
			Vector3 y = m.MultiplyVector(new Vector3(0, e.y, 0));
			Vector3 z = m.MultiplyVector(new Vector3(0, 0, e.z));
			Vector3 extents = new Vector3(
				Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
				Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
				Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
			return new Bounds(centre, extents * 2);
		}

		/// Trunk colliders in the chunks near the player and the ship; others are dropped
		private void UpdateColliders()
		{
			if (!_player)
			{
				// The world keeps the astronaut (also while the ship has them switched off); the loop below skips
				// an inactive one, as a search that found none did
				PlayerController player = GameWorld.Current?.Player;
				_player = player ? player.transform : null;
			}
			if (!_ship)
			{
				_ship = Ship.Main?.transform;
			}
			HashSet<int> wanted = new HashSet<int>();
			foreach (Transform t in new[] { _player, _ship })
			{
				if (!t || !t.gameObject.activeInHierarchy)
				{
					continue;
				}
				Vector3 local = transform.InverseTransformPoint(t.position);
				for (int c = 0; c < Space.Chunks; c++)
				{
					if (_chunkBounds[c].SqrDistance(local) < colliderDistance * colliderDistance)
					{
						wanted.Add(c);
					}
				}
			}

			foreach (int c in new List<int>(_colliderChunks.Keys))
			{
				if (wanted.Contains(c))
				{
					continue;
				}
				if (_colliderChunks[c])
				{
					Destroy(_colliderChunks[c]);
				}
				_colliderChunks.Remove(c);
			}

			foreach (int c in wanted)
			{
				if (_colliderChunks.ContainsKey(c))
				{
					continue;
				}
				GameObject holder = new GameObject($"Colliders_{c:00}") { hideFlags = HideFlags.DontSave };
				holder.transform.SetParent(transform, false);
				foreach (Instance instance in _instances[c])
				{
					InstancePrototypes.Prototype prototype = prototypes.prototypes[instance.prototype];
					if (prototype.trunkRadius <= 0)
					{
						continue;
					}
					float height = prototype.height * instance.scale;
					GameObject trunk = new GameObject("Trunk");
					trunk.transform.SetParent(holder.transform, false);
					trunk.transform.localPosition = Space.ToLocal(instance.s, instance.a, instance.h);
					trunk.transform.localRotation = Space.Upright(instance.s);
					CapsuleCollider capsule = trunk.AddComponent<CapsuleCollider>();
					capsule.radius = Mathf.Max(0.2f, prototype.trunkRadius * height);
					capsule.height = height * 0.5f;
					capsule.center = Vector3.up * height * 0.25f;
				}

				_colliderChunks[c] = holder;
			}
		}
	}
}
