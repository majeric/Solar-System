using System.Collections.Generic;
using UnityEngine;

/// The Ark: an abandoned world-ship on its own orbit round the sun, 2,400 km out, between Humble Abode and Cyclops
/// (Majeric, 2026-12-01: "Create an abandoned 'arc' ship that is in its own orbit past Humble abode ... It should be
/// explorable"). Majeric's answers: a long spine of modules, about 600 m, engines at the stern; gravity from a ring of
/// six pods on spokes spinning round the spine (Interstellar's Endurance, scaled up), not a drum; every pod explorable.
///
/// A body of its own (a CelestialBody of the station kind, of no mass to speak of) in the n-body simulation, as Ember
/// is (BinaryStar): it keeps its orbit through time warp and the floating origin like any body, the HUD lists it, and
/// ships dock at its bow (AirlockPort, as at the space elevator and Dreamcatcher). The spine doesn't turn: inside it
/// you float, falling with the ark. The ring turns about the spine on a kinematic body of its own (ArkRing), 3.4 turns
/// a minute, so its pods' floors, 80 m out, carry whoever stands on them round at the speed that holds them down at
/// 10 m/s². PlayerController asks Containing which of the two it is in.
///
/// Built at the world's origin and only then sent to its orbit, so its colliders' places against its bodies are worked
/// out where a float holds a millimetre (Dreamcatcher's doorways stopped the astronaut by being attached millions of
/// metres out). Its own space: z along the spine (the bow at +z), y up, x to starboard. The parts are in partial files:
/// Spine (the bow, the bridge, the corridor, the engine room and the hull outside), Ring (the hub, spokes, pods and the
/// tubes between them), Kit (shared shapes and materials).
[DefaultExecutionOrder(50)]
public partial class Ark : MonoBehaviour, IRotatingFrame, IDockStation
{
	[Tooltip("Distance from the sun (m)")]
	public float orbitRadius = 2_400_000;
	[Tooltip("Degrees ahead of Humble Abode on its orbit where it starts")]
	public float leadAngle = 25;
	[Tooltip("Spin gravity on the pods' floors (m/s²)")]
	public float spinGravity = 10;
	[Tooltip("Within this distance of the camera its lamps are on (m)")]
	public float lampDistance = 1500;

	/// The rings' centres along the spine, fore to aft (each turns the other way from the one before: Majeric, 2026-12-02:
	/// "create 3 more rings on the ark that alternate their spin"; so their spins cancel and the spine doesn't turn), and
	/// their pods' floor radius (m)
	public static readonly float[] RingZs = { 180, 150, 120, 90 };
	public const float FloorRadius = 80;
	/// The bow's and the stern's ends along the spine (m)
	public const float BowZ = 300, SternZ = -300;
	/// How far the ark reaches from its centre: for the HUD's brackets and the autopilot's clearance
	public const float Reach = 320;

	public static readonly List<Ark> All = new();

	private CelestialBody _body;
	private Rigidbody _rb;
	private readonly List<ArkRing> _rings = new();
	private DockTarget _target;
	private Materials _m;
	private readonly List<Light> _lamps = new();
	private readonly List<(Vector3 centre, Vector3 half)> _airBoxes = new();
	private readonly List<(Vector3 floor, float radius, float height)> _airRounds = new();

	public float AngularSpeed => Mathf.Sqrt(spinGravity / FloorRadius);

	// ---- IDockStation

	public string DockName => "The Ark";
	public CelestialBody Body => _body;
	public AirlockPort Port { get; private set; }
	public bool Built { get; private set; }
	public float ReachRadius => Reach;
	/// Falling freely round the sun: nothing to hold against at the port
	public float DockPull => 0;
	public Vector3 StationCentre => transform.position;

	// ---- IRotatingFrame: the spine, which doesn't turn

	public Vector3 AngularVelocity => Vector3.zero;
	public Quaternion PhysicsRotation => _rb ? _rb.rotation : transform.rotation;

	/// The ark's velocity, or the ring's where a point is in it (a pod, a spoke, a tube, the hub): what the air and
	/// the floor move at there
	public Vector3 VelocityAt(Vector3 point)
	{
		int ring = InRing(ToLocal(point));
		if (ring >= 0 && ring < _rings.Count)
		{
			return _rings[ring].VelocityAt(point);
		}
		return _body ? _body.Velocity : Vector3.zero;
	}

