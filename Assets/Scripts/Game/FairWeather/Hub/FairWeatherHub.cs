using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Fair Weather's hub: a space station on the spin axis with a dock, and a lift in each of its six spokes running
	/// between the hub and the foot of the ring's shaded wall (Majeric, 2026-12-02: "I would like the center to be a
	/// space station with a dock... I would like the spindles to have an elevator inside of them"). Majeric's answers: a
	/// despun dock that holds still while the station turns (the ship docks as at the Ark), seated rides of about 70 s,
	/// built in code. It takes the place of the old hub and spokes in the Blender model (Elysium.fbx's Hub mesh, hidden).
	///
	/// Its parts, in the habitat's own space (y along the spin axis; the sunlit dock end at +y, the solar array's mast at
	/// -y): the spoke hub, a drum on the axis where the spokes leave it, holding the lobby round the axis where the lifts'
	/// top stops are; the axial tube from the lobby up to the dock; the body round it; the neck down to the solar array's
	/// mast; six spokes, each a glass-sided shaft out to a terminal outside the ring's -y wall, from which a passage cut
	/// through the wall opens onto the ring's floor; and the dock (FairWeatherDock), on a kinematic body of its own that
	/// turns with the station's steering but not its spin. The cars are the space elevator's (ElevatorCarKit, ElevatorCar)
	/// riding the habitat's spin, set off gently from the hub where a rider weighs next to nothing and braking into the
	/// ring at full weight.
	///
	/// PlayerController asks Containing where the astronaut is: in the dock or near the axis they float, falling with the
	/// station, the air in the hub turning with it; down the spokes and in the terminals down is away from the axis.
	/// The hub's own colliders are built switched off and switched on once the station is near the world's origin (the
	/// floating origin), so their places against the habitat's body are worked out where a float holds a millimetre.
	/// Parts are in partial files: Station (the spoke hub, lobby, tube, body and neck), Spokes (the shafts, terminals,
	/// passages, the cut in the wall and the cars), Kit (shapes and materials).
	[DefaultExecutionOrder(60)]
	public partial class FairWeatherHub : MonoBehaviour, IPressurisedVolume
	{
		/// The spokes' plane along the axis: the car's floor centre, its door on the +y face (m)
		public const float SpokeY = -232;
		/// The radius of the lobby's floor at the hub, where the cars' top stops are (m)
		public const float TopFloor = 18;
		/// The lobby round the axis, and the axial tube's inside radius and its ends
		public const float LobbyY0 = PlatformY, LobbyY1 = -222.5f;
		public const float TubeRadius = 3;
		public const float SealY = -150;
		/// The despun dock's corridor: its half width and the airlock's wall at its far end
		public const float DockHalf = 2;
		public const float PortY = -122;
		/// The glass screen at each stop, between the car and the platform, with its sliding door
		public const float PlatformY = SpokeY + ElevatorCar.Depth / 2 + 0.15f;
		/// The ring's -y wall: its inside face (on the floor's side) and its outside face
		private const float WallInner = -200, WallOuter = -220;

		/// How far from the camera a lamp aboard is lit (m)
		private const float LampReach = 150;
		/// Within this distance of the world's origin the hub's colliders are switched on (m)
		private const float CollidersNear = 20000;

		public static readonly List<FairWeatherHub> All = new();

		private SpinHabitat _habitat;
		private CelestialBody _body;
		private Transform _root;
		private FairWeatherDock _dock;
		private Materials _m;
		private readonly List<Light> _lamps = new();
		private readonly List<Collider> _colliders = new();
		private readonly List<Mesh> _cutMeshes = new();
		private readonly List<(MeshFilter filter, MeshCollider collider, Mesh mesh)> _cut = new();
		private readonly List<ElevatorCar> _cars = new();
		private Renderer _oldHub;
		private Collider _oldHubCollider;
		private bool _collidersOn;
		private bool _preview;

		public bool Built { get; private set; }
		public SpinHabitat Habitat => _habitat;
		public CelestialBody Body => _body;
		public FairWeatherDock Dock => _dock;
		public IReadOnlyList<ElevatorCar> Cars => _cars;

		/// A spoke's direction out from the axis (x = cos, z = sin), and the floor's radius at its terminal
		public static float SpokeDirection(int spoke) => SpokeAngle(spoke);
		public float TerminalFloor(int spoke) => spoke >= 0 && spoke < _spokes.Count ? _spokes[spoke].Floor : 0;

		/// What the station falls with: the bodies' pull at its centre, as the simulation has it
		public Vector3 Acceleration => _body ? NBodySimulation.CalculateAcceleration(_body.Position, _body) : Vector3.zero;

		/// The spin rate (rad/s), from the habitat's settings, so it is known in edit mode too
		private float Omega => _habitat ? Mathf.Sqrt(_habitat.spinGravity / _habitat.floorRadius) : 0;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			foreach (SpinHabitat habitat in FindObjectsByType<SpinHabitat>(FindObjectsSortMode.None))
			{
				if (habitat.transform.Find(OldHubPath) && !habitat.GetComponent<FairWeatherHub>())
				{
					habitat.gameObject.AddComponent<FairWeatherHub>();
				}
			}
		}

		/// The Blender model's hub and spokes, which this replaces
		private const string OldHubPath = "Model/Hub";

		private void Start()
		{
			_habitat = GetComponent<SpinHabitat>();
			_body = GetComponent<CelestialBody>();
			if (!_habitat || !_body)
			{
				return;
			}
			Physics.SyncTransforms();
			_m = new Materials();
			Build();
			foreach (Collider c in _colliders)
			{
				c.enabled = false;
			}
			BuildDock();
			BuildCars();
			All.Add(this);
			PressurisedVolumes.Add(this);
			Built = true;
		}

		private void FixedUpdate()
		{
			if (!Built)
			{
				return;
			}
			if (!_collidersOn && _body.Position.sqrMagnitude < CollidersNear * CollidersNear)
			{
				_collidersOn = true;
				foreach (Collider c in _colliders)
				{
					if (c)
					{
						c.enabled = true;
					}
				}
			}
		}

		/// A lamp is lit within LampReach of the camera
		private void LateUpdate()
		{
			if (!Built)
			{
				return;
			}
			Camera camera = Camera.main;
			if (!camera)
			{
				return;
			}
			Vector3 eye = camera.transform.position;
			bool near = (eye - transform.position).sqrMagnitude < 4000f * 4000f;
			foreach (Light lamp in _lamps)
			{
				LampFade.Switch(lamp, near && (lamp.transform.position - eye).sqrMagnitude < LampReach * LampReach);
			}
		}

		private void OnDestroy()
		{
			All.Remove(this);
			PressurisedVolumes.Remove(this);
			if (_dock)
			{
				Destroy(_dock.gameObject);
			}
			foreach (ElevatorCar car in _cars)
			{
				if (car)
				{
					Destroy(car.gameObject);
				}
			}
			_m?.Destroy();
		}

		/// Builds the station's spinning parts onto the habitat and opens the wall at each spoke's terminal
		private void Build()
		{
			Transform old = transform.Find(OldHubPath);
			if (old)
			{
				_oldHub = old.GetComponent<Renderer>();
				_oldHubCollider = old.GetComponent<Collider>();
				if (_oldHub)
				{
					_oldHub.enabled = false;
				}
				if (_oldHubCollider)
				{
					_oldHubCollider.enabled = false;
				}
			}

			_root = new GameObject("Hub Station") { layer = gameObject.layer }.transform;
			_root.SetParent(transform, false);
			PlanSpokes();
			BuildStation();
			BuildSpokes();
			_colliders.AddRange(_root.GetComponentsInChildren<Collider>(true));
		}

		// ---- where a point is

		/// The hub a point is in, if any: in the despun dock (weightless, the dock's frame), near the axis in the lobby or
		/// the tube (weightless, the habitat's turning frame and air), or down a spoke, in its terminal or its passage
		/// (down away from the axis, the height over the floor there)
		public static FairWeatherHub Containing(Vector3 point, out IRotatingFrame frame, out Vector3 up, out bool weightless, out float height)
		{
			foreach (FairWeatherHub hub in All)
			{
				if (hub.Built && hub.Where(point, out frame, out up, out weightless, out height))
				{
					return hub;
				}
			}
			frame = null;
			up = Vector3.up;
			weightless = false;
			height = float.MaxValue;
			return null;
		}

		private bool Where(Vector3 point, out IRotatingFrame frame, out Vector3 up, out bool weightless, out float height)
		{
			frame = null;
			up = Vector3.up;
			weightless = false;
			height = float.MaxValue;

			if (_dock && _dock.InCorridor(point))
			{
				frame = _dock;
				up = _dock.PhysicsRotation * Vector3.up;
				weightless = true;
				return true;
			}

			Vector3 local = _habitat.ToLocal(point);
			Vector3 radial = new Vector3(local.x, 0, local.z);
			float r = radial.magnitude;
			Vector3 inward = r > 1e-3f ? -radial / r : Vector3.right;
			if (local.y < -199 && local.y > -235 && r > 12)
			{
				foreach (Spoke spoke in _spokes)
				{
					if (spoke.Contains(local, out float floor))
					{
						frame = _habitat;
						up = _habitat.PhysicsRotation * inward;
						height = Mathf.Max(0, floor - r);
						return true;
					}
				}
			}

			bool lobby = r < TopFloor + 0.3f && local.y > LobbyY0 - 0.2f && local.y < LobbyY1 + 0.1f;
			bool tube = r < TubeRadius + 0.2f && local.y >= LobbyY1 && local.y < SealY + 0.1f;
			if (lobby || tube)
			{
				frame = _habitat;
				up = _habitat.PhysicsRotation * inward;
				weightless = true;
				return true;
			}
			return false;
		}

		/// The station's rooms hold air: the dock, the lobby and the tube, the terminals and passages, the lifts' shafts
		public bool Contains(Vector3 point) => Built && Where(point, out IRotatingFrame _, out Vector3 _, out bool _, out float _);

		// ---- pictures in edit mode

		/// The hub built onto a habitat in edit mode (a copy on the model bench), its cars placed at their stops, for
		/// pictures; its lamps lit if asked. Undone with DestroyPreview
		public static FairWeatherHub Preview(SpinHabitat habitat, bool lit)
		{
			FairWeatherHub hub = habitat.gameObject.AddComponent<FairWeatherHub>();
			hub.hideFlags = HideFlags.DontSave;
			hub.enabled = false;
			hub._preview = true;
			hub._habitat = habitat;
			hub._body = habitat.GetComponent<CelestialBody>();
			hub._m = new Materials();
			Physics.SyncTransforms();
			hub.Build();
			hub.BuildDock();
			hub.BuildCars();
			foreach (Light lamp in hub._lamps)
			{
				lamp.enabled = lit;
			}
			return hub;
		}

		/// Takes a preview away: its parts, meshes and materials, the wall's cut faces put back, the old hub shown again
		public void DestroyPreview()
		{
			foreach ((MeshFilter filter, MeshCollider collider, Mesh mesh) in _cut)
			{
				if (filter)
				{
					filter.sharedMesh = mesh;
				}
				if (collider)
				{
					collider.sharedMesh = mesh;
				}
			}
			List<GameObject> made = new List<GameObject> { _root ? _root.gameObject : null, _dock ? _dock.gameObject : null };
			foreach (ElevatorCar car in _cars)
			{
				made.Add(car ? car.gameObject : null);
			}
			foreach (GameObject go in made)
			{
				if (!go)
				{
					continue;
				}
				foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>(true))
				{
					DestroyImmediate(filter.sharedMesh);
				}
				foreach (MeshCollider collider in go.GetComponentsInChildren<MeshCollider>(true))
				{
					if (collider.sharedMesh)
					{
						DestroyImmediate(collider.sharedMesh);
					}
				}
				DestroyImmediate(go);
			}
			foreach (Mesh mesh in _cutMeshes)
			{
				DestroyImmediate(mesh);
			}
			if (_oldHub)
			{
				_oldHub.enabled = true;
			}
			if (_oldHubCollider)
			{
				_oldHubCollider.enabled = true;
			}
			_m?.DestroyNow();
			DestroyImmediate(this);
		}
	}
}
