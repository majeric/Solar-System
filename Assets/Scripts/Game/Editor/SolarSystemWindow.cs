using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// A top-down map of the whole solar system in its own window, apart from the Scene view: at solar-system scale the
/// Scene view can't show a moon's orbit and the companion star's at once, and its camera fights the floating origin.
///
/// The paths are predicted the way the game moves the bodies (NBodySimulation): every body pulls on every other,
/// velocities are stepped first and then positions, in double precision. Only the prediction is simulated; the scene
/// is never touched until an edit is applied.
///
/// Orbital properties are worked out from each body's state relative to its parent (the body whose Hill sphere it
/// sits in, as OrbitHierarchy decides for the Solar System Scaler), treating the pair as a two-body orbit. Edits
/// rewrite the body's position and initial velocity (undoable), carrying its moons along with it.
public class SolarSystemWindow : EditorWindow
{
	/// One body on the map: a scene body, or one only made at runtime (the companion star), which can't be edited
	private class Body
	{
		public CelestialBody component;
		public string name;
		public CelestialBody.BodyType type;
		public float radius, gravity, mass;
		public Vector3d position, velocity;
		public int primary = -1;
		public bool ghost;

		// Two-body orbit round the primary
		public double distance, speed, semiMajor, eccentricity, periapsis, apoapsis, period, inclination;
		public double hill = double.PositiveInfinity;
		public bool bound;
	}

	// Paths keep at most this many points per body, however many steps are simulated
	private const int MaxPoints = 4000;
	private const float PanelWidth = 320;
	private const double MinMetresPerPixel = 1;
	private const double MaxMetresPerPixel = 300_000;

	// Moons further out than this share of their planet's Hill sphere tend to be pulled away (the project's rule)
	private const double StableHillShare = 0.35;

	private readonly List<Body> _bodies = new();
	private Vector3 _systemNormal = Vector3.back;
	private Vector3 _right = Vector3.right;
	private Vector3 _up = Vector3.up;

	// Predicted paths, in world space, one array per body (same indices as _bodies when they were made)
	private Vector3d[][] _paths;
	private int _pathCount;
	private int _pathHash;
	private bool _pathsPlaying;
	private string[] _pathNames;
	private double[,] _closest;
	private double[] _minToPrimary, _maxToPrimary;

	// View: centre of the map in plane coordinates and the zoom
	private double _centreX, _centreY;
	private double _metresPerPixel = 20_000;
	private bool _framed;
	private Vector2 _mapSize;

	private CelestialBody _selected;
	private bool _selectedGhost;
	private string _frameName = "";

	// Prediction settings
	private int _steps = 200_000;
	private float _timeStep = 1;
	private bool _autoRecompute = true;
	private bool _showEmber = true;
	private float _sizeScale = 1;

	// Staged edits, and the values they were loaded from (to tell what's been changed)
	private float _editDistance, _editPhase, _editEccentricity, _editRadius, _editGravity;
	private int _editAtApoapsis;
	private float _loadedDistance, _loadedPhase, _loadedEccentricity, _loadedRadius, _loadedGravity;
	private int _loadedAtApoapsis;
	private string _editKey;

	// Validation
	private float _validateHours = 1;
	private string _validationReport = "";
	private string _validationLine = "";
	private string _validationFor = "";
	private bool _showReport;

	private Vector2 _panelScroll;
	private bool _dragMoved;
	private Vector2 _dragStart;
	private int _lastSeenHash;
	private GUIStyle _labelStyle, _selectedLabelStyle;
	private Vector3[] _lineBuffer = new Vector3[MaxPoints + 2];

	private static readonly string[] PointNames = { "Periapsis", "Apoapsis" };

	[MenuItem("Tools/Solar System/Orbit Map")]
	private static void Open()
	{
		GetWindow<SolarSystemWindow>("Orbit Map");
	}

	private void OnEnable()
	{
		Undo.undoRedoPerformed += Repaint;
	}

	private void OnDisable()
	{
		Undo.undoRedoPerformed -= Repaint;
	}

	/// Polled ten times a second: repaints when the scene's bodies change (an inspector edit, an undo), and all the
	/// time while playing so the bodies are seen moving
	private void OnInspectorUpdate()
	{
		if (Application.isPlaying)
		{
			Repaint();
			return;
		}

		int hash = SceneHash();
		if (hash != _lastSeenHash)
		{
			_lastSeenHash = hash;
			Repaint();
		}
	}

	/// Picking a body in the Hierarchy picks it on the map too
	private void OnSelectionChange()
	{
		GameObject go = Selection.activeGameObject;
		if (!go)
		{
			return;
		}
		CelestialBody body = go.GetComponentInParent<CelestialBody>();
		if (body && body != _selected)
		{
			_selected = body;
			_selectedGhost = false;
			Repaint();
		}
	}

	private void OnGUI()
	{
		EnsureStyles();
		Event e = Event.current;

		// Gathered on Layout only, so every event of one GUI pass sees the same bodies (GUILayout needs that)
		if (e.type == EventType.Layout)
		{
			Gather();
			UpdatePaths();
		}

		float toolbarHeight = 21f;
		float panelWidth = Mathf.Min(PanelWidth, position.width * 0.45f);
		Rect toolbarRect = new Rect(0, 0, position.width, toolbarHeight);
		Rect mapRect = new Rect(0, toolbarHeight, position.width - panelWidth, position.height - toolbarHeight);
		Rect panelRect = new Rect(position.width - panelWidth, toolbarHeight, panelWidth, position.height - toolbarHeight);
		_mapSize = mapRect.size;

		if (!_framed && _bodies.Count > 0 && _mapSize.x > 10)
		{
			FrameAll();
			_framed = true;
		}

		DrawToolbar(toolbarRect);
		DrawPanel(panelRect);
		HandleMapInput(mapRect);
		if (e.type == EventType.Repaint)
		{
			DrawMap(mapRect);
		}
	}

	#region Gathering

	/// Reads the bodies: from the scene in edit mode (transform position and initial velocity, what the game starts
	/// from), or the live simulation state while playing
	private void Gather()
	{
		List<Body> list = new List<Body>();
		if (Application.isPlaying)
		{
			CelestialBody[] live = null;
			if (FindFirstObjectByType<NBodySimulation>())
			{
				live = NBodySimulation.Bodies;
			}

			if (live != null)
			{
				foreach (CelestialBody b in live)
				{
					if (!b)
					{
						continue;
					}
					list.Add(new Body
					{
						component = b, name = b.bodyName, type = b.bodyType, radius = b.radius, gravity = b.surfaceGravity,
						mass = b.Mass, position = b.SimPosition, velocity = b.SimVelocity
					});
				}
			}
		}
		else
		{
			foreach (CelestialBody b in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				list.Add(new Body
				{
					component = b, name = b.bodyName, type = b.bodyType, radius = b.radius, gravity = b.surfaceGravity,
					mass = MassOf(b.surfaceGravity, b.radius), position = new Vector3d(b.transform.position),
					velocity = new Vector3d(b.initialVelocity)
				});
			}

			// The companion star is only made when the game starts (BinaryStar.Install, in any scene with an n-body
			// simulation); it pulls on everything, so it's predicted too, where it will start
			if (_showEmber && FindFirstObjectByType<NBodySimulation>())
			{
				Body ember = EmberGhost(list);
				if (ember != null)
				{
					list.Add(ember);
				}
			}
		}

		// Tour order: the sun, then each planet by distance followed by its moons
		float[] masses = new float[list.Count];
		Vector3[] positions = new Vector3[list.Count];
		for (int i = 0; i < list.Count; i++)
		{
			masses[i] = list[i].mass;
			positions[i] = list[i].position.ToVector3();
		}

		List<int> order = OrbitHierarchy.TourOrder(masses, positions);
		_bodies.Clear();
		foreach (int i in order)
		{
			_bodies.Add(list[i]);
		}

		for (int i = 0; i < _bodies.Count; i++)
		{
			masses[i] = _bodies[i].mass;
			positions[i] = _bodies[i].position.ToVector3();
		}

		int[] primary = OrbitHierarchy.FindPrimaries(masses, positions);
		for (int i = 0; i < _bodies.Count; i++)
		{
			_bodies[i].primary = primary[i];
		}

		FindPlane();
		foreach (Body b in _bodies)
		{
			if (b.primary >= 0)
			{
				Elements(b, _bodies[b.primary]);
			}
		}
	}

