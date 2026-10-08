using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using FairWeather;
using UnityEngine;
using UnityEngine.Rendering;

namespace HumbleAbode
{
	/// Humble Abode's abandoned villages and towns (the land-use map's places of kind "village" and "town"), built as
	/// the camera comes within BuildReach of one and dropped past DropReach: towns are kilometres apart and the horizon
	/// is close, so only one or two are ever near. One builds at a time, spread over frames (see Settlement). Also
	/// draws their plants (GPU instanced, from Fair Weather's plant library as the wild does). The pilot town beside
	/// the elevator is separate and stays as it is.
	public class SettlementStreamer : MonoBehaviour
	{
		private static readonly int OcclusionId = Shader.PropertyToID("_Occlusion");

		// (off: Majeric, 2026-10-07: Humble Abode's surface decoration all switched off but the elevator and the wild, to build it back up)
		public static bool Enabled = false;
		public static SettlementStreamer Instance { get; private set; }

		/// Built when the camera is this near a place's centre (m), dropped past DropReach
		public const float BuildReach = 3000, DropReach = 3600;

		/// Cities stream patch by patch: planned whole once the camera is within CityPlanReach of the core, then each
		/// patch built within PatchReach of it (the core within CoreReach, so its skyline shows from further off) and
		/// dropped PatchDrop beyond that
		public const float CityPlanReach = 4500, PatchReach = 1800, CoreReach = 2600, PatchDrop = 600;

		/// Landing pads are built a little before the place they serve comes into reach (so the pad's ground is ready
		/// first), and dropped a little after
		public const float PadReach = 3300, PadDrop = 3900;

		/// Every place's landing pad (planned once, a few seconds in, so each is a navigation target from anywhere),
		/// and why any place has none
		public List<PadPlan> Pads { get; private set; }
		public readonly List<string> PadLog = new();
		public readonly List<PadTarget> PadTargets = new();
		private readonly HashSet<int> _requestedPads = new();

		/// A pad's key in Live (negative: the places' keys are positive)
		public static int PadKey(int pad) => -(pad + 1);

		/// Plants drawn in full within this distance of a patch's centre (m), their stand-ins out to PlantReach
		public const float PlantNear = 320, PlantReach = 1400;

		public LandUseMap Map { get; private set; }
		public SettlementCoarse Coarse { get; private set; }
		public Dictionary<string, SettlementProto> Protos { get; private set; }
		public Transform Sun { get; private set; }
		public bool Ready { get; private set; }

		/// Every village, town and city, and the ones built or building now: a village or town by its place index times
		/// 1000, a city's patch by that plus the patch's number plus one (see Key)
		public readonly List<int> Places = new();
		public readonly Dictionary<int, Settlement> Live = new();

		/// Each city's plan (its patches, before anything is built on them), by place index
		public readonly Dictionary<int, List<SettlementPatch>> CityPlans = new();

		private readonly Dictionary<int, Task<List<SettlementPatch>>> _planning = new();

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
			if (!Enabled)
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

		/// Build a place now whatever the camera's distance, and keep it (for tests and renders); its Settlement once
		/// it's started, or null if there's no such place
		/// Build a pad now whatever the camera's distance (tests), by its name or TestSites name; its Settlement once it's
		/// started, or null
		public Settlement RequestPad(string pad)
		{
			if (Pads == null)
			{
				return null;
			}
			for (int k = 0; k < Pads.Count; k++)
			{
				if (Pads[k].name != pad && Pads[k].site != pad)
				{
					continue;
				}
				_requestedPads.Add(k);
				_nextCheck = 0;
				return Live.TryGetValue(PadKey(k), out Settlement s) ? s : null;
			}

			return null;
		}

		public PadPlan FindPad(string pad) => Pads?.Find(p => p.name == pad || p.site == pad);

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
				if (key >= 0 && settlement && settlement.Place.name == placeName && key < foundKey)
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
			foreach ((int key, Settlement settlement) in Live)
			{
				if (key >= 0 && settlement && settlement.Place.name == placeName)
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

			for (int i = 0; i < Map.places.Length; i++)
			{
				if (Map.places[i].name == placeName && Map.places[i].kind == "city" && _requested.Contains(placeName))
				{
					return CityPlans.TryGetValue(i, out List<SettlementPatch> plan) && all.Count >= plan.Count;
				}
			}

			return true;
		}

