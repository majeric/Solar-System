using System.Collections.Generic;
using System.Threading.Tasks;
using HumbleAbode;
using UnityEngine;

namespace World
{
	/// Builds the world plan's settlements on Humble Abode as the camera comes near (SettlementBuild3D) and drops them
	/// far off. The plan is read once on a worker. Every settlement in the plan is built (Only narrows it for tests; the first trial was
	/// Teakside); the old settlement system leaves those places to this one (SettlementStreamer.TakenOver), and the
	/// wild keeps off them. Lamps: real lights only for the few nearest the camera at night.
	public class WorldStreamer : MonoBehaviour
	{
		// (Majeric, 2026-10-25: the old world cleared off Humble Abode while the world layout's building layers are made;
		// set true to have it back)
		public static bool Enabled = false;
		public static WorldStreamer Instance { get; private set; }

		/// When not empty, only these places are built (tests); empty builds every settlement in the plan
		public static readonly HashSet<string> Only = new();

		/// At most this many places stand at once (the nearest); a farther one waits for a place to be dropped
		public const int MaxLive = 4;

		/// Built within this distance of the camera (m), dropped past DropReach
		public const float Reach = 2500, DropReach = 3200;

		/// How far round a place's centre the old system and the wild give way (m)
		public const float Claim = 650;

		/// Real lamps lit at night: at most so many, within so far of the camera (m)
		public const int NearLamps = 200;
		public const float LampReach = 150;

		private const string PlanResource = "World/HumbleAbodePlan";
		private static readonly int PlanetCentreId = Shader.PropertyToID("_PlanetCentre");
		private static readonly int ToSunId = Shader.PropertyToID("_ToSun");

		public WorldPlan Plan { get; private set; }
		public bool Ready { get; private set; }
		public readonly Dictionary<string, SettlementBuild3D> Live = new();

