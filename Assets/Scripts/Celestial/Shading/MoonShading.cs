using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Moon/Moon Shading")]
public class MoonShading : CelestialBodyShading
{
	private static readonly int AvgBiomeNoiseDstId = Shader.PropertyToID("_AvgBiomeNoiseDst");
	private static readonly int BiomeBlendStrengthId = Shader.PropertyToID("_BiomeBlendStrength");
	private static readonly int BiomeWarpStrengthId = Shader.PropertyToID("_BiomeWarpStrength");
	private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
	private static readonly int NormalMapFlatId = Shader.PropertyToID("_NormalMapFlat");
	private static readonly int NormalMapSteepId = Shader.PropertyToID("_NormalMapSteep");
	private static readonly int PrimaryColAId = Shader.PropertyToID("_PrimaryColA");
	private static readonly int PrimaryColBId = Shader.PropertyToID("_PrimaryColB");
	private static readonly int RandomBiomeValuesId = Shader.PropertyToID("_RandomBiomeValues");
	private static readonly int SecondaryColAId = Shader.PropertyToID("_SecondaryColA");
	private static readonly int SecondaryColBId = Shader.PropertyToID("_SecondaryColB");
	private static readonly int SmoothnessAId = Shader.PropertyToID("_SmoothnessA");
	private static readonly int SmoothnessBId = Shader.PropertyToID("_SmoothnessB");
	private static readonly int SteepColId = Shader.PropertyToID("_SteepCol");
	private static readonly int BodyScaleId = Shader.PropertyToID("bodyScale");
	private static readonly int HeightMinMaxId = Shader.PropertyToID("heightMinMax");
	private static readonly int NumEjectaCratersId = Shader.PropertyToID("numEjectaCraters");
	private static readonly int NumRandomPointsId = Shader.PropertyToID("numRandomPoints");

	public Color primaryColA = Color.white;
	public Color secondaryColA = Color.black;
	public Color primaryColB = Color.white;
	public Color secondaryColB = Color.black;
	public Color steepCol = Color.black;

	[Header("Shading Data")] public int numBiomePoints = 20;
	public Vector2 radiusMinMax = new(0.02f, 0.1f);

	public SimpleNoiseSettings biomeWarpNoise;
	public SimpleNoiseSettings detailNoise;
	public SimpleNoiseSettings detailWarpNoise;

	[Header("Rays")] [Range(0, 1)] public float candidatePoolSize = 0.2f;
	public int desiredNumCraterRays = 2;
	public int ejectaRaySeed;
	public float ejectaRaysScale = 10;

	[Header("Normal maps")] public Texture2D[] normalMapsFlat;
	public Texture2D[] normalMapsSteep;

	private ComputeBuffer craterBuffer;
	private ComputeBuffer pointBuffer;
	private MoonShape moonShape;

	public override void Initialize(CelestialBodyShape shape)
	{
		base.Initialize(shape);
		moonShape = shape as MoonShape;
	}

	public override void SetTerrainProperties(Material material, Vector2 heightMinMax, float bodyScale)
	{
		material.SetVector(HeightMinMaxId, heightMinMax);
		material.SetFloat(BodyScaleId, bodyScale);

		PRNG prng = new PRNG(seed);

		if (randomize)
		{
			SetColours(prng, material);

			material.SetFloat(SmoothnessAId, Mathf.Lerp(0f, 0.6f, prng.SmallestRandom01(4)));
			material.SetFloat(SmoothnessBId, Mathf.Lerp(0f, 0.6f, prng.SmallestRandom01(4)));
			material.SetFloat(MetallicId, Mathf.Lerp(0f, 0.5f, prng.SmallestRandom01(3)));

			Texture2D randomNormalMapFlat = prng.RandomElement(normalMapsFlat);
			Texture2D randomNormalMapSteep = randomNormalMapFlat;
			int loopSafety = 0;
			while (randomNormalMapSteep == randomNormalMapFlat && loopSafety < 20)
			{
				randomNormalMapSteep = prng.RandomElement(normalMapsSteep);
				loopSafety++;
			}

			material.SetTexture(NormalMapFlatId, randomNormalMapFlat);
			material.SetTexture(NormalMapSteepId, randomNormalMapSteep);

			SetBiomeSettings(prng, material);
		}
		else
		{
			material.SetColor(PrimaryColAId, primaryColA);
			material.SetColor(SecondaryColAId, secondaryColA);
			material.SetColor(PrimaryColBId, primaryColB);
			material.SetColor(SecondaryColBId, secondaryColB);
			material.SetColor(SteepColId, steepCol);
		}

		//
		if (cachedShadingData != null)
		{
			float biomeNoiseSum = 0;
			for (int i = 0; i < cachedShadingData.Length; i++)
			{
				biomeNoiseSum += cachedShadingData[i].w;
			}

			material.SetFloat(AvgBiomeNoiseDstId, biomeNoiseSum / cachedShadingData.Length);
		}
		else
		{
			Debug.LogError("Cached shading noise null");
			material.SetFloat(AvgBiomeNoiseDstId, 5);
		}
	}

