using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Terrain from plate tectonics: a few large plates, each continental or oceanic, drifting about their own Euler
/// poles. Continents are whole plates, so land comes in a few large coherent masses; mountains, trenches, island
/// arcs and rifts follow the boundaries, by how the plates on either side move against each other. Lague's noise
/// only warps the boundaries and adds the close-up detail; Lague's moon craters add weathered impacts on top. Heights
/// are set in metres and passed in EarthShape's units (0.01 of the radius, sea level at 0), so the Earth shading and
/// ocean suit it unchanged.
/// </summary>
[CreateAssetMenu(menuName = "Celestial Body/Earth-Like/Tectonic Shape")]
public class TectonicShape : CelestialBodyShape
{
	private const int MaxPlates = 32;
	private const int AreaSamples = 4096;

	private static readonly int NumVerticesId = Shader.PropertyToID("numVertices");
	private static readonly int VerticesId = Shader.PropertyToID("vertices");
	private static readonly int PlateInfoId = Shader.PropertyToID("plateInfo");
	private static readonly int NumPlatesId = Shader.PropertyToID("numPlates");
	private static readonly int PlateCentresId = Shader.PropertyToID("plateCentres");
	private static readonly int PlateMotionId = Shader.PropertyToID("plateMotion");
	private static readonly int ContinentHeightId = Shader.PropertyToID("continentHeight");
	private static readonly int OceanFloorHeightId = Shader.PropertyToID("oceanFloorHeight");
	private static readonly int OceanDepthMultiplierId = Shader.PropertyToID("oceanDepthMultiplier");
	private static readonly int CoastWidthId = Shader.PropertyToID("coastWidth");
	private static readonly int JunctionSmoothingId = Shader.PropertyToID("junctionSmoothing");
	private static readonly int BoundaryWarpId = Shader.PropertyToID("boundaryWarp");
	private static readonly int SpeedScaleId = Shader.PropertyToID("speedScale");
	private static readonly int MountainHeightId = Shader.PropertyToID("mountainHeight");
	private static readonly int MountainWidthId = Shader.PropertyToID("mountainWidth");
	private static readonly int CoastalRangeHeightId = Shader.PropertyToID("coastalRangeHeight");
	private static readonly int IslandArcHeightId = Shader.PropertyToID("islandArcHeight");
	private static readonly int TrenchDepthId = Shader.PropertyToID("trenchDepth");
	private static readonly int TrenchWidthId = Shader.PropertyToID("trenchWidth");
	private static readonly int RiftDepthId = Shader.PropertyToID("riftDepth");
	private static readonly int MidOceanRidgeHeightId = Shader.PropertyToID("midOceanRidgeHeight");
	private static readonly int PlateauFractionId = Shader.PropertyToID("plateauFraction");
	private static readonly int UplandHeightId = Shader.PropertyToID("uplandHeight");
	private static readonly int DetailStrengthId = Shader.PropertyToID("detailStrength");
	private static readonly int RangeShouldersId = Shader.PropertyToID("rangeShoulders");
	private static readonly int SmoothingId = Shader.PropertyToID("smoothing");
	private static readonly int CraterDepthScaleId = Shader.PropertyToID("craterDepthScale");
	private static readonly int RimSteepnessId = Shader.PropertyToID("rimSteepness");
	private static readonly int HeightScaleId = Shader.PropertyToID("heightScale");

	[Header("Plates")]
	[Range(2, MaxPlates)] public int plateCount = 20;
	[Tooltip("Share of the surface on continental plates (the land fraction comes out near this)")]
	[Range(0, 1)] public float landFraction = 0.35f;
	[Tooltip("How far each plate's seed strays from an even spread: 0 gives plates of one size, 1 a mix of large and small")]
	[Range(0, 1)] public float plateJitter = 0.6f;
	[Tooltip("Chance that each further continental plate joins one already chosen, so continents merge into larger masses with ranges along their sutures")]
	[Range(0, 1)] public float continentClumping = 0.3f;
	public SimpleNoiseSettings warpNoise = new() { numLayers = 5, scale = 1.2f, lacunarity = 2.2f, persistence = 0.55f };
	[Tooltip("Relative plate speed (closing or opening) that counts as fully convergent or divergent")]
	public float speedScale = 0.6f;
	[Tooltip("How softly the boundary terms of neighbouring plate pairs blend near triple junctions")]
	public float junctionSmoothing = 0.04f;

