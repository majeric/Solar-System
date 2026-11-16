using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// Press F8 while playing to save where you are, for a report like "this looks wrong here": a text
/// file with the position (relative to the nearest body, and in Fair Weather's ring coordinates when on it), the
/// velocity against that body, where the camera looks, the ship's state and what's targeted, and a screenshot of the
/// game view beside it. Saved in the project's Snapshots folder (not in Assets, and ignored by git), so they can be
/// read back and the spot reproduced exactly. Each has a short ID (Majeric, 2026-10-31: "so that I can tell you which
/// screenshot I'm referring to"), shown in the HUD as it's saved and on the end of its file names: Snapshots/*_K7QM.*
/// F9 does the same with the picture taken from straight above the Voronoi cell the player is in (Majeric, 2026-10-31).
/// In a build too (Majeric, 2026-11-11), with the debug tools on, as F7 is: a build can't know the project, so its
/// snapshots go to a Snapshots folder in the game's own data folder (Folder), and F9's render needs the editor.
/// In the Planet Workshop too (Majeric, 2026-11-12), which has no astronaut: the place saved is its camera's.
/// Shift+F8 adds a typed note to the last snapshot taken (Majeric, 2026-11-15: "add a note with a snapshot after taking
/// it"): the game stands still while it is typed, Enter adds it to the snapshot's text file as a "Note:" line, Escape
/// leaves without. Under the same debug switch as the snapshot itself.
public class FeedbackSnapshot : MonoBehaviour
{
	private const KeyCode Key = KeyCode.F8;
	private const KeyCode CellKey = KeyCode.F9;

	/// A cell's picture: narrow, so buildings lean out as little as they can, and square (px)
	public const float CellFieldOfView = 40;
	public const int CellSize = 1200;

	/// Renders a view to a file: position, rotation, path, field of view, width, height (SceneCapture, set by CellCapture:
	/// it's editor code, which this can't call)
	public static System.Func<Vector3, Quaternion, string, float, int, int, string> RenderView;

	/// Hard to mistake read aloud or retyped: no 0 or O, 1 or I, 2 or Z, 5 or S, 8 or B, and none of the rhyming letters
	private const string IdCharacters = "AFHJKLMQRWXY3479";
	private const int IdLength = 4;

	/// Its own generator, so a snapshot leaves the game's random sequence alone
	private static readonly System.Random IdRandom = new();
	private float _savedAt = -10;
	private string _caption;

	/// The longest note (characters)
	private const int LongestNote = 300;

