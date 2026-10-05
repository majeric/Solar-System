using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Alein/Alien Shading")]
public class AlienShading : CelestialBodyShading
{
	private static readonly int FlatColAId = Shader.PropertyToID("_FlatColA");
	private static readonly int FlatColA2Id = Shader.PropertyToID("_FlatColA2");
	private static readonly int FlatColBId = Shader.PropertyToID("_FlatColB");
	private static readonly int FlatColB2Id = Shader.PropertyToID("_FlatColB2");
	private static readonly int ShoreColId = Shader.PropertyToID("_ShoreCol");
	private static readonly int SteepColAId = Shader.PropertyToID("_SteepColA");
	private static readonly int SteepColBId = Shader.PropertyToID("_SteepColB");
	private static readonly int BodyScaleId = Shader.PropertyToID("bodyScale");
	private static readonly int HeightMinMaxId = Shader.PropertyToID("heightMinMax");
	private static readonly int OceanLevelId = Shader.PropertyToID("oceanLevel");

	public AlienColours customizedCols;
	public AlienColours randomizedCols;

	[Header("Shading Data")] public SimpleNoiseSettings detailWarpNoise;
	public SimpleNoiseSettings detailNoise;
	public SimpleNoiseSettings largeNoise;
	public SimpleNoiseSettings smallNoise;

	public SimpleNoiseSettings noise2;
	public SimpleNoiseSettings warp2;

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

	private void ApplyColours(Material material, AlienColours colours)
	{
		material.SetColor(ShoreColId, colours.shoreCol);
		material.SetColor(FlatColAId, colours.flatColA1);
		material.SetColor(FlatColA2Id, colours.flatColA2);
		material.SetColor(FlatColBId, colours.flatColB1);
		material.SetColor(FlatColB2Id, colours.flatColB2);
		material.SetColor(SteepColAId, colours.steepColA);
		material.SetColor(SteepColBId, colours.steepColB);
	}

	private void SetRandomColours()
	{
		PRNG random = new PRNG(seed);
		randomizedCols.shoreCol = ColourHelper.Random(random, 0.3f, 0.7f, 0.4f, 0.8f);
		randomizedCols.flatColA1 = ColourHelper.RandomSimilar(random, randomizedCols.shoreCol);
		randomizedCols.flatColB1 = ColourHelper.RandomSimilar(random, randomizedCols.flatColA1);

		randomizedCols.flatColA2 = ColourHelper.RandomSimilar(random, randomizedCols.flatColA1);
		randomizedCols.flatColB2 = ColourHelper.RandomSimilar(random, randomizedCols.flatColA2);

		randomizedCols.steepColA = ColourHelper.Random(random, 0.3f, 0.7f, 0.2f, 0.85f);
		randomizedCols.steepColB = ColourHelper.RandomSimilar(random, randomizedCols.steepColA);
	}

	protected override void SetShadingDataComputeProperties()
	{
		PRNG random = new PRNG(seed);
		detailNoise.SetComputeValues(shadingDataCompute, random, "_detail");
		detailWarpNoise.SetComputeValues(shadingDataCompute, random, "_detailWarp");
		largeNoise.SetComputeValues(shadingDataCompute, random, "_large");
		smallNoise.SetComputeValues(shadingDataCompute, random, "_small");

		noise2.SetComputeValues(shadingDataCompute, random, "_noise2");
		warp2.SetComputeValues(shadingDataCompute, random, "_warp2");
	}

	[System.Serializable]
	public struct AlienColours
	{
		public Color shoreCol;
		public Color flatColA1;
		public Color flatColA2;
		public Color flatColB1;
		public Color flatColB2;
		public Color steepColA;
		public Color steepColB;
	}
}