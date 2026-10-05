using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// The burn planner at the navigation station, drawn on the hologram (NavHologram) with the same pointer and left
/// button: click the predicted path to add a burn there; drag a burn's mark along the path to move it in time; drag
/// one of its six handles (prograde and retrograde, normal and anti-normal, radial out and in) to change it, Shift
/// for fine changes; Delete removes it. The path drawn is the planned one (the predictor includes the plan), so it
/// follows as a burn is dragged. A panel beside the display reads out the selected burn, where the plan ends up
/// ("Captured by Constant Companion", "IMPACT", "Escapes"), its periapsis and apoapsis round that body, and the
/// closest approach to the body selected on the display. Its buttons: plan a transfer to the selected moon
/// (NavPlanSearch), capture round a moon the plan passes (a circularising burn at its periapsis there), circularise
/// at the final periapsis or apoapsis, clear the plan, and engage the autopilot (NavAutopilot) to fly it.
public class NavPlanner : MonoBehaviour
{
	[Tooltip("m/s per canvas pixel a handle is dragged along its direction (a tenth of it with Shift held)")]
	public float speedPerPixel = 0.25f;
	[Tooltip("How far from the burn its handles stand (canvas pixels)")]
	public float handleDistance = 58;
	[Tooltip("How near (canvas pixels) the pointer must be to take a handle, a burn or the path")]
	public float grabPixels = 11;
	[Tooltip("A burn can be no sooner than this (s), so the autopilot has time to turn for it")]
	public float soonest = 15;
	[Tooltip("How far a press may move (pixels) and still be a click")]
	public float clickSlop = 6;

	private const float PanelWidth = 420, Row = 19;

	private NavHologram _hologram;
	private Ship _ship;
	private NavAutopilot _autopilot;
	private int _selected = -1;

	private enum Drag { None, Button, Handle, Burn, Path }

	private Drag _drag;
	private Vector2 _pressAt;
	private bool _moved, _fine;
	private int _axis;
	private Vector2 _axisDirection;
	private Vector3 _pressDeltaV;
	private Action _pressedButton;

	// What was drawn this frame, for the next press
	private readonly List<(Rect rect, Action action)> _buttons = new();
	private readonly Vector2[] _handles = new Vector2[6];
	private readonly Vector2[] _handleDirections = new Vector2[6];
	private bool _handlesShown;
	private readonly List<(int burn, Vector2 at)> _marks = new();
	private readonly List<(float height, Action<float> draw)> _rows = new();

	// The outcome, worked out once per prediction
	private Trajectory _analysed;
	private CelestialBody _analysedFor;
	private NavPlanOutcome _outcome;
	private string _closest = "";

	// The transfer helper's search, on a worker
	private Task<NavPlanSearch.Result> _search;
	private CelestialBody _searchFor;
	private double _searchFrom;
	private string _searchNote = "";

	private static readonly string[] AxisNames = { "Radial out", "Radial in", "Normal", "Anti-normal", "Prograde", "Retrograde" };
	private static readonly string[] AxisMarks = { "R+", "R-", "N+", "N-", "P+", "P-" };
	private static readonly Color RadialColour = new(0.45f, 0.7f, 1f, 1), NormalColour = new(0.85f, 0.55f, 1f, 1);

	/// The burn selected (an index into NavPlan.Burns; -1 none)
	public int Selected => _selected < NavPlan.Burns.Count ? _selected : -1;

	/// Selects a burn, as clicking its mark does (for the checks)
	public void Select(int burn) => _selected = burn >= 0 && burn < NavPlan.Burns.Count ? burn : -1;

	/// As the panel's buttons do (for the checks): plan a transfer to a body, and capture round the body the plan meets
	public void PlanTransfer(CelestialBody body) => StartTransfer(body);

	public bool CaptureAtEncounter()
	{
		Trajectory t = _hologram.Shown;
		int encounter = NavPlanSearch.EncounterPeriapsis(t);
		if (encounter < 0)
		{
			return false;
		}
		Circularise(t, encounter, PlannedBurn.CirculariseAtPeriapsis);
		return true;
	}

	public bool Searching => _search != null;

