using System;
using System.Collections.Generic;
using FairWeather;
using Heliopause.GeometryNodes;
using UnityEngine;
using UnityEngine.Rendering;

namespace HumbleAbode
{
	/// The wild on Humble Abode: trees, bushes and rocks scattered at runtime round the camera, never baked. The sphere
	/// is cut into cells of about 100 m (WildCell); each is filled from its own seed, so it grows the same plants every
	/// time, and nothing is stored beyond the cells in reach. What grows comes from the climate at each plant
	/// (Climate: latitude, height, the sea) and the band's catalogue (WildCatalogue).
	///
	/// Heights come from raycasts against the planet's own collider, not from the terrain's compute shader: the collider
	/// is what the player walks on, a raycast is answered at once (no GPU round trip, no stall on read-back), it gives
	/// the ground's slope for free, and a hole cut in the collider (a corridor's own terrain) simply grows nothing.
	/// The collider's triangles are a little coarser than the drawn mesh's, so everything is sunk a little.
	///
	/// Drawn with GPU instancing on Fair Weather's instanced shader, matrices in the planet's own frame, carried into
	/// the world by the planet's transform each frame, so the planet's turning and the floating origin cost nothing.
	/// Off unless switched on: set InstallOnLoad, or call Install().
	public class WildScatter : MonoBehaviour
	{
		private static readonly int OcclusionId = Shader.PropertyToID("_Occlusion");
		private static readonly int ColorId = Shader.PropertyToID("_Color");

		/// Switch on to install the wild on Humble Abode when a scene loads (off: it's not reviewed yet)
		// (Majeric, 2026-10-25: the old world cleared off Humble Abode while the world layout's building layers are made;
		// set true to have it back)
		public static bool InstallOnLoad = false;

		public static WildScatter Instance { get; private set; }

		/// Places where the wild must leave the ground bare (towns, corridors, the elevator's base): each is given a
		/// point in the planet's frame and says whether to exclude it. Call Refresh after changing the list.
		public static readonly List<Func<Vector3, bool>> Exclusions = new();

		public string bodyName = "Humble Abode";
		[Tooltip("Fair Weather's prototype library (its meshes and materials); found from the scene's Fair Weather if empty")]
		public InstancePrototypes prototypes;
		public WildSettings settings = new();
		public ClimateSettings climate = new();
		public WildCatalogue catalogue = WildCatalogue.Default();

		/// What the main camera was given last frame
		public int DrawnInstances { get; private set; }
		public int DrawCalls { get; private set; }
		public long DrawnTriangles { get; private set; }
		public int CellCount => _cells.Count;

		// What its work costs on the main thread, since the last Timings (2026-10-07, chasing a stutter): each cell's
		// fill, the frame's fills together, the colliders' update and the drawing for a camera
		private readonly System.Diagnostics.Stopwatch _timer = new();
		private int _fills, _fillFrames;
		private double _fillMs, _fillMsMost, _frameFillMsMost, _collidersMs, _collidersMsMost, _drawMs, _drawMsMost;
		private int _colliderUpdates, _draws;

		/// What the wild's work has cost since the last call, then starts counting again
		public string Timings()
		{
			string report = $"wild: {_fills} cells filled (mean {(_fills > 0 ? _fillMs / _fills : 0):F2} ms, slowest {_fillMsMost:F2} ms; most in a frame {_frameFillMsMost:F2} ms over {_fillFrames} frames); " +
			                $"colliders {_colliderUpdates} updates (mean {(_colliderUpdates > 0 ? _collidersMs / _colliderUpdates : 0):F2} ms, slowest {_collidersMsMost:F2} ms); " +
			                $"drawing {_draws} cameras (mean {(_draws > 0 ? _drawMs / _draws : 0):F2} ms, slowest {_drawMsMost:F2} ms)";
			_fills = _fillFrames = _colliderUpdates = _draws = 0;
			_fillMs = _fillMsMost = _frameFillMsMost = _collidersMs = _collidersMsMost = _drawMs = _drawMsMost = 0;
			return report;
		}

		private static readonly int HabitatToWorld = Shader.PropertyToID("_HabitatToWorld");
		private const int Batch = 1023;

		/// More than the tallest caster stands from its root (m)
		private const float CasterHeight = 80;

		// Tiers of drawing, by what a thing is
		private const int TreeClass = 0, SmallClass = 1, GroundClass = 2, Classes = 3;

		private struct Part
		{
			public Mesh mesh;
			public int submesh;
			public Material material;
			public int triangles;
		}

		private class Proto
		{
			public Part[] near, far;
			public float height;
			public float trunkRadius;
			public bool castShadows;
		}

		private struct Trunk
		{
			public Vector3 position;
			public Quaternion rotation;
			public float radius, height;
		}

		private class Cell
		{
			public WildCell id;
			public Vector3 centre;           // on the ground, planet frame
			public Bounds bounds;            // planet frame
			public float angularRadius;      // radians, centre to corner
			public int[] groups;             // group key: prototype * Classes + class
			public Matrix4x4[][] matrices;   // per group
			public List<Trunk> trunks;
			public GameObject colliders;
		}

		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private Rigidbody _rb;
		private float _sea;
		private bool _hasSea;

		/// How far every place lies from the sea (m), baked over the whole planet: the sea's damp is the second thing
		/// that decides how wet a place is, after what the circulation brings its latitude. Null before it is baked,
		/// and then the rings of raycasts below stand in for it
		private CoastMap _coast;
		private int _perFace;
		private Proto[] _protos;
		private readonly Dictionary<WildPlant, int[]> _resolved = new();
		private readonly Dictionary<(Material, string), Material> _materials = new();
		private readonly Dictionary<(Mesh, string), Mesh> _recoloured = new();
		private readonly Dictionary<WildCell, Cell> _cells = new();
		private readonly List<(WildCell cell, float distance)> _queue = new();
		private readonly HashSet<WildCell> _wanted = new();
		private readonly Queue<WildCell> _search = new();
		private Vector3 _lastFillFrom = new(float.MaxValue, 0, 0);
		private float _nextFill, _nextColliders, _nextLog;
		private MaterialPropertyBlock _block;

		/// A property block per class and near/far, each with its cross-fade band (FairWeather/Instanced's _Fade*)
		private MaterialPropertyBlock[] _fadeBlocks;
		private static readonly int FadeModeId = Shader.PropertyToID("_FadeMode");
		private static readonly int FadeRangeId = Shader.PropertyToID("_FadeRange");
		private static readonly int FadeEndId = Shader.PropertyToID("_FadeEnd");

		/// Near draws dissolve out across their switch distance while far draws dissolve in over the same band; far
		/// draws (and ground plants, which have no stand-in) dissolve out towards the edge of their reach
		private void SetFades(Matrix4x4 bodyToWorld)
		{
			WildSettings s = settings;
			for (int cls = 0; cls < Classes; cls++)
			{
				float near = cls == TreeClass ? s.nearDistance : cls == SmallClass ? s.smallNearDistance : s.groundDistance;
				float band = cls == TreeClass ? s.treeFade : s.smallFade;
				float end = cls == TreeClass ? s.drawDistance : cls == SmallClass ? s.smallFarDistance : 0;
				MaterialPropertyBlock nearBlock = _fadeBlocks[cls * 2];
				MaterialPropertyBlock farBlock = _fadeBlocks[cls * 2 + 1];
				nearBlock.SetMatrix(HabitatToWorld, bodyToWorld);
				farBlock.SetMatrix(HabitatToWorld, bodyToWorld);
				if (cls == GroundClass)
				{
					// No stand-in: just dissolve out before the reach
					nearBlock.SetFloat(FadeModeId, 1);
					nearBlock.SetVector(FadeRangeId, new Vector4(near - band, near, 0, 0));
					nearBlock.SetVector(FadeEndId, Vector4.zero);
					continue;
				}

				nearBlock.SetFloat(FadeModeId, 1);
				nearBlock.SetVector(FadeRangeId, new Vector4(near - band, near + band, 0, 0));
				nearBlock.SetVector(FadeEndId, Vector4.zero);
				farBlock.SetFloat(FadeModeId, -1);
				farBlock.SetVector(FadeRangeId, new Vector4(near - band, near + band, 0, 0));
				farBlock.SetVector(FadeEndId, new Vector4(end - Mathf.Min(s.edgeFade, end * 0.3f), end, 0, 0));
			}
		}
		private List<Matrix4x4>[] _nearLists, _shadowLists, _farLists;
		private Transform _player, _ship;
		private readonly Plane[] _planes = new Plane[6];
		private readonly System.Diagnostics.Stopwatch _clock = new();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void AutoInstall()
		{
			if (InstallOnLoad)
			{
				Install();
			}
		}

