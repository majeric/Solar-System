using System.Collections.Generic;
using System.IO;
using FairWeather;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Pictures of Fair Weather's hub station taken in edit mode on the model bench: a copy of the Fair Weather prefab with
/// the hub built onto it (FairWeatherHub.Preview), pictured from outside and from inside its spaces, written as JPEGs
/// to a folder. The scene open before is opened again after. Seconds, where seeing it in the game takes a flight.
public static class FairWeatherHubPictures
{
	private const string PrefabPath = "Assets/Prefabs/Fair Weather.prefab";

	/// How high the copy is lifted over the bench's ground (m): the ring is 3 km across
	private const float Lift = 4000;

	/// Where a view's eye is and the point it looks at, in the habitat's own space (y the spin axis), worked out from the
	/// first spoke's direction d, the direction along the ring t and its terminal's floor radius f
	private delegate (Vector3 eye, Vector3 look) View(Vector3 d, Vector3 t, float f);

	/// The views: name, whether the picture's up is towards the axis (on the ring, down a spoke, in the lobby) rather
	/// than up it, and where it looks from and at
	private static readonly (string name, bool axisUp, View view)[] Views =
	{
		("hub", false, (d, t, f) => (new Vector3(70, -120, 90), new Vector3(0, -205, 0))),
		("hub-below", false, (d, t, f) => (new Vector3(110, -300, -60), new Vector3(0, -225, 0))),
		("dock", false, (d, t, f) => (new Vector3(3, -108, 7), new Vector3(0, -123, 0))),
		("spoke", true, (d, t, f) => (d * 600 + t * 30 + Vector3.up * -262, d * 900 + Vector3.up * -232)),
		("terminal-outside", true, (d, t, f) => (d * (f - 25) + t * 30 + Vector3.up * -262, d * (f - 2) + Vector3.up * -226)),
		("doorway-from-ring", true, (d, t, f) => (d * (f - 1.7f) + t * 4 + Vector3.up * -186, d * (f - 1.6f) + Vector3.up * -200)),
		("passage", true, (d, t, f) => (d * (f - 1.6f) + Vector3.up * -197, d * (f - 1.5f) + Vector3.up * -230)),
		("terminal-inside", true, (d, t, f) => (d * (f - 1.6f) + t * 3.5f + Vector3.up * -221, d * (f - 1.4f) + Vector3.up * -232)),
		("lobby", true, (d, t, f) => (Rotate(d, 25) * 8 + Vector3.up * -223, d * 16.5f + Vector3.up * -229.85f)),
		("tube", true, (d, t, f) => (d * 2 + Vector3.up * -221, -d * 0.5f + Vector3.up * -170)),
	};

	private static Vector3 Rotate(Vector3 d, float degrees) => Quaternion.AngleAxis(-degrees, Vector3.up) * d;

	[MenuItem("Heliopause/Pictures/Fair Weather Hub")]
	private static void TakeFromMenu() => Debug.Log(Take("Temp/FairWeatherHub"));

	/// Takes every view (or those whose names contain filter) into folder; returns what it wrote, or why it couldn't
	public static string Take(string folder, string filter = null, bool lit = true)
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode)
		{
			return "not done: the editor is playing";
		}
		string before = SceneManager.GetActiveScene().path;
		if (before != ModelBench.ScenePath)
		{
			if (SceneManager.GetActiveScene().isDirty)
			{
				return $"not done: {before} has unsaved changes";
			}
			EditorSceneManager.OpenScene(ModelBench.ScenePath);
		}

		Directory.CreateDirectory(folder);
		List<string> written = new List<string>();
		// The copy hangs from a pivot: the bench's camera takes its up from the model it is handed, so the copy is turned
		// under the pivot to give the picture the up wanted
		GameObject pivot = new GameObject("Fair Weather (pictures)") { hideFlags = HideFlags.DontSave };
		pivot.transform.position = Vector3.up * Lift;
		GameObject copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), pivot.transform, false);
		copy.hideFlags = HideFlags.DontSave;
		FairWeatherHub hub = null;
		try
		{
			hub = FairWeatherHub.Preview(copy.GetComponent<SpinHabitat>(), lit);
			Vector3 d = new Vector3(Mathf.Cos(FairWeatherHub.SpokeDirection(0)), 0, Mathf.Sin(FairWeatherHub.SpokeDirection(0)));
			Vector3 t = new Vector3(-d.z, 0, d.x);
			float f = hub.TerminalFloor(0);
			written.Add($"spoke 1's terminal floor: {f:F1} m from the axis");
			foreach ((string name, bool axisUp, View view) in Views)
			{
				if (!string.IsNullOrEmpty(filter) && !name.Contains(filter))
				{
					continue;
				}
				Quaternion turn = axisUp ? Quaternion.FromToRotation(-d, Vector3.up) : Quaternion.identity;
				copy.transform.localRotation = turn;
				(Vector3 eye, Vector3 look) = view(d, t, f);
				written.Add(ModelBench.View(Path.Combine(folder, $"fair-weather-hub-{name}.jpg"), pivot, turn * eye, turn * look, 70));
			}
		}
		finally
		{
			if (hub)
			{
				hub.DestroyPreview();
			}
			Object.DestroyImmediate(pivot);
			if (before != ModelBench.ScenePath && !string.IsNullOrEmpty(before))
			{
				EditorSceneManager.OpenScene(before);
			}
		}
		return string.Join("\n", written);
	}
}