	private void SetBiomeSettings(PRNG prng, Material material)
	{
		Vector4 biomeValues = new Vector4(prng.SignedValueBiasExtremes(0.3f), prng.SignedValueBiasExtremes(0.3f) * 0.4f, prng.SignedValueBiasExtremes(0.3f) * 0.3f, prng.SignedValueBiasCentre(0.3f) * .7f);
		material.SetVector(RandomBiomeValuesId, biomeValues);
		float warpStrength = prng.SignedValueBiasCentre(.65f) * 30;
		material.SetFloat(BiomeBlendStrengthId, prng.Range(2f, 12) + Mathf.Abs(warpStrength) / 2);
		material.SetFloat(BiomeWarpStrengthId, warpStrength);
	}

	private void SetColours(PRNG rand, Material material)
	{
		Chance colChance = new Chance(rand);
		Vector3 primaryA_HSV = Vector3.zero;
		Vector3 secondaryA_HSV = Vector3.zero;
		Vector3 primaryB_HSV = Vector3.zero;
		Vector3 secondaryB_HSV = Vector3.zero;

		// One light grey, one dark grey
		if (colChance.Percent(25))
		{
			primaryA_HSV = new Vector3(0, 0, Mathf.Lerp(0.55f, 1, rand.ValueBiasUpper(.4f)));
			secondaryA_HSV = primaryA_HSV + new Vector3(0, 0, rand.SignedValueBiasCentre(0.4f));
			primaryB_HSV = new Vector3(0, 0, Mathf.Lerp(0f, 0.45f, rand.ValueBiasLower(.4f)));
			secondaryB_HSV = primaryB_HSV + new Vector3(0, 0, rand.SignedValueBiasCentre(0.4f));
		}
		// One colour, one grey
		else if (colChance.Percent(25))
		{
			// Pick grey, tending towards either very dark or very light
			float greyValue = rand.ValueBiasExtremes(0.8f);
			primaryA_HSV = new Vector3(0, 0, greyValue);
			secondaryA_HSV = new Vector3(0, 0, greyValue + rand.SignedValueBiasCentre(0.5f) * .3f);
			// If grey is dark, use bright colour, otherwise dark colour
			float colourValue = greyValue < 0.5f ? rand.ValueBiasUpper(0.7f) : rand.ValueBiasLower(0.7f);
			primaryB_HSV = new Vector3(rand.Value(), rand.Range(0.2f, 0.9f), Mathf.Lerp(0.1f, 0.9f, colourValue));
			secondaryB_HSV = primaryB_HSV + rand.JiggleVector3(0.1f, 0.2f, 0.4f);
		}

		// Two similar colours
		else if (colChance.Percent(25))
		{
			primaryA_HSV = new Vector3(rand.Range(0, 1), rand.Range(0.1f, 0.8f), rand.Range(0.2f, 0.8f));
			secondaryA_HSV = primaryA_HSV + rand.JiggleVector3(0.1f, 0.2f, 0.3f);
			primaryB_HSV = new Vector3(primaryA_HSV.x + rand.Range(0.05f, 0.1f), rand.Range(0.1f, 0.8f), rand.Range(0.2f, 0.8f));
			secondaryB_HSV = primaryB_HSV + rand.JiggleVector3(0.1f, 0.2f, 0.3f);
		}

		// Two distinct colours
		else if (colChance.Percent(25))
		{
			primaryA_HSV = new Vector3(rand.Value(), rand.Range(0.2f, 0.9f), rand.Range(0.1f, 0.9f));
			secondaryA_HSV = primaryA_HSV + rand.JiggleVector3(0.1f, 0.2f, 0.3f);
			primaryB_HSV = new Vector3((primaryA_HSV.x + rand.Range(0.2f, 0.8f)) % 1, rand.Range(0.2f, 0.9f), rand.Range(0.1f, 0.9f));
			secondaryB_HSV = primaryB_HSV + rand.JiggleVector3(0.1f, 0.2f, 0.3f);
		}

		material.SetColor(PrimaryColAId, HSVToRGB(primaryA_HSV));
		material.SetColor(SecondaryColAId, HSVToRGB(secondaryA_HSV));
		material.SetColor(PrimaryColBId, HSVToRGB(primaryB_HSV));
		material.SetColor(SecondaryColBId, HSVToRGB(secondaryB_HSV));
	}

	private Color HSVToRGB(Vector3 col)
	{
		return Color.HSVToRGB(Mathf.Clamp01(col.x), Mathf.Clamp01(col.y), Mathf.Clamp01(col.z));
	}

	protected override void SetShadingDataComputeProperties()
	{
		SetCraters(moonShape);
		SetRandomPoints();
		SetShadingNoise();
	}