	/// Where BinaryStar will put the red dwarf: the same sums as BinaryStar.Start, from the scene's starting state
	private Body EmberGhost(List<Body> bodies)
	{
		Body sun = null;
		Body reference = null;
		foreach (Body b in bodies)
		{
			if (b.type == CelestialBody.BodyType.Sun)
			{
				sun = b;
			}
			else if (b.type == CelestialBody.BodyType.Planet && (reference == null || b.mass > reference.mass))
			{
				reference = b;
			}
		}

		if (sun == null)
		{
			return null;
		}

		// Its settings, from a BinaryStar placed in the scene, else the defaults the game adds one with
		string starName = "Ember";
		float separation = 20_000_000f;
		float massShare = 0.08f;
		float radius = 40_000f;
		BinaryStar existing = FindFirstObjectByType<BinaryStar>();
		if (existing)
		{
			starName = existing.starName;
			separation = existing.separation;
			massShare = existing.massShare;
			radius = existing.radius;
		}

		Vector3 normal = Vector3.up;
		if (reference != null)
		{
			Vector3 h = Vector3.Cross((reference.position - sun.position).ToVector3(), (reference.velocity - sun.velocity).ToVector3());
			if (h.sqrMagnitude > 0)
			{
				normal = h.normalized;
			}
		}

		Vector3 axis = Mathf.Abs(normal.x) < 0.6f ? Vector3.right : Vector3.up;
		Vector3 outward = Vector3.ProjectOnPlane(axis, normal).normalized;
		float mass = sun.mass * massShare / (1 - massShare);
		float speed = Mathf.Sqrt(Universe.gravitationalConstant * (sun.mass + mass) / separation);
		float gravity = Universe.gravitationalConstant * mass / (radius * radius);
		return new Body
		{
			component = null, ghost = true, name = starName, type = CelestialBody.BodyType.Star, radius = radius,
			gravity = gravity, mass = MassOf(gravity, radius),
			position = sun.position + new Vector3d(outward * separation),
			velocity = sun.velocity + new Vector3d(Vector3.Cross(normal, outward) * speed)
		};
	}

	/// The plane the bodies orbit in, from the system's total angular momentum about its barycentre. The map looks
	/// at it the way the Scene view's 2D mode looks at XY (right = +X, up = +Y), which this project's orbits lie in.
	private void FindPlane()
	{
		double totalMass = 0;
		Vector3d centre = new Vector3d();
		Vector3d drift = new Vector3d();
		foreach (Body b in _bodies)
		{
			totalMass += b.mass;
			centre += b.position * b.mass;
			drift += b.velocity * b.mass;
		}

		if (totalMass <= 0)
		{
			return;
		}
		centre /= totalMass;
		drift /= totalMass;

		Vector3d momentum = new Vector3d();
		foreach (Body b in _bodies)
		{
			momentum += Cross(b.position - centre, b.velocity - drift) * b.mass;
		}

		Vector3 n = Normalised(momentum);
		if (n.sqrMagnitude < 0.5f)
		{
			n = Vector3.back;
		}

		// Snap to an axis when within half a degree, so a nearly flat system gets a square-on map
		if (Mathf.Abs(n.z) > 0.99996f)
		{
			n = new Vector3(0, 0, Mathf.Sign(n.z));
		}
		else if (Mathf.Abs(n.y) > 0.99996f)
		{
			n = new Vector3(0, Mathf.Sign(n.y), 0);
		}
		else if (Mathf.Abs(n.x) > 0.99996f)
		{
			n = new Vector3(Mathf.Sign(n.x), 0, 0);
		}
		_systemNormal = n;

		// Viewing direction: along +Z (like the 2D Scene view) for a plane facing Z, else looking down
		Vector3 forward = n;
		if (Mathf.Abs(forward.z) >= Mathf.Abs(forward.y))
		{
			if (forward.z < 0)
			{
				forward = -forward;
			}
		}
		else if (forward.y > 0)
		{
			forward = -forward;
		}

		Vector3 up = Vector3.ProjectOnPlane(Mathf.Abs(forward.y) < 0.9f ? Vector3.up : Vector3.forward, forward).normalized;
		_up = up;
		_right = Vector3.Cross(up, forward).normalized;
	}

	/// Two-body orbit of a body round its primary, from their relative position and velocity
	private void Elements(Body b, Body p)
	{
		Vector3d r = b.position - p.position;
		Vector3d v = b.velocity - p.velocity;
		double mu = Universe.gravitationalConstant * ((double)p.mass + b.mass);
		double d = Magnitude(r);
		double s = Magnitude(v);
		Vector3d h = Cross(r, v);
		double hm = Magnitude(h);
		double energy = s * s / 2 - mu / d;
		Vector3d eVector = Cross(v, h) / mu - r / d;

		b.distance = d;
		b.speed = s;
		b.eccentricity = Magnitude(eVector);
		b.bound = energy < 0;
		b.semiMajor = b.bound ? -mu / (2 * energy) : double.PositiveInfinity;
		b.period = b.bound ? 2 * System.Math.PI * System.Math.Sqrt(b.semiMajor * b.semiMajor * b.semiMajor / mu) : double.PositiveInfinity;
		b.periapsis = hm * hm / mu / (1 + b.eccentricity);
		b.apoapsis = b.bound ? b.semiMajor * (1 + b.eccentricity) : double.PositiveInfinity;
		double cos = hm > 0 ? Dot(h, _systemNormal) / hm : 1;
		b.inclination = System.Math.Acos(System.Math.Max(-1, System.Math.Min(1, cos))) * 180 / System.Math.PI;
		double nearest = b.bound ? b.periapsis : d;
		b.hill = p.mass > 0 ? nearest * System.Math.Pow(b.mass / (3.0 * p.mass), 1.0 / 3.0) : double.PositiveInfinity;
	}

	/// Changes whenever anything the prediction depends on changes (edit mode only: while playing it always would)
	private int StateHash()
	{
		unchecked
		{
			int h = 17;
			h = h * 31 + _bodies.Count;
			foreach (Body b in _bodies)
			{
				h = h * 31 + (b.name ?? "").GetHashCode();
				h = h * 31 + b.position.x.GetHashCode();
				h = h * 31 + b.position.y.GetHashCode();
				h = h * 31 + b.position.z.GetHashCode();
				h = h * 31 + b.velocity.x.GetHashCode();
				h = h * 31 + b.velocity.y.GetHashCode();
				h = h * 31 + b.velocity.z.GetHashCode();
				h = h * 31 + b.radius.GetHashCode();
				h = h * 31 + b.gravity.GetHashCode();
			}

			return h;
		}
	}

