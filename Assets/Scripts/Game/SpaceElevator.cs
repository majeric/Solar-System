using System.Collections.Generic;
using UnityEngine;

/// A space elevator on Humble Abode's equator: a ribbon from a base station on the ground up past geostationary height
/// to a counterweight, with a dock just below geostationary height where the ship docks. The whole thing turns with
/// the planet (it's part of the planet's own kinematic body), so the dock hangs still over the base. In the turning
/// frame the planet's pull and the turning cancel exactly at geostationary height, and either side of it the net pull
/// points away from that height: so at the dock, below it, what's left is a gentle pull towards the planet (about
/// 0.05 g), which a ship hanging beside the station feels as a slow fall away from it unless it is held. Built in code
/// at load.
///
/// Two glass cars ride the ribbon, one on each face of it (so they pass each other without meeting), between a
/// station on the base's roof and the station at the top. Each station is a round glass house round the ribbon;
/// inside it, a glass screen with a door for each car closes off the cars' shaft. At the top the cars come up into
/// the house from below, through a shaft in the hub the house stands on; at the base they sit on the roof and leave
/// through the house's roof. The cars are kinematic, moved every physics step with the planet (see ElevatorCar), so a
/// rider stands in one like on any turning ground. A ramp on the base's east side leads up from the ground.
///
/// The top station is compact: a white hub on the ribbon with the house on top, and no landing pad. Ships dock at the
/// airlock that sticks out from the house's north side: a short glass chamber at the house's floor level with a round
/// port in its end wall, whose collar reaches out, takes hold of a ship lined up tail-first with it and draws it in
/// until its iris door seats on the collar (see AirlockPort). The ship hangs there in space beside the station, with
/// nothing under its skids, and the astronaut walks through the collar into the station. The house and the chamber
/// hold air; the collar's cap seals the chamber while no ship is on it.
///
/// Geostationary radius: r = (GM / w^2)^(1/3), with GM = g R^2 (Humble Abode: g 12, R 6 km, a 600 s day: 15.8 km).
public class SpaceElevator : MonoBehaviour, IDockStation
{
	private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
	private static readonly int PlanetCentreId = Shader.PropertyToID("_PlanetCentre");
	private static readonly int ToSunId = Shader.PropertyToID("_ToSun");

	public string bodyName = "Humble Abode";
	[Tooltip("How far past geostationary height the counterweight hangs, as a fraction of the geostationary radius")]
	public float counterweightBeyond = 0.35f;
	public float ribbonWidth = 6;
	[Tooltip("How far below geostationary height the dock sits (m): the further, the stronger the pull there towards the planet")]
	public float dockBelow = 1500;

	[Header("Cars")]
	[Tooltip("The cars' acceleration leaving the base and braking into it, m/s^2")]
	public float carAcceleration = 3;
	[Tooltip("The cars' top speed along the ribbon, m/s")]
	public float carCruise = 250;
	[Tooltip("Near the top the pull is weak: the cars brake and start at no more than this fraction of it, so riders stay on the floor")]
	public float carComfort = 0.8f;

	private CelestialBody _body;
	private Vector3 _radial;       // the elevator's direction from the planet's centre, in the planet's own space
	private float _ground, _geo, _top, _dock;
	private Material _white, _dark, _glass, _light, _accent, _clear, _seat;
	private readonly List<ElevatorCar> _cars = new();
	private readonly PlatformDoor[,] _platformDoors = new PlatformDoor[2, 2];   // [stop, side (0 east, 1 west)]
	private readonly ElevatorPanel[,] _callPanels = new ElevatorPanel[2, 2];
	private Material _padStructure;
	private readonly List<Light> _padLights = new();
	private Transform _sun;
	private HumbleAbode.PadTarget _padTarget;

	/// The base's roof (the lower station's floor) above the ground, and the top station's floor above the dock's
	/// centre (the hub's middle, on the ribbon)
	public const float BaseRoof = 20;
	public const float FloorAbove = 26;

	/// The stations' round glass houses
	public const float HouseRadius = 11;
	public const float HouseHeight = 5;

	/// How far the top station reaches from the ribbon (the airlock chamber's end): for the HUD's brackets and the
	/// autopilot's clearance round it
	public const float StationRadius = 16;

	/// The hub under the top station: its radius, and how far it reaches below the dock's centre
	public const float HubRadius = 8;
	public const float HubBottom = 18;

	/// The top station's airlock chamber, north of the house (distances from the ribbon, heights over the floor): from
	/// the house's wall out to its end wall, where the port is; its half width and height. The port's line is as far
	/// over the floor as the collar's floor is below it, so the collar's floor and the station's are one
	public const float AirlockNear = 10.5f;
	public const float AirlockFar = 15;
	public const float AirlockHalf = 2.3f;
	public const float AirlockTop = 3.6f;
	public const float AirlockAxis = AirlockPort.FloorBelowAxis;

	/// Half the cars' shaft (their two footprints and the ribbon between them) along the equator and across it
	public const float ShaftEast = ElevatorCar.Inner + ElevatorCar.Depth + 0.15f;
	public const float ShaftNorth = ElevatorCar.Width / 2 + 0.15f;

	/// The top station's floor centre, from the drawn transform (for the HUD)
	public static SpaceElevator Instance { get; private set; }
	public Vector3 DockWorld => _body ? _body.transform.TransformPoint(_radial * (_dock + FloorAbove)) : Vector3.zero;

	/// The pull at the top station, m/s^2 towards the planet (gravity less the turning): what a ship hanging beside it
	/// has to hold against
	public float DockPull { get; private set; }
	public CelestialBody Body => _body;

	/// The elevator's direction from the planet's centre, in the planet's own space
	public Vector3 Radial => _radial;

	/// The two cars: [0] on the ribbon's east face, starting at the base; [1] on its west face, starting at the top
	public IReadOnlyList<ElevatorCar> Cars => _cars;

	/// The top station's airlock port
	public AirlockPort Port { get; private set; }

	public string DockName => $"Elevator dock ({(_body ? _body.bodyName : "")})";
	public float ReachRadius => StationRadius;
	public Vector3 StationCentre => TryGetStation(out Vector3 centre, out _, out _) ? centre : DockWorld;

	/// The landing pad on the base (Majeric, 2026-10-08: "a pad there so that we can spawn ships and player there if
	/// need be. It should be on the elevator's base itself"): the settlements' Landing Pad kit on the drum's top, west of
	/// the ribbon (away from the ramp), facing the station; a navigation target like theirs. Null until it's built, or
	/// if the kit hasn't been baked
	public HumbleAbode.PadPlan Pad { get; private set; }
	public const string PadName = "Space Elevator Pad";

	/// Whether it stands yet: it's built a second after load, once the terrain has a collider to find a site on (and
	/// never, if no site is found)
	public bool Built { get; private set; }

	/// The top station's floor centre, its outward direction (up, along the ribbon) and its east (along the equator,
	/// across the ribbon's thin side), in the planet's physics pose: where the ship's physics sees it. (DockWorld
	/// follows the drawn transform, which is fine for the HUD but can be a step behind the physics.) The ribbon runs up
	/// through the centre.
	public bool TryGetStation(out Vector3 centre, out Vector3 up, out Vector3 east)
	{
		IRotatingFrame frame = Built ? RotatingFrame.Of(_body) : null;
		if (frame == null)
		{
			centre = up = east = Vector3.zero;
			return false;
		}

		centre = frame.ToWorld(_radial * (_dock + FloorAbove));
		up = frame.PhysicsRotation * _radial;
		east = frame.PhysicsRotation * Vector3.Cross(Vector3.up, _radial).normalized;
		return true;
	}

	/// A point on a station's floor (stop 0 the base, 1 the top), eastOffset metres east of the ribbon (negative for
	/// west), in the planet's physics pose
	public bool TryGetStationFloor(int stop, float eastOffset, out Vector3 point, out Vector3 up)
	{
		IRotatingFrame frame = Built ? RotatingFrame.Of(_body) : null;
		if (frame == null)
		{
			point = up = Vector3.zero;
			return false;
		}

		Vector3 east = Vector3.Cross(Vector3.up, _radial).normalized;
		point = frame.ToWorld(_radial * StopFloor(stop) + east * eastOffset);
		up = frame.PhysicsRotation * _radial;
		return true;
	}

	/// A point in or by a station, eastOffset metres east of the ribbon, northOffset north and height over its floor,
	/// in the planet's physics pose
	public bool TryGetStationPoint(int stop, float eastOffset, float northOffset, float height, out Vector3 point, out Vector3 up)
	{
		IRotatingFrame frame = Built ? RotatingFrame.Of(_body) : null;
		if (frame == null)
		{
			point = up = Vector3.zero;
			return false;
		}

		Vector3 east = Vector3.Cross(Vector3.up, _radial).normalized;
		Vector3 north = Vector3.Cross(_radial, east);
		point = frame.ToWorld(_radial * (StopFloor(stop) + height) + east * eastOffset + north * northOffset);
		up = frame.PhysicsRotation * _radial;
		return true;
	}

