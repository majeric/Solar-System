using System.Collections.Generic;
using UnityEngine;

/// Dreamcatcher: a station floating in the clear gap between Sleeping Giant's two cloud layers, held up by a cluster of gas envelopes
/// (Majeric, 2026-11-30: "an enclosed space station that I can explore that floats in the upper atmosphere of Sleeping
/// Giant ... dock with it the same way that I dock with the space elevator ... multiple rooms with balloon like
/// structures to keep it aloft ... at least one observatory room with glass walls"). Majeric's answers to the design
/// questions: in a clear gap under the upper cloud layer (2026-12-01: the ocean and lower layer moved down to open it); two levels, solarpunk housing above and an industrial works below; the ship's
/// docking hold made general; flood lights that show the atmosphere on the night side; it starts on the daylight side.
///
/// Like the space elevator it is built in code when a scene with Sleeping Giant loads, parented to the planet and
/// turning with it (part of the planet's kinematic body), on the equator, where the turning's push is straight up and
/// the floor stays level. It is placed on the morning side of the planet as the scene starts, so it begins in daylight
/// and stays in it for the longest. Ships dock tail-first at its airlock port (AirlockPort, the elevator's), at the end
/// of a glass chamber on the habitat deck's north side. The rooms share the port's air (pressurised volumes), and keep
/// the cloud out of their air (CloudLocals).
///
/// Built in the station's own space: x east, y up (out from the planet), z north; the habitat deck's floor at y = 0.
/// The parts are in partial files: Habitat (the upper deck), Works (the lower deck and the keel), Sky (the envelopes
/// and the flood lights), Parts (the shared shapes).
public partial class Dreamcatcher : MonoBehaviour, IDockStation
{
	private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
	private static readonly int CullId = Shader.PropertyToID("_Cull");

	public string bodyName = "Sleeping Giant";
	[Tooltip("How far from the planet's centre it floats, in planet radii: in the clear gap between the lower cloud layer (0.76 to 0.86) and the upper (0.9 to 1.0)")]
	public float heightInRadii = 0.88f;
	[Tooltip("How far before noon it is placed when the scene starts (degrees of the planet's turn): in the morning, so it has the most daylight ahead")]
	public float morningAngle = 60;
	[Tooltip("Within this distance of the camera the rooms' lamps are on (m)")]
	public float lampDistance = 3000;

	/// How far the station reaches from its port: for the HUD's brackets and the autopilot's clearance
	public const float StationReach = 70;

	private CelestialBody _body;
	private PlanetRotation _rotation;
	private DockTarget _target;
	private Transform _sun;
	private Materials _m;
	private readonly List<Light> _roomLamps = new();
	private readonly List<Light> _nightLamps = new();
	private readonly List<CloudLocals.Lamp> _cloudLamps = new();
	private readonly List<CloudLocals.Room> _cloudRooms = new();
	private readonly List<Transform> _fans = new();
	private readonly List<(Vector3 centre, Vector3 half)> _airBoxes = new();
	private readonly List<(Vector3 floor, float radius, float height)> _airRounds = new();

	/// How far from the world's origin the station was when its colliders were attached to the planet's body (m)
	private float _attachedFromOrigin;
	/// Colliders attached further than this from the origin are attached again once the station comes near it
	private const float PreciseAttach = 20000;

	/// Attaches the colliders to the planet's body again once the station is near the world's origin, if they were
	/// attached far from it. A collider keeps the place against its body worked out when it was attached, from world
	/// positions, and the station is built as the scene loads, millions of metres from the origin, where a float holds
	/// only half a metre: each room's colliders stood up to a metre off where the room is drawn, decimetre steps at the
	/// doorways that stopped the astronaut (Majeric, 2026-12-01: "Nearly every threshold in dreamcatcher prevents me
	/// from walking into that space"; found walking a test character through the rooms). Near the origin the places
	/// come out true to a millimetre, and stay so as the origin moves on
	private void ReattachNearOrigin()
	{
		if (_attachedFromOrigin <= PreciseAttach || transform.position.magnitude > PreciseAttach / 4)
		{
			return;
		}
		foreach (Collider c in GetComponentsInChildren<Collider>())
		{
			if (c.enabled)
			{
				c.enabled = false;
				c.enabled = true;
			}
		}
		_attachedFromOrigin = transform.position.magnitude;
	}

