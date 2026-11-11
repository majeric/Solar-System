using UnityEngine;
using UnityEngine.SceneManagement;

/// The nav ball (Majeric, 2026-10-03): a ball on the screens of the pilot and the navigator showing which way the ship
/// points against the HUD's reference (Hud.Reference: the ground below when flying low, else the locked target's body
/// or the one pulling hardest), so it agrees with the HUD's speed. The ship's nose is the centre, its top the
/// top. Sky (blue) is away from the body and ground (brown) towards it, with the horizon, lines of pitch every 30
/// degrees and headings from the body's north. On it, the directions of the flight round that body, as the planner's
/// burns use them (TrajectoryPredictor.BurnAxes): prograde and retrograde (yellow), normal and anti-normal (magenta),
/// radial out and in (cyan), and the next planned burn (blue), aimed at with the nose. Drawn on a canvas of its own,
/// only for the player in one of those two seats, at the lower right (clear of the hologram at the navigation
/// station). In the hologram's look (Majeric, 2026-10-03): its teal and cyan, see-through, with faint scan lines
/// drifting up as on the display (NavHologram.shader).
public class NavBall : MonoBehaviour
{
	[Tooltip("The ball's radius (canvas pixels, on the HUD's 1080-high reference screen)")]
	public float radius = 95;
	[Tooltip("Its centre's height above the bottom of the screen (canvas pixels)")]
	public float height = 150;

	[Header("The hologram's colours (NavHologram)")]
	public Color sky = new(0.45f, 0.9f, 1f, 0.2f);
	public Color ground = new(0.36f, 0.85f, 0.7f, 0.07f);
	public Color grid = new(0.36f, 0.85f, 0.7f, 0.4f);
	public Color horizon = new(0.62f, 0.95f, 0.82f, 0.95f);
	public Color progradeColour = new(1f, 0.88f, 0.45f);
	public Color normalColour = new(0.92f, 0.55f, 1f);
	public Color radialColour = new(0.55f, 1f, 0.95f);
	public Color burnColour = new(0.5f, 0.75f, 1f);
	public Color noseColour = new(0.95f, 0.62f, 0.15f);
	public Color textColour = new(0.62f, 0.95f, 0.82f);
	public Color dimTextColour = new(0.36f, 0.85f, 0.7f, 0.7f);
	[Tooltip("Behind the ball, dark and see-through like the hologram's panels, so it reads over a bright planet")]
	public Color backing = new(0.02f, 0.06f, 0.07f, 0.6f);
	[Range(0, 1)] public float scanStrength = 0.45f;

	private const int Rows = 110, Samples = 48, CurveSteps = 72;

	private Ship _ship;
	private HudCanvas _canvas;
	private Vector2 _centre;
	private Quaternion _toShip;

	// 1 in flight, 0 landed or parked: the flight's markers and orbit caption fade with it (over FadeTime)
	private float _flight = 1;
	private const float FadeTime = 0.3f;
	// What the flight showed last, held while landed so the fading markers don't swim with the ground's noise
	private Vector3 _lastVelocity;
	private string _lastOrbit;
	private bool _lastLow;

	// The captions, rebuilt only when what they show changes: a new string every frame was garbage for the collector
	private readonly TextMemo _orbitText = new TextMemo();
	private readonly TextMemo _placeText = new TextMemo();
	private readonly TextMemo _headingText = new TextMemo();

	// ================================================================ installing
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
		AddToShip();
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddToShip();

	private static void AddToShip()
	{
		// On every ship: the crew's and any other craft (the shuttle), each for its own pilot
		foreach (Ship ship in FindObjectsByType<Ship>(FindObjectsSortMode.InstanceID))
		{
			if (!ship.GetComponent<NavBall>())
			{
				ship.gameObject.AddComponent<NavBall>();
			}
		}
	}

	private void Start()
	{
		_ship = GetComponent<Ship>();
		_canvas = HudCanvas.Create(transform);
		_canvas.gameObject.name = "Nav Ball";
	}