	/// A cheap look at the scene's bodies, without regathering (which only happens on a GUI Layout pass)
	private int SceneHash()
	{
		unchecked
		{
			int h = _showEmber ? 1 : 0;
			foreach (CelestialBody b in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				h = h * 31 + b.transform.position.GetHashCode();
				h = h * 31 + b.initialVelocity.GetHashCode();
				h = h * 31 + b.radius.GetHashCode();
				h = h * 31 + b.surfaceGravity.GetHashCode();
			}

			return h;
		}
	}

	private int PathHash()
	{
		unchecked
		{
			return (StateHash() * 31 + _steps) * 31 + _timeStep.GetHashCode();
		}
	}

	#endregion

	#region Prediction

	/// Keeps the predicted paths up to date: in edit mode when the scene or the settings change (if auto), while
	/// playing only when there are none yet or the bodies changed (the live state changes every frame)
	private void UpdatePaths()
	{
		if (_bodies.Count == 0)
		{
			return;
		}
		bool playing = Application.isPlaying;
		bool missing = _paths == null || _paths.Length != _bodies.Count || _pathsPlaying != playing || !SameNames();
		if (missing || (!playing && _autoRecompute && PathHash() != _pathHash))
		{
			Recompute();
		}
	}

	private bool SameNames()
	{
		if (_pathNames == null || _pathNames.Length != _bodies.Count)
		{
			return false;
		}
		for (int i = 0; i < _bodies.Count; i++)
		{
			if (_pathNames[i] != _bodies[i].name)
			{
				return false;
			}
		}

		return true;
	}

	/// Steps the bodies forward exactly as NBodySimulation does (all velocities, then all positions), recording
	/// every so many steps, then measures closest approaches between every pair along the way
	private void Recompute()
	{
		int n = _bodies.Count;
		int steps = Mathf.Max(1, _steps);
		double dt = Mathf.Max(0.0001f, _timeStep);
		int stride = Mathf.Max(1, Mathf.CeilToInt(steps / (float)MaxPoints));
		int capacity = steps / stride + 1;

		Vector3d[] pos = new Vector3d[n];
		Vector3d[] vel = new Vector3d[n];
		double[] masses = new double[n];
		Vector3d[] acc = new Vector3d[n];
		_paths = new Vector3d[n][];
		_pathNames = new string[n];
		for (int i = 0; i < n; i++)
		{
			pos[i] = _bodies[i].position;
			vel[i] = _bodies[i].velocity;
			masses[i] = _bodies[i].mass;
			_paths[i] = new Vector3d[capacity];
			_paths[i][0] = pos[i];
			_pathNames[i] = _bodies[i].name;
		}

		int recorded = 1;
		double g = Universe.gravitationalConstant;
		bool showProgress = (double)steps * n * n > 5e7;
		try
		{
			for (int step = 1; step <= steps; step++)
			{
				if (showProgress && step % 20000 == 0 &&
				    EditorUtility.DisplayCancelableProgressBar("Predicting orbits", $"Step {step:N0} of {steps:N0}", step / (float)steps))
				{
					break;
				}

				for (int i = 0; i < n; i++)
				{
					Vector3d a = new Vector3d();
					for (int j = 0; j < n; j++)
					{
						if (i == j)
						{
							continue;
						}
						Vector3d delta = pos[j] - pos[i];
						double sqrDst = delta.SqrMagnitude;
						if (sqrDst < 1e-6)
						{
							continue;
						}
						a += delta * (g * masses[j] / (sqrDst * System.Math.Sqrt(sqrDst)));
					}

					acc[i] = a;
				}

				for (int i = 0; i < n; i++)
				{
					vel[i] += acc[i] * dt;
				}
				for (int i = 0; i < n; i++)
				{
					pos[i] += vel[i] * dt;
				}

				if (step % stride == 0 && recorded < capacity)
				{
					for (int i = 0; i < n; i++)
					{
						_paths[i][recorded] = pos[i];
					}
					recorded++;
				}
			}
		}
		finally
		{
			if (showProgress)
			{
				EditorUtility.ClearProgressBar();
			}
		}

		_pathCount = recorded;
		_pathHash = PathHash();
		_pathsPlaying = Application.isPlaying;
		MeasureApproaches();
	}

	/// Closest approach of every pair, and each body's nearest and furthest from its primary, along the prediction
	/// (sampled at the recorded points, so a very fast fly-by can be missed)
	private void MeasureApproaches()
	{
		int n = _bodies.Count;
		_closest = new double[n, n];
		_minToPrimary = new double[n];
		_maxToPrimary = new double[n];
		for (int i = 0; i < n; i++)
		{
			_minToPrimary[i] = double.PositiveInfinity;
			_maxToPrimary[i] = 0;
			for (int j = 0; j < n; j++)
			{
				_closest[i, j] = double.PositiveInfinity;
			}
		}

		for (int k = 0; k < _pathCount; k++)
		{
			for (int i = 0; i < n; i++)
			{
				for (int j = i + 1; j < n; j++)
				{
					double d = Magnitude(_paths[i][k] - _paths[j][k]);
					if (d < _closest[i, j])
					{
						_closest[i, j] = d;
						_closest[j, i] = d;
					}
				}

				int p = _bodies[i].primary;
				if (p >= 0)
				{
					double d = Magnitude(_paths[i][k] - _paths[p][k]);
					if (d < _minToPrimary[i])
					{
						_minToPrimary[i] = d;
					}
					if (d > _maxToPrimary[i])
					{
						_maxToPrimary[i] = d;
					}
				}
			}
		}
	}

	#endregion

	#region Map

	private void DrawToolbar(Rect rect)
	{
		GUILayout.BeginArea(rect);
		GUILayout.BeginHorizontal(EditorStyles.toolbar);
		if (GUILayout.Button("Frame all", EditorStyles.toolbarButton))
		{
			FrameAll();
		}
		using (new EditorGUI.DisabledScope(SelectedIndex() < 0))
		{
			if (GUILayout.Button("Frame selected", EditorStyles.toolbarButton))
			{
				FrameSelected();
			}
		}

		if (GUILayout.Button("Recompute", EditorStyles.toolbarButton))
		{
			Recompute();
		}

		GUILayout.Space(8);
		GUILayout.Label("Relative to", EditorStyles.miniLabel);
		string[] options = new string[_bodies.Count + 1];
		options[0] = "None";
		int current = 0;
		for (int i = 0; i < _bodies.Count; i++)
		{
			options[i + 1] = _bodies[i].name;
			if (_bodies[i].name == _frameName)
			{
				current = i + 1;
			}
		}

		int chosen = EditorGUILayout.Popup(current, options, EditorStyles.toolbarPopup, GUILayout.Width(140));
		if (chosen != current)
		{
			// Keep the view on the same spot of the map when the frame changes
			int oldFrame = FrameIndex();
			_frameName = chosen == 0 ? "" : _bodies[chosen - 1].name;
			int newFrame = FrameIndex();
			Shift(oldFrame, newFrame);
		}

		GUILayout.FlexibleSpace();
		GUILayout.Label(Application.isPlaying ? "Playing: read-only" : "Edit mode", EditorStyles.miniLabel);
		GUILayout.EndHorizontal();
		GUILayout.EndArea();
	}