		/// Put the wild on a planet (Humble Abode by default); does nothing if it's already there
		public static WildScatter Install(string bodyName = "Humble Abode")
		{
			if (Instance || !OldSystems.WildScatter)
			{
				return Instance;
			}
			foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
			{
				if (body.bodyName != bodyName || !body.GetComponent<PlanetRotation>())
				{
					continue;
				}
				WildScatter wild = new GameObject("Wild").AddComponent<WildScatter>();
				wild.bodyName = bodyName;
				return wild;
			}

			Debug.LogWarning($"WildScatter: no turning planet called {bodyName}");
			return null;
		}

		/// Throw away every filled cell, so they grow again (after a change to the exclusions or the settings)
		public void Refresh()
		{
			foreach (Cell cell in _cells.Values)
			{
				DropColliders(cell);
			}
			_cells.Clear();
			_queue.Clear();
			_resolved.Clear();
			_lastFillFrom = new Vector3(float.MaxValue, 0, 0);
		}

		private void OnEnable()
		{
			Instance = this;
			CameraEvents.PreCull -= Draw;
			CameraEvents.PreCull += Draw;
		}

		private void OnDisable()
		{
			CameraEvents.PreCull -= Draw;
			foreach (Cell cell in _cells.Values)
			{
				DropColliders(cell);
			}
			if (Instance == this)
			{
				Instance = null;
			}
		}

		private void OnDestroy()
		{
			foreach (Material material in _materials.Values)
			{
				if (material)
				{
					Destroy(material);
				}
			}

			_materials.Clear();
			foreach (Mesh mesh in _recoloured.Values)
			{
				if (mesh)
				{
					Destroy(mesh);
				}
			}
			_recoloured.Clear();
		}

		/// How far past the space elevator's base (its station and ramp) the ground stays clear (m)
		private const float ElevatorMargin = 20;

		private bool _elevatorClearing;
		private Vector3 _elevatorRadial;
		private float _elevatorCos;

		/// The space elevator's base and its ramp stand in a clearing: its baked site's flat terrace (sized to the base
		/// and its ramp), or without one, the base's measured reach (the elevator is built a second after load, so its
		/// direction is looked up when first needed)
		private bool ElevatorClearing(Vector3 point)
		{
			if (_elevatorRadial == Vector3.zero)
			{
				PlanetSites sites = _generator && _generator.body && _generator.body.shape ? _generator.body.shape.sites : null;
				if (sites && sites.TryGet(SpaceElevator.SiteName, out PlanetSite site))
				{
					_elevatorRadial = site.direction.normalized;
					_elevatorCos = Mathf.Cos(site.needs.radius / (site.height * sites.bodyRadius));
					return Vector3.Dot(point.normalized, _elevatorRadial) > _elevatorCos;
				}

				SpaceElevator elevator = SpaceElevator.Instance;
				if (!elevator || !elevator.Built || elevator.Body != _body)
				{
					return false;
				}
				_elevatorRadial = _body.transform.InverseTransformPoint(elevator.DockWorld).normalized;

				// The base's reach from the elevator's axis: the farthest point of its parts near the ground
				float reach = 0f;
				Vector3 axis = _body.transform.TransformDirection(_elevatorRadial);
				Vector3 centre = _body.transform.position;
				foreach (MeshFilter filter in elevator.GetComponentsInChildren<MeshFilter>())
				{
					if (!filter.sharedMesh)
					{
						continue;
					}
					Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
					foreach (Vector3 vertex in filter.sharedMesh.vertices)
					{
						Vector3 offset = toWorld.MultiplyPoint3x4(vertex) - centre;
						float along = Vector3.Dot(offset, axis);
						if (along > _sea + 1000)
						{
							continue;
						}
						reach = Mathf.Max(reach, (offset - axis * along).magnitude);
					}
				}

				_elevatorCos = Mathf.Cos((reach + ElevatorMargin) / _sea);
			}

			return Vector3.Dot(point.normalized, _elevatorRadial) > _elevatorCos;
		}

		/// Wait for the planet's collider (built in the first frames), then find everything needed
		private bool Ready()
		{
			if (_generator && _generator.TerrainReady && _protos != null)
			{
				return true;
			}
			if (!_body)
			{
				foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
				{
					if (body.bodyName == bodyName)
					{
						_body = body;
					}
				}

				if (!_body)
				{
					return false;
				}
				transform.SetParent(_body.transform, false);
				transform.localPosition = Vector3.zero;
				transform.localRotation = Quaternion.identity;
				gameObject.layer = _body.gameObject.layer;
			}

			if (!_generator)
			{
				_generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
			}
			if (!_generator)
			{
				return false;
			}
			// The planet's own collider (in tiles), made in its first frames
			if (!_generator.TerrainReady)
			{
				return false;
			}

			// Wait for the elevator too, so no cell is filled before its clearing is known
			if (SpaceElevator.Instance && !SpaceElevator.Instance.Built)
			{
				return false;
			}
			if (!_elevatorClearing)
			{
				_elevatorClearing = true;
				Exclusions.Add(ElevatorClearing);
			}

			_rb = _body.Rigidbody;
			_sea = _generator.GetOceanRadius();
			_hasSea = _sea > 0;
			if (!_hasSea)
			{
				_sea = _body.radius;
			}
			climate.planetRadius = _sea;
			_coast = CoastMap.Load();
			CelestialBodyShading shading = _generator.body ? _generator.body.shading : null;
			climate.iceLatitude = shading && shading.polarIce ? shading.iceLatitude : 91;
			_perFace = WildCell.PerFace(_sea, settings.cellSize);

			if (!prototypes)
			{
				prototypes = PlantLibrary.Find();
			}

			if (!prototypes)
			{
				Debug.LogWarning("WildScatter: no prototype library (Fair Weather's InstancePrototypes); nothing to draw");
				enabled = false;
				return false;
			}

			BuildProtos();
			return true;
		}

		/// The library's prototypes, with materials of our own: the same, but without Fair Weather's bounced light,
		/// which belongs to the ring (a planet gets only its real light)
		private void BuildProtos()
		{
			int count = prototypes.prototypes.Count;
			_protos = new Proto[count];
			_nearLists = new List<Matrix4x4>[count * Classes];
			_shadowLists = new List<Matrix4x4>[count * Classes];
			_farLists = new List<Matrix4x4>[count * Classes];
			for (int k = 0; k < count * Classes; k++)
			{
				_nearLists[k] = new List<Matrix4x4>();
				_shadowLists[k] = new List<Matrix4x4>();
				_farLists[k] = new List<Matrix4x4>();
			}

			for (int p = 0; p < count; p++)
			{
				InstancePrototypes.Prototype source = prototypes.prototypes[p];
				_protos[p] = new Proto
				{
					near = Parts(source.near, WildPalette.Family(source.name)),
					far = Parts(source.far, WildPalette.Family(source.name)),
					height = Mathf.Max(0.01f, source.height),
					trunkRadius = source.trunkRadius,
					castShadows = source.castShadows,
				};
			}
		}

		private static readonly int UseVertexColourId = Shader.PropertyToID("_UseVertexColour");

		private static bool VertexColoured(Material material) => material.HasProperty(UseVertexColourId) && material.GetFloat(UseVertexColourId) > 0.5f;

