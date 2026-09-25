using UnityEngine;
using static UnityEngine.Mathf;

[CreateAssetMenu(menuName = "Celestial Body/Atmosphere")]
public class AtmosphereSettings : ScriptableObject
{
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
		if (!settingsUpToDate || !Application.isPlaying)
		{
			var sun = GameObject.Find("Test Sun");
			if (sun)
			{
				sun.transform.position = new Vector3(Cos(timeOfDay), Sin(timeOfDay), 0) * sunDst;
				sun.transform.LookAt(Vector3.zero);
			}

			var atmosphereRadius = (1 + atmosphereScale) * baseRadius * bodyRadius;

			material.SetVector("params", testParams);
			material.SetInt("numInScatteringPoints", inScatteringPoints);
			material.SetInt("numOpticalDepthPoints", opticalDepthPoints);
			material.SetFloat("atmosphereRadius", atmosphereRadius);
			material.SetFloat("planetRadius", baseRadius * bodyRadius);
			material.SetFloat("densityFalloff", densityFalloff);

			material.SetVector("scatteringCoefficients", ScatteringCoefficients);
			material.SetFloat("intensity", intensity);
			material.SetFloat("ditherStrength", ditherStrength);
			material.SetFloat("ditherScale", ditherScale);
			material.SetTexture("_BlueNoise", blueNoise);

			PrecomputeOutScattering();
			material.SetTexture("_BakedOpticalDepth", opticalDepthTexture);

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
			ComputeHelper.CreateRenderTexture(ref opticalDepthTexture, textureSize, FilterMode.Bilinear);
			opticalDepthCompute.SetTexture(0, "Result", opticalDepthTexture);
			opticalDepthCompute.SetInt("textureSize", textureSize);
			opticalDepthCompute.SetInt("numOutScatteringSteps", opticalDepthPoints);
			opticalDepthCompute.SetFloat("atmosphereRadius", 1 + atmosphereScale);
			opticalDepthCompute.SetFloat("densityFalloff", densityFalloff);
			opticalDepthCompute.SetVector("params", testParams);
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