	private void Shift(int oldFrame, int newFrame)
	{
		Vector3d offset = new Vector3d();
		if (oldFrame >= 0)
		{
			offset += _bodies[oldFrame].position;
		}
		if (newFrame >= 0)
		{
			offset -= _bodies[newFrame].position;
		}
		_centreX += Dot(offset, _right);
		_centreY += Dot(offset, _up);
	}

	private void HandleMapInput(Rect mapRect)
	{
		Event e = Event.current;
		int id = GUIUtility.GetControlID(FocusType.Passive);
		switch (e.GetTypeForControl(id))
		{
			case EventType.MouseDown:
				if (mapRect.Contains(e.mousePosition) && e.button <= 2)
				{
					GUIUtility.hotControl = id;
					_dragMoved = false;
					_dragStart = e.mousePosition;
					e.Use();
				}

				break;
			case EventType.MouseDrag:
				if (GUIUtility.hotControl == id)
				{
					if ((e.mousePosition - _dragStart).sqrMagnitude > 9)
					{
						_dragMoved = true;
					}
					_centreX -= e.delta.x * _metresPerPixel;
					_centreY += e.delta.y * _metresPerPixel;
					e.Use();
					Repaint();
				}

				break;
			case EventType.MouseUp:
				if (GUIUtility.hotControl == id)
				{
					GUIUtility.hotControl = 0;
					if (!_dragMoved && e.button == 0)
					{
						Pick(e.mousePosition - mapRect.position);
					}
					e.Use();
					Repaint();
				}

				break;
			case EventType.ScrollWheel:
				if (mapRect.Contains(e.mousePosition))
				{
					ZoomAbout(e.mousePosition - mapRect.position, System.Math.Pow(1.07, e.delta.y));
					e.Use();
					Repaint();
				}

				break;
		}
	}

	/// Zooms keeping the point under the cursor still
	private void ZoomAbout(Vector2 local, double factor)
	{
		double dx = local.x - _mapSize.x * 0.5;
		double dy = local.y - _mapSize.y * 0.5;
		double worldX = _centreX + dx * _metresPerPixel;
		double worldY = _centreY - dy * _metresPerPixel;
		_metresPerPixel = Clamp(_metresPerPixel * factor, MinMetresPerPixel, MaxMetresPerPixel);
		_centreX = worldX - dx * _metresPerPixel;
		_centreY = worldY + dy * _metresPerPixel;
	}

	private void Pick(Vector2 local)
	{
		int best = -1;
		float bestDistance = float.MaxValue;
		for (int i = 0; i < _bodies.Count; i++)
		{
			Vector2 p = ToScreen(DisplayPosition(i));
			float d = Vector2.Distance(p, local);
			if (d < DiscRadius(_bodies[i]) + 5 && d < bestDistance)
			{
				best = i;
				bestDistance = d;
			}
		}

		if (best < 0)
		{
			return;
		}
		Select(best);
	}

	private void Select(int index)
	{
		Body b = _bodies[index];
		_selected = b.component;
		_selectedGhost = b.ghost;
		if (b.component)
		{
			Selection.activeGameObject = b.component.gameObject;
		}
	}

	private int SelectedIndex()
	{
		for (int i = 0; i < _bodies.Count; i++)
		{
			if (_selectedGhost ? _bodies[i].ghost : _selected && _bodies[i].component == _selected)
			{
				return i;
			}
		}

		return -1;
	}

	private int FrameIndex()
	{
		if (string.IsNullOrEmpty(_frameName))
		{
			return -1;
		}
		for (int i = 0; i < _bodies.Count; i++)
		{
			if (_bodies[i].name == _frameName)
			{
				return i;
			}
		}

		return -1;
	}

	private void FrameAll()
	{
		if (_bodies.Count == 0)
		{
			return;
		}
		double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;

		void Include(Vector2d p)
		{
			minX = System.Math.Min(minX, p.x);
			maxX = System.Math.Max(maxX, p.x);
			minY = System.Math.Min(minY, p.y);
			maxY = System.Math.Max(maxY, p.y);
		}

		for (int i = 0; i < _bodies.Count; i++)
		{
			Include(DisplayPosition(i));
			if (PathsValid())
			{
				for (int k = 0; k < _pathCount; k += 8)
				{
					Include(PathPosition(i, k));
				}
			}
		}

		FrameBox(minX, minY, maxX, maxY);
	}

	/// Centres on the selected body, fitting its moons' orbits if it has any, else a close view of it
	private void FrameSelected()
	{
		int i = SelectedIndex();
		if (i < 0)
		{
			return;
		}
		double extent = _bodies[i].radius * 30.0;
		for (int j = 0; j < _bodies.Count; j++)
		{
			if (_bodies[j].primary == i)
			{
				extent = System.Math.Max(extent, _bodies[j].distance * 1.3);
			}
		}

		Vector2d p = DisplayPosition(i);
		FrameBox(p.x - extent, p.y - extent, p.x + extent, p.y + extent);
	}

	private void FrameBox(double minX, double minY, double maxX, double maxY)
	{
		_centreX = (minX + maxX) / 2;
		_centreY = (minY + maxY) / 2;
		double w = System.Math.Max(1, maxX - minX);
		double h = System.Math.Max(1, maxY - minY);
		double sizeX = System.Math.Max(10, _mapSize.x * 0.9);
		double sizeY = System.Math.Max(10, _mapSize.y * 0.9);
		_metresPerPixel = Clamp(System.Math.Max(w / sizeX, h / sizeY), MinMetresPerPixel, MaxMetresPerPixel);
		Repaint();
	}

	private bool PathsValid()
	{
		return _paths != null && _paths.Length == _bodies.Count && _pathCount > 0;
	}

	/// A body's current position on the map (plane coordinates, relative to the frame body if one is chosen)
	private Vector2d DisplayPosition(int i)
	{
		Vector3d p = _bodies[i].position;
		int frame = FrameIndex();
		if (frame >= 0)
		{
			p -= _bodies[frame].position;
		}
		return new Vector2d(Dot(p, _right), Dot(p, _up));
	}

	private Vector2d PathPosition(int i, int k)
	{
		Vector3d p = _paths[i][k];
		int frame = FrameIndex();
		if (frame >= 0)
		{
			p -= _paths[frame][k];
		}
		return new Vector2d(Dot(p, _right), Dot(p, _up));
	}

	private Vector2 ToScreen(Vector2d p)
	{
		return new Vector2((float)(_mapSize.x * 0.5 + (p.x - _centreX) / _metresPerPixel),
			(float)(_mapSize.y * 0.5 - (p.y - _centreY) / _metresPerPixel));
	}

	private float DiscRadius(Body b)
	{
		float min;
		switch (b.type)
		{
			case CelestialBody.BodyType.Sun: min = 8; break;
			case CelestialBody.BodyType.Star: min = 6; break;
			case CelestialBody.BodyType.Planet: min = 5; break;
			case CelestialBody.BodyType.Moon: min = 3.5f; break;
			default: min = 3; break;
		}

		return Mathf.Max(min, (float)(b.radius * _sizeScale / _metresPerPixel));
	}

	private static Color ColourOf(Body b)
	{
		switch (b.type)
		{
			case CelestialBody.BodyType.Sun: return new Color(1f, 0.85f, 0.35f);
			case CelestialBody.BodyType.Star: return new Color(1f, 0.4f, 0.22f);
			case CelestialBody.BodyType.Planet: return new Color(0.45f, 0.72f, 1f);
			case CelestialBody.BodyType.Moon: return new Color(0.75f, 0.75f, 0.78f);
			default: return new Color(0.45f, 0.95f, 0.55f);
		}
	}