	private void Start()
	{
		_hologram = GetComponent<NavHologram>();
		_ship = GetComponentInParent<Ship>();
		if (!_hologram || !_ship)
		{
			enabled = false;
			return;
		}

		_autopilot = _ship.GetComponent<NavAutopilot>();
		_hologram.PointerPressed = OnPress;
		_hologram.DrawingOverlay += Draw;
	}

	private void OnDestroy()
	{
		if (!_hologram)
		{
			return;
		}
		_hologram.DrawingOverlay -= Draw;
		if (_hologram.PointerPressed == OnPress)
		{
			_hologram.PointerPressed = null;
		}
	}

	// ================================================================ presses
	/// The hologram asks first: a press on a button, a handle, a burn or the path is ours
	private bool OnPress(Vector2 at)
	{
		_moved = false;
		_pressAt = at;
		foreach ((Rect rect, Action action) in _buttons)
		{
			if (!rect.Contains(at))
			{
				continue;
			}
			_drag = Drag.Button;
			_pressedButton = action;
			return true;
		}

		IReadOnlyList<PlannedBurn> burns = NavPlan.Burns;
		if (_handlesShown && Selected >= 0)
		{
			for (int k = 0; k < 6; k++)
			{
				if ((_handles[k] - at).magnitude > grabPixels)
				{
					continue;
				}
				_drag = Drag.Handle;
				_axis = k;
				_axisDirection = _handleDirections[k];
				_pressDeltaV = burns[Selected].DeltaV;
				_fine = Fine;
				return true;
			}
		}

		foreach ((int burn, Vector2 mark) in _marks)
		{
			if ((mark - at).magnitude > grabPixels)
			{
				continue;
			}
			_selected = burn;
			_drag = Drag.Burn;
			return true;
		}

		// A body under the pointer is the hologram's to select
		if (_hologram.Hovered)
		{
			return false;
		}
		if (_hologram.Shown == null || _hologram.NearestPathPoint(at, out float distance) < 0 || distance > grabPixels)
		{
			return false;
		}
		_drag = Drag.Path;
		return true;
	}

	private static bool Fine => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

	/// The press held or let go, each frame while seated
	private void FollowPress(Camera cam)
	{
		if (_drag == Drag.None)
		{
			return;
		}
		Vector2 pointer = _hologram.Pointer;
		if ((pointer - _pressAt).magnitude > clickSlop)
		{
			_moved = true;
		}
		bool held = Input.GetMouseButton(0);
		IReadOnlyList<PlannedBurn> burns = NavPlan.Burns;
		switch (_drag)
		{
			case Drag.Handle when held && Selected >= 0:
			{
				// Shift changed mid-drag: carry on from here at the new rate
				if (Fine != _fine)
				{
					_fine = Fine;
					_pressAt = pointer;
					_pressDeltaV = burns[Selected].DeltaV;
				}

				float rate = speedPerPixel * (_fine ? 0.1f : 1);
				float amount = Vector2.Dot(pointer - _pressAt, _axisDirection) * rate * (_axis % 2 == 0 ? 1 : -1);
				Vector3 deltaV = _pressDeltaV;
				int component = _axis / 2;
				float step = _fine ? 0.01f : 0.1f;
				deltaV[component] = Mathf.Round((_pressDeltaV[component] + amount) / step) * step;
				_selected = NavPlan.Set(Selected, burns[Selected].At, deltaV);
				return;
			}
			case Drag.Burn when held && Selected >= 0:
			{
				if (!_moved)
				{
					return;
				}
				double time = PathTime(cam, pointer);
				if (!double.IsNaN(time))
				{
					_selected = NavPlan.Set(Selected, Clamp(time, burns[Selected].DeltaV), burns[Selected].DeltaV);
				}
				return;
			}
			case Drag.Path when held:
			{
				// Not a click on the path but a drag from it: the display turns, as from anywhere else
				if (!_moved)
				{
					return;
				}
				Vector2 moved = pointer - _pressAt;
				_hologram.Turn(-moved.x * _hologram.turnPerPixel, -moved.y * _hologram.turnPerPixel);
				_hologram.PointAt(_pressAt);
				return;
			}
			case Drag.Button when held:
				return;
		}

		// Let go
		if (_drag == Drag.Path && !_moved)
		{
			double time = PathTime(cam, _pressAt);
			if (!double.IsNaN(time))
			{
				_selected = NavPlan.Add(Clamp(time, Vector3.zero), Vector3.zero);
			}
		}
		else if (_drag == Drag.Button && _pressedButton != null)
		{
			foreach ((Rect rect, Action action) in _buttons)
			{
				// The button pressed, by where it is: its action is a new delegate each frame (a lambda capturing the path,
				// as Circularise's do), so comparing delegates never matched and those buttons did nothing (Majeric,
				// 2026-10-03: "I am pressing the circularize button now.. and it's not creating a plan")
				if (rect.Contains(_pressAt) && rect.Contains(pointer))
				{
					action();
					break;
				}
			}
		}

		_drag = Drag.None;
		_pressedButton = null;
	}

