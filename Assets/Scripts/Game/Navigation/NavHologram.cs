using System.Collections.Generic;
using Asteroids;
using UnityEngine;
using UnityEngine.SceneManagement;

/// The navigation station's hologram: an orrery floating over the console. The charted bodies are spheres (the
/// uncharted too, dimmed, with the debug tools on), concentric rings lie in the solar plane round the body it is
/// centred on, and the ship's predicted flight (TrajectoryPredictor.Current) is drawn with its speed along it, red
/// where it would hit a body, with its periapsis and apoapsis marked. Distances are compressed (NavHologramScale) so
/// the whole system fits, and the bodies are drawn enlarged, as orreries do.
///
/// Seated at the navigation station, the mouse moves a pointer; dragging turns the display, the wheel zooms, a click
/// selects a body (its name and distance shown) and a double click centres the display on it (on empty space: back
/// on the body the ship is flying round). The geometry is in the cabin (anyone there sees it); the labels and the
/// pointer are drawn over the screen of the player seated here only (HudCanvas, in the HUD's colours).
///
/// For the burn planner and the autopilot: SelectedBody and SelectionChanged; Display (the transform the display's
/// geometry lives in), ToDisplay/FromDisplay (space offsets from FocusBody to the display and back), PathPoint and
/// NearestPathPoint (the drawn path), DisplayToCanvas; Pointer, PointAt and Click; PointerPressed to take a press
/// (a drag on the path) before the display turns; Source to show another prediction (a planned one).
public class NavHologram : MonoBehaviour
{
	public static NavHologram Instance { get; private set; }

	[Header("Layout")]
	[Tooltip("The display's radius (m)")]
	public float radius = 0.18f;
	[Tooltip("How far in front of the seated eye the display's centre floats (m)")]
	public float distanceFromEye = 0.6f;
	[Tooltip("How far below the seated eye the display's centre floats (m)")]
	public float belowEye = 0.08f;
	[Tooltip("The display is drawn while the camera is this close (m)")]
	public float visibleWithin = 40;

	[Header("Look")]
	public Color planetColour = new(0.36f, 0.85f, 0.7f, 1);
	public Color starColour = new(0.95f, 0.62f, 0.15f, 1);
	public Color shipColour = new(0.85f, 1f, 0.95f, 1);
	public Color pathColour = new(0.45f, 0.9f, 1f, 1);
	public Color impactColour = new(1f, 0.22f, 0.15f, 1);
	public Color gridColour = new(0.36f, 0.85f, 0.7f, 1);
	public Color textColour = new(0.62f, 0.95f, 0.82f, 1);
	public Color dimTextColour = new(0.36f, 0.85f, 0.7f, 0.55f);
	public Color warningColour = new(0.95f, 0.62f, 0.15f, 1);

	[Header("Controls")]
	[Tooltip("Degrees the display turns per pixel dragged")]
	public float turnPerPixel = 0.3f;
	[Tooltip("How much one notch of the wheel zooms")]
	public float zoomStep = 1.3f;
	[Tooltip("How far a press may move (pixels) and still be a click")]
	public float clickSlop = 6;
	public float doubleClickSeconds = 0.4f;
	[Tooltip("How near the pointer (pixels) a body counts as under it, however small it's drawn")]
	public float pickPixels = 16;
	[Tooltip("The display's tilt towards the seat when it comes up (degrees: 0 edge on, 90 from straight above)")]
	public float defaultTilt = 38;

	// ---------------------------------------------------------------- hooks
	/// The prediction drawn: the predictor's own, unless something (the burn planner, a test) shows another
	public System.Func<Trajectory> Source = () => TrajectoryPredictor.Current;

	/// Called when the mouse button goes down at the pointer (canvas position); return true to take the press (to
	/// drag the path, say): then the display neither turns nor selects until the button comes up
	public System.Func<Vector2, bool> PointerPressed;

	public event System.Action<CelestialBody> SelectionChanged;

	/// Called while the labels are drawn (seated here only), for the burn planner's marks and panel: the camera, the
	/// display's centre on the canvas and the canvas height just below the display's own hint line
	public event System.Action<Camera, Vector2, float> DrawingOverlay;

	public CelestialBody SelectedBody { get; private set; }
	/// The body the display is centred on: the one chosen by double click, else the one the ship is flying round
	public CelestialBody FocusBody { get; private set; }
	public bool FollowsShip => !_manualFocus;
	/// The distance (m) from the centre body drawn at the display's edge
	public double Range => _range;
	public NavHologramScale Scale => _scale;
	/// The transform the display's geometry lives in: x and z across the solar plane, y its north, the centre body at
	/// the origin; turned by the mouse
	public Transform Display => _view;
	/// The pointer, in canvas coordinates (HudCanvas: a 1920x1080 reference screen, origin bottom-left)
	public Vector2 Pointer => _pointer;
	/// Seated here, in the player's own seat
	public bool InUse => _ship && _station && _ship.SeatedAt == _station;
	/// The prediction drawn now (null: none)
	public Trajectory Shown { get; private set; }
	/// Milliseconds the last rebuild took (the budget check)
	public float LastBuildMs { get; private set; }
	/// The labels' canvas (the burn planner draws on it too)
	public HudCanvas Canvas => _canvas;
	/// The body under the pointer (null: none)
	public CelestialBody Hovered => _hovered;

