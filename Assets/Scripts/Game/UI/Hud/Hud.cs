using System.Linq;
﻿using System.Collections.Generic;
using FairWeather;
using UnityEngine;

/// The heads-up display: a helmet visor on foot, a cockpit display while piloting. Semi-transparent teal lines with
/// their own glow (see HudCanvas), amber for anything needing attention. Everything shown is read from the
/// simulation: gravity, air, the sun, speeds, fuel, the bodies around you.
/// H hides and shows it.
public class Hud : MonoBehaviour
{
	public static Hud Instance { get; private set; }

	/// H hides the HUD, and with it everything else drawn over the view (the nav ball, the hologram's labels, the
	/// prompts), for a clear screen to capture (Majeric, 2026-10-03)
	public static bool ScreenClear => Instance && !Instance._visible;

	public KeyCode toggleKey = KeyCode.H;

	[Header("Colours")]
	public Color line = new(0.36f, 0.85f, 0.7f, 0.9f);
	public Color text = new(0.62f, 0.95f, 0.82f, 1f);
	public Color dim = new(0.36f, 0.85f, 0.7f, 0.35f);
	public Color warning = new(0.95f, 0.62f, 0.15f, 1f);

	private HudCanvas _canvas;
	private Camera _cam;
	private PlayerController _player;
	private Ship _ship;
	private CelestialBody _sun;
	private bool _visible = true;
	private OrbitTeleport _orbitTeleport;
	private Ladder _ladder;
	private NavTarget _aimed;
	private const float CrewMarkerFrom = 15;
	private readonly List<NavTarget> _byDistance = new();
	private string _event;
	private float _eventUntil;
	private bool _wasInAir;
	private readonly List<Rect> _labels = new();

	[Header("Target lock")]
	[Tooltip("Tab cycles the lock through the charted bodies and places, nearest first")]
	public KeyCode cycleKey = KeyCode.Tab;
	[Tooltip("How many times the telescope magnifies when it comes up")]
	public float telescopeZoom = 7;
	[Tooltip("The least and most the mouse wheel zooms the telescope to (times)")]
	public Vector2 telescopeZoomRange = new(4, 12);
	[Tooltip("How much one notch of the mouse wheel zooms the telescope (times)")]
	public float telescopeZoomStep = 1.15f;
	[Tooltip("Seconds an unknown body must stay in the telescope's crosshair to be charted")]
	public float chartingTime = 2.5f;
	[Tooltip("Places (the elevator dock) are marked only this close (m), or with their body locked, so they don't crowd the view from afar")]
	public float placeMarkerRange = 1e5f;
	[Tooltip("How near the crosshair (degrees) a small place must be to be aimed at in preference to the body behind it")]
	public float placeAimAngle = 2;

	private bool _telescope;
	private float _zoom = 1;
	// The telescope's mount on top of the hull (made the first time it's raised), and where it's aimed in the ship's
	// own space (degrees: yaw, pitch)
	private Transform _mount;
	private Vector2 _aim;
	private float _baseFov;
	private NavTarget _charting;
	private float _chartingFor;
	private bool _startCharted;
	// A pad the ship starts this close to is where the voyage starts, so known (m)
	private const float StartPadReach = 100;

	/// What the ship's display is locked on (click it, or Tab through the list): a body or a place (the elevator dock);
	/// the autopilot flies to it
	public NavTarget LockedTarget { get; private set; }

	/// The celestial body of the locked target, for code that needs one: the body itself, the planet a place is on,
	/// or null (nothing locked, or a belt hill, which isn't on a body)
	public CelestialBody LockedBody => LockedTarget != null && LockedTarget.Exists ? LockedTarget.Body : null;

	private void Awake()
	{
		Instance = this;
		_canvas = HudCanvas.Create(transform);
	}