	[Header("Heights (metres; sea level 0)")]
	[Tooltip("The body's radius in metres, which the heights below are measured against (Humble Abode: 6,000)")]
	[Min(1)] public float planetRadius = 6000;
	[Tooltip("One knob for all the relief: scales every height and depth below, the sea floor and the craters included")]
	[Range(0, 2)] public float heightScale = 1;
	[Tooltip("The continents' lowlands: their base height above sea level")]
	[Range(0, 500)] public float continentHeight = 60;
	[Tooltip("Peaks of the worn-down hills across the continents' interiors (the ridged noise, away from the boundaries)")]
	[Range(0, 600)] public float uplandHeight = 90;
	[Tooltip("Peaks of the ranges where two continents collide, above the land around them (roughly: the ridged noise shapes them)")]
	[Range(0, 1500)] public float mountainHeight = 380;
	[Tooltip("Peaks of the coastal ranges inland where ocean dives under a continent")]
	[Range(0, 1500)] public float coastalRangeHeight = 260;
	[Tooltip("How far the island arcs' peaks rise above the sea, where ocean dives under ocean")]
	[Range(0, 500)] public float islandArcHeight = 60;
	[Tooltip("Height of the ridges above the ocean floor where ocean plates pull apart")]
	[Range(0, 1000)] public float midOceanRidgeHeight = 100;
	[Tooltip("Depth of the rift valleys where continents pull apart")]
	[Range(0, 1000)] public float riftDepth = 100;
	[Tooltip("Depth of the trenches below the ocean floor where a plate dives under another")]
	[Range(0, 2000)] public float trenchDepth = 100;
	[Tooltip("Depth of the ocean floor below sea level")]
	[Range(10, 2000)] public float oceanFloorDepth = 380;
	[Tooltip("Continental shelf: how the sea floor falls away (EarthShape's ocean depth multiplier). Higher keeps the coast's land side gentle and drops away sooner under water")]
	[Range(0, 10)] public float oceanDepthMultiplier = 5;

	[Header("Boundaries")]
	[Tooltip("Half-width of the collision ranges (unit-sphere distance); the other features scale with it")]
	public float mountainWidth = 0.1f;
	public float trenchWidth = 0.04f;
	[Tooltip("Share of the uplift that stays as high ground between the ridged peaks")]
	public float plateauFraction = 0.4f;
	public RidgeNoiseSettings ridgeNoise = new() { numLayers = 5, lacunarity = 4, scale = 1.5f, power = 2.18f, gain = 0.8f, peakSmoothing = 1 };

	[Header("Smoothing")]
	[Tooltip("Continental shelf: half the width of the step from a continental plate down to an oceanic one (unit-sphere distance). Wider is gentler")]
	[Range(0.02f, 0.4f)] public float coastWidth = 0.18f;
	[Tooltip("How far the warp noise bends the boundaries and coasts. 0 leaves straight Voronoi edges; more gives wandering, folded coasts")]
	[Range(0, 0.6f)] public float boundaryWarp = 0.25f;
	[Tooltip("Smooth (0) to ragged (1.5) coastlines: scales the warp noise's fine octaves (its persistence). The detail noise below breaks them up further")]
	[Range(0, 1.5f)] public float coastRoughness = 1;
	[Tooltip("The ranges' shoulders: 1 peaked, with long gentle foothills; 2 rounded; higher, flat-topped with steep sides. Applies to every boundary feature")]
	[Range(1, 6)] public float rangeShoulders = 2;
	[Tooltip("Overall smoothing of the final height: 0 full detail; 1 only the plates' own forms (the ridged peaks levelled to their mean, the detail noise off)")]
	[Range(0, 1)] public float smoothing;