	public Vector3 ToLocal(Vector3 point) => Quaternion.Inverse(PhysicsRotation) * (point - PhysicsPosition);
	public Vector3 ToWorld(Vector3 local) => PhysicsPosition + PhysicsRotation * local;
	private Vector3 PhysicsPosition => _rb ? _rb.position : transform.position;

	/// What the ark falls with: the bodies' pull at its centre, as the simulation has it
	public Vector3 Acceleration => _body ? NBodySimulation.CalculateAcceleration(_body.Position, _body) : Vector3.zero;

	/// Which turning ring a point in the ark's own space is inside (its hub, spokes, pods or tubes), or -1
	private static int InRing(Vector3 local)
	{
		float r = new Vector2(local.x, local.y).magnitude;
		if (r <= CorridorRadius + 0.3f || r >= FloorRadius + 12)
		{
			return -1;
		}
		for (int i = 0; i < RingZs.Length; i++)
		{
			if (Mathf.Abs(local.z - RingZs[i]) < PodDepth / 2 + 1)
			{
				return i;
			}
		}
		return -1;
	}

	/// The ark a point is aboard, if any: in the ring (turning: the ring's frame, down away from the spine, and the
	/// height over the pods' floors) or in the spine (weightless: the ark's own frame)
	public static Ark Containing(Vector3 point, out IRotatingFrame frame, out Vector3 up, out bool spinning, out float height)
	{
		foreach (Ark ark in All)
		{
			if (!ark.Built)
			{
				continue;
			}
			Vector3 local = ark.ToLocal(point);
			int ring = InRing(local);
			if (ring >= 0 && ring < ark._rings.Count)
			{
				frame = ark._rings[ring];
				Vector3 radial = new Vector3(local.x, local.y, 0);
				up = ark.PhysicsRotation * -radial.normalized;
				spinning = true;
				height = Mathf.Max(0, FloorRadius - radial.magnitude);
				return ark;
			}
			if (local.z > SternZ - 5 && local.z < BowZ + 5 && new Vector2(local.x, local.y).magnitude < HullReach)
			{
				frame = ark;
				up = ark.PhysicsRotation * Vector3.up;
				spinning = false;
				height = float.MaxValue;
				return ark;
			}
		}
		frame = null;
		up = Vector3.up;
		spinning = false;
		height = float.MaxValue;
		return null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneOptions options = SceneOptions.Current;
		if (options && !options.binaryStar)
		{
			return;
		}
		bool home = false;
		foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
		{
			home |= body.bodyName == "Humble Abode";
		}
		NBodySimulation simulation = FindFirstObjectByType<NBodySimulation>();
		if (home && simulation && All.Count == 0)
		{
			simulation.StartCoroutine(Launch());
		}
	}

