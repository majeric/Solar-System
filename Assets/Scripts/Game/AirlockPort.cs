using System.Collections.Generic;
using UnityEngine;

/// An airlock port on a station: a round opening in the station's wall with a telescoping collar in it. A pilot brings
/// the ship's tail to it, in the docking view (V; see ShipDocking) with the gentle docking thrusters, and once the
/// ship's iris door is roughly on the collar's line (within a few metres and ten degrees), closing slowly, with the
/// thrusters off, the port captures it: the ship is anchored in the station's turning frame (kinematic, carried round
/// like a parked ship; Ship.Anchor) and the collar slides out while the ship's hold is eased along a straight path,
/// turning square, over a few seconds, until the iris is seated on the collar's line and the latch ring closes on the
/// ring round the iris. Nothing is teleported and no force fights the physics: the ship is simply moved, smoothly, in
/// the station's frame. The lamp on the collar's end is red while nobody is docking, amber while a ship lines up and
/// while the collar draws it in, and green once it has hold. Latched, the collar's end cap is off, so with the iris
/// open the astronaut walks from the cabin through the collar into the station, and the cabin's open door looks onto
/// the station's air, not the vacuum outside. K (or thrust, or the autopilot) lets go: the collar retracts and its cap
/// closes, and K also pushes the ship gently clear. The port won't take the ship again until it has been out of the
/// capture window (or the pilot has left and come back to the docking view), so a released ship isn't caught at once.
///
/// Reusable: the station builds the wall and its round hole (OpeningRadius), places this component's GameObject at the
/// opening's centre (z out along the collar, y the station's up) and calls Setup with the station's turning frame and
/// the same pose in that frame's own space, which is what the physics uses (the drawn transform can trail it by a
/// step). Everything here is measured in the frame, from rigidbody positions; nothing caches a world position.
///
/// Also a pressurised volume: the collar (and, latched, the short gap to the ship's door), plus any rooms the station
/// adds with AddInteriorBox/AddInteriorCylinder, read as station air (see Surroundings.Outside).
public class AirlockPort : MonoBehaviour, IPressurisedVolume
{
	private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

	public enum State { Idle, Capturing, Latched, Retracting }

	// ---- the collar's shape, in the port's own space: origin at the centre of the wall's opening, z out, y up
	/// The inside of the collar's tube, and its outside
	public const float CollarRadius = 1.5f;
	public const float CollarOuter = 1.58f;
	/// The hole in the station's wall the collar slides through (the station makes it)
	public const float OpeningRadius = 1.64f;
	/// How many sides the flange lining that hole has (its corners at OpeningRadius, the first to the side), so the
	/// station can cut its wall to the same outline
	public const int FlangeSides = 20;
	/// The collar's floor, below its line (the ship's iris is 1.3 m in radius, its threshold 1.15 m below its centre)
	public const float FloorBelowAxis = 1.03f;
	/// Where the collar's end sits retracted, out from the wall, and how long the sliding section is
	public const float RetractedEnd = 0.3f;
	public const float SectionLength = 2.6f;
	/// The furthest the section slides out (it keeps a little of itself in the wall's opening)
	public const float MaxExtension = 2.2f;
	// The latch ring's shroud round the ship's iris ring (1.96 m in radius), and the floor's tongue reaching over the
	// ship's plank rails to its porch
	private const float ShroudRadius = 2.06f;
	private const float ShroudLength = 0.5f;
	private const float TongueLength = 0.25f;

	public string portName = "Airlock";

	[Header("Capture window")]
	[Tooltip("How far from the port a ship can be docking with it (m, iris to opening)")]
	public float range = 80;
	[Tooltip("How far off the collar's line the iris's centre may be for the port to capture the ship (m)")]
	public float lateralTolerance = 1.5f;
	[Tooltip("How far out of line (and rolled) the ship may be for the port to capture it (degrees)")]
	public float angleTolerance = 10;
	[Tooltip("The fastest the ship may be closing on the port to be captured (m/s)")]
	public float closingTolerance = 0.5f;
	[Tooltip("The fastest the ship may be drifting across the port's line to be captured (m/s)")]
	public float driftTolerance = 0.3f;
	[Tooltip("The widest gap the port captures across (m, between the collar's retracted end and the ship's latch plane)")]
	public float reach = 4;