		/// A vertex-coloured mesh (the trees' far stand-ins) in the wild's palette: a copy with its colours mapped, made once
		/// per family; the code-built bushes keep their own
		private Mesh Recoloured(Mesh mesh, Material material, string family)
		{
			if (!VertexColoured(material) || !mesh.isReadable || family.StartsWith("WildBush") || family.StartsWith("WildTree"))
			{
				return mesh;
			}
			if (!_recoloured.TryGetValue((mesh, family), out Mesh copy))
			{
				copy = Instantiate(mesh);
				copy.name = mesh.name + " (wild)";
				Color[] colours = copy.colors;
				for (int i = 0; i < colours.Length; i++)
				{
					colours[i] = WildPalette.Map(family, colours[i]);
				}
				copy.colors = colours;
				_recoloured[(mesh, family)] = copy;
			}
			return copy;
		}

		private Part[] Parts(List<InstancePrototypes.Part> parts, string family)
		{
			List<Part> list = new List<Part>();
			foreach (InstancePrototypes.Part part in parts)
			{
				if (!part.mesh || !part.material)
				{
					continue;
				}
				if (!_materials.TryGetValue((part.material, family), out Material material))
				{
					material = new Material(part.material) { name = part.material.name + " (wild)", enableInstancing = true };
					if (material.HasProperty(OcclusionId))
					{
						material.SetFloat(OcclusionId, 0);
					}
					// The wild's own colours for the family (WildPalette: the pack's pastel colours bleached out under the
					// planet's real sun and sky; Majeric, 2026-10-07); the wild's copies only, Fair Weather keeps its look
					// (a stand-in coloured per vertex has a white material: its mesh is recoloured below)
					if (material.HasProperty(ColorId) && !VertexColoured(material))
					{
						material.SetColor(ColorId, WildPalette.Map(family, material.GetColor(ColorId)));
					}
					_materials[(part.material, family)] = material;
				}

				int submesh = Mathf.Clamp(part.submesh, 0, part.mesh.subMeshCount - 1);
				list.Add(new Part { mesh = Recoloured(part.mesh, material, family), submesh = submesh, material = material, triangles = (int)(part.mesh.GetIndexCount(submesh) / 3) });
			}

			return list.ToArray();
		}

		/// A plant's prototypes as indices in the library (the first few variants), missing names left out
		private int[] Resolve(WildPlant plant)
		{
			if (_resolved.TryGetValue(plant, out int[] indices))
			{
				return indices;
			}
			List<int> list = new List<int>();
			if (plant.prototypes != null)
			{
				foreach (string name in plant.prototypes)
				{
					if (list.Count >= settings.variantsPerPlant)
					{
						break;
					}
					int index = prototypes.IndexOf(name);
					if (index >= 0)
					{
						list.Add(index);
					}
					else
					{
						Debug.LogWarning($"WildScatter: {plant.label} wants the prototype {name}, which the library doesn't have");
					}
				}
			}

			indices = list.ToArray();
			_resolved[plant] = indices;
			return indices;
		}

		private void Update()
		{
			if (!Ready())
			{
				return;
			}

			Camera cam = Camera.main;
			if (!cam)
			{
				return;
			}
			Vector3 camLocal = _body.transform.InverseTransformPoint(cam.transform.position);
			bool moved = (camLocal - _lastFillFrom).sqrMagnitude > settings.cellSize * settings.cellSize / 16;
			if (moved || Time.time >= _nextFill)
			{
				_nextFill = Time.time + 1;
				_lastFillFrom = camLocal;
				FindWanted(camLocal);
			}

			// Fill the nearest missing cells, as many as the frame's budget allows
			_clock.Restart();
			bool filled = false;
			while (_queue.Count > 0 && _clock.Elapsed.TotalMilliseconds < settings.buildBudgetMs)
			{
				(WildCell cell, float distance) next = _queue[^1];
				_queue.RemoveAt(_queue.Count - 1);
				if (_cells.ContainsKey(next.cell) || !_wanted.Contains(next.cell))
				{
					continue;
				}
				_timer.Restart();
				_cells[next.cell] = Fill(next.cell);
				double ms = _timer.Elapsed.TotalMilliseconds;
				_fills++;
				_fillMs += ms;
				_fillMsMost = System.Math.Max(_fillMsMost, ms);
				filled = true;
			}
			if (filled)
			{
				_fillFrames++;
				_frameFillMsMost = System.Math.Max(_frameFillMsMost, _clock.Elapsed.TotalMilliseconds);
			}

			if (settings.colliders && Time.time >= _nextColliders)
			{
				_nextColliders = Time.time + 0.25f;
				_timer.Restart();
				UpdateColliders();
				double ms = _timer.Elapsed.TotalMilliseconds;
				_colliderUpdates++;
				_collidersMs += ms;
				_collidersMsMost = System.Math.Max(_collidersMsMost, ms);
			}

			if (settings.logBudget && Time.time >= _nextLog)
			{
				_nextLog = Time.time + 5;
				Debug.Log($"WildScatter: {_cells.Count} cells, {DrawnInstances} instances, {DrawCalls} draw calls, " +
				          $"{DrawnTriangles / 1000}k triangles (main camera, shadows not counted)");
			}
		}

		/// The cells within reach of the camera, found outwards from the one under it; cells out of reach are dropped
		private void FindWanted(Vector3 camLocal)
		{
			_wanted.Clear();
			_queue.Clear();
			float height = camLocal.magnitude - _sea;
			if (height < settings.maxCameraHeight && camLocal.sqrMagnitude > 1)
			{
				Vector3 camDir = camLocal.normalized;
				float reach = (settings.fillDistance + settings.cellSize) / _sea;   // radians
				WildCell start = WildCell.Of(camDir, _perFace);
				_search.Clear();
				_search.Enqueue(start);
				_wanted.Add(start);
				while (_search.Count > 0 && _wanted.Count < 4000)
				{
					WildCell cell = _search.Dequeue();
					float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(cell.Centre(_perFace), camDir), -1, 1));
					if (!_cells.ContainsKey(cell))
					{
						_queue.Add((cell, angle));
					}
					for (int n = 0; n < 4; n++)
					{
						WildCell next = cell.Step(n == 0 ? 1 : n == 1 ? -1 : 0, n == 2 ? 1 : n == 3 ? -1 : 0, _perFace);
						if (_wanted.Contains(next))
						{
							continue;
						}
						if (Vector3.Dot(next.Centre(_perFace), camDir) < Mathf.Cos(reach))
						{
							continue;
						}
						_wanted.Add(next);
						_search.Enqueue(next);
					}
				}

				// Nearest last, so it's taken first
				_queue.Sort((a, b) => b.distance.CompareTo(a.distance));
			}

			// Drop cells well out of reach
			float keep = Mathf.Cos((settings.fillDistance + settings.cellSize * 3) / _sea);
			Vector3 dir = camLocal.normalized;
			List<WildCell> drop = null;
			foreach (KeyValuePair<WildCell, Cell> pair in _cells)
			{
				if (_wanted.Contains(pair.Key))
				{
					continue;
				}
				if (height < settings.maxCameraHeight * 1.2f && Vector3.Dot(pair.Value.centre.normalized, dir) >= keep)
				{
					continue;
				}
				(drop ??= new List<WildCell>()).Add(pair.Key);
			}