	/// No sooner than the autopilot can turn and fire for it (half the firing comes before the moment)
	private double Clamp(double at, Vector3 deltaV)
	{
		double earliest = GameClock.Now + soonest + 0.5 * deltaV.magnitude / Mathf.Max(_ship.thrustStrength, 1e-3f);
		return Math.Max(at, earliest);
	}

	/// The moment (the game's clock) of the drawn path at a canvas position: the nearest point, and on along the
	/// segment towards the next or back towards the last; NaN if there's no path
	private double PathTime(Camera cam, Vector2 at)
	{
		Trajectory t = _hologram.Shown;
		int i = _hologram.NearestPathPoint(at, out _);
		if (t == null || i < 0 || i >= t.Points.Count)
		{
			return double.NaN;
		}
		double time = t.Points[i].Time;
		if (_hologram.PathPoint(i, out Vector3 pi) && _hologram.DisplayToCanvas(cam, pi, out Vector2 ci))
		{
			foreach (int j in new[] { i + 1, i - 1 })
			{
				if (j < 0 || j >= t.Points.Count || !_hologram.PathPoint(j, out Vector3 pj) || !_hologram.DisplayToCanvas(cam, pj, out Vector2 cj))
				{
					continue;
				}
				Vector2 segment = cj - ci;
				if (segment.sqrMagnitude < 1e-6f)
				{
					continue;
				}
				float f = Vector2.Dot(at - ci, segment) / segment.sqrMagnitude;
				if (f <= 0 || f >= 1)
				{
					continue;
				}
				time += (t.Points[j].Time - t.Points[i].Time) * f;
				break;
			}
		}

		return t.StartTime + time;
	}

	// ================================================================ drawing
	private void Draw(Camera cam, Vector2 middle, float below)
	{
		HudCanvas canvas = _hologram.Canvas;
		if (!canvas)
		{
			return;
		}
		if (_selected >= NavPlan.Burns.Count)
		{
			_selected = NavPlan.Burns.Count - 1;
		}
		FollowPress(cam);
		if (Selected >= 0 && (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)))
		{
			NavPlan.Remove(Selected);
			_selected = Mathf.Min(_selected, NavPlan.Burns.Count - 1);
		}

