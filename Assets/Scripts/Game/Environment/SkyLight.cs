using UnityEngine;

/// The light of a planet's sky and sunlit ground, for everything lit by Unity's lights (buildings, the elevator's
/// stations, the astronaut). The only lights in the solar system are the sun's, and the scene's ambient is black,
/// which is right in space; but under a blue sky a wall turned away from the sun is still lit by the sky above it and
/// the sunlit ground in front of it, and without that it drew black at noon. So while the camera is inside a planet's
/// atmosphere the ambient becomes that light: the sky's colour (from the atmosphere's own scattering) from above, the
/// ground's bounce from below, both scaled by how high the sun stands there, and thinning out towards the top of the
/// atmosphere. In space, and at night, it's black again. The planets' own surface shaders leave it out (noambient):
/// their ground is shaded by its own colours, tuned without it.
public class SkyLight : MonoBehaviour
{
	[Tooltip("The sky's light on a surface facing straight up, as a share of the sun's (a clear sky is about a fifth)")]
	public float skyStrength = 0.3f;
	[Tooltip("Light bounced off the sunlit ground on a surface facing straight down, as a share of the sun's")]
	public float groundStrength = 0.12f;
	[Tooltip("The ground's colour for the bounce")]
	public Color groundColour = new(0.55f, 0.62f, 0.42f);
	[Tooltip("How much of the sky's colour is the atmosphere's scattering (the rest is white haze)")]
	[Range(0, 1)] public float skyTint = 0.55f;
	[Tooltip("Sun height (the sine of its angle above the horizon) where the sky starts to light, and where it's full")]
	public Vector2 sunHeight = new(-0.08f, 0.3f);

	private CelestialBody[] _bodies;
	private CelestialBodyGenerator[] _generators;

	/// The bodies that had a generator: one of them without it has had it replaced (the Planet Workshop does, when a body is
	/// picked), and is looked up again
	private bool[] _generated;
	private CelestialBody _sun;
	private bool _wasLit;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		if (FindFirstObjectByType<NBodySimulation>() && !FindFirstObjectByType<SkyLight>())
		{
			new GameObject("Sky Light").AddComponent<SkyLight>();
		}
	}

	private void Start()
	{
		_bodies = GameWorld.CurrentOrScene.Bodies;
		_generators = new CelestialBodyGenerator[_bodies.Length];
		_generated = new bool[_bodies.Length];
		for (int i = 0; i < _bodies.Length; i++)
		{
			if (_bodies[i].bodyType == CelestialBody.BodyType.Sun)
			{
				_sun = _bodies[i];
			}
			_generators[i] = _bodies[i].GetComponentInChildren<CelestialBodyGenerator>();
			_generated[i] = _generators[i];
		}
	}

	private void LateUpdate()
	{
		Camera camera = Camera.main;
		if (!camera || !_sun || _bodies == null)
		{
			return;
		}

		Vector3 eye = camera.transform.position;
		Color sky = Color.black, ground = Color.black;
		for (int i = 0; i < _bodies.Length; i++)
		{
			CelestialBodyGenerator generator = _generators[i];
			if (!generator && _generated[i] && _bodies[i])
			{
				_generators[i] = generator = _bodies[i].GetComponentInChildren<CelestialBodyGenerator>();
			}
			if (!_bodies[i] || _bodies[i] == _sun || !generator)
			{
				continue;
			}
			AtmosphereSettings atmosphere = Atmosphere(generator);
			if (!atmosphere)
			{
				continue;
			}

			Vector3 centre = generator.transform.position;
			float radius = generator.BodyScale;
			float top = atmosphere.AtmosphereRadius01 * radius;
			Vector3 fromCentre = eye - centre;
			float distance = fromCentre.magnitude;
			if (distance >= top)
			{
				continue;
			}

			// Thinning with height: full at the sea, none at the top of the atmosphere
			float sea = generator.GetOceanRadius();
			float thickness = Mathf.Clamp01((top - distance) / Mathf.Max(1, top - sea));
			Vector3 up = fromCentre / distance;
			Vector3 toSun = (_sun.Position - eye).normalized;
			float day = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(sunHeight.x, sunHeight.y, Vector3.Dot(up, toSun)));
			float strength = day * thickness * thickness;
			if (strength <= 0)
			{
				break;
			}

			// The sky's colour: the atmosphere's scattering coefficients (blue for red 700, green 530, blue 460), brightest
			// channel 1, mixed with white haze
			Vector3 scattering = atmosphere.ScatteringCoefficients;
			float brightest = Mathf.Max(scattering.x, Mathf.Max(scattering.y, scattering.z));
			Color tint = brightest > 0 ? new Color(scattering.x / brightest, scattering.y / brightest, scattering.z / brightest) : Color.white;
			sky = Color.Lerp(Color.white, tint, skyTint) * (skyStrength * strength);
			ground = groundColour * (groundStrength * strength * Mathf.Max(0, Vector3.Dot(up, toSun)));
			break;
		}

		bool lit = sky.maxColorComponent > 0.001f || ground.maxColorComponent > 0.001f;
		if (!lit && !_wasLit)
		{
			return;
		}
		_wasLit = lit;
		// The strengths are shares of the sun's light, which is linear; in a gamma project Unity takes ambient colours
		// as gamma and linearises them, so a 0.3 sky would light as 0.07
		bool gamma = QualitySettings.activeColorSpace == ColorSpace.Gamma;
		Color equator = Color.Lerp(sky, ground, 0.5f);
		RenderSettings.ambientMode = lit ? UnityEngine.Rendering.AmbientMode.Trilight : UnityEngine.Rendering.AmbientMode.Flat;
		RenderSettings.ambientSkyColor = gamma ? sky.gamma : sky;
		RenderSettings.ambientEquatorColor = gamma ? equator.gamma : equator;
		RenderSettings.ambientGroundColor = gamma ? ground.gamma : ground;
		RenderSettings.ambientLight = RenderSettings.ambientSkyColor;
		RenderSettings.ambientIntensity = lit ? 1 : 0;
	}

	private void OnDestroy()
	{
		RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
		RenderSettings.ambientLight = RenderSettings.ambientSkyColor = RenderSettings.ambientEquatorColor = RenderSettings.ambientGroundColor = Color.black;
	}

	private static AtmosphereSettings Atmosphere(CelestialBodyGenerator generator)
	{
		CelestialBodyShading shading = generator.body ? generator.body.shading : null;
		return shading && shading.hasAtmosphere && shading.atmosphereSettings && shading.atmosphereSettings.enabled ? shading.atmosphereSettings : null;
	}
}
