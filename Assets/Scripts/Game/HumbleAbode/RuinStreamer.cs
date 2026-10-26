using System.Collections.Generic;
using System.Diagnostics;
using GeometryNodes;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HumbleAbode
{
	/// Humble Abode's older ruins as planned in the editor (RuinPlans: Heliopause &gt; Humble Abode &gt; Plan ruins),
	/// each built from its Geometry Nodes graph (Resources/HumbleAbode/Ruins) where it's planned, on the ground read
	/// there, as the camera comes within Reach of it (the gantry, seen from far off, sooner), and dropped past
	/// DropReach. The graph is evaluated on a worker (GraphJob); only the meshes and box colliders are made on the
	/// main thread, one ruin at a time. Every ruin is a navigation target from the start, and the wild keeps off the
	/// ground each one stands on.
	public class RuinStreamer : MonoBehaviour
	{
		// (Majeric, 2026-10-25: the old world cleared off Humble Abode while the world layout's building layers are made;
		// set true to have it back)
		public static bool Enabled = false;
		public static RuinStreamer Instance { get; private set; }

		/// Built within this distance of the camera (m), dropped past DropReach; the tall ones (TallReach) sooner
		public const float Reach = 3000, DropReach = 3600, TallReach = 4500;

		/// Material slots of the ruin graphs (LandmarkGraphs' Plain, Plants, Stone)
		private const string StoneMaterial = "HumbleAbode/Ruins/Ruin Stone", PlantsMaterial = "HumbleAbode/Ruins/Ruin Plants";

		public RuinPlans Plans { get; private set; }
		public bool Ready { get; private set; }
		public readonly List<RuinTarget> Targets = new();

		/// The built (or building) ruins by name
		public readonly Dictionary<string, Ruin> Live = new();

		/// Ruins asked for by name (tests, renders): built whatever the camera's distance, and kept
		private readonly HashSet<string> _requested = new();

		private CelestialBody _body;
		private Material[] _materials;
		private readonly List<Material> _owned = new();
		private System.Func<Vector3, bool> _exclusion;
		private float _nextCheck;

		/// One ruin in the world: its plan, its object, and what its build cost
		public class Ruin
		{
			public PlannedRuin Plan;
			public GameObject Root;
			public GraphJob Job;
			public bool Built, Failed;
			public int Triangles, Colliders;
			public long WorkerMs;
			public float MainMs;
			public string Report = "";
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled || !OldSystems.Ruins)
			{
				return;
			}
			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<RuinStreamer>())
				{
					GameObject go = new GameObject("Ruins");
					go.AddComponent<RuinStreamer>()._body = body;
				}
			}
		}

		/// Build a ruin now whatever the camera's distance (tests, renders), by its name or test site; its Ruin once
		/// started, or null
		public Ruin Request(string nameOrSite)
		{
			PlannedRuin plan = Plans?.Find(nameOrSite);
			if (plan == null)
			{
				return null;
			}
			_requested.Add(plan.name);
			_nextCheck = 0;
			return Live.TryGetValue(plan.name, out Ruin ruin) ? ruin : null;
		}

		private void Start()
		{
			Instance = this;
			transform.SetParent(_body.transform, false);
			gameObject.layer = _body.gameObject.layer;
			Plans = RuinPlans.Load();
			LandUseMap map = LandUseMap.Load();
			if (Plans == null || !Plans.Matches(map))
			{
				Debug.LogWarning("Ruins: " + (Plans == null ? "no plans" : "the plans were made on another land-use map") + " (Heliopause > Humble Abode > Plan ruins); nothing built");
				return;
			}

			Material structure = new Material(Shader.Find("HumbleAbode/Structure")) { name = "Ruin Structure" };
			_owned.Add(structure);
			Material stone = Resources.Load<Material>(StoneMaterial);
			Material plants = Resources.Load<Material>(PlantsMaterial);
			_materials = new[] { structure, plants ? plants : structure, stone ? stone : structure };

			foreach (PlannedRuin plan in Plans.ruins)
			{
				RuinTarget target = new RuinTarget(plan, _body);
				Targets.Add(target);
				NavTargets.Registered.Add(target);
			}

			_exclusion = point =>
			{
				foreach (PlannedRuin plan in Plans.ruins)
				{
					if (plan.Clears(point))
					{
						return true;
					}
				}
				return false;
			};
			WildScatter.Exclusions.Add(_exclusion);
			if (WildScatter.Instance)
			{
				WildScatter.Instance.Refresh();
			}
			Debug.Log($"Ruins: {Plans.ruins.Count} planned: " + string.Join(", ", Plans.ruins.ConvertAll(r => r.name)));
			Ready = true;
		}

		private void Update()
		{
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
			List<string> drop = new List<string>();
			foreach ((string name, Ruin ruin) in Live)
			{
				if (!_requested.Contains(name) && (ruin.Built || ruin.Failed) && Distance(ruin.Plan, camLocal) > DropReach + (IsTall(ruin.Plan) ? TallReach - Reach : 0))
				{
					drop.Add(name);
				}
			}
			foreach (string name in drop)
			{
				Destroy(Live[name].Root);
				Live.Remove(name);
			}

			// One at a time: the nearest in reach (or asked for)
			foreach (Ruin ruin in Live.Values)
			{
				if (!ruin.Built && !ruin.Failed)
				{
					return;
				}
			}
			PlannedRuin best = null;
			float bestDistance = float.MaxValue;
			foreach (PlannedRuin plan in Plans.ruins)
			{
				if (Live.ContainsKey(plan.name))
				{
					continue;
				}
				float d = _requested.Contains(plan.name) ? 0 : Distance(plan, camLocal);
				if (d < (IsTall(plan) ? TallReach : Reach) && d < bestDistance)
				{
					best = plan;
					bestDistance = d;
				}
			}
			if (best != null)
			{
				Build(best);
			}
		}

		private static bool IsTall(PlannedRuin plan) => plan.kind == "Launch Gantry";

		private static float Distance(PlannedRuin plan, Vector3 camLocal) => (camLocal - plan.ToPlanet(plan.mark)).magnitude;

		/// Starts a ruin's graph on a worker; its meshes and colliders are made when it's done
		private void Build(PlannedRuin plan)
		{
			Ruin ruin = new Ruin { Plan = plan };
			Live[plan.name] = ruin;
			GeometryGraph graph = Resources.Load<GeometryGraph>("HumbleAbode/Ruins/" + plan.kind);
			if (!graph)
			{
				ruin.Failed = true;
				ruin.Report = $"{plan.name}: no graph for {plan.kind}";
				Debug.LogWarning("Ruins: " + ruin.Report);
				return;
			}

			Dictionary<string, object> parameters = new Dictionary<string, object>
			{
				["Ground"] = new Geometry { Mesh = GroundMesh(plan) }, ["Seed"] = plan.seed, ["Planet Radius"] = plan.level,
			};
			for (int k = 0; k < plan.keys.Count; k++)
			{
				parameters[plan.keys[k]] = plan.values[k];
			}
			Stopwatch work = Stopwatch.StartNew();
			ruin.Job = GraphJob.Start(graph, parameters, Matrix4x4.identity, null, true, job =>
			{
				ruin.WorkerMs = work.ElapsedMilliseconds;
				if (!Live.TryGetValue(plan.name, out Ruin current) || current != ruin)
				{
					return;
				}
				StartCoroutine(Make(ruin, job.Result));
			});
		}

		/// The ground under a ruin as a mesh in its frame, from the plan's grid
		public static MeshData GroundMesh(PlannedRuin plan)
		{
			MeshData m = new MeshData();
			if (plan.ground == null || plan.nx < 2 || plan.nz < 2 || plan.ground.Length < plan.nx * plan.nz * 3)
			{
				return m;
			}
			for (int k = 0; k < plan.nx * plan.nz; k++)
			{
				m.AddPoint(new Vector3(plan.ground[3 * k], plan.ground[3 * k + 1], plan.ground[3 * k + 2]));
			}
			for (int j = 0; j + 1 < plan.nz; j++)
			{
				for (int i = 0; i + 1 < plan.nx; i++)
				{
					int a = j * plan.nx + i;
					m.AddFace(a, a + plan.nx, a + plan.nx + 1, a + 1);
				}
			}

			return m;
		}

		/// How many box colliders are made a frame, so no frame's share runs long
		private const int CollidersPerFrame = 40;

		/// The ruin's meshes (one per material) and box colliders, grouped by what they are (Piers &gt; Pier 3), over a
		/// few frames: the meshes in one, the colliders CollidersPerFrame at a time; the worst frame's share is reported
		private System.Collections.IEnumerator Make(Ruin ruin, GraphResult result)
		{
			Stopwatch step = Stopwatch.StartNew();
			PlannedRuin plan = ruin.Plan;
			if (result == null || !result.Ok)
			{
				ruin.Failed = true;
				ruin.Report = $"{plan.name}: the graph failed: " + (result == null ? "no result" : string.Join("; ", result.Errors));
				Debug.LogWarning("Ruins: " + ruin.Report);
				yield break;
			}

			float total = 0;
			string worstStep = "";
			void Mark(string what)
			{
				float ms = (float)step.Elapsed.TotalMilliseconds;
				total += ms;
				if (ms > ruin.MainMs)
				{
					ruin.MainMs = ms;
					worstStep = what;
				}
				step.Restart();
			}

			// The meshes' arrays and the colliders on a worker (instances realised, faces fanned flat, split by material);
			// only the Unity meshes are made here
			System.Threading.Tasks.Task<(List<MeshArrays> meshes, List<IColliderData> colliders)> split = System.Threading.Tasks.Task.Run(() =>
			{
				Geometry realised = RealizeInstancesNode.Realize(result.Geometry, 0);
				return (MeshArrays.Split(realised.Mesh), new List<IColliderData>(realised.Colliders));
			});
			Mark("realise");
			while (!split.IsCompleted)
			{
				yield return null;
			}
			step.Restart();
			if (split.IsFaulted)
			{
				ruin.Failed = true;
				ruin.Report = $"{plan.name}: its meshes failed: {split.Exception}";
				Debug.LogWarning("Ruins: " + ruin.Report);
				yield break;
			}
			GameObject root = new GameObject(plan.name) { layer = gameObject.layer };
			root.transform.SetParent(transform, false);
			root.transform.localPosition = plan.ToPlanet(Vector3.zero);
			root.transform.localRotation = plan.Rotation;
			ruin.Root = root;

			string[] slots = { "Structure", "Plants", "Stone" };
			int piece = 0;
			foreach (MeshArrays arrays in split.Result.meshes)
			{
				int slot = Mathf.Clamp(arrays.Material, 0, _materials.Length - 1);
				Mesh mesh = arrays.ToMesh($"{plan.name} {slots[slot]} {++piece}");
				GameObject go = new GameObject($"{slots[slot]} {piece}") { layer = gameObject.layer };
				go.transform.SetParent(root.transform, false);
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				go.AddComponent<MeshRenderer>().sharedMaterial = _materials[slot];
				ruin.Triangles += arrays.Triangles.Count / 3;
			}
			Mark("meshes");

			Transform colliders = new GameObject("Colliders") { layer = gameObject.layer }.transform;
			colliders.SetParent(root.transform, false);
			Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
			foreach (IColliderData data in split.Result.colliders)
			{
				if (ruin.Colliders > 0 && ruin.Colliders % CollidersPerFrame == 0)
				{
					Mark("colliders");
					yield return null;
					step.Restart();
					if (!root)
					{
						yield break;
					}
				}
				string group = GroupOf(data.Name);
				if (!groups.TryGetValue(group, out Transform holder))
				{
					holder = new GameObject(group) { layer = gameObject.layer }.transform;
					holder.SetParent(colliders, false);
					groups[group] = holder;
				}
				GameObject go = new GameObject(string.IsNullOrEmpty(data.Name) ? "Box" : data.Name) { layer = gameObject.layer };
				go.transform.SetParent(holder, false);
				data.Build(go);
				ruin.Colliders++;
			}
			Physics.SyncTransforms();
			Mark("colliders");

			ruin.Built = true;
			ruin.Report = $"{plan.name} ({plan.kind}, seed {plan.seed}): {ruin.Triangles / 1000f:F1}k triangles, {ruin.Colliders} box colliders; " +
			              $"graph {ruin.WorkerMs} ms on a worker; {total:F1} ms on the main thread over frames, worst {ruin.MainMs:F1} ms ({worstStep})";
			Debug.Log("Ruins: " + ruin.Report);
		}

		/// A collider's group from its name: "Pier 3" in Piers, "Arch 2 haunch 1" in Arches
		private static string GroupOf(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return "Other";
			}
			int cut = name.IndexOfAny("0123456789".ToCharArray());
			string head = (cut > 0 ? name.Substring(0, cut) : name).Trim();
			return head.EndsWith("s") ? head : head.EndsWith("ch") ? head + "es" : head + "s";
		}

		private void OnDestroy()
		{
			foreach (RuinTarget target in Targets)
			{
				NavTargets.Registered.Remove(target);
			}
			if (_exclusion != null)
			{
				WildScatter.Exclusions.Remove(_exclusion);
			}
			foreach (Ruin ruin in Live.Values)
			{
				ruin.Job?.Cancel();
				if (ruin.Root)
				{
					foreach (MeshFilter filter in ruin.Root.GetComponentsInChildren<MeshFilter>())
					{
						Destroy(filter.sharedMesh);
					}
					Destroy(ruin.Root);
				}
			}
			foreach (Material m in _owned)
			{
				Destroy(m);
			}
			if (Instance == this)
			{
				Instance = null;
			}
		}
	}

	/// One mesh's worth of a ruin's faces on one material, made off the main thread: fanned flat (a vertex per corner),
	/// the face's normal and colour on each, uv (1, 0) so the structure shader's glass stays dark (abandoned windows)
	public sealed class MeshArrays
	{
		/// The most vertices one mesh takes (16-bit indices)
		public const int MaxVertices = 60000;

		public int Material;
		public readonly List<Vector3> Vertices = new();
		public readonly List<Vector3> Normals = new();
		public readonly List<Color> Colours = new();
		public readonly List<int> Triangles = new();

		/// A mesh's faces split by material (and into MaxVertices pieces); with a level of detail given (0 near), only
		/// the faces of that level and those with none (a graph's Level of Detail node marks the rest)
		public static List<MeshArrays> Split(MeshData m, int level = -1)
		{
			List<MeshArrays> all = new List<MeshArrays>();
			if (m == null || m.FaceCount == 0)
			{
				return all;
			}
			int[] materials = m.FaceAttrs.Get("material")?.Ints();
			Color[] faceColour = m.FaceAttrs.Get("color")?.Colors();
			Color[] cornerColour = m.CornerAttrs.Get("color")?.Colors();
			Color[] pointColour = m.PointAttrs.Get("color")?.Colors();
			int[] levels = level >= 0 ? m.FaceAttrs.Get(Geometry.LevelAttribute)?.Ints() : null;
			Dictionary<int, MeshArrays> open = new Dictionary<int, MeshArrays>();
			for (int f = 0; f < m.FaceCount; f++)
			{
				int n = m.FaceSize[f];
				if (n < 3 || (levels != null && levels[f] != level))
				{
					continue;
				}
				int material = materials != null ? materials[f] : 0;
				if (!open.TryGetValue(material, out MeshArrays a) || a.Vertices.Count + n > MaxVertices)
				{
					a = new MeshArrays { Material = material };
					open[material] = a;
					all.Add(a);
				}
				Vector3 normal = m.FaceNormal(f);
				int start = a.Vertices.Count;
				for (int i = 0; i < n; i++)
				{
					int c = m.FaceStart[f] + i;
					int p = m.Corners[c];
					a.Vertices.Add(m.Positions[p]);
					a.Normals.Add(normal);
					a.Colours.Add(faceColour != null ? faceColour[f] : cornerColour != null ? cornerColour[c] : pointColour != null ? pointColour[p] : Color.white);
				}
				for (int i = 1; i + 1 < n; i++)
				{
					a.Triangles.Add(start);
					a.Triangles.Add(start + i);
					a.Triangles.Add(start + i + 1);
				}
			}

			return all;
		}

		/// The Unity mesh (main thread)
		public Mesh ToMesh(string name)
		{
			Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
			mesh.SetVertices(Vertices);
			mesh.SetNormals(Normals);
			mesh.SetColors(Colours);
			List<Vector2> uvs = new List<Vector2>(Vertices.Count);
			for (int k = 0; k < Vertices.Count; k++)
			{
				uvs.Add(new Vector2(1, 0));
			}
			mesh.SetUVs(0, uvs);
			mesh.SetTriangles(Triangles, 0);
			mesh.RecalculateBounds();
			return mesh;
		}
	}

	/// A ruin as a navigation target: the HUD can lock it, the autopilot holds over it, and the pilot lands nearby
	public class RuinTarget : NavTarget
	{
		/// How high over the ruin's mark the autopilot holds (m)
		public const float HoldHeight = 120;

		private readonly PlannedRuin _plan;
		private readonly CelestialBody _body;

		public RuinTarget(PlannedRuin plan, CelestialBody body)
		{
			_plan = plan;
			_body = body;
		}

		public PlannedRuin Plan => _plan;
		public override NavTargetKind Kind => NavTargetKind.Pad;
		public override string Name => _plan.name;
		public override bool Exists => _body;
		public override float Radius => 30;
		public override CelestialBody Body => _body;
		public override float ClearanceRadius => 120;
		public override string HoldMessage => $"Holding over {Name} - land nearby by hand";

		private Vector3 Local => _plan.ToPlanet(_plan.mark);

		public override Vector3 Position
		{
			get
			{
				IRotatingFrame frame = RotatingFrame.Of(_body);
				return frame != null ? frame.ToWorld(Local) : _body.transform.TransformPoint(Local);
			}
		}

		public override Vector3 MarkerPosition => _body.transform.TransformPoint(Local);

		public override Vector3 VelocityAt(Vector3 point) => _body.VelocityAt(point);

		public override bool TryGetHold(out Vector3 point, out Vector3 velocity, out Vector3 acceleration, out Vector3 up)
		{
			IRotatingFrame frame = _body ? RotatingFrame.Of(_body) : null;
			if (frame == null)
			{
				point = velocity = acceleration = up = Vector3.zero;
				return false;
			}

			up = frame.PhysicsRotation * _plan.Up;
			point = frame.ToWorld(Local + _plan.Up * HoldHeight);
			velocity = frame.VelocityAt(point);
			Vector3 omega = frame.AngularVelocity;
			acceleration = NBodySimulation.CalculateAcceleration(_body.Position, _body) + Vector3.Cross(omega, Vector3.Cross(omega, point - _body.Position));
			return true;
		}
	}
}