	/// A station's floor, as a radius from the planet's centre
	private float StopFloor(int stop) => stop == 0 ? _ground + BaseRoof : _dock + FloorAbove;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
		{
			if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<SpaceElevator>())
			{
				new GameObject("Space Elevator").AddComponent<SpaceElevator>();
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
		}

		PlanetRotation rotation = _body ? _body.GetComponent<PlanetRotation>() : null;
		if (!rotation)
		{
			yield break;
		}
		yield return null;   // the terrain's collider is built in the first frames
		yield return new WaitForSeconds(1);

		float mu = _body.surfaceGravity * _body.radius * _body.radius;
		_geo = Mathf.Pow(mu / (rotation.AngularSpeed * rotation.AngularSpeed), 1f / 3f);
		_top = _geo * (1 + counterweightBeyond);
		_dock = _geo - dockBelow;
		float floorRadius = _dock + FloorAbove;
		// (what a ship feels there: the planet's pull as a craft has it, Gravity.CraftScale, less the turning. The height
		// itself is the planet's own, where the bodies' gravity and the turning cancel)
		DockPull = mu * Gravity.CraftScale / (floorRadius * floorRadius) - rotation.AngularSpeed * rotation.AngularSpeed * floorRadius;
		if (!FindSite())
		{
			yield break;
		}

