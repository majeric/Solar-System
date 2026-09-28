using System.IO;
using UnityEngine;

/// Review renders of a celestial body in play mode: a copy of the main camera (so every image effect runs) is put
/// some radii from the body, looking at it, renders one frame to a PNG, and is thrown away. For checking how a change
/// looks on the sun or a planet without flying there.
public static class SceneCapture
{
	/// bodyName "Sun" finds the sun whatever it's called; distance is in the body's radii from its centre; angle turns
	/// the viewpoint round the body from the side facing the camera's current position
	public static string CaptureBody(string bodyName, float distance, float angle, string path, float fov = 50,
		int width = 1600, int height = 900)
	{
		if (!Application.isPlaying) return "Enter play mode first";
		var main = Camera.main;
		CelestialBody body = null;
		foreach (var b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (bodyName == "Sun" ? b.bodyType == CelestialBody.BodyType.Sun : b.bodyName == bodyName) body = b;
		}

		if (!body || !main) return "No such body, or no main camera";

		var copy = Object.Instantiate(main.gameObject);
		try
		{
			foreach (var listener in copy.GetComponentsInChildren<AudioListener>()) listener.enabled = false;
			foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>())
			{
				// Keep the image effects; drop anything that would move the camera
				if (behaviour.GetType().Namespace == null && behaviour.GetType().Name.Contains("Controller")) behaviour.enabled = false;
			}

			var centre = body.transform.position;
			var from = (main.transform.position - centre).normalized;
			if (from.sqrMagnitude < 0.5f) from = Vector3.forward;
			from = Quaternion.AngleAxis(angle, Vector3.up) * from;
			var camera = copy.GetComponent<Camera>();
			camera.fieldOfView = fov;
			copy.transform.SetParent(null);
			copy.transform.position = centre + from * body.radius * distance;
			copy.transform.rotation = Quaternion.LookRotation(centre - copy.transform.position, Vector3.up);

			var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
			camera.targetTexture = texture;
			camera.Render();
			RenderTexture.active = texture;
			var image = new Texture2D(width, height, TextureFormat.RGB24, false);
			image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
			image.Apply();
			RenderTexture.active = null;
			camera.targetTexture = null;
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllBytes(path, image.EncodeToPNG());
			Object.DestroyImmediate(image);
			texture.Release();
			Object.DestroyImmediate(texture);
			return $"Saved {path}";
		}
		finally
		{
			Object.DestroyImmediate(copy);
		}
	}
}
