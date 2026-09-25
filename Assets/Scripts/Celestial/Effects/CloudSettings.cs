using UnityEngine;

/// Volumetric clouds in a shell around a planet (any planet: rocky or gas giant), raymarched through Worley noise.
/// Distances inside the cloud shader are in "cloud units": 200 per planet radius, the scale of the planet in Sebastian
/// Lague's Terraforming project that these clouds are adapted from, so his tuned values (the defaults here) carry
/// over and the clouds look the same on a planet of any size.
[CreateAssetMenu(menuName = "Celestial Body/Clouds")]
public class CloudSettings : ScriptableObject
{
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

	[Header("Height")]
	[Tooltip("Fraction of the shell (from the bottom) over which the clouds fade in")]
	[Range(0.01f, 1)] public float bottomFade = 0.15f;
	[Tooltip("Fraction of the shell (from the top) over which the clouds thin out and fade away")]
	[Range(0.01f, 1)] public float topFade = 0.6f;

	[Header("Lighting")]
	public Color colour = Color.white;
	public float brightness = 1.25f;
	[Tooltip("Tints the clouds with the colour of what lies beneath them. Use on gas giants so the clouds take on the colour of their bands.")]
	[Range(0, 1)] public float surfaceTint;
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

	public void SetProperties(Material material)
	{
		material.SetVector("shellRadius01", shellRadius);
		material.SetFloat("scale", cloudScale);
		material.SetFloat("densityOffset", coverage);
		// Density is per cloud unit, so a thinner shell than Sebastian's (0.41 planet radii thick) holds less cloud
		// looking straight down. Scale it so a vertical column holds the same amount at any shell thickness.
		var thickness = Mathf.Max(0.001f, shellRadius.y - shellRadius.x);
		material.SetFloat("densityMultiplier", densityMultiplier * ReferenceThickness / thickness);
		material.SetVector("shapeNoiseWeights", shapeNoiseWeights);
		material.SetFloat("detailNoiseScale", detailNoiseScale);
		material.SetFloat("detailNoiseWeight", detailNoiseWeight);
		material.SetVector("detailWeights", detailNoiseWeights);
		material.SetVector("varietyParams", new Vector4(weatherScale, coverageVariation, smallCloudRatio, sizeVariation));
		material.SetVector("heightFade", new Vector2(bottomFade, topFade));
		material.SetColor("cloudColour", colour * brightness);
		material.SetFloat("lightAbsorptionThroughCloud", lightAbsorptionThroughCloud);
		material.SetFloat("lightAbsorptionTowardSun", lightAbsorptionTowardSun);
		material.SetFloat("darknessThreshold", darknessThreshold);
		material.SetVector("phaseParams", new Vector4(forwardScattering, backScattering, baseBrightness, phaseFactor));
		material.SetFloat("windSpeed", windSpeed);
		material.SetInt("numStepsMain", numStepsMain);
		material.SetInt("numStepsLight", Mathf.Max(1, numStepsLight));
		material.SetFloat("rayOffsetStrength", rayOffsetStrength);
	}
}