			if (drop == null)
			{
				return;
			}
			foreach (WildCell id in drop)
			{
				DropColliders(_cells[id]);
				_cells.Remove(id);
			}
		}

		/// World pose of the planet's frame as the physics has it (the collider's pose)
		private Matrix4x4 PhysicsToWorld => World.PlanetPose.LocalToPhysics(_body);

		/// The ground under a direction (planet frame): the point and its normal, from the planet's collider
		private bool Ground(Vector3 direction, Matrix4x4 toWorld, Matrix4x4 toLocal, out Vector3 point, out Vector3 normal)
		{
			Vector3 top = direction * (_sea * 1.2f);
			Ray ray = new Ray(toWorld.MultiplyPoint3x4(top), toWorld.MultiplyVector(-direction).normalized);
			if (_generator.RaycastTerrain(ray, out RaycastHit hit, _sea * 0.4f))
			{
				point = toLocal.MultiplyPoint3x4(hit.point);
				normal = toLocal.MultiplyVector(hit.normal).normalized;
				return true;
			}

			point = normal = Vector3.zero;
			return false;
		}

		/// How far it is to the sea from a direction in the planet's own frame (m), or -1 if nothing knows: the baked
		/// field, which measures it over the whole planet and so agrees with the ground's own colouring
		private float CoastDistance(Vector3 localDirection)
		{
			return _coast != null ? _coast.At(localDirection) : -1;
		}

		/// How far it is to the sea from a cell (m, roughly): the baked field where there is one, else rings of samples,
		/// widening, until one is under water. The rings stop at 4 km and cost 32 raycasts a cell, which is why the
		/// field is worth baking
		private float SeaDistance(Vector3 centreDir, Matrix4x4 toWorld, Matrix4x4 toLocal)
		{
			if (!_hasSea)
			{
				return 1e5f;
			}
			if (_coast != null)
			{
				return _coast.At(centreDir);
			}
			Vector3 east = Vector3.Cross(Vector3.up, centreDir);
			if (east.sqrMagnitude < 1e-6f)
			{
				east = Vector3.right;
			}
			east.Normalize();
			Vector3 north = Vector3.Cross(centreDir, east);
			foreach (float distance in new[] { 150f, 400f, 1000f, 2500f })
			{
				float angle = distance / _sea;
				for (int k = 0; k < 8; k++)
				{
					float bearing = k * Mathf.PI / 4 + distance;
					Vector3 across = east * Mathf.Cos(bearing) + north * Mathf.Sin(bearing);
					Vector3 dir = centreDir * Mathf.Cos(angle) + across * Mathf.Sin(angle);
					if (!Ground(dir, toWorld, toLocal, out Vector3 p, out _))
					{
						continue;
					}
					if (p.magnitude < _sea)
					{
						return distance;
					}
				}
			}

			return 4000;
		}

		private static float SmoothStep(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

		/// A plant already set in the cell being grown, for spacing the next ones
		private struct Placed
		{
			public Vector3 dir;
			public float reach;
			public bool tree;
		}

		private readonly List<Placed> _placed = new();

		/// Whether a plant at dir, reaching this far, stands clear of those already set: trees a share of their two
		/// crowns apart; everything else clear of the trunks and of each other
		private bool Clear(Vector3 dir, float reach, bool tree)
		{
			foreach (Placed other in _placed)
			{
				float apart = (other.dir - dir).magnitude * _sea;
				float need = tree && other.tree ? (reach + other.reach) * settings.crownSpacing
					: other.tree ? Mathf.Max(settings.trunkClearance, other.reach * 0.2f) + reach * 0.5f
					: tree ? Mathf.Max(settings.trunkClearance, reach * 0.2f) + other.reach * 0.5f
					: (reach + other.reach) * 0.8f;
				if (apart < need)
				{
					return false;
				}
			}

			return true;
		}

		/// What a land-use region does to the wild: the woods it pulls towards (and how hard), and its bushes, rocks and
		/// ground plants relative to the band's
		private struct LandCover
		{
			public float wood, pull, bushes, rocks, ground;
			public bool bare;

			public LandCover(float wood, float pull, float bushes = 1, float rocks = 1, float ground = 1)
			{
				this.wood = wood;
				this.pull = pull;
				this.bushes = bushes;
				this.rocks = rocks;
				this.ground = ground;
				bare = false;
			}
		}

		private static readonly LandCover NoMap = new(0, 0);
		private static readonly LandCover Bare = new(0, 0) { bare = true };

		private LandUseMap _landUse;
		private bool _landUseTried;

		/// The wild's cover where a direction falls on the land-use map (as before, noise alone, without a map)
		private LandCover Land(Vector3 dir)
		{
			if (!_landUseTried)
			{
				_landUseTried = true;
				_landUse = LandUseMap.Load();
			}

			if (_landUse == null)
			{
				return NoMap;
			}
			LandUseRegion region = _landUse.At(dir);
			// A settlement's or post's own region grows like gardens gone wild; outside its built ground it's the wild's
			LandUse use = region.Use is LandUse.TownCentre or LandUse.Suburb or LandUse.Village or LandUse.CityCore or LandUse.CityDistrict
				? LandUse.Meadow : region.Use;
			return CoverOf(use);
		}

		/// The share of woods (0 none, 1 dense forest) the wild pulls towards in a land use: for the Geometry Nodes wild
		/// (HumbleAbodeGround, Terrain/Planet Cells), the same table as the scatter's
		public static float WoodOf(LandUse use) => CoverOf(use).wood;

		/// How a land use shares out a kind of the wild against the band's own density (0 where it's bare: the ice):
		/// the same table as the scatter's
		public static float ShareOf(LandUse use, WildKind kind)
		{
			LandCover cover = CoverOf(use);
			if (cover.bare)
			{
				return 0;
			}
			return kind switch
			{
				WildKind.Bush => cover.bushes,
				WildKind.Rock => cover.rocks,
				WildKind.Ground => cover.ground,
				_ => 1,
			};
		}

		/// What each land use does to the wild
		private static LandCover CoverOf(LandUse use) => use switch
		{
			// A city's parks, left alone: open woodland over long grass
			LandUse.CityPark => new LandCover(0.35f, 0.8f, 0.9f, 0.4f, 1.4f),
			LandUse.Forest => new LandCover(1, 0.85f, 0.8f),
			LandUse.Grassland => new LandCover(0.04f, 0.9f, 0.6f, 0.8f, 1.3f),
			LandUse.Meadow => new LandCover(0.1f, 0.85f, 0.7f, 0.5f, 1.5f),
			LandUse.Orchard => new LandCover(0.2f, 0.85f, 0.5f, 0.4f, 1.2f),
			LandUse.Scrub => new LandCover(0.08f, 0.85f, 1.6f, 1.4f, 0.7f),
			LandUse.Marsh => new LandCover(0.25f, 0.7f, 1.3f, 0.3f, 1.6f),
			LandUse.Mountain => new LandCover(0.12f, 0.6f, 0.7f, 2.5f, 0.6f),
			LandUse.Tundra => new LandCover(0.03f, 0.9f, 0.8f, 1.6f),
			LandUse.Beach => new LandCover(0, 0.95f, 0.3f, 0.6f, 0.4f),
			LandUse.Ruins => new LandCover(0.5f, 0.5f, 1.2f, 1.5f, 1.2f),
			LandUse.ElevatorBase or LandUse.Stewardship => new LandCover(0.06f, 0.8f, 0.6f, 0.8f, 1.2f),
			LandUse.Ice => Bare,
			// Sea and lake regions: the slivers of shore inside them, thinly
			_ => new LandCover(0.05f, 0.8f, 0.5f, 0.8f, 0.6f),
		};

		/// Grow one cell: candidates across it, each kept or not by the climate there and by room to grow, then set on
		/// the ground. Trees come first, one candidate to each square of a grid sized to the densest woods, jittered
		/// within it: an even spread with no two trunks together, even across a cell's edge (a pattern like the
		/// blue-noise and Poisson-disc sampling games place vegetation with). Bushes, rocks and ground plants then fall
		/// at random in the room the trees leave.
		private Cell Fill(WildCell id)
		{
			Matrix4x4 toWorld = PhysicsToWorld;
			Matrix4x4 toLocal = toWorld.inverse;
			Vector3 centreDir = id.Centre(_perFace);
			Cell cell = new Cell { id = id, trunks = new List<Trunk>() };
			cell.angularRadius = Mathf.Acos(Mathf.Clamp(Vector3.Dot(centreDir, id.Direction(0, 0, _perFace)), -1, 1));
			bool groundAtCentre = Ground(centreDir, toWorld, toLocal, out Vector3 centrePoint, out _);
			cell.centre = groundAtCentre ? centrePoint : centreDir * _sea;
			cell.bounds = new Bounds(cell.centre, Vector3.zero);
			Dictionary<int, List<Matrix4x4>> groups = new Dictionary<int, List<Matrix4x4>>();

			// A cell all under the sea grows nothing (its centre and four corners well under water)
			int wet = 0;
			foreach ((float u, float v) in new[] { (0.5f, 0.5f), (0.02f, 0.02f), (0.98f, 0.02f), (0.02f, 0.98f), (0.98f, 0.98f) })
			{
				if (Ground(id.Direction(u, v, _perFace), toWorld, toLocal, out Vector3 p, out _) && p.magnitude < _sea - 3)
				{
					wet++;
				}
			}

			WildMap map = settings.fromMap ? WildMap.Load() : null;
			if (map != null && (!_hasSea || wet < 5))
			{
				FillFromMap(map, id, cell, groups, toWorld, toLocal);
			}
			else if (!_hasSea || wet < 5)
			{
				float cellHeight = cell.centre.magnitude - _sea;
				float seaDistance = SeaDistance(centreDir, toWorld, toLocal);
				float areaHa = id.Area(_sea, _perFace) / 10000;
				WildRandom rng = new WildRandom(id.Seed(settings.seed, 0));
				_placed.Clear();
				for (WildKind kind = WildKind.Tree; kind <= WildKind.Ground; kind++)
				{
					float most = catalogue.MaxDensity(kind) * (kind == WildKind.Ground ? settings.groundDensity : 1);
					if (kind == WildKind.Tree)
					{
						// A grid with one square per tree at the densest; the density test then thins it
						int side = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(most * areaHa)));
						for (int i = 0; i < side * side; i++)
						{
							Candidate(kind, most, id, cellHeight, seaDistance, ref rng, toWorld, toLocal, cell, groups,
								new Vector2((i % side + 0.5f) / side, (i / side + 0.5f) / side), 1f / side);
						}

						continue;
					}

					int candidates = Mathf.FloorToInt(most * areaHa + rng.Next());
					for (int c = 0; c < candidates; c++)
					{
						Candidate(kind, most, id, cellHeight, seaDistance, ref rng, toWorld, toLocal, cell, groups, Vector2.zero, 0);
					}
				}
			}

			List<int> keys = new List<int>(groups.Keys);
			keys.Sort();
			cell.groups = keys.ToArray();
			cell.matrices = new Matrix4x4[keys.Count][];
			for (int g = 0; g < keys.Count; g++)
			{
				cell.matrices[g] = groups[keys[g]].ToArray();
			}
			cell.bounds.Expand(2);
			return cell;
		}

		/// Grows one cell from the baked wild map (Majeric, 2026-10-07: the layout baked once, read here): every map cell
		/// (7 m) whose middle falls in this cell, its tree where the map has one (the band's tree it names, as tall as
		/// its age), its rock or log, and bushes and ground plants at its understorey's share of the band's densities.
		/// Where in the map cell, which model, the turn and the small things' sizes come from hashing the map cell's number,
		/// so a place always grows the same.
		private void FillFromMap(WildMap map, WildCell id, Cell cell, Dictionary<int, List<Matrix4x4>> groups, Matrix4x4 toWorld, Matrix4x4 toLocal)
		{
			int n = map.Resolution;
			int seed = settings.seed;
			float mapCellHa = WildMap.CellSize * WildMap.CellSize / 10000;
			// Room is checked against this cell's plants only (left uncleared, the list grew with every cell and each fill
			// took 100 ms: the stutter, 2026-10-07)
			_placed.Clear();
			// The map cells in this cell: sampled at half a map cell across it, each kept once, if its middle is inside
			HashSet<int> seen = new HashSet<int>();
			List<int> inside = new List<int>();
			Vector3 c00 = id.Direction(0, 0, _perFace) * _sea, c10 = id.Direction(1, 0, _perFace) * _sea;
			int steps = Mathf.Max(2, Mathf.CeilToInt((c10 - c00).magnitude / (WildMap.CellSize / 2)));
			for (int b = 0; b <= steps; b++)
			{
				for (int a = 0; a <= steps; a++)
				{
					int c = map.CellAt(id.Direction(a / (float)steps, b / (float)steps, _perFace));
					if (!seen.Add(c))
					{
						continue;
					}
					int f = c / (n * n), ci = c % n, cj = c / n % n;
					if (WildCell.Of(CubeSphereGrid.CellDirection(f, ci, cj, n), _perFace).Equals(id))
					{
						inside.Add(c);
					}
				}
			}
			inside.Sort();
			// The woodland's edge band (WoodlandEdge): how deep in the wood, or how far out in the open, each map cell
			// lies, so the trees, the shrubs and the ground plants fade out across it instead of the wood stopping dead
			EdgeBand edges = EdgeBand.Over(map, inside);

			// Trees first, so the small things keep clear of their trunks
			for (int pass = 0; pass < 2; pass++)
			{
				foreach (int c in inside)
				{
					ushort bits = map.Cells[c];
					WildBand band = catalogue[(ClimateBand)WildMap.Band(bits)];
					if (band == null)
					{
						continue;
					}
					int f = c / (n * n), ci = c % n, cj = c / n % n;
					Vector3 At(int salt, float jitter)
					{
						float s = (ci + 0.5f + (GeometryNodes.GeoRandom.Value(c, seed, salt) - 0.5f) * jitter) / n * 2 - 1;
						float t = (cj + 0.5f + (GeometryNodes.GeoRandom.Value(c, seed, salt + 1) - 0.5f) * jitter) / n * 2 - 1;
						return CubeSphereGrid.Direction(f, s, t);
					}
					float Draw(int salt) => GeometryNodes.GeoRandom.Value(c, seed, salt);

					int age = WildMap.Age(bits);
					if (pass == 0)
					{
						if (age > 0)
						{
							List<WildPlant> trees = TreesOf(band);
							int which = WildMap.TreePlant(bits);
							if (which < trees.Count)
							{
								WildPlant tree = trees[which];
								float height = Mathf.Lerp(tree.height.x, tree.height.y, age / (float)WildMap.MaxAge);
								// Edge trees grow lower the nearer the wood's edge they stand (Majeric, 2026-10-07: woodland edges)
								height *= WoodlandEdge.TreeHeight(edges.Depth(c));
								Place(WildKind.Tree, tree, At(10, settings.treeJitter), height, Draw(12) * 360, Draw(13), false, toWorld, toLocal, cell, groups);
							}
						}
						continue;
					}

					// Following the land (Majeric, 2026-10-07): rocks from the ground's geology (a parent boulder with
					// smaller stones by it, a group's members, small stones), bushes in Kerr's thickets (one to three a cell),
					// shade plants, logs and stumps under and beside trees, grasses and flowers in the open
					bool shaded = edges.Depth(c) >= -1;
					int role = WildMap.RockRole(bits);
					// A tor's core (a parent beside two or more others, RockGeology): a stack, three big boulders on the
					// ground and a fourth lifted onto them
					if (role == RockGeology.Parent && ParentsBeside(map, f, ci, cj) >= 2)
					{
						float biggest = BiggestRock(band);
						for (int r = 0; r < 4; r++)
						{
							int salt = 300 + r * 10;
							bool top = r == 3;
							float scale = (top ? 1.4f : 1.8f) + 0.6f * Draw(salt + 6);
							PlaceSmall(WildKind.Rock, band, At(salt, top ? 0.15f : 0.7f), Draw(salt + 2), 1, Draw(salt + 4), Draw(salt + 5), false, cell, groups, toWorld, toLocal, scale,
								top ? biggest * 1.8f * 0.55f : 0);
						}
						role = RockGeology.None;
					}
					if (role > 0)
					{
						int rocks = role == RockGeology.Parent ? 2 + (Draw(101) < 0.5f ? 1 : 0) : role == RockGeology.Member ? 1 + (Draw(101) < 0.4f ? 1 : 0) : 1;
						for (int r = 0; r < rocks; r++)
						{
							int salt = 110 + r * 10;
							// A parent's first stone is the boulder, half again the band's biggest; the rest by the role
							bool boulder = role == RockGeology.Parent && r == 0;
							float size = boulder ? 1 : role == RockGeology.Small ? 0.3f * Draw(salt + 3) : 0.3f + 0.5f * Draw(salt + 3);
							float scale = boulder ? 1.5f + 0.6f * Draw(salt + 6) : role == RockGeology.Small ? 0.7f : 1;
							PlaceSmall(WildKind.Rock, band, At(salt, boulder ? 0.4f : 1), Draw(salt + 2), size, Draw(salt + 4), Draw(salt + 5), false, cell, groups, toWorld, toLocal, scale);
						}
					}
					// A thicket cell: six to eight bushes of one kind, well grown, packed so they touch and overlap, so a thicket
					// reads as one dense mass (three or four spread over the cell still looked scattered)
					if (WildMap.Bush(bits))
					{
						int bushes = 6 + Mathf.FloorToInt(Draw(201) * 3);
						float kind = Draw(212);
						for (int b = 0; b < bushes; b++)
						{
							int salt = 210 + b * 10;
							PlaceSmall(WildKind.Bush, band, At(salt, 1), kind, 0.45f + 0.55f * Draw(salt + 3), Draw(salt + 4), Draw(salt + 5), shaded, cell, groups, toWorld, toLocal,
								1.25f, 0, false);
						}
					}
					// Ground plants in clumps, never one by one (Majeric, 2026-10-07: "I don't want any salt-and-pepper
					// scattering"): a cell that draws one grows a patch of four to seven of a kind about 1.5 m across, at a fifth
					// of the chance, so the land's density is kept; most patches in the herb fringe just outside the trees,
					// thinning to the open meadow's own a few cells further out (WoodlandEdge.HerbFringe)
					if (Draw(40) < band.ground * settings.groundDensity * WildMap.GroundShare(bits) * WoodlandEdge.HerbFringe(edges.Depth(c)) * mapCellHa / 5)
					{
						Vector3 middle = At(41, 0.7f);
						Vector3 across = Vector3.Cross(middle, Mathf.Abs(middle.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
						Vector3 along = Vector3.Cross(middle, across);
						float kind = Draw(43);
						int patch = 4 + Mathf.FloorToInt(Draw(47) * 4);
						for (int g = 0; g < patch; g++)
						{
							int salt = 400 + g * 10;
							float angle = Draw(salt) * Mathf.PI * 2, reach = 0.75f * Mathf.Sqrt(Draw(salt + 1)) / _sea;
							Vector3 dir = (middle + (across * Mathf.Cos(angle) + along * Mathf.Sin(angle)) * reach).normalized;
							PlaceSmall(WildKind.Ground, band, dir, kind, Draw(salt + 2), Draw(salt + 3), Draw(salt + 4), shaded, cell, groups, toWorld, toLocal, 1, 0, false);
						}
					}
				}
			}
		}

		private readonly Dictionary<WildBand, List<WildPlant>> _treesOf = new();

		/// The woodland edge band over one patch's map cells (WoodlandEdge): a window of each face the patch's cells fall
		/// on, widened by the band's reach so every depth in it is the one the whole face would give, chamfered once a
		/// fill. The bake reads the band through the same class, so the two agree.
		private sealed class EdgeBand
		{
			private readonly int _n;
			private readonly List<Window> _windows = new();

			private readonly struct Window
			{
				public readonly int Face, FromI, FromJ, Width, Height;
				public readonly sbyte[] Depths;

				public Window(WildMap map, int face, int fromI, int fromJ, int width, int height)
				{
					Face = face;
					FromI = fromI;
					FromJ = fromJ;
					Width = width;
					Height = height;
					int n = map.Resolution;
					bool[] treed = new bool[width * height];
					for (int j = 0; j < height; j++)
					{
						for (int i = 0; i < width; i++)
						{
							treed[j * width + i] = WildMap.Age(map.Cells[(face * n + (fromJ + j)) * n + fromI + i]) > 0;
						}
					}
					Depths = WoodlandEdge.Depths(treed, width, height);
				}

				public bool Holds(int face, int i, int j) =>
					face == Face && i >= FromI && j >= FromJ && i < FromI + Width && j < FromJ + Height;

				public float Depth(int i, int j) => Depths[(j - FromJ) * Width + i - FromI];
			}

			/// The band over the map cells of one patch
			public static EdgeBand Over(WildMap map, List<int> inside)
			{
				EdgeBand band = new EdgeBand(map);
				int n = map.Resolution;
				// The cells' bounds on each face they fall on (a patch at a face's edge falls on two)
				Dictionary<int, Vector4> bounds = new Dictionary<int, Vector4>();
				foreach (int c in inside)
				{
					int f = c / (n * n), i = c % n, j = c / n % n;
					if (bounds.TryGetValue(f, out Vector4 box))
					{
						bounds[f] = new Vector4(Mathf.Min(box.x, i), Mathf.Min(box.y, j), Mathf.Max(box.z, i), Mathf.Max(box.w, j));
					}
					else
					{
						bounds[f] = new Vector4(i, j, i, j);
					}
				}
				foreach (KeyValuePair<int, Vector4> face in bounds)
				{
					int fromI = Mathf.Max(0, (int)face.Value.x - WoodlandEdge.Reach);
					int fromJ = Mathf.Max(0, (int)face.Value.y - WoodlandEdge.Reach);
					int toI = Mathf.Min(n - 1, (int)face.Value.z + WoodlandEdge.Reach);
					int toJ = Mathf.Min(n - 1, (int)face.Value.w + WoodlandEdge.Reach);
					band._windows.Add(new Window(map, face.Key, fromI, fromJ, toI - fromI + 1, toJ - fromJ + 1));
				}
				return band;
			}

			private EdgeBand(WildMap map)
			{
				_n = map.Resolution;
			}

			/// A map cell's depth from the wood's edge, in cells (positive in the wood, negative in the open)
			public float Depth(int cell)
			{
				int face = cell / (_n * _n), i = cell % _n, j = cell / _n % _n;
				foreach (Window window in _windows)
				{
					if (window.Holds(face, i, j))
					{
						return window.Depth(i, j);
					}
				}
				return WoodlandEdge.Reach;
			}
		}

		/// How many of a map cell's four neighbours on its face are rock parents
		private static int ParentsBeside(WildMap map, int face, int i, int j)
		{
			int n = map.Resolution, count = 0;
			foreach ((int di, int dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
			{
				int a = i + di, b = j + dj;
				if (a >= 0 && b >= 0 && a < n && b < n && WildMap.RockRole(map.Cells[(face * n + b) * n + a]) == RockGeology.Parent)
				{
					count++;
				}
			}
			return count;
		}

		/// The tallest a band's rocks grow (m)
		private static float BiggestRock(WildBand band)
		{
			float most = 1;
			foreach (WildPlant p in band.plants)
			{
				if (p.kind == WildKind.Rock)
				{
					most = Mathf.Max(most, p.height.y);
				}
			}
			return most;
		}

		/// A band's trees, in the catalogue's order (the map's tree bits number them)
		private List<WildPlant> TreesOf(WildBand band)
		{
			if (!_treesOf.TryGetValue(band, out List<WildPlant> trees))
			{
				trees = band.plants.FindAll(p => p.kind == WildKind.Tree);
				_treesOf[band] = trees;
			}
			return trees;
		}

		/// A bush, rock or ground plant from the map: the band's plants of the kind that like the wetness there and its
		/// shade (in a tree's shade or the open), by weight, sized at random within its heights
		private void PlaceSmall(WildKind kind, WildBand band, Vector3 dir, float pickPlant, float pickHeight, float yaw, float pickVariant, bool shaded,
			Cell cell, Dictionary<int, List<Matrix4x4>> groups, Matrix4x4 toWorld, Matrix4x4 toLocal, float sizeScale = 1, float lift = 0, bool room = true)
		{
			float wetness = Climate.Sample(dir, Mathf.Max(0, cell.centre.magnitude - _sea), CoastDistance(dir), climate).wetness;
			bool Grows(WildPlant p) => p.kind == kind && wetness >= p.wetness.x && wetness <= p.wetness.y &&
			                          (p.shade == WildShade.Any || p.shade == (shaded ? WildShade.Shade : WildShade.Open));
			float total = 0;
			foreach (WildPlant p in band.plants)
			{
				if (Grows(p))
				{
					total += p.weight;
				}
			}
			if (total <= 0)
			{
				return;
			}
			float x = pickPlant * total;
			WildPlant plant = null;
			foreach (WildPlant p in band.plants)
			{
				if (!Grows(p))
				{
					continue;
				}
				plant = p;
				if ((x -= p.weight) <= 0)
				{
					break;
				}
			}
			Place(kind, plant, dir, Mathf.Lerp(plant.height.x, plant.height.y, pickHeight) * sizeScale, yaw * 360, pickVariant, room && lift <= 0, toWorld, toLocal, cell, groups, lift);
		}

		private void Candidate(WildKind kind, float most, WildCell id, float cellHeight, float seaDistance, ref WildRandom rng,
			Matrix4x4 toWorld, Matrix4x4 toLocal, Cell cell, Dictionary<int, List<Matrix4x4>> groups, Vector2 square, float squareSize)
		{
			// Draw every random number up front, so a candidate turned down doesn't shift the ones after it
			float u = rng.Next();
			float v = rng.Next();
			float pickBand = rng.Next();
			float keep = rng.Next();
			float pickPlant = rng.Next();
			float pickVariant = rng.Next();
			float pickHeight = rng.Next();
			float yaw = rng.Next() * 360;
			float iceRoll = rng.Next();

			// In a grid square (trees): jittered about its centre; otherwise anywhere in the cell
			if (squareSize > 0)
			{
				u = square.x + (u - 0.5f) * squareSize * settings.treeJitter;
				v = square.y + (v - 0.5f) * squareSize * settings.treeJitter;
			}

			Vector3 dir = id.Direction(u, v, _perFace);
			ClimateSample here = Climate.Sample(dir, cellHeight, seaDistance, climate);
			if (here.ice > iceRoll)
			{
				return;
			}
			WildBand band = catalogue[here.Pick(pickBand)];
			if (band == null)
			{
				return;
			}

			// Woods and clearings: a noise patches the land, more of it wooded where it's wet
			float cover = ClimateNoise.Fbm(dir * (_sea / Mathf.Max(1, settings.woodScale)), settings.seed + 21, 3) + 0.5f;
			float threshold = 1 - Mathf.Clamp01(band.woodland + (here.wetness - 0.5f) * 0.4f);
			float wood = SmoothStep(threshold - 0.06f, threshold + 0.06f, cover);
			// The land-use map's region pulls that towards its own character: forest dense, grassland open, scrub and
			// mountain rocky, ice bare (the noise still breaks up each region's edges)
			LandCover land = Land(dir);
			if (land.bare)
			{
				return;
			}
			wood = Mathf.Lerp(wood, land.wood, land.pull);
			float density = kind switch
			{
				WildKind.Tree => Mathf.Lerp(band.openTrees, band.trees, wood),
				WildKind.Bush => band.bushes * (1 - 0.6f * wood) * land.bushes,
				WildKind.Rock => band.rocks * land.rocks,
				_ => band.ground * settings.groundDensity * (0.4f + 0.6f * wood) * land.ground,
			};
			if (keep * most >= density)
			{
				return;
			}

			// Which plant: the band's plants of this kind that like this wetness, by weight
			WildPlant plant = null;
			float total = 0f;
			foreach (WildPlant p in band.plants)
			{
				if (p.kind == kind && here.wetness >= p.wetness.x && here.wetness <= p.wetness.y)
				{
					total += p.weight;
				}
			}

			if (total <= 0)
			{
				return;
			}
			float x = pickPlant * total;
			foreach (WildPlant p in band.plants)
			{
				if (p.kind != kind || here.wetness < p.wetness.x || here.wetness > p.wetness.y)
				{
					continue;
				}
				plant = p;
				if ((x -= p.weight) <= 0)
				{
					break;
				}
			}

			Place(kind, plant, dir, Mathf.Lerp(plant.height.x, plant.height.y, pickHeight), yaw, pickVariant, true, toWorld, toLocal, cell, groups);
		}

		/// Sets one plant on the ground in a cell: room to grow (unless it's the map's tree), the ground under it, not in
		/// the sea, not too steep, not in a clearing; then sunk, turned, batched by prototype, and its trunk kept for the
		/// colliders
		private void Place(WildKind kind, WildPlant plant, Vector3 dir, float height, float yaw, float pickVariant, bool checkRoom, Matrix4x4 toWorld,
			Matrix4x4 toLocal, Cell cell, Dictionary<int, List<Matrix4x4>> groups, float lift = 0)
		{
			int[] variants = Resolve(plant);
			if (variants.Length == 0)
			{
				return;
			}

			// Room to grow, before the ground is looked up (the cheap test first; the map's trees are Kerr's, a cell
			// apart, and keep their places)
			bool isTree = kind == WildKind.Tree;
			float reach = height * (isTree ? settings.crownRatio : kind == WildKind.Ground ? 0.25f : settings.smallRatio);
			if (checkRoom && !Clear(dir, reach, isTree))
			{
				return;
			}

			// On the ground: not under the sea, not too steep, not where something else has the land
			if (!Ground(dir, toWorld, toLocal, out Vector3 point, out Vector3 normal))
			{
				return;
			}
			Vector3 radial = point.normalized;
			if (_hasSea && point.magnitude - _sea < plant.minAboveSea)
			{
				return;
			}
			float slope = Vector3.Angle(normal, radial);
			if (slope > plant.maxSlope)
			{
				return;
			}
			foreach (Func<Vector3, bool> exclude in Exclusions)
			{
				if (exclude != null && exclude(point))
				{
					return;
				}
			}

			int index = variants[Mathf.Min(variants.Length - 1, (int)(pickVariant * variants.Length))];
			Proto proto = _protos[index];
			float scale = height / proto.height;
			_placed.Add(new Placed { dir = dir, reach = reach, tree = isTree });
			Vector3 up = plant.followGround ? normal : radial;
			Quaternion rotation = Quaternion.AngleAxis(yaw, up) * Quaternion.FromToRotation(Vector3.up, up);
			// Sunk a little, more on a slope so the downhill side of the base doesn't show daylight
			float sink = plant.sink + Mathf.Tan(Mathf.Min(slope, 60) * Mathf.Deg2Rad) * Mathf.Min(0.6f, height * 0.05f);
			// (lifted: a tor's top boulder, sat on the ones below it)
			Vector3 position = point - radial * sink + radial * lift;
			Matrix4x4 matrix = Matrix4x4.TRS(position, rotation, Vector3.one * scale) * prototypes.prototypes[index].model;

			int cls = kind == WildKind.Tree ? TreeClass : kind == WildKind.Ground ? GroundClass : SmallClass;
			int key = index * Classes + cls;
			if (!groups.TryGetValue(key, out List<Matrix4x4> list))
			{
				groups[key] = list = new List<Matrix4x4>();
			}
			list.Add(matrix);
			cell.bounds.Encapsulate(position);
			cell.bounds.Encapsulate(position + up * height);

			if (proto.trunkRadius > 0 && kind != WildKind.Ground)
			{
				cell.trunks.Add(new Trunk
				{
					position = position,
					rotation = Quaternion.FromToRotation(Vector3.up, up),
					radius = Mathf.Max(0.2f, proto.trunkRadius * height),
					height = height,
				});
			}
		}

		/// Each camera, just before it renders: cull the cells (distance, the horizon, the view), sort what's left into
		/// full meshes, stand-ins and shadow casters, and draw each prototype's lists in as few calls as it takes
		private void Draw(Camera cam)
		{
			_timer.Restart();
			DrawFor(cam);
			double ms = _timer.Elapsed.TotalMilliseconds;
			_draws++;
			_drawMs += ms;
			_drawMsMost = System.Math.Max(_drawMsMost, ms);
		}

		private void DrawFor(Camera cam)
		{
			if (_protos == null || !_body || !cam || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection)
			{
				return;
			}
			bool main = cam == Camera.main;
			if (main)
			{
				DrawnInstances = DrawCalls = 0;
				DrawnTriangles = 0;
			}

			if (_cells.Count == 0)
			{
				return;
			}

			_block ??= new MaterialPropertyBlock();
			if (_fadeBlocks == null)
			{
				_fadeBlocks = new MaterialPropertyBlock[Classes * 2];
				for (int i = 0; i < _fadeBlocks.Length; i++)
				{
					_fadeBlocks[i] = new MaterialPropertyBlock();
				}
			}

			Matrix4x4 bodyToWorld = _body.transform.localToWorldMatrix;
			_block.SetMatrix(HabitatToWorld, bodyToWorld);
			SetFades(bodyToWorld);
			Vector3 camLocal = _body.transform.InverseTransformPoint(cam.transform.position);
			float camRadius = camLocal.magnitude;
			if (camRadius - _sea > settings.maxCameraHeight * 1.2f)
			{
				return;
			}
			Vector3 camDir = camLocal / Mathf.Max(1, camRadius);
			GeometryUtility.CalculateFrustumPlanes(cam, _planes);

			// The sea's curve hides whatever is past the horizon (land above the sea only hides more)
			float camHorizon = Mathf.Acos(Mathf.Clamp(_sea / Mathf.Max(camRadius, _sea), -1, 1));

			for (int k = 0; k < _nearLists.Length; k++)
			{
				_nearLists[k].Clear();
				_shadowLists[k].Clear();
				_farLists[k].Clear();
			}

			float shadowSq = settings.shadowDistance * settings.shadowDistance;
			Vector3 worldMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
			Vector3 worldMax = -worldMin;

			foreach (Cell cell in _cells.Values)
			{
				if (cell.groups.Length == 0)
				{
					continue;
				}
				float distance = Mathf.Sqrt(cell.bounds.SqrDistance(camLocal));
				if (distance > settings.drawDistance)
				{
					continue;
				}

				// Over the horizon: the tallest thing in the cell against the sea's curve
				float top = cell.bounds.max.magnitude;
				float topHorizon = Mathf.Acos(Mathf.Clamp(_sea / Mathf.Max(top, _sea), -1, 1));
				float apart = Mathf.Acos(Mathf.Clamp(Vector3.Dot(cell.centre.normalized, camDir), -1, 1)) - cell.angularRadius;
				if (apart > camHorizon + topHorizon)
				{
					continue;
				}

				Bounds worldBounds = TransformBounds(bodyToWorld, cell.bounds);
				if (!GeometryUtility.TestPlanesAABB(_planes, worldBounds))
				{
					continue;
				}
				worldMin = Vector3.Min(worldMin, worldBounds.min);
				worldMax = Vector3.Max(worldMax, worldBounds.max);

				// Within the cross-fade band a thing is drawn both ways, the near mesh dissolving into the far one
				bool byTree = distance < settings.nearDistance + settings.treeFade;
				for (int g = 0; g < cell.groups.Length; g++)
				{
					int key = cell.groups[g];
					int cls = key % Classes;
					Proto proto = _protos[key / Classes];
					Matrix4x4[] matrices = cell.matrices[g];
					if (cls == GroundClass && distance > settings.groundDistance)
					{
						continue;
					}
					if (cls == SmallClass && distance > settings.smallFarDistance)
					{
						continue;
					}

					if (cls == TreeClass && !byTree)
					{
						_farLists[key].AddRange(matrices);
						continue;
					}

					if (cls == SmallClass && distance > settings.smallNearDistance + settings.smallFade)
					{
						_farLists[key].AddRange(matrices);
						continue;
					}

					// Near the camera: thing by thing
					bool casts = cls == TreeClass && proto.castShadows;
					float reach = cls == TreeClass ? settings.nearDistance : cls == SmallClass ? settings.smallNearDistance : settings.groundDistance;
					float band = cls == TreeClass ? settings.treeFade : cls == SmallClass ? settings.smallFade : 0;
					float nearReachSq = (reach + band) * (reach + band);
					float farFromSq = Mathf.Max(0, reach - band) * Mathf.Max(0, reach - band);
					foreach (Matrix4x4 m in matrices)
					{
						float d = (camLocal - (Vector3)m.GetColumn(3)).sqrMagnitude;
						if (casts && d < shadowSq)
						{
							_shadowLists[key].Add(m);
						}
						else if (d < nearReachSq)
						{
							_nearLists[key].Add(m);
						}
						if (cls != GroundClass && d > farFromSq)
						{
							_farLists[key].Add(m);
						}
					}
				}
			}

			if (worldMin.x > worldMax.x)
			{
				return;
			}
			Bounds bounds = new Bounds((worldMin + worldMax) / 2, worldMax - worldMin);
			// A call is one thing to each shadow cascade, so the shadows' call is held to the casters' own reach
			Bounds casters = new Bounds(cam.transform.position, Vector3.one * (2 * settings.shadowDistance + CasterHeight));
			for (int key = 0; key < _nearLists.Length; key++)
			{
				Proto proto = _protos[key / Classes];
				int fade = key % Classes * 2;
				if (_shadowLists[key].Count > 0)
				{
					Submit(cam, main, casters, proto.near, _shadowLists[key], true, _fadeBlocks[fade]);
				}
				if (_nearLists[key].Count > 0)
				{
					Submit(cam, main, bounds, proto.near, _nearLists[key], false, _fadeBlocks[fade]);
				}
				if (_farLists[key].Count > 0)
				{
					Submit(cam, main, bounds, proto.far.Length > 0 ? proto.far : proto.near, _farLists[key], false, _fadeBlocks[fade + 1]);
				}
			}
		}

		private void Submit(Camera cam, bool main, Bounds worldBounds, Part[] parts, List<Matrix4x4> matrices, bool shadows, MaterialPropertyBlock block)
		{
			foreach (Part part in parts)
			{
				RenderParams rp = new RenderParams(part.material)
				{
					worldBounds = worldBounds,
					matProps = block,
					shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
					receiveShadows = true,
					layer = gameObject.layer,
					camera = cam,
				};
				for (int start = 0; start < matrices.Count; start += Batch)
				{
					int count = Mathf.Min(Batch, matrices.Count - start);
					Graphics.RenderMeshInstanced(rp, part.mesh, part.submesh, matrices, count, start);
					if (main)
					{
						DrawCalls++;
						DrawnTriangles += (long)part.triangles * count;
					}
				}
			}

			if (main)
			{
				DrawnInstances += matrices.Count;
			}
		}

		private static Bounds TransformBounds(Matrix4x4 m, Bounds b)
		{
			Vector3 centre = m.MultiplyPoint3x4(b.center);
			Vector3 e = b.extents;
			Vector3 x = m.MultiplyVector(new Vector3(e.x, 0, 0));
			Vector3 y = m.MultiplyVector(new Vector3(0, e.y, 0));
			Vector3 z = m.MultiplyVector(new Vector3(0, 0, e.z));
			Vector3 extents = new Vector3(
				Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
				Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
				Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
			return new Bounds(centre, extents * 2);
		}

		/// Trunk and rock colliders in the cells near the player and the ship; the rest are dropped
		private void UpdateColliders()
		{
			if (!_player)
			{
				// The world keeps the astronaut (also while the ship has them switched off); the loop below skips
				// an inactive one, as a search that found none did
				PlayerController player = GameWorld.Current?.Player;
				_player = player ? player.transform : null;
			}
			if (!_ship)
			{
				_ship = Ship.Main?.transform;
			}
			float reachSq = settings.colliderDistance * settings.colliderDistance;
			foreach (Cell cell in _cells.Values)
			{
				bool near = false;
				foreach (Transform t in new[] { _player, _ship })
				{
					if (!t || !t.gameObject.activeInHierarchy)
					{
						continue;
					}
					if (cell.bounds.SqrDistance(_body.transform.InverseTransformPoint(t.position)) < reachSq)
					{
						near = true;
					}
				}

				if (!near)
				{
					DropColliders(cell);
					continue;
				}

				if (cell.colliders || cell.trunks.Count == 0)
				{
					continue;
				}
				GameObject holder = new GameObject($"Wild colliders {cell.id}") { hideFlags = HideFlags.DontSave };
				holder.layer = gameObject.layer;
				holder.transform.SetParent(transform, false);
				foreach (Trunk trunk in cell.trunks)
				{
					GameObject go = new GameObject("Trunk") { layer = gameObject.layer };
					go.transform.SetParent(holder.transform, false);
					go.transform.localPosition = trunk.position;
					go.transform.localRotation = trunk.rotation;
					CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
					capsule.radius = trunk.radius;
					capsule.height = Mathf.Max(trunk.radius * 2, trunk.height * 0.5f);
					capsule.center = Vector3.up * trunk.height * 0.25f;
				}

				cell.colliders = holder;
			}
		}

		private static void DropColliders(Cell cell)
		{
			if (!cell.colliders)
			{
				return;
			}
			Destroy(cell.colliders);
			cell.colliders = null;
		}
	}
}