	[Header("Drawing in")]
	[Tooltip("How long drawing a captured ship in takes: this, plus a second for every metre it has to move (s)")]
	public float captureTime = 3;
	[Tooltip("The longest drawing in takes (s)")]
	public float captureTimeMax = 8;
	public float retractTime = 2;
	[Tooltip("How fast K sends a released ship out from the port (m/s, against the station)")]
	public float releasePush = 0.3f;

	[Header("Lamp")]
	public Color idleColour = new(1f, 0.12f, 0.08f);
	public Color busyColour = new(1f, 0.6f, 0.1f);
	public Color dockedColour = new(0.15f, 1f, 0.3f);
	public float lampIntensity = 1.5f;
	public float lampRange = 7;

	/// All the ports in the scene
	public static readonly List<AirlockPort> All = new();

	private IRotatingFrame _frame;
	private Vector3 _localPos;         // the port's pose in the frame's own space
	private Quaternion _localRot;
	private State _state;
	private float _extension;          // how far the collar's section is out, m
	private float _target;             // how far it goes out for the ship it is latching
	private float _t, _pullTime;       // how far into drawing the ship in, and how long that takes
	private Ship _ship;                // the ship it has hold of (Capturing, Latched)
	private Vector3 _fromPos, _toPos;  // the ship's hold in the frame, drawn from where it was to square on the port
	private Quaternion _fromRot, _toRot;
	private bool _shipLiningUp;
	// Set once a released ship has been seen clear of the capture window (or nobody is lining up), so a ship just let
	// go isn't caught again on the spot
	private bool _armed = true;

	private Transform _section;
	private GameObject _cap;
	private Light _light;
	private Material _lamp;
	private Color _shownColour = Color.clear;

	private readonly List<(Vector3 centre, Quaternion rotation, Vector3 half)> _boxes = new();
	private readonly List<(Vector3 foot, Vector3 up, float radius, float height)> _cylinders = new();

	/// What a ship lining up with the port sees: where its iris is against the collar's line, in the port's frame
	public struct Readout
	{
		public bool valid;
		/// The ship is on the port's outer side, its tail towards the port
		public bool facing;
		/// From the iris's centre to the opening, straight (m)
		public float distance;
		/// Along the collar's line, from its retracted end to where the ship's latch plane is (m); what the collar
		/// has to reach across
		public float gap;
		/// The iris's centre off the collar's line, as the docking camera sees it (looking aft at the port): x to the
		/// view's right, y up (m)
		public Vector2 offset;
		/// Closing on the port along its line (m/s; negative moving away), and sideways, as the camera sees it
		public float closing;
		public Vector2 drift;
		/// Degrees between the ship's line and the collar's, and the roll about it (signed)
		public float angle;
		public float roll;
	}

	public State Now => _state;
	public bool Latched => _state == State.Latched;
	public IRotatingFrame Frame => _frame;
	public float Extension => _extension;
	/// How far drawing the ship in has got, 0 to 1 (Capturing)
	public float Progress => _state == State.Capturing ? Mathf.Clamp01(_t / Mathf.Max(0.01f, _pullTime)) : _state == State.Latched ? 1 : 0;
	/// Whether the port will capture the ship it is lining up (false just after letting it go)
	public bool Armed => _armed;

	/// The port a ship is docked at (latched), if any
	public static AirlockPort DockedAt(Ship ship)
	{
		foreach (AirlockPort port in All)
		{
			if (port && port._ship == ship && port._state == State.Latched)
			{
				return port;
			}
		}

		return null;
	}

	/// The port that has hold of a ship (drawing it in or latched), if any
	public static AirlockPort Holding(Ship ship)
	{
		foreach (AirlockPort port in All)
		{
			if (port && port._ship == ship && (port._state == State.Capturing || port._state == State.Latched))
			{
				return port;
			}
		}

		return null;
	}

	/// The nearest port a ship is in range of, on its outer side, and the ship's reading against it
	public static AirlockPort Nearest(Ship ship, out Readout reading)
	{
		AirlockPort best = null;
		reading = default;
		foreach (AirlockPort port in All)
		{
			if (!port || !port.isActiveAndEnabled || !port.Measure(ship, out Readout r) || !r.facing || r.distance > port.range)
			{
				continue;
			}
			if (best && r.distance >= reading.distance)
			{
				continue;
			}
			best = port;
			reading = r;
		}

		return best;
	}

