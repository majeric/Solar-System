using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Pictures of Dreamcatcher, the station in Sleeping Giant's clouds, taken in edit mode on the model bench: the station
/// built on its own (Dreamcatcher.Preview), pictured whole and from inside each room, written as JPEGs to a folder. The
/// scene open before is opened again after. Seconds, where seeing it in the game takes a flight to Sleeping Giant.
public static class DreamcatcherPictures
{
	/// The views: name, eye and the point looked at, in the station's frame (x east, y up, z north; the habitat deck's
	/// floor at y = 0, the works' at -6.5). A zero eye means the whole station from the direction given as the look
	private static readonly (string name, Vector3 eye, Vector3 look)[] Views =
	{
		("overview-north-west", Vector3.zero, new Vector3(-0.6f, 0.35f, 1f)),
		("overview-south-east-below", Vector3.zero, new Vector3(0.7f, -0.45f, -0.8f)),
		("approach", new Vector3(0, 2.5f, 70), new Vector3(0, 6, 0)),
		("atrium", new Vector3(0, 1.7f, -9), new Vector3(0, 3.5f, 2)),
		("dock", new Vector3(0, 1.7f, 12), new Vector3(0, 1.2f, 20)),
		("observatory", new Vector3(20, 1.7f, 0), new Vector3(34, 1.2f, 2)),
		("garden-walk", new Vector3(-12, 1.7f, 0), new Vector3(-30, 1.5f, 0)),
		("cabin", new Vector3(-15.4f, 1.7f, 2.8f), new Vector3(-15.4f, 1.0f, 7.5f)),
		("lounge", new Vector3(-27, 1.7f, 0), new Vector3(-36, 1.4f, 0)),
		("conservatory", new Vector3(0, 1.7f, -12.5f), new Vector3(0, 1.5f, -27)),
		("stair-hall", new Vector3(-3, 1.7f, -27.6f), new Vector3(2, -5, -40)),
		("gas-works", new Vector3(0, -4.8f, -9.5f), new Vector3(0, -5, 0)),
		("pump-corridor", new Vector3(0, -4.8f, -25), new Vector3(0, -5, -11)),
		("sounding-room", new Vector3(12, -4.8f, 0), new Vector3(19, -6.8f, 0)),
		("intake-bay", new Vector3(-12.2f, -4.6f, 0), new Vector3(-17.5f, -6.8f, 0)),
	};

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
		Dreamcatcher station = Dreamcatcher.Preview(lit);
		try
		{
			foreach ((string name, Vector3 eye, Vector3 look) in Views)
			{
				if (!string.IsNullOrEmpty(filter) && !name.Contains(filter))
				{
					continue;
				}
				string file = Path.Combine(folder, $"dreamcatcher-{name}.jpg");
				written.Add(eye == Vector3.zero ? ModelBench.Overview(file, station.gameObject, look) : ModelBench.View(file, station.gameObject, eye, look, 75));
			}
		}
		finally
		{
			station.DestroyPreview();
			if (before != ModelBench.ScenePath && !string.IsNullOrEmpty(before))
			{
				EditorSceneManager.OpenScene(before);
			}
		}
		return string.Join("\n", written);
	}
}
