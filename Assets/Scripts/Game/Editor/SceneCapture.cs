using System.IO;
using UnityEngine;

/// Review renders of a celestial body in play mode: a copy of the main camera (so every image effect runs) is put
/// some radii from the body, looking at it, renders one frame to a PNG, and is thrown away. For checking how a change
/// looks on the sun or a planet without flying there.
public static class SceneCapture
{
	private static readonly int CameraSplitId = Shader.PropertyToID("_CameraSplit");

	/// bodyName "Sun" finds the sun whatever it's called; distance is in the body's radii from its centre; angle turns
	/// the viewpoint round the body from the side facing the camera's current position; elevation lifts it towards
	/// the body's own north (its spin axis), in degrees
	public static string CaptureBody(string bodyName, float distance, float angle, string path, float fov = 50,
		int width = 1600, int height = 900, float elevation = 0, bool singleCamera = false)
	{
		if (!Application.isPlaying)
		{
			return "Enter play mode first";
		}
		var main = Camera.main;
		CelestialBody body = null;
		foreach (var b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (bodyName == "Sun" ? b.bodyType == CelestialBody.BodyType.Sun : b.bodyName == bodyName)
			{
				body = b;
			}
		}

		if (!body || !main)
		{
			return "No such body, or no main camera";
		}

		var copy = Object.Instantiate(main.gameObject);
		try
		{
			foreach (var listener in copy.GetComponentsInChildren<AudioListener>())
			{
				listener.enabled = false;
			}
			foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>())
			{
				// Keep the image effects; drop anything that would move the camera
				if (behaviour.GetType().Namespace == null && behaviour.GetType().Name.Contains("Controller"))
				{
					behaviour.enabled = false;
				}
			}

			var centre = body.transform.position;
			var from = (main.transform.position - centre).normalized;
			if (from.sqrMagnitude < 0.5f)
			{
				from = Vector3.forward;
			}
			from = Quaternion.AngleAxis(angle, Vector3.up) * from;
			var north = body.transform.up;
			var level = Vector3.ProjectOnPlane(from, north);
			if (elevation != 0 && level.sqrMagnitude > 1e-4f)
			{
				from = Quaternion.AngleAxis(elevation, Vector3.Cross(level, north).normalized) * level.normalized;
			}
			var camera = copy.GetComponent<Camera>();
			camera.fieldOfView = fov;
			copy.transform.SetParent(null);
			copy.transform.position = centre + from * body.radius * distance;
			copy.transform.rotation = Quaternion.LookRotation(centre - copy.transform.position, elevation != 0 ? north : Vector3.up);

			var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
			camera.targetTexture = texture;
			var split = copy.GetComponent<CameraSplit>();
			if (singleCamera && split)
			{
				// One camera over the whole range, as before the split (for comparing)
				Object.DestroyImmediate(copy.transform.Find("Far Camera").gameObject);
				Object.DestroyImmediate(split);
				split = null;
				camera.farClipPlane = CameraSplit.FarDistance;
				camera.clearFlags = CameraClearFlags.SolidColor;
				Shader.SetGlobalFloat(CameraSplitId, 0);
			}

			System.Action shoot = () =>
			{
				if (split)
				{
					split.RenderInto(texture);
				}
				else
				{
					camera.Render();
				}
			};
			System.Action detachStars = FadeStarsFor(copy, camera, shoot);
			shoot();
			detachStars?.Invoke();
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
			if (singleCamera)
			{
				Shader.SetGlobalFloat(CameraSplitId, CameraSplit.Active ? 1 : 0);
			}
			return $"Saved {path}";
		}
		finally
		{
			Object.DestroyImmediate(copy);
		}
	}

	/// A review render from any viewpoint (world space), e.g. inside the ship
	public static string CaptureFrom(Vector3 position, Quaternion rotation, string path, float fov = 70, int width = 1600,
		int height = 900)
	{
		if (!Application.isPlaying)
		{
			return "Enter play mode first";
		}
		var main = Camera.main;
		if (!main)
		{
			return "No main camera";
		}
		var copy = Object.Instantiate(main.gameObject);
		try
		{
			foreach (var listener in copy.GetComponentsInChildren<AudioListener>())
			{
				listener.enabled = false;
			}
			foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>())
			{
				if (behaviour.GetType().Namespace == null && behaviour.GetType().Name.Contains("Controller"))
				{
					behaviour.enabled = false;
				}
			}

			var camera = copy.GetComponent<Camera>();
			camera.fieldOfView = fov;
			copy.transform.SetParent(null);
			copy.transform.SetPositionAndRotation(position, rotation);
			// Antialiased and in HDR as the game's view is, when its camera allows them (a plain texture has neither: thin
			// details shimmered, and nothing was bright enough for the bloom, so a glow in the game didn't show here)
			var texture = new RenderTexture(width, height, 24, camera.allowHDR ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.ARGB32)
				{ antiAliasing = camera.allowMSAA ? Mathf.Max(1, QualitySettings.antiAliasing) : 1 };
			camera.targetTexture = texture;
			var split = copy.GetComponent<CameraSplit>();
			System.Action shoot = () =>
			{
				if (split)
				{
					split.RenderInto(texture);
				}
				else
				{
					camera.Render();
				}
			};
			System.Action detachStars = FadeStarsFor(copy, camera, shoot);
			shoot();
			detachStars?.Invoke();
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

	/// A camera copy gets no star fade of its own: the stars fade behind bright things using the previous frame of the
	/// camera they follow. Hand the sky this copy's post-processing and render once to fill that picture, then the real
	/// render fades like the game's
	private static System.Action FadeStarsFor(GameObject copy, Camera camera, System.Action renderOnce)
	{
		StarTest stars = Object.FindFirstObjectByType<StarTest>();
		CustomPostProcessing post = copy.GetComponent<CustomPostProcessing>();
		if (!stars || !post)
		{
			return null;
		}

		post.onPostProcessingComplete += stars.Set;
		StarTest.CaptureCamera = camera;
		renderOnce();
		return () =>
		{
			post.onPostProcessingComplete -= stars.Set;
			StarTest.CaptureCamera = null;
		};
	}
}
