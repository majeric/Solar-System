using System.IO;
using FairWeather.Generation;
using UnityEngine;

namespace FairWeather
{
	/// Renders Fair Weather from chosen ring positions, for reviewing the generated look (play mode only). The ring is
	/// turned about its spin axis so the spot stands in daylight (the station's own spin would bring it there within
	/// a minute and a half), a copy of the main camera renders it with all its effects, and everything is put back.
	public static class FairWeatherReview
	{
		private static readonly int CameraSplitId = Shader.PropertyToID("_CameraSplit");

		/// degrees round the ring, axial offset, eye height above the ground; yaw 0 looks along the ring (increasing
		/// s), 90 across towards +a; pitch down in degrees; sunFromNoon: how far the sun has moved past noon
		public static string Capture(float degrees, float axial, float eye, float yaw, float pitch, string path,
			float sunFromNoon = 35, float fov = 60, int width = 1600, int height = 900, bool singleCamera = false)
		{
			if (!Application.isPlaying)
			{
				return "Enter play mode first";
			}
			SpinHabitat habitat = Object.FindFirstObjectByType<SpinHabitat>();
			Camera main = Camera.main;
			if (!habitat || !main)
			{
				return "No habitat or main camera";
			}

			float s = GroundSpace.Ring.SFromDegrees(degrees);
			float ground = GroundHeight(s, axial);
			Transform t = habitat.transform;
			Quaternion saved = t.rotation;
			GameObject copy = Object.Instantiate(main.gameObject);
			try
			{
				// Turn the ring so the spot's up leans towards the sun by sunFromNoon (in the plane of the spin)
				Transform sun = FindSun();
				if (sun)
				{
					Vector3 axis = t.up;
					Vector3 up = t.rotation * GroundSpace.Ring.Up(s);
					Vector3 toSun = (sun.position - t.position).normalized;
					float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(up, axis), Vector3.ProjectOnPlane(toSun, axis), axis);
					t.rotation = Quaternion.AngleAxis(angle - sunFromNoon, axis) * t.rotation;
				}

				foreach (AudioListener listener in copy.GetComponentsInChildren<AudioListener>())
				{
					listener.enabled = false;
				}
				foreach (MonoBehaviour behaviour in copy.GetComponentsInChildren<MonoBehaviour>())
				{
					// Keep the image effects; drop anything that would move the camera
					if (behaviour.GetType().Namespace == null && behaviour.GetType().Name.Contains("Controller"))
					{
						behaviour.enabled = false;
					}
				}

				Camera camera = copy.GetComponent<Camera>();
				camera.fieldOfView = fov;
				Vector3 local = GroundSpace.Ring.ToLocal(s, axial, ground + eye);
				Vector3 upLocal = GroundSpace.Ring.Up(s);
				Vector3 look = Quaternion.AngleAxis(yaw, upLocal) * GroundSpace.Ring.Along(s);
				look = Quaternion.AngleAxis(pitch, Vector3.Cross(upLocal, look)) * look;
				copy.transform.SetParent(null);
				copy.transform.position = t.TransformPoint(local);
				copy.transform.rotation = Quaternion.LookRotation(t.TransformDirection(look), t.TransformDirection(upLocal));

				RenderTexture texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
				camera.targetTexture = texture;
				CameraSplit split = copy.GetComponent<CameraSplit>();
				if (singleCamera && split)
				{
					Object.DestroyImmediate(copy.transform.Find("Far Camera").gameObject);
					Object.DestroyImmediate(split);
					split = null;
					camera.farClipPlane = CameraSplit.FarDistance;
					camera.clearFlags = CameraClearFlags.SolidColor;
					Shader.SetGlobalFloat(CameraSplitId, 0);
				}

				if (split)
				{
					split.RenderInto(texture);
				}
				else
				{
					camera.Render();
				}
				RenderTexture.active = texture;
				Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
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
				return $"Saved {path} (ground {ground:F1} m)";
			}
			finally
			{
				Object.DestroyImmediate(copy);
				t.rotation = saved;
			}
		}

		/// From a camera point (ring space, eye metres above the ground) looking at a target point on the ground
		public static string CaptureLookAt(float camS, float camA, float eye, float targetS, float targetA, string path, float sunFromNoon = 25)
		{
			float s0 = GroundSpace.Ring.Wrap(camS);
			float h0 = GroundHeight(s0, camA) + eye;
			float h1 = GroundHeight(targetS, targetA) + 2;
			float ds = GroundSpace.Ring.Delta(s0, targetS);
			float da = targetA - camA;
			float flat = Mathf.Sqrt(ds * ds + da * da);
			// Yaw: 0 looks along the ring, positive turns towards +a
			float yaw = Mathf.Atan2(da, ds) * Mathf.Rad2Deg;
			float pitch = Mathf.Atan2(h0 - h1, flat) * Mathf.Rad2Deg;
			return Capture(s0 / GroundSpace.Ring.Radius * Mathf.Rad2Deg, camA, eye, yaw, pitch, path, sunFromNoon);
		}

		private static RingGrid _height;

		private static float GroundHeight(float s, float a)
		{
			_height ??= RingGrid.Load(GroundSpace.Ring, GenStore.Root + "/height.bytes");
			return _height?.Sample(s, a) ?? 0;
		}

		public static void Reload() => _height = null;

		private static Transform FindSun()
		{
			foreach (CelestialBody body in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyType == CelestialBody.BodyType.Sun)
				{
					return body.transform;
				}
			}

			return null;
		}
	}
}
