using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Moat/Moat Shape")]
public class MoatShape : CelestialBodyShape
{
	private static readonly int ContinentFlatnessId = Shader.PropertyToID("continentFlatness");
	private static readonly int ContinentLevelId = Shader.PropertyToID("continentLevel");
	private static readonly int MaskMinMaxId = Shader.PropertyToID("maskMinMax");
	private static readonly int MountainBlendId = Shader.PropertyToID("mountainBlend");
	private static readonly int MountainSmoothingId = Shader.PropertyToID("mountainSmoothing");
	private static readonly int ParamsId = Shader.PropertyToID("params");
	private static readonly int ShoreSteepnessId = Shader.PropertyToID("shoreSteepness");

	[Header("Continent settings")] public float shoreSteepness = 4;
	public float continentLevel = -0.05f;
	public float continentFlatness = 0.27f;

	[Header("Mountain settings")] public float mountainSmoothing = 1f; // Reduces excessive jaggedness of mountains in some regions
	public float mountainBlend = 1; // Determines how smoothly the base of mountains blends into the terrain
	public Vector2 maskMinMax = new(0.35f, 0.5f);

	[Header("Noise settings")] public SimpleNoiseSettings continentNoise;
	public CraterSettings craterSettings;

	public Vector4 testParams;

	protected override void SetShapeData()
	{
		PRNG prng = new PRNG(seed);
		continentNoise.SetComputeValues(heightMapCompute, prng, "_continents");
		craterSettings.SetComputeValues(heightMapCompute, seed);

		heightMapCompute.SetFloat(ShoreSteepnessId, shoreSteepness);
		heightMapCompute.SetFloat(ContinentFlatnessId, continentFlatness);
		heightMapCompute.SetFloat(ContinentLevelId, continentLevel);
		heightMapCompute.SetFloat(MountainSmoothingId, mountainSmoothing);
		heightMapCompute.SetFloat(MountainBlendId, mountainBlend);
		heightMapCompute.SetVector(MaskMinMaxId, maskMinMax);
		heightMapCompute.SetVector(ParamsId, testParams);
	}

	public override void ReleaseBuffers()
	{
		base.ReleaseBuffers();
		craterSettings.ReleaseBuffers();
	}
}