using UnityEngine;

/// Draws the liquid filling the ship's cabin when the hatch is opened under a sea, in a gas giant or inside a star
/// (ShipCabin.Flood). The world's ocean and star effects already treat the cabin as inside their medium, but they fade
/// over the scale of a sea or a star, so across a few metres of cabin they show nothing; this fades over metres, in
/// the colour of whatever came in (CabinFlood shader). Runs as an image effect on the main camera while it's in a
/// flooded cabin.
[RequireComponent(typeof(Camera))]
public class CabinFlood : MonoBehaviour
{
	private static readonly int AmountId = Shader.PropertyToID("amount");
	private static readonly int FloodColourId = Shader.PropertyToID("floodColour");
	private static readonly int TintId = Shader.PropertyToID("tint");
	private static readonly int VisibilityId = Shader.PropertyToID("visibility");

	[Tooltip("Metres of water through which the view fades")]
	public float waterVisibility = 4;
	[Tooltip("Metres of a gas giant's gas through which the view fades")]
	public float gasVisibility = 3;
	[Tooltip("Metres of plasma, or of a glowing hot liquid, through which the view fades")]
	public float glowingVisibility = 1.2f;
	[Tooltip("How bright an unlit liquid looks by the cabin's lamps, relative to its colour in daylight")]
	public float liquidBrightness = 0.35f;
	[Tooltip("Water's colour when its planet's ocean settings are randomised")]
	public Color defaultWater = new(0.1f, 0.3f, 0.35f);

	private Material _material;
	private Camera _camera;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		Camera main = Camera.main;
		if (main && !main.GetComponent<CabinFlood>() && FindFirstObjectByType<NBodySimulation>())
		{
			main.gameObject.AddComponent<CabinFlood>();
		}
	}

	private void Start()
	{
		_camera = GetComponent<Camera>();
		_camera.depthTextureMode |= DepthTextureMode.Depth;
		Shader shader = Shader.Find("Hidden/CabinFlood");
		if (shader)
		{
			_material = new Material(shader) { hideFlags = HideFlags.DontSave };
		}
	}

	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		ShipCabin cabin = ShipCabin.Instance;
		Ship ship = cabin ? cabin.Ship : null;
		bool inCabin = cabin && cabin.Flood > 0.001f && ((ship && ship.IsPiloted) || cabin.ContainsRendered(transform.position));
		if (!_material || !inCabin)
		{
			Graphics.Blit(source, destination);
			return;
		}

		Surroundings.Conditions with = cabin.FloodedWith;
		Look(with, out Color colour, out float visibility, out float tint);
		_material.SetColor(FloodColourId, colour);
		_material.SetFloat(VisibilityId, visibility);
		_material.SetFloat(AmountId, cabin.Flood);
		_material.SetFloat(TintId, tint);
		Graphics.Blit(source, destination, _material);
	}

	/// The colour of what's in the cabin, and how far one sees through it
	private void Look(Surroundings.Conditions with, out Color colour, out float visibility, out float tint)
	{
		tint = 0.6f;
		if (with.medium == Medium.Plasma)
		{
			// The star's own glow, as SunInterior draws it from outside the ship
			SunInterior star = GetComponent<SunInterior>();
			bool dwarf = with.body && with.body.bodyType == CelestialBody.BodyType.Star;
			colour = star
				? (dwarf ? star.dwarfSurfaceColour * star.dwarfBrightness : star.surfaceColour * star.brightness) * 2
				: new Color(2f, 1.1f, 0.4f);
			visibility = glowingVisibility;
			tint = 0.3f;
			return;
		}

		CelestialBodyShading shading = ShadingOf(with.body);
		if (with.medium == Medium.Envelope)
		{
			colour = shading is GasGiantShading gas && gas.gasSettings ? gas.gasSettings.MurkColour * liquidBrightness : new Color(0.3f, 0.25f, 0.2f);
			visibility = gasVisibility;
		}
		else
		{
			OceanSettings ocean = shading && !shading.randomize ? shading.oceanSettings : null;
			colour = (ocean ? Color.Lerp(ocean.colA, ocean.colB, 0.6f) : defaultWater) * liquidBrightness;
			visibility = waterVisibility;
		}

		// Hot enough to glow (lava, the deep liquid of a gas giant): its own light, dull red to orange
		float glow = Mathf.Clamp01((with.temperature - 900) / 600);
		if (glow > 0)
		{
			colour = Color.Lerp(colour, new Color(1.6f, 0.5f, 0.1f) * Mathf.Clamp(with.temperature / 1400, 0.5f, 2), glow);
			visibility = Mathf.Lerp(visibility, glowingVisibility, glow);
		}

		colour.a = 1;
	}

	private static CelestialBodyShading ShadingOf(CelestialBody body)
	{
		if (!body)
		{
			return null;
		}
		CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
		return generator && generator.body ? generator.body.shading : null;
	}

	private void OnDestroy()
	{
		if (_material)
		{
			Destroy(_material);
		}
	}
}
