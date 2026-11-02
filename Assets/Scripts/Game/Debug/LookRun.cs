using System.Collections;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

/// The URP look test's fixed spots round the town: the same camera in the built-in and URP versions, with a shot and
/// the frame's cost at each. From the editor in play, with TownLights ready: LookRun.Begin("label"). In a player:
/// -lookRun label -lookCell n [-lookOut folder], which starts a new game, makes the town and does night and day.
public class LookRun : MonoBehaviour
{
	public static string Status = "";
	public static bool Done;

	private string _label = "run", _folder = "Temp/look";
	private int _cell = -1;
	private bool _standalone;
	private ProfilerRecorder _draws, _setPass, _batches, _triangles;
	private readonly FrameTiming[] _timing = new FrameTiming[1];

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void FromCommandLine()
	{
		string[] args = System.Environment.GetCommandLineArgs();
		int at = System.Array.IndexOf(args, "-lookRun");
		if (at < 0 || at + 1 >= args.Length)
		{
			return;
		}
		LookRun run = Make(args[at + 1]);
		run._standalone = true;
		int i = System.Array.IndexOf(args, "-lookOut");
		if (i >= 0)
		{
			run._folder = args[i + 1];
		}
		i = System.Array.IndexOf(args, "-lookCell");
		if (i >= 0)
		{
			run._cell = int.Parse(args[i + 1]);
		}
	}

	private static LookRun Make(string label)
	{
		Done = false;
		GameObject go = new GameObject("Look Run");
		DontDestroyOnLoad(go);
		LookRun run = go.AddComponent<LookRun>();
		run._label = label;
		return run;
	}

	/// In the editor, in play, with the town made and the sun where it's wanted
	public static string Begin(string label)
	{
		Make(label);
		return "started " + label;
	}

	/// Sends the sun to a height (going down) and all but stops the clock there, in the editor, in play
	public static string SunTo(float height)
	{
		Done = false;
		GameObject go = new GameObject("Look Sun");
		LookRun run = go.AddComponent<LookRun>();
		run._label = "sun";
		run._sunOnly = true;
		run._sunWanted = height;
		return "sun going to " + height;
	}

	private bool _sunOnly;
	private float _sunWanted;

	private void Say(string what)
	{
		Status = _label + ": " + what;
		Debug.Log("[Look] " + Status);
	}

