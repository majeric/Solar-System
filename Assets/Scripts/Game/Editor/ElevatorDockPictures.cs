using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Pictures of the space elevator's top station (its dock's house) taken in edit mode on the model bench: the house
/// and its floor built on their own (SpaceElevator.PreviewTopStation), pictured from inside and outside at the east
/// and west walls. The scene open before is opened again after.
public static class ElevatorDockPictures
{
	private static readonly (string name, Vector3 eye, Vector3 look)[] Views =
	{
		("east-inside", new Vector3(6, 1.7f, 3), new Vector3(11, 1.5f, 0)),
		("east-outside", new Vector3(21, 3.5f, 8), new Vector3(11, 1.8f, 0)),
		("west-inside", new Vector3(-6, 1.7f, -3), new Vector3(-11, 1.5f, 0)),
		("west-outside", new Vector3(-21, 3.5f, -8), new Vector3(-11, 1.8f, 0)),
	};

	[MenuItem("Heliopause/Pictures/Space Elevator Dock")]
	private static void TakeFromMenu() => Debug.Log(Take("Temp/ElevatorDock"));

	/// Takes every view into folder; returns what it wrote, or why it couldn't
	public static string Take(string folder)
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
		GameObject station = SpaceElevator.PreviewTopStation();
		// Stood clear of the bench's ground
		station.transform.position = Vector3.up * 3;
		HashSet<Object> made = new HashSet<Object>();
		foreach (MeshFilter filter in station.GetComponentsInChildren<MeshFilter>(true))
		{
			made.Add(filter.sharedMesh);
		}
		foreach (MeshCollider collider in station.GetComponentsInChildren<MeshCollider>(true))
		{
			made.Add(collider.sharedMesh);
		}
		foreach (Renderer renderer in station.GetComponentsInChildren<Renderer>(true))
		{
			made.Add(renderer.sharedMaterial);
		}
		try
		{
			foreach ((string name, Vector3 eye, Vector3 look) in Views)
			{
				written.Add(ModelBench.View(Path.Combine(folder, $"elevator-dock-{name}.jpg"), station, eye, look, 65));
			}
		}
		finally
		{
			Object.DestroyImmediate(station);
			foreach (Object o in made)
			{
				if (o)
				{
					Object.DestroyImmediate(o);
				}
			}
			if (before != ModelBench.ScenePath && !string.IsNullOrEmpty(before))
			{
				EditorSceneManager.OpenScene(before);
			}
		}
		return string.Join("\n", written);
	}
}
