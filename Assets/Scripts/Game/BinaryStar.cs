using UnityEngine;

/// The sun's companion: a small red dwarf on a wide orbit round the sun, making it a binary star. The planets keep
/// circling the sun (an "S-type" binary): a companion must be far enough away that their orbits stay stable, roughly
/// further out than 2.3 times the outermost planet's orbit for a companion this light (Holman and Wiegert 1999:
/// planets are stable within about 0.44 of the stars' separation when the companion has 8% of the pair's mass). The
/// outermost bodies here orbit at 6,600 km, so the companion orbits at 20,000 km, once every 16 days or so; its tug on
/// the Sleeping Giant is under 1% of the sun's. It's made at load from a copy of the sun, smaller and red, joins the
/// n-body simulation, and lights the scene faintly (no shadows) from its own direction: as a real red dwarf this far
/// off it's a bright red star in the sky, not a second daylight.
public class BinaryStar : MonoBehaviour
{
	private static readonly int CentreColourId = Shader.PropertyToID("_CentreColour");
	private static readonly int HaloColourId = Shader.PropertyToID("_HaloColour");
	private static readonly int LimbColourId = Shader.PropertyToID("_LimbColour");
	private static readonly int StreamerColourId = Shader.PropertyToID("_StreamerColour");

	public string starName = "Ember";
	[Tooltip("Distance from the sun (m)")]
	public float separation = 20_000_000;
	[Tooltip("Share of the pair's mass that is the companion's")]
	public float massShare = 0.08f;
	[Tooltip("Radius (m)")]
	public float radius = 40_000;
	public Color centreColour = new(1f, 0.52f, 0.3f);
	public Color limbColour = new(0.75f, 0.14f, 0.04f);
	public Color haloColour = new(1f, 0.38f, 0.2f);
	[Tooltip("How strongly its light reaches the planets (no shadows)")]
	public float lightIntensity = 0.06f;

	private Transform _star;
	private MeshFilter _sunFilter, _starFilter;
	private Light _light;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneOptions options = SceneOptions.Current;
		if (options && !options.binaryStar)
		{
			return;
		}
		if (FindFirstObjectByType<NBodySimulation>() && !FindFirstObjectByType<BinaryStar>())
		{
			new GameObject("Binary Star").AddComponent<BinaryStar>();
		}
	}

	private void Start()
	{
		CelestialBody sun = null;
		CelestialBody reference = null;
		foreach (CelestialBody body in NBodySimulation.Bodies)
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = body;
			}
			else if (body.bodyType == CelestialBody.BodyType.Planet && (!reference || body.Mass > reference.Mass))
			{
				reference = body;
			}
		}

		if (!sun)
		{
			return;
		}

		// The planets' plane, from the biggest planet's orbit round the sun
		Vector3 normal = Vector3.up;
		if (reference)
		{
			Vector3 h = Vector3.Cross(reference.Position - sun.Position, reference.Velocity - sun.Velocity);
			if (h.sqrMagnitude > 0)
			{
				normal = h.normalized;
			}
		}

		// Any direction in that plane (whichever world axis lies furthest from its normal, so it never vanishes)
		Vector3 axis = Mathf.Abs(normal.x) < 0.6f ? Vector3.right : Vector3.up;
		Vector3 outward = Vector3.ProjectOnPlane(axis, normal).normalized;
		float sunMass = sun.Mass;
		float mass = sunMass * massShare / (1 - massShare);
		float speed = Mathf.Sqrt(Universe.gravitationalConstant * (sunMass + mass) / separation);
		Vector3 position = sun.Position + outward * separation;
		Vector3 velocity = sun.Velocity + Vector3.Cross(normal, outward) * speed;

		// A copy of the sun, without its lights and its easter egg
		GameObject copy = Instantiate(sun.gameObject, position, sun.transform.rotation);
		copy.name = starName;
		foreach (Transform child in copy.transform)
		{
			if (child.name is not "Mesh Holder")
			{
				Destroy(child.gameObject);
			}
		}

		CelestialBody star = copy.GetComponent<CelestialBody>();
		star.bodyType = CelestialBody.BodyType.Star;
		star.bodyName = starName;
		float scale = radius / star.radius;
		star.radius = radius;
		star.surfaceGravity = Universe.gravitationalConstant * mass / (radius * radius);
		star.Launch(position, velocity);
		Transform holder = copy.transform.Find("Mesh Holder");
		if (holder)
		{
			holder.localScale *= scale;
		}

		// The sun's sphere is built at runtime (BodyPlaceholder, a frame or two in) and isn't copied with it: the star
		// shares the sun's once it exists (see LateUpdate)
		_sunFilter = sun.transform.Find("Mesh Holder")?.GetComponentInChildren<MeshFilter>();
		_starFilter = copy.transform.Find("Mesh Holder")?.GetComponentInChildren<MeshFilter>();

		foreach (BodyPlaceholder placeholder in copy.GetComponentsInChildren<BodyPlaceholder>())
		{
			Destroy(placeholder);
		}
		foreach (Renderer r in copy.GetComponentsInChildren<Renderer>())
		{
			Material m = r.material;
			if (m.HasProperty(CentreColourId))
			{
				m.SetColor(CentreColourId, centreColour);
			}
			if (m.HasProperty(LimbColourId))
			{
				m.SetColor(LimbColourId, limbColour);
			}
		}

		SunCorona corona = copy.GetComponent<SunCorona>();
		if (corona && corona.coronaMaterial)
		{
			corona.coronaMaterial = new Material(corona.coronaMaterial);
			corona.coronaMaterial.SetColor(HaloColourId, haloColour);
			corona.coronaMaterial.SetColor(StreamerColourId, haloColour);
		}

		NBodySimulation.Add(star);
		_star = copy.transform;

		// Its light: faint and red, from its own direction, no shadows
		GameObject lightObject = new GameObject(starName + " Light");
		_light = lightObject.AddComponent<Light>();
		_light.type = LightType.Directional;
		_light.color = haloColour;
		_light.intensity = lightIntensity;
		_light.shadows = LightShadows.None;
		Light sunLight = sun.GetComponentInChildren<SunShadowCaster>(true)?.GetComponent<Light>();
		if (sunLight)
		{
			_light.cullingMask = sunLight.cullingMask;
		}
	}

	private void LateUpdate()
	{
		if (_starFilter && !_starFilter.sharedMesh && _sunFilter && _sunFilter.sharedMesh)
		{
			_starFilter.sharedMesh = _sunFilter.sharedMesh;
		}
		Camera cam = Camera.main;
		if (!_light || !_star || !cam)
		{
			return;
		}
		_light.transform.rotation = Quaternion.LookRotation(cam.transform.position - _star.position);
	}
}