	private IEnumerator Start()
	{
		Application.runInBackground = true;
		QualitySettings.vSyncCount = 0;
		Application.targetFrameRate = -1;
		PerfCapture.Enabled = false;
		Directory.CreateDirectory(_folder);
		_draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
		_setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 1);
		_batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 1);
		_triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);

		if (_sunOnly)
		{
			yield return Sun(_sunWanted);
		}
		else if (_standalone)
		{
			yield return World();
			yield return Sun(-0.7f);
			yield return Spots(_label + "-night");
			yield return Sun(0.75f);
			yield return Spots(_label + "-day");
		}
		else
		{
			yield return Spots(_label);
		}
		Say("done");
		Done = true;
		if (_standalone)
		{
			Application.Quit();
		}
		Destroy(gameObject);
	}

	private IEnumerator World()
	{
		Say("menu");
		while (!Frontend.Instance || Frontend.Instance.CurrentPage == Frontend.Page.Splash)
		{
			if (Frontend.Instance)
			{
				Frontend.Instance.SendMessage("OnSpikeSkipSplash", SendMessageOptions.DontRequireReceiver);
			}
			yield return null;
		}
		yield return new WaitForSecondsRealtime(1);
		typeof(Frontend).GetMethod("StartNewGame", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(Frontend.Instance, null);
		float limit = Time.realtimeSinceStartup + 400;
		while (Time.realtimeSinceStartup < limit && !(Frontend.Instance && Frontend.Instance.CurrentPage == Frontend.Page.Playing && SpaceElevator.Instance && SpaceElevator.Instance.Built))
		{
			yield return new WaitForSecondsRealtime(0.5f);
		}
		yield return new WaitForSecondsRealtime(5);
		for (int i = 0; i < 40 && !TestSites.Place("layout-cell-" + _cell); i++)
		{
			yield return new WaitForSecondsRealtime(3);
		}
		Say(TestSites.Report);
		TownLights.Make(_cell);
		while (!TownLights.Ready)
		{
			yield return new WaitForSecondsRealtime(0.5f);
		}
		Say(TownLights.Report);
	}

	/// Time sped up until the sun's height at the town is at this (going down), then all but stopped
	private IEnumerator Sun(float want)
	{
		Time.timeScale = 20;
		float last = LookSun.Height();
		float deadline = Time.realtimeSinceStartup + 120;
		while (Time.realtimeSinceStartup < deadline)
		{
			yield return null;
			float now = LookSun.Height();
			if (last >= want && now < want)
			{
				break;
			}
			last = now;
		}
		Time.timeScale = 0.001f;
		yield return new WaitForSecondsRealtime(1);
		Say("sun " + LookSun.Height().ToString("F2"));
	}

	private IEnumerator Spots(string label)
	{
		Vector3 street = TownLights.StreetLocal, ahead = TownLights.StreetAheadLocal;
		Vector3 up = street.normalized;
		Vector3 along = Vector3.ProjectOnPlane(ahead - street, up).normalized;
		Vector3 side = Vector3.Cross(up, along);
		StringBuilder sb = new StringBuilder("spot\tframe_ms\tmain_ms\trender_ms\tgpu_ms\tdraws\tsetpass\tbatches\ttris\tlights_town\tlights_all\n");

		// The town from the air, 200 m up, 260 m out, looking at its middle
		yield return Shoot(label, "air", street + up * 200 - along * 260, street + along * 40, sb);
		// On a path at eye level, down the street
		yield return Shoot(label, "path", street + up * 1.7f + side * 1.2f, ahead + up * 1.5f, sb);
		// Coming in: 1.2 km out, 130 m up, descending towards the middle
		Vector3 approach = street + up * 130 - along * 1200;
		float clearance = 0;
		for (int i = 0; i <= 4; i++)
		{
			Vector3 on = Vector3.Lerp(approach, street, i / 5f);
			yield return TownLights.Instance.Ground(on);
			clearance = Mathf.Max(clearance, TownLights.LastGround + 130 - on.magnitude);
		}
		approach += up * clearance;
		yield return Shoot(label, "approach", approach, street + up * 10, sb);
		File.WriteAllText(Path.Combine(_folder, label + ".tsv"), sb.ToString());
	}

	private IEnumerator Shoot(string label, string spot, Vector3 at, Vector3 target, StringBuilder sb)
	{
		Say(label + " " + spot);
		TestCamera.Place(at, target);
		float t0 = Time.realtimeSinceStartup;
		yield return new WaitForSecondsRealtime(2);
		while (Time.realtimeSinceStartup - t0 < 90 && !Settled())
		{
			yield return new WaitForSecondsRealtime(0.5f);
		}
		yield return new WaitForSecondsRealtime(4);
		WriteSpot(label, spot, at, target);
		ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(_folder, label + "-" + spot + ".png")));
		yield return new WaitForSecondsRealtime(1);

		double frame = 0, main = 0, render = 0, gpu = 0;
		int n = 0;
		float end = Time.realtimeSinceStartup + 6;
		while (Time.realtimeSinceStartup < end)
		{
			yield return null;
			FrameTimingManager.CaptureFrameTimings();
			if (FrameTimingManager.GetLatestTimings(1, _timing) > 0)
			{
				frame += _timing[0].cpuFrameTime;
				main += _timing[0].cpuMainThreadFrameTime;
				render += _timing[0].cpuRenderThreadFrameTime;
				gpu += _timing[0].gpuFrameTime;
				n++;
			}
		}
		int lights = 0;
		foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
		{
			lights += l.isActiveAndEnabled ? 1 : 0;
		}
		n = Mathf.Max(1, n);
		sb.Append(spot).Append('\t').Append((frame / n).ToString("F2")).Append('\t').Append((main / n).ToString("F2")).Append('\t').Append((render / n).ToString("F2")).Append('\t').Append((gpu / n).ToString("F2")).Append('\t')
			.Append(_draws.LastValue).Append('\t').Append(_setPass.LastValue).Append('\t').Append(_batches.LastValue).Append('\t').Append(_triangles.LastValue).Append('\t')
			.Append(TownLights.LightsOn).Append('\t').Append(lights).Append('\n');
	}

	/// One line of everything needed to stand at this spot again from another project: all in Humble Abode's own frame
	private void WriteSpot(string label, string spot, Vector3 at, Vector3 target)
	{
		Camera camera = Camera.main;
		Transform home = TownLights.Instance.transform.parent;
		Quaternion rotation = Quaternion.Inverse(home.rotation) * camera.transform.rotation;
		Vector3 sun = home.InverseTransformDirection(LookSun.Direction(home.position));
		string path = Path.Combine(_folder, "spots.tsv");
		if (!File.Exists(path))
		{
			File.WriteAllText(path, "shot\tcamera_local_xyz\ttarget_local_xyz\tcamera_local_rotation_xyzw\tcamera_altitude_over_town_m\tfov\tscreen\tsun_height\tsun_dir_local_xyz\ttown\n");
		}
		File.AppendAllText(path, $"{label}-{spot}\t{Exact(at)}\t{Exact(target)}\t{rotation.x:G9},{rotation.y:G9},{rotation.z:G9},{rotation.w:G9}\t{at.magnitude - TownLights.StreetLocal.magnitude:F2}\t{camera.fieldOfView:F2}\t{Screen.width}x{Screen.height}\t{LookSun.Height():F3}\t{Exact(sun)}\t{TownLights.Report}\n");
	}

	private static string Exact(Vector3 v)
	{
		return $"{v.x:G9},{v.y:G9},{v.z:G9}";
	}

	private static bool Settled()
	{
		Layout.LayoutEdges e = FindFirstObjectByType<Layout.LayoutEdges>();
		Layout.LayoutRivers r = FindFirstObjectByType<Layout.LayoutRivers>();
		Layout.LayoutCellGround g = FindFirstObjectByType<Layout.LayoutCellGround>();
		return (!g || g.Settled) && (!e || e.Settled) && (!r || r.Settled);
	}

	private void OnDestroy()
	{
		_draws.Dispose();
		_setPass.Dispose();
		_batches.Dispose();
		_triangles.Dispose();
	}
}

/// The sun's height at the town, -1 midnight .. 1 noon
public static class LookSun
{
	/// World direction from a point to the sun
	public static Vector3 Direction(Vector3 from)
	{
		foreach (CelestialBody b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (b.bodyType == CelestialBody.BodyType.Sun)
			{
				return (b.Position - from).normalized;
			}
		}
		return Vector3.zero;
	}

	public static float Height()
	{
		CelestialBody home = null, sun = null;
		foreach (CelestialBody b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (b.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = b;
			}
			else if (b.bodyName == "Humble Abode")
			{
				home = b;
			}
		}
		if (!home || !sun)
		{
			return 0;
		}
		Vector3 p = home.transform.TransformPoint(TownLights.FocusLocal);
		return Vector3.Dot((p - home.Position).normalized, (sun.Position - p).normalized);
	}
}
