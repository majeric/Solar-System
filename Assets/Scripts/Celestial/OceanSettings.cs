using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Ocean")]
public class OceanSettings : ScriptableObject
{
	private static readonly int AlphaMultiplierId = Shader.PropertyToID("alphaMultiplier");
	private static readonly int CrestBendId = Shader.PropertyToID("crestBend");
	private static readonly int DetailScaleId = Shader.PropertyToID("detailScale");
	private static readonly int DetailStrengthId = Shader.PropertyToID("detailStrength");
	private static readonly int FoamColourId = Shader.PropertyToID("foamColour");
	private static readonly int FoamWidthId = Shader.PropertyToID("foamWidth");
	private static readonly int SeaPatchinessId = Shader.PropertyToID("seaPatchiness");
	private static readonly int SeaPatchScaleId = Shader.PropertyToID("seaPatchScale");
	private static readonly int SkyReflectionId = Shader.PropertyToID("skyReflection");
	private static readonly int SurfDepthId = Shader.PropertyToID("surfDepth");
	private static readonly int SurfSpacingId = Shader.PropertyToID("surfSpacing");
	private static readonly int SurfSpeedId = Shader.PropertyToID("surfSpeed");
	private static readonly int SwellLengthId = Shader.PropertyToID("swellLength");
	private static readonly int SwellSteepnessId = Shader.PropertyToID("swellSteepness");
	private static readonly int WaterGravityId = Shader.PropertyToID("waterGravity");
	private static readonly int WaveGroupsId = Shader.PropertyToID("waveGroups");
	private static readonly int ColAId = Shader.PropertyToID("colA");
	private static readonly int ColBId = Shader.PropertyToID("colB");
	private static readonly int DepthDarkeningId = Shader.PropertyToID("depthDarkening");
	private static readonly int DepthMultiplierId = Shader.PropertyToID("depthMultiplier");
	private static readonly int ParamsId = Shader.PropertyToID("params");
	private static readonly int SmoothnessId = Shader.PropertyToID("smoothness");
	private static readonly int SpecularColId = Shader.PropertyToID("specularCol");
	private static readonly int WaveNormalAId = Shader.PropertyToID("waveNormalA");
	private static readonly int ClimateEdgesId = Shader.PropertyToID("climateEdges");
	private static readonly int ClimateWanderId = Shader.PropertyToID("climateWander");
	private static readonly int ClimateWanderScaleId = Shader.PropertyToID("climateWanderScale");
	private static readonly int TropicalShallowId = Shader.PropertyToID("tropicalShallow");
	private static readonly int TropicalDeepId = Shader.PropertyToID("tropicalDeep");
	private static readonly int ColdShallowId = Shader.PropertyToID("coldShallow");
	private static readonly int ColdDeepId = Shader.PropertyToID("coldDeep");

	public float depthMultiplier = 10;
	public float alphaMultiplier = 70;
	public Color colA;
	public Color colB;
	public Color specularCol = Color.white;

	[Header("Colour by climate")]
	[Tooltip("The sea's colour changes with latitude, at the climate's bands: colA and colB stay as the middle latitudes'")]
	public bool climateColours;
	[Tooltip("Shallows in the tropics: turquoise over pale sand")]
	public Color tropicalShallow = new(0.20f, 0.90f, 0.85f);
	[Tooltip("Open sea in the tropics: clear water with little growing in it, a strong blue")]
	public Color tropicalDeep = new(0.02f, 0.22f, 0.55f);
	[Tooltip("Shallows in cold seas")]
	public Color coldShallow = new(0.30f, 0.55f, 0.50f);
	[Tooltip("Open sea in cold latitudes: darker and greener")]
	public Color coldDeep = new(0.05f, 0.16f, 0.17f);

