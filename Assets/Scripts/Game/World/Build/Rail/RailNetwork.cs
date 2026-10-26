using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using GeometryNodes;
using HumbleAbode;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace World
{
	/// Humble Abode's railways in 3D, from the world plan: every line rounded into a smooth line on the planet
	/// (RailLine), cut into chunks by kind (track, viaduct, mountain bore, undersea glass tube), with portals where
	/// tunnels meet the ground or dive under the sea and a station wherever the plan marks one that its settlement
	/// doesn't build. Chunks near the camera are swept from the rail kit's graphs on workers and dropped far off; the
	/// whole network is always there as a thin far ribbon. One player-driven train waits at Central Station
	/// (RailTrain).
	public class RailNetwork : MonoBehaviour
	{
		// (Majeric, 2026-10-25: the old world cleared off Humble Abode while the world layout's building layers are made;
		// set true to have it back)
		public static bool Enabled = false;
		public static RailNetwork Instance { get; private set; }

		/// Chunks are built within Reach of the camera (m) and dropped past DropReach; at most Concurrent graphs run
		public const float Reach = 1400, DropReach = 1900;
		private const int Concurrent = 2, ChunkSamples = 48;
		/// Real lamps lit (tunnels and stations, day and night): at most so many, within so far of the camera (m)
		private const int NearLamps = 10;
		private const float LampReach = 200;
		/// Trees keep this far from the line's centre (m)
		private const float Clearance = 12;
		/// Open track's bed is graded, with fine ground over it, within GradeReach of the camera (m); taken away past
		/// GradeDrop. One stretch's fine ground is built at a time, over several frames (GroundPatch).
		private const float GradeReach = 450, GradeDrop = 700;

		public readonly List<RailLine> Lines = new();
		public RailTrain Train { get; private set; }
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
		private readonly Dictionary<Vector3Int, List<Vector3>> _clearHash = new();
		private System.Func<Vector3, bool> _exclusion;
		private float _nextCheck;
		private bool _building;

		private static readonly int PlanetCentreId = Shader.PropertyToID("_PlanetCentre");
		private static readonly int ToSunId = Shader.PropertyToID("_ToSun");

		/// A piece of the railway built as one object: a stretch of line swept by one graph, or a portal or station
		/// set at a point
		private sealed class Chunk
		{
			public RailLine Line;
			public string Graph, Name;
			public int From, To;
			public Vector3 Origin;
			public Quaternion Rotation;
			public bool Shared;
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
			public readonly List<Mesh> Meshes = new();
			/// An open stretch's graded bed and the fine ground that shows it, while near
			public GroundEdit Edit;
			public GroundPatch Patch;
			public bool NoPatch;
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

		/// One of the rail kit's own materials (the editor's asset for now; a build will need them in Resources)
		private Material Kit(string name)
		{
			Material m = null;
#if UNITY_EDITOR
			m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/GeometryNodes/World/Rail/{name}.mat");
#endif
			return m ? m : _structure;
		}

		public Material MaterialFor(int slot) => slot >= 0 && slot < _materials.Length ? _materials[slot] : _structure;

		public CelestialBody Body => _body;
		public float Radius => _body.radius;

		private void Update()
		{
			WorldStreamer world = WorldStreamer.Instance;
			if (!Ready)
			{
				if (!_building && world && world.Ready && _generator && _generator.NearMesh)
				{
					_building = true;
					Build(world.Plan);
				}

				return;
			}

			StepGrading();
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

		// ------------------------------------------------------------------------------------------------------------
		// The network, once

		private void Build(WorldPlan plan)
		{
			Stopwatch timer = Stopwatch.StartNew();
			float radius = _body.radius;
			int fromPlan = 0;
			if (plan.railHalfWidth > 0)
			{
				CorridorHalfWidth = plan.railHalfWidth;
			}

			Dictionary<int, PlanSettlement> stationCells = new Dictionary<int, PlanSettlement>();
			foreach (PlanSettlement s in plan.settlements)
			{
				if (s.station >= 0)
				{
					stationCells[s.station] = s;
				}
			}

			foreach (PlanRail rail in plan.rails)
			{
				if (rail.cells.Length < 2)
				{
					continue;
				}

				// The plan's own smoothed line when it has one; else rounded here from its cells (an older plan)
				RailLine planned = RailLine.FromPlan(plan, rail, stationCells, s => StationPlot(plan, s, radius));
				if (planned != null)
				{
					fromPlan++;
				}

				Lines.Add(planned ?? RailLine.Route(plan, rail, radius, stationCells, s => StationPlot(plan, s, radius)));
			}

			// Every sample's ground in one read-back
			List<Vector3> all = new List<Vector3>();
			foreach (RailLine line in Lines)
			{
				all.AddRange(line.Up);
			}

			float[] heights = GroundEdits.Sample(_generator.body.shape, radius, all.ToArray());
			int at = 0;
			foreach (RailLine line in Lines)
			{
				float[] ground = new float[line.Count];
				System.Array.Copy(heights, at, ground, 0, line.Count);
				at += line.Count;
				if (line.Level == null)
				{
					line.Profile(ground);
				}
				else
				{
					System.Array.Copy(ground, line.Ground, ground.Length);
				}

				Plan(line);
				_lineRoots[line.Name] = Group(transform, line.Name);
				FarRibbon(line);
				Clear(line);
			}

			InstallBeds();
			_exclusion = Excluded;
			WildScatter.Exclusions.Add(_exclusion);
			if (WildScatter.Instance)
			{
				WildScatter.Instance.Refresh();
			}

			Ready = true;
			float total = 0, bridges = 0, tunnels = 0, undersea = 0;
			int stops = 0;
			foreach (RailLine line in Lines)
			{
				total += line.Length;
				bridges += line.Metres('B');
				tunnels += line.Metres('T');
				undersea += line.Metres('U');
				stops += line.Stops.Count;
			}

			Report = $"Railways: {Lines.Count} lines ({fromPlan} on the plan's curves), {total / 1000:F1} km (viaducts {bridges / 1000:F1}, tunnels {tunnels / 1000:F1}, undersea {undersea / 1000:F1} km), " +
			         $"{_chunks.Count} chunks, {stops} stops ({_stations.Count} stations), planned in {timer.ElapsedMilliseconds} ms";
			Debug.Log(Report);
			MakeTrain(plan);
		}

		/// A settlement's station forecourt from its layout, if it is one built by the world streamer: its centre and the
		/// axis along its length (it lies beside the line and along it, so the line's stop is the sample nearest it and the
		/// platform faces it). Every place is built when Only is empty.
		private static (Vector3 Centre, Vector3 Axis)? StationPlot(WorldPlan plan, PlanSettlement s, float radius)
		{
			if (WorldStreamer.Only.Count > 0 && !WorldStreamer.Only.Contains(s.name))
			{
				return null;
			}

			foreach (PlanLayout layout in plan.layouts)
			{
				if (layout.settlement != s.id)
				{
					continue;
				}

				foreach (PlanBlock block in layout.blocks)
				{
					int corners = block.pts.Length / 2;
					if (block.cls != (int)BlockClass.Station || corners < 3)
					{
						continue;
					}

					float x = 0, y = 0, longest = 0;
					Vector2 along = Vector2.right;
					for (int k = 0; k < corners; k++)
					{
						Vector2 a = new Vector2(block.pts[2 * k], block.pts[2 * k + 1]);
						Vector2 b = new Vector2(block.pts[(2 * k + 2) % block.pts.Length], block.pts[(2 * k + 3) % block.pts.Length]);
						x += a.x / corners;
						y += a.y / corners;
						if ((b - a).magnitude > longest)
						{
							longest = (b - a).magnitude;
							along = (b - a).normalized;
						}
					}

					SettlementFrame f = new SettlementFrame(new Vector3(s.x, s.y, s.z), plan.radius, Vector3.zero, (_, _) => radius);
					Vector3 axis = f.East(x, y) * along.x + f.North(x, y) * along.y;
					return (f.Direction(x, y) * radius, axis.normalized);
				}
			}

			return null;
		}

		/// The line's chunks: each run of one kind cut into pieces, portals at the ends of tunnels, stations where the
		/// railway builds them
		private void Plan(RailLine line)
		{
			float radius = _body.radius;
			int number = 0;
			List<(char Kind, int From, int To)> runs = line.Runs();
			for (int r = 0; r < runs.Count; r++)
			{
				(char kind, int from, int to) = runs[r];
				string graph = kind switch { 'B' => "Rail Viaduct", 'T' => "Rail Bore", 'U' => "Rail Glass Tunnel", _ => "Rail Track" };
				string label = kind switch { 'B' => "Viaduct", 'T' => "Bore", 'U' => "Glass Tunnel", _ => "Track" };
				int pieces = Mathf.Max(1, Mathf.CeilToInt((to - from) / (float)ChunkSamples));
				for (int p = 0; p < pieces; p++)
				{
					int a = from + (to - from) * p / pieces, b = from + (to - from) * (p + 1) / pieces;
					if (b - a < 1)
					{
						continue;
					}

					int mid = (a + b) / 2;
					_chunks.Add(new Chunk
					{
						Line = line, Graph = graph, Name = $"{label} {++number}", From = a, To = b, Origin = line.Point(mid, radius),
						Rotation = Quaternion.LookRotation(line.Tangent(mid, radius), line.Up[mid]),
					});
				}

				if (r + 1 < runs.Count)
				{
					char next = runs[r + 1].Kind;
					int i = to;
					Vector3 forward = line.Tangent(i, radius);
					// Into a hill or under the sea, the portal looks back along the line; out of one, ahead
					if (next == 'T' && kind != 'U' || kind == 'T' && next != 'U')
					{
						Portal(line, "Rail Mountain Portal", "Mountain Portal", i, next == 'T' ? forward : -forward, ref number);
					}
					else if (next == 'U' && kind != 'T' || kind == 'U' && next != 'T')
					{
						Portal(line, "Rail Shore Portal", "Shore Portal", i, next == 'U' ? forward : -forward, ref number);
					}
					else if (next == 'U' || kind == 'U')
					{
						// Where a bore comes down to the tube under the shore, the portal's opening looks out to sea
						Portal(line, "Rail Shore Portal", "Shore Portal", i, next == 'U' ? -forward : forward, ref number);
					}
				}
			}

			foreach (RailStop stop in line.Stops)
			{
				// A station on two lines is built once, by the first: at the track, along it, its platform (on the
				// piece's right) towards the settlement's forecourt
				if (!_stations.Add(stop.Name))
				{
					continue;
				}

				Vector3 at = line.Point(stop.Sample, radius), up = line.Up[stop.Sample], forward = line.Tangent(stop.Sample, radius);
				if (stop.Forecourt != Vector3.zero && Vector3.Dot(Vector3.Cross(up, forward), stop.Forecourt - at) < 0)
				{
					forward = -forward;
				}

				_chunks.Add(new Chunk
				{
					Line = line, Graph = "Rail Station", Name = stop.Name, From = stop.Sample, To = stop.Sample, Shared = true, Origin = at,
					Rotation = Quaternion.LookRotation(forward, up),
				});
			}
		}

		private void Portal(RailLine line, string graph, string label, int i, Vector3 facing, ref int number)
		{
			_chunks.Add(new Chunk
			{
				Line = line, Graph = graph, Name = $"{label} {++number}", From = i, To = i, Shared = true, Origin = line.Point(i, _body.radius),
				Rotation = Quaternion.LookRotation(facing, line.Up[i]),
			});
		}

		/// The far level of detail: a thin ballast-grey ribbon along the open line (not in tunnels), just under the
		/// top of the near track's ballast, so it hides inside it close to
		private void FarRibbon(RailLine line)
		{
			MeshBuf m = new MeshBuf();
			float radius = _body.radius;
			Color grey = new Color(0.56f, 0.54f, 0.51f);
			for (int i = 0; i + 1 < line.Count; i++)
			{
				if (line.Kind[i] == 'T' || line.Kind[i] == 'U' || line.Kind[i + 1] == 'T' || line.Kind[i + 1] == 'U')
				{
					continue;
				}

				Vector3 a = line.Point(i, radius) - line.Up[i] * 0.08f, b = line.Point(i + 1, radius) - line.Up[i + 1] * 0.08f;
				Vector3 sa = Vector3.Cross(line.Up[i], line.Tangent(i, radius)) * 1.6f;
				Vector3 sb = Vector3.Cross(line.Up[i + 1], line.Tangent(i + 1, radius)) * 1.6f;
				m.Quad(a - sa, a + sa, b + sb, b - sb, grey, line.Up[i]);
			}

			if (m.TriangleCount == 0)
			{
				return;
			}

			Mesh mesh = m.ToMesh($"{line.Name} Far Ribbon", 1);
			_owned.Add(mesh);
			GameObject go = new GameObject("Far Ribbon") { layer = gameObject.layer };
			go.transform.SetParent(_lineRoots[line.Name], false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = _structure;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		}

		/// The line's samples in a coarse hash, so the wild keeps off it
		private void Clear(RailLine line)
		{
			float radius = _body.radius;
			for (int i = 0; i < line.Count; i++)
			{
				if (line.Kind[i] == 'T' || line.Kind[i] == 'U')
				{
					continue;
				}

				Vector3 p = line.Up[i] * radius;
				Vector3Int key = Vector3Int.FloorToInt(p / 40f);
				if (!_clearHash.TryGetValue(key, out List<Vector3> list))
				{
					list = new List<Vector3>();
					_clearHash[key] = list;
				}

				list.Add(p);
			}
		}

		/// The half width of the open line's corridor (m): the plan's railHalfWidth (the track's verges and the masts' feet)
		public static float CorridorHalfWidth { get; private set; } = 4.5f;

		/// Whether a point (in the planet's own space) is within margin metres of the open line's corridor (track and
		/// viaducts; not tunnels or undersea). For the other builders keeping the railway clear (the countryside's
		/// fields, hedges and trees); false until the network is planned.
		public static bool Corridor(Vector3 point, float margin) => Instance && Instance.Ready && Instance.Near(point, CorridorHalfWidth + margin);

		private bool Excluded(Vector3 point) => Near(point, Clearance);

		/// Whether a point is within reach (m, at most 40) of an open sample of the line
		private bool Near(Vector3 point, float reach)
		{
			Vector3 p = point.normalized * _body.radius;
			Vector3Int key = Vector3Int.FloorToInt(p / 40f);
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (!_clearHash.TryGetValue(key + new Vector3Int(x, y, z), out List<Vector3> list))
						{
							continue;
						}

						foreach (Vector3 q in list)
						{
							if ((q - p).sqrMagnitude < reach * reach)
							{
								return true;
							}
						}
					}
				}
			}

			return false;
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

		// ------------------------------------------------------------------------------------------------------------
		// Streaming

		/// Build what is near (nearest first), drop what is far, and finish what the workers have done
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

			Chunk grade = null;
			float gradeD = GradeReach;
			foreach (Chunk c in _chunks)
			{
				if (c.Graph != "Rail Track")
				{
					continue;
				}

				float d = (camLocal - c.Origin).magnitude;
				if (c.Patch != null && d > GradeDrop)
				{
					Ungrade(c);
				}
				else if (c.Patch == null && !c.NoPatch && d < gradeD && _grading == null)
				{
					gradeD = d;
					grade = c;
				}
			}

			if (grade != null)
			{
				Grade(grade);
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

		/// Grades an open stretch's bed into the ground (cuttings and embankments) through the planet's ground edits,
		/// shared with the settlements', and lays fine ground over it. Not inside a place the world streamer builds:
		/// its own fine ground is there.
		private void Grade(Chunk c)
		{
			WorldStreamer world = WorldStreamer.Instance;
			if (!world || c.Edit == null)
			{
				c.NoPatch = true;
				return;
			}

			foreach (SettlementBuild3D place in world.Live.Values)
			{
				if ((world.Centre(place.Settlement) - c.Origin).magnitude < WorldStreamer.Claim)
				{
					c.NoPatch = true;
					return;
				}
			}

			c.Patch = new GroundPatch(c.Edit);
			c.Patch.Begin(_body, _generator);
			_grading = c;
		}

		/// The stretch whose fine ground is being built, if any
		private Chunk _grading;

		/// A step of the stretch's fine ground being built, every frame
		private void StepGrading()
		{
			Chunk c = _grading;
			if (c == null || !c.Patch.Step())
			{
				return;
			}

			_grading = null;
			if (c.Patch.Failed)
			{
				Debug.LogWarning($"Railways: {c.Edit.name}: {c.Patch.Report}");
				c.Patch.Remove();
				c.Patch = null;
				c.NoPatch = true;
			}
		}

		private void Ungrade(Chunk c)
		{
			c.Patch?.Remove();
			c.Patch = null;
			if (_grading == c)
			{
				_grading = null;
			}
		}

		/// An open stretch's bed: flat across the track's width at the line's level less the ballast, with cuttings
		/// and embankments at a side slope of 0.45 out to 40 m. The same beds are the planet's permanent edits (RailBeds,
		/// installed before it is made); this one is what the stretch's fine ground is laid over, and joins the live
		/// edits only if the permanent ones are missing.
		private GroundEdit Bed(Chunk c)
		{
			Vector3 centre = c.Line.Up[(c.From + c.To) / 2];
			Vector3 east = Vector3.ProjectOnPlane(c.Rotation * Vector3.right, centre).normalized;
			PatchFrame frame = new PatchFrame(centre, east, _body.radius);
			GroundEdit edit = new GroundEdit { name = $"{c.Line.Name} {c.Name} Bed", kind = GroundEditKind.Grade, centre = centre, east = east, skirt = 40, slope = 0.45f };
			for (int i = c.From; i <= c.To; i++)
			{
				Vector2 map = frame.ToMap(c.Line.Up[i]);
				edit.points.Add(new Vector4(map.x, map.y, c.Line.Level[i] - 0.3f, 4.2f));
			}

			return edit;
		}

		private void InstallBeds()
		{
			WorldStreamer world = WorldStreamer.Instance;
			if (!world)
			{
				return;
			}

			bool permanent = RailBeds.Edits != null && GroundEdits.PermanentFor(_generator.body.shape) == RailBeds.Edits;
			foreach (Chunk c in _chunks)
			{
				if (c.Graph == "Rail Track")
				{
					c.Edit = Bed(c);
					if (!permanent)
					{
						world.Edits.edits.Add(c.Edit);
					}
				}
			}

			CelestialBodyShape shape = _generator.body.shape;
			if (GroundEdits.For(shape) != world.Edits)
			{
				GroundEdits.Install(shape, _body.radius, world.Edits);
			}

			GroundEdits.Changed();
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
			PlayerController player = FindFirstObjectByType<PlayerController>();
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
			if (c.Shared && _shared.TryGetValue(c.Graph, out SharedPiece made) && made.Arrays != null)
			{
				c.Arrays = made.Arrays;
				c.Colliders = made.Colliders;
				c.Lights = made.Lights;
				c.Done = true;
				c.Busy = true;
				Finish(c);
				return;
			}

			GeometryGraph graph = WorldGraphs.Find(c.Graph);
			if (!graph)
			{
				c.Error = "no graph";
				return;
			}

			Dictionary<string, object> parameters = new Dictionary<string, object>();
			if (!c.Shared)
			{
				CurveData curve = new CurveData();
				List<Vector3> points = new List<Vector3>();
				Quaternion back = Quaternion.Inverse(c.Rotation);
				for (int i = c.From; i <= c.To; i++)
				{
					points.Add(back * (c.Line.Point(i, _body.radius) - c.Origin));
				}

				curve.AddSpline(points, false);
				parameters["Curve"] = new Geometry { Curves = curve };
			}
			else
			{
				parameters["Seed"] = 1;
			}

			c.Busy = true;
			c.Done = false;
			// Where the chunk stands now, for the viaduct's piers looking for the ground (run here and now, so the turning
			// planet doesn't move the ground from under the rays)
			Matrix4x4 toWorld = _body.transform.localToWorldMatrix * Matrix4x4.TRS(c.Origin, c.Rotation, Vector3.one);
			c.Job = GraphJob.Start(graph, parameters, toWorld, null, true, job => Completed(c, job));
			if (c.Graph == "Rail Viaduct")
			{
				c.Job.Complete(20);
			}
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

			SharedPiece shared = null;
			if (c.Shared)
			{
				if (!_shared.TryGetValue(c.Graph, out shared))
				{
					shared = new SharedPiece { Arrays = c.Arrays, Colliders = c.Colliders, Lights = c.Lights };
					_shared[c.Graph] = shared;
				}

				if (shared.Meshes == null)
				{
					shared.Meshes = new List<Mesh>();
					foreach (MeshArrays a in shared.Arrays)
					{
						Mesh mesh = a.ToMesh($"{c.Graph} {a.Material}");
						_owned.Add(mesh);
						shared.Meshes.Add(mesh);
					}
				}
			}

			GameObject go = new GameObject(c.Name) { layer = gameObject.layer };
			go.transform.SetParent(_lineRoots[c.Line.Name], false);
			go.transform.localPosition = c.Origin;
			go.transform.localRotation = c.Rotation;
			for (int k = 0; k < c.Arrays.Count; k++)
			{
				Mesh mesh;
				if (shared != null)
				{
					mesh = shared.Meshes[k];
				}
				else
				{
					mesh = c.Arrays[k].ToMesh($"{c.Line.Name} {c.Name} {c.Arrays[k].Material}");
					c.Meshes.Add(mesh);
				}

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

			if (!c.Shared)
			{
				c.Arrays = null;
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
			foreach (Mesh m in c.Meshes)
			{
				if (m)
				{
					Destroy(m);
				}
			}

			c.Meshes.Clear();
			c.Lamps.Clear();
			Destroy(c.Built);
			c.Built = null;
			c.Job = null;
		}

		// ------------------------------------------------------------------------------------------------------------
		// The train

		/// The train waits at Central Station (the elevator's city), on the first line out of it
		private void MakeTrain(WorldPlan plan)
		{
			foreach (RailLine line in Lines)
			{
				foreach (RailStop stop in line.Stops)
				{
					PlanSettlement s = null;
					foreach (PlanSettlement x in plan.settlements)
					{
						if (x.elevator)
						{
							s = x;
						}
					}

					if (s != null && stop.Name == s.stationName && line.Stops.Count > 1)
					{
						Train = RailTrain.Make(this, line, stop);
						return;
					}
				}
			}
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

			// The nearest few lamps are real lights (tunnels want them by day too)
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
					lamp.enabled = false;
					if (d < LampReach * LampReach)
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
			if (_exclusion != null)
			{
				WildScatter.Exclusions.Remove(_exclusion);
			}

			if (Train)
			{
				Destroy(Train.gameObject);
			}

			foreach (Chunk c in _chunks)
			{
				if (c.Patch != null)
				{
					Ungrade(c);
				}

				if (c.Edit != null && WorldStreamer.Instance)
				{
					WorldStreamer.Instance.Edits.edits.Remove(c.Edit);
				}

				foreach (Mesh m in c.Meshes)
				{
					if (m)
					{
						Destroy(m);
					}
				}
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
