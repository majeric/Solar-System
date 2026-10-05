using UnityEngine;
using Random = System.Random;

[CreateAssetMenu(menuName = "Celestial Body/Gas Giant/Gas Giant Settings")]
public class GasGiantSettings : ScriptableObject
{
	private static readonly int BlueNoiseId = Shader.PropertyToID("_BlueNoise");
	private static readonly int ColourRampId = Shader.PropertyToID("_ColourRamp");
	private static readonly int FlowAId = Shader.PropertyToID("_FlowA");
	private static readonly int GasNoiseId = Shader.PropertyToID("_GasNoise");
	private static readonly int AmbientId = Shader.PropertyToID("ambient");
	private static readonly int BandContrastId = Shader.PropertyToID("bandContrast");
	private static readonly int BandCountId = Shader.PropertyToID("bandCount");
	private static readonly int BandTurbulenceId = Shader.PropertyToID("bandTurbulence");
	private static readonly int CloudSeedScaleId = Shader.PropertyToID("cloudSeedScale");
	private static readonly int CloudStepsId = Shader.PropertyToID("cloudSteps");
	private static readonly int ColourNoiseId = Shader.PropertyToID("colourNoise");
	private static readonly int DensityId = Shader.PropertyToID("density");
	private static readonly int DensityFalloffId = Shader.PropertyToID("densityFalloff");
	private static readonly int DetailStrengthId = Shader.PropertyToID("detailStrength");
	private static readonly int FaceId = Shader.PropertyToID("face");
	private static readonly int FineFlowOctavesId = Shader.PropertyToID("fineFlowOctaves");
	private static readonly int FineFlowScaleId = Shader.PropertyToID("fineFlowScale");
	private static readonly int FineFlowSpeedId = Shader.PropertyToID("fineFlowSpeed");
	private static readonly int FineFlowStrengthId = Shader.PropertyToID("fineFlowStrength");
	private static readonly int FlowCycleId = Shader.PropertyToID("flowCycle");
	private static readonly int ForwardScatteringId = Shader.PropertyToID("forwardScattering");
	private static readonly int GasRadius01Id = Shader.PropertyToID("gasRadius01");
	private static readonly int HazeColourId = Shader.PropertyToID("hazeColour");
	private static readonly int HazeStrengthId = Shader.PropertyToID("hazeStrength");
	private static readonly int JetSpeedId = Shader.PropertyToID("jetSpeed");
	private static readonly int JetStrengthId = Shader.PropertyToID("jetStrength");
	private static readonly int LiquidRadius01Id = Shader.PropertyToID("liquidRadius01");
	private static readonly int MultipleScatteringId = Shader.PropertyToID("multipleScattering");
	private static readonly int MurkColourId = Shader.PropertyToID("murkColour");
	private static readonly int MurkDepthId = Shader.PropertyToID("murkDepth");
	private static readonly int NoiseScaleId = Shader.PropertyToID("noiseScale");
	private static readonly int NumStepsId = Shader.PropertyToID("numSteps");
	private static readonly int NumVorticesId = Shader.PropertyToID("numVortices");
	private static readonly int ResolutionId = Shader.PropertyToID("resolution");
	private static readonly int ResultId = Shader.PropertyToID("Result");
	private static readonly int ResultAId = Shader.PropertyToID("ResultA");
	private static readonly int ResultBId = Shader.PropertyToID("ResultB");
	private static readonly int RotationSpeedId = Shader.PropertyToID("rotationSpeed");
	private static readonly int SeedId = Shader.PropertyToID("seed");
	private static readonly int SizeId = Shader.PropertyToID("size");
	private static readonly int SunIntensityId = Shader.PropertyToID("sunIntensity");
	private static readonly int SupersampleId = Shader.PropertyToID("supersample");
	private static readonly int SwirlStrengthId = Shader.PropertyToID("swirlStrength");
	private static readonly int TimeStepId = Shader.PropertyToID("timeStep");
	private static readonly int TurbulenceEvolutionId = Shader.PropertyToID("turbulenceEvolution");
	private static readonly int TurbulenceOctavesId = Shader.PropertyToID("turbulenceOctaves");
	private static readonly int TurbulenceScaleId = Shader.PropertyToID("turbulenceScale");
	private static readonly int TurbulenceStrengthId = Shader.PropertyToID("turbulenceStrength");
	private static readonly int UseFlowBakeId = Shader.PropertyToID("useFlowBake");
	private static readonly int VorticesId = Shader.PropertyToID("vortices");