	[Header("Detail")]
	[Tooltip("Strength of Lague's continent noise over everything, which also breaks up the coasts")]
	[Range(0, 3)]
	public float detailStrength = 1;
	public SimpleNoiseSettings detailNoise = new() { numLayers = 6, scale = 1.5f };

	[Header("Impact craters")]
	[Tooltip("How many impact craters (0 for none)")]
	[Range(0, 400)] public int craterCount = 120;
	[Tooltip("Smallest and largest crater radius, in metres")]
	public Vector2 craterRadius = new(120, 720);
	[Tooltip("How many large craters against small: 0 nearly all small, 1 sizes spread evenly")]
	[Range(0, 1)] public float largeCraters = 0.4f;
	[Tooltip("Depth of the largest fresh crater's bowl, in metres (smaller craters are shallower in proportion)")]
	[Range(0, 1000)] public float craterDepth = 200;
	[Tooltip("Height of the largest fresh crater's rim, in metres")]
	[Range(0, 300)] public float craterRim = 20;
	[Tooltip("Age of the craters: 0 all fresh, sharp rims and deep bowls; 1 worn down to soft shallow basins")]
	[Range(0, 1)] public float craterErosion = 0.7f;
	[Tooltip("Share of the craters left fresh (recent impacts), whatever the erosion")]
	[Range(0, 1)] public float freshCraters = 0.15f;
	[HideInInspector] public CraterSettings craters = new() { rimWidth = 0.7f, smoothMinMax = new Vector2(0.2f, 0.6f) };

	[Header("Debug")]
	[Tooltip("Draws the plates over the planet where a TectonicPlateDebug component is on the body (the Planet Workshop's): tints, boundaries by type, drift arrows")]
	public bool showPlates;

	/// <summary>The share of the surface on continental plates in the last build, before warping and detail.</summary>
	public float PlateLandFraction { get; private set; }

	/// <summary>The plates of the last build: centre and whether continental (w = 1).</summary>
	public Vector4[] Plates { get; private set; } = new Vector4[0];

	/// <summary>The plates' angular velocities (xyz) and densities (w) in the last build.</summary>
	public Vector4[] PlateMotions { get; private set; } = new Vector4[0];

	private ComputeBuffer craterBuffer;

	/// <summary>
	/// For the debug view: at each vertex, the nearest plate (x), the second-nearest (y), the distance from their
	/// boundary (z) and how fast they close on each other there, as a share of the speed scale (w; negative: apart).
	/// </summary>
	public Vector4[] SamplePlates(ComputeBuffer vertexBuffer)
	{
		SetShapeData();
		int kernel = heightMapCompute.FindKernel("CSPlates");
		ComputeBuffer info = new ComputeBuffer(vertexBuffer.count, sizeof(float) * 4);
		heightMapCompute.SetInt(NumVerticesId, vertexBuffer.count);
		heightMapCompute.SetBuffer(kernel, VerticesId, vertexBuffer);
		heightMapCompute.SetBuffer(kernel, PlateInfoId, info);
		ComputeHelper.Run(heightMapCompute, vertexBuffer.count, 1, 1, kernel);
		Vector4[] result = new Vector4[vertexBuffer.count];
		info.GetData(result);
		info.Release();
		return result;
	}

