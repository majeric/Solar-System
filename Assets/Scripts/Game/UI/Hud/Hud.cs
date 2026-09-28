using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// The heads-up display: a helmet visor on foot, a cockpit display while piloting. Semi-transparent teal lines with
/// their own glow (see HudCanvas), amber for anything needing attention. Everything shown is read from the
/// simulation: gravity, air, the sun, speeds, fuel, the bodies around you.
/// H hides and shows it.
public class Hud : MonoBehaviour
{
	public static Hud Instance { get; private set; }

	public Shader lineShader;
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
	private Autopilot _autopilot;
	private OrbitTeleport _orbitTeleport;
	private CelestialBody _aimed;
	private readonly List<CelestialBody> _byDistance = new();
	private string _event;
	private float _eventUntil;
	private bool _wasInAir;
	private readonly List<Rect> _labels = new();

	[Header("Target lock")]
	[Tooltip("Tab cycles the lock through the bodies, nearest first")]
	public KeyCode cycleKey = KeyCode.Tab;

	/// The body the ship's display is locked on (click it, or Tab through the list); the autopilot flies to it
	public CelestialBody LockedBody { get; private set; }

	private void Awake()
	{
		Instance = this;
		var canvasObject = new GameObject("HUD Canvas");
		canvasObject.transform.SetParent(transform, false);
		canvasObject.SetActive(false);
		_canvas = canvasObject.AddComponent<HudCanvas>();
		_canvas.lineShader = lineShader;
		canvasObject.SetActive(true);
	}

	private void Start()
	{
		_player = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
		_ship = FindAnyObjectByType<Ship>();
		if (_ship)
		{
			_autopilot = _ship.GetComponent<Autopilot>();
			_orbitTeleport = _ship.GetComponent<OrbitTeleport>();
		}
		foreach (var body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				_sun = body;
			}
		}

