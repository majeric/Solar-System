using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace World
{
	/// The shared world check every agent passes before calling world work done (Majeric, 2026-10-25: "Part of problem
	/// solving is stopping and visiting where those slices meet"). Each layer (plan, ground, countryside, settlements,
	/// rail, water, sites) passes its own checks while the seams between them break, so this visits the standard places
	/// where they meet (TestSites.WorldPlaces) and checks every layer there at once: floaters and sunk pieces, things
	/// standing in water, cliffs cut by ground edits, the railway's clearance, then (unless quick) a fly-through for
	/// anything streamed in twice and the frame time at two views, and daylight views of each place on one contact sheet.
	/// Play mode: Heliopause > World > World Check, or from an eval World.WorldCheck.Run() and poll Status; the report is
	/// Temp/world-check.txt, the views and the sheet are in Temp/world-check/.
	public static partial class WorldCheck
	{
		/// A piece's base this far over or under the ground under it floats or is sunk (m)
		public const float Over = 0.5f;

		/// How far round each place's subject is checked (m)
		public const float Around = 400;

		/// Ground steeper than this, falling at least CliffDrop across a triangle, is a cliff (degrees, m): soil stands
		/// at about 1:1 at the steepest, cuttings and banks are cut at 1:1.5 to 1:2
		public const float CliffDegrees = 45, CliffDrop = 0.5f;

		/// The frame's budgets: average and worst frame (ms) and what is drawn (performance-budgets)
		public const float AverageMs = 20, WorstMs = 60, DrawCalls = 1500, Triangles = 3e6f;

		public const string ReportPath = "Temp/world-check.txt", Folder = "Temp/world-check";

		/// What the run is doing now ("idle" when done)
		public static string Status { get; private set; } = "idle";

		/// The last run's one-line result
		public static string Summary { get; private set; } = "not run";

		public static bool Running => Stack.Count > 0;

		private sealed class Check
		{
			public string Name;
			public int Failures, Of;
			public bool Skipped;
			public string Note = "";
			public readonly List<(float Score, string What)> Worst = new();
			public readonly HashSet<string> Seen = new();

			public bool Pass => !Skipped && Failures == 0;

			public void Fail(string key, float score, string what)
			{
				if (Seen.Add(key))
				{
					Failures++;
					Worst.Add((score, what));
				}
			}
		}

		private static readonly List<Check> Checks = new();
		private static readonly List<string> Places = new();
		private static readonly List<(string Path, string Label)> Views = new();
		private static readonly Dictionary<string, int> Sampled = new(), Floating = new(), Sunk = new();
		private static CelestialBody _body, _sun;
		private static CelestialBodyGenerator _generator;
		private static float _radius, _sea;
		private static bool _quick;
		private static float _began;

		private static Check Get(string name)
		{
			Check c = Checks.FirstOrDefault(x => x.Name == name);
			if (c == null)
			{
				c = new Check { Name = name };
				Checks.Add(c);
			}

			return c;
		}

		[MenuItem("Heliopause/World/World Check")]
		private static void Menu()
		{
			Debug.Log("World check: " + Run());
		}

		[MenuItem("Heliopause/World/World Check (Quick)")]
		private static void MenuQuick()
		{
			Debug.Log("World check: " + Run(true));
		}

		/// Start the check (play mode, the world streamed in). Quick skips the fly-through and the frame timing. It runs
		/// over a few minutes: poll Status until "idle", then read Summary or Temp/world-check.txt
		public static string Run(bool quick = false)
		{
			if (!Application.isPlaying)
			{
				return "enter play mode first";
			}

			if (Running)
			{
				return "already running: " + Status;
			}

			if (!WorldStreamer.Instance || !WorldStreamer.Instance.Ready || !CountrysideStreamer.Instance || !CountrysideStreamer.Instance.Ready ||
			    !RailNetwork.Instance || !RailNetwork.Instance.Ready)
			{
				return "the world isn't ready yet (the plan, the countryside and the railways): try again in a few seconds";
			}

			_quick = quick;
			Start(Job());
			return $"started ({(quick ? "quick" : "full")}): poll World.WorldCheck.Status until idle; the result in World.WorldCheck.Summary and {ReportPath}";
		}

		// ---- the job, one step per editor tick

		private static readonly Stack<IEnumerator> Stack = new();

		private static void Start(IEnumerator job)
		{
			Stack.Clear();
			Stack.Push(job);
			EditorApplication.update -= Tick;
			EditorApplication.update += Tick;
		}

		private static void Tick()
		{
			if (!Application.isPlaying)
			{
				Stack.Clear();
				Finish("stopped: play mode ended");
				return;
			}

			try
			{
				while (Stack.Count > 0)
				{
					IEnumerator top = Stack.Peek();
					if (!top.MoveNext())
					{
						Stack.Pop();
						continue;
					}

					if (top.Current is IEnumerator inner)
					{
						Stack.Push(inner);
						continue;
					}

					return;
				}
			}
			catch (System.Exception e)
			{
				Stack.Clear();
				Debug.LogException(e);
				Write("error: " + e.Message);
				Finish("error: " + e.Message);
				return;
			}

			EditorApplication.update -= Tick;
		}

		private static void Finish(string summary)
		{
			EditorApplication.update -= Tick;
			Summary = summary;
			Status = "idle";
		}

		private static IEnumerator Wait(float seconds)
		{
			float end = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < end)
			{
				yield return null;
			}
		}

		private static IEnumerator Job()
		{
			_began = Time.realtimeSinceStartup;
			Checks.Clear();
			Places.Clear();
			Views.Clear();
			Sampled.Clear();
			Floating.Clear();
			Sunk.Clear();
			Visited.Clear();
			Candidates = 0;
			_body = Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
			_sun = Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyType == CelestialBody.BodyType.Sun);
			_generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
			_radius = _body.radius;
			_sea = _generator.GetOceanRadius();
			Directory.CreateDirectory(Folder);
			foreach (string old in Directory.GetFiles(Folder, "*.png"))
			{
				File.Delete(old);
			}

			foreach (string name in new[] { "Floaters", "Sunk", "Standing in water", "Cliffs", "Railway clearance", "Streaming", "Frame", "Views" })
			{
				Get(name);
			}

			CountrysideStreamer.Focus = null;

			// The whole railway against the ground and every level of the drawn terrain, once
			Status = "railway clearance over the whole network";
			yield return null;
			Stopwatch watch = Stopwatch.StartNew();
			ClearanceWhole();
			Get("Railway clearance").Note = $"whole network swept in {watch.ElapsedMilliseconds} ms";

			foreach (string site in TestSites.WorldPlaces)
			{
				yield return Visit(site);
			}

			Get("Railway clearance").Note += $"; {Candidates} renderers inside the gauge by their bounds alone (candidates, not failed)";
			if (_quick)
			{
				Get("Streaming").Skipped = true;
				Get("Frame").Skipped = true;
			}
			else
			{
				yield return FlyThrough();
				yield return Frames();
			}

			Status = "the contact sheet";
			yield return null;
			string sheet = Sheet();
			string summary = Write(sheet);
			Debug.Log(summary);
			Finish(summary);
		}

		// ---- the places

		private static IEnumerator Visit(string site)
		{
			Status = "going to " + site;
			if (!TestSites.WorldPlace(site, out Vector3 spot, out Vector3 target, out string label))
			{
				Places.Add($"{site}: not in the plan, skipped");
				yield break;
			}

			bool placed = false;
			for (int tries = 0; tries < 10 && !placed; tries++)
			{
				placed = TestSites.Place(site, false, true);
				if (!placed)
				{
					yield return Wait(1);
				}
			}

			if (!placed)
			{
				Places.Add($"{site} ({label}): couldn't stand there: {TestSites.Report}");
				yield break;
			}

			CountrysideStreamer.Focus = null;
			Status = "waiting for " + site + " to stream in";
			float settleBegan = Time.realtimeSinceStartup;
			yield return Settle(5, 25);
			float settled = Time.realtimeSinceStartup - settleBegan;

			Status = "checking " + site;
			string place = label;
			Stopwatch watch = Stopwatch.StartNew();
			List<GameObject> probes = WaterProbes(out HashSet<Collider> water);
			try
			{
				CountrysideAt(place, target, water);
				SettlementsAt(place, target, water);
				SitesAt(place, target, water);
				RailAt(place, target);
				CliffsAt(place, target);
				ClearanceAt(place, target);
			}
			finally
			{
				foreach (GameObject probe in probes)
				{
					Object.DestroyImmediate(probe);
				}
			}

			long checkMs = watch.ElapsedMilliseconds;
			yield return null;

			// The views, in the same frame as the positions they're computed from
			float sun = SunAt(spot);
			string eye = Shoot(site, "eye", spot, target, false);
			string air = Shoot(site, "above", spot, target, true);
			Check views = Get("Views");
			views.Of += 2;
			foreach (string shot in new[] { eye, air })
			{
				if (!shot.StartsWith("Saved"))
				{
					views.Fail(site + shot, 0, $"{place}: {shot}");
				}
			}

			if (sun < 0.2f)
			{
				views.Fail(site + " dark", sun, $"{place}: the sun is {sun:F2} high (not daylight: run `python tools/unity.py wait-sun 0.35 0.6` first)");
			}

			Places.Add($"{site}: {place}, settled in {settled:F0} s, checked in {checkMs} ms, sun {sun:F2}");
		}

		/// Wait until nothing streamed has changed for a few seconds and every settlement and site asked for is built
		private static IEnumerator Settle(float least, float most)
		{
			float start = Time.realtimeSinceStartup, quiet = start;
			string last = "";
			while (true)
			{
				string now = Signature();
				float t = Time.realtimeSinceStartup;
				if (now != last)
				{
					last = now;
					quiet = t;
				}

				bool building = WorldStreamer.Instance.Live.Values.Any(s => s && !s.Built && !s.Failed) ||
				                AncientSiteStreamer.Instance && AncientSiteStreamer.Instance.Live.Values.Any(s => !s.Built && !s.Failed);
				if (t - start >= least && !building && t - quiet >= 3 || t - start >= most)
				{
					yield break;
				}

				yield return null;
			}
		}

		private static string Signature()
		{
			CountrysideStreamer c = CountrysideStreamer.Instance;
			return $"{LiveKeys().Count()} {c.LiveCells} {c.CellsFilled}";
		}

		private static float SunAt(Vector3 direction)
		{
			if (!_sun)
			{
				return -2;
			}

			Vector3 up = _body.transform.TransformDirection(direction).normalized;
			Vector3 at = _body.transform.TransformPoint(direction * _radius);
			return Vector3.Dot(up, (_sun.transform.position - at).normalized);
		}

		/// A daylight view of a place: at eye level from its spot looking at its subject, or from 110 m up and further
		/// back looking down at it
		private static string Shoot(string site, string kind, Vector3 spot, Vector3 target, bool above)
		{
			Vector3 from = Drawn(spot, out Vector3 up), to = Drawn(target, out Vector3 _);
			Vector3 away = Vector3.ProjectOnPlane(from - to, up).normalized;
			Vector3 eye = above ? from + away * 60 + up * 110 : from + up * 1.7f;
			Vector3 look = above ? to : to + up * 2f;
			string path = $"{Folder}/{site}-{kind}.png";
			string result = SceneCapture.CaptureFrom(eye, Quaternion.LookRotation((look - eye).normalized, up), Path.GetFullPath(path), 70);
			if (result.StartsWith("Saved"))
			{
				Views.Add((Path.GetFullPath(path), $"{site.Substring(6)} {kind}"));
			}

			return result;
		}

		/// The ground at a direction as drawn (the transform's pose: renders follow it), and its up
		private static Vector3 Drawn(Vector3 direction, out Vector3 up)
		{
			float ground = GroundRadius(direction, out float g) ? g : _radius;
			up = _body.transform.TransformDirection(direction).normalized;
			return _body.transform.TransformPoint(direction.normalized * ground);
		}

		// ---- the report

		private static string Write(string sheet)
		{
			StringBuilder text = new StringBuilder();
			float took = Time.realtimeSinceStartup - _began;
			int passed = Checks.Count(c => c.Pass), run = Checks.Count(c => !c.Skipped);
			string line = $"World check ({(_quick ? "quick" : "full")}, {took:F0} s): {passed} of {run} checks pass; " +
			              string.Join(", ", Checks.Where(c => !c.Skipped).Select(c => $"{c.Name.ToLowerInvariant()} {(c.Pass ? "pass" : "FAIL " + c.Failures)}"));
			text.AppendLine(line);
			text.AppendLine($"{System.DateTime.Now:yyyy-MM-dd HH:mm}; places checked within {Around} m of each subject; floaters and sunk over {Over} m; cliffs over " +
			                $"{CliffDegrees} degrees falling {CliffDrop} m or more");
			text.AppendLine();
			text.AppendLine("Places:");
			foreach (string p in Places)
			{
				text.AppendLine("  " + p);
			}

			text.AppendLine();
			text.AppendLine("By layer (sampled, floating, sunk): " +
			                string.Join("; ", Sampled.Keys.Select(k => $"{k} {Sampled[k]}, {Floating.GetValueOrDefault(k)}, {Sunk.GetValueOrDefault(k)}")));
			foreach (Check c in Checks)
			{
				text.AppendLine();
				string verdict = c.Skipped ? "SKIPPED" : c.Pass ? "PASS" : "FAIL";
				text.AppendLine($"{verdict}  {c.Name}: {c.Failures} failing" + (c.Of > 0 ? $" of {c.Of}" : "") + (c.Note != "" ? $"; {c.Note}" : ""));
				foreach ((float _, string what) in c.Worst.OrderByDescending(w => Mathf.Abs(w.Score)).Take(12))
				{
					text.AppendLine("    " + what);
				}

				if (c.Worst.Count > 12)
				{
					text.AppendLine($"    ... and {c.Worst.Count - 12} more");
				}
			}

			text.AppendLine();
			text.AppendLine("Contact sheet: " + sheet);
			File.WriteAllText(ReportPath, text.ToString());
			return line + $" ({ReportPath})";
		}

		/// The views on one sheet, labelled (tools/unity.py sheet, with PIL)
		private static string Sheet()
		{
			if (Views.Count == 0)
			{
				return "no views";
			}

			string sheet = Path.GetFullPath($"{Folder}/sheet.png");
			StringBuilder args = new StringBuilder($"-3.13 tools/unity.py sheet \"{sheet}\"");
			foreach ((string path, string _) in Views)
			{
				args.Append($" \"{path}\"");
			}

			args.Append(" --columns 4 --labels");
			foreach ((string _, string label) in Views)
			{
				args.Append($" \"{label}\"");
			}

			try
			{
				ProcessStartInfo info = new ProcessStartInfo("py", args.ToString())
				{
					UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
					WorkingDirectory = Directory.GetCurrentDirectory(),
				};
				using Process process = Process.Start(info);
				if (process == null || !process.WaitForExit(30000))
				{
					return "the sheet didn't finish (py -3.13 tools/unity.py sheet)";
				}

				string error = process.StandardError.ReadToEnd();
				return process.ExitCode == 0 ? sheet : "the sheet failed: " + error.Trim();
			}
			catch (System.Exception e)
			{
				return "the sheet failed: " + e.Message;
			}
		}
	}
}
