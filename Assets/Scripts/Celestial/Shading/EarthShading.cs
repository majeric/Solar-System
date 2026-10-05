using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Earth-Like/Earth Shading")]
public class EarthShading : CelestialBodyShading
{
	private static readonly int FlatHighAId = Shader.PropertyToID("_FlatHighA");
	private static readonly int FlatHighBId = Shader.PropertyToID("_FlatHighB");
	private static readonly int FlatLowAId = Shader.PropertyToID("_FlatLowA");
	private static readonly int FlatLowBId = Shader.PropertyToID("_FlatLowB");
	private static readonly int ShoreHighId = Shader.PropertyToID("_ShoreHigh");
	private static readonly int ShoreLowId = Shader.PropertyToID("_ShoreLow");
	private static readonly int SteepHighId = Shader.PropertyToID("_SteepHigh");
	private static readonly int SteepLowId = Shader.PropertyToID("_SteepLow");
	private static readonly int BodyScaleId = Shader.PropertyToID("bodyScale");
	private static readonly int HeightMinMaxId = Shader.PropertyToID("heightMinMax");
	private static readonly int OceanLevelId = Shader.PropertyToID("oceanLevel");

	public EarthColours customizedCols;
	public EarthColours randomizedCols;

	[Header("Shading Data")] public SimpleNoiseSettings detailWarpNoise;
	public SimpleNoiseSettings detailNoise;
	public SimpleNoiseSettings largeNoise;
	public SimpleNoiseSettings smallNoise;

	public override void SetTerrainProperties(Material material, Vector2 heightMinMax, float bodyScale)
	{
		material.SetVector(HeightMinMaxId, heightMinMax);
		material.SetFloat(OceanLevelId, oceanLevel);
		material.SetFloat(BodyScaleId, bodyScale);

		if (randomize)
		{
			SetRandomColours();
			ApplyColours(material, randomizedCols);
		}
		else
		{
			ApplyColours(material, customizedCols);
		}
	}

	private void ApplyColours(Material material, EarthColours colours)
	{
		material.SetColor(ShoreLowId, colours.shoreColLow);
		material.SetColor(ShoreHighId, colours.shoreColHigh);

		material.SetColor(FlatLowAId, colours.flatColLowA);
		material.SetColor(FlatHighAId, colours.flatColHighA);

		material.SetColor(FlatLowBId, colours.flatColLowB);
		material.SetColor(FlatHighBId, colours.flatColHighB);

		material.SetColor(SteepLowId, colours.steepLow);
		material.SetColor(SteepHighId, colours.steepHigh);
	}

	private void SetRandomColours()
	{
		PRNG random = new PRNG(seed);
		//randomizedCols.shoreCol = ColourHelper.Random (random, 0.3f, 0.7f, 0.4f, 0.8f);
		randomizedCols.flatColLowA = ColourHelper.Random(random, 0.45f, 0.6f, 0.7f, 0.8f);
		randomizedCols.flatColHighA = ColourHelper.TweakHSV(randomizedCols.flatColLowA, random.SignedValue() * 0.2f, random.SignedValue() * 0.15f, random.Range(-0.25f, -0.2f));

		randomizedCols.flatColLowB = ColourHelper.Random(random, 0.45f, 0.6f, 0.7f, 0.8f);
		randomizedCols.flatColHighB = ColourHelper.TweakHSV(randomizedCols.flatColLowB, random.SignedValue() * 0.2f, random.SignedValue() * 0.15f, random.Range(-0.25f, -0.2f));

		randomizedCols.shoreColLow = ColourHelper.Random(random, 0.2f, 0.3f, 0.9f, 1);
		randomizedCols.shoreColHigh = ColourHelper.TweakHSV(randomizedCols.shoreColLow, random.SignedValue() * 0.2f, random.SignedValue() * 0.2f, random.Range(-0.3f, -0.2f));

		randomizedCols.steepLow = ColourHelper.Random(random, 0.3f, 0.7f, 0.4f, 0.6f);
		randomizedCols.steepHigh = ColourHelper.TweakHSV(randomizedCols.steepLow, random.SignedValue() * 0.2f, random.SignedValue() * 0.2f, random.Range(-0.35f, -0.2f));
	}

	protected override void SetShadingDataComputeProperties()
	{
		PRNG random = new PRNG(seed);
		detailNoise.SetComputeValues(shadingDataCompute, random, "_detail");
		detailWarpNoise.SetComputeValues(shadingDataCompute, random, "_detailWarp");
		largeNoise.SetComputeValues(shadingDataCompute, random, "_large");
		smallNoise.SetComputeValues(shadingDataCompute, random, "_small");
	}

	[System.Serializable]
	public struct EarthColours
	{
		public Color shoreColLow;
		public Color shoreColHigh;
		public Color flatColLowA;
		public Color flatColHighA;
		public Color flatColLowB;
		public Color flatColHighB;

		public Color steepLow;
		public Color steepHigh;
	}
}