using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Shapes/Shattered")]
public class ShatteredShape : CelestialBodyShape
{
	private static readonly int ParamsId = Shader.PropertyToID("params");
	private static readonly int PlateauHeightId = Shader.PropertyToID("plateauHeight");
	private static readonly int PlateauSmoothingId = Shader.PropertyToID("plateauSmoothing");

	[Header("Noise settings")] public float plateauHeight;
	public float plateauSmoothing;
	public SimpleNoiseSettings continentNoise;
	public SimpleNoiseSettings warpNoise;
	public RidgeNoiseSettings ridgeNoise;
	public RidgeNoiseSettings ridgeNoise2;
	public CraterSettings craterSettings;
	public Vector4 testParams;

	protected override void SetShapeData()
	{
		PRNG prng = new PRNG(seed);
		continentNoise.SetComputeValues(heightMapCompute, prng, "_continents");
		ridgeNoise.SetComputeValues(heightMapCompute, prng, "_mountains");
		ridgeNoise2.SetComputeValues(heightMapCompute, prng, "_mountains2");
		warpNoise.SetComputeValues(heightMapCompute, prng, "_warp");
		craterSettings.SetComputeValues(heightMapCompute, seed);

		heightMapCompute.SetFloat(PlateauHeightId, plateauHeight);
		heightMapCompute.SetFloat(PlateauSmoothingId, plateauSmoothing);
		heightMapCompute.SetVector(ParamsId, testParams);
	}

	public override void ReleaseBuffers()
	{
		base.ReleaseBuffers();
		craterSettings.ReleaseBuffers();
	}
}