using System.Collections;
using System.Collections.Generic;
using FairWeather;
using UnityEngine;
using UnityEngine.Rendering;

namespace HumbleAbode
{
	/// Humble Abode's abandoned villages, towns and cities, each with its landing pad built in, as planned in the editor
	/// (SettlementPlans: Heliopause &gt; Humble Abode &gt; Plan settlements): a village or town built whole as the camera
	/// comes within BuildReach of it and dropped past DropReach; a city patch by patch. Towns are kilometres apart and
	/// the horizon is close, so only one or two are ever near. One builds at a time, spread over frames (see
	/// Settlement). Every pad is a navigation target from the start. Also draws the settlements' plants (GPU instanced,
	/// from Fair Weather's plant library as the wild does).
	public class SettlementStreamer : MonoBehaviour
	{
		private static readonly int OcclusionId = Shader.PropertyToID("_Occlusion");

		// (Majeric, 2026-10-07: switched off with the rest of the surface decoration to build it back up; on again
		// 2026-10-08 with the pads built in)
		// (Majeric, 2026-10-25: the old world cleared off Humble Abode while the world layout's building layers are made;
		// set true to have it back)
		public static bool Enabled = false;
		public static SettlementStreamer Instance { get; private set; }

		/// Places the new world builder has taken over (World.WorldStreamer): true for a place's centre direction
		/// (planet space) means it is not built here
		public static System.Func<Vector3, bool> TakenOver;

		/// Fair Weather's models (the plants the settlements draw): taken from the scene's Fair Weather when it has one,
		/// or handed over by a scene that has not, as the Planet Workshop does
		[Tooltip("Fair Weather's prototype library (its meshes and materials); found from the scene's Fair Weather if empty")]
		public InstancePrototypes prototypes;

		/// Built when the camera is this near a place's centre (m), dropped past DropReach
		public const float BuildReach = 3000, DropReach = 3600;

		/// Cities stream patch by patch: each patch built within PatchReach of it (the core within CoreReach, so its
		/// skyline shows from further off) and dropped PatchDrop beyond that
		public const float PatchReach = 1800, CoreReach = 2600, PatchDrop = 600;

		/// Every settlement's landing pad (from the plans, so each is a navigation target from anywhere), and why any
		/// settlement has none
		public List<PadPlan> Pads { get; private set; }
		public readonly List<string> PadLog = new();
		public readonly List<PadTarget> PadTargets = new();

		/// Plants drawn in full within this distance of a patch's centre (m), their stand-ins out to PlantReach
		public const float PlantNear = 320, PlantReach = 1400;

		public LandUseMap Map { get; private set; }
		public SettlementPlans Plans { get; private set; }
		public SettlementCoarse Coarse { get; private set; }
		public Dictionary<string, SettlementProto> Protos { get; private set; }
		public Transform Sun { get; private set; }
		public bool Ready { get; private set; }

		/// Every village, town and city (their land-use place indices), and the ones built or building now: a village or
		/// town by its place index times 1000, a city's patch by that plus the patch's number plus one (see Key)
		public readonly List<int> Places = new();
		public readonly Dictionary<int, Settlement> Live = new();

		/// Each place's plan, by place index
		public readonly Dictionary<int, PlannedPlace> Planned = new();

		public static int Key(int place, int patch = -1) => place * 1000 + patch + 1;

		/// Places asked for by name (tests, renders): built whatever the camera's distance, and kept
		private readonly HashSet<string> _requested = new();

		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private InstancePrototypes _library;
		private Part[][] _near, _far;
		private readonly Dictionary<Material, Material> _materials = new();
		private MaterialPropertyBlock _block;
		private static readonly int HabitatToWorld = Shader.PropertyToID("_HabitatToWorld");
		private float _nextCheck;

