using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using GeometryNodes;
using HumbleAbode;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace World
{
	/// Humble Abode's railways as a train knows them: the lines read from the world layout (LayoutRailway), which LayoutEdges
	/// draws, a platform at each station near the camera, and the one player-driven train waiting at Central Station
	/// (RailTrain). The track, tunnels and turnouts themselves belong to the layout.
	public class RailNetwork : MonoBehaviour
	{
		public static bool Enabled = true;
		public static RailNetwork Instance { get; private set; }

		/// Stations are built within Reach of the camera (m) and dropped past DropReach; at most Concurrent graphs run
		public const float Reach = 1400, DropReach = 1900;
		private const int Concurrent = 2;
		/// Real lamps lit (stations, day and night): at most so many, within so far of the camera (m)
		private const int NearLamps = 10;
		private const float LampReach = 200;
		private const string StationGraph = "Assets/GeometryNodes/World/Rail/Rail Station.asset";

		public readonly List<RailLine> Lines = new();
		public RailTrain Train { get; private set; }
		/// How the lines join, for finding a train's way from one to another
		public LayoutRailway.Network Routes { get; private set; }
		public bool Ready { get; private set; }
		public string Report { get; private set; } = "Not built";

		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private Material _structure;
		private Material[] _materials;
		private Transform _sun;
		private readonly List<Chunk> _chunks = new();
		private readonly Dictionary<string, Transform> _lineRoots = new();
		private readonly Dictionary<string, SharedPiece> _shared = new();
		private readonly HashSet<string> _stations = new();
		private readonly List<Object> _owned = new();
		private float _nextCheck;
		private bool _building;

		private static readonly int PlanetCentreId = Shader.PropertyToID("_PlanetCentre");
		private static readonly int ToSunId = Shader.PropertyToID("_ToSun");

		/// A station set beside the line
		private sealed class Chunk
		{
			public RailLine Line;
			public string Graph, Name;
			/// The graph's inputs (a station's ground), and the key its result is shared by: the graph and those inputs
			public Dictionary<string, object> Inputs;
			public string Key;
			public Vector3 Origin;
			public Quaternion Rotation;
			public GameObject Built;
			public bool Busy;
			public GraphJob Job;
			public Task Split;
			public volatile bool Done;
			public string Error;
			public List<MeshArrays> Arrays;
			public List<IColliderData> Colliders;
			public List<PointLightData> Lights;
			public readonly List<Light> Lamps = new();
		}

		/// A graph's result made once and placed many times (stations, portals)
		private sealed class SharedPiece
		{
			public List<MeshArrays> Arrays;
			public List<IColliderData> Colliders;
			public List<PointLightData> Lights;
			public List<Mesh> Meshes;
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
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<RailNetwork>())
				{
					GameObject go = new GameObject("Railways");
					go.AddComponent<RailNetwork>()._body = body;
				}
			}
		}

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

			_structure = new Material(Shader.Find("HumbleAbode/Structure")) { name = "Railway Structure" };
			_owned.Add(_structure);
			_materials = new[] { _structure, _structure, _structure, Kit("Rail Glass"), Kit("Rail Lamp"), Kit("Rail Cyan Strip") };
		}

		/// One of the rail kit's own materials
		private Material Kit(string name)
		{
			Material m = GameAssets.Load<Material>($"Assets/GeometryNodes/World/Rail/{name}.mat");
			return m ? m : _structure;
		}

		public Material MaterialFor(int slot) => slot >= 0 && slot < _materials.Length ? _materials[slot] : _structure;

		public CelestialBody Body => _body;
		public float Radius => _body.radius;

		private void Update()
		{
			if (!Ready)
			{
				if (!_building && _generator && _generator.NearMesh)
				{
					_building = true;
					Build();
				}

				return;
			}

			FinishSome();
			if (Time.unscaledTime < _nextCheck)
			{
				return;
			}

			_nextCheck = Time.unscaledTime + 0.25f;
			Camera cam = Camera.main;
			if (!cam)
			{
				return;
			}

			Vector3 camLocal = _body.transform.InverseTransformPoint(cam.transform.position);
			Stream(camLocal);
		}

		private void Build()
		{
			Stopwatch timer = Stopwatch.StartNew();
			List<RailLine> lines = LayoutRailway.Read(_body.bodyName, out string read, out LayoutRailway.Network routes);
			if (lines == null)
			{
				Report = read;
				Debug.LogWarning(read);
				return;
			}

			Lines.AddRange(lines);
			Routes = routes;
			// Every sample's ground in one read-back
			List<Vector3> all = new List<Vector3>();
			foreach (RailLine line in Lines)
			{
				all.AddRange(line.Up);
			}

			float[] heights = GroundEdits.Sample(_generator.body.shape, _body.radius, all.ToArray());
			int at = 0;
			foreach (RailLine line in Lines)
			{
				System.Array.Copy(heights, at, line.Ground, 0, line.Count);
				at += line.Count;
				line.Speeds(RailTrain.Cruise, RailTrain.Brake * 0.8f);
				_lineRoots[line.Name] = Group(transform, line.Name);
				Stations(line);
			}

			Ready = true;
			Report = $"{read}, {_stations.Count} stations, planned in {timer.ElapsedMilliseconds} ms";
			Debug.Log(Report);
			RailStop central = Lines.Count > 0 ? Lines[0].Stops.Find(s => s.Name == "Central Station") : null;
			if (central != null)
			{
				Train = RailTrain.Make(this, Lines[0], central);
			}
		}

		/// A station's ground is read this far along the line past each end and this far out on the town side (m): past
		/// the plinth and its graded slope, where the land is its own
		private const float GroundAlong = 70, GroundAcross = 45;

		/// The stations' pads, as navigation targets
		private readonly List<PadTarget> _pads = new();

		/// A station on several lines is built once, by the first, along the track, its platform (on the piece's right)
		/// on the outside of what curve there is either side, clear of the line. Its flights are sized by the land past
		/// each end and on the town side (rounded to half a metre, so stations alike share one built piece), its pad on
		/// the deck is listed with the game's pads (LandingPads.Stations, a navigation target, a test site), and its
		/// forecourt's street socket is kept on the stop
		private void Stations(RailLine line)
		{
			float radius = _body.radius;
			foreach (RailStop stop in line.Stops)
			{
				if (!_stations.Add(stop.Name))
				{
					continue;
				}

				Routes.Platforms[stop.Name] = line.Up[stop.Sample];
				Vector3 at = line.Point(stop.Sample, radius), up = line.Up[stop.Sample], forward = line.Tangent(stop.Sample, radius);
				Vector3 right = Vector3.Cross(up, forward);
				Vector3 before = line.Point(Mathf.Max(0, stop.Sample - 9), radius), after = line.Point(Mathf.Min(line.Count - 1, stop.Sample + 9), radius);
				if (Vector3.Dot(before - at, right) + Vector3.Dot(after - at, right) > 0)
				{
					forward = -forward;
					right = -right;
				}

				// Facing its town where the town's centre lies clearly to one side (StationMeasures.TownSide, as the bake's
				// forecourt bench and street find it)
				float facing = StationMeasures.TownSide(TownCentre(up), at, right);
				if (facing < 0)
				{
					forward = -forward;
					right = -right;
				}

				float level = line.Level[stop.Sample];
				float[] land = GroundEdits.Sample(_generator.body.shape, radius, new[]
				{
					(at + right * GroundAcross).normalized, (at + forward * GroundAlong).normalized, (at - forward * GroundAlong).normalized,
				});
				float Relative(float height) => Mathf.Clamp(Mathf.Round((height - level) * 2) / 2, -StationMeasures.GroundReach, StationMeasures.GroundReach);
				float town = Relative(land[0]), ahead = Relative(land[1]), behind = Relative(land[2]);
				// The forecourt stands on its own levelled ground (WorldStreets' station benches), where its flight from that
				// height puts it: read the town's height again at its middle, twice, so the two agree
				for (int k = 0; k < 2; k++)
				{
					Vector3 middle = at + right * (StationMeasures.StreetSocket(town) - StationMeasures.ForecourtDepth / 2);
					town = Relative(GroundEdits.Sample(_generator.body.shape, radius, new[] { middle.normalized })[0]);
				}
				// Its form from the land under its plinth (StationMeasures.FormOf, as the bake's bench asks it): raised on arches with
				// no bench under it, its piers to the lowest land; else on its levelled ground
				float[] under = GroundEdits.Sample(_generator.body.shape, radius, System.Array.ConvertAll(StationMeasures.Footprint(at, forward, right), d => d.normalized));
				float overLand = StationMeasures.OverLand(level, under, out float footing);
				if (StationMeasures.FormOf(overLand) != StationMeasures.Form.Raised)
				{
					overLand = footing = 0;
				}
				overLand = Mathf.Min(overLand, 20);
				footing = Mathf.Min(footing, 30);
				StationKind(up, out Color stone, out int size);
				Dictionary<string, object> inputs = new Dictionary<string, object>
				{
					["Seed"] = 1, ["Ground Town"] = town, ["Ground Ahead"] = ahead, ["Ground Behind"] = behind, ["Stone"] = stone, ["Size"] = size,
					["Over Land"] = overLand, ["Footing"] = footing,
				};
				string key = $"{StationGraph}|{town}|{ahead}|{behind}|{stone}|{size}|{overLand}|{footing}";
				_chunks.Add(new Chunk { Line = line, Graph = StationGraph, Name = stop.Name, Origin = at, Rotation = Quaternion.LookRotation(forward, up), Inputs = inputs, Key = key });
				stop.Forecourt = at + right * StationMeasures.StreetSocket(town) + up * town;

				Vector3 padTop = at + right * StationMeasures.DeckX + up * StationMeasures.PadTop;
				PadPlan pad = new PadPlan { name = $"{stop.Name} Pad", site = LandingPads.SiteOf(stop.Name), level = padTop.magnitude, up = padTop.normalized, north = forward };
				LandingPads.Stations.Add(pad);
				PadTarget target = new PadTarget(pad, _body);
				NavTargets.Registered.Add(target);
				_pads.Add(target);
			}
		}

		private Layout.WorldCells _cells;
		private Layout.WorldRegions _regions;
		private Layout.WorldSettlements _settlements;

		/// One of the world layout's saved layers for this body, or null where it isn't made
		private T Layer<T>(string name, System.Func<byte[], T> read) where T : class
		{
			string path = GameAssets.Data($"Assets/Generated/Layout/{_body.bodyName} {name}.bytes");
			return System.IO.File.Exists(path) ? read(System.IO.File.ReadAllBytes(path)) : null;
		}

		/// The centre cell's seed of the settlement a station serves (planet space), or zero where none is known
		private Vector3 TownCentre(Vector3 up)
		{
			StationKind(up, out Color _, out int _);
			if (_cells == null || _settlements == null)
			{
				return Vector3.zero;
			}
			int cell = _cells.CellAt(up * _cells.Seeds[0].magnitude);
			int place = cell < _settlements.SettlementOf.Length ? _settlements.SettlementOf[cell] : -1;
			return place >= 0 ? _cells.Seeds[_settlements.Places[place].centre] : Vector3.zero;
		}

		/// A station's stone, its province's (as the viaducts and bridges take theirs), and its size by the settlement it
		/// serves: 0 a village's halt or a research station's, 1 a town's, 2 a city's or the capital's. The field stone and
		/// a town's where the layers aren't made
		private void StationKind(Vector3 up, out Color stone, out int size)
		{
			stone = Heliopause.GeometryNodes.PathStyle.Stone(null);
			size = 1;
			_cells ??= Layer("Cells", Layout.WorldCells.FromBytes);
			_regions ??= Layer("Regions", Layout.WorldRegions.FromBytes);
			_settlements ??= Layer("Settlements", Layout.WorldSettlements.FromBytes);
			if (_cells == null || _cells.Count == 0)
			{
				return;
			}

			int cell = _cells.CellAt(up * _cells.Seeds[0].magnitude);
			if (_regions != null && cell < _regions.Region.Length)
			{
				stone = Heliopause.GeometryNodes.PathStyle.Stone(Heliopause.GeometryNodes.Provinces.Of(_regions.Region[cell], up));
			}

			int place = _settlements != null && cell < _settlements.SettlementOf.Length ? _settlements.SettlementOf[cell] : -1;
			if (place >= 0)
			{
				size = _settlements.Places[place].kind switch
				{
					Layout.SettlementKind.Capital or Layout.SettlementKind.City => 2,
					Layout.SettlementKind.Town => 1,
					_ => 0,
				};
			}
		}

		private Transform Group(Transform parent, string name)
		{
			Transform child = parent.Find(name);
			if (!child)
			{
				child = new GameObject(name) { layer = gameObject.layer }.transform;
				child.SetParent(parent, false);
			}

			return child;
		}

		/// Build what is near (nearest first) and drop what is far
		private void Stream(Vector3 camLocal)
		{
			int running = 0;
			foreach (Chunk c in _chunks)
			{
				if (c.Busy && !c.Done)
				{
					running++;
				}
			}

			foreach (Chunk c in _chunks)
			{
				if (c.Built && !c.Busy && (camLocal - c.Origin).magnitude > DropReach)
				{
					Drop(c);
				}
			}

			while (running < Concurrent)
			{
				Chunk best = null;
				float bestD = Reach;
				foreach (Chunk c in _chunks)
				{
					float d = (camLocal - c.Origin).magnitude;
					if (!c.Built && !c.Busy && c.Error == null && d < bestD)
					{
						bestD = d;
						best = c;
					}
				}

				if (best == null)
				{
					return;
				}

				Begin(best);
				running++;
			}
		}

		/// Force the chunks near a point (in the planet's space) to build now, for tests and renders
		public int BuildNear(Vector3 local, float reach)
		{
			int n = 0;
			foreach (Chunk c in _chunks)
			{
				if (!c.Built && !c.Busy && c.Error == null && (local - c.Origin).magnitude < reach)
				{
					Begin(c);
					n++;
				}
			}

			return n;
		}

		/// The longest run of a kind over the network (renders, tests): its line and first and last samples
		public bool Longest(char kind, out RailLine line, out int from, out int to)
		{
			line = null;
			from = to = 0;
			foreach (RailLine l in Lines)
			{
				foreach ((char k, int a, int b) in l.Runs())
				{
					if (k == kind && (line == null || b - a > to - from))
					{
						line = l;
						from = a;
						to = b;
					}
				}
			}

			return line != null;
		}

		/// Moves the astronaut to a point of a line, lift metres above it, with the ground's velocity, building the
		/// chunks round it first (renders: the sun's shadows and the sky's light follow the main camera)
		public string PlaceAstronaut(RailLine line, int sample, float lift)
		{
			PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
			if (!player)
			{
				return "no player";
			}

			Vector3 local = line.Point(sample, _body.radius) + line.Up[sample] * lift;
			BuildNear(local, Reach);
			Rigidbody rb = player.GetComponent<Rigidbody>();
			Vector3 at = PlanetPose.ToPhysics(_body, local);
			Quaternion upright = Quaternion.LookRotation(PlanetPose.DirectionToPhysics(_body, line.Tangent(sample, _body.radius)), PlanetPose.DirectionToPhysics(_body, line.Up[sample]));
			rb.position = at;
			rb.rotation = upright;
			player.transform.SetPositionAndRotation(at, upright);
			player.SetVelocity(_body.VelocityAt(at));
			Physics.SyncTransforms();
			return $"astronaut on {line.Name} at sample {sample}";
		}

		/// How many chunks are built, building and waiting
		public string Status()
		{
			int built = 0, busy = 0, failed = 0;
			foreach (Chunk c in _chunks)
			{
				built += c.Built ? 1 : 0;
				busy += c.Busy ? 1 : 0;
				failed += c.Error != null ? 1 : 0;
			}

			return $"{built} built, {busy} building, {failed} failed of {_chunks.Count}";
		}

		/// Errors met so far
		public string Errors()
		{
			List<string> errors = new List<string>();
			foreach (Chunk c in _chunks)
			{
				if (c.Error != null && errors.Count < 6)
				{
					errors.Add($"{c.Line.Name}/{c.Name}: {c.Error}");
				}
			}

			return string.Join(" | ", errors);
		}

		private void Begin(Chunk c)
		{
			if (_shared.TryGetValue(c.Key, out SharedPiece made) && made.Arrays != null)
			{
				c.Arrays = made.Arrays;
				c.Colliders = made.Colliders;
				c.Lights = made.Lights;
				c.Done = true;
				c.Busy = true;
				Finish(c);
				return;
			}

			GeometryGraph graph = GameAssets.Load<GeometryGraph>(c.Graph);
			if (!graph)
			{
				c.Error = "no graph";
				return;
			}

			c.Busy = true;
			c.Done = false;
			Matrix4x4 toWorld = _body.transform.localToWorldMatrix * Matrix4x4.TRS(c.Origin, c.Rotation, Vector3.one);
			c.Job = GraphJob.Start(graph, c.Inputs, toWorld, null, true, job => Completed(c, job));
		}

		private void Completed(Chunk c, GraphJob job)
		{
			GraphResult result = job.Result;
			if (result == null || !result.Ok)
			{
				c.Error = job.Failure?.Message ?? (result == null ? "no result" : string.Join("; ", result.Errors));
				c.Busy = false;
				Debug.LogWarning($"Railways: {c.Line.Name}/{c.Name}: {c.Error}");
				return;
			}

			c.Split = Task.Run(() =>
			{
				Geometry realised = RealizeInstancesNode.Realize(result.Geometry, 0);
				c.Arrays = MeshArrays.Split(realised.Mesh, 0);
				c.Colliders = new List<IColliderData>(realised.Colliders);
				c.Lights = new List<PointLightData>(realised.Lights);
			});
			c.Split.ContinueWith(t =>
			{
				if (t.IsFaulted)
				{
					c.Error = t.Exception?.InnerException?.Message ?? "split failed";
				}

				c.Done = true;
			});
		}

		/// Main-thread time a frame may spend putting finished chunks in (ms; at least one a frame). All of a check's
		/// chunks at once were frames of 50 ms and more
		private const double FinishSliceMs = 3;

		/// Put in what the workers have finished, a slice a frame
		private void FinishSome()
		{
			Stopwatch timer = Stopwatch.StartNew();
			foreach (Chunk c in _chunks)
			{
				if (c.Busy && c.Done)
				{
					Finish(c);
					if (timer.Elapsed.TotalMilliseconds > FinishSliceMs)
					{
						return;
					}
				}
			}
		}

		private void Finish(Chunk c)
		{
			c.Busy = false;
			if (c.Error != null || c.Arrays == null)
			{
				return;
			}

			if (!_shared.TryGetValue(c.Key, out SharedPiece shared))
			{
				shared = new SharedPiece { Arrays = c.Arrays, Colliders = c.Colliders, Lights = c.Lights };
				_shared[c.Key] = shared;
			}

			if (shared.Meshes == null)
			{
				shared.Meshes = new List<Mesh>();
				foreach (MeshArrays a in shared.Arrays)
				{
					Mesh mesh = a.ToMesh($"Rail Station {a.Material}");
					_owned.Add(mesh);
					shared.Meshes.Add(mesh);
				}
			}

			GameObject go = new GameObject(c.Name) { layer = gameObject.layer };
			go.transform.SetParent(_lineRoots[c.Line.Name], false);
			go.transform.localPosition = c.Origin;
			go.transform.localRotation = c.Rotation;
			for (int k = 0; k < c.Arrays.Count; k++)
			{
				Mesh mesh = shared.Meshes[k];
				int slot = c.Arrays[k].Material;
				GameObject part = new GameObject(SlotName(slot)) { layer = gameObject.layer };
				part.transform.SetParent(go.transform, false);
				part.AddComponent<MeshFilter>().sharedMesh = mesh;
				part.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(slot);
			}

			if (c.Colliders.Count > 0)
			{
				Transform colliders = Group(go.transform, "Colliders");
				foreach (IColliderData data in c.Colliders)
				{
					GameObject box = new GameObject(string.IsNullOrEmpty(data.Name) ? "Box" : data.Name) { layer = gameObject.layer };
					box.transform.SetParent(colliders, false);
					data.Build(box);
				}
			}

			if (c.Lights.Count > 0)
			{
				Transform lamps = Group(go.transform, "Lamps");
				int n = 0;
				foreach (PointLightData data in c.Lights)
				{
					GameObject lamp = new GameObject($"Lamp {++n}") { layer = gameObject.layer };
					lamp.transform.SetParent(lamps, false);
					lamp.transform.localPosition = data.Position;
					Light light = lamp.AddComponent<Light>();
					light.type = LightType.Point;
					light.range = data.Range;
					light.intensity = data.Intensity;
					light.color = data.Color;
					light.shadows = LightShadows.None;
					light.enabled = false;
					c.Lamps.Add(light);
				}
			}

			c.Built = go;
		}

		private static string SlotName(int slot) => slot switch
		{
			1 => "Planting",
			2 => "Earth",
			3 => "Glass",
			4 => "Lamp Strips",
			5 => "Cyan Strips",
			_ => "Structure",
		};

		private void Drop(Chunk c)
		{
			c.Lamps.Clear();
			Destroy(c.Built);
			c.Built = null;
			c.Job = null;
		}

		private void LateUpdate()
		{
			if (!_structure || !_body)
			{
				return;
			}

			Vector3 centre = _body.transform.position;
			_structure.SetVector(PlanetCentreId, centre);
			_structure.SetVector(ToSunId, _sun ? (_sun.position - centre).normalized : Vector3.zero);
			Camera cam = Camera.main;
			if (!cam)
			{
				return;
			}

			// The nearest few lamps are real lights
			Vector3 camPos = cam.transform.position;
			List<(float d, Light l)> near = new List<(float d, Light l)>();
			foreach (Chunk c in _chunks)
			{
				if (!c.Built)
				{
					continue;
				}

				foreach (Light lamp in c.Lamps)
				{
					if (!lamp)
					{
						continue;
					}

					float d = (lamp.transform.position - camPos).sqrMagnitude;
					LampFade.Switch(lamp, false);
					if (d < LampReach * LampReach)
					{
						near.Add((d, lamp));
					}
				}
			}

			near.Sort((a, b) => a.d.CompareTo(b.d));
			for (int k = 0; k < near.Count && k < NearLamps; k++)
			{
				LampFade.Switch(near[k].l, true);
			}
		}

		private void OnDestroy()
		{
			foreach (PadTarget pad in _pads)
			{
				NavTargets.Registered.Remove(pad);
			}

			LandingPads.Stations.Clear();
			if (Train)
			{
				Destroy(Train.gameObject);
			}

			foreach (Object o in _owned)
			{
				if (o)
				{
					Destroy(o);
				}
			}

			if (Instance == this)
			{
				Instance = null;
			}
		}
	}
}