	public bool enabled = true;
	[Tooltip("Draw the gas envelope. Off for gas giants made of cloud layers: the flow bake still drives the clouds, " +
		"but the gas itself isn't drawn and doesn't dim the clouds or the liquid.")]
	public bool renderEnvelope = true;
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

	[Header("Flow Simulation")]
	[Tooltip("Colour the gas from a baked simulation of how the winds have stirred it (filaments, spirals, storms) " +
		"instead of animated noise. The cloud layer follows the same flow.")]
	public bool useFlowBake;
	public ComputeShader flowCompute;
	[Tooltip("Texels per cube face. Lower while tuning (each change re-bakes), higher for the final look")]
	[Range(128, 2048)] public int flowResolution = 512;
	public int flowSeed = 1;
	[Tooltip("Integration steps through the history (more = smoother spirals, slower bake)")]
	[Range(20, 1000)] public int flowSteps = 300;
	[Tooltip("Backtraces per texel along each axis, averaged to smooth the finest filaments (cost grows with the square)")]
	[Range(1, 4)] public int flowSupersample = 1;
	[Tooltip("Length of the simulated history: longer stretches and winds the colours further")]
	[Range(0.05f, 4)] public float flowDuration = 1;
	[Tooltip("Speed of the alternating east-west jets; the shear between them draws out filaments")]
	[Range(0, 3)] public float flowJetStrength = 1;
	[Range(0, 3)] public float turbulenceStrength = 1;
	[Tooltip("Size of the turbulent eddies (higher = smaller)")]
	[Range(0.5f, 12)] public float turbulenceScale = 3;
	[Range(1, 5)] public int turbulenceOctaves = 3;
	[Tooltip("How quickly the turbulence changes during the history (0 = frozen eddies that trap the gas in cells)")]
	[Range(0, 4)] public float turbulenceEvolution = 0.8f;
	[Range(0, 64)] public int vortexCount = 24;
	[Tooltip("Radius range of the storms, in radians")]
	public Vector2 vortexSize = new(0.03f, 0.1f);
	[Tooltip("Turns a storm makes over the history (small storms spin a little faster)")]
	[Range(0, 10)] public float vortexSpin = 2;
	[Tooltip("One very large storm, like the Great Red Spot")]
	public bool greatSpot = true;
	[Range(0, 1)] public float colourNoise = 0.2f;
	[Tooltip("Fraction of the history the cloud shapes follow: short keeps them puffy, long stretches them into streaks")]
	[Range(0, 1)] public float cloudHistory = 0.15f;
	[Tooltip("Size of the cloud patches seeded at the start of the cloud history (higher = smaller)")]
	public float cloudSeedScale = 5;
	[Tooltip("Close-up detail: size of the largest fine eddies traced per pixel, in bake texels")]
	[Range(1, 16)] public float fineFlowTexels = 4;
	[Tooltip("Close-up detail: how far the gas is carried through the fine eddies (0 = off)")]
	[Range(0, 4)] public float fineFlowStrength;
	[Tooltip("Close-up detail: number of ever-finer octaves that fade in as the camera approaches")]
	[Range(0, 6)] public int fineFlowOctaves = 4;
	[Tooltip("Close-up detail: how quickly the fine eddies change")]
	public float fineFlowSpeed = 0.02f;

	[Header("Colour")]
	public Gradient colours;
	public Color hazeColour = new(0.55f, 0.45f, 0.9f);
	[Range(0, 2)] public float hazeStrength = 0.6f;
	public float sunIntensity = 1.2f;
	[Range(0, 1)] public float ambient = 0.04f;
	[Range(0, 1)] public float forwardScattering = 0.35f;
	[Tooltip("Soft, many-times-scattered sunlight that filters much deeper into the gas than the direct beam " +
		"(and lights the liquid below a little)")]
	[Range(0, 1)] public float multipleScattering = 0.2f;
	[Tooltip("Optical depth (below the visible deck) over which the band pattern blends into one uniform murk colour")]
	[Range(0.1f, 20)] public float murkDepth = 4;

	/// Average colour of the gas, which it mixes into at depth
	public Color MurkColour
	{
		get
		{
			Color sum = Color.black;
			for (int i = 0; i < 16; i++)
			{
				sum += colours.Evaluate(i / 15f);
			}

			return sum / 16;
		}
	}