	// The water's surface (WaterSurface.cginc; Majeric, 2026-10-07: "the way the water travels and the way the surface
	// looks is awkward"): travelling waves, fine detail, the sky's reflection, foam and surf
	[Header("Travelling waves")]
	[Min(0.1f)] [Tooltip("The longest wave, in metres (nine shorter ones follow, down to 0.085 of it)")]
	public float swellLength = 24;
	[Range(0, 1)] [Tooltip("How sharp the crests are")]
	public float swellSteepness = 0.5f;
	[Tooltip("How fast waves travel for their length (deep water: speed = sqrt(g * length / 2 pi))")]
	public float waterGravity = 9.81f;
	[Tooltip("The map of fine detail over the waves, in the body's own frame")]
	public Texture2D waveNormalA;
	[Tooltip("The detail map's tile, in metres")]
	public float detailScale = 40;
	[Range(0, 1)] public float detailStrength = 0.45f;
	// Irregular from high up (Majeric, 2026-10-07: "make the bump of the water irregular, because high up it looks too
	// regular"): the wind's rough and calm patches, wave groups and bent crests
	[Tooltip("The size of the rough and calm patches, in metres")]
	public float seaPatchScale = 400;
	[Range(0, 1)] [Tooltip("How much calmer and rougher the patches are than the average")]
	public float seaPatchiness = 0.75f;
	[Range(0, 1)] [Tooltip("How much each wave gathers into groups and fades between them")]
	public float waveGroups = 0.7f;
	[Range(0, 1)] [Tooltip("How much the crests bend and break up")]
	public float crestBend = 0.5f;
	[Header("Reflection and foam")]
	[Range(0, 1)] [Tooltip("How much of the sky's colour the water reflects at grazing angles")]
	public float skyReflection = 0.6f;
	public Color foamColour = new(0.92f, 0.95f, 0.97f, 1);
	[Tooltip("Metres of water depth the shore's foam reaches out to")]
	public float foamWidth = 0.8f;
	[Tooltip("Metres of depth between lines of surf")]
	public float surfSpacing = 1.2f;
	[Tooltip("Surf rolls in over water shallower than this (m)")]
	public float surfDepth = 5;
	[Tooltip("Lines of surf reaching the shore a second")]
	public float surfSpeed = 0.12f;

	//[Header("")]
	[Range(0, 1)] public float smoothness = 0.92f;
	[Tooltip("How quickly everything darkens as the camera goes deeper below the surface (0 = no darkening)")]
	public float depthDarkening;
	public Vector4 testParams;

	/// The latitude colours, for the planets' ocean effect only: the ring's water never reads them
	public void SetClimateProperties(Material material, HumbleAbode.ClimateSettings climate)
	{
		material.SetVector(ClimateEdgesId, climate.bandEdges);
		material.SetFloat(ClimateWanderId, climate.edgeNoise);
		material.SetFloat(ClimateWanderScaleId, climate.planetRadius / Mathf.Max(1, climate.edgeNoiseScale));
		material.SetColor(TropicalShallowId, tropicalShallow);
		material.SetColor(TropicalDeepId, tropicalDeep);
		material.SetColor(ColdShallowId, coldShallow);
		material.SetColor(ColdDeepId, coldDeep);
	}

	public void SetProperties(Material material, int seed, bool randomize)
	{
		material.SetFloat(DepthMultiplierId, depthMultiplier);
		material.SetFloat(AlphaMultiplierId, alphaMultiplier);

		material.SetTexture(WaveNormalAId, waveNormalA);
		material.SetFloat(SmoothnessId, smoothness);
		material.SetFloat(DepthDarkeningId, depthDarkening);
		material.SetVector(ParamsId, testParams);
		material.SetFloat(SwellLengthId, swellLength);
		material.SetFloat(SwellSteepnessId, swellSteepness);
		material.SetFloat(WaterGravityId, waterGravity);
		material.SetFloat(DetailScaleId, detailScale);
		material.SetFloat(DetailStrengthId, detailStrength);
		material.SetFloat(SeaPatchScaleId, seaPatchScale);
		material.SetFloat(SeaPatchinessId, seaPatchiness);
		material.SetFloat(WaveGroupsId, waveGroups);
		material.SetFloat(CrestBendId, crestBend);
		material.SetFloat(SkyReflectionId, skyReflection);
		material.SetColor(FoamColourId, foamColour);
		material.SetFloat(FoamWidthId, foamWidth);
		material.SetFloat(SurfSpacingId, surfSpacing);
		material.SetFloat(SurfDepthId, surfDepth);
		material.SetFloat(SurfSpeedId, surfSpeed);

		if (randomize)
		{
			PRNG random = new PRNG(seed);
			Color randomColA = Color.HSVToRGB(random.Value(), random.Range(0.6f, 0.8f), random.Range(0.65f, 1));
			Color randomColB = ColourHelper.TweakHSV(randomColA, random.SignedValue() * 0.2f, random.SignedValue() * 0.2f, random.Range(-0.5f, -0.4f));

			material.SetColor(ColAId, randomColA);
			material.SetColor(ColBId, randomColB);
			material.SetColor(SpecularColId, Color.white);
		}
		else
		{
			material.SetColor(ColAId, colA);
			material.SetColor(ColBId, colB);
			material.SetColor(SpecularColId, specularCol);
		}
	}
}