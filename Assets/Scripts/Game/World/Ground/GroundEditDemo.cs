using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace World
{
	/// A test hook for the ground edits on Humble Abode (play mode): one of each beside the space elevator, in the
	/// elevator site's map (x metres east, y metres north of its centre), chosen by hand from the ground there: a
	/// levelled plot south-west of the base, a river down the valley to the north-east to the sea, a terraced hillside
	/// to the east, and a rail bed graded across the rise to the south-east with a cutting through it. Each gets fine
	/// ground over it (GroundPatch). From an eval: World.GroundEditDemo.Build(), Clear(), View(...).
	public static class GroundEditDemo
	{
		public const string SiteName = "Space Elevator";

		/// The demo's edits, by name, and their fine ground
		public static GroundEdits Edits { get; private set; }
		public static readonly List<GroundPatch> Patches = new();
		public static string Report { get; private set; } = "Not built";

		private static CelestialBody _body;
		private static CelestialBodyGenerator _generator;
		private static Vector3 _centre, _east;

		/// The demo's plot, the river's line, the terraces' and the rail's (map metres)
		public static readonly Vector2 PlotCentre = new(-150, -280);
		public static readonly Vector2[] RiverLine = { new(-160, 440), new(-60, 560), new(10, 650), new(110, 710), new(200, 745), new(340, 805) };
		public static readonly Vector2 TerraceCentre = new(800, 110);
		public static readonly Vector2[] RailLine = { new(200, -460), new(520, -455), new(900, -440) };

		/// Make the edits, apply them to the planet and build their fine ground; a report with the costs
		public static string Build()
		{
			Clear();
			if (!Find())
			{
				return Report;
			}
			CelestialBodyShape shape = _generator.body.shape;
			Stopwatch timer = Stopwatch.StartNew();
			float[] Ground(Vector2[] map)
			{
				Vector3[] directions = new Vector3[map.Length];
				for (int i = 0; i < map.Length; i++)
				{
					directions[i] = Direction(map[i]);
				}
				return GroundEdits.Sample(shape, _body.radius, directions);
			}

			GroundEdits set = new GroundEdits();
			// A plot 44 by 30 m, turned a little off the map, at the mean of the ground under it
			List<Vector2> plot = Rectangle(PlotCentre, new Vector2(22, 15), 20);
			float plotLevel = Mean(Ground(plot.ToArray()));
			set.edits.Add(GroundEdits.Level("Levelled Plot", _centre, _east, plot, plotLevel, 12));
			// The river: 3 m wide at its source widening to 7 m, 2.5 m under its banks, falling at least 1 in 200
			set.edits.Add(GroundEdits.Channel("River Channel", _centre, _east, RiverLine, new Vector2(3, 7), 2.5f, 10, 0.005f, Ground));
			// Terraces of 3 m steps on the hillside, their risers a third of each band
			List<Vector2> terraces = Rectangle(TerraceCentre, new Vector2(80, 60), -10);
			float terraceBase = Mathf.Floor(Mathf.Min(Ground(terraces.ToArray())));
			set.edits.Add(GroundEdits.Terraces("Terraced Slope", _centre, _east, terraces, terraceBase, 3, 0.35f, 10));
			// The rail bed: 4 m wide, held to 2%, its sides at 1 in 1.5, reaching up to 80 m out
			set.edits.Add(GroundEdits.Grade("Rail Bed", _centre, _east, RailLine, 4, 1 / 1.5f, 0.02f, 120, 80, Ground));
			long planMs = timer.ElapsedMilliseconds;

			Edits = set;
			GroundEdits.Install(shape, _body.radius, set);
			long installMs = timer.ElapsedMilliseconds - planMs;

			List<TerrainHoles.Hole> holes = new List<TerrainHoles.Hole>();
			List<string> reports = new List<string>();
			foreach (GroundEdit edit in set.edits)
			{
				GroundPatch patch = new GroundPatch(edit);
				if (!patch.Build(_body, _generator, false))
				{
					reports.Add(patch.Report);
					continue;
				}
				Patches.Add(patch);
				holes.Add(patch.Hole);
				reports.Add(patch.Report);
			}
			TerrainHoles.AddRange(_body, holes);
			long patchMs = timer.ElapsedMilliseconds - planMs - installMs;
			Report = $"ground edits: plan {planMs} ms, install {installMs} ms, fine ground {patchMs} ms ({Patches.Count} patches); plot level {plotLevel:F1} m, " +
			         $"terrace base {terraceBase:F0} m\n" + string.Join("\n", reports);
			UnityEngine.Debug.Log(Report);
			return Report;
		}

		/// Take the edits and their fine ground away (the planet's own meshes keep whatever they were made with)
		public static string Clear()
		{
			if (_body && Patches.Count > 0)
			{
				List<TerrainHoles.Hole> holes = new List<TerrainHoles.Hole>();
				foreach (GroundPatch patch in Patches)
				{
					if (patch.Hole != null)
					{
						holes.Add(patch.Hole);
					}
					patch.Remove(false);
				}
				TerrainHoles.RemoveRange(_body, holes);
			}
			Patches.Clear();
			if (_generator && _generator.body)
			{
				GroundEdits.Uninstall(_generator.body.shape);
			}
			Edits = null;
			return "cleared";
		}

		/// A camera for a review render of the named spot ("plot", "river", "terraces", "rail"): from eye level (1.7 m
		/// up, looking across it) or from above; world space, worked out now (the planet turns)
		public static bool View(string spot, bool above, out Vector3 position, out Quaternion rotation)
		{
			position = Vector3.zero;
			rotation = Quaternion.identity;
			if (!Find())
			{
				return false;
			}
			Vector2 focus, eye;
			float aboveHeight;
			switch (spot)
			{
				case "plot":
					focus = PlotCentre;
					eye = PlotCentre + new Vector2(-45, -40);
					aboveHeight = 70;
					break;
				case "river":
					focus = new Vector2(80, 690);
					eye = new Vector2(30, 600);
					aboveHeight = 160;
					break;
				case "terraces":
					focus = TerraceCentre;
					eye = TerraceCentre + new Vector2(-150, -40);
					aboveHeight = 110;
					break;
				case "rail":
					focus = new Vector2(600, -452);
					eye = new Vector2(420, -462);
					aboveHeight = 140;
					break;
				default:
					return false;
			}

			float[] h = GroundEdits.Sample(_generator.body.shape, _body.radius, new[] { Direction(focus), Direction(eye) });
			Vector3 focusPoint = Local(focus, h[0] + (above ? 0 : 2));
			Vector3 eyePoint = above ? Local(eye + (eye - focus) * 0.4f, Mathf.Max(h[0], h[1]) + aboveHeight) : Local(eye, h[1] + 1.7f);
			Vector3 worldFocus = _body.transform.TransformPoint(focusPoint);
			position = _body.transform.TransformPoint(eyePoint);
			Vector3 up = (position - _body.transform.position).normalized;
			rotation = Quaternion.LookRotation(worldFocus - position, up);
			return true;
		}

		/// A spot on the levelled plot for TestSites ("ground-edits-plot"): world point, up and a forward along it
		public static bool PlotSpot(CelestialBody body, out Vector3 point, out Vector3 up, out Vector3 forward)
		{
			point = up = forward = Vector3.zero;
			if (Edits == null || !Find())
			{
				return false;
			}
			Vector3 direction = Direction(PlotCentre);
			Vector3 worldUp = PlanetPose.DirectionToPhysics(_body, direction).normalized;
			Vector3 from = PlanetPose.ToPhysics(_body, direction * (_body.radius + 1000));
			if (!Physics.Raycast(from, -worldUp, out RaycastHit hit, 1500, ~0, QueryTriggerInteraction.Ignore))
			{
				return false;
			}
			point = hit.point;
			up = worldUp;
			forward = Vector3.ProjectOnPlane(PlanetPose.DirectionToPhysics(_body, _east), up).normalized;
			return true;
		}

		private static bool Find()
		{
			if (_body && _generator)
			{
				return true;
			}
			foreach (CelestialBody body in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName == "Humble Abode")
				{
					_body = body;
				}
			}
			_generator = _body ? _body.GetComponentInChildren<CelestialBodyGenerator>() : null;
			PlanetSites sites = _generator && _generator.body && _generator.body.shape ? _generator.body.shape.sites : null;
			if (!_generator || !_generator.NearMesh || !sites || !sites.TryGet(SiteName, out PlanetSite site))
			{
				Report = "Humble Abode, its meshes or the elevator's site aren't there (play mode only)";
				_body = null;
				return false;
			}
			_centre = site.direction.normalized;
			_east = Vector3.Cross(Vector3.up, _centre).normalized;
			return true;
		}

		private static Vector3 Direction(Vector2 map)
		{
			Vector3 north = Vector3.Cross(_centre, _east);
			return (_centre + _east * (map.x / _body.radius) + north * (map.y / _body.radius)).normalized;
		}

		/// A point in the planet's own space: map point, height above the radius
		private static Vector3 Local(Vector2 map, float height) => Direction(map) * (_body.radius + height);

		/// A rectangle's corners about a centre, turned by degrees
		private static List<Vector2> Rectangle(Vector2 centre, Vector2 half, float degrees)
		{
			float a = degrees * Mathf.Deg2Rad;
			Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
			Vector2 v = new Vector2(-u.y, u.x);
			return new List<Vector2>
			{
				centre - u * half.x - v * half.y,
				centre + u * half.x - v * half.y,
				centre + u * half.x + v * half.y,
				centre - u * half.x + v * half.y,
			};
		}

		private static float Mean(float[] values)
		{
			float sum = 0;
			foreach (float v in values)
			{
				sum += v;
			}
			return values.Length > 0 ? sum / values.Length : 0;
		}
	}
}
