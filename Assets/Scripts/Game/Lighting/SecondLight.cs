using UnityEngine;

/// The one light after the sun: at night, whichever body lights the camera most, from where that body really is. A moon
/// or planet shines by the sunlight it reflects, Ember by its own heat, each worked out from its real size, distance and
/// phase (Celestia does the same, one secondary light for the brightest). One light, because every extra pixel light
/// draws everything once more; it's off by day, when it would add nothing, so that pass goes too. The sea takes it
/// from the two globals below. SkyLight stays the sun's alone: putting this in the ambient would light every side at once.
public class SecondLight : MonoBehaviour
{
	/// Below this the light is off (and its pass with it)
	private const float Faintest = 0.004f;
	/// How far the sun's height (sine of its angle over the horizon) goes from day to full night
	private const float DuskStart = -0.02f, DuskEnd = -0.12f;
	/// How far a body's height goes from out of sight to full
	private const float RiseStart = -0.02f, RiseEnd = 0.1f;

	private static readonly int DirId = Shader.PropertyToID("_SecondLightDir");
	private static readonly int ColourId = Shader.PropertyToID("_SecondLightColour");

	private SecondLightSettings _settings;
	private Light _light;
	private CelestialBody _source;
	private Color _emberColour = Color.red;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		if (FindFirstObjectByType<NBodySimulation>() && !FindFirstObjectByType<SecondLight>())
		{
			new GameObject("Second Light").AddComponent<SecondLight>();
		}
	}

	private void Awake()
	{
		_settings = SecondLightSettings.Load();
		_light = gameObject.AddComponent<Light>();
		_light.type = LightType.Directional;
		_light.shadows = LightShadows.None;
		// Lamps must not push it down to a per-vertex light: the planets' ground would lose it (noambient)
		_light.renderMode = LightRenderMode.ForcePixel;
		_light.intensity = 0;
		_light.enabled = false;
	}

	private void Start()
	{
		SunShadowCaster sunLight = FindFirstObjectByType<SunShadowCaster>(FindObjectsInactive.Include);
		if (sunLight && sunLight.TryGetComponent(out Light light))
		{
			_light.cullingMask = light.cullingMask;
		}
		BinaryStar ember = FindFirstObjectByType<BinaryStar>();
		if (ember)
		{
			_emberColour = ember.haloColour;
		}
	}

	private void OnDestroy()
	{
		Shader.SetGlobalVector(ColourId, Vector4.zero);
	}

	private void LateUpdate()
	{
		Camera camera = Camera.main;
		CelestialBody[] bodies = GameWorld.CurrentOrScene?.Bodies;
		if (!camera || bodies == null)
		{
			return;
		}

		Vector3 eye = camera.transform.position;
		CelestialBody sun = null, home = null;
		float nearest = float.MaxValue;
		foreach (CelestialBody body in bodies)
		{
			if (!body)
			{
				continue;
			}
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = body;
			}
			else if (body.bodyType is CelestialBody.BodyType.Planet or CelestialBody.BodyType.Moon)
			{
				float surface = (body.Position - eye).magnitude - body.radius;
				if (surface < nearest)
				{
					nearest = surface;
					home = body;
				}
			}
		}
		if (!sun || !home)
		{
			return;
		}

		CelestialBody best = null;
		float brightest = 0;
		float night = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(DuskEnd, DuskStart, Height(eye, sun.Position, home)));
		if (night > 0)
		{
			foreach (CelestialBody body in bodies)
			{
				if (!body || body == home || body == sun)
				{
					continue;
				}
				float share = Share(body, sun, eye) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(RiseStart, RiseEnd, Height(eye, body.Position, home)));
				if (share > brightest)
				{
					brightest = share;
					best = body;
				}
			}
		}

		// A project in gamma space adds light as it shows on the screen, so a share of the sun has to be turned to match
		float shown = QualitySettings.activeColorSpace == ColorSpace.Gamma ? Mathf.Pow(brightest, 1 / 2.2f) : brightest;
		float target = shown * _settings.eyeAdaptation * night;
		if (target < Faintest)
		{
			target = 0;
			best = null;
		}

		// Changing bodies fades down and up again, not a jump in direction and colour
		if (best != _source)
		{
			target = 0;
			if (_light.intensity <= Faintest)
			{
				_source = best;
			}
		}

		_light.intensity = Mathf.MoveTowards(_light.intensity, target, _settings.fadeSpeed * Time.unscaledDeltaTime);
		bool on = _source && _light.intensity > Faintest;
		_light.enabled = on;
		if (!on)
		{
			Shader.SetGlobalVector(ColourId, Vector4.zero);
			return;
		}

		Vector3 toSource = (_source.Position - eye).normalized;
		transform.rotation = Quaternion.LookRotation(-toSource);
		Color colour = _source.bodyType == CelestialBody.BodyType.Star ? _emberColour : _settings.moonlightColour;
		_light.color = colour;
		Shader.SetGlobalVector(DirId, toSource);
		Color lit = colour * _light.intensity;
		Shader.SetGlobalVector(ColourId, new Vector4(lit.r, lit.g, lit.b, 1));
	}

	/// How much light a body sends to the eye, as a share of the sun's there
	private float Share(CelestialBody body, CelestialBody sun, Vector3 eye)
	{
		Vector3 fromBody = eye - body.Position;
		float distance = fromBody.magnitude;
		float closeness = body.radius / distance;
		if (body.bodyType == CelestialBody.BodyType.Star)
		{
			float sunCloseness = sun.radius / (sun.Position - eye).magnitude;
			return _settings.starSurfaceBrightness * closeness * closeness / (sunCloseness * sunCloseness);
		}
		if (body.bodyType is not (CelestialBody.BodyType.Planet or CelestialBody.BodyType.Moon))
		{
			return 0;
		}

		Vector3 toSun = sun.Position - body.Position;
		float sunDistance = toSun.magnitude;
		float phaseAngle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(fromBody, toSun) / (distance * sunDistance), -1, 1)) * Mathf.Rad2Deg;
		// The Moon's own brightness by phase (Allen): rough ground makes a half moon a tenth of a full one, not a third
		float magnitudes = 0.026f * phaseAngle + 4e-9f * phaseAngle * phaseAngle * phaseAngle * phaseAngle;
		float phase = Mathf.Pow(10, -0.4f * magnitudes);
		// The sun's light on the body, against its light at the eye
		float sunlight = (sun.Position - eye).sqrMagnitude / (sunDistance * sunDistance);
		return _settings.albedo * closeness * closeness * phase * sunlight;
	}

	/// How high a point stands over the horizon seen from the eye, about the sine of its angle. Near the ground that's
	/// level (the sea's sphere is well under the hills), and it dips as the eye climbs
	private static float Height(Vector3 eye, Vector3 point, CelestialBody home)
	{
		Vector3 fromCentre = eye - home.Position;
		float distance = fromCentre.magnitude;
		float horizon = Mathf.Min(distance, home.radius * 1.05f) / distance;
		return Vector3.Dot(fromCentre / distance, (point - eye).normalized) + Mathf.Sqrt(1 - horizon * horizon);
	}
}
