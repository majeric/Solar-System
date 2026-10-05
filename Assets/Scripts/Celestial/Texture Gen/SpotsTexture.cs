using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Textures/Spots")]
public class SpotsTexture : TextureGenerator
{
	private static readonly int BackgroundId = Shader.PropertyToID("background");
	private static readonly int BlurSizeId = Shader.PropertyToID("blurSize");
	private static readonly int FadeDstId = Shader.PropertyToID("fadeDst");
	private static readonly int NumSpotsId = Shader.PropertyToID("numSpots");
	private static readonly int ResolutionId = Shader.PropertyToID("resolution");
	private static readonly int ResultId = Shader.PropertyToID("Result");
	private static readonly int SmoothingId = Shader.PropertyToID("smoothing");
	private static readonly int SourceTexId = Shader.PropertyToID("SourceTex");
	private static readonly int TextureSizeId = Shader.PropertyToID("textureSize");

	[Header("Spot Settings")] public float fadeDst = 1;
	public float smoothing;
	[Range(0, 1)] public float background;
	public Layer[] layers;

	public bool blur;
	public ComputeShader blurCompute;
	[Range(1, 20)] public int blurSize = 1;
	public bool invertAlpha;
	public float initialRadius;
	public float radiusMultiplier;

	protected override void Run()
	{
		const float dstScale = 0.001f;
		List<Vector4> spots = new List<Vector4>();
		Random.InitState(seed);

		int layerIndex = 0;
		float currentRadius = initialRadius * dstScale;
		foreach (Layer layer in layers)
		{
			float cellSize = 1f / layer.numCellsPerAxis;
			//float currentRadius = layer.radius * dstScale;
			layerIndex++;
			float alpha = layerIndex / (float)layers.Length;
			if (invertAlpha)
			{
				alpha = 1 - alpha;
			}

			Debug.Log(alpha + "  " + currentRadius);

			for (int x = 0; x < layer.numCellsPerAxis; x++)
			{
				for (int y = 0; y < layer.numCellsPerAxis; y++)
				{
					Vector2 randomOffset = new Vector2(Random.value, Random.value) * cellSize;
					Vector2 cellCorner = new Vector2(x, y) * cellSize;
					Vector2 pos = cellCorner + randomOffset;

					Vector4 spot = new Vector4(pos.x, pos.y, currentRadius, alpha);
					spots.Add(spot);

					// mirror
					float mirrorX = pos.x < .5f ? pos.x + 1 : pos.x - 1;
					float mirrorY = pos.y < .5f ? pos.y + 1 : pos.y - 1;
					float mirrorDstX = Mathf.Min(Mathf.Abs(mirrorX - 1), Mathf.Abs(mirrorX));
					float mirrorDstY = Mathf.Min(Mathf.Abs(mirrorY - 1), Mathf.Abs(mirrorY));

					if (mirrorDstX < currentRadius)
					{
						spots.Add(new Vector4(mirrorX, pos.y, currentRadius, alpha));
					}

					if (mirrorDstY < currentRadius)
					{
						spots.Add(new Vector4(pos.x, mirrorY, currentRadius, alpha));
					}

					if (mirrorDstX < currentRadius && mirrorDstY < currentRadius)
					{
						spots.Add(new Vector4(mirrorX, mirrorY, currentRadius, alpha));
					}
				}
			}

			currentRadius *= radiusMultiplier;
		}

		if (spots.Count > 0)
		{
			ComputeBuffer spotBuffer = ComputeHelper.CreateAndSetBuffer(spots.ToArray(), compute, "spots");

			compute.SetTexture(0, ResultId, renderTexture);
			compute.SetInt(NumSpotsId, spots.Count);
			compute.SetInt(ResolutionId, renderTexture.width);
			compute.SetFloat(FadeDstId, fadeDst * dstScale);
			compute.SetFloat(SmoothingId, smoothing);
			compute.SetFloat(BackgroundId, background);
			ComputeHelper.Run(compute, renderTexture.width, renderTexture.height);

			ComputeHelper.Release(spotBuffer);

			if (blur && blurCompute)
			{
				RenderTexture unblurredTexture = new RenderTexture(renderTexture);
				Graphics.CopyTexture(renderTexture, unblurredTexture);
				blurCompute.SetTexture(0, SourceTexId, unblurredTexture);
				blurCompute.SetTexture(0, ResultId, renderTexture);
				blurCompute.SetInt(BlurSizeId, blurSize);
				blurCompute.SetInt(TextureSizeId, (int)textureSize);
				ComputeHelper.Run(blurCompute, renderTexture.width, renderTexture.height);
				unblurredTexture.Release();
			}
		}
		else
		{
			Debug.Log("No points set in layers");
		}
	}

	[System.Serializable]
	public class Layer
	{
		public int numCellsPerAxis = 10;
		public float radius = 3;
		[Range(0, 1)] public float alpha = 1;
	}
}