	private void Start()
	{
		_player = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
		Follow();
		foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				_sun = body;
			}
		}

		// Draw after the floating origin has moved, like the old ship HUD, so markers don't jump when it shifts
		EndlessManager endless = FindAnyObjectByType<EndlessManager>();
		if (endless)
		{
			endless.PostFloatingOriginUpdate += Draw;
		}
	}

	/// The ship the HUD reads: the craft the astronaut flies or sits in (the shuttle, flying it), else the crew's ship
	private void Follow()
	{
		Ship flown = Ship.Flown;
		if (flown == _ship)
		{
			return;
		}
		_ship = flown;
		_orbitTeleport = _ship ? _ship.GetComponent<OrbitTeleport>() : null;
		_ladder = _ship ? _ship.GetComponentInChildren<Ladder>(true) : null;
	}

	private void Update()
	{
		Follow();
		if (Input.GetKeyDown(toggleKey))
		{
			_visible = !_visible;
		}

		// A place can go (the belt switched off): let go of it
		if (LockedTarget != null && !LockedTarget.Exists)
		{
			LockedTarget = null;
		}

		// The telescope, only at the telescope station (Majeric, 2026-10-03): sitting there is looking through it (no
		// key), the mouse aims it, the wheel zooms it a little; leaving the seat (or moving to another) lowers it
		if (AtTelescope && Time.timeScale > 0)
		{
			if (!_telescope)
			{
				SetTelescope(true);
			}
			if (_telescope)
			{
				float wheel = Input.mouseScrollDelta.y;
				if (wheel != 0)
				{
					_zoom = Mathf.Clamp(_zoom * Mathf.Pow(telescopeZoomStep, wheel), telescopeZoomRange.x, telescopeZoomRange.y);
					_cam.fieldOfView = _baseFov / _zoom;
				}

				// Slower the further it zooms in, so the aim stays fine
				_aim += new Vector2(Input.GetAxisRaw("Mouse X"), -Input.GetAxisRaw("Mouse Y")) * (2f / _zoom);
				_aim.y = Mathf.Clamp(_aim.y, -89, 89);
				_cam.transform.localRotation = Quaternion.Euler(_aim.y, _aim.x, 0);
			}
		}
		else if (_telescope)
		{
			SetTelescope(false);
		}

		// Target lock, while piloting: click the aimed target to lock or unlock it, Tab to step through the list
		if (_ship && _ship.IsPiloted && Time.timeScale > 0)
		{
			if (Input.GetMouseButtonDown(0) && _aimed != null && (Charts.IsCharted(_aimed) || DebugTools.Enabled))
			{
				LockedTarget = LockedTarget == _aimed ? null : _aimed;
			}

			if (Input.GetKeyDown(cycleKey) && _byDistance.Count > 0)
			{
				// The belt's hills are one stop, like one entry in the list: its nearest hill (aim and click for another)
				List<NavTarget> stops = TabStops();
				int index = LockedTarget == null ? -1 : LockedTarget.Kind == NavTargetKind.Rock ? stops.FindIndex(s => s.Kind == NavTargetKind.Rock) : stops.IndexOf(LockedTarget);
				LockedTarget = stops[(index + 1) % stops.Count];
			}
		}
	}

	/// The telescope is up (at the telescope station): for the cats it hears (CatRescue)
	public bool TelescopeRaised => _telescope;

	private bool AtTelescope => _ship && _ship.SeatedAt && _ship.SeatedAt.kind == ShipStation.Kind.Telescope;
	private bool AtEngineering => _ship && _ship.SeatedAt && _ship.SeatedAt.kind == ShipStation.Kind.Engineering;

	/// Raised, the view goes from the seat to the telescope on top of the hull (from a seat in the cabin it would see
	/// the wall), magnified; lowered, back to the seat. If the seat changed meanwhile (F stood the astronaut up, or 1-4
	/// moved them), the camera has already gone where it belongs: only the magnification is undone
	private void SetTelescope(bool on)
	{
		if (!_cam || on == _telescope)
		{
			return;
		}
		if (on)
		{
			_baseFov = _cam.fieldOfView;
			_zoom = telescopeZoom;
			// Placed afresh each time (the ship's shape changes: the door, the ladder)
			if (_mount)
			{
				Destroy(_mount.gameObject);
			}
			_mount = MakeMount(_ship);
			// Looking the way the pilot's view looks
			Vector3 pilot = _ship.camViewPoint ? (Quaternion.Inverse(_mount.rotation) * _ship.camViewPoint.rotation).eulerAngles : Vector3.zero;
			_aim = new Vector2(Mathf.DeltaAngle(0, pilot.y), Mathf.DeltaAngle(0, pilot.x));
			_cam.transform.SetParent(_mount, false);
			_cam.transform.localPosition = Vector3.zero;
			_cam.transform.localRotation = Quaternion.Euler(_aim.y, _aim.x, 0);
		}
		else if (_cam.transform.parent == _mount && _ship.SeatedAt)
		{
			_cam.transform.SetParent(_ship.SeatedAt.seatPoint, false);
			_cam.transform.localPosition = Vector3.zero;
			_cam.transform.localRotation = Quaternion.identity;
		}

		_cam.fieldOfView = on ? _baseFov / _zoom : _baseFov;
		_telescope = on;
		GameSounds.Telescope();
	}

	/// The telescope's mount: on top of the hull, over its middle, facing the ship's way. Measured from the hull's own
	/// solid colliders, which the physics keeps with the ship (measured from its renderers' bounds, it once landed 300 km
	/// away: Majeric, 2026-10-03), and never further than a hull's height from the ship's centre
	private static Transform MakeMount(Ship ship)
	{
		Transform t = ship.transform;
		float top = float.MinValue;
		Vector3 centre = Vector3.zero;
		int count = 0;
		foreach (Collider c in ship.GetComponentsInChildren<Collider>())
		{
			if (c.isTrigger || !c.enabled || c.attachedRigidbody != ship.Rigidbody)
			{
				continue;
			}
			Bounds b = c.bounds;
			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
				Vector3 local = t.InverseTransformPoint(corner);
				top = Mathf.Max(top, local.y);
				centre += local;
				count++;
			}
		}

		centre /= Mathf.Max(1, count);
		Transform mount = new GameObject("Telescope Mount").transform;
		mount.SetParent(t, false);
		Vector3 at = new Vector3(centre.x, (count > 0 ? top : 0) + 0.5f, centre.z);
		mount.localPosition = at.magnitude < 20 ? at : Vector3.up * 6;
		return mount;
	}

	private int _region = -1;

	/// Show a short message on the HUD's message bar
	public void ShowEvent(string message, float seconds = 3)
	{
		_event = message;
		_eventUntil = Time.unscaledTime + seconds;
		GameSounds.Notice();
	}

	private void Draw()
	{
		_canvas.Begin();
		_labels.Clear();
		_cam = Camera.main;
		if (_visible && _cam && Time.timeScale > 0)
		{
			if (_ship && (_ship.IsPiloted || _telescope))
			{
				DrawCockpit();
			}
			else if (AtEngineering)
			{
				DrawEngineering();
				DrawStationBars();
			}
			else if (_ship && _ship.SeatedAt)
			{
				// The navigation station: its hologram draws itself; the autopilot's countdowns go along the top
				DrawStationBars();
			}
			else if (_player && _player.gameObject.activeInHierarchy)
			{
				DrawHelmet();
			}

#if FISHNET
			// Talking to the crew (CrewVoice): above the message bar while the talk key is held
			if (CrewVoice.Talking)
			{
				DrawBar(new Vector2(_canvas.Size.x * 0.5f, 130), "Talking to the crew", false);
			}
#endif
		}

		_canvas.End();
	}

	// =================================================================== the autopilot's countdowns
	/// The autopilot's next burn and the time warp, for every station (Majeric, 2026-10-04: "The HUD of each station
	/// should have the associated countdowns of the autopilot"): when it turns, when it fires, for how long, and the
	/// warp's state
	private void AutopilotLines(List<(string, bool)> status)
	{
		NavAutopilot autopilot = _ship ? _ship.GetComponent<NavAutopilot>() : null;
		if (!autopilot || !NavPlan.Engaged || !autopilot.NextBurn(out double turnAt, out double fireAt, out double seconds))
		{
			return;
		}
		double now = GameClock.Now;
		float size = NavPlan.Burns[0].DeltaV.magnitude;
		string more = NavPlan.Burns.Count > 1 ? $", then {NavPlan.Burns.Count - 1} more" : "";
		string lasts = seconds < 10 ? $"{seconds:F1}" : $"{seconds:F0}";
		switch (autopilot.Now)
		{
			case NavAutopilot.Phase.Firing:
				status.Add(($"Autopilot: {autopilot.Status}{more}", true));
				break;
			case NavAutopilot.Phase.Turning:
				status.Add(($"Autopilot turning: burn in {NavHologram.FormatTime(System.Math.Max(0, fireAt - now))} for {lasts} s ({size:F1} m/s){more}", true));
				break;
			default:
				status.Add(($"Autopilot: turns in {NavHologram.FormatTime(System.Math.Max(0, turnAt - now))}, burns in {NavHologram.FormatTime(System.Math.Max(0, fireAt - now))} for {lasts} s ({size:F1} m/s){more}", false));
				break;
		}

		if (TimeWarp.OnRails)
		{
			status.Add(($"Time warp x{TimeWarp.Factor}{(TimeWarp.Achieved < TimeWarp.Factor * 0.9f ? $" (reaching x{TimeWarp.Achieved:F0})" : "")}, off for the burn in {NavHologram.FormatTime(System.Math.Max(0, turnAt - TimeWarp.Instance.dropBeforeTurn - now))}   , slower  . faster", false));
		}
		else if (TimeWarp.Blocked.Length == 0)
		{
			status.Add(("Time warp: . to speed up while the autopilot waits", false));
		}
	}

	/// Along the top at a station that draws no cockpit (engineering, navigation): the autopilot's lines
	private void DrawStationBars()
	{
		List<(string, bool)> lines = new List<(string, bool)>();
		AutopilotLines(lines);
		Vector2 size = _canvas.Size;
		float y = size.y - 60;
		foreach ((string message, bool warn) in lines)
		{
			DrawBar(new Vector2(size.x * 0.5f, y), message, warn);
			y -= 34;
		}
	}

	// =================================================================== engineering
	/// The engineering station's readouts (Majeric, 2026-10-03: "the engineer should have some of that data"): the
	/// cabin's air and anything flooding it, what's outside, the hull's skin, the air's drag, gravity, the engines, the
	/// door, the ladder, where the ship is resting, and the cats aboard
	private void DrawEngineering()
	{
		Vector2 size = _canvas.Size;
		Vector3 position = _ship.Rigidbody.position;
		List<(string, bool)> rows = new List<(string, bool)>();
		ShipCabin cabin = ShipCabin.Of(_ship);
		if (cabin)
		{
			Surroundings.Conditions inside = cabin.Conditions;
			rows.Add((Surroundings.Headline(inside), !inside.breathable));
			Surroundings.Conditions flood = cabin.FloodedWith;
			if (flood.medium != Medium.Vacuum && flood.medium != Medium.Air)
			{
				rows.Add(($"  flooding with {Surroundings.Headline(flood)}", true));
			}
		}

		Surroundings.Conditions outside = Surroundings.Outside(position);
		rows.Add(($"Outside  {Surroundings.Headline(outside)}", false));
		if (outside.medium == Medium.Air || outside.medium == Medium.Envelope)
		{
			rows.Add(($"  {Surroundings.FormatGases(outside.gases)}", false));
		}
		rows.Add(($"Hull  {SurfaceTemperature(outside)}", SurfaceTooHarsh(outside.surfaceTemperature)));
		float drag = _ship.AirDragNow;
		if (drag > 0.001f)
		{
			rows.Add(($"Air drag  {drag:F2} m/s²", false));
		}
		rows.Add(($"Gravity  {NBodySimulation.CalculateAcceleration(position).magnitude:F2} m/s²", false));

		rows.Add(("", false));
		string engines = _ship.AutoFiring ? "firing (autopilot)" : _ship.ThrusterInput != Vector3.zero ? "firing" : "idle";
		rows.Add(($"Engines  {engines}{(NavPlan.Engaged ? "   autopilot engaged" : "")}", false));
		rows.Add(($"Door  {(_ship.HatchOpen ? "open" : "shut")}", _ship.HatchOpen && !outside.breathable));
		if (_ladder)
		{
			rows.Add(($"Ladder  {(_ladder.Deployed ? "out" : _ladder.Stowed ? "stowed" : "moving")}", false));
		}
		ShipDocking docking = ShipDocking.Instance;
		bool docked = docking && docking.Nearby && docking.Nearby.Latched;
		rows.Add(($"Ship  {(docked ? "docked at the " + docking.Nearby.portName : _ship.IsParked ? "parked" : "in flight")}", false));
		rows.Add(($"Cats aboard  {CatRescue.Rescued} of {CatRescue.Total}", false));

		DrawPanel(new Vector2(PanelInset, size.y * 0.5f + 150), "Engineering", rows);
	}

	// =================================================================== helmet
	private void DrawHelmet()
	{
		Vector2 size = _canvas.Size;
		Vector3 position = _player.Rigidbody.position;
		Vector3 up = _player.transform.up;

		DrawVisorFrame(size);

		// What we're standing on (or near): a spinning habitat's ring, else the body with the nearest surface
		SpinHabitat habitat = SpinHabitat.Containing(position, out _, out float habitatHeight);
		CelestialBody body = habitat ? habitat.Body : Ship.NearestSurface(position, out _);

		// ---- compass: north is the body's axis (a habitat's spin axis), projected onto the ground
		Vector3 northAxis = habitat ? habitat.Axis : (body ? body.transform.up : Vector3.forward);
		Vector3 north = Vector3.ProjectOnPlane(northAxis, up);
		if (north.sqrMagnitude < 1e-4f)
		{
			north = Vector3.ProjectOnPlane(Vector3.forward, up);
		}

		north.Normalize();
		Vector3 forward = Vector3.ProjectOnPlane(_cam.transform.forward, up).normalized;
		float heading = Heading(north, forward, up);
		DrawCompass(size, heading);

		// ---- environment panel (left)
		// What's around the suit: the cabin's air when aboard the ship, else the world's
		Surroundings.Conditions here = Surroundings.At(position);
		List<(string, bool)> lines = new List<(string, bool)>();
		if (body)
		{
			lines.Add((body.bodyName, false));
		}

		if (habitat)
		{
			float g = habitat.spinGravity * Mathf.Clamp01((habitat.floorRadius - habitatHeight) / habitat.floorRadius);
			lines.Add(($"Gravity  {g / 9.81f:F2} g  (spin)", false));
			AddMediumRows(lines, here);
			lines.Add(($"Altitude  {FormatDistance(GroundHeight(position, up, habitatHeight))}", false));

			// Where on the ring: the region's name, and its story when you walk into it
			LandUse.Cell region = FairWeatherTown.RegionAt(position);
			if (region != null)
			{
				lines.Insert(1, (region.name, false));
				if (region.id != _region)
				{
					_region = region.id;
					ShowEvent(region.narrative, 8);
				}
			}
		}
		else if (body)
		{
			float r = (position - body.Position).magnitude;
			float g = Universe.gravitationalConstant * body.Mass / (r * r);
			lines.Add(($"Gravity  {g / 9.81f:F2} g  ({g:F1} m/s²)", false));
			AddMediumRows(lines, here);
			lines.Add(($"Altitude  {FormatDistance(GroundHeight(position, up, r - body.radius))}", false));
		}

		if (_sun)
		{
			Vector3 toSun = (_sun.Position - position).normalized;
			float elevation = Mathf.Asin(Mathf.Clamp(Vector3.Dot(toSun, up), -1, 1)) * Mathf.Rad2Deg;
			lines.Add(($"Sun  {elevation:F0}° {(elevation > 0 ? "above" : "below")} horizon", false));
			IRotatingFrame turning = habitat ? habitat : RotatingFrame.Of(body);
			if (turning != null)
			{
				float next = NextSunCrossing(turning, up, toSun, elevation > 0);
				if (next >= 0)
				{
					lines.Add(($"{(elevation > 0 ? "Sunset" : "Sunrise")}  in {FormatTime(next)}", false));
				}
			}
		}

		DrawPanel(new Vector2(PanelInset, size.y * 0.5f + 110), "Environment", lines);

		// ---- suit panel (right)
		List<(string, bool)> suit = new List<(string, bool)>();
		Vector3 reference = body ? body.VelocityAt(position) : Vector3.zero;
		Vector3 relative = _player.Rigidbody.linearVelocity - reference;
		float vertical = Vector3.Dot(relative, up);
		suit.Add(($"Speed  {(relative - up * vertical).magnitude:F1} m/s", false));
		suit.Add(($"Vertical  {vertical:+0.0;-0.0} m/s", false));
		suit.Add(("Jetpack", _player.JetpackFuel < 0.2f));
		suit.Add(($"Suit surface  {SurfaceTemperature(here)}", SurfaceTooHarsh(here.surfaceTemperature)));
		if (_ship)
		{
			Vector3 toShip = _ship.transform.position - position;
			float bearing = Heading(north, Vector3.ProjectOnPlane(toShip, up).normalized, up);
			suit.Add(($"Ship  {FormatDistance(toShip.magnitude)}  bearing {bearing:000}°", false));
		}

		suit.Add(($"Cats rescued  {CatRescue.Rescued}/{CatRescue.Total}", false));
		if (Time.time - CatRescue.LastRescueTime < 5)
		{
			suit.Add(($"Rescued a cat from {CatRescue.LastRescue}", false));
		}

		Rect suitRect = DrawPanel(new Vector2(size.x - PanelInset - PanelWidth, size.y * 0.5f + 110), "Suit", suit, true);
		// Jetpack fuel bar, on the third row
		Rect bar = new Rect(suitRect.xMin + 110, RowTop(suitRect, 2) - 14, 140, 8);
		_canvas.Box(bar, dim, 1);
		_canvas.Fill(new Rect(bar.x, bar.y, bar.width * _player.JetpackFuel, bar.height), _player.JetpackFuel < 0.2f ? warning : line);

		// ---- the ship: the suit tracks only the ship (the planets and moons are the ship's business, in the cockpit).
		// In view, brackets round it; out of view, a chevron at the edge of the visor pointing the way
		if (_ship)
		{
			float d = (_ship.transform.position - position).magnitude;
			if (d > 20)
			{
				if (_canvas.WorldToCanvas(_cam, _ship.transform.position, out Vector2 shipPos) && OnScreen(shipPos, size))
				{
					_canvas.Brackets(new Rect(shipPos - new Vector2(12, 12), new Vector2(24, 24)), 6, line);
					_canvas.Text(shipPos + new Vector2(16, 4), $"Ship  {FormatDistance(d)}", 15, text);
				}
				else
				{
					// Which way to turn: the ship's direction in the view's own plane (behind counts as its mirror)
					Vector3 local = _cam.transform.InverseTransformDirection(_ship.transform.position - _cam.transform.position);
					Vector2 dir = new Vector2(local.x, -local.y);
					if (dir.sqrMagnitude < 1e-6f)
					{
						dir = Vector2.down;
					}
					dir.Normalize();
					Vector2 centreOfView = size * 0.5f;
					float reach = Mathf.Min(size.x * 0.5f - 90, size.y * 0.5f - 90) / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y), 1e-3f);
					Vector2 tip = centreOfView + dir * Mathf.Min(reach, (size.x * 0.5f - 90) / Mathf.Max(Mathf.Abs(dir.x), 1e-3f), (size.y * 0.5f - 90) / Mathf.Max(Mathf.Abs(dir.y), 1e-3f));
					Vector2 side = new Vector2(-dir.y, dir.x);
					_canvas.Line(tip, tip - dir * 16 + side * 10, line, 2);
					_canvas.Line(tip, tip - dir * 16 - side * 10, line, 2);
					_canvas.Text(tip - dir * 30 + new Vector2(-30, 4), $"Ship  {FormatDistance(d)}", 14, text);
				}
			}
		}

		// ---- crosshair
		Vector2 centre = size * 0.5f;
		_canvas.Line(centre + new Vector2(-14, 0), centre + new Vector2(-5, 0), line);
		_canvas.Line(centre + new Vector2(5, 0), centre + new Vector2(14, 0), line);
		_canvas.Line(centre + new Vector2(0, -14), centre + new Vector2(0, -5), line);
		_canvas.Line(centre + new Vector2(0, 5), centre + new Vector2(0, 14), line);
	}

	private void DrawVisorFrame(Vector2 size)
	{
		// Corner brackets, and faint curved edges like the rim of a visor
		float inset = 36f;
		_canvas.Brackets(new Rect(inset, inset, size.x - inset * 2, size.y - inset * 2), 40, line, 2);
		float r = size.y * 0.9f;
		_canvas.Arc(new Vector2(size.x * 0.5f + r - size.x * 0.475f, size.y * 0.5f), r, 160, 200, dim, 1.2f, 40);
		_canvas.Arc(new Vector2(size.x * 0.5f - r + size.x * 0.475f, size.y * 0.5f), r, -20, 20, dim, 1.2f, 40);
	}

	private void DrawCompass(Vector2 size, float heading)
	{
		float centreX = size.x * 0.5f;
		float y = size.y - 70;
		const float halfWidth = 260;
		const float pixelsPerDegree = 4;
		_canvas.Fill(new Rect(centreX - halfWidth - 10, y - 36, halfWidth * 2 + 20, 70), new Color(0.02f, 0.05f, 0.06f, 0.35f));
		_canvas.Line(new Vector2(centreX - halfWidth, y), new Vector2(centreX + halfWidth, y), dim, 1);
		for (float tick = Mathf.Floor((heading - 70) / 5) * 5; tick <= heading + 70; tick += 5)
		{
			float x = centreX + Mathf.DeltaAngle(heading, tick) * pixelsPerDegree;
			if (Mathf.Abs(x - centreX) > halfWidth)
			{
				continue;
			}

			float h = Mathf.Repeat(tick, 360);
			bool major = Mathf.Approximately(h % 30, 0);
			_canvas.Line(new Vector2(x, y), new Vector2(x, y - (major ? 12 : 6)), major ? line : dim, 1.2f);
			if (major)
			{
				string label = h switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => $"{h:0}" };
				_canvas.Text(new Vector2(x, y - 16), label, 14, text, TextAnchor.UpperCenter);
			}
		}

		// Pointer and the heading itself
		_canvas.Line(new Vector2(centreX - 6, y + 10), new Vector2(centreX, y + 2), line);
		_canvas.Line(new Vector2(centreX + 6, y + 10), new Vector2(centreX, y + 2), line);
		_canvas.Text(new Vector2(centreX, y + 12), $"{Mathf.Repeat(heading, 360):000}°", 16, text, TextAnchor.LowerCenter);
	}

	private const float PanelInset = 130;
	private const float PanelWidth = 290;
	private const float RowHeight = 24;

	/// What Tab steps through: every charted target nearest first, the belt's hills as one stop (its nearest hill)
	private List<NavTarget> TabStops()
	{
		List<NavTarget> stops = new List<NavTarget>();
		bool belt = false;
		foreach (NavTarget t in _byDistance)
		{
			if (t.Kind == NavTargetKind.Rock)
			{
				if (belt)
				{
					continue;
				}
				belt = true;
			}

			stops.Add(t);
		}

		return stops;
	}

	/// A titled panel of rows, its top-left at topLeft, as tall as its rows need and at least PanelWidth wide, wider
	/// if a row needs it (a long target name ran past the edge); a right-hand panel grows leftwards. Returns its rectangle
	private Rect DrawPanel(Vector2 topLeft, string title, List<(string text, bool warn)> rows, bool alignRight = false)
	{
		float height = 40 + rows.Count * RowHeight + 8;
		float width = PanelWidth;
		width = Mathf.Max(width, TextWidth(title, 16) + 28);
		foreach ((string label, bool _) in rows)
		{
			width = Mathf.Max(width, TextWidth(label, 15) + 28);
		}
		float left = alignRight ? topLeft.x + PanelWidth - width : topLeft.x;
		Rect rect = new Rect(left, topLeft.y - height, width, height);
		_canvas.Panel(rect, line);
		float x = rect.xMin + 14;
		float y = rect.yMax - 12;
		_canvas.Text(new Vector2(x, y), title, 16, line, TextAnchor.UpperLeft);
		y -= 28;
		foreach ((string label, bool warn) in rows)
		{
			_canvas.Text(new Vector2(x, y), label, 15, warn ? warning : text, TextAnchor.UpperLeft);
			y -= RowHeight;
		}

		return rect;
	}

	/// Roughly how wide a line of the HUD's text is: IBM Plex Sans averages a little over half an em per character
	private static float TextWidth(string s, float size) => string.IsNullOrEmpty(s) ? 0 : s.Length * size * 0.56f;

	/// Top of a panel row (0 = first row under the title)
	private static float RowTop(Rect panel, int row)
	{
		return panel.yMax - 40 - row * RowHeight;
	}

	private void DrawTargetMarker(NavTarget other, Color colour)
	{
		Vector3 markerAt = other.MarkerPosition;
		float distance = (markerAt - _cam.transform.position).magnitude;
		if (!_canvas.WorldToCanvas(_cam, markerAt, out Vector2 centre) || !OnScreen(centre, _canvas.Size))
		{
			return;
		}

		// Brackets around the body's disc, or round a place (never smaller than a small box)
		float angularRadius = Mathf.Asin(Mathf.Clamp01(other.Radius / distance));
		float pixelRadius = angularRadius / (_cam.fieldOfView * Mathf.Deg2Rad * 0.5f) * _canvas.Size.y * 0.5f;
		float half = Mathf.Max(pixelRadius * 1.15f, 10);
		if (half > _canvas.Size.y * 0.4f)
		{
			return;   // it fills the view; brackets would only get in the way
		}

		// Distant bodies often line up: skip any whose label would overlap one already drawn, except the ones
		// we're locked on or aiming at, which always show
		string label = $"{other.Name}  {FormatDistance(other.SurfaceDistance(_cam.transform.position))}";
		Vector2 at = centre + new Vector2(half + 6, half * 0.3f);
		Rect box = new Rect(centre.x - half, at.y - 4, half * 2 + label.Length * 8 + 14, 24);
		bool important = other == LockedTarget || other == _aimed;
		if (!important)
		{
			foreach (Rect taken in _labels)
			{
				if (taken.Overlaps(box))
				{
					return;
				}
			}
		}

		_labels.Add(box);
		_canvas.Brackets(new Rect(centre - Vector2.one * half, Vector2.one * half * 2), Mathf.Max(5, half * 0.3f), colour);
		_canvas.Text(at, label, 14, colour);
	}

	// =================================================================== cockpit
	private void DrawCockpit()
	{
		Vector2 size = _canvas.Size;
		Rigidbody rb = _ship.Rigidbody;
		Vector3 position = rb.position;
		Vector3 camPos = _cam.transform.position;

		// Frame
		_canvas.Brackets(new Rect(36, 36, size.x - 72, size.y - 72), 40, line, 2);

		// The bodies and places, nearest surface first (for the list and Tab), and the one we're aiming at
		if (LockedTarget != null && !LockedTarget.Exists)
		{
			LockedTarget = null;
		}
		_byDistance.Clear();
		_byDistance.AddRange(NavTargets.All);
		_byDistance.Sort((a, b) => a.SurfaceDistance(position).CompareTo(b.SurfaceDistance(position)));
		_aimed = FindAimedTarget();

		// Where the voyage starts is known (the body, and a pad the ship sits on); everything else must be found through
		// the telescope and charted. (The nearest body by surface: the list can start with a place)
		if (!_startCharted && _byDistance.Count > 0)
		{
			Charts.Chart(_byDistance.First(t => t.Kind == NavTargetKind.Body).Body);
			if (_player)
			{
				Charts.Chart(Ship.NearestSurface(_player.transform.position, out _));
			}
			foreach (NavTarget place in NavTargets.Places)
			{
				if (place.Kind == NavTargetKind.Pad && place.SurfaceDistance(position) < StartPadReach)
				{
					Charts.Chart(place);
				}
			}
			_startCharted = true;
		}

		ChartAimed();
		// With the debug tools on, the uncharted stay in the list, for Tab and lock
		if (!DebugTools.Enabled)
		{
			_byDistance.RemoveAll(t => !Charts.IsCharted(t));
		}

		// Reference for speeds: the locked target's body, else a habitat we're in, else the nearest surface; a locked
		// place with no body of its own (a belt hill) is the reference itself
		SpinHabitat habitat = SpinHabitat.Containing(position, out _, out _);
		CelestialBody reference = LockedBody ? LockedBody : habitat ? habitat.Body : Ship.NearestSurface(position, out _);
		NavTarget placeReference = LockedTarget != null && !LockedTarget.Body ? LockedTarget : null;
		Vector3 relative = _ship.Velocity - (placeReference != null ? placeReference.VelocityAt(position) : reference ? reference.VelocityAt(position) : Vector3.zero);

		// ---- markers on everything in view: the locked one amber, the aimed one brighter, the rest dim (nearest first).
		// Places (the elevator dock) only when near, or with their body locked, as the dock's own marker always was
		if (LockedTarget != null)
		{
			DrawTargetMarker(LockedTarget, warning);
		}

		if (_aimed != null && _aimed != LockedTarget && Charts.IsCharted(_aimed))
		{
			DrawTargetMarker(_aimed, text);
		}

		foreach (NavTarget target in _byDistance)
		{
			if (target == LockedTarget || target == _aimed)
			{
				continue;
			}
			// The uncharted (listed with the debug tools on, for Tab and lock) get no label until they're charted
			if (!Charts.IsCharted(target))
			{
				continue;
			}
			// Crewmates everywhere, like the bodies, except close by (in the cabin their brackets would only clutter it)
			if (target.Kind == NavTargetKind.Crewmate ? target.SurfaceDistance(position) < CrewMarkerFrom
			    : target.Kind != NavTargetKind.Body && target.SurfaceDistance(position) > placeMarkerRange && (!target.Body || target.Body != LockedBody))
			{
				continue;
			}
			DrawTargetMarker(target, dim);
		}

		// ---- flight-path marker: where we're heading relative to the reference body
		if (relative.sqrMagnitude > 0.25f && _canvas.WorldToCanvas(_cam, camPos + relative.normalized * 1000, out Vector2 fpm) && OnScreen(fpm, size))
		{
			_canvas.Circle(fpm, 9, line);
			_canvas.Line(fpm + new Vector2(-22, 0), fpm + new Vector2(-9, 0), line);
			_canvas.Line(fpm + new Vector2(9, 0), fpm + new Vector2(22, 0), line);
			_canvas.Line(fpm + new Vector2(0, 9), fpm + new Vector2(0, 18), line);
		}

		// ---- nose reticle
		Vector2 centre = size * 0.5f;
		_canvas.Arc(centre, 90, 200, 340, dim, 1, 24);
		_canvas.Arc(centre, 90, 20, 160, dim, 1, 24);
		_canvas.Line(centre + new Vector2(-40, 0), centre + new Vector2(-14, 0), line);
		_canvas.Line(centre + new Vector2(14, 0), centre + new Vector2(40, 0), line);
		_canvas.Circle(centre, 3, line, 1.2f);

		// ---- the telescope: a ring round the view while it's up, and charting progress on an unknown body
		if (_telescope)
		{
			_canvas.Circle(centre, size.y * 0.42f, dim, 1.2f);
		}
		if (_aimed != null && !Charts.IsCharted(_aimed))
		{
			string what = _aimed.Kind == NavTargetKind.Body ? "body" : "object";
			string charting = _telescope
				? $"Charting unknown {what}  {Mathf.Clamp01(_chartingFor / chartingTime):P0}"
				: $"Unknown {what}  (chart it from the telescope station: 2)";
			_canvas.Text(centre + new Vector2(-150, 60), charting, 16, text);
		}

		// ---- target list (left): the charted bodies and places, nearest first. The belt's hills are grouped into one
		// entry at the nearest hill's distance (there are many of them), with a locked hill shown under it
		List<(string, bool)> list = new List<(string, bool)>();
		bool beltListed = false;
		int entries = 0;
		foreach (NavTarget t in _byDistance)
		{
			if (entries >= 9)
			{
				break;
			}
			if (t.Kind == NavTargetKind.Rock)
			{
				if (beltListed)
				{
					continue;
				}
				beltListed = true;
				entries++;
				int hills = _byDistance.Count(r => r.Kind == NavTargetKind.Rock);
				bool beltLocked = LockedTarget != null && LockedTarget.Kind == NavTargetKind.Rock;
				list.Add(($"{(beltLocked ? "> " : "  ")}Asteroid belt  {FormatDistance(t.SurfaceDistance(position))}  ({hills} hills)", beltLocked));
				if (beltLocked)
				{
					list.Add(($"      {LockedTarget.Name}  {FormatDistance(LockedTarget.SurfaceDistance(position))}", true));
				}
				continue;
			}

			entries++;
			string mark = t == LockedTarget ? "> " : "  ";
			list.Add(($"{mark}{t.Name}  {FormatDistance(t.SurfaceDistance(position))}", t == LockedTarget));
		}

		// (Everything the telescope can chart: crewmates are always known)
		int unknown = NavTargets.All.Count(t => Charts.ChartedOnItsOwn(t) && !Charts.IsCharted(t));
		if (unknown > 0)
		{
			list.Add(($"{unknown} uncharted  (telescope station)", false));
		}
		list.Add(("Tab or click to lock", false));
		DrawPanel(new Vector2(PanelInset, size.y * 0.5f + 190), "Targets", list);

		// ---- flight data (left, lower)
		float gravity = NBodySimulation.CalculateAcceleration(position).magnitude;
		List<(string, bool)> flight = new List<(string, bool)>
		{
			($"Speed  {FormatSpeed(relative.magnitude)}", false),
			($"Thrust  {(_ship.Afterburning ? "afterburner" : _ship.ThrusterInput == Vector3.zero ? "idle" : "firing")}", _ship.Afterburning),
			($"Gravity  {gravity:F2} m/s²", false)
		};
		if (placeReference != null)
		{
			flight.Insert(0, ($"Relative to  {placeReference.Name}", false));
		}
		else if (reference)
		{
			flight.Insert(0, ($"Relative to  {reference.bodyName}", false));
		}

		// The cabin's air, what's outside the hull, and how hot or cold the hull's skin is
		ShipCabin cabin = ShipCabin.Of(_ship);
		if (cabin)
		{
			Surroundings.Conditions inside = cabin.Conditions;
			flight.Add((Surroundings.Headline(inside), !inside.breathable));
		}

		Surroundings.Conditions outside = Surroundings.Outside(position);
		flight.Add(($"Outside  {Surroundings.Headline(outside)}", false));
		if (outside.medium == Medium.Air || outside.medium == Medium.Envelope)
		{
			flight.Add(($"  {Surroundings.FormatGases(outside.gases)}", false));
			// How thick the air is, and how high in it (Majeric, 2026-10-06: the shuttle flies on its wings, low down
			// where the air is: Humble Abode's halves about every 250 m)
			flight.Add(($"  Density  {AirDensity(outside):F2} kg/m³", false));
			CelestialBody below = Ship.NearestSurface(position, out _);
			// In a spinning habitat down is out from its axis: the height is over its floor
			if (SpinHabitat.Containing(position, out _, out float floorHeight))
			{
				flight.Add(($"Altitude  {FormatDistance(floorHeight)} over the floor", false));
			}
			else if (below)
			{
				float overSea = (position - below.Position).magnitude - below.radius;
				float overGround = HeightOverGround(position, below);
				flight.Add(($"Altitude  {FormatDistance(overSea)}{(float.IsNaN(overGround) ? "" : $"  ({FormatDistance(overGround)} over the ground)")}", false));
			}
		}

		flight.Add(($"Hull  {SurfaceTemperature(outside)}", SurfaceTooHarsh(outside.surfaceTemperature)));

		DrawPanel(new Vector2(PanelInset, size.y * 0.5f - 130), "Flight", flight);

		// ---- target panel (right)
		if (LockedTarget != null)
		{
			if (LockedTarget.Kind == NavTargetKind.Body)
			{
				DrawTargetPanel(LockedTarget.Body, position, _ship.Velocity, size);
			}
			else
			{
				DrawPlacePanel(LockedTarget, position, _ship.Velocity, size);
			}
		}

		// ---- the docking view's overlay
		if (_ship.AftView)
		{
			DrawDocking(size);
		}

		// ---- status bars (top) and message bar (bottom)
		List<(string, bool)> status = new List<(string, bool)>();
		AutopilotLines(status);
		if (_ship.CruiseEngaged)
		{
			status.Add(($"Cruise  x{_ship.CruiseMultiplier:F0}{(_ship.CruiseBraking ? "  auto-braking" : "")}", _ship.CruiseBraking));
		}

		if (_orbitTeleport && _orbitTeleport.StationKeeping)
		{
			status.Add((_orbitTeleport.StationKeepingText, true));
		}

		// An airlock port in range, or docked at one: how to get to the docking view, and out
		ShipDocking docking = ShipDocking.Instance;
		if (docking && docking.Nearby && !_ship.AftView)
		{
			AirlockPort port = docking.Nearby;
			status.Add((port.Latched ? $"Docked at the {port.portName}  (V: docking view, K: undock)"
				: $"{port.portName} in range  (V: docking camera)", false));
		}

		float y = size.y - 60;
		foreach ((string message, bool warn) in status)
		{
			DrawBar(new Vector2(size.x * 0.5f, y), message, warn);
			y -= 34;
		}

		// Entering or leaving air
		bool inAir = habitat ? habitat.InAir(position) : reference && AirDensity(reference, (position - reference.Position).magnitude) > 0.001f;
		if (inAir != _wasInAir && reference)
		{
			ShowEvent(inAir ? $"Entering {reference.bodyName} atmosphere" : $"Leaving {reference.bodyName} atmosphere");
			_wasInAir = inAir;
		}

		string note = _orbitTeleport ? _orbitTeleport.Message : null;
		if (note == null && Time.unscaledTime < _eventUntil)
		{
			note = _event;
		}

		if (note != null)
		{
			DrawBar(new Vector2(size.x * 0.5f, 80), note, true);
		}
	}

	private void DrawTargetPanel(CelestialBody body, Vector3 position, Vector3 velocity, Vector2 size)
	{
		Vector3 r = position - body.Position;
		Vector3 v = velocity - body.Velocity;
		float surface = r.magnitude - body.radius;
		float closing = -Vector3.Dot(v, r.normalized);
		List<(string, bool)> rows = new List<(string, bool)>
		{
			($"Surface  {FormatDistance(surface)}", false),
			($"Closing  {closing:+0;-0} m/s", closing > 0 && surface / Mathf.Max(closing, 1) < 20)
		};

		// Our orbit around it, from position and velocity (two-body): lowest and highest points above the surface
		float mu = Universe.gravitationalConstant * body.Mass;
		if (mu > 0)
		{
			float energy = v.sqrMagnitude * 0.5f - mu / r.magnitude;
			if (energy >= 0)
			{
				rows.Add(("Orbit  escape trajectory", false));
			}
			else
			{
				float h = Vector3.Cross(r, v).magnitude;
				float e = Mathf.Sqrt(Mathf.Max(0, 1 + 2 * energy * h * h / (mu * mu)));
				float a = -mu / (2 * energy);
				float periapsis = a * (1 - e) - body.radius;
				float apoapsis = a * (1 + e) - body.radius;
				rows.Add((periapsis < 0 ? "Orbit  intersects the surface" : $"Orbit  low {FormatDistance(periapsis)}", periapsis < 0));
				rows.Add(($"Orbit  high {FormatDistance(apoapsis)}", false));
			}
		}

		if (body.TryGetComponent(out SpinHabitat spin))
		{
			rows.Add(($"Spin gravity  {spin.spinGravity / 9.81f:F2} g", false));
		}
		else
		{
			rows.Add(($"Surface gravity  {body.surfaceGravity:F1} m/s²", false));
		}

		if (body.TryGetComponent(out PlanetRotation rotation) && !float.IsInfinity(rotation.Period))
		{
			rows.Add(($"Day length  {FormatTime(Mathf.Abs(rotation.Period))}", false));
		}
		DrawPanel(new Vector2(size.x - PanelInset - PanelWidth, size.y * 0.5f + 190), $"Target  {body.bodyName}", rows, true);
	}

	/// A place that isn't a body (the elevator dock, a belt hill): how far, and how fast we're closing on it, measured
	/// against the place itself (the dock turns with its planet, so against the dock's own motion, not the planet's
	/// centre's), and how to come in. No orbit, gravity or day length: those belong to its body, which has its own panel
	private void DrawPlacePanel(NavTarget place, Vector3 position, Vector3 velocity, Vector2 size)
	{
		Vector3 r = position - place.Position;
		Vector3 v = velocity - place.VelocityAt(position);
		float gap = place.SurfaceDistance(position);
		float closing = -Vector3.Dot(v, r.normalized);
		List<(string, bool)> rows = new List<(string, bool)>
		{
			($"{(place.Kind == NavTargetKind.Dock ? "Airlock" : "Surface")}  {FormatDistance(gap)}", false),
			($"Closing  {closing:+0.0;-0.0} m/s", closing > 0 && gap / Mathf.Max(closing, 0.1f) < 20),
			($"Drift  {Vector3.ProjectOnPlane(v, r.normalized).magnitude:F1} m/s across", false)
		};

		if (place is DockTarget dock && dock.Port)
		{
			// How far out along the airlock's line the ship is, and how far off that line (the approach is along it)
			AirlockPort port = dock.Port;
			Vector3 outward = port.Rotation * Vector3.forward;
			float along = Vector3.Dot(position - port.Position, outward);
			float off = Vector3.ProjectOnPlane(position - port.Position, outward).magnitude;
			rows.Add(($"Out from the airlock  {FormatDistance(along)}  off its line {FormatDistance(off)}", along < 0));
			rows.Add(($"Approach  hold {DockTarget.HoldOut:F0} m out, tail to the airlock (V: docking view)", false));
			rows.Add(($"Pull at the station  {dock.Elevator.DockPull / 9.81f:F2} g  ({dock.Elevator.DockPull:F2} m/s²)", false));
		}
		else
		{
			rows.Add(($"Size  {FormatDistance(place.Radius * 2)} across", false));
		}

		DrawPanel(new Vector2(size.x - PanelInset - PanelWidth, size.y * 0.5f + 190), $"Target  {place.Name}", rows, true);
	}

	/// The docking view (V): the camera looks aft from the iris door along its line, so the view's centre is the iris.
	/// The port's collar end is ringed where it is, teal when the ship is lined up closely enough for the collar to
	/// latch and amber until then, with a tick for the port's up; a line from the centre shows which way to move. The
	/// panel reads the ship against the port in the station's turning frame
	private void DrawDocking(Vector2 size)
	{
		ShipDocking docking = ShipDocking.Instance;
		AirlockPort port = docking ? docking.Nearby : null;
		List<(string, bool)> rows = new List<(string, bool)>();
		Vector2 centre = size * 0.5f;
		if (!port)
		{
			rows.Add(("No airlock port in range", true));
			rows.Add(("V: back to the cockpit view", false));
			DrawPanel(new Vector2(size.x - PanelInset - PanelWidth, size.y * 0.5f - 130), "Docking view", rows, true);
			return;
		}

		AirlockPort.Readout r = docking.Reading;
		bool aligned = port.Aligned(r);
		Color colour = port.Latched || aligned ? line : warning;

		// The collar's end, ringed at its size, with a tick for the station's up
		Vector3 end = port.RenderedEnd;
		float distance = (end - _cam.transform.position).magnitude;
		if (_canvas.WorldToCanvas(_cam, end, out Vector2 target))
		{
			float pixels = AirlockPort.CollarRadius / Mathf.Max(0.1f, distance) / Mathf.Tan(_cam.fieldOfView * Mathf.Deg2Rad * 0.5f) * size.y * 0.5f;
			pixels = Mathf.Clamp(pixels, 12, size.y * 0.45f);
			_canvas.Circle(target, pixels, colour);
			_canvas.Line(target + new Vector2(-10, 0), target + new Vector2(10, 0), colour);
			_canvas.Line(target + new Vector2(0, -10), target + new Vector2(0, 10), colour);
			if (_canvas.WorldToCanvas(_cam, end + port.transform.up * AirlockPort.CollarRadius, out Vector2 tick))
			{
				Vector2 dir = (tick - target).sqrMagnitude > 1 ? (tick - target).normalized : Vector2.up;
				_canvas.Line(target + dir * pixels, target + dir * (pixels + 16), colour, 2);
			}

			if ((target - centre).magnitude > 6)
			{
				_canvas.Line(centre, target, dim);
			}
		}

		// The iris: a ring round the view's centre, level with the ship
		_canvas.Circle(centre, 26, line, 1.2f);
		_canvas.Line(centre + new Vector2(-60, 0), centre + new Vector2(-30, 0), line);
		_canvas.Line(centre + new Vector2(30, 0), centre + new Vector2(60, 0), line);

		(string, bool) state = port.Now switch
		{
			AirlockPort.State.Capturing => ($"Captured: drawing in  {port.Progress * 100:F0}%", true),
			AirlockPort.State.Latched => ("Docked: collar latched, ship anchored", false),
			AirlockPort.State.Retracting => ("Collar retracting", true),
			_ => !port.Armed ? ("Released: move clear to dock again", true)
				: aligned ? _ship.HasThrustInput ? ("In the window: thrusters off to be captured", true) : ("In the window: capturing", false)
				: ("Bring the tail to the collar", true)
		};
		rows.Add(state);
		if (port.Now == AirlockPort.State.Idle)
		{
			rows.Add(($"Gap  {r.gap:F2} m", r.gap > port.reach || r.gap < -0.05f));
			rows.Add(($"Closing  {r.closing:+0.00;-0.00} m/s", Mathf.Abs(r.closing) > port.closingTolerance));
			rows.Add(($"Offset  {Side(r.offset.x, "right", "left")}  {Side(r.offset.y, "high", "low")}", r.offset.magnitude > port.lateralTolerance));
			rows.Add(($"Drift  {r.drift.magnitude:F2} m/s", r.drift.magnitude > port.driftTolerance));
			rows.Add(($"Angle  {r.angle:F1}°   Roll  {r.roll:+0.0;-0.0}°", r.angle > port.angleTolerance || Mathf.Abs(r.roll) > port.angleTolerance));
			rows.Add(($"Captures within {port.reach:F0} m, {port.lateralTolerance:F1} m, {port.angleTolerance:F0}°, closing under {port.closingTolerance:F1} m/s", false));
		}

		rows.Add((port.Now == AirlockPort.State.Idle ? "V: cockpit view   WASD, Space, Shift: gentle thrust; keys up holds still" : "V: cockpit view   K: undock", false));
		DrawPanel(new Vector2(size.x - PanelInset - PanelWidth, size.y * 0.5f - 130), $"Docking  {port.portName}", rows, true);
	}

	private static string Side(float value, string positive, string negative)
	{
		return Mathf.Abs(value) < 0.005f ? $"0.00 m" : $"{Mathf.Abs(value):F2} m {(value > 0 ? positive : negative)}";
	}

	private void DrawBar(Vector2 centre, string message, bool warn)
	{
		float width = Mathf.Max(260, message.Length * 8.5f + 40);
		Rect rect = new Rect(centre.x - width * 0.5f, centre.y - 13, width, 26);
		_canvas.Panel(rect, warn ? warning : line);
		_canvas.Text(centre, message, 15, warn ? warning : text, TextAnchor.MiddleCenter);
	}

	/// Holding an unknown body or place in the telescope's crosshair charts it (each place on its own)
	private void ChartAimed()
	{
		if (!_telescope || _aimed == null || Charts.IsCharted(_aimed))
		{
			_charting = null;
			_chartingFor = 0;
			return;
		}

		if (_aimed != _charting)
		{
			_charting = _aimed;
			_chartingFor = 0;
		}

		_chartingFor += Time.unscaledDeltaTime;
		if (_chartingFor >= chartingTime)
		{
			Charts.Chart(_aimed);
			GameSounds.BodyCharted();
			ShowEvent($"Charted {_aimed.Name}", 4);
			_charting = null;
			_chartingFor = 0;
		}
	}

	private readonly List<NavTarget> _aimBodies = new();

	private NavTarget FindAimedTarget()
	{
		// A place right under the reticle first: it's small and sits on (or in front of) a big body, whose disc would
		// otherwise always win. A place on an uncharted body can't be picked out yet (chart the body first)
		Vector3 origin = _cam.transform.position;
		Vector3 forward = _cam.transform.forward;
		float zoom = _telescope ? _zoom : 1;
		NavTarget place = Nearest(NavTargets.Places, origin, forward, placeAimAngle / zoom, true);
		if (place != null)
		{
			return place;
		}

		// Else the body under the reticle, or the one nearest to it within a few degrees
		_aimBodies.Clear();
		foreach (CelestialBody body in NBodySimulation.Bodies)
		{
			if (body)
			{
				_aimBodies.Add(NavTargets.Of(body));
			}
		}

		return Nearest(_aimBodies, origin, forward, 6 / zoom, false);
	}

	/// The target nearest the line of sight, measured from the edge of its disc, within an angle (degrees). Places on
	/// uncharted bodies are passed over when asked (the body is charted first)
	private static NavTarget Nearest(List<NavTarget> targets, Vector3 origin, Vector3 forward, float within, bool skipUnchartedBodies)
	{
		NavTarget best = null;
		float bestScore = float.MaxValue;
		foreach (NavTarget target in targets)
		{
			if (skipUnchartedBodies && target.Body && !Charts.IsCharted(target.Body))
			{
				continue;
			}
			Vector3 to = target.Position - origin;
			float angle = Vector3.Angle(forward, to);
			float angularRadius = Mathf.Asin(Mathf.Clamp01(target.Radius / to.magnitude)) * Mathf.Rad2Deg;
			float score = angle - angularRadius;
			if (score < within && score < bestScore)
			{
				bestScore = score;
				best = target;
			}
		}

		return best;
	}

	private static string FormatSpeed(float metresPerSecond)
	{
		return metresPerSecond >= 1000 ? $"{metresPerSecond / 1000:F2} km/s" : $"{metresPerSecond:F1} m/s";
	}

	// =================================================================== helpers
	private static float Heading(Vector3 north, Vector3 direction, Vector3 up)
	{
		return Mathf.Repeat(Vector3.SignedAngle(north, direction, up), 360);
	}

	private float GroundHeight(Vector3 position, Vector3 up, float fallback)
	{
		Vector3 feet = position - up * 1f;
		return Physics.Raycast(feet + up * 0.5f, -up, out RaycastHit hit, 5000, _player.walkableMask, QueryTriggerInteraction.Ignore)
			? Mathf.Max(0, hit.distance - 0.5f)
			: fallback;
	}

	/// The medium around the suit and its pressure, amber when it can't be breathed; and in a gas, what it's made of
	private static void AddMediumRows(List<(string, bool)> lines, Surroundings.Conditions here)
	{
		lines.Add((Surroundings.Headline(here), !here.breathable));
		if (here.medium == Medium.Air || here.medium == Medium.Envelope)
		{
			lines.Add(($"  {Surroundings.FormatGases(here.gases)}", false));
		}
	}

	/// "+121 °C  sunlit": in vacuum, whether the sun is on it is what makes a surface hot or cold, so say which
	private static string SurfaceTemperature(Surroundings.Conditions c)
	{
		// Deep in a star the number climbs past any meaning; past 10,000 °C the gauge gives up (Majeric's wording)
		if (c.surfaceTemperature - 273.15f > 10000)
		{
			return "OMG! It's REALLY HOT OUT THERE!";
		}
		string temperature = Surroundings.FormatTemperature(c.surfaceTemperature);
		return c.medium == Medium.Vacuum && !c.inCabin ? $"{temperature}  {(c.sunlit ? "sunlit" : "in shadow")}" : temperature;
	}

	/// Beyond what a suit or hull is built for (roughly -170 °C to +150 °C)
	private static bool SurfaceTooHarsh(float kelvin)
	{
		return kelvin < 100 || kelvin > 425;
	}

	/// Air density relative to sea level (0..1) at a distance from a body's centre, from its atmosphere settings
	private static float AirDensity(CelestialBody body, float r)
	{
		CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
		if (!generator || generator.body == null || !generator.body.shading || !generator.body.shading.hasAtmosphere)
		{
			return 0;
		}

		AtmosphereSettings atmosphere = generator.body.shading.atmosphereSettings;
		if (!atmosphere)
		{
			return 0;
		}

		float bottom = atmosphere.baseRadius * generator.BodyScale;
		float top = atmosphere.AtmosphereRadius01 * generator.BodyScale;
		float h01 = Mathf.Clamp01((r - bottom) / (top - bottom));
		return Mathf.Exp(-h01 * atmosphere.densityFalloff) * (1 - h01);
	}

	/// Seconds until the sun crosses the local horizon on turning ground (a rotating planet or a spinning habitat)
	private static float NextSunCrossing(IRotatingFrame ground, Vector3 up, Vector3 toSun, bool sunIsUp)
	{
		Vector3 omega = ground.AngularVelocity;
		float rate = omega.magnitude;
		if (rate < 1e-5f)
		{
			return -1;
		}

		float period = 2 * Mathf.PI / rate;
		const int steps = 240;
		for (int i = 1; i <= steps; i++)
		{
			float t = period * i / steps;
			Vector3 turned = Quaternion.AngleAxis(rate * t * Mathf.Rad2Deg, omega) * up;
			if (Vector3.Dot(turned, toSun) > 0 != sunIsUp)
			{
				return t;
			}
		}

		return -1;
	}

	private static bool OnScreen(Vector2 p, Vector2 size)
	{
		return p.x > 0 && p.y > 0 && p.x < size.x && p.y < size.y;
	}

	/// The air's density (kg/m³) from its pressure and temperature, for air's molar mass (0.029 kg/mol)
	private static float AirDensity(Surroundings.Conditions air)
	{
		float kelvin = float.IsNaN(air.temperature) || air.temperature <= 0 ? 288 : air.temperature;
		return air.pressure * 101325f * 0.029f / (8.314f * kelvin);
	}

	/// How far the ground is under a point, towards the body's centre (NaN beyond 3 km): the first hit that isn't the
	/// flown craft itself
	private float HeightOverGround(Vector3 position, CelestialBody body)
	{
		Vector3 down = (body.Position - position).normalized;
		int hits = Physics.RaycastNonAlloc(position, down, GroundHits, 3000, ~0, QueryTriggerInteraction.Ignore);
		float nearest = float.NaN;
		for (int i = 0; i < hits; i++)
		{
			if (_ship && GroundHits[i].rigidbody == _ship.Rigidbody)
			{
				continue;
			}
			if (float.IsNaN(nearest) || GroundHits[i].distance < nearest)
			{
				nearest = GroundHits[i].distance;
			}
		}
		return nearest;
	}

	private static readonly RaycastHit[] GroundHits = new RaycastHit[16];

	public static string FormatDistance(float metres)
	{
		metres = Mathf.Abs(metres);
		return metres >= 1e6f ? $"{metres / 1e6f:F2} Mm" : metres >= 1e3f ? $"{metres / 1e3f:F1} km" : $"{metres:F1} m";
	}

	private static string FormatTime(float seconds)
	{
		return seconds >= 60 ? $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}" : $"{seconds:F0} s";
	}
}
