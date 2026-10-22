using UnityEngine;

/// A ladder of renders over the same stretch of a planet's sea, for judging the water's look from the shore up
/// (the corduroy from about 40 m: docs/water-strategy.html, WaterSurface.cginc). The sun turns with the planet, so
/// every shot is aimed by the sun's own bearing: the same relative lighting whenever the ladder is run, which is
/// what makes a before and an after comparable.
///
///     WaterShots.Find("Humble Abode")                      // a stretch of open sea near the player
///     WaterShots.Shot("Temp/water/after-40.png", 40)       // the player and the camera 40 m above it
public static class WaterShots
{
	// Kept in the editor's session rather than a static field: an eval of new code reloads the domain, and the spot
	// Find picked has to outlive that for the rest of the ladder
	private const string SpotKey = "WaterShots.spot";
	private const string BodyKey = "WaterShots.body";

	private static Vector3 SeaSpot
	{
		get
		{
			string[] parts = UnityEditor.SessionState.GetString(SpotKey, "").Split(' ');
			return parts.Length == 3 ? new Vector3(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2])) : Vector3.zero;
		}
		set => UnityEditor.SessionState.SetString(SpotKey, $"{value.x:R} {value.y:R} {value.z:R}");
	}

	private static CelestialBody _body;

	/// The body Find was last called on, found again after a domain reload
	private static CelestialBody Body()
	{
		if (_body)
		{
			return _body;
		}

		string name = UnityEditor.SessionState.GetString(BodyKey, "");
		foreach (CelestialBody candidate in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (candidate.name == name)
			{
				_body = candidate;
			}
		}

		return _body;
	}

	/// A point of open sea within 30 km of the player, as a direction in the body's frame (so it keeps its place as
	/// the planet turns). Picks the first direction whose sea bed is well below the surface and whose neighbours are
	/// too, so the ladder looks out over water rather than across a bay
	/// km and bearing pin the spot instead of searching, so a before and an after look at the same water
	public static string Find(string bodyName = "Humble Abode", float depth = 30, float km = 0, float bearing = 0)
	{
		_body = null;
		foreach (CelestialBody candidate in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (candidate.name == bodyName)
			{
				_body = candidate;
			}
		}

		if (!_body)
		{
			return $"no body called {bodyName}";
		}

		UnityEditor.SessionState.SetString(BodyKey, bodyName);

		CelestialBodyGenerator generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
		if (!generator)
		{
			return "the body has no generator";
		}

		PlayerController player = Object.FindFirstObjectByType<PlayerController>();
		Vector3 from = player ? player.transform.position : Camera.main.transform.position;
		Vector3 centre = _body.Position;
		Vector3 up = (from - centre).normalized;
		Vector3 east = Vector3.Cross(Vector3.up, up).normalized;
		Vector3 north = Vector3.Cross(up, east);
		float sea = generator.GetOceanRadius();
		if (km > 0)
		{
			Vector3 pinned = Spot(up, east, north, km, bearing);
				SeaSpot = Quaternion.Inverse(_body.transform.rotation) * pinned;
			return $"sea {km:F0} km from the player, bearing {bearing:F0}"
			       + (Deep(centre, pinned, sea, depth) ? "" : " (NOT deep water)");
		}

		// Out from the player in a spiral of bearings and distances: the first spot with deep water all round it
		for (float outKm = 1; outKm <= 30; outKm += 1)
		{
			for (float outBearing = 0; outBearing < 360; outBearing += 15)
			{
				Vector3 at = Spot(up, east, north, outKm, outBearing);
				Vector3 along = Vector3.Cross(Vector3.Cross(at, up), at).normalized;
				if (Deep(centre, at, sea, depth) && Deep(centre, (at + along * 0.04f).normalized, sea, depth)
				                                 && Deep(centre, (at - along * 0.04f).normalized, sea, depth))
				{
					SeaSpot = Quaternion.Inverse(_body.transform.rotation) * at;
					return $"open sea {outKm:F0} km from the player, bearing {outBearing:F0}";
				}
			}
		}

		return "no open sea within 30 km of the player";
	}

	/// A direction km kilometres from the player along a bearing (0 east, 90 north)
	private static Vector3 Spot(Vector3 up, Vector3 east, Vector3 north, float km, float bearing)
	{
		float angle = km * 1000 / _body.radius;
		Vector3 along = east * Mathf.Cos(bearing * Mathf.Deg2Rad) + north * Mathf.Sin(bearing * Mathf.Deg2Rad);
		return (up * Mathf.Cos(angle) + along * Mathf.Sin(angle)).normalized;
	}

	/// The sea bed at a direction is more than depth metres under the surface
	private static bool Deep(Vector3 centre, Vector3 direction, float sea, float depth)
	{
		Vector3 above = centre + direction * (sea + 600);
		if (!Physics.Raycast(above, -direction, out RaycastHit hit, 1200, ~0, QueryTriggerInteraction.Ignore))
		{
			return false;
		}

		return (hit.point - centre).magnitude < sea - depth;
	}

	/// How high the sun stands over Fair Weather's floor where the player is: the ring turns, so its day comes round
	/// every couple of minutes and a render has to wait for it
	public static string RingLight()
	{
		HabitatWater water = HabitatWater.All.Count > 0 ? HabitatWater.All[0] : null;
		PlayerController player = Object.FindFirstObjectByType<PlayerController>();
		CelestialBody sun = null;
		foreach (CelestialBody body in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = body;
			}
		}

		if (!water || !player || !sun)
		{
			return "no ring, player or sun";
		}

		Vector3 axis = water.transform.up;
		Vector3 q = player.transform.position - water.transform.position;
		Vector3 outward = (q - axis * Vector3.Dot(q, axis)).normalized;
		Vector3 toSun = (sun.Position - player.transform.position).normalized;
		return Vector3.Dot(toSun, -outward).ToString("F3");
	}

	/// A render beside Fair Weather's canal: the camera height metres above the water on the floor under the player,
	/// looking along the ring (back: the other way)
	public static string RingShot(string path, float height = 3, bool back = false, float fov = 70)
	{
		HabitatWater water = HabitatWater.All.Count > 0 ? HabitatWater.All[0] : null;
		PlayerController player = Object.FindFirstObjectByType<PlayerController>();
		if (!water || !player)
		{
			return "no ring or player";
		}

		Vector3 centre = water.transform.position;
		Vector3 axis = water.transform.up;
		Vector3 q = player.transform.position - centre;
		Vector3 outward = (q - axis * Vector3.Dot(q, axis)).normalized;
		// The floor's middle, where the canal runs, and "up" inside a spinning ring is towards its axis
		Vector3 surface = centre + outward * water.SurfaceRadius;
		Vector3 at = surface - outward * height;
		Vector3 along = Vector3.Cross(axis, outward) * (back ? -1 : 1);
		Quaternion rotation = Quaternion.AngleAxis(12, Vector3.Cross(-outward, along)) * Quaternion.LookRotation(along, -outward);

		SpinHabitat habitat = water.GetComponent<SpinHabitat>();
		player.transform.SetPositionAndRotation(at, rotation);
		player.Rigidbody.position = at;
		player.Rigidbody.rotation = rotation;
		player.SetVelocity(habitat ? habitat.VelocityAt(at) : Vector3.zero);
		Physics.SyncTransforms();
		return SceneCapture.CaptureFrom(at, rotation, path, fov);
	}

	/// The sun's height over the spot Find picked, -1 at midnight to 1 overhead. A before and an after shot at the same
	/// height are lit the same, however many minutes of the planet's turn lie between them
	public static string SunHeight()
	{
		if (!Body())
		{
			return "call WaterShots.Find first";
		}

		Light sun = Object.FindFirstObjectByType<SunShadowCaster>()?.GetComponent<Light>();
		Vector3 up = (_body.transform.rotation * SeaSpot).normalized;
		return Vector3.Dot(up, sun ? -sun.transform.forward : Vector3.up).ToString("F3");
	}

	/// One rung of the ladder: the player (and the render camera, since the sun's shadow light and SkyLight follow the
	/// camera) height metres over the spot Find picked, looking out to sea with the sun sunBearing degrees to the right
	public static string Shot(string path, float height, float sunBearing = 35, float fov = 70)
	{
		if (!Body())
		{
			return "call WaterShots.Find first";
		}

		CelestialBodyGenerator generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
		Vector3 centre = _body.Position;
		Vector3 up = (_body.transform.rotation * SeaSpot).normalized;
		Vector3 at = centre + up * (generator.GetOceanRadius() + height);

		Light sun = Object.FindFirstObjectByType<SunShadowCaster>()?.GetComponent<Light>();
		Vector3 toSun = sun ? -sun.transform.forward : Vector3.up;
		Vector3 sunFlat = (toSun - up * Vector3.Dot(toSun, up)).normalized;
		if (sunFlat.sqrMagnitude < 0.01f)
		{
			sunFlat = Vector3.Cross(up, Vector3.right).normalized;
		}

		// Looking out with the sun off to one side, and down far enough to put the horizon in the upper third
		Vector3 forward = Quaternion.AngleAxis(sunBearing, up) * sunFlat;
		float dip = Mathf.Atan2(Mathf.Sqrt(2 * _body.radius * Mathf.Max(height, 1)), _body.radius) * Mathf.Rad2Deg;
		Quaternion rotation = Quaternion.AngleAxis(dip + 8, Vector3.Cross(up, forward)) * Quaternion.LookRotation(forward, up);

		PlayerController player = Object.FindFirstObjectByType<PlayerController>();
		if (player)
		{
			IRotatingFrame frame = RotatingFrame.Of(_body);
			Vector3 velocity = frame != null ? frame.VelocityAt(at) : _body.VelocityAt(at);
			player.transform.SetPositionAndRotation(at, rotation);
			player.Rigidbody.position = at;
			player.Rigidbody.rotation = rotation;
			player.SetVelocity(velocity);
			Physics.SyncTransforms();
		}

		float sunHeight = Vector3.Dot(up, toSun);
		return $"{SceneCapture.CaptureFrom(at, rotation, path, fov)} (sun {sunHeight:F2} above the horizon)";
	}
}
