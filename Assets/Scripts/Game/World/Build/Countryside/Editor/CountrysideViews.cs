using System.Collections.Generic;
using UnityEngine;

namespace World
{
	/// Review renders of the countryside from the CLI (play mode): Go puts the astronaut on a plan cell (so the sun's
	/// shadows and the sky follow) and fills round it; Shoot renders from a height over the cell looking along a
	/// heading. Headings are degrees from east, anticlockwise; pitch below the horizon is negative.
	public static class CountrysideViews
	{
		private static CelestialBody Body()
		{
			foreach (CelestialBody b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (b.bodyName == "Humble Abode")
				{
					return b;
				}
			}

			return null;
		}

		/// The ground under a plan point of a cell (metres from its site), in world space, with its up
		private static bool Ground(CelestialBody body, int cell, Vector2 offset, out Vector3 point, out Vector3 up, out Vector3 east, out Vector3 north)
		{
			CountrysideStreamer s = CountrysideStreamer.Instance;
			PlanCell c = s.Plan.cells[cell];
			CountrysideCell shape = new CountrysideCell(c, s.Plan.cells, s.Plan.radius);
			Vector3 local = shape.Dir(shape.Centroid + offset);
			up = body.transform.TransformDirection(local);
			east = body.transform.TransformDirection(shape.E);
			north = body.transform.TransformDirection(shape.N);
			Vector3 top = body.transform.TransformPoint(local * s.Plan.radius * 1.15f);
			return GroundUnder(body, new Ray(top, -up), s.Plan.radius * 0.4f, out point);
		}

		/// The nearest hit along a ray on anything the generator holds: the planet's tiles, and the fine patches of
		/// ground (a lake's, a river's, a site's) that stand in for them inside their holes
		private static bool GroundUnder(CelestialBody body, Ray ray, float reach, out Vector3 point)
		{
			Transform generator = body.GetComponentInChildren<CelestialBodyGenerator>().transform;
			RaycastHit[] hits = Physics.RaycastAll(ray, reach, ~0, QueryTriggerInteraction.Ignore);
			float best = float.MaxValue;
			point = Vector3.zero;
			foreach (RaycastHit hit in hits)
			{
				if (hit.distance < best && hit.collider.transform.IsChildOf(generator))
				{
					best = hit.distance;
					point = hit.point;
				}
			}

			return best < float.MaxValue;
		}

		/// Stand the astronaut on a cell (offset in plan metres from its centre) and fill round it
		public static string Go(int cell, float x = 0, float y = 0)
		{
			CelestialBody body = Body();
			if (!body || !CountrysideStreamer.Instance || !CountrysideStreamer.Instance.Ready)
			{
				return "not ready";
			}

			if (!Ground(body, cell, new Vector2(x, y), out Vector3 point, out Vector3 up, out Vector3 east, out Vector3 _))
			{
				return "no ground";
			}

			CountrysideStreamer.Focus = body.transform.InverseTransformPoint(point);
			PlayerController player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
			IRotatingFrame frame = RotatingFrame.Of(body);
			Vector3 at = point + up * 1.2f;
			Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(east, up), up);
			player.transform.SetPositionAndRotation(at, rotation);
			player.Rigidbody.position = at;
			player.Rigidbody.rotation = rotation;
			player.SetVelocity(frame != null ? frame.VelocityAt(at) : body.VelocityAt(at));
			Physics.SyncTransforms();
			PlanCell c = CountrysideStreamer.Instance.Plan.cells[cell];
			return $"on cell {cell} ({CountrysideStreamer.Instance.Plan.useNames[c.use]}, {CountrysideStreamer.Instance.Plan.provinces[c.province].name})";
		}

		/// A render from height metres over the ground at a cell's point, looking along a heading and pitch
		public static string Shoot(int cell, string path, float x, float y, float height, float heading, float pitch, float fov = 60)
		{
			CelestialBody body = Body();
			if (!body || !Ground(body, cell, new Vector2(x, y), out Vector3 point, out Vector3 up, out Vector3 east, out Vector3 north))
			{
				return "no ground";
			}

			float h = heading * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad;
			Vector3 flat = (east * Mathf.Cos(h) + north * Mathf.Sin(h)).normalized;
			Vector3 look = (flat * Mathf.Cos(p) + up * Mathf.Sin(p)).normalized;
			return SceneCapture.CaptureFrom(point + up * height, Quaternion.LookRotation(look, up), path, fov);
		}

		/// The sun's height over a cell: the sine of its elevation (above 0.35 is good daylight)
		public static float Sun(int cell)
		{
			CelestialBody body = Body();
			CelestialBody sun = null;
			foreach (CelestialBody b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (b.bodyType == CelestialBody.BodyType.Sun)
				{
					sun = b;
				}
			}

			if (!body || !sun || !Ground(body, cell, Vector2.zero, out Vector3 point, out Vector3 up, out Vector3 _, out Vector3 _))
			{
				return -2;
			}

			return Vector3.Dot(up, (sun.transform.position - point).normalized);
		}

		/// Of a list of cells (comma separated), the one in the best daylight, and its sun
		public static string Sunniest(string cells)
		{
			int best = -1;
			float height = -3;
			foreach (string c in cells.Split(','))
			{
				int id = int.Parse(c.Trim());
				float h = Sun(id);
				if (h > height)
				{
					height = h;
					best = id;
				}
			}

			return $"{best} {height:F2}";
		}

