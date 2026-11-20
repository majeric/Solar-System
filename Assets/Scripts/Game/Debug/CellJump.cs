using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

/// F7 in play jumps to a place on Humble Abode (Majeric, 2026-11-01), for the spots the "To test" lists name: type a cell
/// number (9204), a position in the planet's frame (4163, -4275, -625), or a test site's name (pad-space-elevator, or ring-cell-12
/// for a cell on Fair Weather, whose ground is always there to land on), then Enter.
/// F7 again or Escape leaves it; the game stands still while typing. Nothing is built at the far end yet, so the camera
/// goes first (TestCamera, which leaves the astronaut held where they stood) and the streaming follows it. Once the ground
/// is built, the astronaut is put on real ground near the place: dry by the plan, and with nothing standing on it by the
/// colliders now there. With nowhere safe they stay where they were. On in the editor and with the debug tools on.
/// JumpList adds common places and the spots still to visit: chosen with the keys or the mouse, and marked when you land.
/// In the Planet Workshop too (Majeric, 2026-11-12: "F8 and F7 should also work in the PlanetWorkshop"): it has no
/// astronaut, so the workshop's own view goes to the cell or the position, and a test site's name is refused.
public class CellJump : MonoBehaviour
{
	private const KeyCode Key = KeyCode.F7;
	private const int LongestText = 40;

	/// Wide, as the camera only shows the way there
	private const float FieldOfView = 60;

	/// How far round the place to look for ground, how far apart the rings are (m), and the steepest it can be (degrees)
	private const float SearchReach = 120, RingStep = 3, Steepest = 30;

	/// How far above the sea the ground must be (m), and the astronaut's capsule, feet up (m)
	private const float AboveSea = 0.5f, CapsuleLow = 0.7f, CapsuleHigh = 1.7f, CapsuleRadius = 0.4f, StandHeight = 1.1f;

	/// How long the builders must have been finished, the longest to wait for them, and how long a result shows (s)
	private const float CalmSeconds = 2, LongestWait = 30, CaptionSeconds = 3;

	/// The most the Planet Workshop's view from above stands over a cell it has jumped to (m): near enough to see the cell
	private const float WorkshopHeight = 300;

	private static readonly Regex Number = new Regex(@"-?\d+(\.\d+)?");
	private static readonly Regex CellSite = new Regex(@"^(layout-cell-)?(\d+)$");

	private readonly Collider[] _touching = new Collider[32];
	private readonly Dictionary<int, Layout.CellPlan> _plans = new Dictionary<int, Layout.CellPlan>();
	private Layout.CellPack.Reader _reader;
	private Layout.ClaimRules _rules;

	private VisualElement _panel;
	private Label _line;
	private JumpList _list;
	private string _typed;
	private string _asked;
	private float _clock;
	private CursorLockMode _cursorLock;
	private bool _cursorShown;

	private bool _going;
	private string _where;
	private int _cell;
	private Vector3 _place;
	private float _begun, _calmSince;

	private string _caption;
	private float _captionUntil;