	/// Builds the ark at the origin, inactive, so its body's settings are in before it wakes and every collider is in
	/// place before it joins the physics engine; wakes it there, then sends it to its orbit in the same frame
	private static System.Collections.IEnumerator Launch()
	{
		// The bodies are launched in their first frame
		yield return null;
		CelestialBody sun = null, home = null;
		foreach (CelestialBody body in GameWorld.Current.Bodies)
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = body;
			}
			else if (body.bodyName == "Humble Abode")
			{
				home = body;
			}
		}
		if (!sun || !home)
		{
			yield break;
		}

		GameObject go = new GameObject("The Ark");
		go.SetActive(false);
		Rigidbody rb = go.AddComponent<Rigidbody>();
		rb.isKinematic = true;
		rb.useGravity = false;
		rb.interpolation = RigidbodyInterpolation.Interpolate;
		CelestialBody own = go.AddComponent<CelestialBody>();
		own.bodyType = CelestialBody.BodyType.Station;
		own.bodyName = "The Ark";
		own.radius = Reach;
		// Of no mass to speak of: nothing is pulled by it, and its own pull at its centre stays finite
		own.surfaceGravity = 1e-9f;
		Ark ark = go.AddComponent<Ark>();
		ark._rb = rb;
		ark._body = own;
		ark._m = new Materials();
		ark.Build();
		go.SetActive(true);
		Physics.SyncTransforms();

		// Its orbit: in Humble Abode's plane, leadAngle ahead of it, circular round the sun, the spine along its way
		Vector3 h = Vector3.Cross(home.Position - sun.Position, home.Velocity - sun.Velocity);
		Vector3 normal = h.sqrMagnitude > 0 ? h.normalized : Vector3.up;
		Vector3 outward = Quaternion.AngleAxis(ark.leadAngle, normal) * Vector3.ProjectOnPlane(home.Position - sun.Position, normal).normalized;
		Vector3 along = Vector3.Cross(normal, outward);
		float speed = Gravity.CircularSpeed(Gravity.Mu(sun.Mass), ark.orbitRadius);
		Quaternion facing = Quaternion.LookRotation(along, normal);
		go.transform.rotation = facing;
		rb.rotation = facing;
		own.Launch(sun.Position + outward * ark.orbitRadius, sun.Velocity + along * speed);
		foreach (ArkRing ring in ark._rings)
		{
			ring.Place(true);
		}
		Physics.SyncTransforms();
		NBodySimulation.Add(own);
		EndlessManager endless = FindFirstObjectByType<EndlessManager>();
		if (endless)
		{
			endless.AddPhysicsObject(go.transform);
			foreach (ArkRing ring in ark._rings)
			{
				endless.AddPhysicsObject(ring.transform);
			}
		}

		ark._target = new DockTarget(ark);
		NavTargets.Registered.Add(ark._target);
		All.Add(ark);
		ark.Built = true;
	}

	private void FixedUpdate()
	{
		if (Built)
		{
			foreach (ArkRing ring in _rings)
			{
				ring.Place(TimeWarp.OnRails);
			}
		}
	}

	/// A lamp is on within lampReach of the camera (with four rings there are some three hundred), and only while the
	/// camera is near the ark at all
	private void LateUpdate()
	{
		if (!Built)
		{
			return;
		}
		Camera camera = Camera.main;
		Vector3 eye = camera ? camera.transform.position : Vector3.zero;
		bool near = camera && (eye - transform.position).sqrMagnitude < lampDistance * lampDistance;
		foreach (Light lamp in _lamps)
		{
			LampFade.Switch(lamp, near && (lamp.transform.position - eye).sqrMagnitude < LampReach * LampReach);
		}
	}

	/// How far from the camera a lamp aboard is lit (m)
	private const float LampReach = 120;

	private void OnDestroy()
	{
		All.Remove(this);
		if (_target != null)
		{
			NavTargets.Registered.Remove(_target);
		}
		_m?.Destroy();
	}

	private void Build()
	{
		BuildSpine();
		BuildRing();

		// The spine's rooms share the port's air; the ring's hub is round the spine, so its air turns with it unseen
		if (Port)
		{
			foreach ((Vector3 centre, Vector3 half) in _airBoxes)
			{
				Port.AddInteriorBox(centre, Quaternion.identity, half);
			}
			foreach ((Vector3 floor, float radius, float height) in _airRounds)
			{
				Port.AddInteriorCylinder(floor, Vector3.forward, radius, height);
			}
		}
	}

	/// The ark built on its own at the origin, with no orbit and no port, for pictures in edit mode: its lamps lit if
	/// asked. The caller destroys it (DestroyPreview)
	public static Ark Preview(bool lit)
	{
		Ark ark = new GameObject("The Ark (preview)").AddComponent<Ark>();
		ark.gameObject.hideFlags = HideFlags.DontSave;
		ark.enabled = false;
		ark._m = new Materials();
		ark.Build();
		foreach (Light lamp in ark._lamps)
		{
			lamp.enabled = lit;
		}
		return ark;
	}

	/// Takes a preview away, with its materials and meshes
	public void DestroyPreview()
	{
		foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>(true))
		{
			DestroyImmediate(filter.sharedMesh);
		}
		foreach (MeshCollider collider in GetComponentsInChildren<MeshCollider>(true))
		{
			DestroyImmediate(collider.sharedMesh);
		}
		_m?.DestroyNow();
		_m = null;
		DestroyImmediate(gameObject);
	}
}
