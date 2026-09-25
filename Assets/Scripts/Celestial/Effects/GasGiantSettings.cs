using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Gas Giant/Gas Giant Settings")]
public class GasGiantSettings : ScriptableObject
{
	public bool enabled = true;
	public Shader gasShader;
	public ComputeShader noiseCompute;
	public Texture2D blueNoise;

	[Header("Quality")]
	[Tooltip("Raymarch steps through the gas. Rays stop early once the gas is opaque, so the full count is only paid near the limb.")]
	[Range(4, 48)] public int steps = 14;
	[Range(32, 256)] public int noiseResolution = 96;

	[Header("Envelope")]
	[Tooltip("Thickness of the gas layer above the liquid, as a fraction of the body radius")]
	[Range(0.01f, 1)] public float gasScale = 0.12f;
	[Tooltip("Optical thickness of the gas. Higher values hide the liquid under a solid cloud deck.")]
	public float density = 60;
	public float densityFalloff = 4;

	[Header("Bands and swirls")]
	public float bandCount = 7;
	[Range(0, 1)] public float bandContrast = 0.7f;
	[Tooltip("How much noise bends the bands")] public float bandTurbulence = 1.2f;
	public float noiseScale = 1.1f;
	[Tooltip("Strength of the domain warp that creates the swirls")] public float swirlStrength = 0.35f;
	[Range(0, 2)] public float detailStrength = 0.6f;

	[Header("Motion")]
	[Tooltip("Rotation speed of the cloud deck, radians per second")] public float rotationSpeed = 0.004f;
	[Tooltip("Alternating jet streams: extra speed that flips direction from band to band")] public float jetSpeed = 0.006f;
	[Tooltip("Seconds per flow cycle. Two phases are cross-faded so the shearing jets never smear the pattern.")]
	public float flowCycle = 90;

	[Header("Colour")]
	public Gradient colours;
	public Color hazeColour = new(0.55f, 0.45f, 0.9f);
	[Range(0, 2)] public float hazeStrength = 0.6f;
	public float sunIntensity = 1.2f;
	[Range(0, 1)] public float ambient = 0.04f;
	[Range(0, 1)] public float forwardScattering = 0.35f;

	private Texture2D colourRamp;
	private RenderTexture noiseTexture;
	private bool settingsUpToDate;

	public void SetProperties(Material material, float bodyRadius, float liquidRadius)
	{
		EnsureNoise();
		if (!settingsUpToDate || !Application.isPlaying || colourRamp == null)
		{
			CelestialBodyShading.TextureFromGradient(ref colourRamp, 64, colours);
			settingsUpToDate = true;
		}

		// Everything is expressed in units of the body radius so the look doesn't change when the body is scaled
		material.SetFloat("liquidRadius01", liquidRadius / bodyRadius);
		material.SetFloat("gasRadius01", 1 + gasScale);
		material.SetInt("numSteps", steps);
		material.SetFloat("density", density);
		material.SetFloat("densityFalloff", densityFalloff);
		material.SetFloat("bandCount", bandCount);
		material.SetFloat("bandContrast", bandContrast);
		material.SetFloat("bandTurbulence", bandTurbulence);
		material.SetFloat("noiseScale", noiseScale);
		material.SetFloat("swirlStrength", swirlStrength);
		material.SetFloat("detailStrength", detailStrength);
		material.SetFloat("rotationSpeed", rotationSpeed);
		material.SetFloat("jetSpeed", jetSpeed);
		material.SetFloat("flowCycle", Mathf.Max(1, flowCycle));
		material.SetColor("hazeColour", hazeColour);
		material.SetFloat("hazeStrength", hazeStrength);
		material.SetFloat("sunIntensity", sunIntensity);
		material.SetFloat("ambient", ambient);
		material.SetFloat("forwardScattering", forwardScattering);
		material.SetTexture("_ColourRamp", colourRamp);
		material.SetTexture("_GasNoise", noiseTexture);
		material.SetTexture("_BlueNoise", blueNoise);
	}

	private void EnsureNoise()
	{
		if (noiseTexture != null && noiseTexture.IsCreated() && noiseTexture.width == noiseResolution)
		{
			return;
		}

		if (noiseTexture != null)
		{
			noiseTexture.Release();
		}

		noiseTexture = new RenderTexture(noiseResolution, noiseResolution, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
		{
			dimension = UnityEngine.Rendering.TextureDimension.Tex3D,
			volumeDepth = noiseResolution,
			enableRandomWrite = true,
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Trilinear,
			useMipMap = false,
			name = "Gas Giant Noise"
		};
		noiseTexture.Create();

		noiseCompute.SetTexture(0, "Result", noiseTexture);
		noiseCompute.SetInt("size", noiseResolution);
		noiseCompute.SetInt("seed", 1);
		var groups = Mathf.CeilToInt(noiseResolution / 8f);
		noiseCompute.Dispatch(0, groups, groups, groups);
	}

	private void OnValidate()
	{
		settingsUpToDate = false;
	}

	private void OnDisable()
	{
		if (noiseTexture != null)
		{
			noiseTexture.Release();
		}
	}
}
