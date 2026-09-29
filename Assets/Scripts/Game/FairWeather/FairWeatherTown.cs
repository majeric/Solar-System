using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Fair Weather's buildings, made when the scene loads from the generator's list of buildings (a small JSON
	/// file) by the building grammar: one mesh per ring chunk with a collider, in the structures' vertex-coloured
	/// material (whose glass lights up at night), and beside it the grammar's far version of the chunk, drawn
	/// instead over a kilometre from the camera (ChunkLod; the collider stays on the full mesh)
	[ExecuteAlways]
	public class FairWeatherTown : MonoBehaviour
	{
		public TextAsset buildings;
		public TextAsset props;
		[Tooltip("The land use (landuse.json): the regions' names and stories, for the HUD")]
		public TextAsset landUse;
		public Material material;

		private readonly List<GameObject> _chunks = new();
		private readonly List<Mesh> _meshes = new();

		private static readonly int Centre = Shader.PropertyToID("_FairWeatherCentre");
		private static readonly int Axis = Shader.PropertyToID("_FairWeatherAxis");
		private static readonly int ToSun = Shader.PropertyToID("_FairWeatherToSun");
		private static readonly int Bounce = Shader.PropertyToID("_FairWeatherBounce");
		private static readonly int Sky = Shader.PropertyToID("_FairWeatherSky");

		[Tooltip("Sunlight reflected off the ring's floor onto walls and undersides (the floor's colour times its reflectance)")]
		public Color bounce = new(0.34f, 0.38f, 0.30f);
		[Tooltip("Skylight: the sunlit air between the walls scattering light onto everything facing up (towards the axis)")]
		public Color sky = new(0.62f, 0.66f, 0.74f);
		private Transform _sun;

		private static readonly List<FairWeatherTown> Towns = new();
		private LandUse _land;

		/// Every town loaded (for FairWeatherBudget)
		public static IReadOnlyList<FairWeatherTown> All => Towns;

		/// The chunks' levels of detail: full near the camera, the grammar's far version beyond a kilometre
		public ChunkLod Lod { get; private set; }

		private void OnEnable()
		{
			Towns.Add(this);
			_land = landUse ? LandUse.FromJson(landUse.text) : null;
			Build();
			Camera.onPreCull -= ApplyLod;
			Camera.onPreCull += ApplyLod;
		}

		private void OnDisable()
		{
			Camera.onPreCull -= ApplyLod;
			Towns.Remove(this);
			Clear();
		}

		private void ApplyLod(Camera cam) => Lod?.Apply(cam);

		/// The region (land-use cell) under a world position on any Fair Weather ring, or null
		public static LandUse.Cell RegionAt(Vector3 world)
		{
			foreach (var town in Towns)
			{
				if (town._land == null) continue;
				var habitat = town.transform.parent ? town.transform.parent : town.transform;
				var ring = RingSpace.FromLocal(habitat.InverseTransformPoint(world));
				if (Mathf.Abs(ring.y) > RingSpace.HalfWidth || ring.z < -20 || ring.z > 400) continue;
				return town._land.At(ring.x, ring.y);
			}

			return null;
		}

		/// Tells the structure shader where the ring and the sun are, so windows and lamps light where it is night
		private void LateUpdate()
		{
			var habitat = transform.parent ? transform.parent : transform;
			if (!_sun)
			{
				foreach (var body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
				{
					if (body.bodyType == CelestialBody.BodyType.Sun) _sun = body.transform;
				}
			}

			Shader.SetGlobalVector(Centre, habitat.position);
			Shader.SetGlobalVector(Axis, habitat.up);
			Shader.SetGlobalVector(ToSun, _sun ? (_sun.position - habitat.position).normalized : Vector3.zero);
			Shader.SetGlobalVector(Bounce, bounce);
			Shader.SetGlobalVector(Sky, sky);
		}

		private void Clear()
		{
			foreach (var chunk in _chunks)
			{
				if (chunk) DestroyImmediate(chunk);
			}

			foreach (var mesh in _meshes)
			{
				if (mesh) DestroyImmediate(mesh);
			}

			_chunks.Clear();
			_meshes.Clear();
			Lod?.Clear();
		}

		public void Build()
		{
			Clear();
			var data = buildings ? Buildings.FromJson(buildings.text) : null;
			if (data == null || !material) return;

			// Each thing is built twice by the grammar: in full, and its far version (same randoms, fewer faces)
			var kits = new MeshKit[RingSpace.Chunks];
			var farKits = new MeshKit[RingSpace.Chunks];
			(MeshKit near, MeshKit far) Kits(float s)
			{
				var c = RingSpace.ChunkOf(s);
				return (kits[c] ??= new MeshKit(), farKits[c] ??= new MeshKit { Far = true });
			}

			foreach (var building in data.buildings)
			{
				var (near, far) = Kits(building.s);
				new TownGrammar(near).Build(building);
				new TownGrammar(far, true).Build(building);
			}

			var small = props ? Props.FromJson(props.text) : null;
			if (small != null)
			{
				foreach (var prop in small.props)
				{
					var (near, far) = Kits(prop.s);
					new TownGrammar(near).Build(prop);
					new TownGrammar(far, true).Build(prop);
				}

				foreach (var fall in small.falls)
				{
					var (near, far) = Kits(fall.points[0].x);
					new TownGrammar(near).Build(fall);
					new TownGrammar(far, true).Build(fall);
				}
			}

			Lod ??= new ChunkLod(transform);
			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				if (kits[c] == null || kits[c].Count == 0) continue;
				var mesh = kits[c].ToMesh($"Town_{c:00}");
				_meshes.Add(mesh);
				var chunk = new GameObject($"Town_{c:00}") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable, layer = gameObject.layer };
				chunk.transform.SetParent(transform, false);
				chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
				var renderer = chunk.AddComponent<MeshRenderer>();
				renderer.sharedMaterial = material;
				chunk.AddComponent<MeshCollider>().sharedMesh = mesh;
				MeshRenderer farRenderer = null;
				if (farKits[c] != null && farKits[c].Count > 0)
				{
					var farMesh = farKits[c].ToMesh($"Town_{c:00}_Far");
					_meshes.Add(farMesh);
					farRenderer = ChunkLod.MakeFar(chunk, farMesh, material);
				}

				Lod.Add(c, renderer, farRenderer);
				_chunks.Add(chunk);
			}
		}
	}
}