	// ================================================================ the frame
	private void LateUpdate()
	{
		if (!_canvas || !_ship)
		{
			return;
		}
		_canvas.Begin();
		bool pilot = _ship.IsPiloted;
		bool navigator = _ship.SeatedAt && _ship.SeatedAt.kind == ShipStation.Kind.Navigation;
		// (Not in the docking view: its panel has what matters there)
		Vector3 referenceVelocity = Vector3.zero;
		bool overGround = false;
		CelestialBody body = (pilot || navigator) && !Hud.ScreenClear && !_ship.AftView ? Reference(out referenceVelocity, out overGround) : null;
		if (body)
		{
			// On the ground or parked, the ship's velocity against the ground is zero but for the solver's and the frames'
			// rounding (a few cm/s, which turned prograde, retrograde and the orbit's normal about as the ground turned):
			// so the flight's directions are let go, not measured. From the moment the skids touch (the ship's Resting
			// state), not once it has parked: settling took a second or more, and the markers swung about meanwhile
			float target = _ship.IsFlying ? 1 : 0;
			_flight = Mathf.MoveTowards(_flight, target, Time.unscaledDeltaTime / FadeTime);
			Vector2 size = _canvas.Size;
			// (Its right edge on the HUD's right column, as the panels' are)
			_centre = new Vector2(HudLayout.Right(size) - radius, height);
			Draw(body, referenceVelocity, overGround);
		}

		_canvas.End();
	}

	/// The HUD's reference body and its velocity at the ship (the body pulling hardest without a HUD)
	private CelestialBody Reference(out Vector3 velocity, out bool overGround)
	{
		Vector3 at = _ship.Rigidbody.position;
		if (Hud.Instance)
		{
			return Hud.Instance.Reference(at, out velocity, out overGround);
		}
		overGround = false;
		CelestialBody body = Hud.Strongest(at);
		velocity = body ? body.Velocity : Vector3.zero;
		return body;
	}