	/// The last snapshot taken, for a note: its ID and its text file
	private string _lastId, _lastText;
	/// The note being typed; null when none is
	private string _note;
	/// The clock as it was before the note stopped it, and whether to start it again next frame
	private float _clock;
	private bool _restart;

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
		if ((GameWorld.CurrentOrScene.Player || FindFirstObjectByType<PlanetWorkshop>()) && !FindFirstObjectByType<FeedbackSnapshot>())
		{
			new GameObject("Feedback Snapshot").AddComponent<FeedbackSnapshot>();
		}
	}

	/// Where snapshots are saved: the project's Snapshots folder from the editor, the game's own data folder from a build
	/// (on Windows, AppData/LocalLow/DefaultCompany/Heliopause/Snapshots), which a build can always write to
	public static string Folder => Application.isEditor
		? Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Snapshots")
		: Path.Combine(Application.persistentDataPath, "Snapshots");

	private static bool Playing => !Frontend.Instance || Frontend.Instance.CurrentPage == Frontend.Page.Playing;

	private void Update()
	{
		if (_restart)
		{
			// A frame after the note ended, the clock stopped until now: Enter and Escape are the game's keys too
			// (Escape: the pause menu has taken the clock over if it got there first)
			_restart = false;
			if (Playing)
			{
				Time.timeScale = _clock;
			}
		}

		if (_note != null)
		{
			TypeNote();
			return;
		}

		if (GameConsole.Listening && Input.GetKeyDown(Key))
		{
			if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
			{
				BeginNote();
			}
			else
			{
				Save();
			}
		}
		if (GameConsole.Listening && Input.GetKeyDown(CellKey))
		{
			SaveCell();
		}
		if (Time.unscaledTime - _savedAt < 2.5f)
		{
			GameUI.DisplayInteractionInfo(_caption);
		}
		else if (_caption != null)
		{
			GameUI.CancelInteractionDisplay();
			_caption = null;
		}
	}

	private void Save()
	{
		string folder = Folder;
		Directory.CreateDirectory(folder);
		string id = NewId(folder);
		string name = System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + "_" + id;
		File.WriteAllText(Path.Combine(folder, name + ".txt"), Describe(id));
		ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
		Debug.Log($"Feedback snapshot {id} saved: {folder}/{name}.txt and .png");
		_savedAt = Time.unscaledTime;
		_caption = $"Snapshot {id}  (Shift+F8: add a note)";
		_lastId = id;
		_lastText = Path.Combine(folder, name + ".txt");
	}

	/// Starts a note for the last snapshot: the game stands still, as it does for F7's jump, while keys are text
	private void BeginNote()
	{
		_savedAt = Time.unscaledTime;
		if (_lastText == null || !File.Exists(_lastText))
		{
			_caption = "No snapshot to note yet: F8 takes one";
			return;
		}

		if (Time.timeScale <= 0 || !Playing)
		{
			return;
		}

		_note = "";
		_caption = null;
		_clock = Time.timeScale;
		Time.timeScale = 0;
		PlanetWorkshop.KeysHeld = true;
	}

	private void TypeNote()
	{
		bool save = false, leave = Input.GetKeyDown(KeyCode.Escape);
		foreach (char c in Input.inputString)
		{
			if (c == '\b')
			{
				_note = _note.Length > 0 ? _note.Substring(0, _note.Length - 1) : _note;
			}
			else if (c == '\n' || c == '\r')
			{
				save = true;
			}
			else if (c >= ' ' && _note.Length < LongestNote)
			{
				_note += c;
			}
		}

		if (!save && !leave)
		{
			GameUI.DisplayInteractionInfo($"Note for {_lastId}: {_note}_   (Enter saves, Esc leaves)");
			return;
		}

		string note = _note.Trim();
		_note = null;
		PlanetWorkshop.KeysHeld = false;
		_restart = true;
		_savedAt = Time.unscaledTime;
		if (save && note != "")
		{
			File.AppendAllText(_lastText, "Note: " + note + System.Environment.NewLine);
			Debug.Log($"Feedback snapshot {_lastId}: note added: {note}");
			_caption = $"Note added to {_lastId}";
		}
		else
		{
			_caption = $"No note added to {_lastId}";
		}
	}

	/// The cell the player is in, from above: saved as a snapshot is, with the place it was taken from in its text
	private void SaveCell()
	{
		_savedAt = Time.unscaledTime;
		if (RenderView == null)
		{
			_caption = "No cell capture: its render needs the editor";
			return;
		}
		if (!TestCamera.AbovePlayersCell(CellFieldOfView, out int cell, out Vector3 eye, out Quaternion look))
		{
			_caption = $"No cell capture: {TestCamera.Report}";
			return;
		}
		string about = TestCamera.Report;
		string folder = Folder;
		Directory.CreateDirectory(folder);
		string id = NewId(folder);
		string name = $"{System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)}_cell-{cell}_{id}";
		File.WriteAllText(Path.Combine(folder, name + ".txt"), Describe(id) + $"Cell capture from above: {about}\n");
		RenderView(eye, look, Path.Combine(folder, name + ".png"), CellFieldOfView, CellSize, CellSize);
		Debug.Log($"Cell capture {id} saved: Snapshots/{name}.txt and .png");
		_caption = $"Cell {cell}: {id}  (Shift+F8: add a note)";
		_lastId = id;
		_lastText = Path.Combine(folder, name + ".txt");
	}

	/// An ID no snapshot in the folder has
	private static string NewId(string folder)
	{
		while (true)
		{
			char[] characters = new char[IdLength];
			for (int i = 0; i < IdLength; i++)
			{
				characters[i] = IdCharacters[IdRandom.Next(IdCharacters.Length)];
			}

			string id = new(characters);
			if (Directory.GetFiles(folder, $"*_{id}.*").Length == 0)
			{
				return id;
			}
		}
	}

	private static string Describe(string id)
	{
		var sb = new StringBuilder();
		string V(Vector3 v) => $"({v.x:F2}, {v.y:F2}, {v.z:F2})";
		var player = GameWorld.CurrentOrScene.Player;
		var ship = Ship.Main;
		var cam = Camera.main;
		PlanetWorkshop workshop = player ? null : FindFirstObjectByType<PlanetWorkshop>();
		if (!cam && workshop)
		{
			cam = workshop.viewCamera;
		}
		sb.AppendLine($"Heliopause snapshot {id}, {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}, game time {Time.time:F1} s, scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");

		// Where: the astronaut, or the ship while seated or piloting
		var seated = ship && (ship.IsPiloted || ship.SeatedAt);
		var body = seated ? ship.Rigidbody : player ? player.Rigidbody : null;
		var at = body ? body.position : cam ? cam.transform.position : Vector3.zero;
		sb.AppendLine(seated ? $"In the ship ({(ship.IsPiloted ? "piloting" : "at the " + ship.SeatedAt.Name + " station")})" : player ? "On foot" : "No astronaut: the camera's place" + (workshop ? " in the Planet Workshop" : ""));
		sb.AppendLine($"World position {V(at)}");

		var nearest = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None)
			.OrderBy(b => (b.transform.position - at).magnitude - b.radius).FirstOrDefault();
		if (nearest)
		{
			var local = nearest.transform.InverseTransformPoint(at);
			sb.AppendLine($"Nearest body {nearest.bodyName}: {(at - nearest.transform.position).magnitude - nearest.radius:F1} m above its radius, local position {V(local)}");
			var rb = nearest.GetComponent<Rigidbody>();
			if (body && rb)
			{
				sb.AppendLine($"Velocity against {nearest.bodyName} {(body.linearVelocity - rb.linearVelocity).magnitude:F2} m/s (not counting its spin)");
			}
			var habitat = nearest.GetComponent<SpinHabitat>();
			if (habitat)
			{
				var ring = FairWeather.GroundSpace.Ring.FromLocal(habitat.transform.InverseTransformPoint(at));
				sb.AppendLine($"Fair Weather ring coordinates: s {ring.x:F1} m along, a {ring.y:F1} m across, h {ring.z:F1} m up");
			}
		}

		if (player)
		{
			sb.AppendLine($"Astronaut: {(player.gameObject.activeInHierarchy ? "active" : "switched off (seated)")}, mode {player.debugMode}, on {player.debugGround}");
		}

		if (cam)
		{
			sb.AppendLine($"Camera {V(cam.transform.position)} looking {V(cam.transform.forward)}, up {V(cam.transform.up)}, field of view {cam.fieldOfView:F1} deg");
			if (nearest)
			{
				sb.AppendLine($"Camera in {nearest.bodyName}'s frame: {V(nearest.transform.InverseTransformPoint(cam.transform.position))} looking {V(nearest.transform.InverseTransformDirection(cam.transform.forward))}");
			}
		}

		if (ship)
		{
			sb.AppendLine($"Ship {V(ship.Rigidbody.position)}, speed {ship.Rigidbody.linearVelocity.magnitude:F1} m/s, parked {ship.IsParked}, hatch {(ship.HatchOpen ? "open" : "shut")}, {(player ? (ship.Rigidbody.position - player.Rigidbody.position).magnitude.ToString("F1") + " m from the astronaut" : "")}");
		}

		var target = Hud.Instance ? Hud.Instance.LockedTarget : null;
		sb.AppendLine($"Target locked: {(target != null ? target.Name : "none")}");
		return sb.ToString();
	}
}
