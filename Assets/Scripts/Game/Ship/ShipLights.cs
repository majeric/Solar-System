using UnityEngine;

/// The ship's own lamps (its floodlights and headlight: every spot light under it) take priority while it's flown
/// (Majeric, 2026-10-07: "the ship lights should take priority when you're flying"): then they're Important, always
/// lit per pixel, since the planet's ground takes only the four most important lights near it and ordinary ones left it
/// black; the rest of the time they're ordinary lights, so a ship parked or left behind doesn't crowd out the lamps
/// round it.
///
/// Day and night (Majeric, 2026-10-30: "I want the night mode to be 'flood lights' forward and down. So I can see the
/// ground if I'm not flying too high"): by night, in space and on a planet's dark side, the floodlights swing to a wide
/// flood forward and down with the range to reach the ground from a few hundred metres up; in daylight on the ground
/// they go out, since the sun plus a lamp blew the pale pad deck to white. The change is a smooth blend of the lamps'
/// own aim, range and brightness, never a switch.
public class ShipLights : MonoBehaviour
{
	[Header("Night: the floodlights")]
	[Tooltip("How far the floodlights point below the ship's nose, degrees")]
	public float nightPitch = 38;
	public float nightSpotAngle = 105;
	public float nightRange = 380;
	public float nightIntensity = 9;
	[Tooltip("Range of the headlight at night, as a multiple of its range by day")]
	public float headlightRangeScale = 3;

	[Header("Day")]
	[Tooltip("Floodlight brightness in full daylight, as a share of the prefab's")]
	[Range(0, 1)] public float dayShare;

	[Header("Near the ground")]
	[Tooltip("Night brightness on the ground, as a share, from the ground up to nearGround metres over it: a lamp that lights the ground 300 m ahead blows out the deck under it")]
	[Range(0, 1)] public float groundShare = 0.12f;
	public float nearGround = 150;
	[Tooltip("Seconds for the lamps to change between day and night")]
	public float blendTime = 2.5f;

	private class Lamp
	{
		public Light Light;
		public bool Flood;
		public Quaternion Rotation;
		public float Intensity, Range, Angle, Inner;
	}

	private Ship _ship;
	private Lamp[] _lamps;
	private bool _flying;
	private float _day = 1;
	private float _velocity;
	private float _near = 1;
	private float _nearVelocity;

	private void Awake()
	{
		_ship = GetComponent<Ship>();
		Light[] spots = System.Array.FindAll(GetComponentsInChildren<Light>(true), l => l.type == LightType.Spot);
		_lamps = new Lamp[spots.Length];
		for (int i = 0; i < spots.Length; i++)
		{
			Light l = spots[i];
			_lamps[i] = new Lamp
			{
				Light = l,
				Flood = l.name.StartsWith("Floodlight"),
				Rotation = l.transform.localRotation,
				Intensity = l.intensity,
				Range = l.range,
				Angle = l.spotAngle,
				Inner = l.innerSpotAngle
			};
		}
		Apply(false);
		Shine(1);
	}

	private void Update()
	{
		bool flying = _ship && _ship.IsPiloted;
		if (flying != _flying)
		{
			Apply(flying);
		}

		_day = Mathf.SmoothDamp(_day, Daylight.At(transform.position), ref _velocity, blendTime);
		_near = Mathf.SmoothDamp(_near, NearShare(), ref _nearVelocity, 0.6f);
		Shine(_day);
	}

	/// Share of the night's brightness for the height over the ground below (a ray straight down), 1 when none's in reach
	private float NearShare()
	{
		Vector3 origin = transform.position;
		Vector3 down = -transform.up;
		CelestialBody planet = null;
		GameWorld world = GameWorld.CurrentOrScene;
		if (world != null)
		{
			float best = float.MaxValue;
			foreach (CelestialBody body in world.Bodies)
			{
				if (body && body.bodyType != CelestialBody.BodyType.Sun && (body.Position - origin).sqrMagnitude < best)
				{
					best = (body.Position - origin).sqrMagnitude;
					planet = body;
				}
			}
		}
		if (planet)
		{
			down = (planet.Position - origin).normalized;
		}
		if (!Physics.Raycast(origin, down, out RaycastHit hit, nearGround, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore))
		{
			return 1;
		}
		return Mathf.Lerp(groundShare, 1, Mathf.SmoothStep(0, 1, hit.distance / nearGround));
	}

	private void Apply(bool flying)
	{
		_flying = flying;
		foreach (Lamp lamp in _lamps)
		{
			if (lamp.Light)
			{
				lamp.Light.renderMode = flying ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
			}
		}
	}

	/// Sets every lamp for a blend of day (1) and night (0)
	private void Shine(float day)
	{
		float night = 1 - day;
		foreach (Lamp lamp in _lamps)
		{
			Light l = lamp.Light;
			if (!l)
			{
				continue;
			}

			if (lamp.Flood)
			{
				// Aimed from the prefab's tilt to the night pitch, widening and reaching further as night falls
				Quaternion flood = Quaternion.Euler(nightPitch, lamp.Rotation.eulerAngles.y, 0);
				l.transform.localRotation = Quaternion.Slerp(lamp.Rotation, flood, night);
				l.spotAngle = Mathf.Lerp(lamp.Angle, nightSpotAngle, night);
				l.innerSpotAngle = Mathf.Lerp(lamp.Inner, nightSpotAngle * 0.5f, night);
				l.range = Mathf.Lerp(lamp.Range, nightRange, night);
				l.intensity = Mathf.Lerp(lamp.Intensity * dayShare, nightIntensity * _near, night);
			}
			else
			{
				l.range = lamp.Range * Mathf.Lerp(1, headlightRangeScale, night);
				l.intensity = lamp.Intensity * Mathf.Lerp(dayShare, _near, night);
			}
			l.enabled = l.intensity > 0.02f;
		}
	}
}

/// How much daylight lights the ground where something is (1 sunlit ground, 0 night, the dark side, or too high above
/// any ground to matter): for lamps that must not blow out sunlit ground. Smooth in the sun's height, so no flicker at
/// dusk; callers smooth it in time.
public static class Daylight
{
	/// The sun's height (sine of its angle) where the day starts to count, and where it's full
	private static readonly Vector2 SunHeight = new(0.0f, 0.25f);
	/// Metres above the surface where the lamps' day mode fades back to the space mode
	private static readonly Vector2 Altitude = new(1500, 3000);

	public static float At(Vector3 position)
	{
		GameWorld world = GameWorld.CurrentOrScene;
		if (world == null)
		{
			return 0;
		}

		CelestialBody[] bodies = world.Bodies;
		CelestialBody sun = null;
		foreach (CelestialBody body in bodies)
		{
			if (body && body.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = body;
				break;
			}
		}
		if (!sun)
		{
			return 0;
		}

		foreach (CelestialBody body in bodies)
		{
			if (!body || body == sun)
			{
				continue;
			}
			CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
			if (!generator)
			{
				continue;
			}
			Vector3 fromCentre = position - generator.transform.position;
			float distance = fromCentre.magnitude;
			float altitude = distance - generator.BodyScale;
			if (altitude > Altitude.y)
			{
				continue;
			}
			float high = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Altitude.x, Altitude.y, altitude));
			float height = Vector3.Dot(fromCentre / distance, (sun.Position - position).normalized);
			return high * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SunHeight.x, SunHeight.y, height));
		}
		return 0;
	}
}
