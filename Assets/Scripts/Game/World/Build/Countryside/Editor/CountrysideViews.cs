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
			up = PlanetPose.DirectionToPhysics(body, local);
			east = PlanetPose.DirectionToPhysics(body, shape.E);
			north = PlanetPose.DirectionToPhysics(body, shape.N);
			Vector3 top = PlanetPose.ToPhysics(body, local * s.Plan.radius * 1.15f);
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

			CountrysideStreamer.Focus = PlanetPose.ToLocal(body, point);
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

		/// Fill everything again with cells holding their use or filled by it (before and after renders)
		public static string Contain(bool on)
		{
			CountrysideRecipes.Contain = on;
			CountrysideStreamer.Instance.RefillAll();
			return "cells " + (on ? "hold their use" : "filled");
		}

		/// A live cell's plots as "x y halfAlong halfAcross holding" in plan metres from its site, separated by ";"
		/// (to aim a render at a farm), or "not live"
		public static string Plots(int cell)
		{
			foreach (CountrysideCell c in CountrysideStreamer.Instance.Live)
			{
				if (c.Plan.id != cell)
				{
					continue;
				}

				System.Text.StringBuilder text = new System.Text.StringBuilder();
				foreach (CountrysideCell.Plot p in c.Plots)
				{
					text.Append($"{p.Centre.x:F0} {p.Centre.y:F0} {p.Half.x:F0} {p.Half.y:F0} {p.Holding};");
				}

				return text.Length > 0 ? text.ToString() : "none";
			}

			return "not live";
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

		/// The planet as physics has it (its rigidbody is interpolated: the transform can stand metres from its colliders)
		private static Matrix4x4 PhysicsPose(CelestialBody body)
		{
			Rigidbody rb = body.Rigidbody;
			return rb ? Matrix4x4.TRS(rb.position, rb.rotation, body.transform.lossyScale) : body.transform.localToWorldMatrix;
		}

		/// The instances whose seat stands highest over the ground as it is now (a raycast in the physics pose against
		/// anything the generator holds): how many stand over the height, and the worst. A seat is where a piece's foot
		/// was put (before its sink), so this counts what floats, not where a mesh's pivot is; and how many are sunk
		public static string Floaters(float over = 0.5f, int max = 8)
		{
			CelestialBody body = Body();
			Matrix4x4 toWorld = PhysicsPose(body), toLocal = toWorld.inverse;
			float radius = CountrysideStreamer.Instance.Plan.radius;
			List<(float h, string what)> found = new List<(float h, string what)>();
			int checkedCount = 0, high = 0, buried = 0;
			foreach (CountrysideCell cell in CountrysideStreamer.Instance.Live)
			{
				foreach ((CountrysidePiece piece, List<Vector4> seats) in cell.GroupSeats)
				{
					int stride = piece.Tier is CountrysideTier.Building or CountrysideTier.Boundary ? 1 : 5;
					for (int k = 0; k < seats.Count; k += stride)
					{
						Vector3 d = new Vector3(seats[k].x, seats[k].y, seats[k].z);
						Ray ray = new Ray(toWorld.MultiplyPoint3x4(d * (radius * 1.15f)), toWorld.MultiplyVector(-d).normalized);
						if (!GroundUnder(body, ray, radius * 0.4f, out Vector3 ground))
						{
							continue;
						}

						checkedCount++;
						float h = seats[k].w - toLocal.MultiplyPoint3x4(ground).magnitude;
						if (h < -over)
						{
							buried++;
						}

						if (h < over)
						{
							continue;
						}

						if (h > 2)
						{
							high++;
						}

						found.Add((h, $"{piece.Key} ({piece.Tier}) in {CountrysideStreamer.Instance.Plan.useNames[cell.Plan.use]} cell {cell.Plan.id}: {h:F1} m up"));
					}
				}
			}

			found.Sort((a, b) => b.h.CompareTo(a.h));
			List<string> lines = new List<string>();
			for (int i = 0; i < Mathf.Min(max, found.Count); i++)
			{
				lines.Add(found[i].what);
			}

			return $"{found.Count} of {checkedCount} sampled over {over} m ({high} over 2 m), {buried} sunk more than {over} m: " + string.Join(" | ", lines);
		}

		/// The cell events since the last ClearEvents: loads, drops, swaps and re-seats, how many cells loaded or
		/// dropped more than once, the whole log written to Temp/countryside-events.txt
		public static string Events()
		{
			CountrysideStreamer s = CountrysideStreamer.Instance;
			int again = 0, dropAgain = 0;
			foreach (int n in s.Loads.Values)
			{
				if (n > 1)
				{
					again++;
				}
			}

			foreach (int n in s.Drops.Values)
			{
				if (n > 1)
				{
					dropAgain++;
				}
			}

			System.IO.File.WriteAllLines("Temp/countryside-events.txt", s.EventLog);
			return $"{s.Loads.Count} cells loaded ({again} more than once), {s.Drops.Count} dropped ({dropAgain} more than once), {s.Swaps} swapped, " +
			       $"{s.Refilled} re-seats ({s.Reseated} pieces moved) in all; {s.EventLog.Count} events in Temp/countryside-events.txt";
		}

		private static UnityEditor.EditorApplication.CallbackFunction _fly;

		/// Whether the last Fly has finished
		public static bool Flown { get; private set; } = true;

		/// Fly the astronaut low over the countryside from a cell along a heading (degrees from east, anticlockwise)
		/// at a speed (m/s) and height over the ground (m) for some seconds, the camera with them, the events cleared
		/// first: then Events shows whether any cell loaded or dropped more than once
		public static string Fly(int cell, float heading, float speed, float seconds, float height = 40)
		{
			CelestialBody body = Body();
			if (!body || !Ground(body, cell, Vector2.zero, out Vector3 _, out Vector3 up, out Vector3 east, out Vector3 north))
			{
				return "no ground";
			}

			float h = heading * Mathf.Deg2Rad;
			Vector3 start = body.transform.InverseTransformDirection(up);
			Vector3 along = body.transform.InverseTransformDirection((east * Mathf.Cos(h) + north * Mathf.Sin(h)).normalized);
			Vector3 axis = Vector3.Cross(start, along).normalized;
			float radius = CountrysideStreamer.Instance.Plan.radius;
			PlayerController player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
			CountrysideStreamer.Focus = null;
			CountrysideStreamer.Instance.ClearEvents();
			float began = Time.unscaledTime;
			if (_fly != null)
			{
				UnityEditor.EditorApplication.update -= _fly;
			}

			Flown = false;
			_fly = () =>
			{
				float t = Time.unscaledTime - began;
				if (t > seconds || !Application.isPlaying || !player)
				{
					UnityEditor.EditorApplication.update -= _fly;
					_fly = null;
					Flown = true;
					return;
				}

				Vector3 local = Quaternion.AngleAxis(speed * t / radius * Mathf.Rad2Deg, axis) * start;
				Vector3 u = body.transform.TransformDirection(local);
				Vector3 top = body.transform.TransformPoint(local * radius * 1.15f);
				if (!GroundUnder(body, new Ray(top, -u), radius * 0.4f, out Vector3 ground))
				{
					return;
				}

				Vector3 at = ground + u * height;
				Vector3 forward = Vector3.ProjectOnPlane(body.transform.TransformDirection(Vector3.Cross(axis, local)), u).normalized;
				Quaternion rotation = Quaternion.LookRotation(forward, u);
				IRotatingFrame frame = RotatingFrame.Of(body);
				player.transform.SetPositionAndRotation(at, rotation);
				player.Rigidbody.position = at;
				player.Rigidbody.rotation = rotation;
				player.SetVelocity((frame != null ? frame.VelocityAt(at) : body.VelocityAt(at)) + forward * speed);
			};
			UnityEditor.EditorApplication.update += _fly;
			return $"flying from cell {cell} at {speed} m/s, {height} m up, for {seconds} s";
		}

		/// A render of the worst floater from a little way off (before and after the ground fixes)
		public static string FloaterView(string path, float over = 4)
		{
			CelestialBody body = Body();
			float worst = over;
			Vector3 at = Vector3.zero;
			foreach (CountrysideCell cell in CountrysideStreamer.Instance.Live)
			{
				foreach ((CountrysidePiece _, List<Vector4> seats) in cell.GroupSeats)
				{
					for (int k = 0; k < seats.Count; k += 3)
					{
						Vector3 d = new Vector3(seats[k].x, seats[k].y, seats[k].z);
						Matrix4x4 pose = PhysicsPose(body);
						Vector3 world = pose.MultiplyPoint3x4(d * seats[k].w);
						Vector3 up = pose.MultiplyVector(d).normalized;
						if (GroundUnder(body, new Ray(world + up * 600, -up), 1500, out Vector3 ground) && Vector3.Dot(world - ground, up) > worst)
						{
							worst = Vector3.Dot(world - ground, up);
							at = body.transform.TransformPoint(d * seats[k].w);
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