	/// The ground held colliding at the place jumped to (colliders are by nearness, and no one is near it yet): which
	/// ground, its hold, and when the hold is let go (0: not yet set down). And how long after setting down that is (s)
	private Layout.LayoutCellGround _held;
	private int _hold;
	private float _releaseAt;
	private const float HoldAfter = 1;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		// (a build starts in the frontend's scene, with no astronaut in it: the game's scene comes later)
		UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
		UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
		InstallInScene();
	}

	private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => InstallInScene();

	private static void InstallInScene()
	{
		if ((!GameWorld.CurrentOrScene.Player && !FindFirstObjectByType<PlanetWorkshop>()) || FindFirstObjectByType<CellJump>())
		{
			return;
		}
		GameObject go = new GameObject("Cell Jump");
		go.SetActive(false);
		CellJump jump = go.AddComponent<CellJump>();
		UIDocument document = go.AddComponent<UIDocument>();
		// Over the prompts, under the frontend's menus
		document.panelSettings = GamePanels.Create("Cell Jump Panel Settings", 91);
		go.SetActive(true);
		jump.Build(document.rootVisualElement);
	}

	private void Build(VisualElement root)
	{
		root.pickingMode = PickingMode.Ignore;
		_panel = new VisualElement { name = "cell-jump", pickingMode = PickingMode.Ignore };
		IStyle s = _panel.style;
		s.position = Position.Absolute;
		s.left = 300;
		s.right = 300;
		s.bottom = 120;
		s.paddingLeft = 14;
		s.paddingRight = 14;
		s.paddingTop = 8;
		s.paddingBottom = 8;
		s.backgroundColor = new Color(0.02f, 0.05f, 0.06f, 0.85f);
		s.display = DisplayStyle.None;
		_line = new Label { pickingMode = PickingMode.Ignore };
		_line.style.fontSize = 20;
		_line.style.color = new Color(0.78f, 0.95f, 0.92f);
		_line.style.whiteSpace = WhiteSpace.Normal;
		_panel.Add(_line);
		_list = new JumpList(_panel, Choose);
		root.Add(_panel);
	}

	private void OnDestroy()
	{
		_reader?.Dispose();
	}

	private static bool Playing => !Frontend.Instance || Frontend.Instance.CurrentPage == Frontend.Page.Playing;

	private void Update()
	{
		if (_asked != null)
		{
			// A frame after Enter, with the clock still stopped until now: Enter is also the debug key for jumping to the locked body
			string asked = _asked;
			_asked = null;
			Time.timeScale = _clock;
			Ask(asked);
		}
		else if (_going)
		{
			Go();
		}
		else if (_typed != null)
		{
			Type();
		}
		else if (GameConsole.Listening && Input.GetKeyDown(Key) && Time.timeScale > 0 && Playing)
		{
			_typed = "";
			PlanetWorkshop.KeysHeld = true;
			_clock = Time.timeScale;
			// (as the pause menu does: every control in the game stands still at 0)
			Time.timeScale = 0;
			_panel.style.display = DisplayStyle.Flex;
			_cursorLock = Cursor.lockState;
			_cursorShown = Cursor.visible;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			_list.Open();
			Show();
		}

		if (_held && _releaseAt > 0 && Time.unscaledTime >= _releaseAt)
		{
			Release();
		}

		if (_caption != null)
		{
			if (Time.unscaledTime < _captionUntil || _going)
			{
				GameUI.DisplayInteractionInfo(_caption);
			}
			else
			{
				GameUI.CancelInteractionDisplay();
				_caption = null;
			}
		}
	}

	private void Show()
	{
		_line.text = $"Jump to: {_typed}_\nType a cell, a position or a site, or pick from a list. Up and Down choose, Tab changes list, Enter goes, F7 leaves";
	}

	private void Caption(string text)
	{
		_caption = text;
		_captionUntil = Time.unscaledTime + CaptionSeconds;
	}

	private void Close()
	{
		Hide();
		// (Escape: the pause menu has taken the clock over if it got there first)
		if (Playing)
		{
			Time.timeScale = _clock;
		}
	}

	private void Hide()
	{
		_typed = null;
		PlanetWorkshop.KeysHeld = false;
		_panel.style.display = DisplayStyle.None;
		if (Playing)
		{
			Cursor.lockState = _cursorLock;
			Cursor.visible = _cursorShown;
		}
	}

	/// A list's row was clicked
	private void Choose(string where)
	{
		if (_typed != null)
		{
			_asked = where.Trim().ToLowerInvariant();
			Hide();
		}
	}

	private void Type()
	{
		if (Input.GetKeyDown(Key) || Input.GetKeyDown(KeyCode.Escape))
		{
			Close();
			return;
		}
		if (Input.GetKeyDown(KeyCode.UpArrow))
		{
			_list.Move(-1);
		}
		if (Input.GetKeyDown(KeyCode.DownArrow))
		{
			_list.Move(1);
		}
		if (Input.GetKeyDown(KeyCode.Tab))
		{
			_list.SwitchList();
		}
		foreach (char c in Input.inputString)
		{
			if (c == '\b')
			{
				_typed = _typed.Length > 0 ? _typed.Substring(0, _typed.Length - 1) : _typed;
			}
			else if (c == '\n' || c == '\r')
			{
				string typed = _typed.Trim();
				_asked = (typed != "" ? typed : _list.Chosen ?? "").ToLowerInvariant();
				Hide();
				return;
			}
			else if (_typed.Length < LongestText && (char.IsLetterOrDigit(c) || c == '-' || c == ',' || c == '.' || c == ' '))
			{
				_typed += c;
			}
		}
		Show();
	}

	private void Ask(string asked)
	{
		if (asked == "")
		{
			return;
		}
		_where = asked;
		Match cell = CellSite.Match(asked);
		MatchCollection numbers = Number.Matches(asked);
		if (cell.Success)
		{
			Layout.WorldCells cells = TestSites.LayoutCells();
			if (cells == null || !int.TryParse(cell.Groups[2].Value, out int number) || number >= cells.Count)
			{
				Caption($"No cell {cell.Groups[2].Value}: 0 to {(cells != null ? cells.Count - 1 : 0)}");
				return;
			}
			Begin(number, TestCamera.CellMiddle(number));
		}
		else if (numbers.Count == 3)
		{
			Vector3 local = new Vector3(Parse(numbers[0]), Parse(numbers[1]), Parse(numbers[2]));
			Layout.WorldCells cells = TestSites.LayoutCells();
			if (cells == null || local == Vector3.zero)
			{
				Caption("The world layout isn't here");
				return;
			}
			Begin(cells.CellAt(local.normalized * cells.Seeds[0].magnitude), local.normalized);
		}
		else if (!GameWorld.CurrentOrScene.Player)
		{
			Caption("A test site needs the astronaut: type a cell or a position here");
		}
		else
		{
			LeaveCraft();
			Caption(TestSites.Place(asked, false) ? TestSites.Report + Visit() : TestSites.Report);
		}
	}

	private static float Parse(Capture number) => float.Parse(number.Value, CultureInfo.InvariantCulture);

	/// Records the landing on the list, for the caption to say so
	private string Visit() => JumpList.Arrived(_where) ? ". Marked visited" : "";

	/// Out of any seat. The craft in use parks on its start pad, or the crew's ship on the elevator's with Start Places off:
	/// left in the air it would fall
	private static void LeaveCraft()
	{
		Ship craft = Ship.Flown;
		bool inUse = craft && (craft.IsPiloted || craft.SeatedAt);
		TestSites.StandUp();
		StartPlaces places = StartPlaces.Current;
		if (inUse && places && places.on)
		{
			TestSites.PutOnPad(craft, places.PadOf(craft));
		}
		else if (inUse && craft.crewShip)
		{
			TestSites.Place("pad-space-elevator", true, false);
		}
	}

	private void Begin(int cell, Vector3 place)
	{
		PlanetWorkshop workshop = GameWorld.CurrentOrScene.Player ? null : FindFirstObjectByType<PlanetWorkshop>();
		if (workshop)
		{
			// No astronaut to set down in the Planet Workshop: its own view goes there, and comes down to see the cell
			CelestialBody planet = TestCamera.Planet();
			if (!planet)
			{
				Caption("The cells are Humble Abode's: choose it in the workshop first");
				return;
			}
			Layout.CellLoader.JumpedEverywhere();
			workshop.GoTo(planet.transform.TransformDirection(place));
			if (!workshop.Exploring && workshop.ViewAltitude > WorkshopHeight)
			{
				workshop.ViewAltitude = WorkshopHeight;
			}
			Caption($"Cell {cell}{Visit()}");
			return;
		}
		LeaveCraft();
		if (!TestCamera.OverCell(cell, FieldOfView))
		{
			Caption(TestCamera.Report);
			return;
		}
		// The camera has gone there in one step: the loaders' speed starts again from standing (docs/cell-loading-plan.md)
		Layout.CellLoader.JumpedEverywhere();
		_cell = cell;
		_place = place;
		_going = true;
		// The ground there is to collide as soon as it is built, though no one stands near it: the search for a place
		// to stand is rays and a capsule against it, and against what stands on it
		Release();
		CelestialBody body = TestCamera.Planet();
		_held = body ? Layout.LayoutCellGround.For(body) : null;
		if (_held)
		{
			_hold = _held.HoldCollision(Place(body));
		}
		_begun = _calmSince = Time.unscaledTime;
		RefreshLog.Write("cell jump", $"going to cell {cell}");
		Caption($"Going to cell {cell}");
	}

	/// The place jumped to on the planet's datum, in the world now
	private Vector3 Place(CelestialBody planet)
	{
		IRotatingFrame frame = RotatingFrame.Of(planet);
		Vector3 local = _place * planet.radius;
		return frame != null ? frame.ToWorld(local) : planet.transform.TransformPoint(local);
	}

	private void Release()
	{
		if (_held)
		{
			_held.ReleaseCollision(_hold);
		}
		_held = null;
		_releaseAt = 0;
	}

	/// Waits for the far end to be built and to collide, then sets the astronaut down on it
	private void Go()
	{
		if (!TestCamera.Active)
		{
			_going = false;
			Release();
			Caption("The jump was stopped: the camera was let go");
			return;
		}
		// Calm is counted from when the ground there collides as drawn, so the buildings' colliders (switched on in the
		// same call) have had their frames too. Past the longest wait the astronaut is set down anyway: the planet's own
		// tile is under the place
		CelestialBody held = _held ? TestCamera.Planet() : null;
		if (!TestCamera.WorldSettled || (held && !_held.CollisionReady(Place(held))))
		{
			_calmSince = Time.unscaledTime;
		}
		if (Time.unscaledTime - _calmSince < CalmSeconds && Time.unscaledTime - _begun < LongestWait)
		{
			return;
		}
		_going = false;
		CelestialBody planet = TestCamera.Planet();
		IRotatingFrame frame = planet ? RotatingFrame.Of(planet) : null;
		if (frame != null && FindGround(planet, frame, out Vector3 ground, out Vector3 up))
		{
			Vector3 forward = Vector3.ProjectOnPlane(frame.PhysicsRotation * Vector3.up, up);
			TestCamera.PutHeld(ground + up * StandHeight, Quaternion.LookRotation(forward, up));
			Caption($"Cell {_cell}, {(ground - planet.Position).magnitude - planet.radius:F0} m above the sea{Visit()}");
		}
		else
		{
			Caption($"No safe ground near cell {_cell}: you haven't moved");
		}
		// (the hold is let go a moment after: the astronaut, standing there, keeps the ground colliding from then on)
		_releaseAt = Time.unscaledTime + HoldAfter;
		// (the view goes from the camera over the cell to the astronaut, here or back where they stood)
		Layout.CellLoader.JumpedEverywhere();
		TestCamera.Release();
	}

	/// The nearest place to stand to the one asked for, ring by ring. Rings of rays, as a rare key press can afford it
	private bool FindGround(CelestialBody planet, IRotatingFrame frame, out Vector3 ground, out Vector3 up)
	{
		ground = up = Vector3.zero;
		Layout.WorldCells cells = TestSites.LayoutCells();
		_reader ??= new Layout.CellPack.Reader(GameAssets.Data("Assets/Generated/Layout/Humble Abode Cells Plan.pack"));
		_rules ??= Layout.ClaimRules.Load("Humble Abode");
		_plans.Clear();
		Vector3 east = Vector3.Cross(Mathf.Abs(_place.y) < 0.9f ? Vector3.up : Vector3.right, _place).normalized;
		Vector3 north = Vector3.Cross(_place, east);
		for (float r = 0; r <= SearchReach; r += RingStep)
		{
			int steps = r <= 0 ? 1 : Mathf.CeilToInt(2 * Mathf.PI * r / RingStep);
			for (int k = 0; k < steps; k++)
			{
				float a = k * 2 * Mathf.PI / steps;
				Vector3 local = (_place + (east * Mathf.Cos(a) + north * Mathf.Sin(a)) * (r / planet.radius)).normalized;
				if (Dry(cells, local) && Clear(planet, frame, local, out ground, out up))
				{
					return true;
				}
			}
		}
		return false;
	}

	/// Whether the plan would let a building stand there: that keeps off water, ways, rails, hedges and walls
	private bool Dry(Layout.WorldCells cells, Vector3 local)
	{
		Vector3 point = local * cells.Seeds[0].magnitude;
		int cell = cells.CellAt(point);
		if (!_plans.TryGetValue(cell, out Layout.CellPlan plan))
		{
			_plans[cell] = plan = _reader.Read(cell);
		}
		return _rules.Allows(plan, point, Layout.Occupant.Building);
	}

	/// Whether the first thing a ray down meets is the ground itself, above the sea and not too steep, with room to stand
	private bool Clear(CelestialBody planet, IRotatingFrame frame, Vector3 local, out Vector3 ground, out Vector3 up)
	{
		ground = Vector3.zero;
		up = frame.PhysicsRotation * local;
		Vector3 top = frame.ToWorld(local * (planet.radius + 2000));
		if (!Physics.Raycast(top, -up, out RaycastHit hit, 4000, ~0, QueryTriggerInteraction.Ignore) || !IsGround(hit.collider)
			|| Vector3.Angle(hit.normal, up) > Steepest || (hit.point - planet.Position).magnitude - planet.radius < AboveSea)
		{
			return false;
		}
		int count = Physics.OverlapCapsuleNonAlloc(hit.point + up * CapsuleLow, hit.point + up * CapsuleHigh, CapsuleRadius, _touching, ~0, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < count; i++)
		{
			if (!IsGround(_touching[i]))
			{
				return false;
			}
		}
		ground = hit.point;
		return count < _touching.Length;
	}

	private static bool IsGround(Collider collider) => CelestialBodyGenerator.IsTerrain(collider) || collider.name.EndsWith("Ground Collider");
}