	/// Sets the port up: the station's turning frame and the port's pose in that frame's own space (the opening's
	/// centre, z out, y up), and builds the collar with the station's materials
	public void Setup(IRotatingFrame frame, Vector3 localPosition, Quaternion localRotation, Material white, Material glass, Material dark)
	{
		_frame = frame;
		_localPos = localPosition;
		_localRot = localRotation;
		Build(white, glass, dark);
		ShowState();
		PressurisedVolumes.Add(this);
	}

	/// The collar alone, out by an extension and open as when it holds a ship, with no station behind it: for tools
	/// that look at it in edit mode (the Door Check)
	public void BuildPreview(float extension)
	{
		Build(null, null, null);
		_section.localPosition = new Vector3(0, 0, extension);
		_cap.SetActive(false);
	}

	/// A room of the station that shares the port's air (frame-local; the station's own space)
	public void AddInteriorBox(Vector3 centre, Quaternion rotation, Vector3 halfSize) => _boxes.Add((centre, rotation, halfSize));

	public void AddInteriorCylinder(Vector3 foot, Vector3 up, float radius, float height) => _cylinders.Add((foot, up.normalized, radius, height));

	private void OnEnable()
	{
		if (!All.Contains(this))
		{
			All.Add(this);
		}
		if (_frame != null)
		{
			PressurisedVolumes.Add(this);
		}
	}

	private void OnDisable()
	{
		All.Remove(this);
		PressurisedVolumes.Remove(this);
	}

	// ---- where things are, in the physics pose

	/// The port's opening and orientation now, in the world
	public Vector3 Position => _frame.ToWorld(_localPos);
	public Quaternion Rotation => _frame.PhysicsRotation * _localRot;

	/// A point in the port's own space, in the world
	public Vector3 ToWorld(Vector3 portLocal) => Position + Rotation * portLocal;

	/// The collar's end as drawn (for the HUD, which draws over the rendered view)
	public Vector3 RenderedEnd => transform.TransformPoint(new Vector3(0, 0, RetractedEnd + _extension));

	/// Where a ship must be to sit square on the port with its latch plane gap metres out from the collar's
	/// retracted end: its rigidbody position and rotation in the world
	public bool TryGetShipPose(Ship ship, float gap, out Vector3 position, out Quaternion rotation)
	{
		position = Vector3.zero;
		rotation = Quaternion.identity;
		if (_frame == null || !ship || !ship.TryGetDoorLocal(out Vector3 door))
		{
			return false;
		}
		IdealPose(gap, ship, door, out Vector3 local, out Quaternion localRot);
		position = _frame.ToWorld(local);
		rotation = _frame.PhysicsRotation * localRot;
		return true;
	}

	/// The ship's pose in the frame's own space for a gap: facing out along the collar (its tail, and its iris door, to
	/// the port), upright to the station, the iris's centre on the collar's line, raised or lowered so the floor at its
	/// door meets the collar's, its latch plane the ship's own distance aft of its door
	private void IdealPose(float gap, Ship ship, Vector3 doorLocal, out Vector3 localPos, out Quaternion localRot)
	{
		localRot = _localRot;
		Vector3 door = _localPos + _localRot * DoorOnLine(ship, RetractedEnd + gap);
		localPos = door - localRot * doorLocal;
	}

	/// Where a ship's door centre sits in the port's space when its latch plane is at z: as far again out as the ship's
	/// latch offset, and as high over the collar's line as its floor is further below its door than the collar's floor
	/// below the line. The shuttles have no porch (their hull ends 0.17 m aft of the door) and their floors are lower
	/// under their doors: met as the crew's ship is, 1.05 m out and on the line, they left a gap in the floor between
	/// collar and threshold (Majeric, 2026-12-01: "both solarpunk shuttles leaves a gap with the airlock that allows the
	/// player to fall through")
	private static Vector3 DoorOnLine(Ship ship, float z) => new Vector3(0, ship.doorFloorBelow - FloorBelowAxis, z + ship.dockLatchOffset);

