using System.Collections.Generic;
using UnityEngine;

/// The night-flying display (Majeric, 2026-10-07: "I'm flying completely blind in the dark and I could hit anything"):
/// synthetic vision, like an aircraft's terrain display, in a framed window below the reticle ("can I have it inside
/// of a frame in the HUD"). Instruments, not light: the ship's forward view drawn small, with a grid laid on the ground
/// ahead from its colliders (fixed to the planet, so it streams past as the ship flies, hidden behind hills, and on the
/// water's surface over the sea), the level line, marks on the trees, rocks and structures near the ship (amber on the
/// flight path), the nose and flight path, and a warning when the ground or an obstacle is a few seconds ahead. Its radar
/// altitude and climb are measured whenever the ground is near, shown or not, for the HUD's height box by the reticle.
/// On by itself while piloting with the sun down at the ship and the ground near; N steps it through automatic, on and
/// off (Hud).
public class NightVision
{
	public enum Mode
	{
		Automatic,
		On,
		Off
	}

	public Mode mode = Mode.Automatic;

	/// Drawn this frame
	public bool Showing { get; private set; }

	/// What the HUD should warn of in its status bars (null for nothing): the ground or an obstacle seconds ahead
	public string Warning { get; private set; }

	/// The height over the ground or the water below the ship (radar altitude, m), NaN when there's none within reach
	public float Height { get; private set; } = float.NaN;

	/// How fast the ship climbs (m/s) against the ground below, and whether it's sinking onto it within seconds
	public float Climb { get; private set; }
	public bool Sinking { get; private set; }

	/// What drawing it cost this frame (ms of the main thread), for the budgets
	public float Milliseconds { get; private set; }

	// When it comes on by itself: the sun under about five degrees at the ship, and the ground within this far below (m)
	private const float DarkSunHeight = 0.08f;
	private const float AutomaticBelow = 2500;

	// The window (canvas units): 16:9, centred under the reticle (whose ring reaches 90 below the middle), above the
	// message bar, clear of the Flight panel on the left and the navball on the right
	private const float FrameWidth = 528;
	private const float FrameHeight = 297;
	private const float FrameBottom = 122;
	// Nearer than this in front of the eye (m), a line is cut
	private const float Near = 0.3f;

	// The grid: this many cells each side of its centre, which sits this share of its reach ahead of the ship
	private const int GridHalf = 12;
	private const int GridSide = GridHalf * 2 + 1;
	private const float GridAhead = 0.55f;
	// The grid is a projection of the sphere onto the plane touching it at an anchor (fixed to the planet, so the lines
	// stay put on the ground); the anchor moves to under the ship when it's this far away (radians of the planet)
	private const float ReanchorAngle = 0.3f;

	// Obstacles: looked for this far round the ship (m), the nearest so many marked
	private const float ObstacleRange = 250;
	private const int MostObstacles = 80;
	// Ground bigger than this across (m) is ground, not an obstacle
	private const float GroundSize = 300;

	// How far ahead along the flight path the ground and obstacles are warned of (s), and the room kept round the hull (m)
	private const float WarnAhead = 6;
	private const float Margin = 3;

	private static readonly int Layers = Physics.DefaultRaycastLayers;

	private CelestialBody _body;
	private float _sea;
	private Vector3 _anchor;
	private Vector3 _east;
	private Vector3 _north;
	private float _cell;
	// The ground's distance from the planet's centre at each grid point already measured, by point (it doesn't move on
	// the planet)
	private readonly Dictionary<long, float> _radii = new();
	private readonly Vector3[] _points = new Vector3[GridSide * GridSide];
	private readonly bool[] _seen = new bool[GridSide * GridSide];
	private readonly RaycastHit[] _hits = new RaycastHit[32];
	private readonly Collider[] _near = new Collider[512];
	private readonly List<(float, Collider)> _obstacles = new();
	private Ship _ship;
	private float _shipRadius;
	private Rigidbody _playerBody;
	private bool _lookedForPlayer;

	// The window's own camera: the ship's forward view from the pilot's eye, with the cockpit camera's field of view
	private Rect _frame;
	private Vector3 _eye;
	private Quaternion _look;
	private Quaternion _toView;
	private float _tanHalf;
	private float _aspect;

