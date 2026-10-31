using HumbleAbode;
using UnityEngine;

namespace World
{
	/// Eval helpers for looking at the ancient sites and the water in play mode: put the astronaut at a place in the
	/// plan, and render from a point at a height over the ground looking at another (directions are in the planet's
	/// own frame, as the plan has them). From an eval: World.SiteViews.Go(...), World.SiteViews.Shoot(...).
	public static class SiteViews
	{
		private static CelestialBody Body
		{
			get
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
		}

		/// The plan's direction for an ancient site by name, a lake by id ("lake 12") or a river's point ("river 7 0.5")
		public static Vector3 Where(string what)
		{
			WorldPlan plan = WorldStreamer.Instance.Plan;
			foreach (PlanAncient a in plan.ancients)
			{
				if (a.name == what)
				{
					return new Vector3(a.x, a.y, a.z).normalized;
				}
			}

			string[] words = what.Split(' ');
			if (words[0] == "lake")
			{
				PlanLake l = plan.lakes[int.Parse(words[1])];
				return new Vector3(l.x, l.y, l.z).normalized;
			}

			if (words[0] == "river")
			{
				PlanRiver r = plan.rivers[int.Parse(words[1])];
				int n = r.points.Length / 3;
				int i = Mathf.Clamp(Mathf.RoundToInt(float.Parse(words[2]) * (n - 1)), 0, n - 1);
				return new Vector3(r.points[3 * i], r.points[3 * i + 1], r.points[3 * i + 2]).normalized;
			}

			return Vector3.zero;
		}

		/// A direction metres east and north of another
		public static Vector3 Offset(Vector3 direction, float east, float north)
		{
			SiteMap map = new SiteMap(direction, SiteMap.EastAt(direction, 0), Body.radius);
			return map.Direction(new Vector2(east, north));
		}

		/// The ground's height (m above the radius) at a direction, as the shape has it now
		public static float Ground(Vector3 direction)
		{
			CelestialBodyGenerator generator = Body.GetComponentInChildren<CelestialBodyGenerator>();
			return GroundEdits.Sample(generator.body.shape, Body.radius, new[] { direction.normalized })[0];
		}

		/// The world point at a height over the ground at a direction, where physics has the planet (the astronaut is put
		/// there, and the colliders are there, not where the interpolated transform is drawn)
		public static Vector3 Point(Vector3 direction, float above)
		{
			Vector3 d = direction.normalized;
			return PlanetPose.ToPhysics(Body, d * (Body.radius + Ground(d) + above));
		}

		/// Puts the astronaut (30 m up, to fall to the ground as it forms) over a direction
		public static string Go(Vector3 direction)
		{
			PlayerController player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
			CelestialBody body = Body;
			if (!player || !body)
			{
				return "no player or body";
			}

			Vector3 at = Point(direction, 30);
			Vector3 up = (at - body.Position).normalized;
			IRotatingFrame frame = RotatingFrame.Of(body);
			Vector3 velocity = frame != null ? frame.VelocityAt(at) : body.VelocityAt(at);
			Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(body.transform.up, up).normalized, up);
			player.transform.SetPositionAndRotation(at, rotation);
			player.Rigidbody.position = at;
			player.Rigidbody.rotation = rotation;
			player.SetVelocity(velocity);
			Physics.SyncTransforms();
			return $"astronaut over {direction} at {Ground(direction):F0} m";
		}

		/// A render from a point (direction, height over the ground) looking at another
		public static string Shoot(string path, Vector3 eye, float eyeAbove, Vector3 look, float lookAbove, float fov = 70)
		{
			Vector3 from = Point(eye, eyeAbove), to = Point(look, lookAbove);
			Vector3 up = (from - Body.Position).normalized;
			return SceneCapture.CaptureFrom(from, Quaternion.LookRotation((to - from).normalized, up), path, fov);
		}
	}
}