	/// The ship's iris against the port, all in the port's turning frame
	public bool Measure(Ship ship, out Readout r)
	{
		r = default;
		if (_frame == null || !ship || !ship.Rigidbody || !ship.TryGetDoorLocal(out Vector3 doorLocal))
		{
			return false;
		}
		Rigidbody rb = ship.Rigidbody;
		Vector3 portPos = Position;
		Quaternion portRot = Rotation;
		Vector3 out_ = portRot * Vector3.forward;
		Vector3 up = portRot * Vector3.up;
		Vector3 door = rb.position + rb.rotation * doorLocal;
		Vector3 local = Quaternion.Inverse(portRot) * (door - portPos);
		Vector3 shipForward = rb.rotation * Vector3.forward;
		Vector3 shipUp = rb.rotation * Vector3.up;
		Vector3 relative = Quaternion.Inverse(portRot) * (ship.VelocityAt(door) - _frame.VelocityAt(door));

		r.valid = true;
		r.distance = local.magnitude;
		r.facing = local.z > 0 && Vector3.Dot(shipForward, out_) > 0.5f;
		Vector3 onLine = DoorOnLine(ship, RetractedEnd);
		r.gap = local.z - onLine.z;
		// The docking camera looks aft, at the port: along the port's -z, so its right is the port's -x
		r.offset = new Vector2(-local.x, local.y - onLine.y);
		r.closing = -relative.z;
		r.drift = new Vector2(-relative.x, relative.y);
		r.angle = Vector3.Angle(shipForward, out_);
		r.roll = Vector3.SignedAngle(up, Vector3.ProjectOnPlane(shipUp, out_), out_);
		return true;
	}

	/// Whether a reading is inside the capture window: close enough, roughly in line and slow enough for the port to
	/// take the ship and draw it in
	public bool Aligned(in Readout r)
	{
		return r.valid && r.facing && r.gap >= -0.05f && r.gap <= reach
		       && r.offset.magnitude <= lateralTolerance && r.angle <= angleTolerance && Mathf.Abs(r.roll) <= angleTolerance
		       && Mathf.Abs(r.closing) <= closingTolerance && r.drift.magnitude <= driftTolerance;
	}

	// ---- docking

	private void FixedUpdate()
	{
		if (_frame == null)
		{
			return;
		}
		float dt = Time.fixedDeltaTime;
		switch (_state)
		{
			case State.Idle:
			{
				Ship ship = ShipDocking.Instance ? ShipDocking.Instance.Ship : null;
				_shipLiningUp = ship && ShipDocking.Instance.Armed == this;
				Readout r = default(Readout);
				bool measured = _shipLiningUp && Measure(ship, out r);
				// Just let go: wait for the ship to leave the window, or the pilot to come back to the docking view
				if (!_armed && (!_shipLiningUp || !measured || r.gap > reach || r.offset.magnitude > lateralTolerance))
				{
					_armed = true;
				}
				// Only a ship coasting in is taken: thrust would pull the ship straight out of the hold
				if (_armed && measured && !ship.HasThrustInput && Aligned(r))
				{
					Capture(ship, r);
				}
				break;
			}

			case State.Capturing:
				if (!StillHeld())
				{
					Retract();
					break;
				}

				// The hold and the collar move together, eased in and out (SmoothStep), so the ship starts and stops
				// gently: the astronaut inside feels a slow shove, nothing more
				_t += dt;
				float f = Mathf.SmoothStep(0, 1, Mathf.Clamp01(_t / Mathf.Max(0.01f, _pullTime)));
				_extension = _target * f;
				_ship.SetAnchorPose(Vector3.Lerp(_fromPos, _toPos, f), Quaternion.Slerp(_fromRot, _toRot, f));
				if (_t >= _pullTime)
				{
					_extension = _target;
					_ship.SetAnchorPose(_toPos, _toRot);
					_state = State.Latched;
					GameSounds.Notice();
				}

				break;
			case State.Latched:
				if (!StillHeld())
				{
					Retract();
				}
				break;
			case State.Retracting:
				_extension = Mathf.MoveTowards(_extension, 0, dt * MaxExtension / Mathf.Max(0.01f, retractTime));
				if (_extension <= 0)
				{
					_state = State.Idle;
				}
				break;
		}

		if (_section)
		{
			_section.localPosition = new Vector3(0, 0, _extension);
		}
		ShowState();
	}

	/// The anchored ship is still anchored here (thrust, the autopilot or a teleport let go of it)
	private bool StillHeld() => _ship && _ship.IsAnchored && _ship.ParkedOn == _frame;

