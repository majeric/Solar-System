using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Pictures of the Ark taken in edit mode on the model bench: the ark built on its own (Ark.Preview), pictured whole and
/// from inside each space, written as JPEGs to a folder. The scene open before is opened again after. Seconds, where
/// seeing it in the game takes a flight out past Humble Abode.
public static class ArkPictures
{
	/// The views: name, the part whose space the eye and the point looked at are in ("" for the ark's own: z along the
	/// spine, the bow at +z; a pod's: y up towards the spine, its floor at y = 0), eye and look. A zero eye means the
	/// whole ark from the direction given as the look
	private static readonly (string name, string part, Vector3 eye, Vector3 look)[] Views =
	{
		("overview-bow-quarter", "", Vector3.zero, new Vector3(0.7f, 0.45f, 1f)),
		("overview-side", "", Vector3.zero, new Vector3(1f, 0.2f, -0.15f)),
		("overview-stern", "", Vector3.zero, new Vector3(-0.5f, -0.4f, -1f)),
		("approach", "", new Vector3(14, 6, 340), new Vector3(0, 0, 290)),
		("dock", "", new Vector3(0, 0.1f, 284), new Vector3(0, -0.4f, 300)),
		("bridge", "", new Vector3(0, 0.6f, 264), new Vector3(0, 0.2f, 282)),
		("corridor", "", new Vector3(0, 0, 250), new Vector3(0, 0, 200)),
		("hub", "", new Vector3(0, 0, 132), new Vector3(0, 4, 116)),
		("spoke-down", "Ring 1/Pod 1: Garden", new Vector3(0, 60, 0.9f), new Vector3(0, 6, 0)),
		("garden", "Ring 1/Pod 1: Garden", new Vector3(10.5f, 1.7f, 0), new Vector3(-8, 2.2f, -2)),
		("garden-up", "Ring 1/Pod 1: Garden", new Vector3(4, 1.6f, -1), new Vector3(0, 6, 2)),
		("sleepers", "Ring 1/Pod 2: Sleepers' Hall", new Vector3(11, 1.7f, 0), new Vector3(-6, 1.0f, 3)),
		("commons", "Ring 1/Pod 3: Commons", new Vector3(11, 1.7f, 0), new Vector3(-6, 1.0f, 2)),
		("cabins", "Ring 1/Pod 4: Cabins", new Vector3(11, 1.7f, 0), new Vector3(-6, 1.2f, 1)),
		("infirmary", "Ring 1/Pod 5: Infirmary", new Vector3(11, 1.7f, 0), new Vector3(-6, 1.0f, 2)),
		("seed-vault", "Ring 1/Pod 6: Seed Vault", new Vector3(11, 1.7f, 0), new Vector3(-6, 1.2f, 4)),
		("tube", "Ring 1/Pod 1: Garden", new Vector3(11.5f, 1.7f, 0), new Vector3(30, 0.6f, 0)),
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
		Ark ark = Ark.Preview(lit);
		try
		{
			foreach ((string name, string part, Vector3 eye, Vector3 look) in Views)
			{
				if (!string.IsNullOrEmpty(filter) && !name.Contains(filter))
				{
					continue;
				}
				string file = Path.Combine(folder, $"ark-{name}.jpg");
				Transform frame = string.IsNullOrEmpty(part) ? ark.transform : ark.transform.Find(part);
				if (!frame)
				{
					written.Add($"{name}: no part {part}");
					continue;
				}
				if (eye == Vector3.zero)
				{
					written.Add(ModelBench.Overview(file, ark.gameObject, look));
					continue;
				}
				// A pod pictured with the ring turned so the pod hangs under the spine, its up the ark's (the bench's camera
				// takes its up from the model it is handed, which must be the whole ark: it hides everything else), and the
				// ark lifted clear of the bench's ground
				Transform ring = frame.parent ? frame.parent : ark.transform;
				if (frame != ark.transform)
				{
					Vector3 podUp = ring.InverseTransformDirection(frame.up);
					ring.localRotation = Quaternion.FromToRotation(new Vector3(podUp.x, podUp.y, 0), Vector3.up);
					ark.transform.position = Vector3.up * (Ark.FloorRadius + 20);
				}
				Vector3 eyeInArk = ark.transform.InverseTransformPoint(frame.TransformPoint(eye));
				Vector3 lookInArk = ark.transform.InverseTransformPoint(frame.TransformPoint(look));
				written.Add(ModelBench.View(file, ark.gameObject, eyeInArk, lookInArk, 75));
				ring.localRotation = Quaternion.identity;
				ark.transform.position = Vector3.zero;
			}
		}
		finally
		{
			ark.DestroyPreview();
			if (before != ModelBench.ScenePath && !string.IsNullOrEmpty(before))
			{
				EditorSceneManager.OpenScene(before);
			}
		}
		return string.Join("\n", written);
	}
}
