using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using FairWeather;
using HumbleAbode;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace World
{
	/// Humble Abode's countryside from the world plan: every farm, industry, wood and wild cell outside the settlements,
	/// filled as the camera comes near (CountrysideRecipes) and drawn with GPU instancing, matrices in the planet's own
	/// frame carried into the world by one matrix (as the wild is), so the turning planet and the floating origin cost
	/// nothing. Each cell's ground is read on a grid of raycasts against the planet's collider over a few frames; crop
	/// plants and tufts are made only for the cells round the camera. Far off, trees are drawn as cones and blobs and
	/// everything else as boxes; past the reach, nothing. Where the plan claims ground, the old wild scatter keeps off
	/// (ClearOldWild).
	public class CountrysideStreamer : MonoBehaviour
	{
		// (Majeric, 2026-10-25: the old world cleared off Humble Abode while the world layout's building layers are made;
		// set true to have it back)
		public static bool Enabled = false;

		/// Keep the old wild scatter off every cell the countryside builds
		public static bool ClearOldWild = true;

		/// Keep off the plan's rivers and lakes, and stand on the fine ground patches put in for them (off: as first
		/// built, for before and after renders)
		public static bool KeepOffWater = true, GroundOnPatches = true;

		public static CountrysideStreamer Instance { get; private set; }

		/// Cells are filled within this distance of the focus (m), dropped past DropReach; crop plants within DetailReach
		public const float FillReach = 1700, DropReach = 2100, DetailReach = 130, DetailDrop = 180;

		/// Nothing is drawn with the camera higher than this above the sea (m)
		public const float MaxCameraHeight = 3200;

		/// Main-thread time spent filling cells a frame (ms)
		public const float BudgetMs = 2.5f;

		/// Where to fill round instead of the main camera (renders from elsewhere); in the planet's frame
		public static Vector3? Focus;

		private const string PlanResource = "World/HumbleAbodePlan";
		private const int Batch = 1023;
		private static readonly int HabitatToWorldId = Shader.PropertyToID("_HabitatToWorld");

		public WorldPlan Plan { get; private set; }
		public CountrysideLibrary Library { get; private set; }
		public bool Ready { get; private set; }

		/// What the main camera was given last frame
		public int DrawCalls { get; private set; }
		public int DrawnInstances { get; private set; }
		public long DrawnTriangles { get; private set; }

		/// The same for the last camera of any kind (a review render's)
		public string LastCamera { get; private set; } = "";

		private int _calls, _instances;
		private long _triangles;
		public int LiveCells => _live.Count;

		/// The cells built now
		public IEnumerable<CountrysideCell> Live => _live.Values;
		public float WorstFillMs { get; private set; }
		public string WorstFillStep { get; private set; } = "";
		public float WorstPumpMs { get; private set; }
		public int CellsFilled { get; private set; }

		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private float _sea;
		private Task<WorldPlan> _loading;
		private readonly List<int> _candidates = new();
		private readonly Dictionary<int, CountrysideCell> _live = new();
		private readonly List<(int cell, float distance)> _queue = new();
		private IEnumerator<bool> _filling;
		private int _fillingCell = -1;
		private float _nextCheck;
		private readonly Stopwatch _clock = new();
		private CountrysideRecipes.Context _ctx;
		private System.Func<Vector3, bool> _exclusion;
		private readonly Dictionary<Vector3Int, List<int>> _buckets = new();
		private const float BucketSize = 300;

		/// The plan's water as directions: lakes (centre, radius with its bank) and rivers' stretches (with half-width
		/// and bank), the half-widths as the water streamer cuts them at their widest
		private readonly List<(Vector3 centre, float radius)> _lakes = new();
		private readonly List<(Vector3 a, Vector3 b, float radius)> _rivers = new();
		private const float LakeBank = 8, RiverBank = 22;

		/// The ground's colliders under the generator (patches of fine ground come and go): by id, their bounds in the
		/// planet's frame, so the cells under one are filled again when it arrives or leaves
		private readonly Dictionary<int, Bounds> _grounds = new();
		private readonly RaycastHit[] _hits = new RaycastHit[32];

		/// Cells whose pieces were moved onto new ground in place (a patch arrived or left under them), and how many
		/// pieces moved
		public int Refilled { get; private set; }
		public int Reseated { get; private set; }

		/// Cells built and drawn whose contents must be made again (the railway arrived, a switch changed): the old
		/// contents keep drawing until the new are ready, then swap, so nothing goes missing in between
		private readonly HashSet<int> _stale = new();

		/// Cells waiting to have their pieces re-seated, with the box (planet frame) where the ground changed
		private readonly Dictionary<int, Bounds> _reseats = new();

		/// Recent changes of ground (box, frame), so a cell whose fill was under way when one came is re-seated after
		private readonly List<(Bounds box, int frame)> _changes = new();
		private int _fillStarted;

		/// How long a new cell, or a cell's crop plants, take to grow in (s)
		public const float FadeTime = 0.6f;

		/// Every cell load, drop, swap and re-seat, for fly-through checks (CountrysideViews.Events)
		public readonly List<string> EventLog = new();
		public readonly Dictionary<int, int> Loads = new(), Drops = new();
		public int Swaps { get; private set; }
		private const int MostEvents = 20000;

		private bool _railReady;
		private System.Reflection.PropertyInfo _railInstance, _railReadyProperty;

		private MaterialPropertyBlock _block;
		private readonly Plane[] _planes = new Plane[6];
		private List<Matrix4x4>[] _near, _far, _shadow;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}

			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<CountrysideStreamer>())
				{
					GameObject go = new GameObject("Countryside");
					go.AddComponent<CountrysideStreamer>()._body = body;
				}
			}
		}

		private void Start()
		{
			Instance = this;
			transform.SetParent(_body.transform, false);
			gameObject.layer = _body.gameObject.layer;
			_generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
			if (WorldStreamer.Instance == null)
			{
				TextAsset text = Resources.Load<TextAsset>(PlanResource);
				if (!text)
				{
					Debug.LogWarning($"Countryside: no plan at Resources/{PlanResource}");
					enabled = false;
					return;
				}

				string json = text.text;
				Resources.UnloadAsset(text);
				_loading = Task.Run(() => JsonUtility.FromJson<WorldPlan>(json));
			}
		}

		private void OnEnable()
		{
			Camera.onPreCull -= Draw;
			Camera.onPreCull += Draw;
		}

		private void OnDisable()
		{
			Camera.onPreCull -= Draw;
		}

		/// The plan (the world streamer's if it has read one), the prototypes and the planet's collider, once
		private bool Prepare()
		{
			if (Ready)
			{
				return true;
			}

			if (Plan == null)
			{
				if (WorldStreamer.Instance && WorldStreamer.Instance.Plan != null)
				{
					Plan = WorldStreamer.Instance.Plan;
				}
				else if (_loading != null && _loading.IsCompleted)
				{
					Plan = _loading.IsFaulted ? null : _loading.Result;
					_loading = null;
				}

				if (Plan == null)
				{
					return false;
				}
			}

			if (!_generator || !_generator.TerrainReady)
			{
				return false;
			}

			FairWeatherInstances fw = FindAnyObjectByType<FairWeatherInstances>();
			InstancePrototypes prototypes = WildScatter.Instance && WildScatter.Instance.prototypes ? WildScatter.Instance.prototypes : fw ? fw.prototypes : null;
			if (!prototypes)
			{
				return false;
			}

			_sea = _generator.GetOceanRadius();
			if (_sea <= 0)
			{
				_sea = _body.radius;
			}

			Library = new CountrysideLibrary(prototypes);
			CountrysideCell.Probe = direction => GroundOnPatches ? GroundRadius(direction) : 0;
			_ctx = new CountrysideRecipes.Context { Library = Library, Plan = Plan, Sea = _sea, Woods = CountrysideRecipes.ChooseWoods(Plan) };
			foreach (PlanCell c in Plan.cells)
			{
				if (c.Dry && CountrysideRecipes.Builds((Use)c.use))
				{
					_candidates.Add(c.id);
				}

				Vector3Int key = Bucket(new Vector3(c.x, c.y, c.z).normalized * Plan.radius);
				if (!_buckets.TryGetValue(key, out List<int> list))
				{
					_buckets[key] = list = new List<int>();
				}

				list.Add(c.id);
			}

			foreach (PlanLake l in Plan.lakes)
			{
				_lakes.Add((new Vector3(l.x, l.y, l.z).normalized, Mathf.Max(14f, Mathf.Sqrt(l.area / Mathf.PI)) + LakeBank));
			}

			foreach (PlanRiver r in Plan.rivers)
			{
				if (r.points == null || r.points.Length < 6)
				{
					continue;
				}

				float half = Mathf.Clamp(2f + 2.5f * Mathf.Sqrt(Mathf.Max(0, r.flow)), 2.5f, 12f) + RiverBank;
				for (int k = 0; k + 5 < r.points.Length; k += 3)
				{
					_rivers.Add((new Vector3(r.points[k], r.points[k + 1], r.points[k + 2]).normalized,
						new Vector3(r.points[k + 3], r.points[k + 4], r.points[k + 5]).normalized, half));
				}
			}

			if (ClearOldWild)
			{
				_exclusion = point => Claimed(point);
				WildScatter.Exclusions.Add(_exclusion);
				if (WildScatter.Instance)
				{
					WildScatter.Instance.Refresh();
				}
			}

			Ready = true;
			Debug.Log($"Countryside: {_candidates.Count} cells to build from the plan");
			return true;
		}

		private static Vector3Int Bucket(Vector3 p) => new(Mathf.FloorToInt(p.x / BucketSize), Mathf.FloorToInt(p.y / BucketSize), Mathf.FloorToInt(p.z / BucketSize));

		/// The plan cell a point (planet frame) lies in: the nearest site
		public int CellAt(Vector3 point)
		{
			Vector3 d = point.normalized;
			Vector3Int b = Bucket(d * Plan.radius);
			int best = -1;
			float bestDot = -2;
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (!_buckets.TryGetValue(new Vector3Int(b.x + x, b.y + y, b.z + z), out List<int> list))
						{
							continue;
						}

						foreach (int id in list)
						{
							PlanCell c = Plan.cells[id];
							float dot = d.x * c.x + d.y * c.y + d.z * c.z;
							if (dot > bestDot)
							{
								bestDot = dot;
								best = id;
							}
						}
					}
				}
			}

			return best;
		}

		/// Whether the countryside builds the ground at a point (the old wild keeps off it)
		public bool Claimed(Vector3 point)
		{
			int id = CellAt(point);
			return id >= 0 && CountrysideRecipes.Builds((Use)Plan.cells[id].use);
		}

		private void Update()
		{
			if (!Prepare())
			{
				return;
			}

			Stopwatch pump = Stopwatch.StartNew();
			Library.Pump();
			WorstPumpMs = Mathf.Max(WorstPumpMs, (float)pump.Elapsed.TotalMilliseconds);
			Camera cam = Camera.main;
			Vector3 focus = Focus ?? (cam ? _body.transform.InverseTransformPoint(cam.transform.position) : Vector3.zero);
			if (focus == Vector3.zero)
			{
				return;
			}

			if (Time.unscaledTime >= _nextCheck)
			{
				_nextCheck = Time.unscaledTime + 0.5f;
				WatchGround();
				WatchRail();
				Choose(focus);
			}

			_clock.Restart();
			while (_clock.Elapsed.TotalMilliseconds < BudgetMs)
			{
				if (_filling == null)
				{
					if (!NextDetail(focus) && !NextReseat() && !NextFill())
					{
						break;
					}

					continue;
				}

				Stopwatch one = Stopwatch.StartNew();
				bool more = _filling.MoveNext() && _filling.Current;
				float ms = (float)one.Elapsed.TotalMilliseconds;
				if (ms > WorstFillMs)
				{
					WorstFillMs = ms;
					WorstFillStep = _fillingCell >= 0 ? $"{(more ? "ground of" : "contents of")} {Plan.useNames[Plan.cells[_fillingCell].use]} cell {_fillingCell}" : "crop plants or re-seating";
				}
				if (!more)
				{
					_filling = null;
					_fillingCell = -1;
				}
			}
		}

		/// Patches of fine ground (a lake's basin, a river's channel, a site's terrace) arrive and leave as their
		/// streamers move: the cells under one that came or went are filled again on the ground as it is now
		private void WatchGround()
		{
			HashSet<int> seen = new HashSet<int>();
			List<Bounds> changed = new List<Bounds>();
			foreach (MeshCollider c in _generator.GetComponentsInChildren<MeshCollider>())
			{
				int id = c.GetInstanceID();
				seen.Add(id);
				if (_grounds.ContainsKey(id))
				{
					continue;
				}

				Bounds b = TransformBounds(PhysicsToWorld().inverse, c.bounds);
				_grounds[id] = b;
				// The planet's own tiles (a good part of the planet across) aren't patches
				if (b.size.magnitude < Plan.radius * 0.5f)
				{
					changed.Add(b);
				}
			}

			List<int> gone = new List<int>();
			foreach ((int id, Bounds b) in _grounds)
			{
				if (!seen.Contains(id))
				{
					gone.Add(id);
					if (b.size.magnitude < Plan.radius * 0.5f)
					{
						changed.Add(b);
					}
				}
			}

			foreach (int id in gone)
			{
				_grounds.Remove(id);
			}

			if (changed.Count == 0)
			{
				return;
			}

			// Never clear a cell for new ground: the pieces under the changed box move up or down in place
			foreach (Bounds b in changed)
			{
				Bounds grown = b;
				grown.Expand(20);
				_changes.Add((grown, Time.frameCount));
				foreach ((int id, CountrysideCell cell) in _live)
				{
					if (grown.Intersects(cell.Bounds))
					{
						Reseat(id, grown);
					}
				}
			}

			_changes.RemoveAll(c => Time.frameCount - c.frame > 3000);
		}

		private void Reseat(int id, Bounds box)
		{
			if (_reseats.TryGetValue(id, out Bounds had))
			{
				had.Encapsulate(box);
				box = had;
			}

			_reseats[id] = box;
		}

		/// The next cell waiting to be re-seated
		private bool NextReseat()
		{
			if (_reseats.Count == 0)
			{
				return false;
			}

			int id = -1;
			Bounds box = default;
			foreach ((int key, Bounds value) in _reseats)
			{
				id = key;
				box = value;
				break;
			}

			_reseats.Remove(id);
			if (_live.TryGetValue(id, out CountrysideCell cell))
			{
				_filling = Reseating(cell, box);
			}

			return true;
		}

		private IEnumerator<bool> Reseating(CountrysideCell cell, Bounds box)
		{
			List<int> rays = cell.RaysIn(box);
			for (int i = 0; i < rays.Count; i++)
			{
				cell.SetGround(rays[i], GroundRadius(cell.RayDirection(rays[i])));
				if (i % 24 == 23)
				{
					yield return true;
				}
			}

			int moved = cell.Reseat(box);
			Refilled++;
			Reseated += moved;
			Log(cell.Plan.id, $"reseat ({moved} pieces moved, {rays.Count} ground points read)");
			yield return false;
		}

		/// The ground under a direction: the nearest hit on anything the generator holds (the planet's tiles and the
		/// fine patches that stand in for them inside their holes), never a tree or a building
		/// A patch is the ground inside its hole: where one is hit, it has the last word over the planet's tile (whose
		/// hole may not be cut yet, or is being put back)
		private float GroundRadius(Vector3 direction)
		{
			Matrix4x4 toWorld = PhysicsToWorld();
			Vector3 top = direction * (_sea * 1.15f);
			Ray ray = new Ray(toWorld.MultiplyPoint3x4(top), toWorld.MultiplyVector(-direction).normalized);
			int n = GroundOnPatches ? Physics.RaycastNonAlloc(ray, _hits, _sea * 0.4f, ~0, QueryTriggerInteraction.Ignore) : 0;
			float best = float.MaxValue, bestPatch = float.MaxValue;
			Vector3 point = Vector3.zero, patchPoint = Vector3.zero;
			Transform generator = _generator.transform;
			float patchSize = Plan.radius * 0.5f;
			for (int k = 0; k < n; k++)
			{
				Collider c = _hits[k].collider;
				if (!c.transform.IsChildOf(generator))
				{
					continue;
				}

				if (_hits[k].distance < best)
				{
					best = _hits[k].distance;
					point = _hits[k].point;
				}

				if (_hits[k].distance < bestPatch && c.bounds.size.sqrMagnitude < patchSize * patchSize)
				{
					bestPatch = _hits[k].distance;
					patchPoint = _hits[k].point;
				}
			}

			if (bestPatch < float.MaxValue)
			{
				point = patchPoint;
			}
			else if (best >= float.MaxValue)
			{
				if (!_generator.RaycastTerrain(ray, out RaycastHit hit, _sea * 0.4f))
				{
					return 0;
				}

				point = hit.point;
			}

			return toWorld.inverse.MultiplyPoint3x4(point).magnitude;
		}

		/// The planet as physics has it. Its rigidbody is interpolated, so the transform drawn this frame stands up to a
		/// few metres from where its colliders are: ground read by a raycast is taken into the planet's frame with this
		/// pose, never the transform's, or pieces stand that far above or below it
		private Matrix4x4 PhysicsToWorld()
		{
			return PlanetPose.LocalToPhysics(_body);
		}

		/// The plan's rivers and lakes near a cell, onto its plane
		private void AddWater(CountrysideCell cell)
		{
			if (!KeepOffWater)
			{
				return;
			}

			float near = Mathf.Cos((cell.Reach + 400) / Plan.radius);
			foreach ((Vector3 centre, float radius) in _lakes)
			{
				if (Vector3.Dot(centre, cell.O) > near)
				{
					Vector2 c = cell.ToPlane(centre);
					cell.Water.Add((c, c, radius));
				}
			}

			foreach ((Vector3 a, Vector3 b, float radius) in _rivers)
			{
				if (Vector3.Dot(a, cell.O) > near || Vector3.Dot(b, cell.O) > near)
				{
					cell.Water.Add((cell.ToPlane(a), cell.ToPlane(b), radius));
				}
			}
		}

		/// The railway's corridor joins the keep-clear mask once the rail network is ready (World.RailNetwork, found by
		/// name so the countryside builds without it); every cell filled before then is filled again
		private void WatchRail()
		{
			if (_railReady)
			{
				return;
			}

			if (_railInstance == null)
			{
				System.Type type = typeof(CountrysideStreamer).Assembly.GetType("World.RailNetwork");
				System.Reflection.MethodInfo corridor = type?.GetMethod("Corridor", new[] { typeof(Vector3), typeof(float) });
				_railInstance = type?.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
				_railReadyProperty = type?.GetProperty("Ready");
				if (corridor == null || _railInstance == null || _railReadyProperty == null)
				{
					_railReady = true;
					return;
				}

				CountrysideCell.Rail = (System.Func<Vector3, float, bool>)System.Delegate.CreateDelegate(typeof(System.Func<Vector3, float, bool>), corridor);
			}

			object network = _railInstance.GetValue(null);
			if (network is Object unityObject ? unityObject : network != null)
			{
				if ((bool)_railReadyProperty.GetValue(network))
				{
					_railReady = true;
					RefillAll();
				}
			}
		}

		/// Make every filled cell again (the railway arrived, a switch changed); each keeps drawing until its new
		/// contents are ready
		public void RefillAll()
		{
			foreach (int id in _live.Keys)
			{
				_stale.Add(id);
			}

			_nextCheck = 0;
		}

		private void Log(int cell, string what)
		{
			if (EventLog.Count >= MostEvents)
			{
				return;
			}

			Camera cam = Camera.main;
			Vector3 focus = Focus ?? (cam ? _body.transform.InverseTransformPoint(cam.transform.position) : Vector3.zero);
			PlanCell c = Plan.cells[cell];
			float distance = Mathf.Acos(Mathf.Clamp(Vector3.Dot(focus.normalized, new Vector3(c.x, c.y, c.z).normalized), -1, 1)) * Plan.radius;
			EventLog.Add($"{Time.unscaledTime:F1} s, frame {Time.frameCount}: cell {cell} {what} at {distance:F0} m, camera {focus.magnitude - _sea:F0} m up");
		}

		/// Forget the events so far (before a fly-through)
		public void ClearEvents()
		{
			EventLog.Clear();
			Loads.Clear();
			Drops.Clear();
			Swaps = 0;
		}

		/// Which cells are wanted: the near ones queued nearest first, the far ones dropped
		private void Choose(Vector3 focus)
		{
			Vector3 d = focus.normalized;
			float height = focus.magnitude - _sea;
			float reach = height > MaxCameraHeight ? 0 : FillReach;
			float cosFill = Mathf.Cos(reach / Plan.radius), cosDrop = Mathf.Cos(DropReach / Plan.radius);
			_queue.Clear();
			foreach (int id in _candidates)
			{
				PlanCell c = Plan.cells[id];
				float dot = d.x * c.x + d.y * c.y + d.z * c.z;
				if (_live.ContainsKey(id))
				{
					if (dot < cosDrop)
					{
						_live.Remove(id);
						_stale.Remove(id);
						_reseats.Remove(id);
						Drops[id] = Drops.TryGetValue(id, out int n) ? n + 1 : 1;
						Log(id, "drop");
					}
					else if (_stale.Contains(id) && dot > cosFill && id != _fillingCell)
					{
						_queue.Add((id, Mathf.Acos(Mathf.Clamp(dot, -1, 1)) * Plan.radius));
					}

					continue;
				}

				if (dot > cosFill && id != _fillingCell)
				{
					_queue.Add((id, Mathf.Acos(Mathf.Clamp(dot, -1, 1)) * Plan.radius));
				}
			}

			_queue.Sort((a, b) => b.distance.CompareTo(a.distance));
		}

		private bool NextFill()
		{
			if (_queue.Count == 0)
			{
				return false;
			}

			int id = _queue[_queue.Count - 1].cell;
			_queue.RemoveAt(_queue.Count - 1);
			if (_live.ContainsKey(id) && !_stale.Contains(id))
			{
				return true;
			}

			_fillingCell = id;
			_fillStarted = Time.frameCount;
			_filling = Fill(id);
			return true;
		}

		/// The crop plants of the next live cell near enough to want them; drops them from the ones gone far
		private bool NextDetail(Vector3 focus)
		{
			CountrysideCell nearest = null;
			float best = DetailReach;
			foreach (CountrysideCell cell in _live.Values)
			{
				float distance = Mathf.Sqrt(cell.Bounds.SqrDistance(focus));
				if (cell.DetailMade && distance > DetailDrop)
				{
					cell.ClearDetails();
				}
				else if (!cell.DetailMade && distance < best)
				{
					best = distance;
					nearest = cell;
				}
			}

			if (nearest == null)
			{
				return false;
			}

			nearest.DetailMade = true;
			nearest.DetailBorn = Time.unscaledTime;
			_filling = Detail(nearest);
			return true;
		}

		private IEnumerator<bool> Detail(CountrysideCell cell)
		{
			for (int part = 0; part < CountrysideRecipes.DetailParts; part++)
			{
				CountrysideRecipes.Details(cell, _ctx, part);
				yield return part + 1 < CountrysideRecipes.DetailParts;
			}
		}

		/// One cell: its outline, its ground over a few frames, then its contents
		private IEnumerator<bool> Fill(int id)
		{
			CountrysideCell cell = new CountrysideCell(Plan.cells[id], Plan.cells, Plan.radius);
			if (cell.Poly.Count < 3)
			{
				yield return false;
				yield break;
			}

			AddWater(cell);
			List<Vector3> rays = cell.GroundRays();
			for (int i = 0; i < rays.Count; i++)
			{
				cell.SetGround(i, GroundRadius(rays[i]));
				if (i % 24 == 23)
				{
					yield return true;
				}
			}

			CountrysideRecipes.Fill(cell, _ctx);
			cell.Centre = cell.Dir(cell.Centroid) * cell.Ground(cell.Centroid);
			if (_live.TryGetValue(id, out CountrysideCell old))
			{
				// A remake: swapped in place, already grown
				cell.Born = old.Born;
				Swaps++;
				Log(id, "swap");
			}
			else
			{
				cell.Born = Time.unscaledTime;
				Loads[id] = Loads.TryGetValue(id, out int n) ? n + 1 : 1;
				Log(id, "load");
			}

			_stale.Remove(id);
			_live[id] = cell;
			CellsFilled++;

			// Ground that changed while this cell's was being read
			foreach ((Bounds box, int frame) in _changes)
			{
				if (frame >= _fillStarted && box.Intersects(cell.Bounds))
				{
					Reseat(id, box);
				}
			}

			yield return false;
		}

		/// Each camera, just before it renders: cull the cells, sort their instances into near meshes, far stand-ins
		/// and shadow casters by tier and distance, and draw each piece's lists in as few calls as it takes
		private void Draw(Camera cam)
		{
			if (!Ready || !cam || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection || !_body)
			{
				return;
			}

			bool main = cam == Camera.main;
			_calls = _instances = 0;
			_triangles = 0;
			DrawFor(cam);
			if (main)
			{
				DrawCalls = _calls;
				DrawnInstances = _instances;
				DrawnTriangles = _triangles;
			}

			LastCamera = $"{cam.name}: {_calls} draw calls, {_instances} instances, {_triangles / 1e6:F2}M triangles";
		}

		private void DrawFor(Camera cam)
		{

			if (_live.Count == 0)
			{
				return;
			}

			int pieces = Library.Pieces.Count;
			if (_near == null || _near.Length < pieces)
			{
				_near = new List<Matrix4x4>[pieces + 64];
				_far = new List<Matrix4x4>[pieces + 64];
				_shadow = new List<Matrix4x4>[pieces + 64];
				for (int k = 0; k < _near.Length; k++)
				{
					_near[k] = new List<Matrix4x4>();
					_far[k] = new List<Matrix4x4>();
					_shadow[k] = new List<Matrix4x4>();
				}
			}

			for (int k = 0; k < pieces; k++)
			{
				_near[k].Clear();
				_far[k].Clear();
				_shadow[k].Clear();
			}

			Matrix4x4 bodyToWorld = _body.transform.localToWorldMatrix;
			_block ??= new MaterialPropertyBlock();
			_block.SetMatrix(HabitatToWorldId, bodyToWorld);
			Vector3 camLocal = _body.transform.InverseTransformPoint(cam.transform.position);
			float camRadius = camLocal.magnitude;
			if (camRadius - _sea > MaxCameraHeight)
			{
				return;
			}

			Vector3 camDir = camLocal / Mathf.Max(1, camRadius);
			float camHorizon = Mathf.Acos(Mathf.Clamp(_sea / Mathf.Max(camRadius, _sea), -1, 1));
			GeometryUtility.CalculateFrustumPlanes(cam, _planes);
			Vector3 worldMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), worldMax = -worldMin;
			foreach (CountrysideCell cell in _live.Values)
			{
				float distance = Mathf.Sqrt(cell.Bounds.SqrDistance(camLocal));
				if (distance > 2300)
				{
					continue;
				}

				float top = cell.Bounds.max.magnitude;
				float topHorizon = Mathf.Acos(Mathf.Clamp(_sea / Mathf.Max(top, _sea), -1, 1));
				float apart = Mathf.Acos(Mathf.Clamp(Vector3.Dot(cell.Centre.normalized, camDir), -1, 1)) - 160 / _sea;
				if (apart > camHorizon + topHorizon)
				{
					continue;
				}

				Bounds world = TransformBounds(bodyToWorld, cell.Bounds);
				if (!GeometryUtility.TestPlanesAABB(_planes, world))
				{
					continue;
				}

				worldMin = Vector3.Min(worldMin, world.min);
				worldMax = Vector3.Max(worldMax, world.max);
				Sort(cell.Groups, distance, Growth(cell.Born), camLocal, false);
				if (cell.DetailMade)
				{
					Sort(cell.Details, distance, Growth(cell.DetailBorn), camLocal, true);
				}
			}

			if (worldMin.x > worldMax.x)
			{
				return;
			}

			Bounds bounds = new Bounds((worldMin + worldMax) / 2, worldMax - worldMin);
			long before = 0;
			List<(long tris, string key)> heaviest = new List<(long tris, string key)>();
			for (int k = 0; k < pieces; k++)
			{
				CountrysidePiece piece = Library.Pieces[k];
				if (_shadow[k].Count > 0)
				{
					Submit(cam, bounds, piece.Near, _shadow[k], true);
				}

				if (_near[k].Count > 0)
				{
					Submit(cam, bounds, piece.Near, _near[k], false);
				}

				if (_far[k].Count > 0)
				{
					Submit(cam, bounds, piece.Far.Length > 0 ? piece.Far : piece.Near, _far[k], false);
				}

				long tris = _triangles - before;
				before = _triangles;
				if (tris > 0)
				{
					heaviest.Add((tris, piece.Key));
				}
			}

			heaviest.Sort((x, y) => y.tris.CompareTo(x.tris));
			List<string> names = new List<string>();
			for (int i = 0; i < Mathf.Min(5, heaviest.Count); i++)
			{
				names.Add($"{heaviest[i].key} {heaviest[i].tris / 1000}k");
			}

			Heaviest = string.Join(", ", names);
		}

		/// The pieces that cost the last camera most triangles
		public string Heaviest { get; private set; } = "";

		/// How near a tier's full meshes are drawn, how far anything of it is, and how near it casts shadows (m)
		public static (float near, float far, float shadow) Reach(CountrysidePiece piece)
		{
			switch (piece.Tier)
			{
				case CountrysideTier.Tree:
				{
					float near = Mathf.Clamp(260 * Mathf.Sqrt(1500f / Mathf.Max(1, piece.NearTriangles)), 90, 260);
					return (near, 2200, Mathf.Min(160, near));
				}
				case CountrysideTier.Shrub:
					return (150, 500, 0);
				case CountrysideTier.Field:
					// Heavy rows (tea, vines, terraces) full only close by: a box each beyond
					return (piece.NearTriangles > 300 ? Mathf.Clamp(90 * Mathf.Sqrt(600f / piece.NearTriangles), 40, 90) : 600, 2200, 0);
				case CountrysideTier.Boundary:
					return (280, 1400, 90);
				case CountrysideTier.Building:
					return (1500, 2300, 250);
				default:
					// Heavy crop plants (staked tomatoes, pumpkins) nearer than light ones (tufts)
					return piece.NearTriangles > 300 ? (70, 70, 0) : (DetailDrop, DetailDrop, 0);
			}
		}

		/// How far a cell born at a time has grown in (0..1, eased)
		private static float Growth(float born)
		{
			float t = Mathf.Clamp01((Time.unscaledTime - born) / FadeTime);
			return t >= 1 ? 1 : Mathf.Max(0.05f, t * t * (3 - 2 * t));
		}

		/// A cell's lists into the near, far and shadow lists by its distance; crop plants by their own distance, every
		/// other one in the far half of their reach; a cell still growing in, scaled about each piece's foot
		private void Sort(Dictionary<CountrysidePiece, List<Matrix4x4>> groups, float distance, float grow, Vector3 camLocal, bool detail)
		{
			foreach ((CountrysidePiece piece, List<Matrix4x4> matrices) in groups)
			{
				if (piece.Pending || piece.Near.Length == 0)
				{
					continue;
				}

				(float near, float far, float shadow) = Reach(piece);
				if (distance > far)
				{
					continue;
				}

				List<Matrix4x4> into = distance < shadow ? _shadow[piece.Id] : distance < near ? _near[piece.Id] : _far[piece.Id];
				if (detail)
				{
					float all = far * far * 0.25f, most = far * far;
					for (int k = 0; k < matrices.Count; k++)
					{
						Matrix4x4 m = matrices[k];
						float d2 = (new Vector3(m.m03, m.m13, m.m23) - camLocal).sqrMagnitude;
						if (d2 > most || (d2 > all && (k & 1) == 1))
						{
							continue;
						}

						into.Add(grow >= 1 ? m : Grown(m, grow));
					}
				}
				else if (grow >= 1)
				{
					into.AddRange(matrices);
				}
				else
				{
					foreach (Matrix4x4 m in matrices)
					{
						into.Add(Grown(m, grow));
					}
				}
			}
		}

		private static Matrix4x4 Grown(Matrix4x4 m, float f)
		{
			m.m00 *= f;
			m.m10 *= f;
			m.m20 *= f;
			m.m01 *= f;
			m.m11 *= f;
			m.m21 *= f;
			m.m02 *= f;
			m.m12 *= f;
			m.m22 *= f;
			return m;
		}

		private void Submit(Camera cam, Bounds worldBounds, CountrysidePiece.Part[] parts, List<Matrix4x4> matrices, bool shadows)
		{
			foreach (CountrysidePiece.Part part in parts)
			{
				RenderParams rp = new RenderParams(part.Material)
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
					Graphics.RenderMeshInstanced(rp, part.Mesh, part.Submesh, matrices, count, start);
					_calls++;
					_triangles += (long)part.Triangles * count;
				}
			}

			_instances += matrices.Count;
		}

		private static Bounds TransformBounds(Matrix4x4 m, Bounds b)
		{
			Vector3 centre = m.MultiplyPoint3x4(b.center);
			Vector3 e = b.extents;
			Vector3 x = m.MultiplyVector(new Vector3(e.x, 0, 0));
			Vector3 y = m.MultiplyVector(new Vector3(0, e.y, 0));
			Vector3 z = m.MultiplyVector(new Vector3(0, 0, e.z));
			Vector3 extents = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
				Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
			return new Bounds(centre, extents * 2);
		}

		/// A line for the log and the agents: what is built and what the main camera was given
		public string Report()
		{
			int instances = 0;
			foreach (CountrysideCell cell in _live.Values)
			{
				instances += cell.Instances;
			}

			List<string> failed = new List<string>();
			if (Library != null)
			{
				foreach (CountrysidePiece p in Library.Pieces)
				{
					if (p.Error != null)
					{
						failed.Add($"{p.Key}: {p.Error}");
					}
				}
			}

			return $"countryside: {_live.Count} cells live ({CellsFilled} filled, {Refilled} refilled for new ground, {_queue.Count} queued), {instances} instances; pieces {Library?.Pieces.Count} " +
			       $"(graphs done {Library?.GraphsDone}, waiting {Library?.GraphsWaiting}, failed {Library?.GraphsFailed}); main camera: {DrawCalls} draw calls, " +
			       $"{DrawnInstances} instances, {DrawnTriangles / 1e6:F2}M triangles; last camera {LastCamera} (most: {Heaviest}); worst fill step {WorstFillMs:F1} ms ({WorstFillStep}), worst graph start {WorstPumpMs:F1} ms" +
			       (failed.Count > 0 ? "; failed: " + string.Join(" | ", failed) : "");
		}

		private void OnDestroy()
		{
			CountrysideCell.Rail = null;
			CountrysideCell.Probe = null;
			if (_exclusion != null)
			{
				WildScatter.Exclusions.Remove(_exclusion);
			}

			Library?.Dispose();
			if (Instance == this)
			{
				Instance = null;
			}
		}
	}
}