		transform.SetParent(_body.transform, false);
		transform.localPosition = Vector3.zero;
		transform.localRotation = Quaternion.identity;
		gameObject.layer = _body.gameObject.layer;
		Materials();
		Build();
		Physics.SyncTransforms();
		BuildCars(mu, rotation);
		if (Pad != null)
		{
			_padTarget = new HumbleAbode.PadTarget(Pad, _body);
			NavTargets.Registered.Add(_padTarget);
		}
		Built = true;
	}

	private void OnDestroy()
	{
		if (_padTarget != null)
		{
			NavTargets.Registered.Remove(_padTarget);
		}
		if (_padStructure)
		{
			Destroy(_padStructure);
		}
		foreach (ElevatorCar car in _cars)
		{
			if (car)
			{
				Destroy(car.gameObject);
			}
		}
	}

	/// The elevator's site in its planet's sites (PlanetSites, on the shape): the flat terrace it stands on, found on the
	/// equator by the site search (Heliopause &gt; Sites &gt; Bake sites) and built into the terrain
	public const string SiteName = "Space Elevator";

	/// The baked site; without one, the highest dry land on the equator (the equator is the one line a ribbon can hang
	/// straight up from), found on the collider as before
	private bool FindSite()
	{
		Transform planet = _body.transform;
		CelestialBodyGenerator generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
		PlanetSites sites = generator && generator.body && generator.body.shape ? generator.body.shape.sites : null;
		if (sites && sites.TryGet(SiteName, out PlanetSite site))
		{
			_radial = site.direction.normalized;
			_ground = site.height * generator.BodyScale;
			return true;
		}

		float sea = generator ? generator.GetOceanRadius() : 0;
		float best = -1f;
		for (int k = 0; k < 72; k++)
		{
			float angle = k * 5f;
			Vector3 local = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
			Vector3 world = World.PlanetPose.DirectionToPhysics(_body, local);
			Vector3 centre = World.PlanetPose.ToPhysics(_body, Vector3.zero);
			if (!Physics.Raycast(centre + world * _body.radius * 1.5f, -world, out RaycastHit hit, _body.radius * 1.5f))
			{
				continue;
			}
			if (!hit.collider.transform.IsChildOf(planet))
			{
				continue;
			}
			float r = (hit.point - centre).magnitude;
			// Prefer land a little above the sea, and flat
			float flat = Vector3.Dot(hit.normal, world);
			float score = (r - sea) * flat;
			if (r > sea + 20 && flat > 0.9f && score > best)
			{
				best = score;
				_radial = local;
				_ground = r;
			}
		}

		return best > 0;
	}

	private void Materials()
	{
		Shader shader = Shader.Find("Universal Render Pipeline/Lit");
		Material Make(Color c, float gloss, Color? glow = null)
		{
			Material m = new Material(shader) { color = c };
			UrpMaterials.SetSmoothness(m, gloss);
			if (glow.HasValue)
			{
				m.EnableKeyword("_EMISSION");
				m.SetColor(EmissionColorId, glow.Value);
			}

			return m;
		}

		_white = Make(new Color(0.93f, 0.93f, 0.91f), 0.4f);
		_dark = Make(new Color(0.25f, 0.27f, 0.3f), 0.3f);
		_glass = Make(new Color(0.25f, 0.45f, 0.65f), 0.9f);
		_light = Make(new Color(0.75f, 0.95f, 1f), 0.2f, new Color(0.6f, 1.6f, 2f));
		_accent = Make(new Color(0.2f, 0.85f, 0.8f), 0.3f, new Color(0.1f, 0.6f, 0.55f));
		_seat = Make(new Color(0.30f, 0.72f, 0.82f), 0.3f);

		// See-through glass for the cars and the stations: premultiplied, so the reflections stay bright while the pane lets
		// the view through
		_clear = Make(new Color(0.35f, 0.55f, 0.75f, 0.22f), 0.95f);
		UrpMaterials.MakeTransparent(_clear);
	}

	// ---- building

	internal class Kit
	{
		public readonly List<Vector3> V = new();
		public readonly List<Vector3> N = new();
		public readonly List<int> T = new();

		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
		{
			Vector3 n = Vector3.Cross(b - a, c - a);
			if (n.sqrMagnitude < 1e-8f)
			{
				n = Vector3.Cross(c - a, d - a);
			}
			n.Normalize();
			bool flip = Vector3.Dot(n, outward) < 0;
			if (flip)
			{
				n = -n;
			}
			int i = V.Count;
			V.AddRange(new[] { a, b, c, d });
			N.AddRange(new[] { n, n, n, n });
			T.AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
		}

		/// A faceted cylinder along axis, from a to b, radius r0 at a and r1 at b, capped unless caps is false
		public void Frustum(Vector3 a, Vector3 b, float r0, float r1, int sides, Vector3 across, bool caps = true)
		{
			Vector3 axis = (b - a).normalized;
			Vector3 u = Vector3.ProjectOnPlane(across, axis).normalized;
			Vector3 w = Vector3.Cross(axis, u);
			for (int k = 0; k < sides; k++)
			{
				float t0 = 2 * Mathf.PI * k / sides;
				float t1 = 2 * Mathf.PI * (k + 1) / sides;
				Vector3 d0 = u * Mathf.Cos(t0) + w * Mathf.Sin(t0);
				Vector3 d1 = u * Mathf.Cos(t1) + w * Mathf.Sin(t1);
				Quad(a + d0 * r0, b + d0 * r1, b + d1 * r1, a + d1 * r0, d0 + d1);
				if (!caps)
				{
					continue;
				}
				if (r0 > 0)
				{
					Quad(a, a, a + d0 * r0, a + d1 * r0, -axis);
				}
				if (r1 > 0)
				{
					Quad(b, b, b + d1 * r1, b + d0 * r1, axis);
				}
			}
		}

		public void Box(Vector3 c, Vector3 x, Vector3 y, Vector3 z)
		{
			foreach ((Vector3 n, Vector3 u, Vector3 v) in new[] { (x, y, z), (-x, z, y), (y, z, x), (-y, x, z), (z, x, y), (-z, y, x) })
			{
				Quad(c + n - u - v, c + n + u - v, c + n + u + v, c + n - u + v, n);
			}
		}

		/// A piece of wall standing on a four-cornered footprint (inner and outer corner at each end) and rising by
		/// rise. Pieces round a ring that share their corners meet on shared edges, where boxes would pass through
		/// each other at every corner
		public void Panel(Vector3 in0, Vector3 out0, Vector3 out1, Vector3 in1, Vector3 rise)
		{
			Vector3 outward = out0 + out1 - in0 - in1;
			Vector3 along = in1 + out1 - in0 - out0;
			Quad(out0, out1, out1 + rise, out0 + rise, outward);
			Quad(in0, in1, in1 + rise, in0 + rise, -outward);
			Quad(in0, out0, out0 + rise, in0 + rise, -along);
			Quad(in1, out1, out1 + rise, in1 + rise, along);
			Quad(in0, out0, out1, in1, -rise);
			Quad(in0 + rise, out0 + rise, out1 + rise, in1 + rise, rise);
		}

		/// A flat disc of a radius with a rectangular hole in its middle (half sizes holeE along e, holeN along n; 0
		/// for none), facing one way
		public void HoledDisc(Vector3 centre, Vector3 e, Vector3 n, float holeE, float holeN, float radius, int sides, Vector3 facing)
		{
			// Every facet's angle, and the hole's four corners, so the edges of the hole stay straight
			List<float> angles = new List<float>();
			for (int k = 0; k < sides; k++)
			{
				angles.Add(2 * Mathf.PI * k / sides);
			}
			bool holed = holeE > 0 && holeN > 0;
			if (holed)
			{
				float corner = Mathf.Atan2(holeN, holeE);
				angles.AddRange(new[] { corner, Mathf.PI - corner, Mathf.PI + corner, 2 * Mathf.PI - corner });
			}

			angles.Sort();
			Vector3 Inner(float a)
			{
				if (!holed)
				{
					return centre;
				}
				float c = Mathf.Cos(a);
				float s = Mathf.Sin(a);
				float t = Mathf.Min(Mathf.Abs(c) > 1e-5f ? holeE / Mathf.Abs(c) : float.MaxValue, Mathf.Abs(s) > 1e-5f ? holeN / Mathf.Abs(s) : float.MaxValue);
				return centre + (e * c + n * s) * t;
			}

			Vector3 Outer(float a) => centre + (e * Mathf.Cos(a) + n * Mathf.Sin(a)) * radius;
			for (int k = 0; k < angles.Count; k++)
			{
				float a0 = angles[k];
				float a1 = k + 1 < angles.Count ? angles[k + 1] : angles[0] + 2 * Mathf.PI;
				if (a1 - a0 < 1e-5f)
				{
					continue;
				}
				Quad(Inner(a0), Outer(a0), Outer(a1), Inner(a1), facing);
			}
		}

		/// A flat ring between two radii, facing one way
		public void Ring(Vector3 centre, Vector3 e, Vector3 n, float r0, float r1, int sides, Vector3 facing)
		{
			for (int k = 0; k < sides; k++)
			{
				float t0 = 2 * Mathf.PI * k / sides;
				float t1 = 2 * Mathf.PI * (k + 1) / sides;
				Vector3 d0 = e * Mathf.Cos(t0) + n * Mathf.Sin(t0);
				Vector3 d1 = e * Mathf.Cos(t1) + n * Mathf.Sin(t1);
				Quad(centre + d0 * r0, centre + d0 * r1, centre + d1 * r1, centre + d1 * r0, facing);
			}
		}

		/// The four walls of a rectangular tube from a to b (half sizes halfE along e, halfN along n), facing in or out
		public void RectTube(Vector3 a, Vector3 b, Vector3 e, Vector3 n, float halfE, float halfN, bool inward)
		{
			foreach ((Vector3 side, Vector3 along) in new[] { (e * halfE, n * halfN), (-e * halfE, n * halfN), (n * halfN, e * halfE), (-n * halfN, e * halfE) })
			{
				Quad(a + side - along, a + side + along, b + side + along, b + side - along, inward ? -side : side);
			}
		}

		public Mesh Mesh(string name)
		{
			Mesh m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			m.SetVertices(V);
			m.SetNormals(N);
			m.SetTriangles(T, 0);
			m.RecalculateBounds();
			return m;
		}
	}

	private GameObject Part(string name, Kit kit, Material material, bool solid, Transform parent = null)
	{
		GameObject go = new GameObject(name) { layer = gameObject.layer };
		go.transform.SetParent(parent ? parent : transform, false);
		Mesh mesh = kit.Mesh(name);
		go.AddComponent<MeshFilter>().sharedMesh = mesh;
		go.AddComponent<MeshRenderer>().sharedMaterial = material;
		if (solid)
		{
			go.AddComponent<MeshCollider>().sharedMesh = mesh;
		}
		return go;
	}

	/// A box collider (collision only), oriented by its half extents
	private void SolidBox(string name, Vector3 centre, Vector3 x, Vector3 y, Vector3 z)
	{
		GameObject go = new GameObject(name) { layer = gameObject.layer };
		go.transform.SetParent(transform, false);
		go.transform.localPosition = centre;
		go.transform.localRotation = Quaternion.LookRotation(z, y);
		go.AddComponent<BoxCollider>().size = new Vector3(x.magnitude * 2, y.magnitude * 2, z.magnitude * 2);
	}

	/// Collision only, not drawn (walls whose drawn parts are split between white frame and glass)
	private void Solid(string name, Kit kit)
	{
		GameObject go = new GameObject(name) { layer = gameObject.layer };
		go.transform.SetParent(transform, false);
		go.AddComponent<MeshCollider>().sharedMesh = kit.Mesh(name);
	}

	private void Build()
	{
		Vector3 up = _radial;
		Vector3 east = Vector3.Cross(Vector3.up, up).normalized;   // along the equator
		Vector3 north = Vector3.Cross(up, east);
		Vector3 baseCentre = up * _ground;
		Vector3 dock = up * _dock;

		// The ribbon: a flat band, edge on to the turning, from the base to the counterweight
		Kit ribbon = new Kit();
		float half = ribbonWidth / 2;
		ribbon.Box(up * (_ground + _top) / 2, north * half, east * 0.4f, up * (_top - _ground) / 2);
		Part("Ribbon", ribbon, _dark, false);

		// Lights up the ribbon every 250 m, both faces (close to the ribbon, clear of the cars riding its faces)
		Kit beads = new Kit();
		for (float r = _ground + 60; r < _top; r += 250)
		{
			foreach (float side in new[] { 1f, -1f })
			{
				beads.Box(up * r + east * side * 0.55f, north * (half + 0.6f), east * 0.2f, up * 1.5f);
			}
		}

		Part("Ribbon Lights", beads, _light, false);

		// The ramp up to the base, fitted to the ground before the base itself stands in the way
		BuildRamp(up, east, north, baseCentre);

		// The base: a broad white drum with a glass band and a stepped roof, the lower station on top
		Kit basement = new Kit();
		basement.Frustum(baseCentre - up * 10, baseCentre + up * 8, 90, 84, 40, north);
		basement.Frustum(baseCentre + up * 8, baseCentre + up * BaseRoof, 60, 36, 32, north);
		Part("Base Station", basement, _white, true);
		Kit baseGlass = new Kit();
		baseGlass.Frustum(baseCentre + up * 3, baseCentre + up * 7, 86.5f, 85.5f, 40, north);
		Part("Base Station Glass", baseGlass, _glass, false);
		// The ribbon's anchor on the roof, between the cars' places
		Kit anchor = new Kit();
		anchor.Box(baseCentre + up * (BaseRoof + 0.6f), north * (half + 0.1f), east * 0.7f, up * 0.6f);
		Part("Ribbon Anchor", anchor, _dark, false);

		// The dock below geostationary height: a white hub on the ribbon, a drum flaring in at its foot, carrying the
		// top station's floor (a disc just wider than the house, its own slab) on its top. No landing pad: a ship docks
		// at the airlock and hangs in space beside the station. The cars' shaft runs up through the hub into the house.
		Kit hub = new Kit();
		Vector3 floorTop = dock + up * FloorAbove;
		Vector3 slab = floorTop - up * 0.6f;
		float rim = HouseRadius + 0.3f;
		BuildFloor(hub, floorTop, slab, up, east, north, rim);   // the station's floor, and the airlock chamber's
		hub.Frustum(dock - up * (HubBottom - 8), slab, HubRadius, HubRadius, 24, north, false);
		hub.Frustum(dock - up * HubBottom, dock - up * (HubBottom - 8), 6.5f, HubRadius, 24, north, false);
		hub.HoledDisc(dock - up * HubBottom, east, north, ShaftEast, ShaftNorth, 6.5f, 24, -up);
		hub.RectTube(dock - up * HubBottom, floorTop, east, north, ShaftEast, ShaftNorth, true);
		Part("Dock", hub, _white, true);
		// A glass band round the hub's middle, like the base's
		Kit band = new Kit();
		band.Frustum(dock - up * 4, dock + up * 4, HubRadius + 0.05f, HubRadius + 0.05f, 24, north);
		Part("Dock Glass", band, _glass, false);
		// Marker lights round the floor's rim, so the station reads from a way off
		Kit beacons = new Kit();
		for (int k = 0; k < 12; k++)
		{
			Vector3 d = Quaternion.AngleAxis(k * 30 + 15, up) * north;
			beacons.Box(slab + up * 0.3f + d * (rim + 0.05f), d * 0.08f, Vector3.Cross(up, d) * 0.5f, up * 0.15f);
		}

		Part("Dock Lights", beacons, _accent, false);

		// The counterweight: a dark mass at the ribbon's end
		Kit weight = new Kit();
		weight.Frustum(up * (_top - 60), up * (_top + 60), 70, 70, 20, north);
		weight.Frustum(up * (_top + 60), up * (_top + 90), 70, 30, 20, north);
		Part("Counterweight", weight, _dark, false);

		// The stations: at the base the cars leave up through the house's roof; at the top they stop inside the house,
		// and only the ribbon goes on up through its roof
		BuildStation(0, "Base", up * StopFloor(0), up, east, north, ShaftEast + 0.1f, ShaftNorth + 0.1f);
		BuildStation(1, "Top", up * StopFloor(1), up, east, north, 0.6f, half + 0.2f);
		BuildAirlock(up * StopFloor(1), up, east, north);
		BuildPad(up, east, north, baseCentre);
	}

	/// The top station's floor slab: a disc just wider than the house with a tongue out under the airlock chamber, as
	/// one piece with one top face. It's one piece for the astronaut's sake: a floor made of a disc and a separate
	/// chamber slab left the disc's rim face buried inside the slab with its top edge at floor height, and a capsule
	/// sunk a few millimetres into the floor there took a sideways contact from that hidden face, which the walking
	/// controller reads as a wall, and stuck at the seam. So the outline goes round the rim and out round the chamber,
	/// with the top, the underside and the edge built from that one outline
	private static void BuildFloor(Kit kit, Vector3 top, Vector3 bottom, Vector3 up, Vector3 east, Vector3 north, float rim)
	{
		const int sides = 24;
		const float half = AirlockHalf + 0.1f;      // the chamber's walls stand on the tongue's edges
		const float end = AirlockFar + 0.1f;        // its end wall too
		List<float> angles = new List<float>();
		for (int k = 0; k < sides; k++)
		{
			angles.Add(2 * Mathf.PI * k / sides);
		}
		// The outline's corners: where the tongue's sides leave the rim, and the tongue's far corners
		float leave = Mathf.Sqrt(rim * rim - half * half);
		foreach (float x in new[] { half, -half })
		{
			angles.Add(Mathf.Atan2(leave, x));
			angles.Add(Mathf.Atan2(end, x));
		}

		angles.Sort();
		// The outline: the rim, except where a ray from the centre leaves through the tongue's end or sides first
		Vector3 Outer(float a)
		{
			float c = Mathf.Cos(a);
			float s = Mathf.Sin(a);
			float r = rim;
			if (s > 1e-5f)
			{
				float atEnd = end / s;
				if (Mathf.Abs(c) * atEnd <= half + 1e-4f)
				{
					r = Mathf.Max(r, atEnd);
				}
				else if (Mathf.Abs(c) > 1e-5f)
				{
					float atSide = half / Mathf.Abs(c);
					if (s * atSide >= leave - 1e-4f)
					{
						r = Mathf.Max(r, atSide);
					}
				}
			}

			return (east * c + north * s) * r;
		}

		Vector3 Hole(float a)
		{
			float c = Mathf.Cos(a);
			float s = Mathf.Sin(a);
			float t = Mathf.Min(Mathf.Abs(c) > 1e-5f ? ShaftEast / Mathf.Abs(c) : float.MaxValue, Mathf.Abs(s) > 1e-5f ? ShaftNorth / Mathf.Abs(s) : float.MaxValue);
			return (east * c + north * s) * t;
		}

		// The shaft's corners keep the hole's edges straight
		float corner = Mathf.Atan2(ShaftNorth, ShaftEast);
		List<float> withHole = new List<float>(angles) { corner, Mathf.PI - corner, Mathf.PI + corner, 2 * Mathf.PI - corner };
		withHole.Sort();
		for (int k = 0; k < withHole.Count; k++)
		{
			float a0 = withHole[k];
			float a1 = k + 1 < withHole.Count ? withHole[k + 1] : withHole[0] + 2 * Mathf.PI;
			if (a1 - a0 < 1e-5f)
			{
				continue;
			}
			kit.Quad(top + Hole(a0), top + Outer(a0), top + Outer(a1), top + Hole(a1), up);
		}

		for (int k = 0; k < angles.Count; k++)
		{
			float a0 = angles[k];
			float a1 = k + 1 < angles.Count ? angles[k + 1] : angles[0] + 2 * Mathf.PI;
			if (a1 - a0 < 1e-5f)
			{
				continue;
			}
			Vector3 o0 = Outer(a0);
			Vector3 o1 = Outer(a1);
			Vector3 mid = Vector3.ProjectOnPlane(o0 + o1, up);
			kit.Quad(bottom + o0, top + o0, top + o1, bottom + o1, mid);   // the edge
			Vector3 d0 = (east * Mathf.Cos(a0) + north * Mathf.Sin(a0)) * HubRadius;
			Vector3 d1 = (east * Mathf.Cos(a1) + north * Mathf.Sin(a1)) * HubRadius;
			kit.Quad(bottom + d0, bottom + o0, bottom + o1, bottom + d1, -up);   // the underside, out from the hub
		}
	}

	/// The top station's airlock: a short glass chamber sticking out from the house's north doorway, past the floor's
	/// rim into space, at the house's floor level, with the port in its end wall. The collar's floor is level with the
	/// chamber's, so a docked ship's iris door stands 1 m over the floor, and the ship hangs out beyond the end wall
	/// with nothing under it. The chamber's floor is the station's own slab (see BuildFloor)
	private void BuildAirlock(Vector3 floor, Vector3 up, Vector3 east, Vector3 north)
	{
		Kit white = new Kit();
		Kit glass = new Kit();
		Kit solid = new Kit();
		const float half = AirlockHalf;
		const float top = AirlockTop;
		const float near = AirlockNear;
		const float far = AirlockFar;
		const float length = far - near;
		const float midN = (near + far) / 2;
		Vector3 At(float e, float n, float h) => floor + east * e + north * n + up * h;

		// The side walls: white below and above a band of glass, like the house's, with white posts along them
		foreach (float s in new[] { 1f, -1f })
		{
			float x = s * half;
			white.Box(At(x, midN, 0.4f), north * length / 2, up * 0.4f, east * 0.1f);
			// The glass stops where the white below and above it starts, as the house's does
			glass.Box(At(x, midN, (0.8f + top - 0.6f) / 2), north * length / 2, up * (top - 0.6f - 0.8f) / 2, east * 0.05f);
			white.Box(At(x, midN, top - 0.3f), north * length / 2, up * 0.3f, east * 0.1f);
			solid.Box(At(x, midN, top / 2), north * length / 2, up * top / 2, east * 0.1f);
			for (float n = near + 2.25f; n < far - 0.5f; n += 2.25f)
			{
				// A centimetre into the floor and the roof: ended at them, its foot and head lay in the wall bands' own
				white.Box(At(x, n, top / 2), north * 0.08f, up * (top / 2 + 0.01f), east * 0.12f);
			}
		}

		// The roof. The chamber's inner end is the house's own wall, with its north doorway; its floor is the station's
		// slab, which reaches out under it
		foreach (Kit kit in new[] { white, solid })
		{
			kit.Box(At(0, midN, top + 0.2f), east * (half + 0.1f), up * 0.2f, north * (length / 2 + 0.1f));
		}

		// The end wall, with the round opening the collar slides out through
		// The drawn wall's opening is the port's flange's own outline, and the flange lines it: a round opening with a
		// lining of its own lay just inside and outside the flange's, facet against facet
		RoundHoledWall(white, At(0, far, AirlockAxis), east, up, north, half, AirlockAxis, top - AirlockAxis, AirlockPort.OpeningRadius, 0.1f, AirlockPort.FlangeSides);
		RoundHoledWall(solid, At(0, far, AirlockAxis), east, up, north, half, AirlockAxis, top - AirlockAxis, AirlockPort.OpeningRadius, 0.1f);

		Part("Top Airlock", white, _white, false);
		Part("Top Airlock Glass", glass, _clear, false);
		Solid("Top Airlock Walls", solid);

		// The port, facing out along the chamber (north), its floor level with the station's
		Vector3 local = At(0, far, AirlockAxis);
		Quaternion facing = Quaternion.LookRotation(north, up);
		GameObject go = new GameObject("Top Airlock Port") { layer = gameObject.layer };
		go.transform.SetParent(transform, false);
		go.transform.localPosition = local;
		go.transform.localRotation = facing;
		Port = go.AddComponent<AirlockPort>();
		Port.portName = "Elevator airlock";
		Port.Setup(RotatingFrame.Of(_body), local, facing, _white, _glass, _dark);
		// The station's air: the chamber and the house
		Port.AddInteriorBox(At(0, midN, top / 2), facing, new Vector3(half, top / 2, length / 2));
		Port.AddInteriorCylinder(floor, up, HouseRadius, HouseHeight);
	}

	/// A slab of wall (half width halfE along e, from below under the centre to above over it, thick along n) with a
	/// round hole of radius r at its centre, the hole lined. With flangeSides, the hole is instead the outline of a
	/// flange of that many sides (corners at radius r, the first along e) and is left unlined, for the flange to line
	internal static void RoundHoledWall(Kit kit, Vector3 centre, Vector3 e, Vector3 u, Vector3 n, float halfE, float below, float above, float r, float thick, int flangeSides = 0)
	{
		int sides = flangeSides > 0 ? flangeSides : 24;
		List<float> angles = new List<float>();
		for (int k = 0; k < sides; k++)
		{
			angles.Add(2 * Mathf.PI * k / sides);
		}
		foreach ((float x, float y) in new[] { (halfE, above), (-halfE, above), (-halfE, -below), (halfE, -below) })
		{
			float a = Mathf.Atan2(y, x);
			angles.Add(a < 0 ? a + 2 * Mathf.PI : a);
		}

		// The drawn wall is cut off where its opening passes its own edge. The elevator's port sits 1.03 m over the floor
		// with an opening 1.64 m in radius, so the opening dips below the wall's foot: left alone, the wall there was drawn
		// from the opening back up to its foot, inside out, in the face of the floor slab's end, and fought with it over
		// a square metre under the port. The collider's wall is left as it was
		bool clip = flangeSides > 0;
		if (clip)
		{
			const int steps = 1440;
			for (int k = 0; k < steps; k++)
			{
				float a0 = 2 * Mathf.PI * k / steps;
				float a1 = 2 * Mathf.PI * (k + 1) / steps;
				bool inside = RimReach(a0) < EdgeReach(a0);
				if (inside == RimReach(a1) < EdgeReach(a1))
				{
					continue;
				}

				for (int i = 0; i < 30; i++)
				{
					float middle = (a0 + a1) / 2;
					if (RimReach(middle) < EdgeReach(middle) == inside)
					{
						a0 = middle;
					}
					else
					{
						a1 = middle;
					}
				}

				angles.Add((a0 + a1) / 2);
			}
		}

		angles.Sort();
		float EdgeReach(float a)
		{
			float c = Mathf.Cos(a);
			float s = Mathf.Sin(a);
			return Mathf.Min(c > 1e-5f ? halfE / c : c < -1e-5f ? halfE / -c : float.MaxValue, s > 1e-5f ? above / s : s < -1e-5f ? below / -s : float.MaxValue);
		}

		Vector3 Edge(float a) => (e * Mathf.Cos(a) + u * Mathf.Sin(a)) * EdgeReach(a);

		float RimReach(float a)
		{
			if (flangeSides == 0)
			{
				return r;
			}

			// On the flange's straight side, not the circle through its corners
			float step = 2 * Mathf.PI / flangeSides;
			float fromMiddle = a - (Mathf.Floor(a / step) + 0.5f) * step;
			return r * Mathf.Cos(step / 2) / Mathf.Cos(fromMiddle);
		}

		Vector3 Rim(float a) => (e * Mathf.Cos(a) + u * Mathf.Sin(a)) * (clip ? Mathf.Min(RimReach(a), EdgeReach(a)) : RimReach(a));

		foreach (float side in new[] { 1f, -1f })
		{
			Vector3 face = centre + n * (side * thick);
			for (int k = 0; k < angles.Count; k++)
			{
				float a0 = angles[k];
				float a1 = k + 1 < angles.Count ? angles[k + 1] : angles[0] + 2 * Mathf.PI;
				if (a1 - a0 < 1e-5f || (clip && RimReach((a0 + a1) / 2) >= EdgeReach((a0 + a1) / 2)))
				{
					continue;
				}
				kit.Quad(face + Rim(a0), face + Edge(a0), face + Edge(a1), face + Rim(a1), n * side);
			}
		}

		// The hole's lining, facing in
		for (int k = 0; k < angles.Count && flangeSides == 0; k++)
		{
			float a0 = angles[k];
			float a1 = k + 1 < angles.Count ? angles[k + 1] : angles[0] + 2 * Mathf.PI;
			if (a1 - a0 < 1e-5f)
			{
				continue;
			}
			Vector3 d = Rim((a0 + a1) / 2);
			kit.Quad(centre + n * thick + Rim(a0), centre - n * thick + Rim(a0), centre - n * thick + Rim(a1), centre + n * thick + Rim(a1), -d);
		}
	}

	/// A ramp on the base's east side from the ground up to the top of its drum (8 m up), as long as it needs to be to
	/// meet the ground at a walkable slope; from there the roof's sloped step leads up to the lower station
	private void BuildRamp(Vector3 up, Vector3 east, Vector3 north, Vector3 baseCentre)
	{
		Transform planet = _body.transform;
		const float drum = 84;
		const float top = 8;
		float footOut = 130f;
		float footHeight = -2f;
		for (float d = 100f; d <= 220; d += 5)
		{
			Vector3 probe = baseCentre + east * d + up * 80;
			if (!Physics.Raycast(World.PlanetPose.ToPhysics(_body, probe), World.PlanetPose.DirectionToPhysics(_body, -up), out RaycastHit hit, 200))
			{
				continue;
			}
			if (!hit.collider.transform.IsChildOf(planet) || hit.collider.transform.IsChildOf(transform))
			{
				continue;
			}
			float h = Vector3.Dot(World.PlanetPose.ToLocal(_body, hit.point) - baseCentre, up);
			if (Mathf.Abs(top - h) / (d - drum) <= Mathf.Tan(22 * Mathf.Deg2Rad))
			{
				footOut = d;
				footHeight = h;
				break;
			}
		}

		Vector3 from = baseCentre + east * (drum - 2) + up * top;
		Vector3 to = baseCentre + east * (footOut + 2) + up * (footHeight - 0.4f);
		Vector3 along = to - from;
		Vector3 normal = Vector3.Cross(along.normalized, north).normalized;
		if (Vector3.Dot(normal, up) < 0)
		{
			normal = -normal;
		}
		Vector3 mid = (from + to) / 2;
		Kit ramp = new Kit();
		ramp.Box(mid - normal * 0.5f, along / 2, north * 3.5f, normal * 0.5f);
		foreach (float side in new[] { 1f, -1f })
		{
			ramp.Box(mid + north * side * 3.6f + normal * 0.5f, along / 2, north * 0.1f, normal * 0.5f);   // kerbs
		}

		Part("Base Ramp", ramp, _white, true);
	}

	/// The drum's top (the deck the ramp comes up to) over the ground, its radius there and its facets, as Build makes
	/// them
	private const float DrumTop = 8;
	private const float DrumRadius = 84;
	private const int DrumSides = 40;

	/// The pad's middle from the ribbon, west (m). The kit is 15 m in radius and the drum's top a ring only 24 m wide
	/// (from the foot of the roof's sloped step at 60 m to the rim at 84 m), so the pad stands across the rim: its inner
	/// edge 5 m clear of the step, its middle (where the ship parks) over the drum, its outer side on an apron built out
	/// from the drum at the same height
	private const float PadOut = 80;

	/// The apron: how far round the drum's rim it reaches either side of west (degrees; the pad's rim crosses the drum's
	/// at about 10), its depth (the deck's rim reaches 0.5 m down into it), and how finely its outer edge is faceted
	private const float ApronHalfAngle = 13.5f;
	private const float ApronDepth = 1.2f;
	private const int ApronSegments = 24;

	/// Which of the kit's decks (they differ in greening and fading): the base is still looked after
	private const int PadSeed = 0;

	/// The landing pad on the base's west side: the kit's deck, its two boxes to park on and its real edge lights, on the
	/// drum's top and an apron out from the drum's rim under its outer side, carried on three columns. From the deck
	/// the astronaut walks across the drum's top and up the roof's sloped step to the lower station's west doorway
	private void BuildPad(Vector3 up, Vector3 east, Vector3 north, Vector3 baseCentre)
	{
		HumbleAbode.LandingPadKit kit = HumbleAbode.LandingPadKit.Load();
		if (!kit)
		{
			Debug.LogWarning("Space Elevator: no Landing Pad kit (Heliopause > Humble Abode > Bake landing pad), so no pad on the base");
			return;
		}

		Transform group = new GameObject("Base") { layer = gameObject.layer }.transform;
		group.SetParent(transform, false);
		Vector3 deckLevel = baseCentre + up * DrumTop;
		Vector3 west = Vector3.Cross(up, north);   // the drum's facets turn from north towards here (Kit.Frustum)
		Vector3 centre = deckLevel + west * PadOut;

		// The apron's inner edge runs along the drum's rim, facet by facet, so its top meets the drum's top edge to edge
		// (an overlap would flicker); its outer edge is an arc round the pad's middle through the inner edge's ends
		Vector3 Facet(float degrees) => (north * Mathf.Cos(degrees * Mathf.Deg2Rad) + west * Mathf.Sin(degrees * Mathf.Deg2Rad)) * DrumRadius;
		Vector3 Rim(float degrees)
		{
			const float step = 360f / DrumSides;
			float k = Mathf.Floor(degrees / step);
			return Vector3.Lerp(Facet(k * step), Facet((k + 1) * step), degrees / step - k);
		}

		Vector3 end = Rim(90 - ApronHalfAngle) - west * PadOut;
		float reach = end.magnitude;
		float endAngle = Mathf.Atan2(Vector3.Dot(end, north), Vector3.Dot(end, west));
		Vector3 Inner(int i) => deckLevel + Rim(90 - ApronHalfAngle + 2 * ApronHalfAngle * i / ApronSegments);
		Vector3 Outer(int i)
		{
			float a = endAngle * (1 - 2f * i / ApronSegments);
			return centre + (west * Mathf.Cos(a) + north * Mathf.Sin(a)) * reach;
		}

		Kit apron = new Kit();
		Vector3 below = up * ApronDepth;
		for (int i = 0; i < ApronSegments; i++)
		{
			apron.Quad(Inner(i), Outer(i), Outer(i + 1), Inner(i + 1), up);
			apron.Quad(Inner(i) - below, Outer(i) - below, Outer(i + 1) - below, Inner(i + 1) - below, -up);
			apron.Quad(Outer(i), Outer(i + 1), Outer(i + 1) - below, Outer(i) - below, (Outer(i) + Outer(i + 1)) / 2 - centre);
		}

		Part("Pad Apron", apron, _white, true, group);
		// Its columns, under the outer edge and clear of the drum's foot, down into the ground
		Kit columns = new Kit();
		foreach (float degrees in new[] { -50f, 0f, 50f })
		{
			float a = degrees * Mathf.Deg2Rad;
			Vector3 at = centre + (west * Mathf.Cos(a) + north * Mathf.Sin(a)) * (reach - 2.5f);
			columns.Frustum(at - up * (DrumTop + 1), at - below, 0.75f, 0.55f, 12, north);
		}

		Part("Pad Apron Columns", columns, _white, true, group);

		// The pad, facing the station (its +z), built as a settlement's pad is (Settlement.Pad)
		Transform pad = new GameObject(PadName) { layer = gameObject.layer }.transform;
		pad.SetParent(group, false);
		pad.localPosition = centre;
		pad.localRotation = Quaternion.LookRotation(-west, up);
		_padStructure = new Material(Shader.Find("HumbleAbode/Structure")) { name = PadName + " Structure" };
		GameObject deck = new GameObject("Deck") { layer = gameObject.layer };
		deck.transform.SetParent(pad, false);
		deck.AddComponent<MeshFilter>().sharedMesh = kit.Deck(PadSeed);
		deck.AddComponent<MeshRenderer>().sharedMaterial = _padStructure;
		// The deck's round collider (a convex mesh over the whole disc); a kit baked before it has boxes
		if (kit.deckCollider)
		{
			GameObject solid = new GameObject("Deck Collider") { layer = gameObject.layer };
			solid.transform.SetParent(pad, false);
			solid.AddComponent<MeshCollider>().sharedMesh = kit.deckCollider;
			solid.GetComponent<MeshCollider>().convex = true;
		}
		for (int k = 0; k < kit.boxes.Count && !kit.deckCollider; k++)
		{
			HumbleAbode.LandingPadKit.Box b = kit.boxes[k];
			GameObject box = new GameObject($"Deck Collider {k + 1}") { layer = gameObject.layer };
			box.transform.SetParent(pad, false);
			box.transform.localPosition = b.centre;
			box.transform.localRotation = b.rotation;
			box.AddComponent<BoxCollider>().size = b.size;
		}

		Transform lights = new GameObject("Pad Lights") { layer = gameObject.layer }.transform;
		lights.SetParent(pad, false);
		for (int k = 0; k < kit.lights.Count; k++)
		{
			GameObject go = new GameObject($"Pad Light {k + 1}") { layer = gameObject.layer };
			go.transform.SetParent(lights, false);
			go.transform.localPosition = kit.lights[k];
			Light light = go.AddComponent<Light>();
			light.type = LightType.Point;
			light.color = kit.lightColour;
			light.range = kit.lightRange;
			light.intensity = kit.lightIntensity;
			light.shadows = LightShadows.None;
			light.enabled = false;
			_padLights.Add(light);
		}

		foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				_sun = body.transform;
			}
		}

		// Where it is for the navigation, the test site and the HUD: its top's middle, the way up there and its facing
		Vector3 top = centre + up * HumbleAbode.LandingPads.Top;
		Pad = new HumbleAbode.PadPlan
		{
			name = PadName,
			site = HumbleAbode.LandingPads.SiteOf(SiteName),
			level = top.magnitude,
			up = top.normalized,
			north = Vector3.ProjectOnPlane(-west, top.normalized).normalized,
		};
	}

	/// The pad's lights come on at night, as the settlements' do, and the glass on its posts with them
	private void LateUpdate()
	{
		if (!_padStructure || !_body || Pad == null)
		{
			return;
		}
		Vector3 centre = _body.transform.position;
		Vector3 toSun = _sun ? (_sun.position - centre).normalized : Vector3.zero;
		_padStructure.SetVector(PlanetCentreId, centre);
		_padStructure.SetVector(ToSunId, toSun);
		bool night = _sun && Vector3.Dot(_body.transform.TransformDirection(Pad.Up), toSun) < 0.05f;
		foreach (Light lamp in _padLights)
		{
			LampFade.Switch(lamp, night);
		}
	}

	/// A station: a round glass house round the ribbon with doorways east and west (and north at the top, into the
	/// airlock's chamber), and inside it a glass screen round the cars' shaft with a sliding door for each car, and
	/// beside each door a panel to call the car
	/// The stations' and cars' lamps: a cool white like their lit strips, no shadows
	private static readonly Color LampColour = new(0.86f, 0.95f, 1f);

	/// A real light at a lamp: a point light, local to its parent
	private void Lamp(string name, Transform parent, Vector3 localPosition, float range, float intensity)
	{
		GameObject go = new GameObject(name) { layer = gameObject.layer };
		go.transform.SetParent(parent, false);
		go.transform.localPosition = localPosition;
		Light light = go.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = LampColour;
		light.range = range;
		light.intensity = intensity;
		light.shadows = LightShadows.None;
	}

	private void BuildStation(int stop, string name, Vector3 floor, Vector3 up, Vector3 east, Vector3 north, float roofHoleEast, float roofHoleNorth)
	{
		// The top station's north panel is a doorway too, into its airlock's chamber
		bool northDoor = stop == 1;
		Kit white = new Kit();
		Kit glass = new Kit();
		Kit solid = new Kit();
		Kit screens = new Kit();
		const float h = HouseHeight;
		const float doorHeight = 3;
		const int panels = 24;

		// The house's wall: panels round, white below and above a band of glass; the east and west panels are doorways
		Vector3 Dir(float degrees) => east * Mathf.Cos(degrees * Mathf.Deg2Rad) + north * Mathf.Sin(degrees * Mathf.Deg2Rad);
		// The drawn wall's pieces are cut on the corner lines they share with their neighbours (they were boxes 3 per
		// cent over long, which passed through each other at every corner and fought there: Majeric, 2026-11-15)
		float mitre = 1 / Mathf.Cos(Mathf.PI / panels);
		void Wall(Kit kit, Vector3 d0, Vector3 d1, float y0, float y1, float halfThick)
		{
			float t = halfThick * mitre;
			Vector3 foot = floor + up * y0;
			kit.Panel(foot + d0 * (HouseRadius - t), foot + d0 * (HouseRadius + t), foot + d1 * (HouseRadius + t), foot + d1 * (HouseRadius - t), up * (y1 - y0));
		}

		// Glass stops where the white above and below it starts. Run 2 cm into the white, its end faces lay in the white's
		// end faces over those 2 cm, both facing the same way, and fought at every doorway's reveal. Stopped at the white,
		// its top and bottom lie against the white's facing the other way, and of two faces back to back only one is drawn
		for (int k = 0; k < panels; k++)
		{
			Vector3 d0 = Dir((k - 0.5f) * 360f / panels);
			Vector3 d1 = Dir((k + 0.5f) * 360f / panels);
			Vector3 p0 = floor + d0 * HouseRadius;
			Vector3 p1 = floor + d1 * HouseRadius;
			Vector3 mid = (p0 + p1) / 2;
			Vector3 along = (p1 - p0) / 2 * 1.03f;
			Vector3 thick = (d0 + d1).normalized * 0.1f;
			if (k == 0 || k == panels / 2 || (northDoor && k == panels / 4))
			{
				Wall(white, d0, d1, doorHeight, h, 0.1f);
				solid.Box(mid + up * (doorHeight + h) / 2, along, up * (h - doorHeight) / 2, thick);
				continue;
			}

			Wall(white, d0, d1, 0, 0.8f, 0.1f);
			Wall(glass, d0, d1, 0.8f, h - 0.6f, 0.05f);
			Wall(white, d0, d1, h - 0.6f, h, 0.1f);
			solid.Box(mid + up * h / 2, along, up * h / 2, thick);
		}

		// The roof, open over the shaft (base) or round the ribbon (top)
		void Roof(Kit kit)
		{
			kit.HoledDisc(floor + up * (h + 0.4f), east, north, roofHoleEast, roofHoleNorth, HouseRadius + 0.3f, panels, up);
			kit.HoledDisc(floor + up * h, east, north, roofHoleEast, roofHoleNorth, HouseRadius + 0.3f, panels, -up);
			kit.Frustum(floor + up * h, floor + up * (h + 0.4f), HouseRadius + 0.3f, HouseRadius + 0.3f, panels, north, false);
			kit.RectTube(floor + up * h, floor + up * (h + 0.4f), east, north, roofHoleEast, roofHoleNorth, true);
		}

		Roof(white);
		Roof(solid);

		// The screen round the shaft, floor to roof, with a doorway facing each car's door
		float ex = ShaftEast + 0.05f;
		float nx = ShaftNorth + 0.05f;
		void Screen(Vector3 foot, Vector3 alongHalf, Vector3 thickHalf, float y0, float y1, float trimLow, float trimHigh)
		{
			// What is drawn stops at the face of the post at each end (trimLow short of the end against alongHalf, trimHigh
			// short of the end along it); the collider keeps its length. Run on into the posts, the rails' tops, bottoms and
			// ends lay in the posts' and in each other's
			Vector3 along = alongHalf.normalized;
			Vector3 centre = foot + along * (trimLow - trimHigh) / 2;
			Vector3 drawn = alongHalf - along * (trimLow + trimHigh) / 2;
			float glass0 = y0 + 0.16f;
			float glass1 = y1 - 0.3f;
			white.Box(centre + up * (y0 + 0.08f), drawn, up * 0.08f, thickHalf);
			screens.Box(centre + up * (glass0 + glass1) / 2, drawn, up * (glass1 - glass0) / 2, thickHalf * 0.6f);
			white.Box(centre + up * (y1 - 0.15f), drawn, up * 0.15f, thickHalf);
			// A box collider, not a piece of the walls' mesh: the cars come up the shaft past these at speed, with a
			// rider whose head passes within a metre or two of their feet, and against a triangle mesh on a body
			// moving several metres a physics step PhysX's speculative sweep handed back bogus contacts with the
			// rider's capsule buried metres deep in a screen still five metres above them, and shoved them off the
			// car's floor at up to 18 m/s; a convex box gets a proper swept test
			SolidBox($"{name} Station Screen", foot + up * (y0 + y1) / 2, alongHalf, up * (y1 - y0) / 2, thickHalf);
		}

		const float doorHalf = 0.9f;
		// From a screen's end to the near face of its corner post (0.07 either side of the corner), and of a door jamb (0.05)
		const float toCorner = 0.05f + 0.07f;
		const float toJamb = 0.05f;
		foreach (float s in new[] { 1f, -1f })
		{
			Screen(floor + north * s * nx, east * (ex + 0.05f), north * 0.05f, 0, h, toCorner, toCorner);
			float piece = (nx + 0.05f - doorHalf) / 2;
			foreach (float t in new[] { 1f, -1f })
			{
				// The jamb is at the end nearer the door, the corner post at the other
				Screen(floor + east * s * ex + north * t * (doorHalf + piece), north * piece, east * 0.05f, 0, h, t > 0 ? toJamb : toCorner, t > 0 ? toCorner : toJamb);
				white.Box(floor + east * s * ex + north * t * doorHalf + up * h / 2, north * 0.05f, up * h / 2, east * 0.07f);   // jamb
				white.Box(floor + east * s * ex + north * t * nx + up * h / 2, north * 0.07f, up * h / 2, east * 0.07f);   // corner, round both screens' ends
			}

			Screen(floor + east * s * ex, north * doorHalf, east * 0.05f, ElevatorCar.DoorHeight, h, toJamb, toJamb);   // over the doorway, between the jambs
		}

		// Lamps under the roof: a ring of round fittings, four of them with a real light, so the house is lit at night
		// (the day side gets the sky's light besides)
		Kit fittings = new Kit();
		for (int k = 0; k < 8; k++)
		{
			Vector3 d = Dir(k * 45 + 22.5f);
			Vector3 at = floor + d * 6.5f + up * (h - 0.04f);
			fittings.Frustum(at, at + up * 0.04f, 0.35f, 0.35f, 12, north);
			if (k % 2 == 0)
			{
				Lamp($"{name} Station Light", transform, at - up * 0.25f, 18, 1.6f);
			}
		}

		Part($"{name} Station Lamps", fittings, _light, false);
		Part($"{name} Station", white, _white, false);
		Part($"{name} Station Glass", glass, _clear, false);
		Part($"{name} Station Screens", screens, _clear, false);
		Solid($"{name} Station Walls", solid);

		// Each car's platform door (a glass leaf sliding along the screen, outside it) and its call panel beside it
		for (int i = 0; i < 2; i++)
		{
			float s = i == 0 ? 1f : -1f;
			string label = i == 0 ? "East" : "West";
			Quaternion facing = Quaternion.LookRotation(east * s, up);
			GameObject go = new GameObject($"{name} Platform Door {label}") { layer = gameObject.layer };
			go.transform.SetParent(transform, false);
			go.transform.localPosition = floor + east * s * ex + up * ElevatorCar.DoorHeight / 2;
			go.transform.localRotation = facing;
			BoxCollider box = go.AddComponent<BoxCollider>();
			box.size = new Vector3(doorHalf * 2, ElevatorCar.DoorHeight, 0.1f);

			GameObject leaf = new GameObject($"{name} Platform Door Leaf {label}") { layer = gameObject.layer };
			leaf.transform.SetParent(transform, false);
			Kit leafGlass = new Kit();
			Kit leafFrame = new Kit();
			Vector3 leafCentre = floor + east * s * (ex + 0.14f) + up * (ElevatorCar.DoorHeight / 2);
			// The glass fills the opening its frame leaves, from stile to stile and up to the top bar's underside, and the
			// top bar runs between the stiles: run on into the stiles, its foot lay in theirs
			leafGlass.Box(leafCentre - up * 0.04f, north * (doorHalf - 0.06f), up * (ElevatorCar.DoorHeight / 2 - 0.04f), east * 0.02f);
			foreach (float t in new[] { 1f, -1f })
			{
				leafFrame.Box(leafCentre + north * t * (doorHalf - 0.03f), north * 0.03f, up * ElevatorCar.DoorHeight / 2, east * 0.03f);
			}
			leafFrame.Box(leafCentre + up * (ElevatorCar.DoorHeight / 2 - 0.04f), north * (doorHalf - 0.06f), up * 0.04f, east * 0.03f);
			Part("Glass", leafGlass, _clear, false, leaf.transform);
			Part("Frame", leafFrame, _white, false, leaf.transform);
			_platformDoors[stop, i] = new PlatformDoor(box, leaf.transform, north * doorHalf * 2);

			// The call panel: a white post with a lit screen facing out into the house, and its zone in front of it
			Kit post = new Kit();
			Kit screen = new Kit();
			Vector3 postFoot = floor + east * s * (ex + 0.6f) + north * 1.9f;
			post.Box(postFoot + up * 0.65f, east * 0.12f, up * 0.65f, north * 0.15f);
			screen.Box(postFoot + east * s * 0.13f + up * 1.1f, east * 0.01f, up * 0.14f, north * 0.11f);
			Part($"{name} Call Post {label}", post, _white, false);
			Part($"{name} Call Screen {label}", screen, _accent, false);
			GameObject zone = new GameObject($"{name} Call Panel {label}") { layer = gameObject.layer };
			zone.transform.SetParent(transform, false);
			zone.transform.localPosition = postFoot + east * s * 0.8f + up * 1;
			zone.transform.localRotation = facing;
			BoxCollider trigger = zone.AddComponent<BoxCollider>();
			trigger.isTrigger = true;
			trigger.size = new Vector3(1.2f, 2, 1.4f);
			ElevatorPanel panel = zone.AddComponent<ElevatorPanel>();
			panel.stop = stop;
			_callPanels[stop, i] = panel;
		}
	}

	// ---- the cars

	private void BuildCars(float mu, PlanetRotation rotation)
	{
		Vector3 up = _radial;
		Vector3 east = Vector3.Cross(Vector3.up, up).normalized;
		float bottom = StopFloor(0) + ElevatorCar.Lift;
		float w2 = rotation.AngularSpeed * rotation.AngularSpeed;
		ElevatorProfile profile = new ElevatorProfile(StopFloor(1) - StopFloor(0), s => mu / ((bottom + s) * (bottom + s)) - w2 * (bottom + s),
			carAcceleration, carCruise, carComfort);
		EndlessManager endless = FindAnyObjectByType<EndlessManager>();
		for (int i = 0; i < 2; i++)
		{
			ElevatorCar car = BuildCar(i == 0 ? "Elevator Car East" : "Elevator Car West");
			car.Setup(_body, rotation, i == 0 ? 1 : -1, up, east, bottom, profile, i == 0 ? 0 : 1,
				new[] { _platformDoors[0, i], _platformDoors[1, i] });
			_callPanels[0, i].car = car;
			_callPanels[1, i].car = car;
			_cars.Add(car);
			if (endless)
			{
				endless.AddPhysicsObject(car.transform);
			}
		}
	}

	/// A car: a white frame round glass walls, roof and a glass floor panel, two seats facing out from the ribbon, the
	/// ride panel between them on the ribbon side, and a sliding glass door in the outward face. Built in the car's
	/// own space: floor centre at the origin, up the ribbon along y, out from the ribbon along z.
	private ElevatorCar BuildCar(string name)
	{
		const float w = ElevatorCar.Width / 2;
		const float d = ElevatorCar.Depth / 2;
		const float h = ElevatorCar.Height;
		const float door = ElevatorCar.Door / 2;
		const float doorHeight = ElevatorCar.DoorHeight;
		GameObject go = new GameObject(name) { layer = gameObject.layer };
		Rigidbody rb = go.AddComponent<Rigidbody>();
		rb.isKinematic = true;
		rb.useGravity = false;
		rb.interpolation = RigidbodyInterpolation.Interpolate;
		rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

		Kit frame = new Kit();
		Kit glass = new Kit();
		Kit seats = new Kit();
		Kit dark = new Kit();
		Kit lamp = new Kit();
		Kit screen = new Kit();
		void B(Kit kit, Vector3 c, Vector3 halfSize) => kit.Box(c, Vector3.right * halfSize.x, Vector3.up * halfSize.y, Vector3.forward * halfSize.z);

		// Floor: white, with a glass panel near the outward face to look down through
		B(frame, new Vector3(0, -0.15f, -0.8f), new Vector3(w, 0.15f, 1.2f));
		B(frame, new Vector3(0, -0.15f, 1.85f), new Vector3(w, 0.15f, 0.15f));
		foreach (float s in new[] { 1f, -1f })
		{
			B(frame, new Vector3(s * (w - 0.15f), -0.15f, 1.05f), new Vector3(0.15f, 0.15f, 0.65f));
		}
		B(glass, new Vector3(0, -0.15f, 1.05f), new Vector3(w - 0.3f, 0.15f, 0.65f));

		// Roof: a white rim round a glass panel
		foreach (float s in new[] { 1f, -1f })
		{
			B(frame, new Vector3(0, h + 0.15f, s * (d - 0.2f)), new Vector3(w, 0.15f, 0.2f));
			B(frame, new Vector3(s * (w - 0.2f), h + 0.15f, 0), new Vector3(0.2f, 0.15f, d - 0.4f));
		}

		B(glass, new Vector3(0, h + 0.15f, 0), new Vector3(w - 0.4f, 0.15f, d - 0.4f));

		// Corner posts, sills and head rails, glass side walls, and the outward face's glass either side of the door
		// The outward face's panes start inside the door's jambs (at their middle): started at the jambs' door-side
		// faces, each pane's end lay in that face and fought with it
		const float paneFrom = door + 0.05f;
		float pane = (w - 0.15f - paneFrom) / 2;
		foreach (float sx in new[] { 1f, -1f })
		{
			foreach (float sz in new[] { 1f, -1f })
			{
				B(frame, new Vector3(sx * (w - 0.075f), h / 2, sz * (d - 0.075f)), new Vector3(0.075f, h / 2, 0.075f));
			}
			B(frame, new Vector3(sx * (w - 0.05f), 0.05f, 0), new Vector3(0.05f, 0.05f, d));
			B(frame, new Vector3(sx * (w - 0.05f), h - 0.05f, 0), new Vector3(0.05f, 0.05f, d));
			B(glass, new Vector3(sx * (w - 0.05f), h / 2, 0), new Vector3(0.02f, h / 2 - 0.1f, d - 0.15f));
			B(glass, new Vector3(sx * (paneFrom + pane), h / 2, d - 0.05f), new Vector3(pane, h / 2 - 0.1f, 0.02f));
			B(frame, new Vector3(sx * (door + 0.05f), h / 2, d - 0.05f), new Vector3(0.05f, h / 2, 0.06f));   // door jambs
		}

		B(frame, new Vector3(0, 0.05f, d - 0.05f), new Vector3(w, 0.05f, 0.05f));
		B(frame, new Vector3(0, h - 0.05f, d - 0.05f), new Vector3(w, 0.05f, 0.05f));
		B(glass, new Vector3(0, (doorHeight + h - 0.1f) / 2, d - 0.05f), new Vector3(door, (h - 0.1f - doorHeight) / 2, 0.02f));   // over the door
		// The ribbon side: white to waist height (the panel's wall), glass above
		B(frame, new Vector3(0, 0.5f, -(d - 0.05f)), new Vector3(w, 0.5f, 0.05f));
		B(frame, new Vector3(0, h - 0.05f, -(d - 0.05f)), new Vector3(w, 0.05f, 0.05f));
		B(glass, new Vector3(0, (1 + h - 0.1f) / 2, -(d - 0.05f)), new Vector3(w - 0.15f, (h - 0.1f - 1) / 2, 0.02f));

		// Lamps along the roof's rim, each strip with a real light under it (so a car rising through the night is lit)
		foreach (float s in new[] { 1f, -1f })
		{
			B(lamp, new Vector3(0, h - 0.02f, s * (d - 0.35f)), new Vector3(w - 0.6f, 0.02f, 0.05f));
			Lamp("Car Light", go.transform, new Vector3(0, h - 0.3f, s * (d - 0.5f)), 8, 1.2f);
		}

		// The ride panel: a white console on the ribbon side with a lit screen
		B(frame, new Vector3(0, 0.55f, -(d - 0.25f)), new Vector3(0.4f, 0.55f, 0.15f));
		B(screen, new Vector3(0, 0.95f, -(d - 0.41f)), new Vector3(0.3f, 0.15f, 0.01f));

		// The seats, facing out through the glass
		float[] seatX = new[] { -1.7f, 1.7f };
		foreach (float sx in seatX)
		{
			B(seats, new Vector3(sx, 0.5f, -1.15f), new Vector3(0.32f, 0.06f, 0.3f));
			B(seats, new Vector3(sx, 0.95f, -1.47f), new Vector3(0.32f, 0.4f, 0.05f));
			B(dark, new Vector3(sx, 0.22f, -1.15f), new Vector3(0.1f, 0.22f, 0.1f));
		}

		Part("Frame", frame, _white, false, go.transform);
		Part("Glass", glass, _clear, false, go.transform);
		Part("Seats", seats, _seat, false, go.transform);
		Part("Pedestals", dark, _dark, false, go.transform);
		Part("Lamps", lamp, _light, false, go.transform);
		Part("Screen", screen, _accent, false, go.transform);

		// The sliding door: a glass leaf just outside the outward face, sliding along it
		GameObject leaf = new GameObject("Door") { layer = gameObject.layer };
		leaf.transform.SetParent(go.transform, false);
		Kit leafGlass = new Kit();
		Kit leafFrame = new Kit();
		// As the platform doors' leaves: the glass ends inside the stiles and the top bar, the top bar between the stiles
		B(leafGlass, new Vector3(0, doorHeight / 2 - 0.02f, d + 0.03f), new Vector3(door - 0.03f, doorHeight / 2 - 0.02f, 0.02f));
		foreach (float s in new[] { 1f, -1f })
		{
			B(leafFrame, new Vector3(s * (door - 0.03f), doorHeight / 2, d + 0.03f), new Vector3(0.03f, doorHeight / 2, 0.03f));
		}
		B(leafFrame, new Vector3(0, doorHeight - 0.04f, d + 0.03f), new Vector3(door - 0.06f, 0.04f, 0.03f));
		Part("Glass", leafGlass, _clear, false, leaf.transform);
		Part("Frame", leafFrame, _white, false, leaf.transform);

		// Colliders: floor, roof and walls, the doorway left open; the door's own, switched on while it's shut
		void Wall(Vector3 centre, Vector3 size)
		{
			BoxCollider box = go.AddComponent<BoxCollider>();
			box.center = centre;
			box.size = size;
		}

		Wall(new Vector3(0, -0.15f, 0), new Vector3(2 * w, 0.3f, 2 * d));
		Wall(new Vector3(0, h + 0.15f, 0), new Vector3(2 * w, 0.3f, 2 * d));
		foreach (float s in new[] { 1f, -1f })
		{
			Wall(new Vector3(s * (w - 0.05f), h / 2, 0), new Vector3(0.1f, h, 2 * d));
		}
		Wall(new Vector3(0, h / 2, -(d - 0.05f)), new Vector3(2 * w, h, 0.1f));
		float piece = w - door;
		foreach (float s in new[] { 1f, -1f })
		{
			Wall(new Vector3(s * (door + piece / 2), h / 2, d - 0.05f), new Vector3(piece, h, 0.1f));
		}
		Wall(new Vector3(0, (doorHeight + h) / 2, d - 0.05f), new Vector3(2 * door, h - doorHeight, 0.1f));
		BoxCollider shut = go.AddComponent<BoxCollider>();
		shut.center = new Vector3(0, doorHeight / 2, d - 0.05f);
		shut.size = new Vector3(2 * door, doorHeight, 0.1f);

		ElevatorCar car = go.AddComponent<ElevatorCar>();
		car.Body = rb;
		car.SetDoor(shut, leaf.transform);

		// The ride panel's zone, in front of the console
		ElevatorPanel panel = Zone(go.transform, "Ride Panel", new Vector3(0, 1, -1.2f), new Vector3(1.2f, 2, 1.2f)).AddComponent<ElevatorPanel>();
		panel.car = car;
		panel.stop = -1;
		car.Panel = panel;

		// The seats' zones, and each seat's eye point (where the seated camera goes, facing out)
		for (int k = 0; k < seatX.Length; k++)
		{
			Transform eye = new GameObject("Eye").transform;
			eye.SetParent(go.transform, false);
			eye.localPosition = new Vector3(seatX[k], 1.25f, -1.1f);
			ElevatorSeat seat = Zone(go.transform, $"Seat {k + 1}", new Vector3(seatX[k], 1, -0.9f), new Vector3(1.1f, 2, 1.4f)).AddComponent<ElevatorSeat>();
			seat.car = car;
			seat.eye = eye;
			seat.standLocal = new Vector3(seatX[k], 1.05f, -0.4f);
			car.AddSeat(seat);
		}

		return car;
	}

	private GameObject Zone(Transform parent, string name, Vector3 centre, Vector3 size)
	{
		GameObject zone = new GameObject(name) { layer = gameObject.layer };
		zone.transform.SetParent(parent, false);
		zone.transform.localPosition = centre;
		BoxCollider box = zone.AddComponent<BoxCollider>();
		box.isTrigger = true;
		box.size = size;
		return zone;
	}
}