	private void Draw(CelestialBody body, Vector3 referenceVelocity, bool overGround)
	{
		Quaternion rotation = _ship.transform.rotation;
		_toShip = Quaternion.Inverse(rotation);
		Vector3 position = _ship.Rigidbody.position;
		Vector3 up = (position - body.Position).normalized;
		IRotatingFrame frame = RotatingFrame.Of(body);
		Vector3 axis = frame != null && frame.AngularVelocity.sqrMagnitude > 1e-14f ? frame.AngularVelocity : body.transform.up;
		Vector3 north = Vector3.ProjectOnPlane(axis, up);
		if (north.sqrMagnitude < 1e-8f)
		{
			north = Vector3.ProjectOnPlane(body.transform.forward, up);
		}
		north.Normalize();
		Vector3 east = Vector3.Cross(up, north);

		// The ball, row by row: sky where the sphere's point faces away from the body
		float rowHeight = 2 * radius / Rows;
		for (int j = 0; j < Rows; j++)
		{
			float y = -1 + (j + 0.5f) * 2 / Rows;
			float half = Mathf.Sqrt(1 - y * y);
			_canvas.Fill(new Rect(_centre.x - half * radius, _centre.y + y * radius - rowHeight * 0.5f, 2 * half * radius, rowHeight + 0.6f), backing);
			float from = -half;
			bool isSky = Sky(rotation, up, from, y);
			for (int k = 1; k <= Samples; k++)
			{
				float x = -half + 2 * half * k / Samples;
				bool nowSky = k < Samples ? Sky(rotation, up, x, y) : !isSky;
				if (nowSky == isSky)
				{
					continue;
				}
				float to = k < Samples ? x - half / Samples : half;
				_canvas.Fill(new Rect(_centre.x + from * radius, _centre.y + y * radius - rowHeight * 0.5f, (to - from) * radius, rowHeight + 0.6f), Scanned(isSky ? sky : ground, j));
				from = to;
				isSky = nowSky;
			}
		}

		// The horizon, pitch every 30 degrees, and headings every 30 (labelled every 90)
		Vector3 Heading(float degrees) => north * Mathf.Cos(degrees * Mathf.Deg2Rad) + east * Mathf.Sin(degrees * Mathf.Deg2Rad);
		Vector3 Direction(float heading, float pitch) => Heading(heading) * Mathf.Cos(pitch * Mathf.Deg2Rad) + up * Mathf.Sin(pitch * Mathf.Deg2Rad);
		foreach (float pitch in new[] { -60f, -30f, 30f, 60f })
		{
			Curve(a => Direction(a * 360, pitch), grid, 1.2f);
		}
		for (int heading = 0; heading < 360; heading += 30)
		{
			int h = heading;
			Curve(a => Direction(h, -85 + a * 170), grid, 1.2f);
		}

		Curve(a => Heading(a * 360), horizon, 2f);
		string[] names = new[] { "N", "E", "S", "W" };
		for (int i = 0; i < 4; i++)
		{
			if (Project(Direction(i * 90, 4), out Vector2 at, 0.25f))
			{
				_canvas.Text(at, names[i], HudLayout.Caption, horizon, TextAnchor.LowerCenter);
			}
		}

		_canvas.Circle(_centre, radius, grid);

		// The flight against the reference
		bool landed = !_ship.IsFlying;
		Vector3 velocity = landed ? _lastVelocity : _ship.Velocity - referenceVelocity;
		if (!landed)
		{
			_lastVelocity = velocity;
		}
		if (_flight > 0.001f && velocity.sqrMagnitude > 0.01f)
		{
			TrajectoryPredictor.BurnAxes(new Vector3d(position - body.Position), new Vector3d(velocity), out Vector3d r, out Vector3d n, out Vector3d p);
			Vector3 radial = r.ToVector3();
			Vector3 normal = n.ToVector3();
			Vector3 prograde = p.ToVector3();
			Marker(prograde, Glyph.Prograde, Faded(progradeColour));
			Marker(-prograde, Glyph.Retrograde, Faded(progradeColour));
			Marker(normal, Glyph.Normal, Faded(normalColour));
			Marker(-normal, Glyph.AntiNormal, Faded(normalColour));
			Marker(radial, Glyph.RadialOut, Faded(radialColour));
			Marker(-radial, Glyph.RadialIn, Faded(radialColour));

			// The next burn, in the flight's directions as they are now (they turn a little by its moment)
			if (NavPlan.Burns.Count > 0)
			{
				Vector3 dv = NavPlan.Burns[0].DeltaV;
				Vector3 burn = radial * dv.x + normal * dv.y + prograde * dv.z;
				if (burn.sqrMagnitude > 1e-6f)
				{
					Marker(burn.normalized, Glyph.Burn, Faded(burnColour));
				}
			}
		}

		// The nose, fixed at the centre
		Vector2 c = _centre;
		_canvas.Line(c + new Vector2(-24, 0), c + new Vector2(-10, 0), noseColour, 2.5f);
		_canvas.Line(c + new Vector2(-10, 0), c + new Vector2(0, -8), noseColour, 2.5f);
		_canvas.Line(c + new Vector2(0, -8), c + new Vector2(10, 0), noseColour, 2.5f);
		_canvas.Line(c + new Vector2(10, 0), c + new Vector2(24, 0), noseColour, 2.5f);
		_canvas.Circle(c, 1.5f, noseColour, 2f);

		// Heading and pitch above the ball (the speed is the HUD's, by the reticle), and in space the orbit's lowest and
		// highest points over the surface
		if (!landed)
		{
			_lastOrbit = overGround ? null : Orbit(body, position - body.Position, velocity, _orbitText, out _lastLow);
		}
		// (The orbit is the navigator's business: at the navigation station only)
		string orbit = _ship.SeatedAt && _ship.SeatedAt.kind == ShipStation.Kind.Navigation ? _lastOrbit : null;
		// Landed, the caption says where instead; the two cross-fade
		string place = _flight < 0.999f ? Place(body, overGround) : null;
		bool tall = (orbit != null && _flight > 0.001f) || place != null;
		_canvas.Fill(tall ? new Rect(c.x - 150, c.y + radius + 4, 300, 44) : new Rect(c.x - 110, c.y + radius + 4, 220, 24), backing);
		if (orbit != null && _flight > 0.001f)
		{
			_canvas.Text(c + new Vector2(0, radius + 26), orbit, HudLayout.Row, Faded(_lastLow ? noseColour : textColour), TextAnchor.LowerCenter);
		}
		if (place != null)
		{
			Color placeColour = textColour;
			placeColour.a *= 1 - _flight;
			_canvas.Text(c + new Vector2(0, radius + 26), place, HudLayout.Row, placeColour, TextAnchor.LowerCenter);
		}
		Vector3 forward = rotation * Vector3.forward;
		float pitchNow = Mathf.Asin(Mathf.Clamp(Vector3.Dot(forward, up), -1, 1)) * Mathf.Rad2Deg;
		float headingNow = Mathf.Repeat(Mathf.Atan2(Vector3.Dot(forward, east), Vector3.Dot(forward, north)) * Mathf.Rad2Deg, 360);
		if (_headingText.Changed(Mathf.RoundToInt(headingNow), Mathf.RoundToInt(pitchNow)))
		{
			_headingText.Text = $"heading {headingNow:000}   pitch {pitchNow:+0;-0;0}";
		}
		_canvas.Text(c + new Vector2(0, radius + 8), _headingText.Text, HudLayout.Caption, dimTextColour, TextAnchor.LowerCenter);
	}