	/// Takes hold of the ship where it is and starts drawing it in: the collar goes out as far as the ship's latch
	/// plane (or as far as it can, the ship coming the rest of the way), and the ship's hold slides and turns from
	/// where it was captured to square on the port
	private void Capture(Ship ship, Readout r)
	{
		if (!ship.TryGetDoorLocal(out Vector3 door))
		{
			return;
		}
		Rigidbody rb = ship.Rigidbody;
		ship.Anchor(_frame);
		_ship = ship;
		_fromPos = _frame.ToLocal(rb.position);
		_fromRot = Quaternion.Inverse(_frame.PhysicsRotation) * rb.rotation;
		_target = Mathf.Clamp(r.gap, 0.02f, MaxExtension);
		IdealPose(_target, ship, door, out _toPos, out _toRot);
		_pullTime = Mathf.Min(captureTimeMax, captureTime + (_toPos - _fromPos).magnitude);
		_t = 0;
		_state = State.Capturing;
		GameSounds.Notice();
	}

	/// Lets go of the ship (K in the cockpit): the collar retracts, and the ship is free, sent gently out from the
	/// port. Not taken again until it has been clear of the capture window
	public void Undock()
	{
		if (_state != State.Capturing && _state != State.Latched)
		{
			return;
		}
		Ship ship = _ship;
		Retract();
		if (!ship)
		{
			return;
		}
		ship.Release();
		if (ship.Rigidbody && !ship.Rigidbody.isKinematic)
		{
			ship.Rigidbody.linearVelocity += Rotation * Vector3.forward * releasePush;
		}
		_armed = false;
	}

	private void Retract()
	{
		_ship = null;
		_state = State.Retracting;
	}

	/// The lamp's colour and light, and the end cap (shut unless the collar has hold of a ship)
	private void ShowState()
	{
		Color colour = _state == State.Latched ? dockedColour : _state == State.Idle && (!_shipLiningUp || !_armed) ? idleColour : busyColour;
		if (_cap)
		{
			_cap.SetActive(_state != State.Latched);
		}
		if (colour == _shownColour)
		{
			return;
		}
		_shownColour = colour;
		if (_lamp)
		{
			_lamp.SetColor(EmissionColorId, colour * 2.5f);
		}
		if (_light)
		{
			_light.color = colour;
		}
	}

	// ---- the pressurised volume

	public bool Contains(Vector3 point)
	{
		if (_frame == null)
		{
			return false;
		}
		Vector3 local = _frame.ToLocal(point);

		// The collar: from just inside the wall to its end, and on to the ship's door when it has hold of one
		Vector3 p = Quaternion.Inverse(_localRot) * (local - _localPos);
		float end = RetractedEnd + _extension + (_state == State.Latched && _ship ? _ship.dockLatchOffset + 0.3f : 0);
		if (p.z > -0.3f && p.z < end && p.x * p.x + p.y * p.y < CollarRadius * CollarRadius)
		{
			return true;
		}

		foreach ((Vector3 centre, Quaternion rotation, Vector3 half) in _boxes)
		{
			Vector3 q = Quaternion.Inverse(rotation) * (local - centre);
			if (Mathf.Abs(q.x) < half.x && Mathf.Abs(q.y) < half.y && Mathf.Abs(q.z) < half.z)
			{
				return true;
			}
		}

		foreach ((Vector3 foot, Vector3 up, float radius, float height) in _cylinders)
		{
			Vector3 d = local - foot;
			float h = Vector3.Dot(d, up);
			if (h > 0 && h < height && (d - up * h).sqrMagnitude < radius * radius)
			{
				return true;
			}
		}

		return false;
	}

	/// The air at a point in or by the port (the ship's open door, docked)
	public Surroundings.Conditions AirAt(Vector3 point) => Surroundings.StationAir(point);

	// ---- building: white frame, blue glass, low-poly, in the port's own space

