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
	private static readonly int BiomeLatitudeId = Shader.PropertyToID("_BiomeLatitude");
	private static readonly int BiomeBlendId = Shader.PropertyToID("_BiomeBlend");
	private static readonly int BiomeNoiseId = Shader.PropertyToID("_BiomeNoise");
	private static readonly int FlatLowCId = Shader.PropertyToID("_FlatLowC");
	private static readonly int FlatHighCId = Shader.PropertyToID("_FlatHighC");
	private static readonly int RainBaseId = Shader.PropertyToID("_RainBase");
	private static readonly int RainEquatorWidthId = Shader.PropertyToID("_RainEquatorWidth");
	private static readonly int RainFrontLatitudeId = Shader.PropertyToID("_RainFrontLatitude");
	private static readonly int RainFrontWidthId = Shader.PropertyToID("_RainFrontWidth");
	private static readonly int DryStrengthId = Shader.PropertyToID("_DryStrength");
	private static readonly int DryNoiseId = Shader.PropertyToID("_DryNoise");
	private static readonly int CoastMapId = Shader.PropertyToID("_CoastMap");
	private static readonly int HasCoastMapId = Shader.PropertyToID("_HasCoastMap");
	private static readonly int CoastReachId = Shader.PropertyToID("_CoastReach");
	private static readonly int CoastDampId = Shader.PropertyToID("_CoastDamp");

	public EarthColours customizedCols;
	public EarthColours randomizedCols;

	[Header("Biomes")]
	[Tooltip("Latitude at the middle of the change from the warm palette (A) to the cold one (B), in degrees, so " +
	         "the open ground reads as its region: lush near the equator, tundra towards the poles")]
	[Range(0, 90)] public float biomeLatitude = 55;
	[Tooltip("How many degrees of latitude the two palettes blend across, so the change is a band and not a line")]
	[Range(1, 45)] public float biomeBlend = 18;
	[Tooltip("How much the terrain noise wobbles that band, so it does not read as a clean ring round the planet")]
	[Range(0, 0.5f)] public float biomeNoise = 0.12f;

	[Header("Rainfall")]
	[Tooltip("Air rises and rains at the equator and again at the polar front, and sinks dry between them and over " +
	         "the poles. That belt of sinking air is where Earth keeps its great deserts. How much rain the driest " +
	         "latitude still gets (0 bone dry .. 1 as wet as the equator)")]
	[Range(0, 1)] public float rainFloor = 0.1f;
	[Tooltip("How many degrees of latitude the equator's rain belt reaches either side")]
	[Range(5, 40)] public float rainEquatorWidth = 18;
	[Tooltip("Latitude of the second rain belt, where warm and polar air meet (degrees)")]
	[Range(35, 75)] public float rainFrontLatitude = 58;
	[Tooltip("How many degrees of latitude that second belt reaches either side")]
	[Range(5, 40)] public float rainFrontWidth = 16;
	[Tooltip("How far the dry palette (C) takes over where there is no rain. 0 leaves the ground lush everywhere")]
	[Range(0, 1)] public float dryStrength = 1;
	[Tooltip("How much the terrain noise breaks up the dry belt's edge, so the desert is not a clean band")]
	[Range(0, 0.5f)] public float dryNoise = 0.1f;

	[Header("Coast")]
	[Tooltip("How far every place lies from the sea (m), baked over the planet's own grid: the six cube-sphere " +
	         "faces laid out in a row, a texel a cell (HumbleAbode's CoastMapBaker). Without it the ground reads " +
	         "its latitude alone, so a dry belt is dry to its shores")]
	public Texture2D coastMap;
	[Tooltip("How far inland the sea's damp reaches (m, the distance for it to fall to about a third). Match " +
	         "ClimateSettings.coastReach, which the plants read, or the ground and its plants will disagree. It is " +
	         "scaled to the planet: on a small world every place is near the sea, so Earth's own continentality " +
	         "would leave a dry belt no desert")]
	public float coastReach = 200;
	[Tooltip("How wet the sea can make the shore whatever the latitude brings (0 none .. 1 soaking), so a coast " +
	         "stays green inside the dry belt while the interior goes to sand. Match ClimateSettings.coastDamp")]
	[Range(0, 1)] public float coastDamp = 0.6f;

	[Header("Shading Data")] public SimpleNoiseSettings detailWarpNoise;
	public SimpleNoiseSettings detailNoise;
	public SimpleNoiseSettings largeNoise;
	public SimpleNoiseSettings smallNoise;

	public override void SetTerrainProperties(Material material, Vector2 heightMinMax, float bodyScale)
	{
		material.SetVector(HeightMinMaxId, heightMinMax);
		material.SetFloat(OceanLevelId, oceanLevel);
		material.SetFloat(BodyScaleId, bodyScale);

		// In sines, because the shader has the latitude as abs(normalize(position).y) rather than as an angle, and
		// its Blend takes the middle of the band and its full width
		float half = biomeBlend / 2;
		float lower = Mathf.Sin(Mathf.Max(0, biomeLatitude - half) * Mathf.Deg2Rad);
		float upper = Mathf.Sin(Mathf.Min(90, biomeLatitude + half) * Mathf.Deg2Rad);
		material.SetFloat(BiomeLatitudeId, (lower + upper) / 2);
		material.SetFloat(BiomeBlendId, Mathf.Max(0.001f, upper - lower));
		material.SetFloat(BiomeNoiseId, biomeNoise);

		material.SetFloat(RainBaseId, rainFloor);
		material.SetFloat(RainEquatorWidthId, rainEquatorWidth);
		material.SetFloat(RainFrontLatitudeId, rainFrontLatitude);
		material.SetFloat(RainFrontWidthId, rainFrontWidth);
		material.SetFloat(DryStrengthId, dryStrength);
		material.SetFloat(DryNoiseId, dryNoise);

		// Without a baked field the shader must not read the texture at all: an unset one samples black, which would
		// put every place on the shore and leave the whole planet lush
		material.SetFloat(HasCoastMapId, coastMap ? 1 : 0);
		if (coastMap)
		{
			material.SetTexture(CoastMapId, coastMap);
		}
		material.SetFloat(CoastReachId, coastReach);
		material.SetFloat(CoastDampId, coastDamp);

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

		material.SetColor(FlatLowCId, colours.flatColLowC);
		material.SetColor(FlatHighCId, colours.flatColHighC);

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

		randomizedCols.flatColLowC = ColourHelper.Random(random, 0.08f, 0.15f, 0.35f, 0.55f);
		randomizedCols.flatColHighC = ColourHelper.TweakHSV(randomizedCols.flatColLowC, random.SignedValue() * 0.1f, random.SignedValue() * 0.15f, random.Range(-0.25f, -0.2f));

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
		/// The warm palette, low ground then high: what the open ground looks like near the equator
		public Color flatColLowA;
		public Color flatColHighA;
		/// The cold palette, low then high: what it looks like towards the poles (biomeLatitude says where)
		public Color flatColLowB;
		public Color flatColHighB;
		/// The dry palette, low then high: warm ground the circulation brings no rain to, near 30 degrees
		public Color flatColLowC;
		public Color flatColHighC;

		public Color steepLow;
		public Color steepHigh;
	}
}