		Trajectory t = _hologram.Shown;
		Analyse(t);
		DrawBurns(cam, t);
		DrawPanel(canvas, t);
		string hint = NavPlan.Burns.Count == 0
			? "Click the flight path: plan a burn there"
			: "Click the path: add a burn    Drag a burn: move it    Drag its handles: change it (Shift: finely)    Delete: remove it";
		canvas.Text(new Vector2(middle.x, below), hint, 13, _hologram.dimTextColour, TextAnchor.UpperCenter);
	}

	/// The point of the prediction just after a planned burn (-1 if the prediction doesn't have it: it's older than
	/// the last change, or the burn is being flown)
	private static int PointOf(Trajectory t, int burn)
	{
		if (t == null || burn < 0 || burn >= NavPlan.Burns.Count)
		{
			return -1;
		}
		double at = NavPlan.Burns[burn].At - t.StartTime;
		foreach (int i in t.BurnIndices)
		{
			if (i > 0 && Math.Abs(t.Points[i].Time - at) < 0.02)
			{
				return i;
			}
		}

		return -1;
	}

	private void DrawBurns(Camera cam, Trajectory t)
	{
		HudCanvas canvas = _hologram.Canvas;
		double now = GameClock.Now;
		_marks.Clear();
		_handlesShown = false;
		IReadOnlyList<PlannedBurn> burns = NavPlan.Burns;
		for (int k = 0; k < burns.Count; k++)
		{
			int point = PointOf(t, k);
			if (point < 0 || !_hologram.PathPoint(point, out Vector3 display) || !_hologram.DisplayToCanvas(cam, display, out Vector2 at))
			{
				continue;
			}
			_marks.Add((k, at));
			bool selected = k == Selected;
			bool hovered = (_hologram.Pointer - at).magnitude < grabPixels;
			Color colour = _hologram.warningColour * (selected || hovered ? 1.3f : 0.9f);
			canvas.Circle(at, selected ? 9 : 7, colour, selected ? 1.8f : 1.2f);
			string label = $"Burn {k + 1}  {burns[k].DeltaV.magnitude:F1} m/s  in {NavHologram.FormatTime(burns[k].At - now)}";
			canvas.Text(at + new Vector2(-12, -10), label, 13, colour, TextAnchor.UpperRight);
			if (selected)
			{
				DrawHandles(cam, t, point, display, at);
			}
		}
	}

	/// The selected burn's six handles, along its axes as the display shows them, with the change so far drawn along
	/// each pair's line
	private void DrawHandles(Camera cam, Trajectory t, int point, Vector3 display, Vector2 at)
	{
		HudCanvas canvas = _hologram.Canvas;
		int focus = Array.IndexOf(t.Bodies, _hologram.FocusBody);
		if (focus < 0 || point < 1)
		{
			return;
		}
		int dominant = t.Points[point - 1].Dominant;
		NavPlanOutcome.RelativeState(t, point - 1, dominant, out Vector3d r, out Vector3d v);
		TrajectoryPredictor.BurnAxes(r, v, out Vector3d radial, out Vector3d normal, out Vector3d prograde);
		Vector3d offset = t.Points[point].Position - t.BodyAt(point, focus);
		double step = 0.01 * Math.Sqrt(offset.SqrMagnitude) + 1;
		Vector3d[] axes = { radial, radial * -1, normal, normal * -1, prograde, prograde * -1 };
		Vector3 deltaV = NavPlan.Burns[Selected].DeltaV;
		for (int k = 0; k < 6; k++)
		{
			Vector3 d = (_hologram.ToDisplay(offset + axes[k] * step) - display).normalized;
			if (!_hologram.DisplayToCanvas(cam, display + d * (_hologram.radius * 0.02f), out Vector2 tip))
			{
				return;
			}
			Vector2 direction = tip - at;
			// Straight at the seat (or away), a handle would sit on the burn: put it beside instead
			direction = direction.sqrMagnitude > 0.25f ? direction.normalized : new Vector2(k % 2 == 0 ? 1 : -1, 0.3f * (k - 2)).normalized;
			_handleDirections[k] = direction;
			_handles[k] = at + direction * handleDistance;
		}

		_handlesShown = true;
		for (int k = 0; k < 6; k++)
		{
			Color colour = k < 2 ? RadialColour : k < 4 ? NormalColour : _hologram.textColour;
			bool active = (_drag == Drag.Handle && _axis == k) || (_handles[k] - _hologram.Pointer).magnitude < grabPixels;
			Color c = colour * (active ? 1.3f : 0.8f);
			canvas.Line(at + _handleDirections[k] * 10, _handles[k] - _handleDirections[k] * 7, c * 0.6f, 1);
			canvas.Circle(_handles[k], 7, c, active ? 2 : 1.3f);
			canvas.Text(_handles[k] + _handleDirections[k] * 10, AxisMarks[k], 11, c, Anchor(_handleDirections[k]));
			// The part of the change along this handle, as a bar from the burn towards it
			float part = deltaV[k / 2] * (k % 2 == 0 ? 1 : -1);
			if (part > 0.05f)
			{
				float length = Mathf.Min(handleDistance - 8, 10 + part * 0.4f);
				canvas.Line(at + _handleDirections[k] * 10, at + _handleDirections[k] * length, c, 3);
			}

			if (active)
			{
				canvas.Text(_handles[k] - new Vector2(0, 14), $"{AxisNames[k]} {part:+0.0;-0.0;0.0} m/s", 13, c, TextAnchor.UpperCenter);
			}
		}
	}

	private static TextAnchor Anchor(Vector2 direction) =>
		Mathf.Abs(direction.x) > Mathf.Abs(direction.y)
			? direction.x > 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight
			: direction.y > 0 ? TextAnchor.LowerCenter : TextAnchor.UpperCenter;

	private void Analyse(Trajectory t)
	{
		CelestialBody target = _hologram.SelectedBody;
		if (t == _analysed && target == _analysedFor)
		{
			return;
		}
		_analysed = t;
		_analysedFor = target;
		_outcome = NavPlanOutcome.Of(t);
		_closest = "";
		int index = t != null && target ? Array.IndexOf(t.Bodies, target) : -1;
		if (index < 0 || t.Points.Count == 0 || t.BodyPositions.Count < t.Points.Count * t.Bodies.Length)
		{
			return;
		}
		double best = double.MaxValue;
		double when = 0.0;
		for (int i = 0; i < t.Points.Count; i++)
		{
			double d = Math.Sqrt((t.Points[i].Position - t.BodyAt(i, index)).SqrMagnitude);
			if (d >= best)
			{
				continue;
			}
			best = d;
			when = t.Points[i].Time;
		}

		_closest = $"Closest to {target.bodyName}: {Hud.FormatDistance((float)(best - target.radius))} in {NavHologram.FormatTime(when)}";
	}

	// ---------------------------------------------------------------- the panel
	private void DrawPanel(HudCanvas canvas, Trajectory t)
	{
		_buttons.Clear();
		_rows.Clear();
		Color text = _hologram.textColour;
		Color dim = _hologram.dimTextColour;
		Color warning = _hologram.warningColour;
		IReadOnlyList<PlannedBurn> burns = NavPlan.Burns;
		double now = GameClock.Now;
		// To the right of the display, its top level with the display's
		Vector2 size = canvas.Size;
		float left = size.x - PanelWidth - 40;
		float top = size.y - 150;

		Line("FLIGHT PLAN", 16, text, 24);
		if (burns.Count == 0)
		{
			Line("No burns planned. Click the flight path to add one.", 13, dim);
		}
		else if (Selected >= 0)
		{
			PlannedBurn b = burns[Selected];
			float seconds = b.DeltaV.magnitude / Mathf.Max(_ship.thrustStrength, 1e-3f);
			Line($"Burn {Selected + 1} of {burns.Count}   in {NavHologram.FormatTime(b.At - now)}", 15, warning);
			Line($"   Prograde  {b.DeltaV.z,8:+0.0;-0.0;0.0} m/s", 14, text);
			Line($"   Normal    {b.DeltaV.y,8:+0.0;-0.0;0.0} m/s", 14, NormalColour);
			Line($"   Radial    {b.DeltaV.x,8:+0.0;-0.0;0.0} m/s", 14, RadialColour);
			Line($"   Total {b.DeltaV.magnitude:F1} m/s, {seconds:F1} s of thrust", 13, dim);
			if (b.Kind != PlannedBurn.Fixed)
			{
				Line($"   Circularises at {(b.Kind == PlannedBurn.CirculariseAtPeriapsis ? "periapsis" : "apoapsis")}: aimed again before it fires", 13, dim);
			}
			Buttons(("Delete burn", () => NavPlan.Remove(Selected)), burns.Count > 1 ? ("Next burn", () => _selected = (Selected + 1) % NavPlan.Burns.Count) : default);
		}
		else
		{
			Line($"{burns.Count} burn{(burns.Count > 1 ? "s" : "")} planned: click one to change it", 13, dim);
		}

		// Where it ends up
		if (t != null && _outcome.What != NavPlanOutcome.Kind.None)
		{
			Gap(6);
			Line(burns.Count > 0 ? "After the plan:" : "On this course:", 13, dim);
			bool bad = _outcome.What == NavPlanOutcome.Kind.Impact;
			Line(_outcome.Describe(t), 15, bad ? _hologram.impactColour : text);
			if (!bad && !double.IsNaN(_outcome.Periapsis))
			{
				string apo = double.IsInfinity(_outcome.Apoapsis) || _outcome.Apoapsis < 0 ? "none (open)" : Hud.FormatDistance((float)_outcome.Apoapsis);
				Line($"   Pe {Hud.FormatDistance((float)_outcome.Periapsis)}   Ap {apo}", 14, text);
			}

			string met = _outcome.DescribeEncounter(t);
			if (met.Length > 0 && _outcome.Encounter != _outcome.Body)
			{
				Line(met, 14, text);
			}
			if (_closest.Length > 0)
			{
				Line(_closest, 13, dim);
			}
			int encounter = NavPlanSearch.EncounterPeriapsis(t);
			if (!bad && encounter >= 0 && t.Points[encounter].Time >= soonest + 1)
			{
				CelestialBody moon = t.Bodies[t.Points[encounter].Dominant];
				Buttons(($"Capture round {moon.bodyName}", () => Circularise(t, encounter, PlannedBurn.CirculariseAtPeriapsis)), default);
			}

			int pe = t.PeriapsisIndex >= 0 && t.Points[t.PeriapsisIndex].Time >= soonest + 1 ? t.PeriapsisIndex : -1;
			int ap = t.ApoapsisIndex >= 0 && t.Points[t.ApoapsisIndex].Time >= soonest + 1 ? t.ApoapsisIndex : -1;
			// On a course into the ground the apoapsis before it can still be circularised, the way out of it (Majeric,
			// 2026-10-03: the buttons were hidden whenever the path hit the planet); the periapsis is underground then
			if (bad)
			{
				pe = -1;
			}
			if (pe >= 0 || ap >= 0)
			{
				Buttons(pe >= 0 ? ("Circularise at Pe", () => Circularise(t, pe, PlannedBurn.CirculariseAtPeriapsis)) : default, ap >= 0 ? ("Circularise at Ap", () => Circularise(t, ap, PlannedBurn.CirculariseAtApoapsis)) : default);
			}
		}

		// The transfer helper: to the moon selected on the display, from an orbit round its planet
		FollowSearch();
		CelestialBody selectedBody = _hologram.SelectedBody;
		if (_search != null)
		{
			Line($"Working out a transfer to {_searchFor.bodyName}...", 13, text);
		}
		else if (burns.Count == 0 && t != null && selectedBody && CanTransferTo(t, selectedBody))
		{
			Buttons(($"Plan a transfer to {selectedBody.bodyName}", () => StartTransfer(selectedBody)), default);
		}

		if (_searchNote.Length > 0)
		{
			Line(_searchNote, 13, dim);
		}

		// The autopilot
		if (burns.Count > 0)
		{
			Gap(6);
			if (NavPlan.Engaged)
			{
				string status = _autopilot && _autopilot.Flies ? _autopilot.Status : "flown from the pilot's machine";
				Line("AUTOPILOT ENGAGED", 15, warning);
				if (!string.IsNullOrEmpty(status))
				{
					Line("   " + status, 13, text);
				}
				Buttons(("Disengage", () => NavPlan.Engage(false)), ("Clear plan", () => NavPlan.Clear()));
			}
			else
			{
				Buttons(("Engage autopilot", () => NavPlan.Engage(true)), ("Clear plan", () => NavPlan.Clear()));
			}
		}
		else if (_autopilot && _autopilot.Status == "Plan flown")
		{
			Gap(6);
			Line("Autopilot: plan flown", 13, text);
		}

		float height = 16f;
		foreach ((float h, Action<float> _) in _rows)
		{
			height += h;
		}
		canvas.Panel(new Rect(left, top - height, PanelWidth, height), text);
		float y = top - 8;
		foreach ((float h, Action<float> draw) in _rows)
		{
			draw(y);
			y -= h;
		}

		void Line(string s, float textSize, Color colour, float h = Row)
		{
			_rows.Add((h, yy => canvas.Text(new Vector2(left + 14, yy), s, textSize, colour, TextAnchor.UpperLeft)));
		}

		void Gap(float h) => _rows.Add((h, _ => { }));

		void Buttons((string label, Action action) a, (string label, Action action) b)
		{
			_rows.Add((30, yy =>
			{
				float x = left + 14;
				foreach ((string label, Action action) in new[] { a, b })
				{
					if (label == null)
					{
						continue;
					}
					float w = label.Length * 13 * 0.56f + 22;
					Rect rect = new Rect(x, yy - 25, w, 22);
					bool over = rect.Contains(_hologram.Pointer);
					Color c = over ? text : dim;
					if (over)
					{
						canvas.Fill(rect, new Color(text.r, text.g, text.b, 0.12f));
					}
					canvas.Box(rect, c, over ? 1.4f : 1);
					canvas.Text(rect.center, label, 13, c, TextAnchor.MiddleCenter);
					_buttons.Add((rect, action));
					x += w + 10;
				}
			}));
		}
	}

	/// A moon of the body the ship is round, or a planet going round the same star
	private static bool CanTransferTo(Trajectory t, CelestialBody body)
	{
		int index = Array.IndexOf(t.Bodies, body);
		if (index < 0 || t.Points.Count == 0)
		{
			return false;
		}
		int around = t.Points[0].Dominant;
		return t.Primary[index] == around || (t.Primary[around] >= 0 && t.Primary[index] == t.Primary[around] && index != around);
	}

	/// The search runs on a worker from one copy of the scene (a few hundred plans tried, a second or two)
	private void StartTransfer(CelestialBody body)
	{
		if (_search != null)
		{
			return;
		}
		TrajectoryPredictor.Snapshot snapshot = TrajectoryPredictor.Capture(_ship, 10, null);
		float from = soonest + 5;
		// Passing at six tenths of the moon's radius above its surface: clear of its hills, well inside its pull
		double distance = body.radius * 1.6;
		_searchFor = body;
		_searchFrom = snapshot.StartTime;
		_searchNote = "";
		_search = Task.Run(() => NavPlanSearch.Transfer(snapshot, body, distance, from));
	}

	private void FollowSearch()
	{
		if (_search == null || !_search.IsCompleted)
		{
			return;
		}
		if (_search.Status != TaskStatus.RanToCompletion)
		{
			_searchNote = "The transfer search failed";
			Debug.LogWarning("Transfer search failed: " + _search.Exception);
		}
		else if (_search.Result.Found)
		{
			NavPlanSearch.Result r = _search.Result;
			_selected = NavPlan.Add(_searchFrom + r.Time, r.DeltaV);
			// The drawn path reaches past the encounter, whatever the predictor's own horizon
			NavPlan.Reach(_searchFrom + r.Arrival + Math.Max(600, 0.25 * (r.Arrival - r.Time)));
			_searchNote = $"Transfer planned: passes {Hud.FormatDistance((float)(r.Closest - _searchFor.radius))} up in {NavHologram.FormatTime(r.Arrival - (GameClock.Now - _searchFrom))}";
			// To another planet, the display shows the star's family, to see the whole flight
			if (r.Interplanetary)
			{
				CelestialBody star = _ship ? StarOf(_searchFor) : null;
				if (star)
				{
					_hologram.SetFocus(star);
					double reach = Math.Sqrt((_searchFor.SimPosition - star.SimPosition).SqrMagnitude);
					_hologram.SetRange(reach * 1.4);
				}
			}
		}
		else
		{
			_searchNote = "No transfer found: " + _search.Result.Why;
		}

		_search = null;
	}

	/// The body a planet goes round (by the predictor's reckoning)
	private CelestialBody StarOf(CelestialBody planet)
	{
		Trajectory t = _hologram.Shown;
		int index = t != null ? Array.IndexOf(t.Bodies, planet) : -1;
		return index >= 0 && t.Primary[index] >= 0 ? t.Bodies[t.Primary[index]] : null;
	}

	/// A burn at a point of the shown prediction that makes the orbit there circular (a capture's second burn, at the
	/// periapsis round the moon it's falling past)
	private void Circularise(Trajectory t, int point, byte kind)
	{
		Vector3 deltaV = NavPlanOutcome.CircularisingBurn(t, point);
		double at = t.StartTime + t.Points[point].Time;
		_selected = NavPlan.Add(at, deltaV, kind);
		NavPlan.Reach(at + 1800);
	}
}
