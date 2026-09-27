using System.Text;
using UnityEngine;

// Temporary debug instrumentation (editor only): press F9 in play mode to log where the camera is relative to every
// body, which planet effect passes ran this frame, and save a screenshot, so a bug seen in play can be reproduced.
public class DebugSnapshot : MonoBehaviour
{
	private static int _count;

#if UNITY_EDITOR
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Create()
	{
		var go = new GameObject("Debug Snapshot (F9)");
		go.AddComponent<DebugSnapshot>();
		DontDestroyOnLoad(go);
	}
#endif

	private void Update()
	{
		if (!Input.GetKeyDown(KeyCode.F9))
		{
			return;
		}

		_count++;
		var cam = Camera.main;
		var camPos = cam.transform.position;
		var sb = new StringBuilder($"[DebugSnapshot {_count}] t={Time.time:F1} cam={camPos} forward={cam.transform.forward}\n");
		foreach (var body in NBodySimulation.Bodies)
		{
			var toBody = body.Position - camPos;
			var dst = toBody.magnitude;
			var angle = Vector3.Angle(cam.transform.forward, toBody);
			var line = $"  {body.bodyName}: dst={dst:F0} ({dst / body.radius:F2} radii) angleFromView={angle:F1}";
			var generator = body.GetComponentInChildren<CelestialBodyGenerator>();
			if (generator && generator.body != null && generator.body.shading)
			{
				var shading = generator.body.shading;
				if (shading.hasAtmosphere && shading.atmosphereSettings)
				{
					line += $" atmosphereTop={shading.atmosphereSettings.AtmosphereRadius01 * generator.BodyScale:F0}";
				}

				foreach (var layer in shading.CloudLayers)
				{
					line += $" cloudShell={layer.shellRadius.x * generator.BodyScale:F0}-{layer.shellRadius.y * generator.BodyScale:F0}";
				}

				line += $" ocean={generator.GetOceanRadius():F0}";
			}

			sb.AppendLine(line);
		}

		var post = FindAnyObjectByType<CustomPostProcessing>();
		if (post)
		{
			var field = typeof(CustomPostProcessing).GetField("effects", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
			if (field?.GetValue(post) is System.Collections.IEnumerable effects)
			{
				foreach (var effect in effects)
				{
					if (effect is PlanetEffects planetEffects)
					{
						var materials = planetEffects.GetMaterials();
						sb.Append("  passes: ");
						foreach (var m in materials)
						{
							sb.Append(m ? m.shader.name + ", " : "null, ");
						}

						sb.AppendLine();
					}
				}
			}
		}

		var path = $"{Application.dataPath}/../Temp/DebugSnapshot_{_count}.png";
		ScreenCapture.CaptureScreenshot(path);
		sb.AppendLine($"  screenshot: {path}");
		Debug.Log(sb.ToString());
	}
}