	private void DrawMap(Rect mapRect)
	{
		GUI.BeginClip(mapRect);
		EditorGUI.DrawRect(new Rect(0, 0, mapRect.width, mapRect.height), new Color(0.07f, 0.08f, 0.1f));
		Color previousColour = Handles.color;
		int selected = SelectedIndex();
		int frame = FrameIndex();

		// Predicted paths
		if (PathsValid())
		{
			for (int i = 0; i < _bodies.Count; i++)
			{
				if (i == frame)
				{
					continue;
				}
				Color colour = ColourOf(_bodies[i]);
				colour.a = i == selected ? 0.95f : 0.45f;
				Handles.color = colour;
				DrawPath(i, i == selected ? 2.5f : 1.5f);
			}
		}

		// Hill sphere of the selection, and the stable share of its planet's for moons
		if (selected >= 0)
		{
			Body b = _bodies[selected];
			Vector2 centre = ToScreen(DisplayPosition(selected));
			if (!double.IsInfinity(b.hill))
			{
				DrawCircle(centre, (float)(b.hill / _metresPerPixel), new Color(0.6f, 0.8f, 1f, 0.35f), 1);
			}

			int planet = HasMoons(selected) ? selected : b.primary >= 0 && _bodies[b.primary].primary >= 0 ? b.primary : -1;
			if (planet >= 0 && !double.IsInfinity(_bodies[planet].hill))
			{
				DrawCircle(ToScreen(DisplayPosition(planet)), (float)(_bodies[planet].hill * StableHillShare / _metresPerPixel), new Color(1f, 0.6f, 0.2f, 0.4f), 1);
			}

			DrawEditPreview(selected);
		}

		// Bodies and names
		for (int i = 0; i < _bodies.Count; i++)
		{
			Body b = _bodies[i];
			Vector2 p = ToScreen(DisplayPosition(i));
			float r = DiscRadius(b);
			if (p.x < -r - 200 || p.y < -r - 20 || p.x > mapRect.width + r || p.y > mapRect.height + r)
			{
				continue;
			}
			Color colour = ColourOf(b);
			if (b.ghost)
			{
				colour.a = 0.6f;
			}
			Handles.color = colour;
			Handles.DrawSolidDisc(new Vector3(p.x, p.y, 0), Vector3.forward, r);
			if (i == selected)
			{
				DrawCircle(p, r + 3, Color.white, 2);
			}

			if (ShowLabel(i, p))
			{
				string label = b.ghost ? b.name + " (at start)" : b.name;
				GUI.Label(new Rect(p.x + r + 3, p.y - 8, 200, 16), label, i == selected ? _selectedLabelStyle : _labelStyle);
			}
		}

		DrawScaleBar(mapRect);
		Handles.color = previousColour;
		GUI.EndClip();
	}

	/// Draws a path as polylines, broken where it runs far off the map (huge pixel coordinates draw badly)
	private void DrawPath(int i, float width)
	{
		const float limit = 20000;
		int count = 0;
		for (int k = 0; k < _pathCount; k++)
		{
			Vector2 s = ToScreen(PathPosition(i, k));
			bool inside = s.x > -limit && s.y > -limit && s.x < _mapSize.x + limit && s.y < _mapSize.y + limit;
			if (inside)
			{
				_lineBuffer[count++] = new Vector3(s.x, s.y, 0);
			}

			if ((!inside || k == _pathCount - 1) && count > 0)
			{
				if (count > 1)
				{
					Handles.DrawAAPolyLine(width, count, _lineBuffer);
				}
				count = 0;
			}
		}
	}

	private void DrawCircle(Vector2 centre, float radius, Color colour, float width)
	{
		if (radius < 1 || radius > 50000)
		{
			return;
		}
		const int segments = 72;
		Vector3[] points = new Vector3[segments + 1];
		for (int k = 0; k <= segments; k++)
		{
			float a = k * Mathf.PI * 2 / segments;
			points[k] = new Vector3(centre.x + Mathf.Cos(a) * radius, centre.y + Mathf.Sin(a) * radius, 0);
		}

		Handles.color = colour;
		Handles.DrawAAPolyLine(width, points);
	}

	/// The staged orbit, as a Kepler ellipse round the parent, before it's applied
	private void DrawEditPreview(int i)
	{
		Body b = _bodies[i];
		if (b.primary < 0 || b.ghost || !OrbitEdited())
		{
			return;
		}
		float mass = MassOf(_editGravity, _editRadius);
		StagedOrbit(i, _editDistance * 1000f, _editPhase, _editEccentricity, _editAtApoapsis == 1, mass, out Vector3 rel, out Vector3 velRel);
		float mu = Universe.gravitationalConstant * (_bodies[b.primary].mass + mass);
		Vector2d parent = DisplayPosition(b.primary);
		Vector3 h = Vector3.Cross(rel, velRel);
		Vector3 eVector = Vector3.Cross(velRel, h) / mu - rel.normalized;
		float e = eVector.magnitude;
		if (e >= 1 || h.sqrMagnitude <= 0)
		{
			return;
		}
		float semiLatus = h.sqrMagnitude / mu;
		Vector3 axisP = e > 1e-5f ? eVector / e : rel.normalized;
		Vector3 axisQ = Vector3.Cross(h.normalized, axisP);
		const int segments = 180;
		Vector3[] points = new Vector3[segments + 1];
		for (int k = 0; k <= segments; k++)
		{
			float nu = k * Mathf.PI * 2 / segments;
			float r = semiLatus / (1 + e * Mathf.Cos(nu));
			Vector3 world = (axisP * Mathf.Cos(nu) + axisQ * Mathf.Sin(nu)) * r;
			Vector2 s = ToScreen(new Vector2d(parent.x + Vector3.Dot(world, _right), parent.y + Vector3.Dot(world, _up)));
			points[k] = new Vector3(s.x, s.y, 0);
		}

		Handles.color = new Color(1f, 1f, 1f, 0.8f);
		Handles.DrawAAPolyLine(1.5f, points);
		Vector2 at = ToScreen(new Vector2d(parent.x + Vector3.Dot(rel, _right), parent.y + Vector3.Dot(rel, _up)));
		DrawCircle(at, DiscRadius(b) + 2, Color.white, 1.5f);
	}

	/// Names for the sun and planets always; for moons only once they're far enough from their planet to read
	private bool ShowLabel(int i, Vector2 screen)
	{
		Body b = _bodies[i];
		if (i == SelectedIndex() || b.primary < 0)
		{
			return true;
		}
		Body p = _bodies[b.primary];
		if (p.primary < 0)
		{
			return true;
		}
		return Vector2.Distance(screen, ToScreen(DisplayPosition(b.primary))) > 28;
	}

