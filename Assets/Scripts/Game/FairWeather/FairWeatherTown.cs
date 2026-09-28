using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Fair Weather's buildings, made when the scene loads from the generator's list of buildings (a small JSON
	/// file) by the building grammar: one mesh per ring chunk with a collider, in the structures' vertex-coloured
	/// material (whose glass lights up at night)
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

		private void OnEnable()
		{
			Towns.Add(this);
			_land = landUse ? LandUse.FromJson(landUse.text) : null;
			Build();
		}

		private void OnDisable()
		{
			Towns.Remove(this);
			Clear();
		}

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
		}

		public void Build()
		{
			Clear();
			var data = buildings ? Buildings.FromJson(buildings.text) : null;
			if (data == null || !material) return;

			var kits = new MeshKit[RingSpace.Chunks];
			foreach (var building in data.buildings)
			{
				var kit = kits[RingSpace.ChunkOf(building.s)] ??= new MeshKit();
				new TownGrammar(kit).Build(building);
			}

			var small = props ? Props.FromJson(props.text) : null;
			if (small != null)
			{
				foreach (var prop in small.props)
				{
					var kit = kits[RingSpace.ChunkOf(prop.s)] ??= new MeshKit();
					new TownGrammar(kit).Build(prop);
				}

				foreach (var fall in small.falls)
				{
					var kit = kits[RingSpace.ChunkOf(fall.points[0].x)] ??= new MeshKit();
					new TownGrammar(kit).Build(fall);
				}
			}

			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				if (kits[c] == null || kits[c].Count == 0) continue;
				var mesh = kits[c].ToMesh($"Town_{c:00}");
				_meshes.Add(mesh);
				var chunk = new GameObject($"Town_{c:00}") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable, layer = gameObject.layer };
				chunk.transform.SetParent(transform, false);
				chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
				chunk.AddComponent<MeshRenderer>().sharedMaterial = material;
				chunk.AddComponent<MeshCollider>().sharedMesh = mesh;
				_chunks.Add(chunk);
			}
		}
	}
}