	/// Where a parked ship is: on the ground, or held somewhere in space (a collar, a berth)
	private string Place(CelestialBody body, bool overGround)
	{
		if (!overGround)
		{
			return _ship.IsAnchored ? "Docked" : "Parked";
		}
		if (_placeText.Changed(o: body))
		{
			_placeText.Text = $"Landed on {body.bodyName}";
		}
		return _placeText.Text;
	}

	/// A colour of the flight's markers, faded by how much the ship is in flight
	private Color Faded(Color colour)
	{
		colour.a *= _flight;
		return colour;
	}

	/// The orbit round a body from a position and velocity relative to it (two-body): its lowest and highest points over
	/// the surface, or escaping; low when it meets the surface
	private static string Orbit(CelestialBody body, Vector3 r, Vector3 v, TextMemo memo, out bool low)
	{
		low = false;
		float mu = Gravity.CraftMu(body.Mass);
		if (mu <= 0)
		{
			return null;
		}
		float energy = v.sqrMagnitude * 0.5f - mu / r.magnitude;
		if (energy >= 0)
		{
			if (memo.Changed(1, o: body))
			{
				memo.Text = $"Escaping {body.bodyName}";
			}
			return memo.Text;
		}
		float h = Vector3.Cross(r, v).magnitude;
		float e = Mathf.Sqrt(Mathf.Max(0, 1 + 2 * energy * h * h / (mu * mu)));
		float a = -mu / (2 * energy);
		float periapsis = a * (1 - e) - body.radius;
		float apoapsis = a * (1 + e) - body.radius;
		low = periapsis < 0;
		if (memo.Changed(low ? 2 : 3, Shown(periapsis), Shown(apoapsis)))
		{
			memo.Text = low ? $"Orbit meets the surface   high {Hud.FormatDistance(apoapsis)}" : $"Orbit  low {Hud.FormatDistance(periapsis)}   high {Hud.FormatDistance(apoapsis)}";
		}
		return memo.Text;
	}

	/// A distance as Hud.FormatDistance shows it (its unit and last digit), for a memo's key
	private static long Shown(float metres)
	{
		metres = Mathf.Abs(metres);
		return metres >= 1e6f ? 2_000_000_000_000L + TextMemo.Q(metres / 1e6f, 100) : metres >= 1e3f ? 1_000_000_000_000L + TextMemo.Q(metres / 1e3f, 10) : TextMemo.Q(metres, 10);
	}

	/// A row's colour dimmed by the scan lines, drifting up over time as the hologram's do
	private Color Scanned(Color colour, int row)
	{
		float scan = 1 - scanStrength * (0.5f + 0.5f * Mathf.Sin((row * 0.25f - Time.time * 0.6f * 2) * Mathf.PI));
		colour.a *= scan;
		return colour;
	}