	private void Build(Material white, Material glass, Material dark)
	{
		Shader shader = Shader.Find("Universal Render Pipeline/Lit");
		_lamp = new Material(shader) { color = new Color(0.9f, 0.9f, 0.9f) };
		_lamp.EnableKeyword("_EMISSION");
		_lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

		const int sides = FlangeSides;
		Vector3 right = Vector3.right;

		// The fixed flange round the wall's opening
		SpaceElevator.Kit flange = new SpaceElevator.Kit();
		flange.Ring(new Vector3(0, 0, 0.15f), right, Vector3.up, OpeningRadius, 1.95f, sides, Vector3.forward);
		flange.Frustum(Vector3.zero, new Vector3(0, 0, 0.15f), 1.95f, 1.95f, sides, right, false);
		Tube(flange, new Vector3(0, 0, -0.15f), new Vector3(0, 0, 0.15f), OpeningRadius, sides, true);
		Part("Airlock Flange", flange, white, transform);

		// The sliding section, drawn in its own space (its end at z = RetractedEnd when it's in)
		_section = new GameObject("Collar").transform;
		_section.gameObject.layer = gameObject.layer;
		_section.SetParent(transform, false);
		float back = RetractedEnd - SectionLength;
		SpaceElevator.Kit frame = new SpaceElevator.Kit();
		SpaceElevator.Kit panes = new SpaceElevator.Kit();
		SpaceElevator.Kit floor = new SpaceElevator.Kit();
		// Outside: white bands at each end, blue glass between; inside: white
		frame.Frustum(new Vector3(0, 0, back), new Vector3(0, 0, back + 0.4f), CollarOuter, CollarOuter, sides, right, false);
		frame.Frustum(new Vector3(0, 0, RetractedEnd - 0.4f), new Vector3(0, 0, RetractedEnd), CollarOuter, CollarOuter, sides, right, false);
		panes.Frustum(new Vector3(0, 0, back + 0.4f), new Vector3(0, 0, RetractedEnd - 0.4f), CollarOuter - 0.01f, CollarOuter - 0.01f, sides, right, false);
		Tube(frame, new Vector3(0, 0, back), new Vector3(0, 0, RetractedEnd), CollarRadius, sides, true);
		frame.Ring(new Vector3(0, 0, back), right, Vector3.up, CollarRadius, CollarOuter, sides, Vector3.back);
		// The latch: a ring on the end, and a shroud reaching forward round the ship's iris ring (open at the bottom,
		// where the ship's plank rails come down)
		frame.Ring(new Vector3(0, 0, RetractedEnd), right, Vector3.up, CollarRadius, ShroudRadius + 0.06f, sides, Vector3.forward);
		for (int k = 0; k < sides; k++)
		{
			float a0 = 360f * k / sides;
			float a1 = 360f * (k + 1) / sides;
			if (a1 > 238 && a0 < 302)
			{
				continue;
			}
			Vector3 d0 = new Vector3(Mathf.Cos(a0 * Mathf.Deg2Rad), Mathf.Sin(a0 * Mathf.Deg2Rad), 0);
			Vector3 d1 = new Vector3(Mathf.Cos(a1 * Mathf.Deg2Rad), Mathf.Sin(a1 * Mathf.Deg2Rad), 0);
			Vector3 z0 = new Vector3(0, 0, RetractedEnd);
			Vector3 z1 = new Vector3(0, 0, RetractedEnd + ShroudLength);
			frame.Quad(z0 + d0 * (ShroudRadius + 0.06f), z1 + d0 * (ShroudRadius + 0.06f), z1 + d1 * (ShroudRadius + 0.06f), z0 + d1 * (ShroudRadius + 0.06f), d0 + d1);
			frame.Quad(z0 + d0 * ShroudRadius, z1 + d0 * ShroudRadius, z1 + d1 * ShroudRadius, z0 + d1 * ShroudRadius, -(d0 + d1));
			frame.Quad(z1 + d0 * ShroudRadius, z1 + d0 * (ShroudRadius + 0.06f), z1 + d1 * (ShroudRadius + 0.06f), z1 + d1 * ShroudRadius, Vector3.forward);
		}

		// The floor, and its tongue reaching over to the ship's porch
		float floorTop = -FloorBelowAxis;
		// Drawn 5 mm proud of the floor the colliders give: drawn level, its top lay in the top of the station's own
		// floor, which reaches out under the collar, and the two fought over the whole chamber
		const float proud = 0.005f;
		// 3 cm deep and 1.04 m to each side, not 10 cm and 1.05 m: its lower corners came through the collar's inner wall
		// (1.48 m from the axis at a facet's middle; they are 1.47 m out now), and its ends lay in the white rings on the
		// collar's ends there
		floor.Box(new Vector3(0, floorTop - 0.015f + proud / 2, (back + RetractedEnd) / 2), right * 1.04f, Vector3.up * (0.015f + proud / 2), Vector3.forward * (SectionLength / 2));
		floor.Box(new Vector3(0, floorTop - 0.03f + proud / 2, RetractedEnd + TongueLength / 2), right * 0.6f, Vector3.up * (0.03f + proud / 2), Vector3.forward * (TongueLength / 2));
		Part("Frame", frame, white, _section);
		Part("Glass", panes, glass, _section);
		Part("Floor", floor, dark, _section);

		// The lamps: four on the latch ring's face, where the docking camera sees them
		SpaceElevator.Kit lamps = new SpaceElevator.Kit();
		foreach (float a in new[] { 45f, 135f, 225f, 315f })
		{
			Vector3 d = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0);
			Vector3 c = new Vector3(0, 0, RetractedEnd + 0.03f) + d * ((CollarOuter + ShroudRadius) / 2);
			lamps.Box(c, d * 0.1f, Vector3.Cross(Vector3.forward, d) * 0.1f, Vector3.forward * 0.03f);
		}