	protected override void SetShapeData()
	{
		PRNG prng = new PRNG(seed);
		warpNoise.SetComputeValues(heightMapCompute, prng, "_warp", warpNoise.scale, warpNoise.elevation, warpNoise.persistence * coastRoughness);
		detailNoise.SetComputeValues(heightMapCompute, prng, "_detail");
		ridgeNoise.SetComputeValues(heightMapCompute, prng, "_mountains");

		Vector4[] centres = new Vector4[MaxPlates];
		Vector4[] motion = new Vector4[MaxPlates];
		int count = BuildPlates(new PRNG(seed + 1), centres, motion);

		heightMapCompute.SetInt(NumPlatesId, count);
		heightMapCompute.SetVectorArray(PlateCentresId, centres);
		heightMapCompute.SetVectorArray(PlateMotionId, motion);

		// The settings are in metres; the shader works in 0.01 of the radius, with everything below sea level deepened
		// by (1 + the multiplier) and the ranges shaped by the ridged noise (about 1 at its peaks)
		float unit = 100 / Mathf.Max(planetRadius, 1);
		float deepen = 1 + oceanDepthMultiplier;
		float peak = plateauFraction + 1;
		float floor = oceanFloorDepth * unit / deepen;
		heightMapCompute.SetFloat(HeightScaleId, heightScale);
		heightMapCompute.SetFloat(ContinentHeightId, continentHeight * unit);
		heightMapCompute.SetFloat(OceanFloorHeightId, -floor);
		heightMapCompute.SetFloat(OceanDepthMultiplierId, oceanDepthMultiplier);
		heightMapCompute.SetFloat(CoastWidthId, coastWidth);
		heightMapCompute.SetFloat(JunctionSmoothingId, junctionSmoothing);
		heightMapCompute.SetFloat(BoundaryWarpId, boundaryWarp);
		heightMapCompute.SetFloat(SpeedScaleId, speedScale);
		heightMapCompute.SetFloat(MountainHeightId, mountainHeight * unit / peak);
		heightMapCompute.SetFloat(MountainWidthId, mountainWidth);
		heightMapCompute.SetFloat(CoastalRangeHeightId, coastalRangeHeight * unit / peak);
		heightMapCompute.SetFloat(IslandArcHeightId, (floor + islandArcHeight * unit) / peak);
		heightMapCompute.SetFloat(TrenchDepthId, trenchDepth * unit / deepen);
		heightMapCompute.SetFloat(TrenchWidthId, trenchWidth);
		heightMapCompute.SetFloat(RiftDepthId, riftDepth * unit);
		heightMapCompute.SetFloat(MidOceanRidgeHeightId, midOceanRidgeHeight * unit / deepen);
		heightMapCompute.SetFloat(PlateauFractionId, plateauFraction);
		heightMapCompute.SetFloat(UplandHeightId, uplandHeight * unit);
		heightMapCompute.SetFloat(DetailStrengthId, detailStrength);
		heightMapCompute.SetFloat(RangeShouldersId, rangeShoulders);
		heightMapCompute.SetFloat(SmoothingId, smoothing);
		SetCraters();
	}

	public override void ReleaseBuffers()
	{
		base.ReleaseBuffers();
		craters.ReleaseBuffers();
		ComputeHelper.Release(craterBuffer);
	}

	// Lague's craters, then weathered: each gets an age (some kept fresh); older ones have softer rims and shallower
	// floors. CraterSettings builds them; the worn copies replace its buffer. Depth and rim are set from metres: a
	// crater's bowl is about 0.7 of its radius deep, and its rim the rim steepness times the rim width squared
	private void SetCraters()
	{
		float radius = Mathf.Max(planetRadius, 1);
		Vector2 size = new Vector2(Mathf.Max(0, craterRadius.x), Mathf.Max(craterRadius.x, craterRadius.y)) / radius;
		craters.enabled = craterCount > 0;
		craters.SetComputeValues(heightMapCompute, seed, Mathf.Max(1, craterCount), size, 1 - largeCraters);
		float depthScale = craterCount > 0 && size.y > 0 ? craterDepth / (0.7f * size.y * radius) : 0;
		heightMapCompute.SetFloat(CraterDepthScaleId, depthScale);
		float rimShape = craters.rimWidth * craters.rimWidth * size.y * depthScale * radius;
		heightMapCompute.SetFloat(RimSteepnessId, rimShape > 0 ? craterRim / rimShape : 0);

		CraterSettings.Crater[] worn = (CraterSettings.Crater[])craters.cachedCraters.Clone();
		PRNG prng = new PRNG(seed + 2);
		for (int i = 0; i < worn.Length; i++)
		{
			float age = prng.Value() < freshCraters ? 0.1f * craterErosion : craterErosion * prng.Range(0.6f, 1f);
			worn[i].smoothness *= 1 + 4 * age;
			worn[i].floorHeight *= 1 - 0.75f * age;
		}

		ComputeHelper.CreateAndSetBuffer(ref craterBuffer, worn, heightMapCompute, "craters");
		craters.ReleaseBuffers();
	}

