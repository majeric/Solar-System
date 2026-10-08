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

	[Tooltip("Steps the night-flying display (NightVision) through automatic, on and off while piloting")]
	public KeyCode nightKey = KeyCode.N;
	private readonly NightVision _night = new();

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

	// Tab opens the target list for this long (s), and keeps it open while held
	private const float ListSeconds = 3;
	private float _listUntil;
	private bool ListOpen => Time.unscaledTime < _listUntil || Input.GetKey(cycleKey);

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
		// A cat rescued: a message with the count (Majeric's HUD pass: instead of two rows on the suit panel)
		if (!Mathf.Approximately(CatRescue.LastRescueTime, _rescueSeen))
		{
			_rescueSeen = CatRescue.LastRescueTime;
			if (Time.time - _rescueSeen < 5)
			{
				ShowEvent($"Rescued a cat from {CatRescue.LastRescue}  ({CatRescue.Rescued} of {CatRescue.Total})", 5);
			}
		}
		if (Input.GetKeyDown(toggleKey))
		{
			_visible = !_visible;
		}

		if (Input.GetKeyDown(nightKey) && _ship && _ship.IsPiloted && Time.timeScale > 0)
		{
			ShowEvent(_night.Cycle());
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

			if (Input.GetKeyDown(cycleKey))
			{
				_listUntil = Time.unscaledTime + ListSeconds;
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
	private float _rescueSeen = float.NaN;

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
				DrawLights(ShipLights(_ship.Rigidbody.position), true);
			}
			else if (_ship && _ship.SeatedAt)
			{
				// The navigation station: its hologram draws itself; the autopilot's countdowns go along the top, and
				// the ship's lights only when one is out of the ordinary
				DrawStationBars();
				DrawLights(ShipLights(_ship.Rigidbody.position), true);
			}
			else if (_player && _player.gameObject.activeInHierarchy)
			{
				DrawHelmet();
			}
			DrawMessage(_canvas.Size);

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
	/// should have the associated countdowns of the autopilot"): when it turns, when it fires, for how long, in one bar
	/// at the top with the warp as a chip of key caps at its end. Returns the height for the next bar under it
	private float DrawAutopilotBar(float y)
	{
		NavAutopilot autopilot = _ship ? _ship.GetComponent<NavAutopilot>() : null;
		if (!autopilot || !NavPlan.Engaged || !autopilot.NextBurn(out double turnAt, out double fireAt, out double seconds))
		{
			return y;
		}
		string message;
		bool warn;
		double now = GameClock.Now;
		float size = NavPlan.Burns[0].DeltaV.magnitude;
		string more = NavPlan.Burns.Count > 1 ? $", then {NavPlan.Burns.Count - 1} more" : "";
		string lasts = seconds < 10 ? $"{seconds:F1}" : $"{seconds:F0}";
		switch (autopilot.Now)
		{
			case NavAutopilot.Phase.Firing:
				message = $"Autopilot: {autopilot.Status}{more}";
				warn = true;
				break;
			case NavAutopilot.Phase.Turning:
				message = $"Autopilot turning: burn in {NavHologram.FormatTime(System.Math.Max(0, fireAt - now))} for {lasts} s ({size:F1} m/s){more}";
				warn = true;
				break;
			default:
				message = $"Autopilot: turns in {NavHologram.FormatTime(System.Math.Max(0, turnAt - now))}, burns in {NavHologram.FormatTime(System.Math.Max(0, fireAt - now))} for {lasts} s ({size:F1} m/s){more}";
				warn = false;
				break;
		}

		// The warp drops by itself before the turn
		Vector2 at = new Vector2(_canvas.Size.x * 0.5f, y);
		if (TimeWarp.OnRails)
		{
			string reaching = TimeWarp.Achieved < TimeWarp.Factor * 0.9f ? $" (x{TimeWarp.Achieved:F0})" : "";
			DrawBar(at, $"{message}   warp x{TimeWarp.Factor}{reaching}", warn, (",", null), (".", null));
		}
		else if (TimeWarp.Blocked.Length == 0)
		{
			DrawBar(at, message, warn, (".", "warp"));
		}
		else
		{
			DrawBar(at, message, warn);
		}
		return y - HudLayout.BarStep;
	}

	/// Along the top at a station that draws no cockpit (engineering, navigation): the autopilot's bar
	private void DrawStationBars()
	{
		DrawAutopilotBar(_canvas.Size.y - HudLayout.BarsFromTop);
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

		DrawPanel(new Vector2(HudLayout.Column, size.y * 0.5f + 150), "Engineering", rows);
	}

	// =================================================================== helmet
	private void DrawHelmet()
	{
		Vector2 size = _canvas.Size;
		Vector3 position = _player.Rigidbody.position;
		Vector3 up = _player.transform.up;
		Surroundings.Conditions here = Surroundings.At(position);

		// Inside the ship's cabin, breathing its air: only the crosshair, the prompts and messages, and a light if
		// something's wrong (Majeric's HUD pass)
		bool cabin = here.inCabin && here.breathable;
		if (!cabin)
		{
			DrawVisorFrame(size);
		}

		// What we're standing on (or near): a spinning habitat's ring, else the body with the nearest surface
		SpinHabitat habitat = SpinHabitat.Containing(position, out _, out float habitatHeight);
		CelestialBody body = habitat ? habitat.Body : Ship.NearestSurface(position, out _);

		// Where on the ring: the region's name, and its story when you walk into it
		LandUse.Cell region = habitat ? FairWeatherTown.RegionAt(position) : null;
		if (region != null && region.id != _region)
		{
			_region = region.id;
			ShowEvent(region.narrative, 8);
		}

		// ---- compass: north is the body's axis (a habitat's spin axis), projected onto the ground; the ship and the sun
		// marked on it
		Vector3 northAxis = habitat ? habitat.Axis : (body ? body.transform.up : Vector3.forward);
		Vector3 north = Vector3.ProjectOnPlane(northAxis, up);
		if (north.sqrMagnitude < 1e-4f)
		{
			north = Vector3.ProjectOnPlane(Vector3.forward, up);
		}

		north.Normalize();
		Vector3 forward = Vector3.ProjectOnPlane(_cam.transform.forward, up).normalized;
		float heading = Heading(north, forward, up);
		List<(float bearing, string label, bool sun)> marks = new List<(float, string, bool)>();
		float shipDistance = _ship ? (_ship.transform.position - position).magnitude : 0;
		if (_ship && shipDistance > ShipMarkerFrom)
		{
			marks.Add((Heading(north, Vector3.ProjectOnPlane(_ship.transform.position - position, up).normalized, up), $"Ship {FormatDistance(shipDistance)}", false));
		}
		Vector3 toSun = _sun ? (_sun.Position - position).normalized : Vector3.zero;
		float elevation = Mathf.Asin(Mathf.Clamp(Vector3.Dot(toSun, up), -1, 1)) * Mathf.Rad2Deg;
		if (_sun && Vector3.ProjectOnPlane(toSun, up).sqrMagnitude > 1e-4f)
		{
			marks.Add((Heading(north, Vector3.ProjectOnPlane(toSun, up).normalized, up), null, true));
		}
		if (!cabin)
		{
			DrawCompass(size, heading, marks);
		}

		// ---- the place card (left): the body (and the habitat's region), then its gravity, the air and the next
		// sunset or sunrise on one line; the air's make-up only when it can't be breathed
		if (!cabin)
		{
			List<(string, bool)> lines = new List<(string, bool)>();
			if (region != null)
			{
				lines.Add((region.name, false));
			}
			List<string> facts = new List<string>();
			if (habitat)
			{
				float g = habitat.spinGravity * Mathf.Clamp01((habitat.floorRadius - habitatHeight) / habitat.floorRadius);
				facts.Add($"{g / 9.81f:F2} g spin");
			}
			else if (body)
			{
				float r = (position - body.Position).magnitude;
				facts.Add($"{Universe.gravitationalConstant * body.Mass / (r * r) / 9.81f:F2} g");
			}
			if (here.breathable)
			{
				facts.Add($"air {here.pressure:F2} atm");
			}
			IRotatingFrame turning = habitat ? habitat : RotatingFrame.Of(body);
			if (_sun && turning != null)
			{
				float next = NextSunCrossing(turning, up, toSun, elevation > 0);
				if (next >= 0)
				{
					facts.Add($"{(elevation > 0 ? "sunset" : "sunrise")} in {FormatTime(next)}");
				}
			}
			lines.Add((string.Join("   ", facts), false));
			if (!here.breathable)
			{
				AddMediumRows(lines, here);
				lines[lines.Count - 1] = (lines[lines.Count - 1].Item1, true);
			}
			DrawPanel(new Vector2(HudLayout.Column, HudLayout.SlotTopY(size)), body ? body.bodyName : "Space", lines);
		}

		// ---- suit, air and jetpack as lights (bottom left): amber with a reading when out of the ordinary, the jetpack
		// a bar while it's in use or refilling
		bool harsh = SurfaceTooHarsh(here.surfaceTemperature);
		float fuel = _player.JetpackFuel;
		List<(string, string, bool, bool, float)> lights = new List<(string, string, bool, bool, float)>
		{
			("Suit", harsh ? SurfaceTemperature(here) : null, harsh, true, -1),
			("Air", here.breathable ? null : Surroundings.Headline(here), !here.breathable, true, -1),
			("Jetpack", fuel < 0.2f ? $"{fuel:P0}" : null, fuel < 0.2f, _player.UsingJetpack, _player.UsingJetpack || fuel < 0.99f ? fuel : -1)
		};
		DrawLights(lights, cabin);

		// ---- how fast, only while flying or falling (by the crosshair, as in the cockpit)
		Vector3 reference = body ? body.VelocityAt(position) : Vector3.zero;
		Vector3 relative = _player.Rigidbody.linearVelocity - reference;
		float vertical = Vector3.Dot(relative, up);
		if (_player.UsingJetpack || !_player.Grounded && !_player.OnLadder && !_player.Swimming && vertical < -3)
		{
			float across = (relative - up * vertical).magnitude;
			DrawReadoutBox(size * 0.5f, true, across >= 100 ? $"{across:F0}" : $"{across:F1}", "m/s", "over the ground", $"{vertical:+0.0;-0.0} m/s up", vertical < -8);
		}

		// ---- the ship: the suit tracks only the ship (the planets and moons are the ship's business, in the cockpit).
		// In view, brackets round it; out of view, a chevron at the edge of the visor pointing the way
		if (_ship && shipDistance > ShipMarkerFrom && !cabin)
		{
			if (_canvas.WorldToCanvas(_cam, _ship.transform.position, out Vector2 shipPos) && OnScreen(shipPos, size))
			{
				_canvas.Brackets(new Rect(shipPos - new Vector2(12, 12), new Vector2(24, 24)), 6, line);
				_canvas.Text(shipPos + new Vector2(16, 4), $"Ship  {FormatDistance(shipDistance)}", HudLayout.Caption, text);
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
				_canvas.Text(tip - dir * 30 + new Vector2(-30, 4), "Ship", HudLayout.Caption, text);
			}
		}

		// ---- crosshair
		Vector2 centre = size * 0.5f;
		_canvas.Line(centre + new Vector2(-14, 0), centre + new Vector2(-5, 0), line);
		_canvas.Line(centre + new Vector2(5, 0), centre + new Vector2(14, 0), line);
		_canvas.Line(centre + new Vector2(0, -14), centre + new Vector2(0, -5), line);
		_canvas.Line(centre + new Vector2(0, 5), centre + new Vector2(0, 14), line);
	}

	// The ship is marked on foot beyond this far (m)
	private const float ShipMarkerFrom = 20;

	private void DrawVisorFrame(Vector2 size)
	{
		// Corner brackets, and faint curved edges like the rim of a visor
		float inset = 36f;
		_canvas.Brackets(new Rect(inset, inset, size.x - inset * 2, size.y - inset * 2), 40, line, 2);
		float r = size.y * 0.9f;
		_canvas.Arc(new Vector2(size.x * 0.5f + r - size.x * 0.475f, size.y * 0.5f), r, 160, 200, dim, 1.2f, 40);
		_canvas.Arc(new Vector2(size.x * 0.5f - r + size.x * 0.475f, size.y * 0.5f), r, -20, 20, dim, 1.2f, 40);
	}

	/// The heading strip along the top, with marks on it: the ship (named, with its distance) and the sun; a mark off
	/// the strip sits at its end, pointing the way
	private void DrawCompass(Vector2 size, float heading, List<(float bearing, string label, bool sun)> marks)
	{
		float centreX = size.x * 0.5f;
		float y = size.y - HudLayout.CompassFromTop;
		const float halfWidth = 260;
		const float pixelsPerDegree = 4;
		_canvas.Fill(new Rect(centreX - halfWidth - 10, y - 52, halfWidth * 2 + 20, 86), new Color(0.02f, 0.05f, 0.06f, 0.35f));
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
				_canvas.Text(new Vector2(x, y - 16), label, HudLayout.Caption, text, TextAnchor.UpperCenter);
			}
		}

		// The marks, under the scale
		foreach ((float bearing, string label, bool sun) in marks)
		{
			float offset = Mathf.DeltaAngle(heading, bearing) * pixelsPerDegree;
			bool off = Mathf.Abs(offset) > halfWidth;
			float x = centreX + Mathf.Clamp(offset, -halfWidth, halfWidth);
			Color colour = sun ? warning : line;
			Vector2 at = new Vector2(x, y - 38);
			if (sun)
			{
				_canvas.Circle(at, 5, colour, 1.5f);
				_canvas.Circle(at, 1.5f, colour, 3);
			}
			else if (off)
			{
				float way = Mathf.Sign(offset);
				_canvas.Line(at + new Vector2(way * 6, 0), at + new Vector2(-way * 2, 5), colour, 2);
				_canvas.Line(at + new Vector2(way * 6, 0), at + new Vector2(-way * 2, -5), colour, 2);
			}
			else
			{
				_canvas.Line(at + new Vector2(0, 6), at + new Vector2(-6, -4), colour, 1.5f);
				_canvas.Line(at + new Vector2(-6, -4), at + new Vector2(6, -4), colour, 1.5f);
				_canvas.Line(at + new Vector2(6, -4), at + new Vector2(0, 6), colour, 1.5f);
			}
			if (label != null)
			{
				_canvas.Text(at + new Vector2(off ? -Mathf.Sign(offset) * 10 : 10, 0), label, HudLayout.Caption, text, off && offset > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
			}
		}

		// Pointer and the heading itself
		_canvas.Line(new Vector2(centreX - 6, y + 10), new Vector2(centreX, y + 2), line);
		_canvas.Line(new Vector2(centreX + 6, y + 10), new Vector2(centreX, y + 2), line);
		_canvas.Text(new Vector2(centreX, y + 12), $"{Mathf.Repeat(heading, 360):000}°", HudLayout.Title, text, TextAnchor.LowerCenter);
	}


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

	/// A titled panel of rows, its top-left at topLeft, as tall as its rows need and at least HudLayout.PanelWidth wide, wider
	/// if a row needs it (a long target name ran past the edge); a right-hand panel grows leftwards. Returns its rectangle
	private Rect DrawPanel(Vector2 topLeft, string title, List<(string text, bool warn)> rows, bool alignRight = false)
	{
		float height = 40 + rows.Count * HudLayout.RowHeight + 8;
		float width = HudLayout.PanelWidth;
		width = Mathf.Max(width, TextWidth(title, HudLayout.Title) + 28);
		foreach ((string label, bool _) in rows)
		{
			width = Mathf.Max(width, TextWidth(label, HudLayout.Row) + 28);
		}
		float left = alignRight ? topLeft.x + HudLayout.PanelWidth - width : topLeft.x;
		Rect rect = new Rect(left, topLeft.y - height, width, height);
		_canvas.Panel(rect, line);
		float x = rect.xMin + 14;
		float y = rect.yMax - 12;
		_canvas.Text(new Vector2(x, y), title, HudLayout.Title, line, TextAnchor.UpperLeft);
		y -= 28;
		foreach ((string label, bool warn) in rows)
		{
			_canvas.Text(new Vector2(x, y), label, HudLayout.Row, warn ? warning : text, TextAnchor.UpperLeft);
			y -= HudLayout.RowHeight;
		}

		return rect;
	}

	/// Roughly how wide a line of the HUD's text is: IBM Plex Sans averages a little over half an em per character
	private static float TextWidth(string s, float size) => string.IsNullOrEmpty(s) ? 0 : s.Length * size * 0.56f;

	/// Brackets round a target in view; with its name and distance if named (the locked and aimed ones, crewmates)
	private void DrawTargetMarker(NavTarget other, Color colour, bool named = true)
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

		if (!named)
		{
			_canvas.Brackets(new Rect(centre - Vector2.one * half, Vector2.one * half * 2), Mathf.Max(5, half * 0.3f), colour);
			return;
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
		_canvas.Text(at, label, HudLayout.Caption, colour);
	}

	// =================================================================== cockpit
	private void DrawCockpit()
	{
		Vector2 size = _canvas.Size;
		Rigidbody rb = _ship.Rigidbody;
		Vector3 position = rb.position;
		Vector3 camPos = _cam.transform.position;

		// Flying at night: the synthetic view ahead (ground grid, obstacles, radar altitude) in its framed window under
		// the reticle, drawn before everything else
		if (_ship.IsPiloted)
		{
			_night.Draw(_canvas, _cam, _ship, _sun, line, warning);
		}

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

		// Looking through the telescope: its own view (Majeric's HUD pass: only the ring, the aimed body and charting)
		if (_telescope)
		{
			DrawTelescope(size);
			return;
		}

		// Frame
		_canvas.Brackets(new Rect(36, 36, size.x - 72, size.y - 72), 40, line, 2);

		// The one reference every speed is measured against (the nav ball's too)
		SpinHabitat habitat = SpinHabitat.Containing(position, out _, out float floorHeight);
		CelestialBody reference = Reference(position, out Vector3 referenceVelocity, out bool overGround);
		Vector3 relative = _ship.Velocity - referenceVelocity;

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
			DrawTargetMarker(target, dim, target.Kind == NavTargetKind.Crewmate);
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

		// ---- an unknown body under the reticle: the telescope station charts it
		if (_aimed != null && !Charts.IsCharted(_aimed))
		{
			string what = _aimed.Kind == NavTargetKind.Body ? "body" : "object";
			Vector2 at = centre + new Vector2(-120, -110);
			_canvas.Text(at, $"Unknown {what}", HudLayout.Row, text, TextAnchor.MiddleLeft);
			_canvas.KeyCap(at + new Vector2(TextWidth($"Unknown {what}", HudLayout.Row) + 12, 0), "2", "telescope", line);
		}

		// ---- the target card (left): what's locked, how far, how fast we're closing; Tab opens the list under it
		Rect card = DrawTargetCard(position, new Vector2(HudLayout.Column, HudLayout.SlotTopY(size)), overGround || !_ship.IsPiloted || _ship.AftView);
		if (ListOpen)
		{
			DrawTargetList(position, new Vector2(HudLayout.Column, card.yMin - 8));
		}

		// ---- how fast (left of the reticle) and how high (right of it); not in the docking view, whose panel has its own
		if (_ship.IsPiloted && !_ship.AftView)
		{
			DrawSpeedBox(centre, relative.magnitude, reference, overGround, habitat);
			if (!overGround && LockedTarget != null)
			{
				DrawTargetBox(centre, position);
			}
			else
			{
				DrawHeightBox(centre, position, relative, reference, habitat, floorHeight);
			}
		}

		// ---- the ship's systems as three lights (bottom left)
		DrawLights(ShipLights(position), false);

		// ---- the context slot (right): a dock's approach when near it; in the docking view, the docking panel
		if (LockedTarget is DockTarget dockTarget && !_ship.AftView && dockTarget.SurfaceDistance(position) < ApproachRange)
		{
			DrawApproachPanel(dockTarget, position, size);
		}

		// ---- the docking view's overlay
		if (_ship.AftView)
		{
			DrawDocking(size);
		}

		// ---- status bars (top): a warning first, then the autopilot, cruise, station keeping, a port in range
		List<(string, bool)> status = new List<(string, bool)>();
		if (_ship.CruiseEngaged)
		{
			status.Add(($"Cruise  x{_ship.CruiseMultiplier:F0}{(_ship.CruiseBraking ? "  auto-braking" : "")}", _ship.CruiseBraking));
		}

		if (_orbitTeleport && _orbitTeleport.StationKeeping)
		{
			status.Add((_orbitTeleport.StationKeepingText, true));
		}

		float y = size.y - HudLayout.BarsFromTop;
		if (_ship.IsPiloted && _night.Warning != null)
		{
			DrawBar(new Vector2(size.x * 0.5f, y), _night.Warning, true);
			y -= HudLayout.BarStep;
		}
		y = DrawAutopilotBar(y);
		foreach ((string message, bool warn) in status)
		{
			DrawBar(new Vector2(size.x * 0.5f, y), message, warn);
			y -= HudLayout.BarStep;
		}

		// An airlock port in range, or docked at one: the keys for the docking view, and out
		ShipDocking docking = ShipDocking.Instance;
		if (docking && docking.Nearby && !_ship.AftView)
		{
			AirlockPort port = docking.Nearby;
			if (port.Latched)
			{
				DrawBar(new Vector2(size.x * 0.5f, y), $"Docked at the {port.portName}", false, ("V", "docking view"), ("K", "undock"));
			}
			else
			{
				DrawBar(new Vector2(size.x * 0.5f, y), $"{port.portName} in range", false, ("V", "docking view"));
			}
		}

		// Entering or leaving air (the air of the nearest surface, whatever is locked)
		CelestialBody airOf = habitat ? habitat.Body : Ship.NearestSurface(position, out _);
		bool inAir = habitat ? habitat.InAir(position) : airOf && AirDensity(airOf, (position - airOf.Position).magnitude) > 0.001f;
		if (inAir != _wasInAir && airOf)
		{
			ShowEvent(inAir ? $"Entering {airOf.bodyName} atmosphere" : $"Leaving {airOf.bodyName} atmosphere");
			_wasInAir = inAir;
		}

	}

	/// The telescope's view: the ring round it, a crosshair, the aimed body named, charting progress on an unknown one,
	/// and the autopilot's bar
	private void DrawTelescope(Vector2 size)
	{
		Vector2 centre = size * 0.5f;
		_canvas.Circle(centre, size.y * 0.42f, dim, 1.2f);
		_canvas.Line(centre + new Vector2(-24, 0), centre + new Vector2(-8, 0), line);
		_canvas.Line(centre + new Vector2(8, 0), centre + new Vector2(24, 0), line);
		_canvas.Line(centre + new Vector2(0, -24), centre + new Vector2(0, -8), line);
		_canvas.Line(centre + new Vector2(0, 8), centre + new Vector2(0, 24), line);
		if (_aimed != null)
		{
			if (Charts.IsCharted(_aimed))
			{
				DrawTargetMarker(_aimed, _aimed == LockedTarget ? warning : text);
			}
			else
			{
				string what = _aimed.Kind == NavTargetKind.Body ? "body" : "object";
				float done = Mathf.Clamp01(_chartingFor / chartingTime);
				Vector2 at = centre + new Vector2(0, -70);
				_canvas.Text(at, $"Charting unknown {what}  {done:P0}", HudLayout.Title, text, TextAnchor.MiddleCenter);
				Rect bar = new Rect(centre.x - 100, at.y - 26, 200, 6);
				_canvas.Box(bar, dim, 1);
				_canvas.Fill(new Rect(bar.x, bar.y, bar.width * done, bar.height), line);
			}
		}
		DrawStationBars();
	}

	/// The message bar at the foot of the view, in every mode: what just happened (an atmosphere entered, a body
	/// charted, a region's story), or the orbit teleport's note
	private void DrawMessage(Vector2 size)
	{
		string note = _ship && _orbitTeleport ? _orbitTeleport.Message : null;
		if (note == null && Time.unscaledTime < _eventUntil)
		{
			note = _event;
		}

		if (note != null)
		{
			DrawBar(new Vector2(size.x * 0.5f, HudLayout.MessageY), note, true);
		}
	}

	/// The ship's systems as lights: the cabin's air, the hull's skin, the engines. Each reads only when out of the
	/// ordinary (bad air, a hull too hot or cold, the afterburner), amber; the full detail is at the engineering station
	private List<(string name, string reading, bool warn, bool on, float level)> ShipLights(Vector3 position)
	{
		List<(string, string, bool, bool, float)> lights = new List<(string, string, bool, bool, float)>();
		ShipCabin cabin = ShipCabin.Of(_ship);
		if (cabin)
		{
			Surroundings.Conditions inside = cabin.Conditions;
			lights.Add(("Cabin", inside.breathable ? null : Surroundings.Headline(inside), !inside.breathable, true, -1));
		}
		Surroundings.Conditions outside = Surroundings.Outside(position);
		bool harsh = SurfaceTooHarsh(outside.surfaceTemperature);
		lights.Add(("Hull", harsh ? SurfaceTemperature(outside) : null, harsh, true, -1));
		bool firing = _ship.ThrusterInput != Vector3.zero;
		lights.Add(("Engines", _ship.Afterburning ? "afterburner" : null, _ship.Afterburning, firing, -1));
		return lights;
	}


	/// A row of lights at the bottom left: a dot and a name each, amber with its reading when out of the ordinary, the
	/// dot filled while the system is working (the engines firing), and a bar for a level (0..1; negative for none).
	/// Only those out of the ordinary if onlyWarnings
	private void DrawLights(List<(string name, string reading, bool warn, bool on, float level)> lights, bool onlyWarnings)
	{
		float x = HudLayout.Column;
		foreach ((string name, string reading, bool warn, bool on, float level) in lights)
		{
			if (onlyWarnings && !warn)
			{
				continue;
			}
			string label = reading != null ? $"{name}  {reading}" : name;
			float width = 30 + TextWidth(label, HudLayout.Caption) + 10 + (level >= 0 ? 70 : 0);
			Rect rect = new Rect(x, HudLayout.LightsY - 13, width, 26);
			Color colour = warn ? warning : line;
			_canvas.Panel(rect, colour);
			Vector2 dot = new Vector2(x + 15, HudLayout.LightsY);
			_canvas.Circle(dot, 5, colour, 1.5f);
			if (on || warn)
			{
				_canvas.Circle(dot, 2, colour, 3);
			}
			_canvas.Text(new Vector2(x + 26, HudLayout.LightsY), label, HudLayout.Caption, warn ? warning : text, TextAnchor.MiddleLeft);
			if (level >= 0)
			{
				Rect bar = new Rect(rect.xMax - 72, HudLayout.LightsY - 3, 60, 6);
				_canvas.Box(bar, dim, 1);
				_canvas.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(level), bar.height), colour);
			}
			x += width + 8;
		}
	}

	// Within this far of the ground (m), or in its air, speeds are over the ground; beyond, round a body's centre
	private const float LowFlying = 2000;

	/// What every speed on the screen is measured against (one speed, one named reference): in a spinning habitat its
	/// floor; in a body's air or near its ground, the ground under the ship (its turning included); in space, the locked
	/// target's body, else the body pulling hardest, by its centre. The nav ball measures against it too
	public CelestialBody Reference(Vector3 position, out Vector3 velocity, out bool overGround)
	{
		overGround = true;
		SpinHabitat habitat = SpinHabitat.Containing(position, out _, out _);
		if (habitat)
		{
			velocity = habitat.Body.VelocityAt(position);
			return habitat.Body;
		}
		CelestialBody below = Ship.NearestSurface(position, out float surface);
		if (below && (surface < LowFlying || AirDensity(below, (position - below.Position).magnitude) > 0.001f))
		{
			velocity = below.VelocityAt(position);
			return below;
		}
		overGround = false;
		CelestialBody body = LockedBody ? LockedBody : Strongest(position);
		velocity = body ? body.Velocity : Vector3.zero;
		return body;
	}

	/// The body pulling hardest on a point
	public static CelestialBody Strongest(Vector3 at)
	{
		CelestialBody strongest = null;
		float most = 0f;
		if (NBodySimulation.Bodies == null)
		{
			return null;
		}
		foreach (CelestialBody body in NBodySimulation.Bodies)
		{
			if (!body)
			{
				continue;
			}
			float pull = body.Mass / Mathf.Max((body.Position - at).sqrMagnitude, 1);
			if (pull > most)
			{
				most = pull;
				strongest = body;
			}
		}
		return strongest;
	}


	/// A readout box by the reticle: a big number and its unit, a caption under them, and an optional second line;
	/// on the left of the reticle it's right-aligned towards it, on the right left-aligned
	private void DrawReadoutBox(Vector2 centre, bool left, string number, string unit, string caption, string second, bool secondWarn)
	{
		float x = left ? centre.x - HudLayout.BoxGap - HudLayout.BoxWidth : centre.x + HudLayout.BoxGap;
		Rect rect = new Rect(x, centre.y - HudLayout.BoxHeight * 0.5f - (second != null ? 10 : 0), HudLayout.BoxWidth, HudLayout.BoxHeight + (second != null ? 20 : 0));
		_canvas.Panel(rect, line);
		float edge = left ? rect.xMax - 12 : rect.xMin + 12;
		TextAnchor big = left ? TextAnchor.LowerRight : TextAnchor.LowerLeft;
		TextAnchor small = left ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
		float top = rect.yMax - 8;
		// The number, then its unit beside it in the caption's size
		float numberWidth = TextWidth(number, HudLayout.Big);
		float unitX = left ? edge : edge + numberWidth + 6;
		float numberX = left ? edge - TextWidth(unit, HudLayout.Row) - 6 : edge;
		_canvas.Text(new Vector2(numberX, top - 36), number, HudLayout.Big, text, big);
		_canvas.Text(new Vector2(unitX, top - 38), unit, HudLayout.Row, text, big);
		_canvas.Text(new Vector2(edge, top - 42), caption, HudLayout.Caption, line, small);
		if (second != null)
		{
			_canvas.Text(new Vector2(edge, top - 62), second, HudLayout.Row, secondWarn ? warning : text, small);
		}
	}

	/// How fast, against the reference, named: over the ground, over a habitat's floor, round a body
	private void DrawSpeedBox(Vector2 centre, float speed, CelestialBody reference, bool overGround, SpinHabitat habitat)
	{
		string number = speed >= 1000 ? $"{speed / 1000:F2}" : speed >= 100 ? $"{speed:F0}" : $"{speed:F1}";
		string unit = speed >= 1000 ? "km/s" : "m/s";
		string caption = !reference ? "" : habitat ? $"over {reference.bodyName}'s floor" : overGround ? "over the ground" : $"round {reference.bodyName}";
		DrawReadoutBox(centre, true, number, unit, caption, null, false);
	}

	/// How high: over the ground or water below (the night display's radar altitude) when it's within reach, over a
	/// habitat's floor, else above the reference's sea level; and the climb
	private void DrawHeightBox(Vector2 centre, Vector3 position, Vector3 relative, CelestialBody reference, SpinHabitat habitat, float floorHeight)
	{
		if (!reference)
		{
			return;
		}
		Vector3 up = (position - reference.Position).normalized;
		float climb = Vector3.Dot(relative, up);
		string caption;
		float height;
		bool sinking = false;
		if (habitat)
		{
			height = floorHeight;
			caption = "over the floor";
		}
		else if (!float.IsNaN(_night.Height))
		{
			height = _night.Height;
			climb = _night.Climb;
			sinking = _night.Sinking;
			caption = "over the surface";
		}
		else
		{
			height = (position - reference.Position).magnitude - reference.radius;
			caption = $"above {reference.bodyName}'s sea level";
		}
		string number = SplitDistance(height, out string unit);
		DrawReadoutBox(centre, false, number, unit, caption, $"{climb:+0.0;-0.0} m/s climb", sinking);
	}

	/// In space, the locked target's distance and how fast we're closing on it (against its own motion: a dock turns
	/// with its planet)
	private void DrawTargetBox(Vector2 centre, Vector3 position)
	{
		NavTarget t = LockedTarget;
		Vector3 r = position - t.Position;
		Vector3 v = _ship.Velocity - t.VelocityAt(position);
		float gap = t.SurfaceDistance(position);
		float closing = -Vector3.Dot(v, r.normalized);
		string number = SplitDistance(gap, out string unit);
		DrawReadoutBox(centre, false, number, unit, t.Kind == NavTargetKind.Body ? "to its surface" : "to the target", $"closing {FormatClosing(closing)}", closing > 0 && gap / Mathf.Max(closing, 0.1f) < 20);
	}

	/// A distance as a number and its unit, for the big readouts
	private static string SplitDistance(float metres, out string unit)
	{
		metres = Mathf.Abs(metres);
		if (metres >= 1e6f)
		{
			unit = "Mm";
			return $"{metres / 1e6f:F2}";
		}
		if (metres >= 1e3f)
		{
			unit = "km";
			return metres >= 1e4f ? $"{metres / 1e3f:F1}" : $"{metres / 1e3f:F2}";
		}
		unit = "m";
		return metres >= 10 ? $"{metres:F0}" : $"{metres:F1}";
	}

	/// The locked target in one small card: its name, how far it is and how fast we're closing on it (unless the box by
	/// the reticle shows them, in space), and for a body its gravity and day; a key cap for Tab. Nothing locked, "No
	/// target" and the key
	private Rect DrawTargetCard(Vector3 position, Vector2 topLeft, bool withDistance)
	{
		NavTarget t = LockedTarget;
		string name = t != null ? t.Name : "No target";
		string facts = t != null ? TargetFacts(t) : null;
		float cap = HudCanvas.KeyCapWidth("Tab", "next", HudLayout.Caption);
		float width = Mathf.Max(HudLayout.PanelWidth, TextWidth(name, HudLayout.Title) + cap + 44);
		float height = t == null ? 40 : 40 + (withDistance ? 26 : 0) + (facts != null ? 20 : 0);
		Rect rect = new Rect(topLeft.x, topLeft.y - height, width, height);
		_canvas.Panel(rect, line);
		float x = rect.xMin + 14;
		float y = rect.yMax - 12;
		_canvas.Text(new Vector2(x, y), name, HudLayout.Title, t != null ? warning : text, TextAnchor.UpperLeft);
		_canvas.KeyCap(new Vector2(rect.xMax - 12 - cap, y - 9), "Tab", "next", line);
		if (t == null)
		{
			return rect;
		}

		if (withDistance)
		{
			Vector3 r = position - t.Position;
			Vector3 v = _ship.Velocity - t.VelocityAt(position);
			float gap = t.SurfaceDistance(position);
			float closing = -Vector3.Dot(v, r.normalized);
			y -= 26;
			_canvas.Text(new Vector2(x, y), FormatDistance(gap), HudLayout.Row, text, TextAnchor.UpperLeft);
			_canvas.Text(new Vector2(x + 110, y), $"closing {FormatClosing(closing)}", HudLayout.Row, closing > 0 && gap / Mathf.Max(closing, 0.1f) < 20 ? warning : text, TextAnchor.UpperLeft);
		}
		if (facts != null)
		{
			_canvas.Text(new Vector2(x, y - 22), facts, HudLayout.Caption, line, TextAnchor.UpperLeft);
		}
		return rect;
	}

	/// What's worth knowing about a target before going there: a body's gravity and day, a place's size
	private static string TargetFacts(NavTarget t)
	{
		CelestialBody body = t.Kind == NavTargetKind.Body ? t.Body : null;
		if (!body)
		{
			return t.Kind == NavTargetKind.Rock ? $"{FormatDistance(t.Radius * 2)} across" : null;
		}
		string gravity = body.TryGetComponent(out SpinHabitat spin) ? $"{spin.spinGravity / 9.81f:F2} g spin" : $"{body.surfaceGravity / 9.81f:F2} g";
		return body.TryGetComponent(out PlanetRotation rotation) && !float.IsInfinity(rotation.Period)
			? $"{gravity}   day {FormatTime(Mathf.Abs(rotation.Period))}"
			: gravity;
	}

	/// Closing speed with its sign: one decimal under 100 m/s, km/s from 1,000
	private static string FormatClosing(float metresPerSecond)
	{
		return Mathf.Abs(metresPerSecond) >= 1000 ? $"{metresPerSecond / 1000:+0.00;-0.00} km/s" : Mathf.Abs(metresPerSecond) >= 100 ? $"{metresPerSecond:+0;-0} m/s" : $"{metresPerSecond:+0.0;-0.0} m/s";
	}

	private const int MostListRows = 12;

	/// The charted targets, opened by Tab for a few seconds (and while it's held): each planet with its moons and
	/// places under it, the belt's hills as one entry, distances in a column, the locked one amber
	private void DrawTargetList(Vector3 position, Vector2 topLeft)
	{
		List<(string name, float distance, bool locked, int depth)> rows = ListRows(position);
		int unknown = NavTargets.All.Count(t => Charts.ChartedOnItsOwn(t) && !Charts.IsCharted(t));
		int shown = Mathf.Min(rows.Count, MostListRows);
		bool more = rows.Count > shown;
		float width = HudLayout.PanelWidth;
		for (int i = 0; i < shown; i++)
		{
			width = Mathf.Max(width, TextWidth(rows[i].name, HudLayout.Row) + rows[i].depth * 16 + 120);
		}
		int captions = (unknown > 0 ? 1 : 0) + (more ? 1 : 0) + 1;
		float height = 12 + shown * HudLayout.RowHeight + captions * 20 + 8;
		Rect rect = new Rect(topLeft.x, topLeft.y - height, width, height);
		_canvas.Panel(rect, line);
		float y = rect.yMax - 10;
		for (int i = 0; i < shown; i++)
		{
			(string name, float distance, bool locked, int depth) = rows[i];
			Color colour = locked ? warning : text;
			_canvas.Text(new Vector2(rect.xMin + 14 + depth * 16, y), name, HudLayout.Row, colour, TextAnchor.UpperLeft);
			_canvas.Text(new Vector2(rect.xMax - 14, y), FormatDistance(distance), HudLayout.Row, colour, TextAnchor.UpperRight);
			y -= HudLayout.RowHeight;
		}
		y -= 2;
		if (more)
		{
			_canvas.Text(new Vector2(rect.xMin + 14, y), $"and {rows.Count - shown} more", HudLayout.Caption, line, TextAnchor.UpperLeft);
			y -= 20;
		}
		if (unknown > 0)
		{
			_canvas.Text(new Vector2(rect.xMin + 14, y), $"{unknown} uncharted: the telescope station charts them", HudLayout.Caption, line, TextAnchor.UpperLeft);
			y -= 20;
		}
		_canvas.Text(new Vector2(rect.xMin + 14, y), "Click a marker to lock it", HudLayout.Caption, line, TextAnchor.UpperLeft);
	}

	/// The list's rows: groups in order of their nearest member, a planet first and its moons and places under it
	private List<(string name, float distance, bool locked, int depth)> ListRows(Vector3 position)
	{
		List<NavTarget> tops = new List<NavTarget>();
		Dictionary<NavTarget, List<NavTarget>> children = new Dictionary<NavTarget, List<NavTarget>>();
		NavTarget belt = null;
		int hills = 0;
		foreach (NavTarget t in _byDistance)
		{
			if (t.Kind == NavTargetKind.Rock)
			{
				hills++;
				if (belt == null)
				{
					belt = t;
					tops.Add(t);
				}
				continue;
			}
			NavTarget top = GroupOf(t);
			if (!children.ContainsKey(top))
			{
				children[top] = new List<NavTarget>();
				tops.Add(top);
			}
			if (top != t)
			{
				children[top].Add(t);
			}
		}

		List<(string, float, bool, int)> rows = new List<(string, float, bool, int)>();
		foreach (NavTarget top in tops)
		{
			if (top == belt)
			{
				bool beltLocked = LockedTarget != null && LockedTarget.Kind == NavTargetKind.Rock;
				rows.Add(($"Asteroid belt  ({hills} hills)", belt.SurfaceDistance(position), beltLocked, 0));
				if (beltLocked)
				{
					rows.Add((LockedTarget.Name, LockedTarget.SurfaceDistance(position), true, 1));
				}
				continue;
			}
			rows.Add((top.Name, top.SurfaceDistance(position), top == LockedTarget, 0));
			foreach (NavTarget child in children[top])
			{
				rows.Add((child.Name, child.SurfaceDistance(position), child == LockedTarget, 1));
			}
		}
		return rows;
	}

	/// The listed target a target is grouped under: a moon's planet (a moon of a moon's too), a place's body (when
	/// they're listed), else itself
	private NavTarget GroupOf(NavTarget t)
	{
		CelestialBody parent = t.Kind == NavTargetKind.Body ? HillParent(t.Body) : t.Kind == NavTargetKind.Crewmate ? null : t.Body;
		NavTarget group = t;
		for (int depth = 0; depth < 3 && parent; depth++)
		{
			NavTarget above = NavTargets.Of(parent);
			if (_byDistance.Contains(above))
			{
				group = above;
			}
			parent = HillParent(parent);
		}
		return group;
	}

	/// The planet a moon belongs to: the heavier body whose Hill sphere it's in (the sun's own planets have none)
	private CelestialBody HillParent(CelestialBody body)
	{
		if (!body || !_sun)
		{
			return null;
		}
		CelestialBody best = null;
		float bestHill = float.MaxValue;
		foreach (CelestialBody other in NBodySimulation.Bodies)
		{
			if (!other || other == body || other == _sun || other.Mass <= body.Mass)
			{
				continue;
			}
			float hill = (other.Position - _sun.Position).magnitude * Mathf.Pow(other.Mass / (3 * _sun.Mass), 1f / 3);
			if ((body.Position - other.Position).magnitude < hill && hill < bestHill)
			{
				best = other;
				bestHill = hill;
			}
		}
		return best;
	}

	// A locked dock's approach panel shows this near it (m)
	private const float ApproachRange = 2000;

	/// Coming in to a dock: how fast we drift across its line, where we are on its line, how to come in, and the pull
	/// there (its distance and closing are on the card), in the context slot on the right
	private void DrawApproachPanel(DockTarget dock, Vector3 position, Vector2 size)
	{
		Vector3 r = position - dock.Position;
		Vector3 v = _ship.Velocity - dock.VelocityAt(position);
		List<(string, bool)> rows = new List<(string, bool)>
		{
			($"Drift  {Vector3.ProjectOnPlane(v, r.normalized).magnitude:F1} m/s across", false)
		};
		AirlockPort port = dock.Port;
		if (port)
		{
			// How far out along the airlock's line the ship is, and how far off that line (the approach is along it)
			Vector3 outward = port.Rotation * Vector3.forward;
			float along = Vector3.Dot(position - port.Position, outward);
			float off = Vector3.ProjectOnPlane(position - port.Position, outward).magnitude;
			rows.Add(($"Out from the airlock  {FormatDistance(along)}", along < 0));
			rows.Add(($"Off its line  {FormatDistance(off)}", false));
			rows.Add(($"Hold {DockTarget.HoldOut:F0} m out, tail to the airlock", false));
		}
		if (dock.Elevator)
		{
			rows.Add(($"Pull at the station  {dock.Elevator.DockPull / 9.81f:F2} g", false));
		}
		DrawPanel(new Vector2(HudLayout.Right(size) - HudLayout.PanelWidth, HudLayout.SlotTopY(size)), "Approach", rows, true);
	}

	/// The docking view (V): the camera looks aft from the iris door along its line, so the view's centre is the iris.
	/// The port's collar end is ringed where it is, teal when the ship is lined up closely enough for the collar to
	/// latch and amber until then, with a tick for the port's up; a line from the centre shows which way to move. The
	/// panel reads the ship against the port in the station's turning frame
	private void DrawDocking(Vector2 size)
	{
		ShipDocking docking = ShipDocking.Instance;
		AirlockPort port = docking ? docking.Nearby : null;
		Vector2 centre = size * 0.5f;
		Rect slot = new Rect(HudLayout.Right(size) - HudLayout.ContextWidth, 0, HudLayout.ContextWidth, HudLayout.SlotTopY(size));
		if (!port)
		{
			Rect empty = new Rect(slot.xMin, slot.yMax - 70, HudLayout.ContextWidth, 70);
			_canvas.Panel(empty, warning);
			_canvas.Text(new Vector2(empty.xMin + 14, empty.yMax - 12), "No airlock port in range", HudLayout.Title, warning, TextAnchor.UpperLeft);
			_canvas.KeyCap(new Vector2(empty.xMin + 14, empty.yMax - 52), "V", "cockpit view", line);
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

		// What to do now, as the title; then six gauges, each ticked inside the capture window (the tolerances are the
		// ticks); the keys as key caps. The dock's own panel folds into this one
		(string title, bool warn) = port.Now switch
		{
			AirlockPort.State.Capturing => ($"Captured: drawing in  {port.Progress * 100:F0}%", true),
			AirlockPort.State.Latched => ("Docked: collar latched", false),
			AirlockPort.State.Retracting => ("Collar retracting", true),
			_ => !port.Armed ? ("Released: move clear to dock again", true)
				: aligned ? _ship.HasThrustInput ? ("In the window: thrusters off", true) : ("In the window: capturing", false)
				: ("Bring the tail to the collar", true)
		};
		List<(string label, string value, bool ok)> gauges = new List<(string, string, bool)>();
		if (port.Now == AirlockPort.State.Idle)
		{
			gauges.Add(("Gap", $"{r.gap:F2} m", r.gap <= port.reach && r.gap >= -0.05f));
			gauges.Add(("Closing", $"{r.closing:+0.00;-0.00} m/s", Mathf.Abs(r.closing) <= port.closingTolerance));
			gauges.Add(("Offset", $"{Side(r.offset.x, "right", "left")}  {Side(r.offset.y, "up", "down")}", r.offset.magnitude <= port.lateralTolerance));
			gauges.Add(("Drift", $"{r.drift.magnitude:F2} m/s", r.drift.magnitude <= port.driftTolerance));
			gauges.Add(("Angle", $"{r.angle:F1}°", r.angle <= port.angleTolerance));
			gauges.Add(("Roll", $"{r.roll:+0.0;-0.0}°", Mathf.Abs(r.roll) <= port.angleTolerance));
		}

		float height = 58 + gauges.Count * HudLayout.RowHeight + 38;
		Rect rect = new Rect(slot.xMin, slot.yMax - height, HudLayout.ContextWidth, height);
		_canvas.Panel(rect, warn ? warning : line);
		float x = rect.xMin + 14;
		float y = rect.yMax - 12;
		_canvas.Text(new Vector2(x, y), port.portName, HudLayout.Caption, line, TextAnchor.UpperLeft);
		_canvas.Text(new Vector2(x, y - 18), title, HudLayout.Title, warn ? warning : text, TextAnchor.UpperLeft);
		y -= 46;
		foreach ((string label, string value, bool ok) in gauges)
		{
			_canvas.Text(new Vector2(x, y), label, HudLayout.Row, line, TextAnchor.UpperLeft);
			_canvas.Text(new Vector2(rect.xMax - 40, y), value, HudLayout.Row, ok ? text : warning, TextAnchor.UpperRight);
			if (ok)
			{
				Vector2 tick = new Vector2(rect.xMax - 30, y - 12);
				_canvas.Line(tick, tick + new Vector2(4, -4), line, 2);
				_canvas.Line(tick + new Vector2(4, -4), tick + new Vector2(13, 6), line, 2);
			}
			y -= HudLayout.RowHeight;
		}

		float keys = rect.yMin + 20;
		float at = x + _canvas.KeyCap(new Vector2(x, keys), "V", "cockpit view", line) + 18;
		if (port.Now == AirlockPort.State.Idle)
		{
			at += _canvas.KeyCap(new Vector2(at, keys), "WASD", null, line) + 4;
			at += _canvas.KeyCap(new Vector2(at, keys), "Space", null, line) + 4;
			_canvas.KeyCap(new Vector2(at, keys), "Shift", "thrust", line);
		}
		else
		{
			_canvas.KeyCap(new Vector2(at, keys), "K", "undock", line);
		}
	}


	private static string Side(float value, string positive, string negative)
	{
		return Mathf.Abs(value) < 0.005f ? $"0.00 m" : $"{Mathf.Abs(value):F2} m {(value > 0 ? positive : negative)}";
	}

	/// A bar of one line at the top or foot of the view, centred, with key caps after its text if given
	private void DrawBar(Vector2 centre, string message, bool warn, params (string key, string action)[] keys)
	{
		float caps = 0;
		foreach ((string key, string action) in keys)
		{
			caps += 16 + HudCanvas.KeyCapWidth(key, action);
		}
		float textWidth = message.Length * 8.5f;
		float width = Mathf.Max(260, textWidth + caps + 40);
		Rect rect = new Rect(centre.x - width * 0.5f, centre.y - 13, width, 26);
		_canvas.Panel(rect, warn ? warning : line);
		if (keys.Length == 0)
		{
			_canvas.Text(centre, message, HudLayout.Row, warn ? warning : text, TextAnchor.MiddleCenter);
			return;
		}
		float x = centre.x - (textWidth + caps) * 0.5f;
		_canvas.Text(new Vector2(x, centre.y), message, HudLayout.Row, warn ? warning : text, TextAnchor.MiddleLeft);
		x += textWidth;
		foreach ((string key, string action) in keys)
		{
			x += 16;
			x += _canvas.KeyCap(new Vector2(x, centre.y), key, action, warn ? warning : line);
		}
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

	// =================================================================== helpers
	private static float Heading(Vector3 north, Vector3 direction, Vector3 up)
	{
		return Mathf.Repeat(Vector3.SignedAngle(north, direction, up), 360);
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