		private IEnumerator Start()
		{
			Instance = this;
			transform.SetParent(_body.transform, false);
			gameObject.layer = _body.gameObject.layer;

			// The planet's meshes (made in the first frames), the map and the plant library
			while (true)
			{
				_generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
				if (_generator && _generator.NearMesh && _generator.ColliderMesh)
				{
					break;
				}
				yield return null;
			}

			Map = LandUseMap.Load();
			if (Map == null || Map.places == null)
			{
				Debug.LogWarning("Settlements: no land-use map; nothing built");
				yield break;
			}

			for (int i = 0; i < Map.places.Length; i++)
			{
				if (Map.places[i].kind is "village" or "town" or "city")
				{
					Places.Add(i);
				}
			}

			// The coarse meshes' arrays, one read a frame (each is a copy of a million-odd vertices)
			SettlementCoarse coarse = new SettlementCoarse { scale = _generator.BodyScale };
			Mesh near = _generator.NearMesh;
			coarse.nearVertices = near.vertices;
			yield return null;
			coarse.nearNormals = near.normals;
			yield return null;
			coarse.nearUvs = new List<Vector4>();
			near.GetUVs(0, coarse.nearUvs);
			yield return null;
			coarse.nearTriangles = _generator.UncutNearTriangles;
			yield return null;
			coarse.colliderVertices = _generator.ColliderMesh.vertices;
			coarse.colliderTriangles = _generator.UncutColliderTriangles;
			Coarse = coarse;
			yield return null;

			while (!_library)
			{
				FairWeatherInstances town = FindAnyObjectByType<FairWeatherInstances>();
				if (town)
				{
					_library = town.prototypes;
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

			SettlementBuild.Handed = Mathf.Sign(Vector3.Dot(Vector3.Cross(RingSpace.Along(0), Vector3.up), RingSpace.Up(0)));
			Ready = true;

			// The landing pads: planned once the elevator and the pilot town stand (they're room already taken)
			for (float wait = 0f; wait < 30 && !(SpaceElevator.Instance && SpaceElevator.Instance.Built && PilotTown.Instance && PilotTown.Instance.Built); wait += Time.deltaTime)
			{
				yield return null;
			}
			for (float wait = 0f; wait < 5 && PilotTown.Instance && PilotTown.Instance.Built && TerrainHoles.For(_body).Count == 0; wait += Time.deltaTime)
			{
				yield return null;
			}
			Vector3 elevator = SpaceElevator.Instance && SpaceElevator.Instance.Built ? _body.transform.InverseTransformPoint(SpaceElevator.Instance.DockWorld).normalized : Vector3.zero;
			List<(PatchFrame frame, Rect outer)> claims = Settlement.Claims(_body);
			LandUseMap padMap = Map;
			SettlementCoarse padCoarse = Coarse;
			float padSea = _generator.GetOceanRadius();
			float padRadius = _body.radius;
			List<string> log = new List<string>();
			Task<List<PadPlan>> planning = Task.Run(() => LandingPads.Plan(padMap, padCoarse, padSea, padRadius, elevator, claims, log));
			while (!planning.IsCompleted)
			{
				yield return null;
			}
			if (planning.IsFaulted)
			{
				Debug.LogException(planning.Exception);
				Pads = new List<PadPlan>();
			}
			else
			{
				Pads = planning.Result;
			}

			PadLog.AddRange(log);
			foreach (PadPlan pad in Pads)
			{
				PadTarget target = new PadTarget(pad, _body);
				PadTargets.Add(target);
				NavTargets.Registered.Add(target);
			}

			Debug.Log($"Settlements: {Pads.Count} landing pads" + (log.Count > 0 ? "; " + string.Join("; ", log) : ""));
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

			// Nothing is planned before the pads are (the places make room round them)
			if (Pads == null)
			{
				return;
			}

			// Drop the far ones
			List<int> drop = new List<int>();
			foreach ((int key, Settlement settlement) in Live)
			{
				if (key < 0)
				{
					int k = -key - 1;
					if (!_requestedPads.Contains(k) && (settlement.Built || settlement.Failed) && PadDistance(k, camLocal) > PadDrop)
					{
						drop.Add(key);
					}
					continue;
				}

				int index = key / 1000;
				int patch = key % 1000 - 1;
				LandUsePlace place = Map.places[index];
				if (_requested.Contains(place.name) || !(settlement.Built || settlement.Failed))
				{
					continue;
				}
				bool far = patch < 0
					? Distance(place, camLocal) > DropReach
					: PatchDistance(index, patch, camLocal) > Reach(patch) + PatchDrop;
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

			// Cities near enough are planned (on a worker thread, once)
			foreach (int index in Places)
			{
				LandUsePlace place = Map.places[index];
				if (place.kind != "city" || CityPlans.ContainsKey(index))
				{
					continue;
				}
				if (_planning.TryGetValue(index, out Task<List<SettlementPatch>> task))
				{
					if (!task.IsCompleted)
					{
						continue;
					}
					CityPlans[index] = task.IsFaulted ? new List<SettlementPatch>() : task.Result;
					if (task.IsFaulted)
					{
						Debug.LogException(task.Exception);
					}
					_planning.Remove(index);
					continue;
				}

				if (!_requested.Contains(place.name) && Distance(place, camLocal) > CityPlanReach)
				{
					continue;
				}
				List<(PatchFrame frame, Rect outer)> claims = Settlement.Claims(_body);
				float sea = _generator.GetOceanRadius();
				float radius = _body.radius;
				SettlementCoarse coarse = Coarse;
				LandUseMap map = Map;
				Map.RegionAt(Vector3.up);
				_planning[index] = Task.Run(() => Settlement.PlanPatches(map, place, coarse, sea, radius, claims, new List<string>()));
			}

			// One at a time: the nearest in reach (or asked for) not yet built
			foreach (Settlement settlement in Live.Values)
			{
				if (!settlement.Built && !settlement.Failed)
				{
					return;
				}
			}

			// Landing pads first: each one's ground is ready before its place is built
			for (int k = 0; k < Pads.Count; k++)
			{
				if (Live.ContainsKey(PadKey(k)))
				{
					continue;
				}
				if (!_requestedPads.Contains(k) && PadDistance(k, camLocal) > PadReach)
				{
					continue;
				}
				PadPlan pad = Pads[k];
				Settlement unit = new GameObject().AddComponent<Settlement>();
				Live[PadKey(k)] = unit;
				unit.Init(this, _body, _generator, pad.serves, new List<SettlementPatch> { pad.patch }, "pad");
				return;
			}

			int best = -1;
			float bestDistance = float.MaxValue;
			foreach (int index in Places)
			{
				LandUsePlace place = Map.places[index];
				bool asked = _requested.Contains(place.name);
				if (place.kind == "city")
				{
					if (!CityPlans.TryGetValue(index, out List<SettlementPatch> plan))
					{
						continue;
					}
					for (int k = 0; k < plan.Count; k++)
					{
						if (Live.ContainsKey(Key(index, k)))
						{
							continue;
						}
						float d = PatchDistance(index, k, camLocal);
						if ((asked || d < Reach(k)) && (asked ? 0 : d) < bestDistance)
						{
							best = Key(index, k);
							bestDistance = asked ? 0 : d;
						}
					}

					continue;
				}

				if (Live.ContainsKey(Key(index)))
				{
					continue;
				}
				float distance = asked ? 0 : Distance(place, camLocal);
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
			if (bestPatch < 0)
			{
				built.Init(this, _body, _generator, Map.places[bestPlace]);
			}
			else
			{
				SettlementPatch patch = CityPlans[bestPlace][bestPatch];
				built.Init(this, _body, _generator, Map.places[bestPlace], new List<SettlementPatch> { patch },
					$"{patch.kind} {bestPatch}");
			}
		}

		private float PadDistance(int pad, Vector3 camLocal) => (camLocal - Pads[pad].Centre).magnitude;

		/// A built pad's exact level, once it stands (the plan's is an estimate from the coarse mesh)
		private void LateUpdatePads()
		{
			if (Pads == null)
			{
				return;
			}
			for (int k = 0; k < Pads.Count; k++)
			{
				if (Live.TryGetValue(PadKey(k), out Settlement s) && s && s.Built && s.PadLevel > 0)
				{
					Pads[k].level = s.PadLevel;
				}
			}
		}

		/// How near a city's patch the camera must come for it to be built: the core (patch 0) from further off
		private static float Reach(int patch) => patch == 0 ? CoreReach : PatchReach;

		private float PatchDistance(int place, int patch, Vector3 camLocal)
		{
			if (!CityPlans.TryGetValue(place, out List<SettlementPatch> plan) || patch >= plan.Count)
			{
				return float.MaxValue;
			}
			SettlementPatch p = plan[patch];
			return (camLocal - p.frame.Centre * (Map.seaRadius + Map.regions[p.region].height)).magnitude;
		}

		private float Distance(LandUsePlace place, Vector3 camLocal)
		{
			LandUseRegion region = Map.regions[place.centre];
			return (camLocal - region.site.normalized * (Map.seaRadius + region.height)).magnitude;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Plants

		/// Each camera, just before it culls (as the wild draws)
		private void OnEnable()
		{
			Camera.onPreCull -= Draw;
			Camera.onPreCull += Draw;
		}

		private void OnDisable() => Camera.onPreCull -= Draw;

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