	private Texture2D colourRamp;
	private RenderTexture flowA;
	private RenderTexture flowB;
	private bool flowUpToDate;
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
		material.SetFloat(LiquidRadius01Id, liquidRadius / bodyRadius);
		material.SetFloat(GasRadius01Id, 1 + gasScale);
		material.SetInt(NumStepsId, steps);
		material.SetFloat(DensityId, density);
		material.SetFloat(DensityFalloffId, densityFalloff);
		material.SetFloat(BandCountId, bandCount);
		material.SetFloat(BandContrastId, bandContrast);
		material.SetFloat(BandTurbulenceId, bandTurbulence);
		material.SetFloat(NoiseScaleId, noiseScale);
		material.SetFloat(SwirlStrengthId, swirlStrength);
		material.SetFloat(DetailStrengthId, detailStrength);
		material.SetFloat(RotationSpeedId, rotationSpeed);
		material.SetFloat(JetSpeedId, jetSpeed);
		material.SetFloat(FlowCycleId, Mathf.Max(1, flowCycle));
		material.SetColor(HazeColourId, hazeColour);
		material.SetFloat(HazeStrengthId, hazeStrength);
		material.SetFloat(SunIntensityId, sunIntensity);
		material.SetFloat(AmbientId, ambient);
		material.SetFloat(ForwardScatteringId, forwardScattering);
		material.SetFloat(MultipleScatteringId, multipleScattering);
		material.SetFloat(MurkDepthId, murkDepth);
		material.SetColor(MurkColourId, MurkColour);
		material.SetTexture(ColourRampId, colourRamp);
		material.SetTexture(GasNoiseId, noiseTexture);
		material.SetTexture(BlueNoiseId, blueNoise);

