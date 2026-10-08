using UnityEngine;

/// Volumetric clouds in a shell around a planet (any planet: rocky or gas giant), raymarched through Worley noise.
/// Distances inside the cloud shader are in "cloud units": 200 per planet radius, the scale of the planet in Sebastian
/// Lague's Terraforming project that these clouds are adapted from, so his tuned values (the defaults here) carry
/// over and the clouds look the same on a planet of any size.
[CreateAssetMenu(menuName = "Celestial Body/Clouds")]
public class CloudSettings : ScriptableObject
{
	private static readonly int AmbientStrengthId = Shader.PropertyToID("ambientStrength");
	private static readonly int AtmosphereInfluenceId = Shader.PropertyToID("atmosphereInfluence");
	private static readonly int DarknessThresholdId = Shader.PropertyToID("darknessThreshold");
	private static readonly int DetailNoiseScaleId = Shader.PropertyToID("detailNoiseScale");
	private static readonly int DetailWeightsId = Shader.PropertyToID("detailWeights");
	private static readonly int LightAbsorptionThroughCloudId = Shader.PropertyToID("lightAbsorptionThroughCloud");
	private static readonly int LightAbsorptionTowardSunId = Shader.PropertyToID("lightAbsorptionTowardSun");
	private static readonly int NumStepsLightId = Shader.PropertyToID("numStepsLight");
	private static readonly int NumStepsMainId = Shader.PropertyToID("numStepsMain");
	private static readonly int PhaseParamsId = Shader.PropertyToID("phaseParams");
	private static readonly int RayOffsetStrengthId = Shader.PropertyToID("rayOffsetStrength");
	private static readonly int ShapeNoiseWeightsId = Shader.PropertyToID("shapeNoiseWeights");

	public bool enabled = true;

	[Header("Shell")]
	[Tooltip("Inner and outer radius of the cloud layer, in planet radii")]
	public Vector2 shellRadius = new(1.02f, 1.09f);

	[Header("Shape")]
	[Tooltip("Size of the cloud masses (higher = smaller clouds)")]
	public float cloudScale = 2;
	[Tooltip("Overall cloud cover: higher values give more, thicker clouds")]
	public float coverage = -2.7f;
	public float densityMultiplier = 5.07f;
	public Vector4 shapeNoiseWeights = new(1, 0.5f, 0.1f, 0);
	public float detailNoiseScale = 8.57f;
	[Tooltip("How strongly fine detail erodes the edges of the clouds")]
	public float detailNoiseWeight = 22.22f;
	public Vector3 detailNoiseWeights = new(0.95f, 0.42f, 0.51f);

	[Header("Variety")]
	[Tooltip("Size of the weather systems that vary cloud cover and cloud size across the planet, relative to the cloud size (lower = larger systems)")]
	public float weatherScale = 0.12f;
	[Tooltip("How much cloud cover changes between weather systems: dense banks in some regions, scattered clouds or clear sky in others")]
	public float coverageVariation = 3;
	[Tooltip("Small clouds are this many times smaller than the big ones")]
	public float smallCloudRatio = 3;
	[Tooltip("How much of the planet is covered by small clouds rather than big ones")]
	[Range(0, 1)] public float sizeVariation = 0.7f;

	/// What decides where this layer is thick, on a gas giant with a flow bake
	public enum FlowGuide
	{
		[Tooltip("The cloud tracer carried by the flow")] StormsAndTracer,
		[Tooltip("The bright zones")] Zones,
		[Tooltip("The dark belts")] Belts,
		[Tooltip("Noise only")] None
	}

	[Header("Gas Giant Flow")]
	[Tooltip("With a gas giant's flow bake: what decides where this layer is thick")]
	public FlowGuide flowGuide = FlowGuide.StormsAndTracer;
	[Tooltip("With a gas giant's flow bake: this layer's speed relative to the gas deck. Different speeds make layers slide past each other.")]
	public float flowSpeed = 1;
	[Tooltip("With a gas giant's flow bake: turns this layer's swirl pattern round the planet, so it doesn't line up with other layers")]
	[Range(0, 360)] public float flowOffset;
	[Tooltip("With a gas giant's flow bake: how much the cloud shapes are bent along the flow (sheared by jets, wound by storms)")]
	[Range(0, 1)] public float flowWarp = 1;
	[Tooltip("With a gas giant's flow bake: extra cloud cover in the storms")]
	[Range(0, 10)] public float stormClouds = 3;

	[Header("Height")]
	[Tooltip("Fraction of the shell (from the bottom) over which the clouds fade in")]
	[Range(0.01f, 1)] public float bottomFade = 0.15f;
	[Tooltip("Fraction of the shell (from the top) over which the clouds thin out and fade away")]
	[Range(0.01f, 1)] public float topFade = 0.6f;

	[Header("Haze")]
	[Tooltip("The colour the haze scatters, like a sky's blue: thin haze glows in it, and light passing through the haze loses it")]
	public Color hazeColour = new(0.45f, 0.25f, 0.15f);
	[Tooltip("How thick the haze is: its optical depth straight down through the layer (0 = clear air between the clouds)")]
	[Range(0, 10)] public float hazeOpticalDepth;
	[Tooltip("How quickly the haze thins out with altitude through the layer (0 = even all the way up)")]
	[Range(0, 10)] public float hazeFalloff = 3;
	[Tooltip("How much of each colour the haze absorbs, relative to what it scatters (black = none). A haze that only " +
		"scatters turns white where it is thick (the limb, or seen from inside); one that absorbs keeps its colour there, " +
		"the colour of scattering / (scattering + absorption)")]
	public Color hazeAbsorption = Color.black;