	public static Dreamcatcher Instance { get; private set; }

	// ---- IDockStation

	public string DockName => "Dreamcatcher";
	public CelestialBody Body => _body;
	public AirlockPort Port { get; private set; }
	public bool Built { get; private set; }
	public float ReachRadius => StationReach;
	public float DockPull { get; private set; }
	public Vector3 StationCentre => transform.position;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
		{
			if (body.bodyName == "Sleeping Giant" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<Dreamcatcher>())
			{
				new GameObject("Dreamcatcher").AddComponent<Dreamcatcher>();
			}
		}
	}

	private System.Collections.IEnumerator Start()
	{
		Instance = this;
		foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
		{
			if (body.bodyName == bodyName)
			{
				_body = body;
			}
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				_sun = body.transform;
			}
		}

		_rotation = _body ? _body.GetComponent<PlanetRotation>() : null;
		if (!_rotation)
		{
			yield break;
		}
		// (the planet's turning is set up in its first frame)
		yield return null;

		float radius = _body.radius * heightInRadii;
		float mu = _body.surfaceGravity * _body.radius * _body.radius;
		float w = _rotation.AngularSpeed;
		DockPull = mu * Gravity.CraftScale / (radius * radius) - w * w * radius;

		transform.SetParent(_body.transform, false);
		Place(radius);
		gameObject.layer = _body.gameObject.layer;
		_m = new Materials();
		Build();
		Physics.SyncTransforms();
		_attachedFromOrigin = transform.position.magnitude;
		foreach (CloudLocals.Room room in _cloudRooms)
		{
			CloudLocals.Rooms.Add(room);
		}
		foreach (CloudLocals.Lamp lamp in _cloudLamps)
		{
			CloudLocals.Lamps.Add(lamp);
		}
		_target = new DockTarget(this);
		NavTargets.Registered.Add(_target);
		Built = true;
	}

	/// On the equator, morningAngle before noon: the sun's direction in the planet's own space, flattened onto the
	/// equator and turned back against the planet's turning
	private void Place(float radius)
	{
		Transform planet = _body.transform;
		Vector3 axis = planet.InverseTransformDirection(_rotation.AngularVelocity).normalized;
		if (axis.sqrMagnitude < 0.5f)
		{
			axis = Vector3.up;
		}
		Vector3 toSun = _sun ? planet.InverseTransformDirection(_sun.position - planet.position) : Vector3.forward;
		Vector3 noon = Vector3.ProjectOnPlane(toSun, axis);
		if (noon.sqrMagnitude < 1e-6f)
		{
			noon = Vector3.ProjectOnPlane(Vector3.forward, axis);
		}
		noon.Normalize();
		Vector3 up = Quaternion.AngleAxis(-morningAngle, axis) * noon;
		transform.localPosition = up * radius;
		// North along the planet's axis, so the station's east is the way the planet turns it
		transform.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(axis, up).normalized, up);
	}

	private void OnDestroy()
	{
		if (_target != null)
		{
			NavTargets.Registered.Remove(_target);
		}
		foreach (CloudLocals.Room room in _cloudRooms)
		{
			CloudLocals.Rooms.Remove(room);
		}
		foreach (CloudLocals.Lamp lamp in _cloudLamps)
		{
			CloudLocals.Lamps.Remove(lamp);
		}
		_m?.Destroy();
		if (Instance == this)
		{
			Instance = null;
		}
	}

	/// The rooms' lamps are on near the camera; the flood lights and the envelopes' beacons at night; the fans turn
	private void LateUpdate()
	{
		if (!Built)
		{
			return;
		}
		ReattachNearOrigin();
		Camera camera = Camera.main;
		bool near = camera && (camera.transform.position - transform.position).sqrMagnitude < lampDistance * lampDistance;
		foreach (Light lamp in _roomLamps)
		{
			LampFade.Switch(lamp, near);
		}

		Vector3 toSun = _sun ? (_sun.position - transform.position).normalized : Vector3.up;
		bool night = Vector3.Dot(transform.up, toSun) < 0.05f;
		bool seen = camera && (camera.transform.position - transform.position).sqrMagnitude < 40000f * 40000f;
		foreach (Light lamp in _nightLamps)
		{
			LampFade.Switch(lamp, night && seen);
		}
		bool lit = night && seen;
		if (lit != _nightShown)
		{
			ShowNight(lit);
		}

		if (near)
		{
			float turn = 50 * Time.deltaTime;
			foreach (Transform fan in _fans)
			{
				fan.Rotate(0, 0, turn, Space.Self);
			}
		}
	}

	// ---- building

	private void Build()
	{
		BuildHabitat();
		BuildWorks();
		BuildSky();

		// The rooms share the port's air
		if (Port)
		{
			foreach ((Vector3 centre, Vector3 half) in _airBoxes)
			{
				Port.AddInteriorBox(PlanetLocal(centre), transform.localRotation, half);
			}
			foreach ((Vector3 floor, float radius, float height) in _airRounds)
			{
				Port.AddInteriorCylinder(PlanetLocal(floor), transform.localRotation * Vector3.up, radius, height);
			}
		}
	}

	/// The station built on its own, with no planet and no port, for pictures in edit mode (ModelBench.View): its
	/// rooms' lamps lit if asked. The caller destroys it (DestroyPreview)
	public static Dreamcatcher Preview(bool lit)
	{
		Dreamcatcher station = new GameObject("Dreamcatcher (preview)").AddComponent<Dreamcatcher>();
		station.gameObject.hideFlags = HideFlags.DontSave;
		station._m = new Materials();
		station.Build();
		foreach (Light lamp in station._roomLamps)
		{
			lamp.enabled = lit;
		}
		return station;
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

	/// The station's point in the planet's own space (the frame the port and the pressurised rooms work in)
	private Vector3 PlanetLocal(Vector3 p) => transform.localPosition + transform.localRotation * p;

	/// A room of air: it shares the port's air, and the cloud stays out of it
	private void Room(Vector3 centre, Vector3 half)
	{
		_cloudRooms.Add(new CloudLocals.Room { Frame = transform, Centre = centre, Rotation = Quaternion.identity, Half = half });
		_airBoxes.Add((centre, half));
	}

	/// A round room of air (its floor's centre, radius and height)
	private void RoundRoom(Vector3 floor, float radius, float height)
	{
		_cloudRooms.Add(new CloudLocals.Room { Frame = transform, Centre = floor + Vector3.up * (height / 2), Rotation = Quaternion.identity, Half = new Vector3(radius, height / 2, radius) });
		_airRounds.Add((floor, radius, height));
	}

	/// The station's colours: white structure, blue glass, planting and soft fabric above; steel, copper and amber
	/// below; cyan only for the railings and lamps
	private sealed class Materials
	{
		public readonly Material White, Floor, Glass, FloorGlass, PortGlass, Railing, WarmLamp, CoolLamp, Fabric, Wood;
		public readonly Material Steel, SteelDark, Amber, Copper, Screen;
		public readonly Material Soil, Leaf, LeafDeep, LeafLavender, Trunk;
		public readonly Material GoreA, GoreB, Cable, Beacon, BeaconOff, FloodLens, FloodLensOff;
		private readonly List<Material> _all = new();

		public Materials()
		{
			White = Make(new Color(0.93f, 0.93f, 0.91f), 0.4f);
			Floor = Make(new Color(0.84f, 0.81f, 0.75f), 0.25f);
			Glass = Clear(new Color(0.35f, 0.55f, 0.75f, 0.2f));
			FloorGlass = Clear(new Color(0.4f, 0.6f, 0.8f, 0.3f));
			PortGlass = Make(new Color(0.25f, 0.45f, 0.65f), 0.9f);
			Railing = Make(new Color(0.2f, 0.85f, 0.8f), 0.4f, new Color(0.1f, 0.5f, 0.48f));
			WarmLamp = Make(new Color(1f, 0.95f, 0.85f), 0.2f, new Color(2f, 1.75f, 1.35f));
			CoolLamp = Make(new Color(0.85f, 0.95f, 1f), 0.2f, new Color(1.5f, 1.8f, 2f));
			Fabric = Make(new Color(0.84f, 0.74f, 0.6f), 0.1f);
			Wood = Make(new Color(0.62f, 0.47f, 0.33f), 0.3f);
			Steel = Make(new Color(0.5f, 0.52f, 0.55f), 0.45f);
			SteelDark = Make(new Color(0.27f, 0.28f, 0.3f), 0.35f);
			Amber = Make(new Color(0.95f, 0.62f, 0.12f), 0.3f);
			Copper = Make(new Color(0.74f, 0.46f, 0.29f), 0.6f);
			Screen = Make(new Color(0.2f, 0.2f, 0.2f), 0.8f, new Color(0.9f, 0.55f, 0.15f));
			Soil = Make(new Color(0.3f, 0.22f, 0.16f), 0.05f);
			Leaf = Make(new Color(0.34f, 0.6f, 0.3f), 0.15f);
			LeafDeep = Make(new Color(0.2f, 0.44f, 0.26f), 0.15f);
			LeafLavender = Make(new Color(0.68f, 0.52f, 0.92f), 0.15f);
			Trunk = Make(new Color(0.5f, 0.42f, 0.36f), 0.1f);
			GoreA = Make(new Color(0.95f, 0.93f, 0.88f), 0.25f);
			GoreB = Make(new Color(0.8f, 0.71f, 0.94f), 0.25f);
			Cable = Make(new Color(0.2f, 0.2f, 0.22f), 0.3f);
			Beacon = Make(new Color(1f, 0.3f, 0.25f), 0.2f, new Color(2f, 0.3f, 0.2f));
			BeaconOff = Make(new Color(0.6f, 0.2f, 0.18f), 0.3f);
			FloodLens = Make(new Color(1f, 0.97f, 0.9f), 0.2f, new Color(2.5f, 2.4f, 2.1f));
			FloodLensOff = Make(new Color(0.75f, 0.75f, 0.72f), 0.8f);
		}

		public bool IsGlass(Material m) => m == Glass || m == FloorGlass;

		private Material Make(Color colour, float gloss, Color? glow = null)
		{
			Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
			UrpMaterials.SetSmoothness(m, gloss);
			if (glow.HasValue)
			{
				m.EnableKeyword("_EMISSION");
				m.SetColor(EmissionColorId, glow.Value);
				m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			}
			_all.Add(m);
			return m;
		}

		/// See-through glass, drawn from both sides (one face for a pane, so the dome's and the walls' panes don't
		/// double up). Less glossy than the elevator's (0.95): its reflections washed over the view out (Majeric,
		/// 2026-12-01: "can we tone down the reflectiveness of glass?")
		private Material Clear(Color colour)
		{
			Material m = Make(colour, 0.6f);
			UrpMaterials.MakeTransparent(m);
			m.SetFloat(CullId, 0);
			return m;
		}

		public void DestroyNow()
		{
			foreach (Material m in _all)
			{
				if (m)
				{
					Object.DestroyImmediate(m);
				}
			}
		}

		public void Destroy()
		{
			foreach (Material m in _all)
			{
				if (m)
				{
					Object.Destroy(m);
				}
			}
		}
	}
}