	private void SetShadingNoise()
	{
		const string biomeWarpNoiseSuffix = "_biomeWarp";
		const string detailWarpNoiseSuffix = "_detailWarp";
		const string detailNoiseSuffix = "_detail";

		PRNG prng = new PRNG(seed);
		PRNG prng2 = new PRNG(seed);
		if (randomize)
		{
			// warp 1
			SimpleNoiseSettings randomizedBiomeWarpNoise = new SimpleNoiseSettings();
			randomizedBiomeWarpNoise.elevation = prng.Range(0.8f, 3f);
			randomizedBiomeWarpNoise.scale = prng.Range(1f, 3f);
			randomizedBiomeWarpNoise.SetComputeValues(shadingDataCompute, prng2, biomeWarpNoiseSuffix);

			// warp 2
			SimpleNoiseSettings randomizedDetailWarpNoise = new SimpleNoiseSettings();
			randomizedDetailWarpNoise.scale = prng.Range(1f, 3f);
			randomizedDetailWarpNoise.elevation = prng.Range(1f, 5f);
			randomizedDetailWarpNoise.SetComputeValues(shadingDataCompute, prng2, detailWarpNoiseSuffix);

			detailNoise.SetComputeValues(shadingDataCompute, prng2, detailNoiseSuffix);
		}
		else
		{
			biomeWarpNoise.SetComputeValues(shadingDataCompute, prng2, biomeWarpNoiseSuffix);
			detailWarpNoise.SetComputeValues(shadingDataCompute, prng2, detailWarpNoiseSuffix);
			detailNoise.SetComputeValues(shadingDataCompute, prng2, detailNoiseSuffix);
		}
	}

	private void SetRandomPoints()
	{
		Random.InitState(seed);

		int randomizedNumPoints = numBiomePoints;
		if (randomize)
		{
			randomizedNumPoints = Random.Range(15, 50);
		}

		Random.InitState(seed);
		Vector4[] randomPoints = new Vector4[randomizedNumPoints];
		for (int i = 0; i < randomPoints.Length; i++)
		{
			Vector3 point = Random.onUnitSphere;
			float radius = Mathf.Lerp(radiusMinMax.x, radiusMinMax.y, Random.value);
			randomPoints[i] = new Vector4(point.x, point.y, point.z, radius);
		}

		ComputeHelper.CreateAndSetBuffer(ref pointBuffer, randomPoints, shadingDataCompute, "points");
		shadingDataCompute.SetInt(NumRandomPointsId, randomPoints.Length);
	}

	// Pick craters to be shaded with radial streaks emanating from them 
	private void SetCraters(MoonShape moonShape)
	{
		PRNG random = new PRNG(ejectaRaySeed);
		//int desiredNumCraterRays = random.Range (5, 15);
		//desiredNumCraterRays = 2;

		// Sort craters from largest to smallest
		List<CraterSettings.Crater> sortedCraters = new List<CraterSettings.Crater>(moonShape.craterSettings.cachedCraters);
		sortedCraters.Sort((a, b) => b.size.CompareTo(a.size));
		int poolSize = Mathf.Clamp((int)((sortedCraters.Count - 1) * candidatePoolSize), 1, sortedCraters.Count);
		sortedCraters = sortedCraters.GetRange(0, poolSize);
		random.Shuffle(sortedCraters);

		// Choose craters
		List<CraterSettings.Crater> chosenCraters = new List<CraterSettings.Crater>();

		for (int i = 0; i < sortedCraters.Count; i++)
		{
			CraterSettings.Crater currentCrater = sortedCraters[i];

			// Reject those which are too close to already chosen craters as the textures may not overlap
			bool overlapsOtherEjecta = false;
			for (int j = 0; j < chosenCraters.Count; j++)
			{
				float dst = (currentCrater.centre - chosenCraters[j].centre).magnitude;
				float ejectaRadiusSum = (currentCrater.size + chosenCraters[j].size) * ejectaRaysScale / 2;

				if (dst < ejectaRadiusSum)
				{
					overlapsOtherEjecta = true;
					break;
				}
			}

			//Debug.DrawRay (currentCrater.centre, currentCrater.centre * 0.2f, (overlapsOtherEjecta) ? Color.red : Color.green);
			if (!overlapsOtherEjecta)
			{
				chosenCraters.Add(currentCrater);
			}

			if (chosenCraters.Count >= desiredNumCraterRays)
			{
				break;
			}
		}

		// Set
		Vector4[] ejectaCraters = new Vector4[chosenCraters.Count];
		for (int i = 0; i < chosenCraters.Count; i++)
		{
			CraterSettings.Crater crater = chosenCraters[i];
			ejectaCraters[i] = new Vector4(crater.centre.x, crater.centre.y, crater.centre.z, crater.size * ejectaRaysScale);
			//CustomDebug.DrawSphere (crater.centre, crater.size * ejectaRaysScale / 2, Color.yellow);
		}

		ComputeHelper.CreateAndSetBuffer(ref craterBuffer, ejectaCraters, shadingDataCompute, "ejectaCraters");
		shadingDataCompute.SetInt(NumEjectaCratersId, chosenCraters.Count);
	}

	public override void ReleaseBuffers()
	{
		base.ReleaseBuffers();
		ComputeHelper.Release(craterBuffer, pointBuffer);
	}
}