	/// Whether the ball's point under (x, y) (-1..1 across it) faces away from the body
	private static bool Sky(Quaternion rotation, Vector3 up, float x, float y)
	{
		float z = Mathf.Sqrt(Mathf.Max(0, 1 - x * x - y * y));
		return Vector3.Dot(rotation * new Vector3(x, y, z), up) >= 0;
	}

	/// A world direction on the ball, if it's on the side facing us (its depth towards us at least front)
	private bool Project(Vector3 direction, out Vector2 at, float front = 0)
	{
		Vector3 local = _toShip * direction;
		at = _centre + new Vector2(local.x, local.y) * radius;
		return local.z >= front;
	}

	/// A line round the ball through the directions of a curve (a = 0..1), the hidden side left out
	private void Curve(System.Func<float, Vector3> along, Color colour, float width)
	{
		bool shown = Project(along(0), out Vector2 last);
		for (int i = 1; i <= CurveSteps; i++)
		{
			bool now = Project(along((float)i / CurveSteps), out Vector2 at);
			if (shown && now)
			{
				_canvas.Line(last, at, colour, width);
			}
			last = at;
			shown = now;
		}
	}

	private enum Glyph { Prograde, Retrograde, Normal, AntiNormal, RadialOut, RadialIn, Burn }

	private void Marker(Vector3 direction, Glyph glyph, Color colour)
	{
		if (!Project(direction, out Vector2 at))
		{
			return;
		}
		const float s = 8;
		switch (glyph)
		{
			case Glyph.Prograde:
				_canvas.Circle(at, s, colour, 2);
				_canvas.Line(at + Vector2.up * s, at + Vector2.up * (s + 6), colour, 2);
				_canvas.Line(at + Vector2.left * s, at + Vector2.left * (s + 6), colour, 2);
				_canvas.Line(at + Vector2.right * s, at + Vector2.right * (s + 6), colour, 2);
				break;
			case Glyph.Retrograde:
				_canvas.Circle(at, s, colour, 2);
				_canvas.Line(at + new Vector2(-s, -s) * 0.7f, at + new Vector2(s, s) * 0.7f, colour, 2);
				_canvas.Line(at + new Vector2(-s, s) * 0.7f, at + new Vector2(s, -s) * 0.7f, colour, 2);
				break;
			case Glyph.Normal:
			case Glyph.AntiNormal:
			{
				int tip = glyph == Glyph.Normal ? 1 : -1;
				Vector2 a = at + new Vector2(0, s * tip);
				Vector2 b = at + new Vector2(-s, -s * 0.7f * tip);
				Vector2 d = at + new Vector2(s, -s * 0.7f * tip);
				_canvas.Line(a, b, colour, 2);
				_canvas.Line(b, d, colour, 2);
				_canvas.Line(d, a, colour, 2);
				break;
			}
			case Glyph.RadialOut:
			case Glyph.RadialIn:
			{
				_canvas.Circle(at, s * 0.7f, colour, 2);
				for (int i = 0; i < 4; i++)
				{
					Vector3 ray = Quaternion.Euler(0, 0, 45 + i * 90) * Vector3.right;
					Vector2 r = new Vector2(ray.x, ray.y);
					// Out: ticks pointing away; in: ticks pointing at the centre
					if (glyph == Glyph.RadialOut)
					{
						_canvas.Line(at + r * s * 0.7f, at + r * (s + 5), colour, 2);
					}
					else
					{
						_canvas.Line(at + r * (s + 5), at + r * (s * 0.7f + 1), colour, 2);
					}
				}

				break;
			}
			case Glyph.Burn:
				_canvas.Circle(at, s + 3, colour, 2.5f);
				_canvas.Line(at + Vector2.up * 4, at + Vector2.up * (s + 9), colour, 2.5f);
				_canvas.Line(at + Vector2.down * 4, at + Vector2.down * (s + 9), colour, 2.5f);
				_canvas.Line(at + Vector2.left * 4, at + Vector2.left * (s + 9), colour, 2.5f);
				_canvas.Line(at + Vector2.right * 4, at + Vector2.right * (s + 9), colour, 2.5f);
				break;
		}
	}
}