		/// The planet's ground edits: every built place's, applied together
		public readonly GroundEdits Edits = new();

		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private Material _structure;
		private Transform _sun;
		private readonly List<PlanSettlement> _places = new();
		private readonly HashSet<string> _requested = new();
		private System.Func<Vector3, bool> _exclusion;
		private Task<WorldPlan> _loading;
		private float _nextCheck;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}

			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<WorldStreamer>())
				{
					GameObject go = new GameObject("World");
					go.AddComponent<WorldStreamer>()._body = body;
				}
			}
		}

		/// Build a place now whatever the camera's distance (tests, renders); its builder once started, or null
		public SettlementBuild3D Request(string place)
		{
			_requested.Add(place);
			_nextCheck = 0;
			return Live.TryGetValue(place, out SettlementBuild3D s) ? s : null;
		}

		/// A place's centre in the body's space, on the sea's sphere (for distances)
		public Vector3 Centre(PlanSettlement s) => new Vector3(s.x, s.y, s.z).normalized * _body.radius;

		private void Start()
		{
			Instance = this;
			transform.SetParent(_body.transform, false);
			gameObject.layer = _body.gameObject.layer;
			_generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyType == CelestialBody.BodyType.Sun)
				{
					_sun = body.transform;
				}
			}

			_structure = new Material(Shader.Find("HumbleAbode/Structure")) { name = "World Structure" };
			TextAsset text = Resources.Load<TextAsset>(PlanResource);
			if (!text)
			{
				Debug.LogWarning($"World: no plan at Resources/{PlanResource} (Heliopause > World > Plan Humble Abode)");
				return;
			}

			string json = text.text;
			Resources.UnloadAsset(text);
			_loading = Task.Run(() => JsonUtility.FromJson<WorldPlan>(json));
		}

		private void Loaded(WorldPlan plan)
		{
			Plan = plan;
			foreach (PlanSettlement s in plan.settlements)
			{
				if (Only.Count == 0 || Only.Contains(s.name))
				{
					_places.Add(s);
				}
			}

			Vector3[] claimed = new Vector3[_places.Count];
			for (int k = 0; k < claimed.Length; k++)
			{
				claimed[k] = new Vector3(_places[k].x, _places[k].y, _places[k].z).normalized;
			}

			float cos = Mathf.Cos(Claim / plan.radius);
			_exclusion = point =>
			{
				Vector3 d = point.normalized;
				for (int k = 0; k < claimed.Length; k++)
				{
					if (Vector3.Dot(d, claimed[k]) > cos)
					{
						return true;
					}
				}

				return false;
			};
			SettlementStreamer.TakenOver = _exclusion;
			WildScatter.Exclusions.Add(_exclusion);
			if (WildScatter.Instance)
			{
				WildScatter.Instance.Refresh();
			}

			Ready = true;
			Debug.Log($"World: plan read, {plan.settlements.Length} settlements; building {(Only.Count == 0 ? "all" : string.Join(", ", Only))} from it");
		}

		private void Update()
		{
			if (_loading != null && _loading.IsCompleted)
			{
				if (_loading.IsFaulted || _loading.Result == null)
				{
					Debug.LogWarning("World: the plan didn't read: " + _loading.Exception);
				}
				else
				{
					Loaded(_loading.Result);
				}

				_loading = null;
			}

			if (!Ready || !_generator || !_generator.NearMesh || Time.unscaledTime < _nextCheck)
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
			List<string> drop = new List<string>();
			foreach ((string place, SettlementBuild3D built) in Live)
			{
				if (!_requested.Contains(place) && (built.Built || built.Failed) && (camLocal - Centre(built.Settlement)).magnitude > DropReach)
				{
					drop.Add(place);
				}
			}

			foreach (string place in drop)
			{
				Drop(place);
			}

			foreach (SettlementBuild3D built in Live.Values)
			{
				if (!built.Built && !built.Failed)
				{
					return;
				}
			}

			if (Live.Count >= MaxLive)
			{
				return;
			}

			// The nearest place in reach that isn't standing (or one asked for by name)
			PlanSettlement nearest = null;
			float best = float.MaxValue;
			foreach (PlanSettlement s in _places)
			{
				if (Live.ContainsKey(s.name))
				{
					continue;
				}

				float d = _requested.Contains(s.name) ? -1 : (camLocal - Centre(s)).magnitude;
				if ((d < 0 || d < Reach) && d < best)
				{
					best = d;
					nearest = s;
				}
			}

			if (nearest != null)
			{
				GameObject go = new GameObject(nearest.name);
				go.transform.SetParent(transform, false);
				SettlementBuild3D build = go.AddComponent<SettlementBuild3D>();
				Live[nearest.name] = build;
				build.Init(Plan, nearest, _body, _generator, _structure, InstallEdits);
			}
		}

		/// A place's ground edits join the planet's set, which is applied again from now on
		private void InstallEdits(SettlementBuild3D place)
		{
			Edits.edits.AddRange(place.Edits);
			GroundEdits.Install(_generator.body.shape, _body.radius, Edits);
			GroundEdits.Changed();
		}

		private void Drop(string place)
		{
			SettlementBuild3D built = Live[place];
			foreach (GroundEdit edit in built.Edits)
			{
				Edits.edits.Remove(edit);
			}

			GroundEdits.Changed();
			Destroy(built.gameObject);
			Live.Remove(place);
		}

		private void LateUpdate()
		{
			if (!_structure || !_body)
			{
				return;
			}

			Vector3 centre = _body.transform.position;
			Vector3 toSun = _sun ? (_sun.position - centre).normalized : Vector3.zero;
			_structure.SetVector(PlanetCentreId, centre);
			_structure.SetVector(ToSunId, toSun);
			Camera cam = Camera.main;
			if (!cam || Live.Count == 0)
			{
				return;
			}

			// The nearest few lamps are real lights at night; the rest stay dark (the windows glow from the shader)
			Vector3 camPos = cam.transform.position;
			Vector3 up = (camPos - centre).normalized;
			bool night = _sun && Vector3.Dot(up, toSun) < 0.05f;
			List<(float d, Light l)> near = new List<(float d, Light l)>();
			foreach (SettlementBuild3D built in Live.Values)
			{
				foreach (Light lamp in built.Lamps)
				{
					if (!lamp)
					{
						continue;
					}

					float d = (lamp.transform.position - camPos).sqrMagnitude;
					lamp.enabled = false;
					if (night && d < LampReach * LampReach)
					{
						near.Add((d, lamp));
					}
				}
			}

			near.Sort((a, b) => a.d.CompareTo(b.d));
			for (int k = 0; k < near.Count && k < NearLamps; k++)
			{
				near[k].l.enabled = true;
			}
		}

		private void OnDestroy()
		{
			if (SettlementStreamer.TakenOver == _exclusion)
			{
				SettlementStreamer.TakenOver = null;
			}

			if (_exclusion != null)
			{
				WildScatter.Exclusions.Remove(_exclusion);
			}

			if (_generator && _generator.body && GroundEdits.For(_generator.body.shape) == Edits)
			{
				GroundEdits.Uninstall(_generator.body.shape);
			}

			if (_structure)
			{
				Destroy(_structure);
			}

			if (Instance == this)
			{
				Instance = null;
			}
		}
	}
}
