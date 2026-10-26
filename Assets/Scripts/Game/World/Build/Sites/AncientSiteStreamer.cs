using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using GeometryNodes;
using Heliopause.GeometryNodes;
using HumbleAbode;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace World
{
	/// Humble Abode's ancient sites from the world plan (WorldPlan.ancients), each built from its kit graph where the
	/// plan puts it, on the planet's ground read there, as the camera comes near and dropped far off. The same way as
	/// the older RuinStreamer: the graph runs on a worker (GraphJob) with the ground as its context, and the meshes
	/// and box colliders are made on the main thread over frames. A rough first pass: the sites stand on the planet's
	/// own ground, unlevelled.
	public class AncientSiteStreamer : MonoBehaviour
	{
		// (Majeric, 2026-10-25: the old world cleared off Humble Abode while the world layout's building layers are made;
		// set true to have it back)
		public static bool Enabled = false;
		public static AncientSiteStreamer Instance { get; private set; }

		/// Built within this distance of the camera (m), dropped past DropReach
		public const float Reach = 3000, DropReach = 3600;

		private const int CollidersPerFrame = 40;
		private const string RuinGraphs = "HumbleAbode/Ruins/";

		/// What each kit piece needs: the box of ground it is handed (frame x and z, metres) and the grid step, how far
		/// the wild keeps off, and its graph's own numbers
		private struct Kind
		{
			public Vector4 Box;
			public float Step, Clear;
			public string[] Keys;
			public float[] Values;
		}

		private static readonly Dictionary<string, Kind> Kinds = new()
		{
			["Viaduct"] = new Kind { Box = new Vector4(-175, 175, -45, 45), Step = 4, Clear = 150, Keys = new[] { "Length", "Span", "Width", "Fallen" }, Values = new[] { 280f, 18, 7, 2 } },
			["Sea Lighthouse"] = new Kind { Box = new Vector4(-60, 60, -60, 60), Step = 3, Clear = 45, Keys = new[] { "Height", "Base Radius", "Top Radius" }, Values = new[] { 28f, 4.6f, 3.3f } },
			["Launch Gantry"] = new Kind { Box = new Vector4(-60, 260, -60, 60), Step = 4, Clear = 160, Keys = new[] { "Height", "Pad Size", "Crawlerway" }, Values = new[] { 80f, 56, 200 } },
			["Hill Castle"] = new Kind { Box = new Vector4(-130, 130, -130, 130), Step = 4, Clear = 90, Keys = new[] { "Radius", "Wall Height", "Keep Height" }, Values = new[] { 30f, 8, 22 } },
			["Step Pyramid"] = new Kind { Box = new Vector4(-100, 100, -100, 100), Step = 4, Clear = 80, Keys = new[] { "Height", "Base", "Tiers" }, Values = new[] { 36f, 72, 9 } },
			["Mountain Temple"] = new Kind { Box = new Vector4(-60, 60, -100, 100), Step = 4, Clear = 80, Keys = new string[0], Values = new float[0] },
			["Arcology Frame"] = new Kind { Box = new Vector4(-130, 130, -130, 130), Step = 5, Clear = 120, Keys = new[] { "Radius", "Rise", "Ribs" }, Values = new[] { 110f, 62, 20 } },
			["Ruin Site"] = new Kind { Box = new Vector4(-80, 80, -80, 80), Step = 4, Clear = 60, Keys = new[] { "Size" }, Values = new[] { 60f } },
			["Colonnade"] = new Kind { Box = new Vector4(-60, 60, -60, 60), Step = 4, Clear = 45, Keys = new[] { "Count" }, Values = new[] { 6f } },
		};

		/// One site in the world: its plan, its object and what its build cost
		public class Site
		{
			public PlanAncient Plan;
			public GameObject Root;
			public GraphJob Job;
			public bool Built, Failed;
			public int Triangles, Colliders;
			public long WorkerMs;
			public float MainMs;
			public string Report = "";
		}

		public readonly Dictionary<string, Site> Live = new();
		public bool Ready { get; private set; }
		public WorldPlan Plan { get; private set; }

		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private Material[] _materials;
		private Material _structure;
		private Transform _group;
		private readonly HashSet<string> _requested = new();
		private System.Func<Vector3, bool> _exclusion;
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
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<AncientSiteStreamer>())
				{
					GameObject go = new GameObject("Ancient Sites");
					go.AddComponent<AncientSiteStreamer>()._body = body;
				}
			}
		}

		/// Build a site now whatever the camera's distance (tests, renders), by its name; its Site once started, or null
		public Site Request(string siteName)
		{
			_requested.Add(siteName);
			_nextCheck = 0;
			return Live.TryGetValue(siteName, out Site site) ? site : null;
		}

		private void Start()
		{
			Instance = this;
			transform.SetParent(_body.transform, false);
			gameObject.layer = _body.gameObject.layer;
			_generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
			_structure = new Material(Shader.Find("HumbleAbode/Structure")) { name = "Ancient Site Structure" };
			Material stone = Resources.Load<Material>(RuinGraphs + "Ruin Stone");
			Material plants = Resources.Load<Material>(RuinGraphs + "Ruin Plants");
			_materials = new[] { _structure, plants ? plants : _structure, stone ? stone : _structure };
		}

		private void Update()
		{
			if (!Ready)
			{
				// The plan is the settlements' streamer's, read once for the whole world
				if (WorldStreamer.Instance && WorldStreamer.Instance.Ready)
				{
					Plan = WorldStreamer.Instance.Plan;
					Ready = true;
					AddExclusion();
					Debug.Log($"Ancient sites: {Plan.ancients.Length} in the plan");
				}

				return;
			}

			if (!_generator || !_generator.NearMesh || Time.unscaledTime < _nextCheck)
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
			foreach ((string siteName, Site site) in Live)
			{
				if (!_requested.Contains(siteName) && (site.Built || site.Failed) && Distance(site.Plan, camLocal) > DropReach)
				{
					drop.Add(siteName);
				}
			}

			foreach (string siteName in drop)
			{
				Destroy(Live[siteName].Root);
				Live.Remove(siteName);
			}

			foreach (Site site in Live.Values)
			{
				if (!site.Built && !site.Failed)
				{
					return;
				}
			}

			PlanAncient best = null;
			float bestDistance = float.MaxValue;
			foreach (PlanAncient plan in Plan.ancients)
			{
				if (Live.ContainsKey(plan.name))
				{
					continue;
				}

				float d = _requested.Contains(plan.name) ? 0 : Distance(plan, camLocal);
				if (d < Reach && d < bestDistance)
				{
					best = plan;
					bestDistance = d;
				}
			}

			if (best != null)
			{
				Site site = new Site { Plan = best };
				Live[best.name] = site;
				StartCoroutine(Build(site));
			}
		}

		private float Distance(PlanAncient plan, Vector3 camLocal) => (camLocal - new Vector3(plan.x, plan.y, plan.z).normalized * _body.radius).magnitude;

		/// The wild keeps off every site's ground
		private void AddExclusion()
		{
			List<(Vector3 direction, float cos)> clears = new List<(Vector3, float)>();
			foreach (PlanAncient plan in Plan.ancients)
			{
				float clear = Kinds.TryGetValue(plan.kit, out Kind kind) ? kind.Clear : 50;
				clears.Add((new Vector3(plan.x, plan.y, plan.z).normalized, Mathf.Cos(clear / _body.radius)));
			}

			_exclusion = point =>
			{
				Vector3 d = point.normalized;
				foreach ((Vector3 direction, float cos) in clears)
				{
					if (Vector3.Dot(d, direction) > cos)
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
		}

		private static GeometryGraph FindGraph(string kit)
		{
			GeometryGraph graph = Resources.Load<GeometryGraph>(RuinGraphs + kit);
			return graph ? graph : WorldGraphs.Find(kit);
		}

		/// Reads the ground, runs the graph on a worker, and makes the pieces
		private IEnumerator Build(Site site)
		{
			PlanAncient plan = site.Plan;
			if (!Kinds.TryGetValue(plan.kit, out Kind kind))
			{
				Fail(site, "no ground box for " + plan.kit);
				yield break;
			}

			GeometryGraph graph = FindGraph(plan.kit);
			if (!graph)
			{
				Fail(site, "no graph for " + plan.kit);
				yield break;
			}

			CelestialBodyShape shape = _generator.body.shape;
			float radius = _body.radius;
			Vector3 up = new Vector3(plan.x, plan.y, plan.z).normalized;
			float centreHeight = GroundEdits.Sample(shape, radius, new[] { up })[0];
			float level = radius + centreHeight;
			float yaw = (int)(PlanRandom.Hash(plan.id, 77) % 360);
			float deckLevel = 0;

			// A viaduct goes across its valley: the turn with the highest ends over the middle
			if (plan.kit == "Viaduct")
			{
				float bestScore = float.MinValue;
				for (int k = 0; k < 8; k++)
				{
					float trial = k * 22.5f;
					Vector3 x = SiteMap.EastAt(up, trial);
					Vector3[] probes = { up, Probe(up, x, level, 140), Probe(up, x, level, -140) };
					float[] h = GroundEdits.Sample(shape, radius, probes);
					float score = (h[1] + h[2]) / 2 - h[0];
					if (score > bestScore)
					{
						bestScore = score;
						yaw = trial;
						deckLevel = Mathf.Max(8f, (h[1] + h[2]) / 2 - centreHeight - 2.5f);
					}
				}
			}

			Vector3 east = SiteMap.EastAt(up, yaw);
			Vector3 zAxis = Vector3.Cross(east, up);

			// The ground under the site as a mesh in its frame (x east, y up from the level, z across)
			int nx = Mathf.RoundToInt((kind.Box.y - kind.Box.x) / kind.Step) + 1, nz = Mathf.RoundToInt((kind.Box.w - kind.Box.z) / kind.Step) + 1;
			Vector3[] directions = new Vector3[nx * nz];
			for (int j = 0; j < nz; j++)
			{
				for (int i = 0; i < nx; i++)
				{
					Vector3 at = up * level + east * (kind.Box.x + i * kind.Step) + zAxis * (kind.Box.z + j * kind.Step);
					directions[j * nx + i] = at.normalized;
				}
			}

			float[] heights = GroundEdits.Sample(shape, radius, directions);
			MeshData ground = new MeshData();
			for (int k = 0; k < directions.Length; k++)
			{
				Vector3 p = directions[k] * (radius + heights[k]);
				ground.AddPoint(new Vector3(Vector3.Dot(p, east), Vector3.Dot(p, up) - level, Vector3.Dot(p, zAxis)));
			}

			for (int j = 0; j + 1 < nz; j++)
			{
				for (int i = 0; i + 1 < nx; i++)
				{
					int a = j * nx + i;
					ground.AddFace(a, a + nx, a + nx + 1, a + 1);
				}
			}

			Dictionary<string, object> parameters = new Dictionary<string, object>
			{
				["Ground"] = new Geometry { Mesh = ground }, ["Seed"] = plan.id * 7919 + 13, ["Planet Radius"] = level, ["Yaw"] = yaw * Mathf.Deg2Rad,
			};
			for (int k = 0; k < kind.Keys.Length; k++)
			{
				parameters[kind.Keys[k]] = kind.Values[k];
			}

			if (plan.kit == "Viaduct")
			{
				parameters["Deck Level"] = deckLevel;
			}

			if (plan.kit == "Mountain Temple")
			{
				parameters["Snow"] = centreHeight > 120 ? 1f : 0f;
			}

			Quaternion rotation = Quaternion.LookRotation(zAxis, up);
			Vector3 position = up * level;
			Stopwatch work = Stopwatch.StartNew();
			site.Job = GraphJob.Start(graph, parameters, Matrix4x4.identity, null, true, job =>
			{
				site.WorkerMs = work.ElapsedMilliseconds;
				if (Live.TryGetValue(plan.name, out Site current) && current == site)
				{
					StartCoroutine(Make(site, job.Result, position, rotation));
				}
			}, GraphContext.With(null, FoundationNode.GroundContext, new Geometry { Mesh = ground }));
		}

		private static Vector3 Probe(Vector3 up, Vector3 x, float level, float along) => (up * level + x * along).normalized;

		private static void Fail(Site site, string why)
		{
			site.Failed = true;
			site.Report = $"{site.Plan.name}: {why}";
			Debug.LogWarning("Ancient sites: " + site.Report);
		}

		private IEnumerator Make(Site site, GraphResult result, Vector3 position, Quaternion rotation)
		{
			Stopwatch step = Stopwatch.StartNew();
			PlanAncient plan = site.Plan;
			if (result == null || !result.Ok)
			{
				Fail(site, "the graph failed: " + (result == null ? "no result" : string.Join("; ", result.Errors)));
				yield break;
			}

			float total = 0;

			void Mark()
			{
				float ms = (float)step.Elapsed.TotalMilliseconds;
				total += ms;
				site.MainMs = Mathf.Max(site.MainMs, ms);
				step.Restart();
			}

			System.Threading.Tasks.Task<(List<MeshArrays> meshes, List<IColliderData> colliders)> split = System.Threading.Tasks.Task.Run(() =>
			{
				Geometry realised = RealizeInstancesNode.Realize(result.Geometry, 0);
				return (MeshArrays.Split(realised.Mesh), new List<IColliderData>(realised.Colliders));
			});
			Mark();
			while (!split.IsCompleted)
			{
				yield return null;
			}

			step.Restart();
			if (split.IsFaulted)
			{
				Fail(site, "its meshes failed: " + split.Exception);
				yield break;
			}

			if (!_group)
			{
				_group = new GameObject("Sites") { layer = gameObject.layer }.transform;
				_group.SetParent(transform, false);
			}

			GameObject root = new GameObject(plan.name) { layer = gameObject.layer };
			root.transform.SetParent(_group, false);
			root.transform.localPosition = position;
			root.transform.localRotation = rotation;
			site.Root = root;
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
				site.Triangles += arrays.Triangles.Count / 3;
			}

			Mark();
			Transform colliders = new GameObject("Colliders") { layer = gameObject.layer }.transform;
			colliders.SetParent(root.transform, false);
			Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
			foreach (IColliderData data in split.Result.colliders)
			{
				if (site.Colliders > 0 && site.Colliders % CollidersPerFrame == 0)
				{
					Mark();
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
				site.Colliders++;
			}

			Physics.SyncTransforms();
			Mark();
			site.Built = true;
			site.Report = $"{plan.name} ({plan.kit}): {site.Triangles / 1000f:F1}k triangles, {site.Colliders} box colliders; graph {site.WorkerMs} ms on a worker; " +
			              $"{total:F1} ms on the main thread, worst {site.MainMs:F1} ms";
			Debug.Log("Ancient sites: " + site.Report);
		}

		private static string GroupOf(string colliderName)
		{
			if (string.IsNullOrEmpty(colliderName))
			{
				return "Other";
			}

			int cut = colliderName.IndexOfAny("0123456789".ToCharArray());
			string head = (cut > 0 ? colliderName.Substring(0, cut) : colliderName).Trim();
			return head.EndsWith("s") ? head : head.EndsWith("ch") ? head + "es" : head + "s";
		}

		private void OnDestroy()
		{
			if (_exclusion != null)
			{
				WildScatter.Exclusions.Remove(_exclusion);
			}

			foreach (Site site in Live.Values)
			{
				site.Job?.Cancel();
				if (site.Root)
				{
					foreach (MeshFilter filter in site.Root.GetComponentsInChildren<MeshFilter>())
					{
						Destroy(filter.sharedMesh);
					}

					Destroy(site.Root);
				}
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
