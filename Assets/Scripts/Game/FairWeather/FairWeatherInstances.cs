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
		public InstancePrototypes prototypes;
		public List<TextAsset> layers = new();
		[Tooltip("Within this distance (m) the full meshes are drawn; beyond it the stand-ins")]
		public float nearDistance = 320;
		[Tooltip("Nothing is drawn beyond this distance (m); the ring is 3 km across")]
		public float farDistance = 3400;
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
		private float _nextColliderCheck;
		private Transform _player, _ship;

		private void OnEnable()
		{
			Reload();
			Camera.onPreCull -= Draw;
			Camera.onPreCull += Draw;
		}

		private void OnDisable()
		{
			Camera.onPreCull -= Draw;
			ClearColliders();
		}

		private void ClearColliders()
		{
			foreach (var chunk in _colliderChunks.Values)
			{
				if (chunk) DestroyImmediate(chunk);
			}

			_colliderChunks.Clear();
		}

		/// Reload the layers (the generator calls this after it writes them)
		public void Reload()
		{
			ClearColliders();
			_block ??= new MaterialPropertyBlock();
			_buckets = new Bucket[RingSpace.Chunks][];
			_chunkBounds = new Bounds[RingSpace.Chunks];
			_instances = new List<Instance>[RingSpace.Chunks];
			if (!prototypes) return;

			var lists = new List<Matrix4x4>[RingSpace.Chunks][];
			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				lists[c] = new List<Matrix4x4>[prototypes.prototypes.Count];
				_instances[c] = new List<Instance>();
				var mid = RingSpace.ChunkStart(c) + RingSpace.ChunkLength / 2;
				_chunkBounds[c] = new Bounds(RingSpace.ToLocal(mid, 0, 0), Vector3.zero);
			}

			foreach (var layer in layers)
			{
				if (!layer) continue;
				var data = InstanceData.Load(layer.bytes);
				for (var c = 0; c < RingSpace.Chunks; c++)
				{
					foreach (var instance in data.Chunk(c))
					{
						if (instance.prototype >= prototypes.prototypes.Count) continue;
						var prototype = prototypes.prototypes[instance.prototype];
						var matrix = instance.Matrix() * prototype.model;
						(lists[c][instance.prototype] ??= new List<Matrix4x4>()).Add(matrix);
						_instances[c].Add(instance);
						var top = RingSpace.ToLocal(instance.s, instance.a, instance.h + prototype.height * instance.scale);
						_chunkBounds[c].Encapsulate(matrix.GetColumn(3));
						_chunkBounds[c].Encapsulate(top);
					}
				}
			}

			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				_buckets[c] = new Bucket[prototypes.prototypes.Count];
				for (var p = 0; p < prototypes.prototypes.Count; p++)
				{
					if (lists[c][p] != null) _buckets[c][p] = new Bucket { matrices = lists[c][p].ToArray() };
				}

				_chunkBounds[c].Expand(12);
			}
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
			if (_buckets == null || !prototypes || !cam || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;

			var toWorld = transform.localToWorldMatrix;
			_block.SetMatrix(HabitatToWorld, toWorld);
			var camLocal = transform.InverseTransformPoint(cam.transform.position);
			var planes = GeometryUtility.CalculateFrustumPlanes(cam);

			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				var bounds = _chunkBounds[c];
				var distance = Mathf.Sqrt(bounds.SqrDistance(camLocal));
				if (distance > farDistance) continue;
				var worldBounds = TransformBounds(toWorld, bounds);
				if (!GeometryUtility.TestPlanesAABB(planes, worldBounds)) continue;
				var near = distance < nearDistance;
				var shadows = distance < shadowDistance;

				for (var p = 0; p < _buckets[c].Length; p++)
				{
					var bucket = _buckets[c][p];
					if (bucket == null) continue;
					var prototype = prototypes.prototypes[p];
					var parts = near ? prototype.near : prototype.far;
					foreach (var part in parts)
					{
						if (!part.mesh || !part.material) continue;
						var rp = new RenderParams(part.material)
						{
							worldBounds = worldBounds,
							matProps = _block,
							shadowCastingMode = shadows && prototype.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
							receiveShadows = true,
							layer = gameObject.layer,
							camera = cam,
						};
						for (var start = 0; start < bucket.matrices.Length; start += Batch)
						{
							Graphics.RenderMeshInstanced(rp, part.mesh, part.submesh, bucket.matrices, Mathf.Min(Batch, bucket.matrices.Length - start), start);
						}
					}
				}
			}
		}

		private static Bounds TransformBounds(Matrix4x4 m, Bounds b)
		{
			var centre = m.MultiplyPoint3x4(b.center);
			var e = b.extents;
			var x = m.MultiplyVector(new Vector3(e.x, 0, 0));
			var y = m.MultiplyVector(new Vector3(0, e.y, 0));
			var z = m.MultiplyVector(new Vector3(0, 0, e.z));
			var extents = new Vector3(
				Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
				Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
				Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
			return new Bounds(centre, extents * 2);
		}

		/// Trunk colliders in the chunks near the player and the ship; others are dropped
		private void UpdateColliders()
		{
			if (!_player) _player = FindAnyObjectByType<PlayerController>()?.transform;
			if (!_ship) _ship = FindAnyObjectByType<Ship>()?.transform;
			var wanted = new HashSet<int>();
			foreach (var t in new[] { _player, _ship })
			{
				if (!t || !t.gameObject.activeInHierarchy) continue;
				var local = transform.InverseTransformPoint(t.position);
				for (var c = 0; c < RingSpace.Chunks; c++)
				{
					if (_chunkBounds[c].SqrDistance(local) < colliderDistance * colliderDistance) wanted.Add(c);
				}
			}

			foreach (var c in new List<int>(_colliderChunks.Keys))
			{
				if (wanted.Contains(c)) continue;
				if (_colliderChunks[c]) Destroy(_colliderChunks[c]);
				_colliderChunks.Remove(c);
			}

			foreach (var c in wanted)
			{
				if (_colliderChunks.ContainsKey(c)) continue;
				var holder = new GameObject($"Colliders_{c:00}") { hideFlags = HideFlags.DontSave };
				holder.transform.SetParent(transform, false);
				foreach (var instance in _instances[c])
				{
					var prototype = prototypes.prototypes[instance.prototype];
					if (prototype.trunkRadius <= 0) continue;
					var height = prototype.height * instance.scale;
					var trunk = new GameObject("Trunk");
					trunk.transform.SetParent(holder.transform, false);
					trunk.transform.localPosition = RingSpace.ToLocal(instance.s, instance.a, instance.h);
					trunk.transform.localRotation = RingSpace.Upright(instance.s);
					var capsule = trunk.AddComponent<CapsuleCollider>();
					capsule.radius = Mathf.Max(0.2f, prototype.trunkRadius * height);
					capsule.height = height * 0.5f;
					capsule.center = Vector3.up * height * 0.25f;
				}

				_colliderChunks[c] = holder;
			}
		}
	}
}