	// Seeds spread by a jittered Fibonacci lattice, turned at random; continental plates picked in random order until
	// their area is nearest the land fraction; each plate spins about a random Euler pole
	private int BuildPlates(PRNG prng, Vector4[] centres, Vector4[] motion)
	{
		int count = Mathf.Clamp(plateCount, 2, MaxPlates);
		Quaternion turn = Quaternion.Euler(prng.Range(0f, 360f), prng.Range(0f, 360f), prng.Range(0f, 360f));
		float spacing = Mathf.Sqrt(4 * Mathf.PI / count);
		Vector3[] points = new Vector3[count];
		for (int i = 0; i < count; i++)
		{
			Vector3 jitter = new Vector3(prng.SignedValue(), prng.SignedValue(), prng.SignedValue()) * (plateJitter * spacing * 0.5f);
			points[i] = (turn * Fibonacci(i, count) + jitter).normalized;
		}

		// Each plate's share of the surface, and which plates touch (samples close to two plates at once)
		float[] areas = new float[count];
		bool[,] touching = new bool[count, count];
		for (int s = 0; s < AreaSamples; s++)
		{
			Vector3 sample = Fibonacci(s, AreaSamples);
			Nearest(points, sample, out int first, out int second, out float gap);
			areas[first] += 1f / AreaSamples;
			if (gap < 0.05f)
			{
				touching[first, second] = true;
				touching[second, first] = true;
			}
		}

		bool[] continental = new bool[count];
		float land = 0;
		while (true)
		{
			// Plates that would bring the land nearer its target, preferring (by the clumping) ones next to land
			List<int> candidates = new List<int>();
			List<int> neighbours = new List<int>();
			for (int i = 0; i < count; i++)
			{
				if (continental[i] || Mathf.Abs(land + areas[i] - landFraction) >= Mathf.Abs(land - landFraction))
				{
					continue;
				}

				candidates.Add(i);
				for (int j = 0; j < count; j++)
				{
					if (continental[j] && touching[i, j])
					{
						neighbours.Add(i);
						break;
					}
				}
			}

			if (candidates.Count == 0)
			{
				break;
			}

			List<int> pool = neighbours.Count > 0 && prng.Value() < continentClumping ? neighbours : candidates;
			int plate = pool[prng.Range(0, pool.Count)];
			continental[plate] = true;
			land += areas[plate];
		}

		PlateLandFraction = land;
		Plates = new Vector4[count];
		PlateMotions = new Vector4[count];
		for (int i = 0; i < count; i++)
		{
			Vector3 pole = new Vector3(prng.SignedValue(), prng.SignedValue(), prng.SignedValue());
			if (pole.sqrMagnitude < 1e-4f)
			{
				pole = Vector3.up;
			}

			centres[i] = new Vector4(points[i].x, points[i].y, points[i].z, continental[i] ? 1 : 0);
			Vector3 spin = pole.normalized * prng.Range(0.3f, 1f);
			motion[i] = new Vector4(spin.x, spin.y, spin.z, prng.Value());
			Plates[i] = centres[i];
			PlateMotions[i] = motion[i];
		}

		return count;
	}

	private static Vector3 Fibonacci(int i, int count)
	{
		float y = 1 - (i + 0.5f) * 2 / count;
		float r = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
		float angle = i * Mathf.PI * (3 - Mathf.Sqrt(5));
		return new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
	}

	// The nearest and second-nearest plates to p, and how much nearer the first is (in dot product)
	private static void Nearest(Vector3[] points, Vector3 p, out int first, out int second, out float gap)
	{
		first = 0;
		second = 1;
		float firstDot = -2;
		float secondDot = -2;
		for (int i = 0; i < points.Length; i++)
		{
			float d = Vector3.Dot(points[i], p);
			if (d > firstDot)
			{
				second = first;
				secondDot = firstDot;
				first = i;
				firstDot = d;
			}
			else if (d > secondDot)
			{
				second = i;
				secondDot = d;
			}
		}

		gap = firstDot - secondDot;
	}
}
