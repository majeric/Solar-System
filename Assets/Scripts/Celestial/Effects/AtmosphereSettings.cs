using UnityEngine;
using static UnityEngine.Mathf;

[CreateAssetMenu(menuName = "Celestial Body/Atmosphere")]
public class AtmosphereSettings : ScriptableObject
{
	private static readonly int BakedOpticalDepthId = Shader.PropertyToID("_BakedOpticalDepth");
	private static readonly int BlueNoiseId = Shader.PropertyToID("_BlueNoise");
	private static readonly int AtmosphereRadiusId = Shader.PropertyToID("atmosphereRadius");
	private static readonly int DensityFalloffId = Shader.PropertyToID("densityFalloff");
	private static readonly int DitherScaleId = Shader.PropertyToID("ditherScale");
	private static readonly int DitherStrengthId = Shader.PropertyToID("ditherStrength");
	private static readonly int IntensityId = Shader.PropertyToID("intensity");
	private static readonly int NumInScatteringPointsId = Shader.PropertyToID("numInScatteringPoints");
	private static readonly int NumOpticalDepthPointsId = Shader.PropertyToID("numOpticalDepthPoints");
	private static readonly int NumOutScatteringStepsId = Shader.PropertyToID("numOutScatteringSteps");
	private static readonly int ParamsId = Shader.PropertyToID("params");
	private static readonly int PlanetRadiusId = Shader.PropertyToID("planetRadius");
	private static readonly int ResultId = Shader.PropertyToID("Result");
	private static readonly int ScatteringCoefficientsId = Shader.PropertyToID("scatteringCoefficients");
	private static readonly int TextureSizeId = Shader.PropertyToID("textureSize");

	public bool enabled = true;
	public Shader atmosphereShader;
	public ComputeShader opticalDepthCompute;
	public int textureSize = 256;

	public int inScatteringPoints = 10;
	public int opticalDepthPoints = 10;
	public float densityFalloff = 0.25f;

	public Vector3 wavelengths = new(700, 530, 460);

	public Vector4 testParams = new(7, 1.26f, 0.1f, 3);
	public float scatteringStrength = 20;
	public float intensity = 1;

	public float ditherStrength = 0.8f;
	public float ditherScale = 4;
	public Texture2D blueNoise;

	[Range(0, 3)] public float atmosphereScale = 0.5f;
	[Tooltip("Radius (in body radii) the atmosphere starts from: 1 for a planet's surface, less to wrap layers below the " +
		"nominal radius (e.g. a gas giant's cloud decks around its core). Atmosphere Scale is relative to this.")]
	[Range(0.1f, 1)] public float baseRadius = 1;
	[Tooltip("Radius (in body radii) the atmosphere treats as solid and stops at, e.g. the top of a gas giant's cloud " +
		"layers. 0 = the ocean or ground.")]
	[Range(0, 1.5f)] public float floorRadius;

	[Header("Test")] public float timeOfDay;
	public float sunDst = 1;

	private RenderTexture opticalDepthTexture;
	private bool settingsUpToDate;

	public void SetProperties(Material material, float bodyRadius)
	{
		/*
		if (Application.isPlaying) {
			if (Time.time > 1) {
				timeOfDay += Time.deltaTime * 0.1f;
					var sun = GameObject.Find ("Test Sun");
			sun.transform.position = new Vector3 (Mathf.Cos (timeOfDay), Mathf.Sin (timeOfDay), 0) * sunDst;
			sun.transform.LookAt (Vector3.zero);
			}
		}
		*/
		// The flag lives on this asset and outlives any one material: Unity keeps it through a script reload, so a new play
		// session's new material came here "up to date", got nothing, and had no atmosphere at all. An empty material always
		// needs filling
		if (!settingsUpToDate || !Application.isPlaying || material.GetFloat(AtmosphereRadiusId) <= 0)
		{
			GameObject sun = GameObject.Find("Test Sun");
			if (sun)
			{
				sun.transform.position = new Vector3(Cos(timeOfDay), Sin(timeOfDay), 0) * sunDst;
				sun.transform.LookAt(Vector3.zero);
			}

			float atmosphereRadius = (1 + atmosphereScale) * baseRadius * bodyRadius;

			material.SetVector(ParamsId, testParams);
			material.SetInt(NumInScatteringPointsId, inScatteringPoints);
			material.SetInt(NumOpticalDepthPointsId, opticalDepthPoints);
			material.SetFloat(AtmosphereRadiusId, atmosphereRadius);
			material.SetFloat(PlanetRadiusId, baseRadius * bodyRadius);
			material.SetFloat(DensityFalloffId, densityFalloff);

			material.SetVector(ScatteringCoefficientsId, ScatteringCoefficients);
			material.SetFloat(IntensityId, intensity);
			material.SetFloat(DitherStrengthId, ditherStrength);
			material.SetFloat(DitherScaleId, ditherScale);
			material.SetTexture(BlueNoiseId, blueNoise);

			PrecomputeOutScattering();
			material.SetTexture(BakedOpticalDepthId, opticalDepthTexture);

			settingsUpToDate = true;
		}
	}

	/// Radius of the top of the atmosphere, in body radii
	public float AtmosphereRadius01 => (1 + atmosphereScale) * baseRadius;

	/// Rayleigh scattering coefficients (per body radius of optical depth)
	public Vector3 ScatteringCoefficients =>
		// Strength of (rayleigh) scattering is inversely proportional to wavelength^4
		new Vector3(Pow(400 / wavelengths.x, 4), Pow(400 / wavelengths.y, 4), Pow(400 / wavelengths.z, 4)) * scatteringStrength;

	/// The baked optical depth table (see AtmosphereTexture.compute), for effects lit through the atmosphere
	public Texture OpticalDepthTexture
	{
		get
		{
			if (opticalDepthTexture == null || !opticalDepthTexture.IsCreated())
			{
				PrecomputeOutScattering();
			}

			return opticalDepthTexture;
		}
	}

	private void PrecomputeOutScattering()
	{
		if (!settingsUpToDate || opticalDepthTexture == null || !opticalDepthTexture.IsCreated())
		{
			ComputeHelper.CreateRenderTexture(ref opticalDepthTexture, textureSize);
			opticalDepthCompute.SetTexture(0, ResultId, opticalDepthTexture);
			opticalDepthCompute.SetInt(TextureSizeId, textureSize);
			opticalDepthCompute.SetInt(NumOutScatteringStepsId, opticalDepthPoints);
			opticalDepthCompute.SetFloat(AtmosphereRadiusId, 1 + atmosphereScale);
			opticalDepthCompute.SetFloat(DensityFalloffId, densityFalloff);
			opticalDepthCompute.SetVector(ParamsId, testParams);
			ComputeHelper.Run(opticalDepthCompute, textureSize, textureSize);
		}
	}

	/// Re-bakes the optical depth table and re-applies the settings (after editing them from code)
	public void MarkChanged()
	{
		settingsUpToDate = false;
	}

	private void OnValidate()
	{
		settingsUpToDate = false;
	}
}