using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Shapes/Alien")]
public class AlienShape : CelestialBodyShape
{
	private static readonly int MountainBlendId = Shader.PropertyToID("mountainBlend");
	private static readonly int OceanDepthMultiplierId = Shader.PropertyToID("oceanDepthMultiplier");
	private static readonly int OceanFloorDepthId = Shader.PropertyToID("oceanFloorDepth");
	private static readonly int OceanFloorSmoothingId = Shader.PropertyToID("oceanFloorSmoothing");
	private static readonly int ParamsId = Shader.PropertyToID("params");

	[Header("Continent settings")] public float oceanDepthMultiplier = 5;
	public float oceanFloorDepth = 1.5f;
	public float oceanFloorSmoothing = 0.5f;

	public float mountainBlend = 1.2f; // Determines how smoothly the base of mountains blends into the terrain

	[Header("Noise settings")] public SimpleNoiseSettings continentNoise;
	public SimpleNoiseSettings maskNoise;
	public SimpleNoiseSettings warpNoise;
	public RidgeNoiseSettings ridgeNoise;
	public CraterSettings craterSettings;
	public Vector4 testParams;

	protected override void SetShapeData()
	{
		PRNG prng = new PRNG(seed);
		continentNoise.SetComputeValues(heightMapCompute, prng, "_continents");
		ridgeNoise.SetComputeValues(heightMapCompute, prng, "_mountains");
		maskNoise.SetComputeValues(heightMapCompute, prng, "_mask");
		warpNoise.SetComputeValues(heightMapCompute, prng, "_warp");
		craterSettings.SetComputeValues(heightMapCompute, seed);

		heightMapCompute.SetFloat(OceanDepthMultiplierId, oceanDepthMultiplier);
		heightMapCompute.SetFloat(OceanFloorDepthId, oceanFloorDepth);
		heightMapCompute.SetFloat(OceanFloorSmoothingId, oceanFloorSmoothing);
		heightMapCompute.SetFloat(MountainBlendId, mountainBlend);
		heightMapCompute.SetVector(ParamsId, testParams);
	}

	public override void ReleaseBuffers()
	{
		base.ReleaseBuffers();
		craterSettings.ReleaseBuffers();
	}
}