		/// A render from height metres over a cell's centre, pulled back from another cell, looking down at that one
		public static string ShootToward(int cell, int target, string path, float height, float fov = 60)
		{
			CelestialBody body = Body();
			if (!body || !Ground(body, cell, Vector2.zero, out Vector3 from, out Vector3 up, out Vector3 _, out Vector3 _))
			{
				return "no ground";
			}

			// A lake's or a site's own ground is a patch in a hole of the planet's collider: aim at its plan height
			PlanCell t = CountrysideStreamer.Instance.Plan.cells[target];
			Vector3 to = body.transform.TransformPoint(new Vector3(t.x, t.y, t.z).normalized * (CountrysideStreamer.Instance.Plan.radius + t.height));

			Vector3 eye = from + up * height;
			return SceneCapture.CaptureFrom(eye, Quaternion.LookRotation((to - eye).normalized, up), path, fov);
		}

		/// Fill everything again with Kerr's seeding on or off (before and after renders)
		public static string Kerr(bool on)
		{
			CountrysideRecipes.KerrWoods = on;
			CountrysideStreamer.Instance.RefillAll();
			return "Kerr's seeding " + (on ? "on" : "off");
		}

		private static System.Func<Vector3, float, bool> _rail;

		/// Fill everything again with the water switches set (before and after renders)
		public static string Switch(bool water)
		{
			// The railway's corridor goes with them (the keep-clear mask as a whole)
			if (!water)
			{
				_rail = CountrysideCell.Rail ?? _rail;
				CountrysideCell.Rail = null;
			}
			else
			{
				CountrysideCell.Rail ??= _rail;
			}

			CountrysideStreamer.KeepOffWater = water;
			CountrysideStreamer.GroundOnPatches = water;
			CountrysideStreamer.Instance.RefillAll();
			return "water rules " + (water ? "on" : "off");
		}

		/// The instances standing highest over the planet's own ground (a raycast against its collider, or anything the
		/// generator holds): the piece, the height over each, and what the ray met
		public static string Floaters(float over = 6, int max = 12)
		{
			CelestialBody body = Body();
			List<(float h, string what)> found = new List<(float h, string what)>();
			int checkedCount = 0;
			Vector3 eye = Camera.main ? Camera.main.transform.position : Vector3.zero;
			foreach (CountrysideCell cell in CountrysideStreamer.Instance.Live)
			{
				foreach ((CountrysidePiece piece, List<Matrix4x4> matrices) in cell.Groups)
				{
					int stride = piece.Tier is CountrysideTier.Building or CountrysideTier.Boundary ? 1 : 5;
					for (int k = 0; k < matrices.Count; k += stride)
					{
						Vector3 local = matrices[k].GetColumn(3);
						Vector3 world = body.transform.TransformPoint(local);
						Vector3 up = body.transform.TransformDirection(local.normalized);
						checkedCount++;
						if (!GroundUnder(body, new Ray(world + up * 600, -up), 1500, out Vector3 ground))
						{
							continue;
						}

						float h = Vector3.Dot(world - ground, up);
						if (h < over)
						{
							continue;
						}

						found.Add((h, $"{piece.Key} ({piece.Tier}) in {CountrysideStreamer.Instance.Plan.useNames[cell.Plan.use]} cell {cell.Plan.id}: {h:F1} m up, {(world - eye).magnitude:F0} m off"));
					}
				}
			}

			found.Sort((a, b) => b.h.CompareTo(a.h));
			List<string> lines = new List<string>();
			for (int i = 0; i < Mathf.Min(max, found.Count); i++)
			{
				lines.Add(found[i].what);
			}

			return $"{found.Count} of {checkedCount} sampled over {over} m: " + string.Join(" | ", lines);
		}

		/// A render of the worst floater from a little way off (before and after the ground fixes)
		public static string FloaterView(string path, float over = 4)
		{
			CelestialBody body = Body();
			float worst = over;
			Vector3 at = Vector3.zero;
			foreach (CountrysideCell cell in CountrysideStreamer.Instance.Live)
			{
				foreach ((CountrysidePiece _, List<Matrix4x4> matrices) in cell.Groups)
				{
					for (int k = 0; k < matrices.Count; k += 3)
					{
						Vector3 world = body.transform.TransformPoint(matrices[k].GetColumn(3));
						Vector3 up = (world - body.transform.position).normalized;
						if (GroundUnder(body, new Ray(world + up * 600, -up), 1500, out Vector3 ground) && Vector3.Dot(world - ground, up) > worst)
						{
							worst = Vector3.Dot(world - ground, up);
							at = world;
						}
					}
				}
			}

			if (at == Vector3.zero)
			{
				return "nothing over " + over + " m";
			}

			Vector3 u = (at - body.transform.position).normalized;
			Vector3 side = Vector3.Cross(u, body.transform.up).normalized;
			Vector3 eye = at + side * 70 + u * 15;
			return $"worst {worst:F1} m: " + SceneCapture.CaptureFrom(eye, Quaternion.LookRotation((at - eye).normalized, u), path, 60);
		}

		public static string Status() => CountrysideStreamer.Instance ? CountrysideStreamer.Instance.Report() : "no countryside";
	}
}
