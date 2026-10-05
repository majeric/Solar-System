using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Textures/Noise")]
public class NoiseGenerator : TextureGenerator
{
	private static readonly int MinMaxId = Shader.PropertyToID("minMax");
	private static readonly int OffsetId = Shader.PropertyToID("offset");
	private static readonly int ResolutionId = Shader.PropertyToID("resolution");
	private static readonly int ResultId = Shader.PropertyToID("Result");
	private static readonly int ValueFloorId = Shader.PropertyToID("valueFloor");

	public SimpleNoiseSettings noiseSettings;
	public SimpleNoiseSettings warpNoiseSettings;
	[Range(0, 1)] public float valueFloor;
	public bool normalize;
	private ComputeBuffer minMaxBuffer;

	protected override void Run()
	{
		PRNG prng = new PRNG(seed);
		Vector4 offset = new Vector4(prng.Value(), prng.Value(), prng.Value(), prng.Value()) * 10;

		ComputeHelper.CreateStructuredBuffer<int>(ref minMaxBuffer, 2);
		minMaxBuffer.SetData(new[] { int.MaxValue, 0 });
		compute.SetBuffer(0, MinMaxId, minMaxBuffer);
		compute.SetBuffer(1, MinMaxId, minMaxBuffer);

		int threadGroupSize = ComputeHelper.GetThreadGroupSizes(compute).x;
		int numThreadGroups = Mathf.CeilToInt((float)textureSize / threadGroupSize);
		compute.SetVector(OffsetId, offset);
		compute.SetTexture(0, ResultId, renderTexture);
		noiseSettings.SetComputeValues(compute, prng, "_simple");
		warpNoiseSettings.SetComputeValues(compute, prng, "_warp");

		compute.SetInt(ResolutionId, (int)textureSize);
		compute.SetFloat(ValueFloorId, valueFloor);
		compute.Dispatch(0, numThreadGroups, numThreadGroups, 1);

		// Normalize
		if (normalize)
		{
			compute.SetTexture(1, ResultId, renderTexture);
			compute.Dispatch(1, numThreadGroups, numThreadGroups, 1);
		}

		ComputeHelper.Release(minMaxBuffer);
	}
}