	private void DrawScaleBar(Rect mapRect)
	{
		double metres = 120 * _metresPerPixel;
		double magnitude = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(metres)));
		double nice = metres / magnitude >= 5 ? 5 * magnitude : metres / magnitude >= 2 ? 2 * magnitude : magnitude;
		float pixels = (float)(nice / _metresPerPixel);
		float y = mapRect.height - 14;
		Vector3[] points = new[] { new Vector3(12, y - 4, 0), new Vector3(12, y, 0), new Vector3(12 + pixels, y, 0), new Vector3(12 + pixels, y - 4, 0) };
		Handles.color = new Color(1, 1, 1, 0.7f);
		Handles.DrawAAPolyLine(1.5f, points);
		GUI.Label(new Rect(12, y - 20, 200, 16), Km(nice), _labelStyle);
	}

	private bool HasMoons(int i)
	{
		for (int j = 0; j < _bodies.Count; j++)
		{
			if (_bodies[j].primary == i)
			{
				return true;
			}
		}

		return false;
	}

	#endregion

	#region Panel

	private void DrawPanel(Rect rect)
	{
		GUILayout.BeginArea(rect);
		_panelScroll = EditorGUILayout.BeginScrollView(_panelScroll);

		if (_bodies.Count == 0)
		{
			EditorGUILayout.HelpBox("No celestial bodies in the open scene.", MessageType.Info);
		}
		else
		{
			int i = SelectedIndex();
			if (i < 0)
			{
				EditorGUILayout.HelpBox("Click a body on the map to see and edit its orbit. Drag to pan, scroll to zoom.", MessageType.Info);
			}
			else
			{
				DrawProperties(i);
				DrawWarnings(i);
				DrawEditing(i);
				DrawValidation(i);
			}

			DrawPredictionSettings();
		}

		EditorGUILayout.EndScrollView();
		GUILayout.EndArea();
	}

	private void DrawProperties(int i)
	{
		Body b = _bodies[i];
		EditorGUILayout.LabelField(b.name, EditorStyles.boldLabel);
		EditorGUILayout.LabelField("Type", b.type.ToString());
		if (b.ghost)
		{
			EditorGUILayout.HelpBox("Made when the game starts (BinaryStar), so it can't be edited here. Shown where it will start.", MessageType.None);
		}

		if (b.primary >= 0)
		{
			Body p = _bodies[b.primary];
			EditorGUILayout.LabelField("Orbits", p.name);
			EditorGUILayout.LabelField("Distance", Km(b.distance));
			EditorGUILayout.LabelField("Speed", $"{b.speed:0.0} m/s (relative)");
			EditorGUILayout.LabelField("Period", b.bound ? Duration(b.period) : "unbound");
			EditorGUILayout.LabelField("Eccentricity", b.eccentricity.ToString("0.000"));
			EditorGUILayout.LabelField("Inclination", $"{b.inclination:0.0}°");
			EditorGUILayout.LabelField("Periapsis", Km(b.periapsis));
			EditorGUILayout.LabelField("Apoapsis", b.bound ? Km(b.apoapsis) : "—");
			EditorGUILayout.LabelField("Hill radius", Km(b.hill));
			if (PathsValid() && _minToPrimary != null && i < _minToPrimary.Length && !double.IsInfinity(_minToPrimary[i]))
			{
				EditorGUILayout.LabelField("Predicted", $"{Km(_minToPrimary[i])} – {Km(_maxToPrimary[i])}");
			}
		}
		else
		{
			EditorGUILayout.LabelField("Orbits", "— (centre of the system)");
		}

		EditorGUILayout.LabelField("Radius", Km(b.radius));
		EditorGUILayout.LabelField("Surface gravity", $"{b.gravity:0.##} m/s²");
		EditorGUILayout.LabelField("Mass", b.mass.ToString("0.00e0", CultureInfo.InvariantCulture) + " kg");
	}

	private void DrawWarnings(int i)
	{
		List<string> warnings = Warnings(i);
		if (warnings.Count == 0)
		{
			return;
		}
		EditorGUILayout.Space();
		foreach (string w in warnings)
		{
			EditorGUILayout.HelpBox(w, MessageType.Warning);
		}
	}

	/// Problems with a body's orbit: from its two-body orbit (unbound, too far out for a moon, crossing a
	/// neighbour's orbit) and from the prediction (close passes and collisions with bodies other than its own family)
	private List<string> Warnings(int i)
	{
		List<string> list = new List<string>();
		Body b = _bodies[i];
		if (b.primary < 0)
		{
			return list;
		}
		Body parent = _bodies[b.primary];

		if (!b.bound)
		{
			list.Add($"Not bound to {parent.name}: it will fly off.");
		}

		if (parent.primary >= 0 && !double.IsInfinity(parent.hill) && parent.hill > 0)
		{
			double share = (b.bound ? b.apoapsis : b.distance) / parent.hill;
			if (share > StableHillShare)
			{
				list.Add($"Reaches {share:0.00} of {parent.name}'s Hill radius (over {StableHillShare}): may be pulled away.");
			}
		}

		for (int j = 0; j < _bodies.Count; j++)
		{
			Body other = _bodies[j];
			if (j == i || other.primary != b.primary || !b.bound || !other.bound)
			{
				continue;
			}
			double gap = System.Math.Max(other.periapsis - b.apoapsis, b.periapsis - other.apoapsis);
			if (gap < 0)
			{
				list.Add($"Orbit crosses {other.name}'s orbit.");
			}
			else if (gap < System.Math.Max(b.hill, other.hill))
			{
				list.Add($"Orbit passes within a Hill radius of {other.name}'s orbit ({Km(gap)} apart).");
			}
		}

		if (PathsValid() && _closest != null && _closest.GetLength(0) == _bodies.Count)
		{
			for (int j = 0; j < _bodies.Count; j++)
			{
				if (j == i || IsAncestor(j, i) || IsAncestor(i, j))
				{
					continue;
				}
				Body other = _bodies[j];
				double closest = _closest[i, j];
				if (closest < b.radius + other.radius)
				{
					list.Add($"Predicted to collide with {other.name}.");
				}
				else if (closest < other.hill || closest < b.hill)
				{
					string whose = closest < other.hill ? other.name : b.name;
					list.Add($"Predicted to pass {Km(closest)} from {other.name}, inside {whose}'s Hill sphere.");
				}
			}
		}

		return list;
	}

	/// Whether a is b's primary, or its primary's primary, and so on
	private bool IsAncestor(int a, int b)
	{
		int p = _bodies[b].primary;
		for (int guard = 0; p >= 0 && guard < _bodies.Count; guard++)
		{
			if (p == a)
			{
				return true;
			}
			p = _bodies[p].primary;
		}

		return false;
	}

	private void DrawEditing(int i)
	{
		Body b = _bodies[i];
		string key = (b.component ? b.component.GetHashCode().ToString() : b.name) + ":" + StateHash();
		if (key != _editKey || Application.isPlaying)
		{
			LoadEditFields(i);
			_editKey = key;
		}

		EditorGUILayout.Space();
		EditorGUILayout.LabelField("Edit", EditorStyles.boldLabel);
		using (new EditorGUI.DisabledScope(Application.isPlaying || b.ghost || !b.component))
		{
			if (b.primary >= 0)
			{
				_editDistance = Mathf.Max(0.001f, EditorGUILayout.FloatField(new GUIContent("Distance (km)", "Distance from " + _bodies[b.primary].name), _editDistance));
				_editPhase = EditorGUILayout.Slider(new GUIContent("Phase (°)", "Angle round its parent on the map, from the right, anticlockwise"), _editPhase, -180, 180);
				_editEccentricity = EditorGUILayout.Slider(new GUIContent("Eccentricity", "Set by the speed at the current point, which becomes the periapsis or apoapsis"), _editEccentricity, 0, 0.95f);
				_editAtApoapsis = EditorGUILayout.Popup("Current point", _editAtApoapsis, PointNames);
				float mass = MassOf(_editGravity, _editRadius);
				float mu = Universe.gravitationalConstant * (_bodies[b.primary].mass + mass);
				float speed = Mathf.Sqrt(mu * (_editAtApoapsis == 1 ? 1 - _editEccentricity : 1 + _editEccentricity) / (_editDistance * 1000f));
				EditorGUILayout.LabelField("→ Speed", $"{speed:0.0} m/s relative");
			}

			_editRadius = Mathf.Max(1, EditorGUILayout.FloatField("Radius (m)", _editRadius));
			_editGravity = Mathf.Max(0.0001f, EditorGUILayout.FloatField("Surface gravity", _editGravity));
			EditorGUILayout.LabelField("→ Mass", MassOf(_editGravity, _editRadius).ToString("0.00e0", CultureInfo.InvariantCulture) + " kg");

			bool changed = OrbitEdited() || SizeEdited();
			GUILayout.BeginHorizontal();
			using (new EditorGUI.DisabledScope(!changed))
			{
				if (GUILayout.Button("Apply"))
				{
					ApplyEdits(i, false);
				}
				if (GUILayout.Button("Revert"))
				{
					LoadEditFields(i);
				}
			}

			using (new EditorGUI.DisabledScope(b.primary < 0))
			{
				if (GUILayout.Button(new GUIContent("Circular orbit", "Circular speed for its current distance, round its parent")))
				{
					ApplyEdits(i, true);
				}
			}

			GUILayout.EndHorizontal();

			if (HasMoons(i))
			{
				EditorGUILayout.HelpBox("Its moons move with it. Changing its mass changes their orbits: use Circular orbit on each moon after.", MessageType.None);
			}
		}
	}

	private void LoadEditFields(int i)
	{
		Body b = _bodies[i];
		_loadedDistance = _editDistance = (float)(b.distance / 1000);
		_loadedPhase = _editPhase = b.primary >= 0 ? MapPhase((b.position - _bodies[b.primary].position).ToVector3()) : 0;
		_loadedEccentricity = _editEccentricity = Mathf.Clamp((float)b.eccentricity, 0, 0.95f);
		// Beyond the semi-major axis it's nearer its apoapsis than its periapsis
		_loadedAtApoapsis = _editAtApoapsis = b.bound && b.distance > b.semiMajor ? 1 : 0;
		_loadedRadius = _editRadius = b.radius;
		_loadedGravity = _editGravity = b.gravity;
	}

	private bool OrbitEdited()
	{
		return !Mathf.Approximately(_editDistance, _loadedDistance) || !Mathf.Approximately(_editPhase, _loadedPhase) ||
		       !Mathf.Approximately(_editEccentricity, _loadedEccentricity) || _editAtApoapsis != _loadedAtApoapsis;
	}

	private bool SizeEdited()
	{
		return !Mathf.Approximately(_editRadius, _loadedRadius) || !Mathf.Approximately(_editGravity, _loadedGravity);
	}

	/// Angle of an offset on the map, in degrees anticlockwise from the map's right
	private float MapPhase(Vector3 offset)
	{
		return Mathf.Atan2(Vector3.Dot(offset, _up), Vector3.Dot(offset, _right)) * Mathf.Rad2Deg;
	}

	/// The orbit an edit asks for, relative to the parent: the body at the given distance and phase, moving
	/// square to its parent in its current orbital plane (so inclination and direction of travel are kept), at the
	/// speed that makes that point the periapsis or apoapsis of the given eccentricity
	private void StagedOrbit(int i, float distance, float phase, float eccentricity, bool atApoapsis, float mass, out Vector3 rel, out Vector3 velRel)
	{
		Body b = _bodies[i];
		Body p = _bodies[b.primary];
		Vector3 r = (b.position - p.position).ToVector3();
		Vector3 v = (b.velocity - p.velocity).ToVector3();
		Vector3 normal = Vector3.Cross(r, v);
		normal = normal.sqrMagnitude > 1e-6f ? normal.normalized : _systemNormal;
		Vector3 radial = r.normalized;
		Vector3 prograde = Vector3.Cross(normal, radial).normalized;

		// Turn within the orbital plane, in whichever sense turns it anticlockwise on the map
		float phase0 = MapPhase(r) * Mathf.Deg2Rad;
		Vector3 mapAnticlockwise = -Mathf.Sin(phase0) * _right + Mathf.Cos(phase0) * _up;
		float sense = Vector3.Dot(prograde, mapAnticlockwise) >= 0 ? 1f : -1f;
		float turn = Mathf.DeltaAngle(phase0 * Mathf.Rad2Deg, phase) * Mathf.Deg2Rad * sense;
		Vector3 direction = (radial * Mathf.Cos(turn) + prograde * Mathf.Sin(turn)).normalized;

		float mu = Universe.gravitationalConstant * (p.mass + mass);
		float speed = Mathf.Sqrt(mu * (atApoapsis ? 1 - eccentricity : 1 + eccentricity) / distance);
		rel = direction * distance;
		velRel = Vector3.Cross(normal, direction).normalized * speed;
	}

	/// Writes the edit into the scene (undoable). The body's moons, and their moons, move by the same offset and
	/// get the same change of velocity, so they keep circling it.
	private void ApplyEdits(int i, bool circular)
	{
		Body b = _bodies[i];
		CelestialBody body = b.component;
		if (!body || Application.isPlaying)
		{
			return;
		}

		List<CelestialBody> family = new List<CelestialBody>();
		for (int j = 0; j < _bodies.Count; j++)
		{
			if (IsAncestor(i, j) && _bodies[j].component)
			{
				family.Add(_bodies[j].component);
			}
		}

		Undo.SetCurrentGroupName(circular ? "Circular orbit" : "Edit orbit");
		int group = Undo.GetCurrentGroup();

		if (!circular && SizeEdited())
		{
			Undo.RecordObject(body, "Edit body");
			Rigidbody rb = body.GetComponent<Rigidbody>();
			if (rb)
			{
				Undo.RecordObject(rb, "Edit body");
			}
			body.radius = _editRadius;
			body.surfaceGravity = _editGravity;
			body.RecalculateMass();

			// As CelestialBody.OnValidate and the scaler do: the mesh follows the radius
			BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
			if (placeholder)
			{
				Undo.RecordObject(placeholder.transform, "Edit body");
				placeholder.transform.localScale = Vector3.one * body.radius;
			}

			CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>(true);
			if (generator)
			{
				Undo.RecordObject(generator.transform, "Edit body");
				generator.transform.localScale = Vector3.one * body.radius;
			}

			Dirty(body);
		}

		if (b.primary >= 0 && (circular || OrbitEdited()))
		{
			Body p = _bodies[b.primary];
			float mass = MassOf(body.surfaceGravity, body.radius);
			Vector3 rel, velRel;
			if (circular)
			{
				Vector3 current = (b.position - p.position).ToVector3();
				StagedOrbit(i, current.magnitude, MapPhase(current), 0, false, mass, out rel, out velRel);
			}
			else
			{
				StagedOrbit(i, _editDistance * 1000f, _editPhase, _editEccentricity, _editAtApoapsis == 1, mass, out rel, out velRel);
			}

			Vector3 newPosition = (p.position + new Vector3d(rel)).ToVector3();
			Vector3 newVelocity = (p.velocity + new Vector3d(velRel)).ToVector3();
			Vector3 offset = newPosition - body.transform.position;
			Vector3 kick = newVelocity - body.initialVelocity;
			Move(body, offset, kick);
			foreach (CelestialBody member in family)
			{
				Move(member, offset, kick);
			}
		}

		Undo.CollapseUndoOperations(group);
		EditorSceneManager.MarkSceneDirty(body.gameObject.scene);
		_editKey = null;
		Repaint();
	}

	private static void Move(CelestialBody body, Vector3 offset, Vector3 kick)
	{
		Undo.RecordObject(body.transform, "Edit orbit");
		Undo.RecordObject(body, "Edit orbit");
		body.transform.position += offset;
		body.initialVelocity += kick;
		Dirty(body);
		Dirty(body.transform);
	}

	private static void Dirty(Object target)
	{
		EditorUtility.SetDirty(target);
		if (PrefabUtility.IsPartOfPrefabInstance(target))
		{
			PrefabUtility.RecordPrefabInstancePropertyModifications(target);
		}
	}

	/// Runs the Solar System Scaler's full validation (the same integration as the game, at the physics time step)
	/// and picks out this body's line: nearest and furthest from its parent
	private void DrawValidation(int i)
	{
		Body b = _bodies[i];
		EditorGUILayout.Space();
		EditorGUILayout.LabelField("Validate", EditorStyles.boldLabel);
		_validateHours = Mathf.Max(0.01f, EditorGUILayout.FloatField("Hours to simulate", _validateHours));
		using (new EditorGUI.DisabledScope(Application.isPlaying))
		{
			if (GUILayout.Button($"Validate (simulate {_validateHours:0.##} h)"))
			{
				float duration = _validateHours * 3600f;
				try
				{
					SolarSystemScalerWindow.OrbitSnapshot snapshot = SolarSystemScalerWindow.TakeSnapshot();
					_validationReport = SolarSystemScalerWindow.ValidateOrbits(snapshot, duration, (t, progress) =>
						EditorUtility.DisplayCancelableProgressBar("Validating orbits", $"t = {t:F0} / {duration:F0} s", progress));
				}
				finally
				{
					EditorUtility.ClearProgressBar();
				}

				_validationFor = "";
			}
		}

		if (string.IsNullOrEmpty(_validationReport))
		{
			return;
		}

		string name = b.component ? b.component.gameObject.name : b.name;
		if (_validationFor != name)
		{
			_validationLine = ValidationLine(name);
			_validationFor = name;
		}

		if (!string.IsNullOrEmpty(_validationLine))
		{
			EditorGUILayout.HelpBox(_validationLine, MessageType.None);
		}
		_showReport = EditorGUILayout.Foldout(_showReport, "Full report (scene bodies only, not Ember)");
		if (_showReport)
		{
			EditorGUILayout.TextArea(_validationReport);
		}
	}

	/// The report's line for a body is "  name → parent: initial, min/initial, max/initial[  ⚠ UNSTABLE]"
	private string ValidationLine(string name)
	{
		string prefix = "  " + name + " → ";
		foreach (string line in _validationReport.Split('\n'))
		{
			if (!line.StartsWith(prefix))
			{
				continue;
			}
			int colon = line.LastIndexOf(": ", System.StringComparison.Ordinal);
			if (colon < 0)
			{
				return line.Trim();
			}
			string[] parts = line.Substring(colon + 2).Split(new[] { ", " }, System.StringSplitOptions.None);
			if (parts.Length >= 3 &&
			    double.TryParse(parts[0], NumberStyles.Float, CultureInfo.CurrentCulture, out double initial) &&
			    double.TryParse(parts[1], NumberStyles.Float, CultureInfo.CurrentCulture, out double low) &&
			    double.TryParse(parts[2].Trim().Split(' ')[0], NumberStyles.Float, CultureInfo.CurrentCulture, out double high))
			{
				string unstable = line.Contains("UNSTABLE") ? "\nUnstable: strays below half or beyond twice its distance." : "";
				return $"Distance to {line.Substring(prefix.Length, colon - prefix.Length)}: {Km(initial * low)} – {Km(initial * high)} (starts {Km(initial)}){unstable}";
			}

			return line.Trim();
		}

		return "Not in the report (it has no parent, or isn't in the scene).";
	}

	private void DrawPredictionSettings()
	{
		EditorGUILayout.Space();
		EditorGUILayout.LabelField("Prediction", EditorStyles.boldLabel);
		_steps = Mathf.Clamp(EditorGUILayout.IntField("Steps", _steps), 1, 20_000_000);
		_timeStep = Mathf.Max(0.001f, EditorGUILayout.FloatField(new GUIContent("Step (s)", $"The game steps at {Universe.physicsTimeStep} s; bigger steps see further for the same work, less exactly"), _timeStep));
		EditorGUILayout.LabelField("→ Looks ahead", Duration(_steps * (double)_timeStep));
		_autoRecompute = EditorGUILayout.Toggle("Auto recompute", _autoRecompute);
		using (new EditorGUI.DisabledScope(Application.isPlaying))
		{
			_showEmber = EditorGUILayout.Toggle(new GUIContent("Include Ember", "The companion star the game adds at start"), _showEmber);
		}

		_sizeScale = EditorGUILayout.Slider("Body size ×", _sizeScale, 1, 100);
		if (PathsValid() && !Application.isPlaying && PathHash() != _pathHash)
		{
			EditorGUILayout.HelpBox("Paths are out of date: press Recompute.", MessageType.Info);
		}
	}

	#endregion

	#region Helpers

	private void EnsureStyles()
	{
		if (_labelStyle != null)
		{
			return;
		}
		_labelStyle = new GUIStyle(EditorStyles.miniLabel);
		_labelStyle.normal.textColor = new Color(0.85f, 0.87f, 0.9f);
		_selectedLabelStyle = new GUIStyle(EditorStyles.miniBoldLabel);
		_selectedLabelStyle.normal.textColor = Color.white;
	}

	/// Mass as the game works it out (CelestialBody.RecalculateMass), in the same float arithmetic
	private static float MassOf(float gravity, float radius)
	{
		return gravity * radius * radius / Universe.gravitationalConstant;
	}

	private static string Km(double metres)
	{
		if (double.IsInfinity(metres) || double.IsNaN(metres))
		{
			return "∞";
		}
		if (metres < 1000)
		{
			return $"{metres:0} m";
		}
		if (metres < 100_000)
		{
			return $"{metres / 1000:0.##} km";
		}
		return $"{metres / 1000:N0} km";
	}

	private static string Duration(double seconds)
	{
		if (double.IsInfinity(seconds) || double.IsNaN(seconds))
		{
			return "∞";
		}
		if (seconds < 120)
		{
			return $"{seconds:0.#} s";
		}
		if (seconds < 7200)
		{
			return $"{seconds / 60:0.#} min";
		}
		if (seconds < 172_800)
		{
			return $"{seconds / 3600:0.#} h";
		}
		return $"{seconds / 86400:0.#} days";
	}

	private static double Clamp(double value, double min, double max)
	{
		return value < min ? min : value > max ? max : value;
	}

	private static double Magnitude(Vector3d v)
	{
		return System.Math.Sqrt(v.SqrMagnitude);
	}

	private static double Dot(Vector3d a, Vector3 b)
	{
		return a.x * b.x + a.y * b.y + a.z * b.z;
	}

	private static Vector3d Cross(Vector3d a, Vector3d b)
	{
		return new Vector3d(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
	}

	private static Vector3 Normalised(Vector3d v)
	{
		double m = Magnitude(v);
		return m > 0 ? (v / m).ToVector3() : Vector3.zero;
	}

	/// A point on the map in double precision (plane coordinates in metres)
	private struct Vector2d
	{
		public readonly double x, y;

		public Vector2d(double x, double y)
		{
			this.x = x;
			this.y = y;
		}
	}

	#endregion
}