		// Draw after the floating origin has moved, like the old ship HUD, so markers don't jump when it shifts
		var endless = FindAnyObjectByType<EndlessManager>();
		if (endless)
		{
			endless.PostFloatingOriginUpdate += Draw;
		}
	}

	private void Update()
	{
		if (Input.GetKeyDown(toggleKey))
		{
			_visible = !_visible;
		}

		// Target lock, while piloting: click the aimed body to lock or unlock it, Tab to step through the list
		if (_ship && _ship.IsPiloted && Time.timeScale > 0)
		{
			if (Input.GetMouseButtonDown(0) && _aimed)
			{
				LockedBody = LockedBody == _aimed ? null : _aimed;
			}

			if (Input.GetKeyDown(cycleKey) && _byDistance.Count > 0)
			{
				var index = LockedBody ? _byDistance.IndexOf(LockedBody) : -1;
				LockedBody = _byDistance[(index + 1) % _byDistance.Count];
			}
		}
	}

	private int _region = -1;

	/// Show a short message on the HUD's message bar
	public void ShowEvent(string message, float seconds = 3)
	{
		_event = message;
		_eventUntil = Time.unscaledTime + seconds;
	}

	private void Draw()
	{
		_canvas.Begin();
		_labels.Clear();
		_cam = Camera.main;
		if (_visible && _cam && Time.timeScale > 0)
		{
			if (_ship && _ship.IsPiloted)
			{
				DrawCockpit();
			}
			else if (_player && _player.gameObject.activeInHierarchy)
			{
				DrawHelmet();
			}
		}

		_canvas.End();
	}

	// =================================================================== helmet
	private void DrawHelmet()
	{
		var size = _canvas.Size;
		var position = _player.Rigidbody.position;
		var up = _player.transform.up;

		DrawVisorFrame(size);

		// What we're standing on (or near): a spinning habitat's ring, else the body with the nearest surface
		var habitat = SpinHabitat.Containing(position, out var habitatUp, out var habitatHeight);
		CelestialBody body = habitat ? habitat.Body : Ship.NearestSurface(position, out _);

		// ---- compass: north is the body's axis (a habitat's spin axis), projected onto the ground
		var northAxis = habitat ? habitat.Axis : (body ? body.transform.up : Vector3.forward);
		var north = Vector3.ProjectOnPlane(northAxis, up);
		if (north.sqrMagnitude < 1e-4f)
		{
			north = Vector3.ProjectOnPlane(Vector3.forward, up);
		}

		north.Normalize();
		var forward = Vector3.ProjectOnPlane(_cam.transform.forward, up).normalized;
		var heading = Heading(north, forward, up);
		DrawCompass(size, heading);

		// ---- environment panel (left)
		var lines = new List<(string, bool)>();
		if (body)
		{
			lines.Add((body.bodyName, false));
		}

		if (habitat)
		{
			var g = habitat.spinGravity * Mathf.Clamp01((habitat.floorRadius - habitatHeight) / habitat.floorRadius);
			lines.Add(($"Gravity  {g / 9.81f:F2} g  (spin)", false));
			var inAir = habitat.InAir(position);
			lines.Add((inAir ? "Air  breathable" : "Air  none: vacuum", !inAir));
			lines.Add(($"Altitude  {FormatDistance(GroundHeight(position, up, habitatHeight))}", false));

			// Where on the ring: the region's name, and its story when you walk into it
			var region = FairWeather.FairWeatherTown.RegionAt(position);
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
			var r = (position - body.Position).magnitude;
			var g = Universe.gravitationalConstant * body.Mass / (r * r);
			lines.Add(($"Gravity  {g / 9.81f:F2} g  ({g:F1} m/s²)", false));
			var air = AirDensity(body, r);
			lines.Add((air > 0.001f ? $"Air  {air * 100:F0}% density" : "Air  none: vacuum", air <= 0.001f));
			lines.Add(($"Altitude  {FormatDistance(GroundHeight(position, up, r - body.radius))}", false));
		}

		if (_sun)
		{
			var toSun = (_sun.Position - position).normalized;
			var elevation = Mathf.Asin(Mathf.Clamp(Vector3.Dot(toSun, up), -1, 1)) * Mathf.Rad2Deg;
			lines.Add(($"Sun  {elevation:F0}° {(elevation > 0 ? "above" : "below")} horizon", false));
			var turning = habitat ? habitat : RotatingFrame.Of(body) as IRotatingFrame;
			if (turning != null)
			{
				var next = NextSunCrossing(turning, up, toSun, elevation > 0);
				if (next >= 0)
				{
					lines.Add(($"{(elevation > 0 ? "Sunset" : "Sunrise")}  in {FormatTime(next)}", false));
				}
			}
		}

		DrawPanel(new Vector2(PanelInset, size.y * 0.5f + 110), "Environment", lines);

		// ---- suit panel (right)
		var suit = new List<(string, bool)>();
		var reference = body ? body.VelocityAt(position) : Vector3.zero;
		var relative = _player.Rigidbody.linearVelocity - reference;
		var vertical = Vector3.Dot(relative, up);
		suit.Add(($"Speed  {(relative - up * vertical).magnitude:F1} m/s", false));
		suit.Add(($"Vertical  {vertical:+0.0;-0.0} m/s", false));
		suit.Add(("Jetpack", _player.JetpackFuel < 0.2f));
		if (_ship)
		{
			var toShip = _ship.transform.position - position;
			var bearing = Heading(north, Vector3.ProjectOnPlane(toShip, up).normalized, up);
			suit.Add(($"Ship  {FormatDistance(toShip.magnitude)}  bearing {bearing:000}°", false));
		}

		var suitRect = DrawPanel(new Vector2(size.x - PanelInset - PanelWidth, size.y * 0.5f + 110), "Suit", suit);
		// Jetpack fuel bar, on the third row
		var bar = new Rect(suitRect.xMin + 110, RowTop(suitRect, 2) - 14, 140, 8);
		_canvas.Box(bar, dim, 1);
		_canvas.Fill(new Rect(bar.x, bar.y, bar.width * _player.JetpackFuel, bar.height), _player.JetpackFuel < 0.2f ? warning : line);

		// ---- markers: other bodies in view, the sun, and the ship
		foreach (var other in NBodySimulation.Bodies)
		{
			if (other == body)
			{
				continue;
			}

			DrawBodyMarker(other, other == _sun ? warning : text);
		}

		if (_ship && _canvas.WorldToCanvas(_cam, _ship.transform.position, out var shipPos) && OnScreen(shipPos, size))
		{
			var d = (_ship.transform.position - position).magnitude;
			if (d > 20)
			{
				_canvas.Brackets(new Rect(shipPos - new Vector2(12, 12), new Vector2(24, 24)), 6, line);
				_canvas.Text(shipPos + new Vector2(16, 4), $"Ship  {FormatDistance(d)}", 15, text);
			}
		}

		// ---- crosshair
		var centre = size * 0.5f;
		_canvas.Line(centre + new Vector2(-14, 0), centre + new Vector2(-5, 0), line);
		_canvas.Line(centre + new Vector2(5, 0), centre + new Vector2(14, 0), line);
		_canvas.Line(centre + new Vector2(0, -14), centre + new Vector2(0, -5), line);
		_canvas.Line(centre + new Vector2(0, 5), centre + new Vector2(0, 14), line);
	}

	private void DrawVisorFrame(Vector2 size)
	{
		// Corner brackets, and faint curved edges like the rim of a visor
		var inset = 36f;
		_canvas.Brackets(new Rect(inset, inset, size.x - inset * 2, size.y - inset * 2), 40, line, 2);
		var r = size.y * 0.9f;
		_canvas.Arc(new Vector2(size.x * 0.5f + r - size.x * 0.475f, size.y * 0.5f), r, 160, 200, dim, 1.2f, 40);
		_canvas.Arc(new Vector2(size.x * 0.5f - r + size.x * 0.475f, size.y * 0.5f), r, -20, 20, dim, 1.2f, 40);
	}

	private void DrawCompass(Vector2 size, float heading)
	{
		var centreX = size.x * 0.5f;
		var y = size.y - 70;
		const float halfWidth = 260;
		const float pixelsPerDegree = 4;
		_canvas.Fill(new Rect(centreX - halfWidth - 10, y - 36, halfWidth * 2 + 20, 70), new Color(0.02f, 0.05f, 0.06f, 0.35f));
		_canvas.Line(new Vector2(centreX - halfWidth, y), new Vector2(centreX + halfWidth, y), dim, 1);
		for (var tick = Mathf.Floor((heading - 70) / 5) * 5; tick <= heading + 70; tick += 5)
		{
			var x = centreX + Mathf.DeltaAngle(heading, tick) * pixelsPerDegree;
			if (Mathf.Abs(x - centreX) > halfWidth)
			{
				continue;
			}

			var h = Mathf.Repeat(tick, 360);
			var major = Mathf.Approximately(h % 30, 0);
			_canvas.Line(new Vector2(x, y), new Vector2(x, y - (major ? 12 : 6)), major ? line : dim, 1.2f);
			if (major)
			{
				var label = h switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => $"{h:0}" };
				_canvas.Text(new Vector2(x, y - 16), label, 14, text, TextAlignmentOptions.Top);
			}
		}

		// Pointer and the heading itself
		_canvas.Line(new Vector2(centreX - 6, y + 10), new Vector2(centreX, y + 2), line);
		_canvas.Line(new Vector2(centreX + 6, y + 10), new Vector2(centreX, y + 2), line);
		_canvas.Text(new Vector2(centreX, y + 12), $"{Mathf.Repeat(heading, 360):000}°", 16, text, TextAlignmentOptions.Bottom);
	}

	private const float PanelInset = 130;
	private const float PanelWidth = 290;
	private const float RowHeight = 24;

	/// A titled panel of rows, its top-left at topLeft, as tall as its rows need; returns its rectangle
	private Rect DrawPanel(Vector2 topLeft, string title, List<(string text, bool warn)> rows)
	{
		var height = 40 + rows.Count * RowHeight + 8;
		var rect = new Rect(topLeft.x, topLeft.y - height, PanelWidth, height);
		_canvas.Panel(rect, line);
		var x = rect.xMin + 14;
		var y = rect.yMax - 12;
		_canvas.Text(new Vector2(x, y), title, 16, line, TextAlignmentOptions.TopLeft);
		y -= 28;
		foreach (var (label, warn) in rows)
		{
			_canvas.Text(new Vector2(x, y), label, 15, warn ? warning : text, TextAlignmentOptions.TopLeft);
			y -= RowHeight;
		}

		return rect;
	}

	/// Top of a panel row (0 = first row under the title)
	private static float RowTop(Rect panel, int row)
	{
		return panel.yMax - 40 - row * RowHeight;
	}

	private void DrawBodyMarker(CelestialBody other, Color colour)
	{
		var toBody = other.Position - _cam.transform.position;
		var distance = toBody.magnitude;
		if (!_canvas.WorldToCanvas(_cam, other.Position, out var centre) || !OnScreen(centre, _canvas.Size))
		{
			return;
		}

		// Brackets around the body's disc (never smaller than a small box)
		var angularRadius = Mathf.Asin(Mathf.Clamp01(other.radius / distance));
		var pixelRadius = angularRadius / (_cam.fieldOfView * Mathf.Deg2Rad * 0.5f) * _canvas.Size.y * 0.5f;
		var half = Mathf.Max(pixelRadius * 1.15f, 10);
		if (half > _canvas.Size.y * 0.4f)
		{
			return;   // it fills the view; brackets would only get in the way
		}

		// Distant bodies often line up: skip any whose label would overlap one already drawn, except the ones
		// we're locked on or aiming at, which always show
		var label = $"{other.bodyName}  {FormatDistance(distance - other.radius)}";
		var at = centre + new Vector2(half + 6, half * 0.3f);
		var box = new Rect(centre.x - half, at.y - 4, half * 2 + label.Length * 8 + 14, 24);
		var important = other == LockedBody || other == _aimed;
		if (!important)
		{
			foreach (var taken in _labels)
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
		var size = _canvas.Size;
		var rb = _ship.Rigidbody;
		var position = rb.position;
		var camPos = _cam.transform.position;

		// Frame
		_canvas.Brackets(new Rect(36, 36, size.x - 72, size.y - 72), 40, line, 2);

		// The bodies, nearest surface first (for the list and Tab), and the one we're aiming at
		_byDistance.Clear();
		_byDistance.AddRange(NBodySimulation.Bodies);
		_byDistance.Sort((a, b) => ((a.Position - position).magnitude - a.radius).CompareTo((b.Position - position).magnitude - b.radius));
		_aimed = FindAimedBody();

		// Reference for speeds: the locked body, else a habitat we're in, else the nearest surface
		var habitat = SpinHabitat.Containing(position, out _, out _);
		var reference = LockedBody ? LockedBody : habitat ? habitat.Body : Ship.NearestSurface(position, out _);
		var relative = _ship.Velocity - (reference ? reference.VelocityAt(position) : Vector3.zero);

		// ---- markers on every body in view: the locked one amber, the aimed one brighter, the rest dim (nearest first)
		if (LockedBody)
		{
			DrawBodyMarker(LockedBody, warning);
		}

		if (_aimed && _aimed != LockedBody)
		{
			DrawBodyMarker(_aimed, text);
		}

		foreach (var body in _byDistance)
		{
			if (body != LockedBody && body != _aimed)
			{
				DrawBodyMarker(body, dim);
			}
		}

		// ---- flight-path marker: where we're heading relative to the reference body
		if (relative.sqrMagnitude > 0.25f && _canvas.WorldToCanvas(_cam, camPos + relative.normalized * 1000, out var fpm) && OnScreen(fpm, size))
		{
			_canvas.Circle(fpm, 9, line);
			_canvas.Line(fpm + new Vector2(-22, 0), fpm + new Vector2(-9, 0), line);
			_canvas.Line(fpm + new Vector2(9, 0), fpm + new Vector2(22, 0), line);
			_canvas.Line(fpm + new Vector2(0, 9), fpm + new Vector2(0, 18), line);
		}

		// ---- nose reticle
		var centre = size * 0.5f;
		_canvas.Arc(centre, 90, 200, 340, dim, 1, 24);
		_canvas.Arc(centre, 90, 20, 160, dim, 1, 24);
		_canvas.Line(centre + new Vector2(-40, 0), centre + new Vector2(-14, 0), line);
		_canvas.Line(centre + new Vector2(14, 0), centre + new Vector2(40, 0), line);
		_canvas.Circle(centre, 3, line, 1.2f);

		// ---- body list (left)
		var list = new List<(string, bool)>();
		for (var i = 0; i < Mathf.Min(9, _byDistance.Count); i++)
		{
			var b = _byDistance[i];
			var mark = b == LockedBody ? "> " : "  ";
			list.Add(($"{mark}{b.bodyName}  {FormatDistance((b.Position - position).magnitude - b.radius)}", b == LockedBody));
		}

		list.Add(("Tab or click to lock", false));
		DrawPanel(new Vector2(PanelInset, size.y * 0.5f + 190), "Bodies", list);

		// ---- flight data (left, lower)
		var gravity = NBodySimulation.CalculateAcceleration(position).magnitude;
		var flight = new List<(string, bool)>
		{
			($"Speed  {FormatSpeed(relative.magnitude)}", false),
			($"Thrust  {(_ship.ThrusterInput == Vector3.zero ? "idle" : "firing")}", false),
			($"Gravity  {gravity:F2} m/s²", false)
		};
		if (reference)
		{
			flight.Insert(0, ($"Relative to  {reference.bodyName}", false));
		}

		DrawPanel(new Vector2(PanelInset, size.y * 0.5f - 130), "Flight", flight);

		// ---- target panel (right)
		if (LockedBody)
		{
			DrawTargetPanel(LockedBody, position, _ship.Velocity, size);
		}

		// ---- status bars (top) and message bar (bottom)
		var status = new List<(string, bool)>();
		if (_ship.CruiseEngaged)
		{
			status.Add(($"Cruise  x{_ship.CruiseMultiplier:F0}{(_ship.CruiseBraking ? "  auto-braking" : "")}", _ship.CruiseBraking));
		}

		if (_autopilot && _autopilot.Engaged && _autopilot.Target)
		{
			status.Add(($"Autopilot to {_autopilot.Target.bodyName}  {FormatDistance(_autopilot.Distance)}  ETA {FormatTime(_autopilot.Eta)}  (G or thrust cancels)", false));
		}

		if (_orbitTeleport && _orbitTeleport.StationKeeping)
		{
			status.Add((_orbitTeleport.StationKeepingText, true));
		}

		var y = size.y - 60;
		foreach (var (message, warn) in status)
		{
			DrawBar(new Vector2(size.x * 0.5f, y), message, warn);
			y -= 34;
		}

		// Entering or leaving air
		var inAir = habitat ? habitat.InAir(position) : reference && AirDensity(reference, (position - reference.Position).magnitude) > 0.001f;
		if (inAir != _wasInAir && reference)
		{
			ShowEvent(inAir ? $"Entering {reference.bodyName} atmosphere" : $"Leaving {reference.bodyName} atmosphere");
			_wasInAir = inAir;
		}

		var note = _orbitTeleport ? _orbitTeleport.Message : null;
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
		var r = position - body.Position;
		var v = velocity - body.Velocity;
		var surface = r.magnitude - body.radius;
		var closing = -Vector3.Dot(v, r.normalized);
		var rows = new List<(string, bool)>
		{
			($"Surface  {FormatDistance(surface)}", false),
			($"Closing  {closing:+0;-0} m/s", closing > 0 && surface / Mathf.Max(closing, 1) < 20)
		};

		// Our orbit around it, from position and velocity (two-body): lowest and highest points above the surface
		var mu = Universe.gravitationalConstant * body.Mass;
		if (mu > 0)
		{
			var energy = v.sqrMagnitude * 0.5f - mu / r.magnitude;
			if (energy >= 0)
			{
				rows.Add(("Orbit  escape trajectory", false));
			}
			else
			{
				var h = Vector3.Cross(r, v).magnitude;
				var e = Mathf.Sqrt(Mathf.Max(0, 1 + 2 * energy * h * h / (mu * mu)));
				var a = -mu / (2 * energy);
				var periapsis = a * (1 - e) - body.radius;
				var apoapsis = a * (1 + e) - body.radius;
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
		DrawPanel(new Vector2(size.x - PanelInset - PanelWidth, size.y * 0.5f + 190), $"Target  {body.bodyName}", rows);
	}

	private void DrawBar(Vector2 centre, string message, bool warn)
	{
		var width = Mathf.Max(260, message.Length * 8.5f + 40);
		var rect = new Rect(centre.x - width * 0.5f, centre.y - 13, width, 26);
		_canvas.Panel(rect, warn ? warning : line);
		_canvas.Text(centre, message, 15, warn ? warning : text, TextAlignmentOptions.Center);
	}

	private CelestialBody FindAimedBody()
	{
		// The body under the reticle, else the one nearest to it within a few degrees
		var origin = _cam.transform.position;
		var forward = _cam.transform.forward;
		CelestialBody best = null;
		var bestScore = float.MaxValue;
		foreach (var body in NBodySimulation.Bodies)
		{
			var to = body.Position - origin;
			var angle = Vector3.Angle(forward, to);
			var angularRadius = Mathf.Asin(Mathf.Clamp01(body.radius / to.magnitude)) * Mathf.Rad2Deg;
			var score = angle - angularRadius;
			if (score < 6 && score < bestScore)
			{
				bestScore = score;
				best = body;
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
		var feet = position - up * 1f;
		return Physics.Raycast(feet + up * 0.5f, -up, out var hit, 5000, _player.walkableMask, QueryTriggerInteraction.Ignore)
			? Mathf.Max(0, hit.distance - 0.5f)
			: fallback;
	}

	/// Air density relative to sea level (0..1) at a distance from a body's centre, from its atmosphere settings
	private static float AirDensity(CelestialBody body, float r)
	{
		var generator = body.GetComponentInChildren<CelestialBodyGenerator>();
		if (!generator || generator.body == null || !generator.body.shading || !generator.body.shading.hasAtmosphere)
		{
			return 0;
		}

		var atmosphere = generator.body.shading.atmosphereSettings;
		if (!atmosphere)
		{
			return 0;
		}

		var bottom = atmosphere.baseRadius * generator.BodyScale;
		var top = atmosphere.AtmosphereRadius01 * generator.BodyScale;
		var h01 = Mathf.Clamp01((r - bottom) / (top - bottom));
		return Mathf.Exp(-h01 * atmosphere.densityFalloff) * (1 - h01);
	}

	/// Seconds until the sun crosses the local horizon on turning ground (a rotating planet or a spinning habitat)
	private static float NextSunCrossing(IRotatingFrame ground, Vector3 up, Vector3 toSun, bool sunIsUp)
	{
		var omega = ground.AngularVelocity;
		var rate = omega.magnitude;
		if (rate < 1e-5f)
		{
			return -1;
		}

		var period = 2 * Mathf.PI / rate;
		const int steps = 240;
		for (var i = 1; i <= steps; i++)
		{
			var t = period * i / steps;
			var turned = Quaternion.AngleAxis(rate * t * Mathf.Rad2Deg, omega) * up;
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