	// ---------------------------------------------------------------- state
	private Ship _ship;
	private ShipStation _station;
	private Transform _view;
	private Transform _bodiesRoot;
	private Material _material;
	private Mesh _sphere;
	private NavHologramLines _plane, _path;
	private MeshRenderer _shipMarker;
	private HudCanvas _canvas;
	private MaterialPropertyBlock _block;
	private readonly Dictionary<CelestialBody, MeshRenderer> _spheres = new();
	private readonly List<CelestialBody> _shown = new();
	private readonly List<Vector3> _points = new();
	private readonly List<Color> _pointColours = new();
	private readonly List<Vector3> _pathDisplay = new();
	private readonly List<Vector2> _labelled = new();
	private readonly List<double> _rings = new();
	private static readonly System.Diagnostics.Stopwatch Watch = new();
	private static readonly double[] Steps = { 1, 2, 5 };
	private static readonly Vector3[] Extremes = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };
	private static readonly int TintId = Shader.PropertyToID("_Tint");
	private static readonly int CentreId = Shader.PropertyToID("_NavHoloCentre");
	private static readonly int UpId = Shader.PropertyToID("_NavHoloUp");

	// The solar plane's axes in space: north (the planets' orbits' common axis) and two across it
	private Vector3d _north, _east, _south;
	private bool _hasBasis;
	private CelestialBody _manualFocus;
	private double _range = 1e6, _targetRange = 1e6;
	private NavHologramScale _scale;
	private Vector3d _focusPosition;
	private float _yaw, _tilt;
	private Vector2 _pointer = new(-1, -1);
	private bool _pressed, _pressTaken, _dragging;
	private float _dragged;
	private float _lastClickTime = -10;
	private CelestialBody _lastClickBody;
	private bool _lastClickEmpty;
	private CelestialBody _hovered;
	private int _impactBody = -1;
	private int _redFrom = -1;
	private Vector3 _shipDisplay, _shipVelocityDisplay;
	private float _shipSpeed;

	// ================================================================ installing
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
		AddToShip();
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddToShip();

	/// Over the navigation station's console (once per ship), under the cabin the seat belongs to, so it rides with it
	private static void AddToShip()
	{
		foreach (Ship ship in FindObjectsByType<Ship>(FindObjectsSortMode.InstanceID))
		{
			AddTo(ship);
		}
	}

	private static void AddTo(Ship ship)
	{
		if (!ship.GetComponent<NavAutopilot>())
		{
			ship.gameObject.AddComponent<NavAutopilot>();
		}
		if (ship.GetComponentInChildren<NavHologram>(true))
		{
			return;
		}
		ShipStation station = System.Array.Find(ship.GetComponentsInChildren<ShipStation>(true), s => s.kind == ShipStation.Kind.Navigation);
		if (!station || !station.seatPoint)
		{
			return;
		}
		GameObject go = new GameObject("Navigation Hologram") { layer = station.gameObject.layer };
		go.transform.SetParent(station.seatPoint.parent, false);
		NavHologram hologram = go.AddComponent<NavHologram>();
		hologram._ship = ship;
		hologram._station = station;
		go.AddComponent<NavPlanner>();
	}

	private void Awake()
	{
		Instance = this;
	}

	private void OnDestroy()
	{
		if (Instance == this)
		{
			Instance = null;
		}
		if (_material)
		{
			Destroy(_material);
		}
	}

	private void Start()
	{
		if (!_ship)
		{
			_ship = GetComponentInParent<Ship>();
		}
		if (!_station && _ship)
		{
			_station = System.Array.Find(_ship.GetComponentsInChildren<ShipStation>(true), s => s.kind == ShipStation.Kind.Navigation);
		}
		Shader shader = Shader.Find("Heliopause/Nav Hologram");
		if (!_ship || !_station || !shader)
		{
			Debug.LogWarning("Navigation hologram: " + (!shader ? "its shader is missing" : "no navigation station"));
			enabled = false;
			return;
		}

		// Over the desk, in front of the seated eye; level with the cabin floor, facing the seat. In the cabin's own
		// space (the seat's parent is ours): from world positions millions of metres out, before the first origin
		// shift, it landed 0.4 m off
		Transform seat = _station.seatPoint;
		Vector3 up = seat.localRotation * Vector3.up;
		Vector3 forward = Vector3.ProjectOnPlane(seat.localRotation * Vector3.forward, up).normalized;
		transform.localPosition = seat.localPosition + forward * distanceFromEye - up * belowEye;
		transform.localRotation = Quaternion.LookRotation(forward, up);

		_material = new Material(shader) { name = "Navigation Hologram" };
		// Drawn over everything: a projection of light stands in front of the desk it rises from, and the desk's top
		// hid the display's far half
		_material.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
		_block = new MaterialPropertyBlock();
		_sphere = SphereMesh(16, 12);
		_view = Child("Display", transform);
		_bodiesRoot = Child("Bodies", _view);
		_plane = new NavHologramLines("Solar Plane");
		_path = new NavHologramLines("Flight Path");
		AddRenderer(Child("Solar Plane", _view), _plane.Mesh);
		AddRenderer(Child("Flight Path", _view), _path.Mesh);
		_shipMarker = AddRenderer(Child("Ship", _view), _sphere);
		_canvas = HudCanvas.Create(transform);
		_canvas.gameObject.name = "Navigation Hologram Labels";
		_tilt = defaultTilt;
		_targetRange = _range;
	}

	private Transform Child(string name, Transform parent)
	{
		Transform t = new GameObject(name) { layer = gameObject.layer }.transform;
		t.SetParent(parent, false);
		return t;
	}

	private MeshRenderer AddRenderer(Transform t, Mesh mesh)
	{
		t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer r = t.gameObject.AddComponent<MeshRenderer>();
		r.sharedMaterial = _material;
		r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		r.receiveShadows = false;
		r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
		r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
		return r;
	}

	// ================================================================ the frame
	private void LateUpdate()
	{
		if (!_view)
		{
			return;
		}
		Camera cam = Camera.main;
		bool near = cam && (cam.transform.position - transform.position).sqrMagnitude < visibleWithin * visibleWithin;
		// A single seat's navigation is one of its functions: the shuttle shows the hologram only while it's the one in use
		near &= !_station.keysOnly || InUse;
		if (_view.gameObject.activeSelf != near)
		{
			_view.gameObject.SetActive(near);
		}
		_canvas.Begin();
		if (near && NBodySimulation.Bodies != null)
		{
			bool seated = InUse;
			bool interactive = seated && GameWorld.ShipInputOpen && Time.timeScale > 0;
			if (interactive)
			{
				HandleInput(cam);
			}
			else
			{
				_pressed = false;
			}

			// Seated, every frame; seen from the cabin, a few times a second is plenty
			if (seated || Time.frameCount % 8 == 0 || !_scale.Valid)
			{
				Watch.Restart();
				Rebuild();
				LastBuildMs = (float)Watch.Elapsed.TotalMilliseconds;
			}

			_view.localRotation = Quaternion.AngleAxis(-_tilt, Vector3.right) * Quaternion.AngleAxis(_yaw, Vector3.up);
			Shader.SetGlobalVector(CentreId, transform.position);
			Shader.SetGlobalVector(UpId, transform.up);
			if (interactive && !Hud.ScreenClear)
			{
				DrawOverlay(cam);
			}
		}

		_canvas.End();
	}

	// ================================================================ input
	private void HandleInput(Camera cam)
	{
		Vector2 size = _canvas.Size;
		if (_pointer.x < 0)
		{
			_pointer = DisplayToCanvas(cam, Vector3.zero, out Vector2 centre) ? centre : size * 0.5f;
		}

		// The cursor stays locked (the frontend owns it): the mouse's movement moves a pointer of our own, one to one like
		// a desktop cursor. Mouse X/Y read 0.1 per pixel (the input settings), so ten times that is pixels, then canvas
		// units. (Scaled by the look sensitivity, tuned for turning the camera, it crawled: Majeric, 2026-10-03)
		Vector2 delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * (10 / Mathf.Max(_canvas.ScaleFactor, 1e-3f));

		if (Input.GetMouseButtonDown(0))
		{
			_pressed = true;
			_dragging = false;
			_dragged = 0;
			_pressTaken = PointerPressed != null && PointerPressed(_pointer);
		}

		if (_pressed && Input.GetMouseButton(0))
		{
			if (_pressTaken)
			{
				_pointer += delta;
			}
			else
			{
				// Held: the pointer stays put and the movement turns the display, once it's more than a click's slop
				_dragged += delta.magnitude;
				if (!_dragging && _dragged > clickSlop)
				{
					_dragging = true;
				}
				if (_dragging)
				{
					Turn(-delta.x * turnPerPixel, -delta.y * turnPerPixel);
				}
			}
		}
		else
		{
			if (_pressed && !_pressTaken && !_dragging)
			{
				Click();
			}
			_pressed = false;
			_pointer += delta;
		}

		_pointer = new Vector2(Mathf.Clamp(_pointer.x, 0, size.x), Mathf.Clamp(_pointer.y, 0, size.y));

		float wheel = Input.mouseScrollDelta.y;
		if (wheel != 0)
		{
			Zoom(Mathf.Pow(zoomStep, -wheel));
		}
		_hovered = Pick(cam, _pointer);
	}

	/// Turns the display: yaw about the solar plane's north, tilt towards the seat (degrees)
	public void Turn(float yaw, float tilt)
	{
		_yaw = Mathf.Repeat(_yaw + yaw, 360);
		_tilt = Mathf.Clamp(_tilt + tilt, -30, 89);
	}

	/// Multiplies the range drawn to the edge (above 1 zooms out); eased in over a few frames
	public void Zoom(float factor)
	{
		_targetRange = ClampRange(_targetRange * factor);
	}

	/// Sets the range drawn to the edge (m), at once
	public void SetRange(double metres)
	{
		_targetRange = _range = ClampRange(metres);
	}

	private double ClampRange(double metres)
	{
		double least = FocusBody ? FocusBody.radius * 2.5 : 1000;
		return System.Math.Clamp(metres, least, 6e7);
	}

	/// Moves the pointer (canvas coordinates), as the mouse would
	public void PointAt(Vector2 canvas)
	{
		_pointer = canvas;
	}

	/// A click at the pointer: selects the body under it (or nothing); a second click soon after on the same thing
	/// centres the display on it (on nothing: back on the ship's body)
	public void Click()
	{
		Camera cam = Camera.main;
		CelestialBody body = cam ? Pick(cam, _pointer) : null;
		float now = Time.unscaledTime;
		bool again = now - _lastClickTime < doubleClickSeconds && (body ? body == _lastClickBody : _lastClickEmpty);
		_lastClickTime = again ? -10 : now;
		_lastClickBody = body;
		_lastClickEmpty = !body;
		if (again)
		{
			SetFocus(body);
			return;
		}

		Select(body);
	}

	public void Select(CelestialBody body)
	{
		if (SelectedBody == body)
		{
			return;
		}
		SelectedBody = body;
		SelectionChanged?.Invoke(body);
	}

	/// Centres the display on a body (null: on the body the ship is flying round, following it) and fits the range
	public void SetFocus(CelestialBody body)
	{
		_manualFocus = body;
		if (body)
		{
			ChangeFocus(body);
		}
		else
		{
			FocusBody = null; // picked up again from the ship on the next rebuild
		}
	}

	private void ChangeFocus(CelestialBody body)
	{
		FocusBody = body;
		SetRange(FitRange(body));
	}

	/// The body under a canvas position: the nearest drawn sphere within its drawn size or pickPixels
	private CelestialBody Pick(Camera cam, Vector2 at)
	{
		CelestialBody best = null;
		float bestScore = float.MaxValue;
		foreach (CelestialBody body in _shown)
		{
			if (!_spheres.TryGetValue(body, out MeshRenderer sphere) || !sphere.enabled)
			{
				continue;
			}
			if (!SphereOnCanvas(cam, sphere.transform, out Vector2 centre, out float drawn))
			{
				continue;
			}
			float distance = (centre - at).magnitude;
			float reach = Mathf.Max(drawn + 3, pickPixels);
			if (distance > reach)
			{
				continue;
			}
			float score = distance / reach;
			if (score < bestScore)
			{
				bestScore = score;
				best = body;
			}
		}

		return best;
	}

	// ================================================================ building the display
	private void Rebuild()
	{
		CelestialBody[] bodies = NBodySimulation.Bodies;
		if (!_hasBasis)
		{
			FindSolarPlane(bodies);
		}
		Trajectory trajectory = Source?.Invoke();
		if (trajectory != null && (trajectory.Points.Count == 0 || trajectory.Bodies == null || trajectory.Bodies.Length == 0))
		{
			trajectory = null;
		}
		Shown = trajectory;

		// Centred on the chosen body, else the one the ship is flying round
		CelestialBody focus = _manualFocus ? _manualFocus : ShipBody(trajectory, bodies);
		if (!focus)
		{
			return;
		}
		if (focus != FocusBody)
		{
			ChangeFocus(focus);
		}
		if (System.Math.Abs(_targetRange - _range) > 1e-6 * _range)
		{
			float t = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 10);
			_range = System.Math.Exp(System.Math.Log(_range) + (System.Math.Log(_targetRange) - System.Math.Log(_range)) * t);
		}

		_scale = new NavHologramScale(radius, _range, FocusBody.radius, DrawnRadius(FocusBody), radius * 0.2f);
		_focusPosition = FocusBody.SimPosition;
		Bounds bounds = new Bounds(Vector3.zero, Vector3.one * radius * 3);

		BuildBodies(bodies);
		BuildShip();
		_plane.Clear();
		BuildSolarPlane();
		_plane.Apply(bounds);
		_path.Clear();
		BuildPath(trajectory);
		_path.Apply(bounds);
	}

	/// The solar plane: the common axis of the planets' orbits round the sun (their summed angular momentum, per
	/// unit mass so the giants don't outvote the rest). Until the planets move (held at the start) it waits
	private void FindSolarPlane(CelestialBody[] bodies)
	{
		CelestialBody sun = Sun(bodies);
		Vector3d sum = new Vector3d();
		if (sun)
		{
			foreach (CelestialBody b in bodies)
			{
				if (!b || b.bodyType != CelestialBody.BodyType.Planet)
				{
					continue;
				}
				Vector3d r = b.SimPosition - sun.SimPosition;
				Vector3d v = b.SimVelocity - sun.SimVelocity;
				Vector3d h = Cross(r, v);
				double length = System.Math.Sqrt(h.SqrMagnitude);
				if (length > 0)
				{
					sum += h / length;
				}
			}
		}

		double n = System.Math.Sqrt(sum.SqrMagnitude);
		if (n < 1e-6)
		{
			return;
		}
		_north = sum / n;
		// East: the world's x laid in the plane (any fixed direction would do; this one never changes)
		Vector3d x = new Vector3d(1, 0, 0);
		Vector3d east = x - _north * Dot(x, _north);
		if (east.SqrMagnitude < 1e-6)
		{
			x = new Vector3d(0, 0, 1);
			east = x - _north * Dot(x, _north);
		}

		_east = east / System.Math.Sqrt(east.SqrMagnitude);
		// The third axis makes (east, north, south) turn the way Unity's (x, y, z) do, so nothing is mirrored
		_south = Cross(_east, _north);
		_hasBasis = true;
	}

	/// The body the ship is flying round: the prediction's say, else the smallest sphere of influence it's inside
	private CelestialBody ShipBody(Trajectory trajectory, CelestialBody[] bodies)
	{
		if (trajectory != null)
		{
			int d = trajectory.Points[0].Dominant;
			if (d >= 0 && d < trajectory.Bodies.Length && trajectory.Bodies[d])
			{
				return trajectory.Bodies[d];
			}
		}

		CelestialBody sun = Sun(bodies);
		Vector3d ship = new Vector3d(_ship.Rigidbody.position);
		CelestialBody best = sun;
		double bestSphere = double.MaxValue;
		foreach (CelestialBody b in bodies)
		{
			if (!sun || !b || b == sun || b.Mass <= 0)
			{
				continue;
			}
			// Laplace's sphere of influence round the sun (a moon's is a little generous: near enough for a display)
			double fromSun = System.Math.Sqrt((b.SimPosition - sun.SimPosition).SqrMagnitude);
			double sphere = fromSun * System.Math.Pow(b.Mass / sun.Mass, 0.4);
			double distance = System.Math.Sqrt((ship - b.SimPosition).SqrMagnitude);
			if (distance < sphere && sphere < bestSphere)
			{
				bestSphere = sphere;
				best = b;
			}
		}

		return best ? best : bodies.Length > 0 ? bodies[0] : null;
	}

	/// The range that shows a body's neighbourhood: the ship, if it's near, and the body's moons
	private double FitRange(CelestialBody body)
	{
		CelestialBody[] bodies = NBodySimulation.Bodies;
		CelestialBody sun = Sun(bodies);
		double fromSun = sun && body != sun ? System.Math.Sqrt((body.SimPosition - sun.SimPosition).SqrMagnitude) : double.MaxValue;
		double range = body.radius * 6.0;
		foreach (CelestialBody b in bodies)
		{
			if (!b || b == body || !IsVisible(b))
			{
				continue;
			}
			double d = System.Math.Sqrt((b.SimPosition - body.SimPosition).SqrMagnitude);
			// The sun's family is everything; a planet's, what's close to it and smaller
			if (body == sun || (d < fromSun * 0.25 && b.radius < body.radius))
			{
				range = System.Math.Max(range, d * 1.4);
			}
		}

		double ship = System.Math.Sqrt((new Vector3d(_ship.Rigidbody.position) - body.SimPosition).SqrMagnitude);
		if (ship < fromSun * 0.25 || body == sun)
		{
			range = System.Math.Max(range, ship * 2.2);
		}
		return ClampRange(range);
	}

	private static CelestialBody Sun(CelestialBody[] bodies) => System.Array.Find(bodies, b => b && b.bodyType == CelestialBody.BodyType.Sun);

	private static bool IsVisible(CelestialBody body) => Charts.IsCharted(body) || DebugTools.Enabled;

	/// Bodies are drawn enlarged, by the log of their size: the smallest moon about 1% of the display's radius
	/// across, the sun about 5%
	private float DrawnRadius(CelestialBody body)
	{
		float km = Mathf.Max(body.radius, 500) / 1000f;
		return radius * (0.02f + 0.016f * Mathf.Log10(km));
	}

	private void BuildBodies(CelestialBody[] bodies)
	{
		_shown.Clear();
		foreach (CelestialBody body in bodies)
		{
			if (!body)
			{
				continue;
			}
			if (!_spheres.TryGetValue(body, out MeshRenderer sphere))
			{
				sphere = AddRenderer(Child(body.bodyName, _bodiesRoot), _sphere);
				_spheres[body] = sphere;
			}

			// The centre body always shows (dimmed if uncharted), so the rings are round something
			bool charted = Charts.IsCharted(body);
			bool visible = charted || DebugTools.Enabled || body == FocusBody;
			Vector3 at = body == FocusBody ? Vector3.zero : ToDisplay(body.SimPosition - _focusPosition);
			float size = body == FocusBody ? _scale.FocusDrawn : DrawnRadius(body);
			visible &= at.magnitude <= radius * 1.02f;
			sphere.enabled = visible;
			if (!visible)
			{
				continue;
			}
			_shown.Add(body);
			sphere.transform.localPosition = at;
			sphere.transform.localScale = Vector3.one * size;
			Color colour = IsStar(body) ? starColour : planetColour;
			float brightness = !charted ? 0.35f : body == SelectedBody ? 1.6f : body == _hovered ? 1.25f : 1f;
			if (_impactBody >= 0 && Shown != null && _impactBody < Shown.Bodies.Length && Shown.Bodies[_impactBody] == body)
			{
				colour = impactColour;
			}
			_block.SetColor(TintId, colour * brightness);
			sphere.SetPropertyBlock(_block);
		}
	}

	private static bool IsStar(CelestialBody body) => body.bodyType is CelestialBody.BodyType.Sun or CelestialBody.BodyType.Star;

	private void BuildShip()
	{
		Vector3d offset = new Vector3d(_ship.Rigidbody.position) - _focusPosition;
		_shipDisplay = ToDisplay(offset);
		Vector3d velocity = new Vector3d(_ship.Rigidbody.linearVelocity) - FocusBody.SimVelocity;
		_shipSpeed = (float)System.Math.Sqrt(velocity.SqrMagnitude);
		_shipVelocityDisplay = Vector3.zero;
		if (_shipSpeed > 0.1f)
		{
			// The velocity's direction in the display: where the ship would be a moment later, on the display's scale
			double dt = 0.01 * System.Math.Sqrt(offset.SqrMagnitude) / _shipSpeed + 1e-3;
			_shipVelocityDisplay = (ToDisplay(offset + velocity * dt) - _shipDisplay).normalized;
		}

		bool onDisplay = _shipDisplay.magnitude <= radius * 1.02f;
		_shipMarker.enabled = onDisplay;
		_shipMarker.transform.localPosition = _shipDisplay;
		_shipMarker.transform.localScale = Vector3.one * radius * 0.012f;
		_block.SetColor(TintId, shipColour * 1.4f);
		_shipMarker.SetPropertyBlock(_block);
	}

	/// Rings round the centre body in the solar plane at round distances, the display's edge, four faint spokes,
	/// and the asteroid belt's two edges if it's there
	private void BuildSolarPlane()
	{
		Color faint = gridColour * 0.3f;
		Vector3 x = Vector3.right;
		Vector3 z = Vector3.forward;
		RingDistances();
		foreach (double d in _rings)
		{
			_plane.Circle(Vector3.zero, _scale.Map(d), x, z, faint, 0.0005f);
		}
		_plane.Circle(Vector3.zero, radius, x, z, gridColour * 0.6f, 0.0008f, 128);
		_plane.Circle(Vector3.zero, radius * 1.015f, x, z, gridColour * 0.25f, 0.0005f, 128);
		for (int k = 0; k < 4; k++)
		{
			float a = k * Mathf.PI / 2;
			Vector3 direction = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
			_plane.Segment(direction * _scale.FocusDrawn * 1.15f, direction * radius, gridColour * 0.12f, 0.0004f);
		}

		AsteroidBelt belt = AsteroidBelt.Instance;
		CelestialBody sun = Sun(NBodySimulation.Bodies);
		if (belt && belt.isActiveAndEnabled && sun)
		{
			BeltEdge(sun, belt.settings.innerRadius);
			BeltEdge(sun, belt.settings.outerRadius);
		}
	}

	private void BeltEdge(CelestialBody sun, double ringRadius)
	{
		_points.Clear();
		const int segments = 128;
		Vector3d centre = sun.SimPosition - _focusPosition;
		for (int i = 0; i <= segments; i++)
		{
			double a = i * System.Math.PI * 2 / segments;
			Vector3 p = ToDisplay(centre + _east * (System.Math.Cos(a) * ringRadius) + _south * (System.Math.Sin(a) * ringRadius));
			_points.Add(p.magnitude <= radius ? p : new Vector3(float.NaN, 0, 0));
		}

		_plane.Polyline(_points, null, starColour * 0.22f, 0.0005f);
	}

	/// Round distances between the centre body's surface and the edge: powers of ten, or 1-2-5 steps when fewer
	/// than two of those fit
	private void RingDistances()
	{
		_rings.Clear();
		double from = FocusBody.radius * 1.05;
		double to = _range * 0.97;
		for (double p = System.Math.Pow(10, System.Math.Ceiling(System.Math.Log10(from))); p < to; p *= 10)
		{
			_rings.Add(p);
		}
		if (_rings.Count >= 2)
		{
			return;
		}
		_rings.Clear();
		double decade = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(from)));
		for (; decade < to; decade *= 10)
		{
			foreach (double step in Steps)
			{
				double d = decade * step;
				if (d > from && d < to)
				{
					_rings.Add(d);
				}
			}
		}
	}

	private void BuildPath(Trajectory trajectory)
	{
		_pathDisplay.Clear();
		_impactBody = -1;
		_redFrom = -1;
		if (trajectory != null)
		{
			int focusIndex = System.Array.IndexOf(trajectory.Bodies, FocusBody);
			int count = trajectory.Points.Count;
			int end = trajectory.ImpactIndex >= 0 ? Mathf.Min(trajectory.ImpactIndex + 1, count) : count;
			if (trajectory.ImpactIndex >= 0 && trajectory.ImpactBody >= 0)
			{
				_impactBody = trajectory.ImpactBody;
				_redFrom = ImpactStretch(trajectory);
			}

			_points.Clear();
			_pointColours.Clear();
			double swept = 0.0;
			Vector3d previous = new Vector3d();
			int nextBurn = 0;
			for (int i = 0; i < end; i++)
			{
				Vector3d offset = OffsetFromFocus(trajectory, i, focusIndex);
				// One time round the centre body is enough: further orbits would only draw over the first. Counted from
				// the last burn, so a planned burn further on and the path after it still show
				if (nextBurn < trajectory.BurnIndices.Count && i >= trajectory.BurnIndices[nextBurn])
				{
					swept = 0;
					nextBurn++;
				}

				if (i > 0)
				{
					swept += Angle(previous, offset);
				}
				previous = offset;
				if (swept > System.Math.PI * 2.02)
				{
					break;
				}
				Vector3 p = ToDisplay(offset);
				_pathDisplay.Add(p);
				_points.Add(p.magnitude <= radius * 1.05f ? p : new Vector3(float.NaN, 0, 0));
				// Brightest now, fading into the future; red on the stretch that ends in a body
				float fade = Mathf.Lerp(1f, 0.4f, end > 1 ? i / (float)(end - 1) : 0);
				_pointColours.Add(_redFrom >= 0 && i >= _redFrom ? impactColour * 1.2f : pathColour * fade);
			}

			_path.Polyline(_points, _pointColours, pathColour, 0.0009f);
			BuildBurnMarks(trajectory, focusIndex);
		}

		// The ship's velocity: an arrow from the ship along its flight
		if (_shipMarker.enabled && _shipVelocityDisplay != Vector3.zero)
		{
			Vector3 tip = _shipDisplay + _shipVelocityDisplay * radius * 0.12f;
			_path.Segment(_shipDisplay, tip, shipColour, 0.0008f);
			Vector3 back = -_shipVelocityDisplay * radius * 0.03f;
			Vector3 side = Vector3.Cross(_shipVelocityDisplay, Vector3.up);
			if (side.sqrMagnitude < 1e-6f)
			{
				side = Vector3.Cross(_shipVelocityDisplay, Vector3.right);
			}
			side = side.normalized * radius * 0.018f;
			_path.Segment(tip, tip + back + side, shipColour, 0.0008f);
			_path.Segment(tip, tip + back - side, shipColour, 0.0008f);
		}
	}

	/// Each planned burn on the path (seen by everyone in the cabin): a diamond, and an arrow along its change of
	/// velocity, as long as the burn is big (up to a tenth of the display)
	private void BuildBurnMarks(Trajectory trajectory, int focusIndex)
	{
		foreach (int index in trajectory.BurnIndices)
		{
			if (!PathPoint(index, out Vector3 at) || index < 1)
			{
				continue;
			}
			float size = radius * 0.014f;
			Vector3 a = at + Vector3.right * size;
			Vector3 b = at + Vector3.forward * size;
			Vector3 c = at - Vector3.right * size;
			Vector3 d = at - Vector3.forward * size;
			_path.Segment(a, b, warningColour, 0.0007f);
			_path.Segment(b, c, warningColour, 0.0007f);
			_path.Segment(c, d, warningColour, 0.0007f);
			_path.Segment(d, a, warningColour, 0.0007f);
			Vector3d change = trajectory.Points[index].Velocity - trajectory.Points[index - 1].Velocity;
			double speed = System.Math.Sqrt(change.SqrMagnitude);
			if (speed < 0.05)
			{
				continue;
			}
			Vector3d offset = OffsetFromFocus(trajectory, index, focusIndex);
			double dt = 0.01 * System.Math.Sqrt(offset.SqrMagnitude) / speed + 1e-3;
			Vector3 direction = (ToDisplay(offset + change * dt) - ToDisplay(offset)).normalized;
			float length = radius * Mathf.Lerp(0.03f, 0.1f, Mathf.Clamp01((float)speed / 200));
			_path.Segment(at, at + direction * length, warningColour, 0.0008f);
		}
	}

	/// A point's offset from the centre body at the point's own moment, so an orbit round it closes
	private Vector3d OffsetFromFocus(Trajectory trajectory, int i, int focusIndex)
	{
		Vector3d point = trajectory.Points[i].Position;
		if (focusIndex >= 0 && trajectory.BodyPositions.Count >= (i + 1) * trajectory.Bodies.Length)
		{
			return point - trajectory.BodyAt(i, focusIndex);
		}
		return point - _focusPosition;
	}

	/// Where the stretch that ends in the body begins: back from the impact while the path closes on the body and is
	/// within three of its radii of the surface
	private int ImpactStretch(Trajectory trajectory)
	{
		int body = trajectory.ImpactBody;
		float r = trajectory.Bodies[body] ? trajectory.Bodies[body].radius : 0;
		bool hasBodies = trajectory.BodyPositions.Count >= trajectory.Points.Count * trajectory.Bodies.Length;
		if (!hasBodies)
		{
			return trajectory.ImpactIndex;
		}
		double Distance(int i) => System.Math.Sqrt((trajectory.Points[i].Position - trajectory.BodyAt(i, body)).SqrMagnitude);
		int j = Mathf.Min(trajectory.ImpactIndex, trajectory.Points.Count - 1);
		while (j > 0 && Distance(j - 1) >= Distance(j) && Distance(j - 1) - r < 3 * r)
		{
			j--;
		}
		return j;
	}

	// ================================================================ the overlay (labels and pointer)
	private void DrawOverlay(Camera cam)
	{
		_labelled.Clear();

		// The pointer first, so a label never hides where it is
		Color pointerColour = _hovered ? textColour : dimTextColour;
		_canvas.Circle(_pointer, 7, pointerColour, 1.2f);
		_canvas.Line(_pointer + new Vector2(-12, 0), _pointer + new Vector2(-4, 0), pointerColour, 1.2f);
		_canvas.Line(_pointer + new Vector2(4, 0), _pointer + new Vector2(12, 0), pointerColour, 1.2f);
		_canvas.Line(_pointer + new Vector2(0, -12), _pointer + new Vector2(0, -4), pointerColour, 1.2f);
		_canvas.Line(_pointer + new Vector2(0, 4), _pointer + new Vector2(0, 12), pointerColour, 1.2f);

		// What it's centred on and the scale, above the display; the controls below it
		if (DisplayToCanvas(cam, Vector3.zero, out Vector2 middle))
		{
			// Above and below the display as it's turned: the highest and lowest of its edge and centre sphere
			float top = middle.y;
			float bottom = middle.y;
			foreach (Vector3 corner in Extremes)
			{
				if (!DisplayToCanvas(cam, corner * (corner.y != 0 ? _scale.FocusDrawn : radius), out Vector2 edge))
				{
					continue;
				}
				top = Mathf.Max(top, edge.y);
				bottom = Mathf.Min(bottom, edge.y);
			}

			string title = $"NAVIGATION   centred on {Name(FocusBody)}{(FollowsShip ? "" : "   (double-click empty space: back to the ship)")}";
			_canvas.Text(new Vector2(middle.x, top + 34), title, 15, textColour, TextAnchor.LowerCenter);
			_canvas.Text(new Vector2(middle.x, top + 30), $"edge {Hud.FormatDistance((float)_range)}   (compressed scale)", 13, dimTextColour, TextAnchor.UpperCenter);
			_canvas.Text(new Vector2(middle.x, bottom - 18), "Drag: turn    Wheel: zoom    Click: select    Double-click: centre on it", 13, dimTextColour, TextAnchor.UpperCenter);
			DrawingOverlay?.Invoke(cam, middle, bottom - 40);
		}

		DrawRingLabels(cam);

		// The selected body: brackets, name and distance from the ship
		if (SelectedBody && _spheres.TryGetValue(SelectedBody, out MeshRenderer selectedSphere) && selectedSphere.enabled &&
		    SphereOnCanvas(cam, selectedSphere.transform, out Vector2 at, out float drawn))
		{
			float half = drawn + 8;
			_canvas.Brackets(new Rect(at.x - half, at.y - half, half * 2, half * 2), 6, textColour, 1.4f);
			double distance = System.Math.Sqrt((SelectedBody.SimPosition - new Vector3d(_ship.Rigidbody.position)).SqrMagnitude) - SelectedBody.radius;
			_canvas.Text(at + new Vector2(half + 6, 4), Name(SelectedBody), 16, textColour);
			_canvas.Text(at + new Vector2(half + 6, 0), $"{Hud.FormatDistance((float)distance)} away", 14, textColour, TextAnchor.UpperLeft);
			_labelled.Add(at);
		}

		// The ship, its speed beside it (to its left, if the selected body's label is there)
		if (_shipMarker.enabled && DisplayToCanvas(cam, _shipDisplay, out Vector2 ship))
		{
			string text = $"Ship  {FormatSpeed(_shipSpeed)}";
			if (Crowded(ship, 60))
			{
				_canvas.Text(ship + new Vector2(-10, -8), text, 14, textColour, TextAnchor.UpperRight);
			}
			else
			{
				_canvas.Text(ship + new Vector2(10, -8), text, 14, textColour, TextAnchor.UpperLeft);
			}
			_labelled.Add(ship);
		}

		DrawPathMarks(cam);

		// The other bodies' names, biggest first, skipping any that would land on a label already written
		_shown.Sort((a, b) => b.radius.CompareTo(a.radius));
		foreach (CelestialBody body in _shown)
		{
			if (body == SelectedBody)
			{
				continue;
			}
			if (!SphereOnCanvas(cam, _spheres[body].transform, out Vector2 c, out float r))
			{
				continue;
			}
			bool always = body == FocusBody || body == _hovered;
			if (!always && Crowded(c, 34))
			{
				continue;
			}
			Color colour = Charts.IsCharted(body) ? body == _hovered ? textColour : dimTextColour : dimTextColour * 0.8f;
			_canvas.Text(c + new Vector2(r + 5, 0), Name(body), body == _hovered ? 15 : 13, colour, TextAnchor.MiddleLeft);
			_labelled.Add(c);
		}
	}

	private void DrawRingLabels(Camera cam)
	{
		// On each ring at the display's right as seen from the seat
		Vector3 right = _view.InverseTransformDirection(cam.transform.right);
		right.y = 0;
		if (right.sqrMagnitude < 1e-6f)
		{
			return;
		}
		right.Normalize();
		Vector2 last = new Vector2(-1000, -1000);
		foreach (double d in _rings)
		{
			if (!DisplayToCanvas(cam, right * _scale.Map(d), out Vector2 at) || (at - last).magnitude < 58)
			{
				continue;
			}
			_canvas.Text(at + new Vector2(3, 2), RoundDistance(d), 11, dimTextColour * 0.8f);
			last = at;
		}
	}

	/// Periapsis and apoapsis, the speed at a few points along the path, and where it hits a body
	private void DrawPathMarks(Camera cam)
	{
		Trajectory trajectory = Shown;
		if (trajectory == null || _pathDisplay.Count == 0 || PathExtent() < radius * 0.04f)
		{
			return;
		}

		Apsis(cam, trajectory, trajectory.PeriapsisIndex, "Pe");
		Apsis(cam, trajectory, trajectory.ApoapsisIndex, "Ap");

		// Speeds a quarter, a half and three quarters of the way along the drawn path (relative to the centre body)
		int focusIndex = System.Array.IndexOf(trajectory.Bodies, FocusBody);
		float total = 0f;
		for (int i = 1; i < _pathDisplay.Count; i++)
		{
			total += OnDisplay(i) ? (_pathDisplay[i] - _pathDisplay[i - 1]).magnitude : 0;
		}
		int next = 1;
		float run = 0f;
		for (int i = 1; i < _pathDisplay.Count && next <= 3 && total > radius * 0.05f; i++)
		{
			if (OnDisplay(i))
			{
				run += (_pathDisplay[i] - _pathDisplay[i - 1]).magnitude;
			}
			if (run < total * next / 4f)
			{
				continue;
			}
			next++;
			if (!OnDisplay(i) || !DisplayToCanvas(cam, _pathDisplay[i], out Vector2 at) || Crowded(at, 40))
			{
				continue;
			}
			double speed = RelativeSpeed(trajectory, i, focusIndex);
			_canvas.Circle(at, 2.5f, textColour, 1.2f);
			_canvas.Text(at + new Vector2(6, 2), FormatSpeed((float)speed), 12, dimTextColour);
			_labelled.Add(at);
		}

		// Where it hits, if the drawn path gets that far (it stops after one time round the centre body)
		if (_impactBody >= 0 && trajectory.ImpactIndex >= 0 && trajectory.ImpactIndex < _pathDisplay.Count)
		{
			int last = _pathDisplay.Count - 1;
			if (DisplayToCanvas(cam, _pathDisplay[last], out Vector2 hit))
			{
				const float s = 7;
				_canvas.Line(hit + new Vector2(-s, -s), hit + new Vector2(s, s), impactColour, 2);
				_canvas.Line(hit + new Vector2(-s, s), hit + new Vector2(s, -s), impactColour, 2);
				double when = trajectory.Points[Mathf.Min(last, trajectory.Points.Count - 1)].Time;
				// Outwards from the display's centre, off the body it hits
				DisplayToCanvas(cam, Vector3.zero, out Vector2 centre);
				Vector2 outwards = (hit - centre).sqrMagnitude > 1 ? (hit - centre).normalized : Vector2.right;
				string text = $"IMPACT  {Name(trajectory.Bodies[_impactBody])} in {FormatTime(when)}";
				_canvas.Text(hit + outwards * 14, text, 14, impactColour, outwards.x >= 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
				_labelled.Add(hit);
			}
		}
	}

	/// How far across the drawn path is: centred on a far body, the path is a speck by the ship, and its marks would
	/// only pile up on the ship's label
	private float PathExtent()
	{
		Vector3 min = Vector3.positiveInfinity;
		Vector3 max = Vector3.negativeInfinity;
		foreach (Vector3 p in _pathDisplay)
		{
			min = Vector3.Min(min, p);
			max = Vector3.Max(max, p);
		}

		return (max - min).magnitude;
	}

	private bool OnDisplay(int i) => _pathDisplay[i].magnitude <= radius * 1.05f && _pathDisplay[i - 1].magnitude <= radius * 1.05f;

	private void Apsis(Camera cam, Trajectory trajectory, int index, string name)
	{
		if (index < 0 || index >= _pathDisplay.Count || index >= trajectory.Points.Count)
		{
			return;
		}
		if (_pathDisplay[index].magnitude > radius * 1.05f || !DisplayToCanvas(cam, _pathDisplay[index], out Vector2 at))
		{
			return;
		}
		TrajectoryPoint point = trajectory.Points[index];
		int around = point.Dominant >= 0 && point.Dominant < trajectory.Bodies.Length ? point.Dominant : System.Array.IndexOf(trajectory.Bodies, FocusBody);
		double height = around >= 0 && trajectory.BodyPositions.Count >= (index + 1) * trajectory.Bodies.Length
			? System.Math.Sqrt((point.Position - trajectory.BodyAt(index, around)).SqrMagnitude) - trajectory.Bodies[around].radius
			: double.NaN;
		const float s = 6;
		_canvas.Line(at + new Vector2(0, s), at + new Vector2(s, 0), textColour, 1.4f);
		_canvas.Line(at + new Vector2(s, 0), at + new Vector2(0, -s), textColour, 1.4f);
		_canvas.Line(at + new Vector2(0, -s), at + new Vector2(-s, 0), textColour, 1.4f);
		_canvas.Line(at + new Vector2(-s, 0), at + new Vector2(0, s), textColour, 1.4f);
		string label = double.IsNaN(height) ? name : $"{name} {Hud.FormatDistance((float)height)}   {FormatTime(point.Time)}";
		_canvas.Text(at + new Vector2(9, 0), label, 13, textColour, TextAnchor.MiddleLeft);
		_labelled.Add(at);
	}

	/// The ship's speed at a point relative to the centre body (whose own velocity there is told by its positions
	/// either side)
	private double RelativeSpeed(Trajectory trajectory, int i, int focusIndex)
	{
		Vector3d v = trajectory.Points[i].Velocity;
		int n = trajectory.Points.Count;
		if (focusIndex >= 0 && n > 1 && trajectory.BodyPositions.Count >= n * trajectory.Bodies.Length)
		{
			int a = Mathf.Max(i - 1, 0);
			int b = Mathf.Min(i + 1, n - 1);
			double dt = trajectory.Points[b].Time - trajectory.Points[a].Time;
			if (dt > 0)
			{
				v -= (trajectory.BodyAt(b, focusIndex) - trajectory.BodyAt(a, focusIndex)) / dt;
			}
		}
		else if (FocusBody)
		{
			v -= FocusBody.SimVelocity;
		}

		return System.Math.Sqrt(v.SqrMagnitude);
	}

	private bool Crowded(Vector2 at, float within)
	{
		foreach (Vector2 p in _labelled)
		{
			if ((p - at).sqrMagnitude < within * within)
			{
				return true;
			}
		}

		return false;
	}

	private static string Name(CelestialBody body) =>
		!body ? "nothing" : Charts.IsCharted(body) ? body.bodyName : $"{body.bodyName} (uncharted)";

	// ================================================================ mapping
	/// An offset in space from the centre body (m, the simulation's axes) to its place in the display (Display's
	/// local space, m)
	public Vector3 ToDisplay(Vector3d offset)
	{
		if (!_hasBasis || !_scale.Valid)
		{
			return Vector3.zero;
		}
		return _scale.Map(Dot(offset, _east), Dot(offset, _north), Dot(offset, _south));
	}

	/// The inverse: a place in the display to the offset in space from the centre body it stands for
	public Vector3d FromDisplay(Vector3 display)
	{
		float r = display.magnitude;
		if (!_hasBasis || r < 1e-9f)
		{
			return new Vector3d();
		}
		double d = _scale.Unmap(r) / r;
		return (_east * display.x + _north * display.y + _south * display.z) * d;
	}

	/// A place in the display to a canvas position; false if behind the camera
	public bool DisplayToCanvas(Camera cam, Vector3 display, out Vector2 canvas)
	{
		canvas = default;
		return cam && _view && _canvas && _canvas.WorldToCanvas(cam, _view.TransformPoint(display), out canvas);
	}

	/// A point of the drawn path (an index into Shown.Points) in the display; false when it's off the display
	public bool PathPoint(int index, out Vector3 display)
	{
		display = default;
		if (index < 0 || index >= _pathDisplay.Count)
		{
			return false;
		}
		display = _pathDisplay[index];
		return display.magnitude <= radius * 1.05f;
	}

	/// The point of the drawn path nearest a canvas position, and how far it is (canvas units); -1 if none
	public int NearestPathPoint(Vector2 canvas, out float distance)
	{
		Camera cam = Camera.main;
		int best = -1;
		distance = float.MaxValue;
		for (int i = 0; i < _pathDisplay.Count; i++)
		{
			if (!PathPoint(i, out Vector3 p) || !DisplayToCanvas(cam, p, out Vector2 at))
			{
				continue;
			}
			float d = (at - canvas).magnitude;
			if (d < distance)
			{
				distance = d;
				best = i;
			}
		}

		return best;
	}

	/// A body's sphere on the canvas: its centre and drawn radius (canvas units)
	private bool SphereOnCanvas(Camera cam, Transform sphere, out Vector2 centre, out float drawn)
	{
		drawn = 0;
		if (!_canvas.WorldToCanvas(cam, sphere.position, out centre))
		{
			return false;
		}
		_canvas.WorldToCanvas(cam, sphere.position + cam.transform.right * sphere.lossyScale.x, out Vector2 edge);
		drawn = (edge - centre).magnitude;
		return true;
	}

	// ================================================================ helpers
	private static double Dot(Vector3d a, Vector3d b) => a.x * b.x + a.y * b.y + a.z * b.z;

	private static double Angle(Vector3d a, Vector3d b)
	{
		double la = System.Math.Sqrt(a.SqrMagnitude);
		double lb = System.Math.Sqrt(b.SqrMagnitude);
		if (la < 1e-9 || lb < 1e-9)
		{
			return 0;
		}
		return System.Math.Acos(System.Math.Clamp(Dot(a, b) / (la * lb), -1, 1));
	}

	private static Vector3d Cross(Vector3d a, Vector3d b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

	/// A ring's distance, as short as it goes: "20 km", "1.5 Mm"
	public static string RoundDistance(double metres) =>
		metres >= 1e6 ? $"{metres / 1e6:0.#} Mm" : metres >= 1e3 ? $"{metres / 1e3:0.#} km" : $"{metres:0} m";

	public static string FormatSpeed(float metresPerSecond) =>
		metresPerSecond >= 1000 ? $"{metresPerSecond / 1000:F2} km/s" : $"{metresPerSecond:F0} m/s";

	public static string FormatTime(double seconds)
	{
		if (seconds < 60)
		{
			return $"{seconds:F0} s";
		}
		if (seconds < 3600)
		{
			return $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}";
		}
		return $"{(int)(seconds / 3600)} h {(int)(seconds % 3600 / 60):00} min";
	}

	/// A unit sphere (radius 1), its normals out, for the bodies' shells; UV w = 0 marks it a surface for the shader
	private static Mesh SphereMesh(int around, int rings)
	{
		List<Vector3> vertices = new List<Vector3>();
		List<Vector4> uvs = new List<Vector4>();
		List<Color> colours = new List<Color>();
		List<int> indices = new List<int>();
		for (int j = 0; j <= rings; j++)
		{
			float v = Mathf.PI * j / rings;
			for (int i = 0; i <= around; i++)
			{
				float u = Mathf.PI * 2 * i / around;
				vertices.Add(new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)));
				uvs.Add(Vector4.zero);
				colours.Add(Color.white);
			}
		}

		for (int j = 0; j < rings; j++)
		{
			for (int i = 0; i < around; i++)
			{
				int a = j * (around + 1) + i;
				int b = a + around + 1;
				indices.Add(a);
				indices.Add(a + 1);
				indices.Add(b);
				indices.Add(a + 1);
				indices.Add(b + 1);
				indices.Add(b);
			}
		}

		Mesh mesh = new Mesh { name = "Hologram Sphere" };
		mesh.SetVertices(vertices);
		mesh.SetNormals(vertices);
		mesh.SetUVs(0, uvs);
		mesh.SetColors(colours);
		mesh.SetTriangles(indices, 0);
		mesh.RecalculateBounds();
		return mesh;
	}
}