		private struct Part
		{
			public Mesh mesh;
			public int submesh;
			public Material material;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled || !OldSystems.Settlements)
			{
				return;
			}
			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<SettlementStreamer>())
				{
					GameObject go = new GameObject("Settlements");
					go.AddComponent<SettlementStreamer>()._body = body;
				}
			}
		}

		/// Build a pad's settlement (the patch the pad stands in) now whatever the camera's distance (tests), by the
		/// pad's name or TestSites name; that patch's Settlement once it's started, or null
		public Settlement RequestPad(string pad)
		{
			PadPlan plan = FindPad(pad);
			if (plan == null)
			{
				return null;
			}
			_requested.Add(plan.serves.name);
			_nextCheck = 0;
			return PadSettlement(plan);
		}

		public PadPlan FindPad(string pad) => Pads?.Find(p => p.name == pad || p.site == pad);

		/// The settlement (a city's patch) a pad stands in, if it's built or building
		public Settlement PadSettlement(PadPlan pad)
		{
			bool city = Map.places[pad.place].kind == "city";
			return Live.TryGetValue(city ? Key(pad.place, pad.patch) : Key(pad.place), out Settlement s) ? s : null;
		}

		public Settlement Request(string placeName)
		{
			_requested.Add(placeName);
			_nextCheck = 0;
			return Find(placeName);
		}

		/// A place's settlement (for a city, its first patch built: the core's when it is)
		public Settlement Find(string placeName)
		{
			Settlement found = null;
			int foundKey = int.MaxValue;
			foreach ((int key, Settlement settlement) in Live)
			{
				if (settlement && settlement.Place.name == placeName && key < foundKey)
				{
					found = settlement;
					foundKey = key;
				}
			}

			return found;
		}

		/// Every settlement of a place (a city's patches), built or building
		public List<Settlement> FindAll(string placeName)
		{
			List<Settlement> all = new List<Settlement>();
			foreach (Settlement settlement in Live.Values)
			{
				if (settlement && settlement.Place.name == placeName)
				{
					all.Add(settlement);
				}
			}

			return all;
		}

		/// Whether everything of a place in reach (or all of it, if asked for) is built
		public bool AllBuilt(string placeName)
		{
			List<Settlement> all = FindAll(placeName);
			if (all.Count == 0)
			{
				return false;
			}
			foreach (Settlement settlement in all)
			{
				if (!settlement.Built && !settlement.Failed)
				{
					return false;
				}
			}

			foreach (PlannedPlace planned in Planned.Values)
			{
				if (planned.name == placeName && planned.kind == "city" && _requested.Contains(placeName))
				{
					return all.Count >= planned.patches.Count;
				}
			}

			return true;
		}

		/// The generator on the planet now, with its meshes made. It is looked up again each time rather than kept,
		/// since the Planet Workshop replaces its planet's generator when a body is picked.
		private bool MeshesReady()
		{
			_generator = _body ? _body.GetComponentInChildren<CelestialBodyGenerator>() : null;
			return _generator && _generator.NearMesh && _generator.ColliderMesh;
		}

		/// Whether the mesh being read across several frames is still the planet's own (a rebuilt planet destroys it,
		/// and reading a destroyed mesh used to kill this coroutine, leaving nothing ever built)
		private bool StillReading(Mesh near) => near && MeshesReady() && _generator.NearMesh == near;

		private IEnumerator Start()
		{
			Instance = this;
			transform.SetParent(_body.transform, false);
			gameObject.layer = _body.gameObject.layer;

			// The planet's meshes (made in the first frames), the map, the plans and the plant library
			while (!MeshesReady())
			{
				yield return null;
			}

			Map = LandUseMap.Load();
			Plans = SettlementPlans.Load();
			if (Map == null || Map.places == null)
			{
				Debug.LogWarning("Settlements: no land-use map; nothing built");
				yield break;
			}
			if (Plans == null || !Plans.Matches(Map))
			{
				Debug.LogWarning("Settlements: " + (Plans == null ? "no plans" : "the plans were made on another land-use map") +
				                 " (Heliopause > Humble Abode > Plan settlements); nothing built");
				yield break;
			}

			// The pads first: navigation targets from the start
			Pads = new List<PadPlan>();
			foreach (PlannedPlace planned in Plans.places)
			{
				Places.Add(planned.place);
				Planned[planned.place] = planned;
				PadPlan pad = SettlementPlans.PadOf(planned, Map, _body.radius);
				if (pad == null)
				{
					PadLog.Add($"{planned.name}: no pad planned");
					continue;
				}
				Pads.Add(pad);
				PadTarget target = new PadTarget(pad, _body);
				PadTargets.Add(target);
				NavTargets.Registered.Add(target);
			}
			Debug.Log($"Settlements: {Places.Count} planned, {Pads.Count} landing pads" + (PadLog.Count > 0 ? "; " + string.Join("; ", PadLog) : ""));

			// The coarse meshes' arrays: the vertices and triangles the generator's own (read once, shared), the normals and
			// shading data copies, one read a frame (each a million-odd values). The planet can be generated again between
			// those frames - the Planet Workshop rebuilds its planet whenever a body is picked, destroying the old meshes
			// with it - so each step checks that it is still reading the same mesh and starts afresh on the new one if not.
			while (Coarse == null)
			{
				while (!MeshesReady())
				{
					yield return null;
				}

				SettlementCoarse coarse = new SettlementCoarse { scale = _generator.BodyScale };
				Mesh near = _generator.NearMesh;
				coarse.nearVertices = _generator.NearVertices;
				yield return null;
				if (!StillReading(near))
				{
					continue;
				}

				coarse.nearNormals = near.normals;
				yield return null;
				if (!StillReading(near))
				{
					continue;
				}

				coarse.nearUvs = new List<Vector4>();
				near.GetUVs(0, coarse.nearUvs);
				yield return null;
				if (!StillReading(near))
				{
					continue;
				}

				coarse.nearTriangles = _generator.UncutNearTriangles;
				yield return null;
				if (!StillReading(near))
				{
					continue;
				}

				coarse.colliderVertices = _generator.ColliderVertices;
				coarse.colliderTriangles = _generator.UncutColliderTriangles;
				Coarse = coarse;
				yield return null;
			}

			// The plant library: handed to us in a scene without a Fair Weather (the Planet Workshop), otherwise waited for,
			// since the habitat loads in its own time
			while (!_library)
			{
				if (prototypes)
				{
					_library = prototypes;
				}
				else
				{
					FairWeatherInstances town = FindAnyObjectByType<FairWeatherInstances>();
					if (town)
					{
						_library = town.prototypes;
					}
				}

				if (!_library)
				{
					yield return null;
				}
			}

			Protos = new Dictionary<string, SettlementProto>();
			int count = _library.prototypes.Count;
			_near = new Part[count][];
			_far = new Part[count][];
			for (int k = 0; k < count; k++)
			{
				InstancePrototypes.Prototype source = _library.prototypes[k];
				Protos[source.name] = new SettlementProto { index = k, height = Mathf.Max(0.01f, source.height), model = source.model };
				_near[k] = Parts(source.near);
				_far[k] = source.far.Count > 0 ? Parts(source.far) : _near[k];
			}

			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyType == CelestialBody.BodyType.Sun)
				{
					Sun = body.transform;
				}
			}

			SettlementBuild.Handed = Mathf.Sign(Vector3.Dot(Vector3.Cross(GroundSpace.Ring.Along(0), Vector3.up), GroundSpace.Ring.Up(0)));
			Ready = true;
		}

		/// The library's parts with materials of our own (instanced, without Fair Weather's bounce), as the wild has them
		private Part[] Parts(List<InstancePrototypes.Part> parts)
		{
			List<Part> list = new List<Part>();
			foreach (InstancePrototypes.Part part in parts)
			{
				if (!part.mesh || !part.material)
				{
					continue;
				}
				if (!_materials.TryGetValue(part.material, out Material material))
				{
					material = new Material(part.material) { name = part.material.name + " (settlement)", enableInstancing = true };
					if (material.HasProperty(OcclusionId))
					{
						material.SetFloat(OcclusionId, 0);
					}
					_materials[part.material] = material;
				}

				list.Add(new Part { mesh = part.mesh, submesh = Mathf.Clamp(part.submesh, 0, part.mesh.subMeshCount - 1), material = material });
			}

			return list.ToArray();
		}

		private void Update()
		{
			LateUpdatePads();
			if (!Ready || Time.unscaledTime < _nextCheck)
			{
				return;
			}
			_nextCheck = Time.unscaledTime + 0.5f;
			Camera cam = Camera.main;
			if (!cam)
			{
				return;
			}
			Vector3 camLocal = _body.transform.InverseTransformPoint(cam.transform.position);

			// Drop the far ones
			List<int> drop = new List<int>();
			foreach ((int key, Settlement settlement) in Live)
			{
				int index = key / 1000;
				int patch = key % 1000 - 1;
				PlannedPlace planned = Planned[index];
				if (_requested.Contains(planned.name) || !(settlement.Built || settlement.Failed))
				{
					continue;
				}
				bool far = patch < 0
					? Distance(planned, 0, camLocal) > DropReach
					: Distance(planned, patch, camLocal) > Reach(patch) + PatchDrop;
				if (far)
				{
					drop.Add(key);
				}
			}

			foreach (int key in drop)
			{
				Destroy(Live[key].gameObject);
				Live.Remove(key);
			}

			// One at a time: the nearest in reach (or asked for) not yet built
			foreach (Settlement settlement in Live.Values)
			{
				if (!settlement.Built && !settlement.Failed)
				{
					return;
				}
			}

			int best = -1;
			float bestDistance = float.MaxValue;
			foreach (int index in Places)
			{
				PlannedPlace planned = Planned[index];
				if (TakenOver != null && planned.patches.Count > 0 && TakenOver(planned.patches[0].centre.normalized))
				{
					continue;
				}

				bool asked = _requested.Contains(planned.name);
				if (planned.kind == "city")
				{
					for (int k = 0; k < planned.patches.Count; k++)
					{
						if (Live.ContainsKey(Key(index, k)))
						{
							continue;
						}
						float d = Distance(planned, k, camLocal);
						// Asked for: the pad's patch first (a test waits on it), then the core, then the rest
						float order = asked ? (planned.hasPad && planned.pad.patch == k ? 0 : 1 + k) : d;
						if ((asked || d < Reach(k)) && order < bestDistance)
						{
							best = Key(index, k);
							bestDistance = order;
						}
					}

					continue;
				}

				if (Live.ContainsKey(Key(index)))
				{
					continue;
				}
				float distance = asked ? 0 : Distance(planned, 0, camLocal);
				if (distance < BuildReach && distance < bestDistance)
				{
					best = Key(index);
					bestDistance = distance;
				}
			}

			if (best < 0)
			{
				return;
			}
			GameObject go = new GameObject();
			Settlement built = go.AddComponent<Settlement>();
			Live[best] = built;
			int bestPlace = best / 1000;
			int bestPatch = best % 1000 - 1;
			PlannedPlace plan = Planned[bestPlace];
			List<SettlementPatch> patches = SettlementPlans.Patches(plan, _body.radius);
			if (bestPatch < 0)
			{
				built.Init(this, _body, _generator, Map.places[bestPlace], patches);
			}
			else
			{
				built.Init(this, _body, _generator, Map.places[bestPlace], new List<SettlementPatch> { patches[bestPatch] },
					PatchName(patches[bestPatch].kind, bestPatch));
			}
		}

		/// A city patch's name after its place's: "Core", "District 3", "Park 7"
		private static string PatchName(SettlementKind kind, int patch) => kind switch
		{
			SettlementKind.CityCore => "Core",
			SettlementKind.CityPark => $"Park {patch}",
			_ => $"District {patch}",
		};

		/// A built pad's exact level, once it stands (the plan's is from the ungraded ground)
		private void LateUpdatePads()
		{
			if (Pads == null)
			{
				return;
			}
			foreach (PadPlan pad in Pads)
			{
				Settlement s = PadSettlement(pad);
				if (s && s.Built && s.PadLevel > 0)
				{
					pad.level = s.PadLevel;
				}
			}
		}

		/// How near a city's patch the camera must come for it to be built: the core (patch 0) from further off
		private static float Reach(int patch) => patch == 0 ? CoreReach : PatchReach;

		/// From the camera to a planned patch's centre on the ground
		private float Distance(PlannedPlace planned, int patch, Vector3 camLocal)
		{
			if (patch >= planned.patches.Count)
			{
				return float.MaxValue;
			}
			PlannedPatch p = planned.patches[patch];
			return (camLocal - p.centre.normalized * (Map.seaRadius + Map.regions[p.region].height)).magnitude;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Plants

		/// Each camera, just before it culls (as the wild draws)
		private void OnEnable()
		{
			CameraEvents.PreCull -= Draw;
			CameraEvents.PreCull += Draw;
		}

		private void OnDisable() => CameraEvents.PreCull -= Draw;

		private void Draw(Camera cam)
		{
			if (!Ready || Live.Count == 0 || !_body || !cam || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection)
			{
				return;
			}
			_block ??= new MaterialPropertyBlock();
			_block.SetMatrix(HabitatToWorld, _body.transform.localToWorldMatrix);
			Vector3 camLocal = _body.transform.InverseTransformPoint(cam.transform.position);
			Bounds bounds = new Bounds(_body.transform.position, Vector3.one * (_body.radius * 3));
			foreach (Settlement settlement in Live.Values)
			{
				if (!settlement || !settlement.Built || Time.time < settlement.PlantsFrom)
				{
					continue;
				}
				foreach ((Vector3 centre, Dictionary<int, List<Matrix4x4>> trees, Dictionary<int, List<Matrix4x4>> small) in settlement.Plants)
				{
					float distance = (camLocal - centre).magnitude;
					if (distance > PlantReach)
					{
						continue;
					}
					bool near = distance < PlantNear;
					Submit(cam, bounds, trees, near, near);
					if (distance < PlantReach * 0.5f)
					{
						Submit(cam, bounds, small, near, false);
					}
				}
			}
		}

		private void Submit(Camera cam, Bounds bounds, Dictionary<int, List<Matrix4x4>> groups, bool near, bool shadows)
		{
			foreach ((int proto, List<Matrix4x4> matrices) in groups)
			{
				foreach (Part part in near ? _near[proto] : _far[proto])
				{
					RenderParams rp = new RenderParams(part.material)
					{
						worldBounds = bounds,
						matProps = _block,
						shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
						receiveShadows = true,
						layer = gameObject.layer,
						camera = cam,
					};
					for (int start = 0; start < matrices.Count; start += 1023)
					{
						Graphics.RenderMeshInstanced(rp, part.mesh, part.submesh, matrices, Mathf.Min(1023, matrices.Count - start), start);
					}
				}
			}
		}

		private void OnDestroy()
		{
			foreach (PadTarget target in PadTargets)
			{
				NavTargets.Registered.Remove(target);
			}

			foreach (Settlement settlement in Live.Values)
			{
				if (settlement)
				{
					Destroy(settlement.gameObject);
				}
			}

			foreach (Material material in _materials.Values)
			{
				if (material)
				{
					Destroy(material);
				}
			}

			if (Instance == this)
			{
				Instance = null;
			}
		}
	}
}