		bool flow = FlowReady;
		material.SetFloat(UseFlowBakeId, flow ? 1 : 0);
		if (flow)
		{
			material.SetTexture(FlowAId, flowA);
			// A cube face spans 2 units of the face plane, about 2/resolution radians per texel at its centre
			material.SetFloat(FineFlowScaleId, flowResolution / (2 * Mathf.Max(fineFlowTexels, 0.5f)));
			material.SetFloat(FineFlowStrengthId, fineFlowStrength);
			material.SetInt(FineFlowOctavesId, fineFlowStrength > 0 ? fineFlowOctaves : 0);
			material.SetFloat(FineFlowSpeedId, fineFlowSpeed);
		}
	}

	/// Whether the baked flow is in use (baking it first if needed)
	public bool FlowReady
	{
		get
		{
			if (!useFlowBake || !flowCompute)
			{
				return false;
			}

			if (!flowUpToDate || flowA == null || !flowA.IsCreated() || flowA.width != flowResolution)
			{
				BakeFlow();
			}

			return true;
		}
	}

	/// rgb = colour, a = cloud tracer
	public RenderTexture FlowA => flowA;

	/// xyz = where the gas was a short time ago (for bending the cloud noise along the flow), w = storm cores
	public RenderTexture FlowB => flowB;

	public void BakeFlow()
	{
		// Half floats: 8 bits quantise the colour coordinate into visible terraces along the fine filaments
		CreateFlowTexture(ref flowA, RenderTextureFormat.ARGBHalf, "Gas Flow Colour");
		CreateFlowTexture(ref flowB, RenderTextureFormat.ARGBHalf, "Gas Flow Origin");

		Vortex[] vortices = MakeVortices();
		ComputeBuffer buffer = new ComputeBuffer(Mathf.Max(1, vortices.Length), sizeof(float) * 6);
		buffer.SetData(vortices.Length > 0 ? vortices : new Vortex[1]);

		int steps = Mathf.Max(1, flowSteps);
		flowCompute.SetTexture(0, ResultAId, flowA);
		flowCompute.SetTexture(0, ResultBId, flowB);
		flowCompute.SetBuffer(0, VorticesId, buffer);
		flowCompute.SetInt(ResolutionId, flowResolution);
		flowCompute.SetInt(SeedId, flowSeed);
		flowCompute.SetInt(NumStepsId, steps);
		flowCompute.SetInt(SupersampleId, Mathf.Clamp(flowSupersample, 1, 4));
		CelestialBodyShading.TextureFromGradient(ref colourRamp, 64, colours);
		flowCompute.SetTexture(0, ColourRampId, colourRamp);
		flowCompute.SetInt(CloudStepsId, Mathf.RoundToInt(steps * cloudHistory));
		flowCompute.SetFloat(TimeStepId, flowDuration / steps);
		flowCompute.SetFloat(BandCountId, bandCount);
		flowCompute.SetFloat(BandContrastId, bandContrast);
		flowCompute.SetFloat(JetStrengthId, flowJetStrength);
		flowCompute.SetFloat(TurbulenceStrengthId, turbulenceStrength);
		flowCompute.SetFloat(TurbulenceScaleId, turbulenceScale);
		flowCompute.SetInt(TurbulenceOctavesId, turbulenceOctaves);
		flowCompute.SetFloat(TurbulenceEvolutionId, turbulenceEvolution);
		flowCompute.SetInt(NumVorticesId, vortices.Length);
		flowCompute.SetFloat(ColourNoiseId, colourNoise);
		flowCompute.SetFloat(CloudSeedScaleId, cloudSeedScale);

		// One face per dispatch keeps each GPU submission short
		int groups = Mathf.CeilToInt(flowResolution / 8f);
		for (int face = 0; face < 6; face++)
		{
			flowCompute.SetInt(FaceId, face);
			flowCompute.Dispatch(0, groups, groups, 1);
		}

		buffer.Release();
		flowUpToDate = true;
	}

	/// Read only by the flow compute shader, so its layout must match the shader's struct
	[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
	private struct Vortex
	{
		public Vector3 centre;
		public float radius;
		public float strength;
		public float dye;
	}

	// Storms scattered through the bands, spinning with the shear between the jets around them
	private Vortex[] MakeVortices()
	{
		Random random = new Random(flowSeed);
		int count = vortexCount + (greatSpot ? 1 : 0);
		Vortex[] result = new Vortex[count];
		for (int k = 0; k < count; k++)
		{
			bool big = greatSpot && k == 0;
			float lat = big ? -0.38f : ((float)random.NextDouble() * 2 - 1) * 0.85f;
			float lon = (float)random.NextDouble() * Mathf.PI * 2;
			float c = Mathf.Sqrt(1 - lat * lat);
			float r = (float)random.NextDouble();
			float radius = big ? vortexSize.y * 2.2f : Mathf.Lerp(vortexSize.x, vortexSize.y, r * r);
			int shearSign = Mathf.Sin(lat * bandCount * Mathf.PI) >= 0 ? 1 : -1;
			float turns = vortexSpin * Mathf.Lerp(0.6f, 1.4f, (float)random.NextDouble()) * Mathf.Sqrt(Mathf.Max(vortexSize.y, 1e-4f) / radius);
			// A stream-function bump of amplitude s spins at about 0.86 s / r at its fastest radius
			float speed = turns * Mathf.PI * 2 * radius / Mathf.Max(flowDuration, 1e-3f);
			result[k] = new Vortex
			{
				centre = new Vector3(c * Mathf.Cos(lon), lat, c * Mathf.Sin(lon)),
				radius = radius,
				strength = shearSign * speed * radius / 0.86f,
				dye = big ? 0.85f : random.NextDouble() > 0.5 ? 0.98f : 0.1f
			};
		}

		return result;
	}

	private void CreateFlowTexture(ref RenderTexture texture, RenderTextureFormat format, string name)
	{
		if (texture != null && texture.IsCreated() && texture.width == flowResolution && texture.format == format)
		{
			return;
		}

		if (texture != null)
		{
			texture.Release();
		}

		texture = new RenderTexture(flowResolution, flowResolution, 0, format, RenderTextureReadWrite.Linear)
		{
			dimension = UnityEngine.Rendering.TextureDimension.Tex2DArray,
			volumeDepth = 6,
			enableRandomWrite = true,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear,
			useMipMap = false,
			name = name,
			hideFlags = HideFlags.DontSave
		};
		texture.Create();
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

		noiseCompute.SetTexture(0, ResultId, noiseTexture);
		noiseCompute.SetInt(SizeId, noiseResolution);
		noiseCompute.SetInt(SeedId, 1);
		int groups = Mathf.CeilToInt(noiseResolution / 8f);
		noiseCompute.Dispatch(0, groups, groups, groups);
	}

	private void OnValidate()
	{
		settingsUpToDate = false;
		flowUpToDate = false;
	}

	private void OnDisable()
	{
		if (flowA != null)
		{
			flowA.Release();
		}

		if (flowB != null)
		{
			flowB.Release();
		}

		if (noiseTexture != null)
		{
			noiseTexture.Release();
		}
	}
}
