using System.Collections.Generic;
using System.IO;
using FairWeather;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Pictures of Fair Weather's tram car taken in edit mode on the model bench (MonorailCarKit), from outside and from
/// inside, written as JPEGs to a folder, with a count of each mesh's triangles and of any edge left open or faced the
/// wrong way. The scene open before is opened again after. Seconds, where seeing it in the game takes a ride.
public static class MonorailCarPictures
{
	private const float CarLength = 12;

	private static readonly (string name, Vector3 eye, Vector3 look)[] Views =
	{
		("outside", new Vector3(5, 2.6f, 9.5f), new Vector3(0, 1.2f, 0)),
		("side", new Vector3(11, 1.6f, 0), new Vector3(0, 1.2f, 0)),
		("nose", new Vector3(2.5f, 1.8f, 10), new Vector3(0, 1.3f, 5)),
		("above", new Vector3(4, 6, -7), new Vector3(0, 1.5f, 0)),
		("inside", new Vector3(0, 1.6f, -5.2f), new Vector3(0, 1.3f, 4)),
		("inside-window", new Vector3(-0.9f, 1.6f, 2.2f), new Vector3(1.4f, 1.4f, 4.2f)),
	};

	[MenuItem("Heliopause/Pictures/Fair Weather Tram Car")]
	private static void TakeFromMenu() => Debug.Log(Take("Temp/MonorailCar"));

	/// Takes every view (or those whose names contain filter) into folder; returns what it wrote, or why it couldn't
	public static string Take(string folder, string filter = null)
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
		MonorailCarKit.Parts parts = MonorailCarKit.Make(CarLength);
		List<Light> lamps = new List<Light>();
		MonorailCar car = MonorailCarKit.Build("Tram Car (pictures)", 0, parts, lamps);
		car.gameObject.hideFlags = HideFlags.DontSave;
		// Stood clear of the bench's ground: the skirt hangs 1.3 m under the floor
		car.transform.position = Vector3.up * 3;
		try
		{
			foreach (Light lamp in lamps)
			{
				lamp.enabled = true;
			}
			foreach (MeshFilter filter2 in car.GetComponentsInChildren<MeshFilter>())
			{
				written.Add($"{filter2.name}: {filter2.sharedMesh.triangles.Length / 3} triangles, {UnpairedEdges(filter2.sharedMesh)} edges open or faced the wrong way");
			}
			foreach ((string name, Vector3 eye, Vector3 look) in Views)
			{
				if (!string.IsNullOrEmpty(filter) && !name.Contains(filter))
				{
					continue;
				}
				written.Add(ModelBench.View(Path.Combine(folder, $"tram-car-{name}.jpg"), car.gameObject, eye, look, 65));
			}
		}
		finally
		{
			Object.DestroyImmediate(car.gameObject);
			parts.Destroy(true);
			if (before != ModelBench.ScenePath && !string.IsNullOrEmpty(before))
			{
				EditorSceneManager.OpenScene(before);
			}
		}
		return string.Join("\n", written);
	}

	/// How many edges of a mesh are not matched by one running the other way (corners welded to a tenth of a millimetre):
	/// none for closed solids facing outwards, however many of them touch
	private static int UnpairedEdges(Mesh mesh)
	{
		Vector3[] vertices = mesh.vertices;
		int[] triangles = mesh.triangles;
		Dictionary<Vector3Int, int> welded = new Dictionary<Vector3Int, int>();
		int[] id = new int[vertices.Length];
		for (int i = 0; i < vertices.Length; i++)
		{
			Vector3Int key = Vector3Int.RoundToInt(vertices[i] * 10000);
			if (!welded.TryGetValue(key, out id[i]))
			{
				id[i] = welded.Count;
				welded.Add(key, id[i]);
			}
		}
		Dictionary<(int, int), int> balance = new Dictionary<(int, int), int>();
		for (int t = 0; t < triangles.Length; t += 3)
		{
			for (int k = 0; k < 3; k++)
			{
				int a = id[triangles[t + k]];
				int b = id[triangles[t + (k + 1) % 3]];
				if (a == b)
				{
					continue;
				}
				(int, int) edge = a < b ? (a, b) : (b, a);
				balance.TryGetValue(edge, out int n);
				balance[edge] = n + (a < b ? 1 : -1);
			}
		}
		int open = 0;
		foreach (int n in balance.Values)
		{
			if (n != 0)
			{
				open++;
			}
		}
		return open;
	}
}