	[Header("Lighting")]
	public Color colour = Color.white;
	public float brightness = 1.25f;
	[Tooltip("How much the planet's atmosphere colours the sunlight reaching the clouds (orange and red at sunset). 0 = plain white sunlight.")]
	[Range(0, 1)] public float atmosphereInfluence = 1;
	[Tooltip("Sky light filling in the shadowed parts of the clouds (coloured by the atmosphere, fading at night)")]
	[Range(0, 2)] public float ambientStrength = 0.1f;
	[Tooltip("Tints the clouds with the colour of what lies beneath them. Use on gas giants so the clouds take on the colour of their bands.")]
	[Range(0, 1)] public float surfaceTint;
	[Tooltip("With a gas giant's flow bake: how much this layer's clouds take their colour from the gas's swirled band colours " +
		"rather than their own colour")]
	[Range(0, 1)] public float bandColour;
	public float lightAbsorptionThroughCloud = 0.48f;
	public float lightAbsorptionTowardSun = 0.25f;
	[Range(0, 1)] public float darknessThreshold = 0.527f;
	[Range(0, 1)] public float forwardScattering = 0.6f;
	[Range(0, 1)] public float backScattering = 0.2f;
	[Range(0, 1)] public float baseBrightness = 0.34f;
	[Range(0, 1)] public float phaseFactor = 0.595f;

	[Header("Motion")]
	[Tooltip("Rotation speed of the cloud layer around the planet, radians per second")]
	public float windSpeed = 0.002f;

	[Header("Quality")]
	[Range(4, 128)] public int numStepsMain = 32;
	[Range(1, 16)] public int numStepsLight = 5;
	[Tooltip("Blue-noise jitter of the ray samples, as a fraction of a step (hides slicing from the low step count)")]
	[Range(0, 1)]
	public float rayOffsetStrength = 1;

	// Shell thickness in planet radii of the Terraforming clouds (247.75 to 330.3 on a planet of radius 200)
	private const float ReferenceThickness = (330.3f - 247.75f) / 200;

	/// Properties shared by every layer of a planet (lighting, noise detail, quality), taken from its first layer
	public void SetSharedProperties(Material material)
	{
		material.SetVector(ShapeNoiseWeightsId, shapeNoiseWeights);
		material.SetFloat(DetailNoiseScaleId, detailNoiseScale);
		material.SetVector(DetailWeightsId, detailNoiseWeights);
		material.SetFloat(LightAbsorptionThroughCloudId, lightAbsorptionThroughCloud);
		material.SetFloat(LightAbsorptionTowardSunId, lightAbsorptionTowardSun);
		material.SetFloat(DarknessThresholdId, darknessThreshold);
		material.SetFloat(AtmosphereInfluenceId, atmosphereInfluence);
		material.SetFloat(AmbientStrengthId, ambientStrength);
		material.SetVector(PhaseParamsId, new Vector4(forwardScattering, backScattering, baseBrightness, phaseFactor));
		material.SetInt(NumStepsMainId, numStepsMain);
		material.SetInt(NumStepsLightId, Mathf.Max(1, numStepsLight));
		material.SetFloat(RayOffsetStrengthId, rayOffsetStrength);
	}

	/// This layer's own properties, packed as the cloud shader's per-layer vectors (see Clouds.shader)
	public void GetLayer(out Vector4 shell, out Vector4 shape, out Vector4 layerColour, out Vector4 variety, out Vector4 motion, out Vector4 haze, out Vector4 hazeProfile, out Vector4 hazeAbsorb, float absorption)
	{
		const float units = 200; // cloud units per planet radius
		shell = new Vector4(shellRadius.x * units, shellRadius.y * units, bottomFade, topFade);
		// Density is per cloud unit, so a thinner shell than Sebastian's (0.41 planet radii thick) holds less cloud
		// looking straight down. Scale it so a vertical column holds the same amount at any shell thickness.
		float thickness = Mathf.Max(0.001f, shellRadius.y - shellRadius.x);
		shape = new Vector4(cloudScale, coverage, densityMultiplier * ReferenceThickness / thickness, detailNoiseWeight);
		Color c = colour * brightness;
		layerColour = new Vector4(c.r, c.g, c.b, flowWarp);
		variety = new Vector4(weatherScale, coverageVariation, smallCloudRatio, sizeVariation);
		motion = new Vector4(windSpeed, flowSpeed, stormClouds, (int)flowGuide);
		// The haze scatters its colour: per-channel scattering, strongest channel 1. Density at the bottom of the layer
		// gives the requested optical depth (in the strongest channel) straight through it, with the haze thinning
		// exponentially with height (the integral of exp(-f h) over the layer is (1 - exp(-f)) / f)
		float peak = Mathf.Max(0.001f, Mathf.Max(hazeColour.r, Mathf.Max(hazeColour.g, hazeColour.b)));
		float profile = hazeFalloff > 0.001f ? (1 - Mathf.Exp(-hazeFalloff)) / hazeFalloff : 1;
		haze = new Vector4(hazeColour.r / peak, hazeColour.g / peak, hazeColour.b / peak, hazeOpticalDepth / Mathf.Max(0.001f, thickness * units * profile));
		hazeProfile = new Vector4(hazeFalloff, flowOffset * Mathf.Deg2Rad, bandColour, 0);
		// Absorption per unit haze density, in the same units as the normalised scattering colour
		hazeAbsorb = new Vector4(hazeAbsorption.r, hazeAbsorption.g, hazeAbsorption.b, 0);
	}
}