	/// Automatic, on, off, round again; what to tell the pilot
	public string Cycle()
	{
		mode = mode == Mode.Automatic ? Mode.On : mode == Mode.On ? Mode.Off : Mode.Automatic;
		return mode switch
		{
			Mode.On => "Night display on",
			Mode.Off => "Night display off",
			_ => "Night display automatic: on in the dark near the ground"
		};
	}

	/// Draws the display for the flown ship, when it's dark near the ground (or switched on)
	public void Draw(HudCanvas canvas, Camera cam, Ship ship, CelestialBody sun, Color line, Color warning)
	{
		Showing = false;
		Warning = null;
		Height = float.NaN;
		Climb = 0;
		Sinking = false;
		if (!ship || !cam || !ship.Rigidbody)
		{
			return;
		}

		if (ship != _ship)
		{
			_ship = ship;
			_shipRadius = HullRadius(ship);
		}
		if (!_lookedForPlayer)
		{
			_lookedForPlayer = true;
			PlayerController player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
			_playerBody = player ? player.Rigidbody : null;
		}

		Vector3 position = ship.Rigidbody.position;
		CelestialBody body = Ship.NearestSurface(position, out float surfaceDistance);
		if (!body || surfaceDistance > AutomaticBelow * 2)
		{
			return;
		}

		if (body != _body)
		{
			_body = body;
			CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
			_sea = generator && generator.body != null && generator.body.shading ? generator.GetOceanRadius() : 0;
			_anchor = Vector3.zero;
		}

		// The height over the ground, or over the water where there's sea under the ship (not its bed)
		Vector3 up = (position - body.Position).normalized;
		float height = Distance(position, -up, 3000, out _);
		if (_sea > 0)
		{
			float overSea = Mathf.Max(0, (position - body.Position).magnitude - _sea);
			if (float.IsNaN(height) || overSea < height)
			{
				height = overSea;
			}
		}
		Vector3 velocity = ship.Velocity - body.VelocityAt(position);
		float climb = Vector3.Dot(velocity, up);
		float sinkIn = !float.IsNaN(height) && climb < -4 ? height / -climb : float.PositiveInfinity;
		Height = height;
		Climb = climb;
		Sinking = sinkIn < 3;

		bool dark = !sun || Vector3.Dot(up, (sun.Position - position).normalized) < DarkSunHeight;
		if (mode == Mode.Off || mode == Mode.Automatic && !(dark && !float.IsNaN(height) && height < AutomaticBelow))
		{
			return;
		}

		Showing = true;
		System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

		// The window, and its camera: forward from the pilot's view point even in the docking view
		Vector2 size = canvas.Size;
		_frame = new Rect(size.x * 0.5f - FrameWidth * 0.5f, FrameBottom, FrameWidth, FrameHeight);
		Transform view = ship.camViewPoint ? ship.camViewPoint : cam.transform;
		_eye = view.position;
		_look = view.rotation;
		_toView = Quaternion.Inverse(_look);
		_tanHalf = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * 0.5f);
		_aspect = FrameWidth / FrameHeight;
		canvas.Fill(_frame, new Color(0.01f, 0.03f, 0.04f, 0.72f));
		canvas.Box(_frame, new Color(line.r, line.g, line.b, line.a * 0.55f), 1);
		canvas.Brackets(new Rect(_frame.position - Vector2.one * 6, _frame.size + Vector2.one * 12), 18, line, 1.5f);

		float speed = velocity.magnitude;
		DrawGrid(canvas, body, position, up, height, speed, line);
		DrawHorizon(canvas, up, line);
		float obstacleIn = DrawObstacles(canvas, position, velocity, line, warning);

		// The ground ahead along the flight path, as wide as the hull (a sweep starting in the ground, as when hovering
		// low, reports distance 0: those are left out)
		float groundIn = float.PositiveInfinity;
		bool terrain = false;
		if (speed > 2)
		{
			int count = Physics.SphereCastNonAlloc(position, _shipRadius * 0.6f, velocity / speed, _hits, speed * WarnAhead, Layers, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < count; i++)
			{
				if (_hits[i].distance <= 0 || Own(_hits[i].collider))
				{
					continue;
				}
				float t = _hits[i].distance / speed;
				if (t < groundIn)
				{
					groundIn = t;
					terrain = IsGround(_hits[i].collider);
				}
			}
		}