		Part("Lamps", lamps, _lamp, _section);
		GameObject lightGo = new GameObject("Lamp Light") { layer = gameObject.layer };
		lightGo.transform.SetParent(_section, false);
		lightGo.transform.localPosition = new Vector3(0, ShroudRadius + 0.2f, RetractedEnd + 0.4f);
		_light = lightGo.AddComponent<Light>();
		_light.type = LightType.Point;
		_light.range = lampRange;
		_light.intensity = lampIntensity;
		_light.shadows = LightShadows.None;

		// The end cap: shut unless the collar has hold of a ship
		SpaceElevator.Kit cap = new SpaceElevator.Kit();
		cap.Ring(new Vector3(0, 0, RetractedEnd - 0.02f), right, Vector3.up, 0, CollarRadius, sides, Vector3.forward);
		cap.Ring(new Vector3(0, 0, RetractedEnd - 0.06f), right, Vector3.up, 0, CollarRadius, sides, Vector3.back);
		_cap = Part("Cap", cap, white, _section);
		BoxCollider capBox = _cap.AddComponent<BoxCollider>();
		capBox.center = new Vector3(0, 0, RetractedEnd - 0.04f);
		capBox.size = new Vector3(CollarRadius * 2, CollarRadius * 2, 0.06f);

		// Colliders: the floor and its tongue, the walls and the ceiling (boxes, so they move with the section)
		void Box(Vector3 centre, Vector3 size)
		{
			BoxCollider box = _section.gameObject.AddComponent<BoxCollider>();
			box.center = centre;
			box.size = size;
		}

		float mid = (back + RetractedEnd) / 2;
		Box(new Vector3(0, floorTop - 0.1f, mid), new Vector3(2.5f, 0.2f, SectionLength));
		Box(new Vector3(0, floorTop - 0.05f, RetractedEnd + TongueLength / 2), new Vector3(1.2f, 0.1f, TongueLength));
		Box(new Vector3(0, 1.35f, mid), new Vector3(2.5f, 0.1f, SectionLength));
		foreach (float s in new[] { 1f, -1f })
		{
			Box(new Vector3(s * 1.3f, 0.15f, mid), new Vector3(0.1f, 2.5f, SectionLength));
		}
	}

	/// A faceted tube's faces seen from inside (inward) or out
	private static void Tube(SpaceElevator.Kit kit, Vector3 a, Vector3 b, float r, int sides, bool inward)
	{
		for (int k = 0; k < sides; k++)
		{
			float t0 = 2 * Mathf.PI * k / sides;
			float t1 = 2 * Mathf.PI * (k + 1) / sides;
			Vector3 d0 = new Vector3(Mathf.Cos(t0), Mathf.Sin(t0), 0);
			Vector3 d1 = new Vector3(Mathf.Cos(t1), Mathf.Sin(t1), 0);
			kit.Quad(a + d0 * r, b + d0 * r, b + d1 * r, a + d1 * r, inward ? -(d0 + d1) : d0 + d1);
		}
	}

	private GameObject Part(string name, SpaceElevator.Kit kit, Material material, Transform parent)
	{
		GameObject go = new GameObject(name) { layer = gameObject.layer };
		go.transform.SetParent(parent, false);
		go.AddComponent<MeshFilter>().sharedMesh = kit.Mesh(name);
		go.AddComponent<MeshRenderer>().sharedMaterial = material;
		return go;
	}
}
