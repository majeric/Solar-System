using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

/// Proves a standalone build shows the world, without anyone at the keyboard: run the player with
/// -probe "site,site" -probe-out folder (tools/build-check.py does). From the menu it starts a game, goes to each test
/// site, waits for the streaming, then logs what stands on the planet and saves a picture along the level and one
/// looking at the sun, and quits. Off unless asked for. BuildProbe.Run does the same from a play session in the editor,
/// for the same numbers and pictures to compare.
[DefaultExecutionOrder(32000)]
public class BuildProbe : MonoBehaviour
{
	private const float SettleSeconds = 45;

	private string[] _sites;
	private string _folder;
	private Vector3? _looking;
	private Vector3 _lookUp = Vector3.up;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		string[] args = System.Environment.GetCommandLineArgs();
		int at = System.Array.IndexOf(args, "-probe");
		if (at < 0 || at + 1 >= args.Length)
		{
			return;
		}

		int folder = System.Array.IndexOf(args, "-probe-out");
		Run(args[at + 1], folder >= 0 && folder + 1 < args.Length ? args[folder + 1] : Application.persistentDataPath);
	}

	public static void Run(string sites, string folder)
	{
		GameObject go = new GameObject("Build Probe");
		DontDestroyOnLoad(go);
		BuildProbe probe = go.AddComponent<BuildProbe>();
		probe._sites = sites.Split(',');
		probe._folder = folder;
		Directory.CreateDirectory(folder);
	}

	private void LateUpdate()
	{
		Camera cam = Camera.main;
		if (_looking.HasValue && cam)
		{
			cam.transform.rotation = Quaternion.LookRotation(_looking.Value, _lookUp);
		}
	}

	private IEnumerator Start()
	{
		if (!Ship.Main)
		{
			while (!Frontend.Instance)
			{
				yield return null;
			}

			yield return new WaitForSecondsRealtime(3);
			typeof(Frontend).GetMethod("LoadGame", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(Frontend.Instance, new object[] { Frontend.GameScene, Frontend.GameScenePath });
		}

		while (!Ship.Main || !GameWorld.CurrentOrScene.Player)
		{
			yield return null;
		}

		float until = Time.realtimeSinceStartup + 180;
		while ((!SpaceElevator.Instance || !SpaceElevator.Instance.Built) && Time.realtimeSinceStartup < until)
		{
			yield return null;
		}

		yield return new WaitForSecondsRealtime(10);
		yield return Picture("start");
		Debug.Log("Probe: ship parts: " + string.Join(", ", Ship.Main.GetComponentsInChildren<Renderer>().Select(r => r.name).OrderBy(n => n)));
		foreach (string site in _sites)
		{
			bool placed = TestSites.Place(site);
			Debug.Log($"Probe: {site} placed {placed} {TestSites.Report}");
			yield return new WaitForSecondsRealtime(SettleSeconds);
			Debug.Log($"Probe: {site}: {Census()}");
			yield return Picture(site);
			yield return Views(site);
		}

		Debug.Log("Probe: done");
		if (!Application.isEditor)
		{
			Application.Quit();
		}
	}

	/// Renderers under each child of each root, largest first
	private static string Census()
	{
		Dictionary<string, int> counts = new Dictionary<string, int>();
		foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
		{
			Transform t = r.transform;
			while (t.parent && t.parent.parent)
			{
				t = t.parent;
			}

			string name = t.parent ? t.parent.name + "/" + t.name : t.name;
			counts.TryGetValue(name, out int n);
			counts[name] = n + 1;
		}

		StringBuilder sb = new StringBuilder();
		foreach (KeyValuePair<string, int> pair in counts.OrderByDescending(p => p.Value).Take(25))
		{
			sb.Append(pair.Key).Append('=').Append(pair.Value).Append(' ');
		}

		return sb.ToString();
	}

	private IEnumerator Picture(string name)
	{
		yield return new WaitForEndOfFrame();
		ScreenCapture.CaptureScreenshot(Path.Combine(_folder, name + ".png"));
		yield return new WaitForSecondsRealtime(1);
	}

	/// A picture towards the sun, then level with the ground away from it and to its side
	private IEnumerator Views(string site)
	{
		CelestialBody sun = GameWorld.Current.Bodies.FirstOrDefault(b => b.bodyType == CelestialBody.BodyType.Sun);
		Camera cam = Camera.main;
		if (!sun || !cam)
		{
			yield break;
		}

		MeshFilter sphere = sun.GetComponentInChildren<MeshFilter>();
		Debug.Log($"Probe: sun mesh {(sphere && sphere.sharedMesh ? sphere.sharedMesh.vertexCount : 0)} vertices");
		CelestialBody home = GameWorld.Current.Bodies.OrderBy(b => (b.Position - cam.transform.position).magnitude - b.radius).First();
		Vector3 up = (cam.transform.position - home.Position).normalized;
		Vector3 toSun = (sun.Position - cam.transform.position).normalized;
		Vector3 flat = Vector3.ProjectOnPlane(toSun, up).normalized;
		_lookUp = up;
		_looking = toSun;
		yield return new WaitForSecondsRealtime(0.5f);
		yield return Picture(site + " sun");
		_looking = -flat - up * 0.15f;
		yield return new WaitForSecondsRealtime(0.5f);
		yield return Picture(site + " away");
		_looking = Vector3.Cross(up, flat) - up * 0.15f;
		yield return new WaitForSecondsRealtime(0.5f);
		yield return Picture(site + " side");
		_looking = null;
	}
}