		// (Only while moving: parked by a tree is no hazard)
		if (speed > 2 && (groundIn < WarnAhead || obstacleIn < WarnAhead))
		{
			Warning = groundIn <= obstacleIn && terrain ? $"Terrain ahead  {groundIn:F1} s: pull up" : $"Obstacle ahead  {Mathf.Min(groundIn, obstacleIn):F1} s";
		}
		else if (Sinking)
		{
			Warning = $"Sink rate  ground in {sinkIn:F1} s";
		}

		DrawSymbols(canvas, velocity, speed, line);
		DrawReadouts(canvas, line, warning);
		Milliseconds = (float)watch.Elapsed.TotalMilliseconds;
	}

	// =================================================================== the window's camera
	/// A point in the world in the window; false if it's behind the eye
	private bool ToFrame(Vector3 world, out Vector2 p)
	{
		return ViewToFrame(_toView * (world - _eye), out p);
	}

	private bool ViewToFrame(Vector3 v, out Vector2 p)
	{
		if (v.z < Near)
		{
			p = Vector2.zero;
			return false;
		}
		p = _frame.center + new Vector2(v.x / (v.z * _tanHalf * _aspect) * _frame.width * 0.5f, v.y / (v.z * _tanHalf) * _frame.height * 0.5f);
		return true;
	}

	/// A line in the world in the window, cut where it passes behind the eye and at the frame's edges
	private void WorldLine(HudCanvas canvas, Vector3 from, Vector3 to, Color colour, float width)
	{
		Vector3 va = _toView * (from - _eye);
		Vector3 vb = _toView * (to - _eye);
		if (va.z < Near && vb.z < Near)
		{
			return;
		}
		if (va.z < Near)
		{
			va = Vector3.Lerp(va, vb, (Near - va.z) / (vb.z - va.z));
		}
		else if (vb.z < Near)
		{
			vb = Vector3.Lerp(vb, va, (Near - vb.z) / (va.z - vb.z));
		}
		ViewToFrame(va, out Vector2 a);
		ViewToFrame(vb, out Vector2 b);
		FrameLine(canvas, a, b, colour, width);
	}

	/// A line on the canvas, only the part inside the frame (Liang and Barsky's clipping)
	private void FrameLine(HudCanvas canvas, Vector2 a, Vector2 b, Color colour, float width)
	{
		Vector2 d = b - a;
		float t0 = 0;
		float t1 = 1;
		if (!Clip(-d.x, a.x - _frame.xMin, ref t0, ref t1) || !Clip(d.x, _frame.xMax - a.x, ref t0, ref t1)
		    || !Clip(-d.y, a.y - _frame.yMin, ref t0, ref t1) || !Clip(d.y, _frame.yMax - a.y, ref t0, ref t1))
		{
			return;
		}
		canvas.Line(a + d * t0, a + d * t1, colour, width);
	}

	private static bool Clip(float p, float q, ref float t0, ref float t1)
	{
		if (Mathf.Abs(p) < 1e-6f)
		{
			return q >= 0;
		}
		float t = q / p;
		if (p < 0)
		{
			if (t > t1)
			{
				return false;
			}
			t0 = Mathf.Max(t0, t);
		}
		else
		{
			if (t < t0)
			{
				return false;
			}
			t1 = Mathf.Min(t1, t);
		}
		return true;
	}

	// =================================================================== the ground grid
	private void DrawGrid(HudCanvas canvas, CelestialBody body, Vector3 position, Vector3 up, float height, float speed, Color line)
	{
		Transform frame = body.transform;
		Vector3 centre = frame.position;
		Quaternion toWorld = frame.rotation;
		Quaternion toLocal = Quaternion.Inverse(toWorld);

		// Reaching about eight seconds ahead and four times the height, in cells of 8, 16, 32... m (changed only when
		// well off, so the grid doesn't flick between two sizes)
		float reach = Mathf.Clamp(Mathf.Max(speed * 8, (float.IsNaN(height) ? 500 : height) * 4), 200, 2000);
		float wanted = reach / GridHalf;
		if (_cell <= 0 || wanted > _cell * 1.6f || wanted < _cell / 1.6f)
		{
			float cell = 8 * Mathf.Pow(2, Mathf.Max(0, Mathf.Round(Mathf.Log(wanted / 8, 2))));
			if (!Mathf.Approximately(cell, _cell))
			{
				_cell = cell;
				_radii.Clear();
			}
		}

		Vector3 here = toLocal * up;
		if (_anchor == Vector3.zero || Vector3.Angle(here, _anchor) * Mathf.Deg2Rad > ReanchorAngle || _radii.Count > 20000)
		{
			_anchor = here;
			_east = Vector3.Cross(Vector3.up, here);
			if (_east.sqrMagnitude < 1e-6f)
			{
				_east = Vector3.Cross(Vector3.right, here);
			}
			_east.Normalize();
			_north = Vector3.Cross(here, _east);
			_radii.Clear();
		}

		// Centred ahead of the ship, the way the window looks
		Vector3 forward = Vector3.ProjectOnPlane(_look * Vector3.forward, up);
		Vector3 ahead = position + (forward.sqrMagnitude > 0.01f ? forward.normalized * reach * GridAhead : Vector3.zero);
		Vector3 aheadLocal = toLocal * (ahead - centre).normalized;
		Vector3 onPlane = aheadLocal / Vector3.Dot(aheadLocal, _anchor);
		float step = _cell / body.radius;
		int ci = Mathf.RoundToInt(Vector3.Dot(onPlane, _east) / step);
		int cj = Mathf.RoundToInt(Vector3.Dot(onPlane, _north) / step);

		float top = Mathf.Max((position - centre).magnitude + 200, body.radius * 1.25f);
		float bottom = body.radius * 0.8f;
		for (int j = 0; j < GridSide; j++)
		{
			for (int i = 0; i < GridSide; i++)
			{
				int k = j * GridSide + i;
				int gi = ci - GridHalf + i;
				int gj = cj - GridHalf + j;
				Vector3 world = toWorld * (_anchor + (_east * gi + _north * gj) * step).normalized;
				long key = ((long)gi << 32) ^ (uint)gj;
				if (!_radii.TryGetValue(key, out float r))
				{
					r = GroundRadius(centre, world, top, bottom);
					_radii[key] = r;
				}
				if (float.IsNaN(r))
				{
					_seen[k] = false;
					continue;
				}
				_points[k] = centre + world * (r + 0.5f);
				_seen[k] = Visible(_points[k], world);
			}
		}

		// Brighter near, fainter far, in three steps (lines of one colour are stroked as one path)
		float far = reach * 1.6f;
		for (int j = 0; j < GridSide; j++)
		{
			for (int i = 0; i < GridSide - 1; i++)
			{
				GridLine(canvas, j * GridSide + i, j * GridSide + i + 1, far, line);
			}
		}
		for (int i = 0; i < GridSide; i++)
		{
			for (int j = 0; j < GridSide - 1; j++)
			{
				GridLine(canvas, j * GridSide + i, (j + 1) * GridSide + i, far, line);
			}
		}
	}

	private void GridLine(HudCanvas canvas, int a, int b, float far, Color line)
	{
		if (!_seen[a] || !_seen[b])
		{
			return;
		}
		if (!ToFrame(_points[a], out Vector2 pa) || !ToFrame(_points[b], out Vector2 pb))
		{
			return;
		}
		float distance = (_eye - (_points[a] + _points[b]) * 0.5f).magnitude / far;
		float alpha = distance < 0.33f ? 0.6f : distance < 0.66f ? 0.38f : 0.2f;
		FrameLine(canvas, pa, pb, new Color(line.r, line.g, line.b, line.a * alpha), 1);
	}

	/// The ground's distance from the planet's centre along a direction (world), from its colliders, never under the
	/// sea (the grid lies on the water's surface there); NaN where there's no ground to find
	private float GroundRadius(Vector3 centre, Vector3 direction, float top, float bottom)
	{
		int count = Physics.RaycastNonAlloc(centre + direction * top, -direction, _hits, top - bottom, Layers, QueryTriggerInteraction.Ignore);
		float nearest = float.NaN;
		for (int i = 0; i < count; i++)
		{
			Collider c = _hits[i].collider;
			if (!IsGround(c) || Own(c))
			{
				continue;
			}
			if (float.IsNaN(nearest) || _hits[i].distance < nearest)
			{
				nearest = _hits[i].distance;
			}
		}

		float r = float.IsNaN(nearest) ? float.NaN : top - nearest;
		if (_sea > 0)
		{
			r = float.IsNaN(r) ? _sea : Mathf.Max(r, _sea);
		}
		return r;
	}

	/// In the window and not behind a hill, a tree or a building (the ship's own hull doesn't count)
	private bool Visible(Vector3 point, Vector3 up)
	{
		Vector3 v = _toView * (point - _eye);
		if (v.z <= 0.5f)
		{
			return false;
		}
		float x = v.x / (v.z * _tanHalf * _aspect);
		float y = v.y / (v.z * _tanHalf);
		if (x < -1.2f || x > 1.2f || y < -1.2f || y > 1.2f)
		{
			return false;
		}
		Vector3 from = point + up * 0.5f;
		Vector3 toEye = _eye - from;
		float distance = toEye.magnitude;
		int count = Physics.RaycastNonAlloc(from, toEye / distance, _hits, distance - 0.2f, Layers, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < count; i++)
		{
			if (!Own(_hits[i].collider))
			{
				return false;
			}
		}
		return true;
	}

	/// The level line (the attitude horizon, not the planet's: on a planet this small the sea's edge dips 19 degrees at
	/// 350 m up), a faint line across the window; ground drawn above it is higher than the ship
	private void DrawHorizon(HudCanvas canvas, Vector3 up, Color line)
	{
		Vector3 forward = Vector3.ProjectOnPlane(_look * Vector3.forward, up);
		if (forward.sqrMagnitude < 0.01f)
		{
			return;
		}
		forward.Normalize();
		Color colour = new Color(line.r, line.g, line.b, line.a * 0.5f);
		Vector3 previous = Vector3.zero;
		for (int n = 0; n <= 8; n++)
		{
			Vector3 across = Quaternion.AngleAxis(-80 + n * 20, up) * forward;
			Vector3 point = _eye + across * 20000;
			if (n > 0)
			{
				WorldLine(canvas, previous, point, colour, 1);
			}
			previous = point;
		}
	}

	// =================================================================== obstacles
	/// Marks the trees, rocks and structures round the ship, amber where the flight path passes within the hull's reach
	/// in the next few seconds; how soon the first of those is (infinity for none)
	private float DrawObstacles(HudCanvas canvas, Vector3 position, Vector3 velocity, Color line, Color warning)
	{
		int count = Physics.OverlapSphereNonAlloc(position, ObstacleRange, _near, Layers, QueryTriggerInteraction.Ignore);
		_obstacles.Clear();
		for (int i = 0; i < count; i++)
		{
			Collider c = _near[i];
			if (IsGround(c) || Own(c))
			{
				continue;
			}
			_obstacles.Add(((c.bounds.center - position).sqrMagnitude, c));
		}
		_obstacles.Sort((a, b) => a.Item1.CompareTo(b.Item1));

		float soonest = float.PositiveInfinity;
		float speedSq = velocity.sqrMagnitude;
		float clearance = _shipRadius + Margin;
		Color mark = new Color(line.r, line.g, line.b, line.a * 0.8f);
		for (int n = 0; n < _obstacles.Count && n < MostObstacles; n++)
		{
			Collider c = _obstacles[n].Item2;
			// Where the ship passes nearest it in the next few seconds, and how near that is
			float t = speedSq > 0.01f ? Mathf.Clamp(Vector3.Dot(c.bounds.center - position, velocity) / speedSq, 0, WarnAhead) : 0;
			Vector3 at = position + velocity * t;
			Vector3 nearest = c is MeshCollider { convex: false } ? c.bounds.ClosestPoint(at) : c.ClosestPoint(at);
			bool danger = (nearest - at).sqrMagnitude < clearance * clearance;
			if (danger)
			{
				soonest = Mathf.Min(soonest, t);
			}
			Mark(canvas, c, danger ? warning : mark);
		}
		return soonest;
	}

	/// A trunk (the wild's capsules cover a tree's lower half) as a pole with a cap at the tree's height, a box as its
	/// edges, a sphere as a ring, anything else as its bounds
	private void Mark(HudCanvas canvas, Collider c, Color colour)
	{
		Transform t = c.transform;
		switch (c)
		{
			case CapsuleCollider capsule:
			{
				Vector3 axis = capsule.direction == 0 ? Vector3.right : capsule.direction == 1 ? Vector3.up : Vector3.forward;
				Vector3 foot = t.TransformPoint(capsule.center - axis * capsule.height * 0.5f);
				Vector3 crown = t.TransformPoint(capsule.center + axis * capsule.height * 1.5f);
				if (ToFrame(foot, out Vector2 a) && ToFrame(crown, out Vector2 b))
				{
					FrameLine(canvas, a, b, colour, 1.2f);
					Vector2 along = (b - a).sqrMagnitude > 1 ? (b - a).normalized : Vector2.up;
					Vector2 side = new Vector2(along.y, -along.x) * 4;
					FrameLine(canvas, b - along * 5 + side, b, colour, 1.2f);
					FrameLine(canvas, b, b - along * 5 - side, colour, 1.2f);
				}
				break;
			}
			case SphereCollider sphere:
			{
				Vector3 middle = t.TransformPoint(sphere.center);
				float radius = sphere.radius * Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y), Mathf.Abs(t.lossyScale.z));
				if (ToFrame(middle, out Vector2 m) && ToFrame(middle + _look * Vector3.right * radius, out Vector2 edge))
				{
					float ring = Mathf.Max(2, (edge - m).magnitude);
					for (int n = 0; n < 12; n++)
					{
						Vector2 from = m + new Vector2(Mathf.Cos(n * Mathf.PI / 6), Mathf.Sin(n * Mathf.PI / 6)) * ring;
						Vector2 to = m + new Vector2(Mathf.Cos((n + 1) * Mathf.PI / 6), Mathf.Sin((n + 1) * Mathf.PI / 6)) * ring;
						FrameLine(canvas, from, to, colour, 1.2f);
					}
				}
				break;
			}
			case BoxCollider box:
				Edges(canvas, t.localToWorldMatrix, box.center, box.size * 0.5f, colour);
				break;
			default:
				Edges(canvas, Matrix4x4.identity, c.bounds.center, c.bounds.extents, colour);
				break;
		}
	}

	/// A box's twelve edges, from its centre and half size in a space
	private void Edges(HudCanvas canvas, Matrix4x4 space, Vector3 middle, Vector3 half, Color colour)
	{
		for (int axis = 0; axis < 3; axis++)
		{
			for (int corner = 0; corner < 4; corner++)
			{
				Vector3 offset = Vector3.zero;
				int other = 0;
				for (int k = 0; k < 3; k++)
				{
					if (k == axis)
					{
						continue;
					}
					offset[k] = ((corner >> other) & 1) == 0 ? -half[k] : half[k];
					other++;
				}
				Vector3 along = Vector3.zero;
				along[axis] = half[axis];
				Vector3 from = space.MultiplyPoint3x4(middle + offset - along);
				Vector3 to = space.MultiplyPoint3x4(middle + offset + along);
				WorldLine(canvas, from, to, colour, 1.2f);
			}
		}
	}

	// =================================================================== symbols and readouts
	/// The nose (a W at the window's middle) and the flight path marker (where the ship is heading over the ground)
	private void DrawSymbols(HudCanvas canvas, Vector3 velocity, float speed, Color line)
	{
		Vector2 c = _frame.center;
		canvas.Line(c + new Vector2(-26, 0), c + new Vector2(-12, 0), line, 1.5f);
		canvas.Line(c + new Vector2(-12, 0), c + new Vector2(-6, -7), line, 1.5f);
		canvas.Line(c + new Vector2(-6, -7), c, line, 1.5f);
		canvas.Line(c, c + new Vector2(6, -7), line, 1.5f);
		canvas.Line(c + new Vector2(6, -7), c + new Vector2(12, 0), line, 1.5f);
		canvas.Line(c + new Vector2(12, 0), c + new Vector2(26, 0), line, 1.5f);

		if (speed > 0.5f && ToFrame(_eye + velocity / speed * 1000, out Vector2 fpm) && _frame.Contains(fpm))
		{
			for (int n = 0; n < 10; n++)
			{
				Vector2 from = fpm + new Vector2(Mathf.Cos(n * Mathf.PI / 5), Mathf.Sin(n * Mathf.PI / 5)) * 6;
				Vector2 to = fpm + new Vector2(Mathf.Cos((n + 1) * Mathf.PI / 5), Mathf.Sin((n + 1) * Mathf.PI / 5)) * 6;
				FrameLine(canvas, from, to, line, 1.2f);
			}
			FrameLine(canvas, fpm + new Vector2(-16, 0), fpm + new Vector2(-6, 0), line, 1.2f);
			FrameLine(canvas, fpm + new Vector2(6, 0), fpm + new Vector2(16, 0), line, 1.2f);
			FrameLine(canvas, fpm + new Vector2(0, 6), fpm + new Vector2(0, 13), line, 1.2f);
		}
	}

	/// The window's title, and the warning along its foot (the radar altitude and climb are in the HUD's height box)
	private void DrawReadouts(HudCanvas canvas, Color line, Color warning)
	{
		Color faint = new Color(line.r, line.g, line.b, line.a * 0.6f);
		canvas.Text(new Vector2(_frame.xMin + 10, _frame.yMax - 8), mode == Mode.Automatic ? "Night display  auto" : "Night display", HudLayout.Caption, faint, TextAnchor.UpperLeft);

		if (Warning != null)
		{
			canvas.Text(new Vector2(_frame.center.x, _frame.yMin + 10), Warning, HudLayout.Title, warning, TextAnchor.LowerCenter);
		}
	}

	// =================================================================== helpers
	/// The nearest thing along a ray that isn't the ship or the astronaut (NaN for nothing within reach)
	private float Distance(Vector3 from, Vector3 direction, float reach, out Collider what)
	{
		int count = Physics.RaycastNonAlloc(from, direction, _hits, reach, Layers, QueryTriggerInteraction.Ignore);
		float nearest = float.NaN;
		what = null;
		for (int i = 0; i < count; i++)
		{
			if (Own(_hits[i].collider))
			{
				continue;
			}
			if (float.IsNaN(nearest) || _hits[i].distance < nearest)
			{
				nearest = _hits[i].distance;
				what = _hits[i].collider;
			}
		}
		return nearest;
	}

	/// The flown ship, anything aboard it, and the astronaut
	private bool Own(Collider c)
	{
		Rigidbody attached = c.attachedRigidbody;
		if (attached && (attached == _ship.Rigidbody || attached == _playerBody))
		{
			return true;
		}
		return c.transform.IsChildOf(_ship.transform);
	}

	/// The planet's ground (and any big piece of it): mesh colliders larger than a building
	private static bool IsGround(Collider c)
	{
		return c is TerrainCollider || c is MeshCollider && c.bounds.size.magnitude > GroundSize;
	}

	/// How far the hull reaches from the ship's centre (m), from its own solid colliders
	private static float HullRadius(Ship ship)
	{
		Vector3 middle = ship.Rigidbody.worldCenterOfMass;
		float radius = 3;
		foreach (Collider c in ship.GetComponentsInChildren<Collider>())
		{
			if (c.isTrigger || !c.enabled || c.attachedRigidbody != ship.Rigidbody)
			{
				continue;
			}
			Bounds b = c.bounds;
			radius = Mathf.Max(radius, (b.center - middle).magnitude + b.extents.magnitude);
		}
		return Mathf.Min(radius, 40);
	}
}
