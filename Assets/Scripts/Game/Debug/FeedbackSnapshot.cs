#if UNITY_EDITOR
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// Press F8 while playing in the editor to save where you are, for a report like "this looks wrong here": a text
/// file with the position (relative to the nearest body, and in Fair Weather's ring coordinates when on it), the
/// velocity against that body, where the camera looks, the ship's state and what's targeted, and a screenshot of the
/// game view beside it. Saved in the project's Snapshots folder (not in Assets, and ignored by git), so they can be
/// read back and the spot reproduced exactly.
public class FeedbackSnapshot : MonoBehaviour
{
	private const KeyCode Key = KeyCode.F8;
	private float _savedAt = -10;
	private string _savedName;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		if (FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include) && !FindFirstObjectByType<FeedbackSnapshot>())
		{
			new GameObject("Feedback Snapshot").AddComponent<FeedbackSnapshot>();
		}
	}

	private void Update()
	{
		if (Input.GetKeyDown(Key))
		{
			Save();
		}
		if (Time.unscaledTime - _savedAt < 2.5f)
		{
			GameUI.DisplayInteractionInfo($"Snapshot saved: {_savedName}");
		}
		else if (_savedName != null)
		{
			GameUI.CancelInteractionDisplay();
			_savedName = null;
		}
	}

	private void Save()
	{
		var folder = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Snapshots");
		Directory.CreateDirectory(folder);
		var name = System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
		File.WriteAllText(Path.Combine(folder, name + ".txt"), Describe());
		ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
		Debug.Log($"Feedback snapshot saved: Snapshots/{name}.txt and .png");
		_savedAt = Time.unscaledTime;
		_savedName = name;
	}

	private static string Describe()
	{
		var sb = new StringBuilder();
		string V(Vector3 v) => $"({v.x:F2}, {v.y:F2}, {v.z:F2})";
		var player = FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
		var ship = FindFirstObjectByType<Ship>();
		var cam = Camera.main;
		sb.AppendLine($"Heliopause snapshot, {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}, game time {Time.time:F1} s, scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");

		// Where: the astronaut, or the ship while seated or piloting
		var seated = ship && (ship.IsPiloted || ship.SeatedAt);
		var body = seated ? ship.Rigidbody : player ? player.Rigidbody : null;
		var at = body ? body.position : cam ? cam.transform.position : Vector3.zero;
		sb.AppendLine(seated ? $"In the ship ({(ship.IsPiloted ? "piloting" : "at the " + ship.SeatedAt.Name + " station")})" : "On foot");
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
				var ring = FairWeather.RingSpace.FromLocal(habitat.transform.InverseTransformPoint(at));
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
#endif
