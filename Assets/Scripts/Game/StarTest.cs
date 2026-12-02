using System.Collections.Generic;
using UnityEngine;

/// Background sky: a sphere around the camera with two layers.
/// • The galaxy glow: a generated texture (GalaxySky.compute) of the Milky Way's unresolved stars, star clouds
///   and dark dust lanes, over a faint sky tint.
/// • The stars: camera-facing sprites sized in screen pixels (with a soft falloff), so they never shrink below a
///   pixel and shimmer or vanish when the view moves. A share of them is concentrated into the galactic band.
[ExecuteInEditMode]
public class StarTest : MonoBehaviour
{
	private static readonly int GalaxyTexId = Shader.PropertyToID("_GalaxyTex");
	private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
	private static readonly int OceanMaskId = Shader.PropertyToID("_OceanMask");
	private static readonly int SkyMaskStrengthId = Shader.PropertyToID("_SkyMaskStrength");
	private static readonly int SpectrumId = Shader.PropertyToID("_Spectrum");
	private static readonly int BandColourId = Shader.PropertyToID("bandColour");
	private static readonly int BandWidthId = Shader.PropertyToID("bandWidth");
	private static readonly int BrightnessId = Shader.PropertyToID("brightness");
	private static readonly int BrightnessMultiplierId = Shader.PropertyToID("brightnessMultiplier");
	private static readonly int BulgeStrengthId = Shader.PropertyToID("bulgeStrength");
	private static readonly int BulgeWidthId = Shader.PropertyToID("bulgeWidth");
	private static readonly int CentreLongitudeId = Shader.PropertyToID("centreLongitude");
	private static readonly int CloudContrastId = Shader.PropertyToID("cloudContrast");
	private static readonly int CloudScaleId = Shader.PropertyToID("cloudScale");
	private static readonly int CoreColourId = Shader.PropertyToID("coreColour");
	private static readonly int DaytimeFadeId = Shader.PropertyToID("daytimeFade");
	private static readonly int DustScaleId = Shader.PropertyToID("dustScale");
	private static readonly int DustStrengthId = Shader.PropertyToID("dustStrength");
	private static readonly int DustWidthId = Shader.PropertyToID("dustWidth");
	private static readonly int EdgeColourId = Shader.PropertyToID("edgeColour");
	private static readonly int GalaxyIntensityId = Shader.PropertyToID("galaxyIntensity");
	private static readonly int HeightId = Shader.PropertyToID("height");
	private static readonly int ResultId = Shader.PropertyToID("Result");
	private static readonly int SeedId = Shader.PropertyToID("seed");
	private static readonly int SkyColourId = Shader.PropertyToID("skyColour");
	private static readonly int WidthId = Shader.PropertyToID("width");
	private static readonly int WorldToGalacticId = Shader.PropertyToID("worldToGalactic");

	public int seed;
	public int numStars;
	[Tooltip("On-screen size of the smallest and largest stars, in pixels")]
	public Vector2 pixelSizeMinMax = new(1.3f, 3.2f);
	public float minBrightness;
	public float maxBrightness = 1;
	[Tooltip("Higher values make faint stars more common than bright ones")]
	[Range(1, 6)] public float brightnessFalloff = 3;
	[Tooltip("Overall star brightness")]
	public float brightnessMultiplier = 1.4f;
	public float dst = 10;
	public float daytimeFade = 4; // higher value means it needs to be darker before stars will appear
	public Material mat;

	/// A review render's camera copy (SceneCapture): it fades the sky against its own picture, as the game's camera does
	public static Camera CaptureCamera;

	/// The sky's galaxy as last applied, for whatever else draws the same sky (the wormhole's lens, Wormhole.cs)
	public static RenderTexture GalaxyTexture { get; private set; }
	public static Matrix4x4 WorldToGalactic { get; private set; } = Matrix4x4.identity;
	public static float GalaxyIntensity { get; private set; }

	[Header("Galactic plane")]
	[Tooltip("Concentrate part of the stars into a band, and show the galaxy glow")]
	public bool galacticPlane = true;
	[Tooltip("Orientation of the galactic plane (its normal is this rotation applied to 'up'); tilted relative to the solar system")]
	public Vector3 galacticPlaneEuler = new(62, 0, 28);
	[Tooltip("Longitude of the galactic centre within the plane, in degrees")]
	public float galacticCentreLongitude = 40;
	[Tooltip("Fraction of the stars that belong to the band; the rest stay evenly spread")]
	[Range(0, 1)] public float bandFraction = 0.6f;
	[Tooltip("Angular half-thickness of the band (standard deviation of galactic latitude), in degrees")]
	[Range(1, 45)] public float bandWidth = 8;
	[Tooltip("How much denser the band gets towards the galactic centre")]
	[Range(0, 5)] public float bulgeStrength = 1.5f;
	[Range(5, 90)] public float bulgeWidth = 35;
	[Tooltip("Large star clouds along the band: 0 = smooth, 1 = strongly clumped")]
	[Range(0, 1)] public float clumpiness = 0.45f;
	[Tooltip("Dark dust lane along the middle of the band: fraction of band stars removed at its centre")]
	[Range(0, 1)] public float dustLane = 0.55f;
	[Range(0.2f, 10)] public float dustLaneWidth = 1.8f;
	[Tooltip("Band stars are mostly distant, so skew them fainter and smaller")]
	[Range(0, 1)] public float bandFaintness = 0.2f;

	[Header("Galaxy glow")]
	public ComputeShader galaxyCompute;
	public Material galaxyMat;
	[Tooltip("Width of the generated galaxy texture; height is half of it")]
	public int galaxyResolution = 3072;
	[Tooltip("Overall brightness of the galaxy glow and sky tint")]
	public float galaxyIntensity = 1;
	public float galaxyBrightness = 0.55f;
	[Tooltip("Size of the star clouds (higher = smaller clouds)")]
	public float cloudScale = 4;
	public float cloudContrast = 2.2f;
	[Tooltip("Opacity of the dark dust lanes")]
	[Range(0, 2)] public float dustStrength = 1.1f;
	[Tooltip("Angular half-thickness of the dusty region along the mid-plane, in degrees")]
	public float dustWidth = 4;
	[Tooltip("Size of the dust filaments (higher = finer)")]
	public float dustScale = 7;
	public Color skyColour = new(0.006f, 0.009f, 0.03f);
	public Color edgeColour = new(0.18f, 0.25f, 0.65f);
	public Color bandColour = new(0.5f, 0.45f, 0.85f);
	public Color coreColour = new(1f, 0.88f, 0.85f);

	public Gradient colourSpectrum;

	// In play mode the sky draws with its own copies of the materials, so an asset reload during play
	// (e.g. a script or asset refresh) can't wipe their settings, and play mode doesn't modify the assets
	private Material runtimeMat;
	private Material runtimeGalaxyMat;
	private RenderTexture galaxyTexture;
	private Mesh mesh;
	private Camera cam;
	private Texture2D spectrum;
	private bool settingsUpdated;
	private OceanMaskRenderer oceanMaskRenderer;

	private void Start()
	{
		Init(true);
	}

	private void OnEnable()
	{
		CameraEvents.PreCull -= FollowCamera;
		CameraEvents.PreCull += FollowCamera;
	}

	private void OnDisable()
	{
		CameraEvents.PreCull -= FollowCamera;
#if UNITY_EDITOR
		// Entering play, Unity drops this edit-mode copy without OnDestroy, and the sky's mesh (DontSave, about 20 MB)
		// stayed in the editor's memory for good, one more every play session (2026-10-08)
		if (!Application.isPlaying && UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
		{
			FreeGenerated();
		}
#endif
	}

	private void OnValidate()
	{
		settingsUpdated = true;
	}

	private void Update()
	{
		if (!Application.isPlaying)
		{
			Init(settingsUpdated);
			settingsUpdated = false;
		}
	}

	private void Init(bool regenerate)
	{
		if (regenerate)
		{
			GenerateMesh();
			GenerateGalaxyTexture();
		}

		CustomPostProcessing customPostProcessing = FindFirstObjectByType<CustomPostProcessing>();
		customPostProcessing.onPostProcessingComplete -= Set;
		customPostProcessing.onPostProcessingComplete += Set;
		cam = customPostProcessing.GetComponent<Camera>();
		TextureHelper.TextureFromGradient(colourSpectrum, 64, ref spectrum);
		ApplyMaterialSettings();

		if (!oceanMaskRenderer)
		{
			oceanMaskRenderer = FindFirstObjectByType<OceanMaskRenderer>();
		}
	}

	// Centre the sky sphere on the camera right before it renders, after every movement and floating-origin
	// shift this frame, so the sky never lags behind a fast-moving camera
	private void FollowCamera(Camera camera)
	{
		// With the view split (CameraSplit) the far camera, a child of the main one at the same spot, draws the sky and
		// the near camera must not: it is drawn over the far camera's picture, so the sky would be added on top of
		// the sun and the distant planets instead of behind them
		// A near camera is one carrying a split (the main camera, or a copy of it for a review render); its far camera is
		// its child
		bool near = camera.GetComponent<CameraSplit>() != null;
		bool farOfNear = camera.transform.parent != null && camera.transform.parent.GetComponent<CameraSplit>() != null;
		bool main = cam != null && (camera == cam || near || farOfNear);

		// The stars and galaxy fade behind bright things using the image of the camera that feeds them (see Set).
		// Other cameras (e.g. the Scene view) would read that image at their own screen positions and hide their
		// stars behind wherever the planet happens to be in the game view, so the fade only applies to that camera.
		// (Only the game's own cameras: a copy for a review render looks elsewhere.)
		bool game = cam != null && (camera == cam || camera.transform.parent == cam.transform);
		game |= CaptureCamera != null && (camera == CaptureCamera || camera.transform.parent == CaptureCamera.transform);
		Shader.SetGlobalFloat(SkyMaskStrengthId, game ? 1 : 0);

		MeshRenderer skyRenderer = GetComponent<MeshRenderer>();
		if (skyRenderer)
		{
			skyRenderer.enabled = !(CameraSplit.Active && near);
		}

		if (main)
		{
			transform.position = camera.transform.position;
		}
	}

	private Material ActiveMaterial => ActiveCopy(mat, ref runtimeMat);
	private Material ActiveGalaxyMaterial => ActiveCopy(galaxyMat, ref runtimeGalaxyMat);

	private Material ActiveCopy(Material source, ref Material copy)
	{
		if (!Application.isPlaying || source == null)
		{
			return source;
		}

		if (copy == null || copy.shader != source.shader)
		{
			copy = new Material(source) { name = source.name + " (runtime)", hideFlags = HideFlags.DontSave };
			GetComponent<MeshRenderer>().sharedMaterials = Materials;
		}

		return copy;
	}

	// Submesh 0 is the galaxy sphere, submesh 1 the stars
	private Material[] Materials => galaxyMat ? new[] { ActiveGalaxyMaterial, ActiveMaterial } : new[] { ActiveMaterial };

	private void ApplyMaterialSettings()
	{
		Material material = ActiveMaterial;
		material.SetTexture(SpectrumId, spectrum);
		material.SetFloat(DaytimeFadeId, daytimeFade);
		material.SetFloat(BrightnessMultiplierId, brightnessMultiplier);

		// Both layers need the galaxy: the sky draws it, the stars discount it when judging how bright the sky is
		Matrix4x4 worldToGalactic = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.Euler(galacticPlaneEuler)));
		float intensity = galacticPlane && galaxyTexture != null ? galaxyIntensity : 0;
		GalaxyTexture = galaxyTexture;
		WorldToGalactic = worldToGalactic;
		GalaxyIntensity = intensity;
		foreach (Material layer in new[] { material, ActiveGalaxyMaterial })
		{
			if (layer)
			{
				layer.SetTexture(GalaxyTexId, galaxyTexture);
				layer.SetMatrix(WorldToGalacticId, worldToGalactic);
				layer.SetFloat(GalaxyIntensityId, intensity);
				layer.SetFloat(DaytimeFadeId, daytimeFade);
			}
		}
	}

	// Called every frame after post-processing: the screen (for fading the sky against bright backgrounds) and
	// ocean mask change every frame, and the settings are re-applied too since they're cheap to set
	public void Set(RenderTexture screen)
	{
		ApplyMaterialSettings();
		ActiveMaterial.SetTexture(MainTexId, screen);
		if (ActiveGalaxyMaterial)
		{
			ActiveGalaxyMaterial.SetTexture(MainTexId, screen);
		}

		if (oceanMaskRenderer)
		{
			ActiveMaterial.SetTexture(OceanMaskId, oceanMaskRenderer.oceanMaskTexture);
		}
	}

	private void OnDestroy()
	{
		if (runtimeMat != null)
		{
			Destroy(runtimeMat);
		}

		if (runtimeGalaxyMat != null)
		{
			Destroy(runtimeGalaxyMat);
		}

		FreeGenerated();
	}

	/// The sky's mesh and galaxy texture are DontSave, so Unity never frees them by itself
	private void FreeGenerated()
	{
		if (mesh)
		{
			DestroyGenerated(mesh);
			mesh = null;
		}

		if (galaxyTexture != null)
		{
			galaxyTexture.Release();
			DestroyGenerated(galaxyTexture);
			galaxyTexture = null;
		}
	}

	private static void DestroyGenerated(Object generated)
	{
		if (Application.isPlaying)
		{
			Destroy(generated);
		}
		else
		{
			DestroyImmediate(generated);
		}
	}

	private void GenerateGalaxyTexture()
	{
		if (!galaxyCompute || !galaxyMat)
		{
			return;
		}

		int width = Mathf.Max(256, galaxyResolution);
		int height = width / 2;
		if (galaxyTexture == null || galaxyTexture.width != width)
		{
			if (galaxyTexture != null)
			{
				galaxyTexture.Release();
			}

			galaxyTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
			{
				enableRandomWrite = true,
				wrapModeU = TextureWrapMode.Repeat,
				wrapModeV = TextureWrapMode.Clamp,
				filterMode = FilterMode.Bilinear,
				name = "Galaxy Sky",
				hideFlags = HideFlags.DontSave
			};
			galaxyTexture.Create();
		}

		galaxyCompute.SetTexture(0, ResultId, galaxyTexture);
		galaxyCompute.SetInt(WidthId, width);
		galaxyCompute.SetInt(HeightId, height);
		galaxyCompute.SetFloat(SeedId, seed);
		galaxyCompute.SetFloat(CentreLongitudeId, galacticCentreLongitude);
		galaxyCompute.SetFloat(BandWidthId, bandWidth);
		galaxyCompute.SetFloat(BulgeStrengthId, bulgeStrength);
		galaxyCompute.SetFloat(BulgeWidthId, bulgeWidth);
		galaxyCompute.SetFloat(BrightnessId, galaxyBrightness);
		galaxyCompute.SetFloat(CloudScaleId, cloudScale);
		galaxyCompute.SetFloat(CloudContrastId, cloudContrast);
		galaxyCompute.SetFloat(DustStrengthId, dustStrength);
		galaxyCompute.SetFloat(DustWidthId, dustWidth);
		galaxyCompute.SetFloat(DustScaleId, dustScale);
		galaxyCompute.SetVector(SkyColourId, skyColour.linear);
		galaxyCompute.SetVector(EdgeColourId, edgeColour.linear);
		galaxyCompute.SetVector(BandColourId, bandColour.linear);
		galaxyCompute.SetVector(CoreColourId, coreColour.linear);
		galaxyCompute.Dispatch(0, Mathf.CeilToInt(width / 8f), Mathf.CeilToInt(height / 8f), 1);
	}

	private void GenerateMesh()
	{
		if (mesh)
		{
			DestroyImmediate(mesh);
		}

		// With the view split, the sky belongs to the far camera, which starts 90 km out along its view direction: a sky
		// at 100 km was clipped away round the edges of the view, leaving a disc of sky in the middle. Out at half the
		// far camera's range it is always inside it (it is drawn first and behind everything, so its distance only
		// has to be in range)
		float radius = CameraSplit.Active ? CameraSplit.FarDistance * 0.5f : dst;

		// Rebuilt whenever the scene loads, so never write it into the scene file (it is tens of megabytes)
		mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
		List<Vector3> verts = new List<Vector3>();
		List<Vector2> uvs = new List<Vector2>();
		List<Vector2> corners = new List<Vector2>();
		List<Vector2> sizes = new List<Vector2>();
		List<int> starTriangles = new List<int>();

		Random.InitState(seed);
		for (int starIndex = 0; starIndex < numStars; starIndex++)
		{
			bool inBand = galacticPlane && Random.value < bandFraction;
			Vector3 dir = inBand ? RandomBandDirection() : Random.onUnitSphere;
			float faintness = inBand ? bandFaintness : 0;
			float size01 = Mathf.Lerp(Random.value, 0, faintness);
			float brightness = Mathf.Lerp(Mathf.Lerp(minBrightness, maxBrightness, Mathf.Pow(Random.value, brightnessFalloff)), minBrightness, faintness);
			float pixelSize = Mathf.Lerp(pixelSizeMinMax.x, pixelSizeMinMax.y, size01 * size01);
			AddStar(dir * radius, new Vector2(brightness, Random.value), pixelSize, verts, uvs, corners, sizes, starTriangles);
		}

		// Galaxy glow: a sphere just outside the stars, as submesh 0 (drawn first, behind the stars)
		SphereMesh sphere = new SphereMesh(24);
		int sphereStart = verts.Count;
		foreach (Vector3 v in sphere.Vertices)
		{
			verts.Add(v * radius * 1.02f);
			uvs.Add(Vector2.zero);
			corners.Add(Vector2.zero);
			sizes.Add(Vector2.zero);
		}

		List<int> sphereTriangles = new List<int>(sphere.Triangles.Length);
		foreach (int t in sphere.Triangles)
		{
			sphereTriangles.Add(t + sphereStart);
		}

		mesh.SetVertices(verts);
		mesh.SetUVs(0, uvs);
		mesh.SetUVs(1, corners);
		mesh.SetUVs(2, sizes);
		mesh.subMeshCount = galaxyMat ? 2 : 1;
		if (galaxyMat)
		{
			mesh.SetTriangles(sphereTriangles, 0, true);
			mesh.SetTriangles(starTriangles, 1, true);
		}
		else
		{
			mesh.SetTriangles(starTriangles, 0, true);
		}

		// The vertices of a pixel-sized star all sit at its centre, so give the mesh generous bounds
		mesh.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 2.2f);

		MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
		GetComponent<MeshFilter>().sharedMesh = mesh;
		meshRenderer.sharedMaterials = Materials;
		meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		meshRenderer.receiveShadows = false;
	}

	// One quad with all four vertices at the star's centre; the shader expands it to its pixel size
	private static void AddStar(Vector3 centre, Vector2 uv, float pixelSize,
		List<Vector3> verts, List<Vector2> uvs, List<Vector2> corners, List<Vector2> sizes, List<int> tris)
	{
		int start = verts.Count;
		for (int i = 0; i < 4; i++)
		{
			verts.Add(centre);
			uvs.Add(uv);
			corners.Add(new Vector2(i == 0 || i == 3 ? -1 : 1, i < 2 ? -1 : 1));
			sizes.Add(new Vector2(pixelSize, 0));
		}

		tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
	}

	// A direction in the galactic band: latitude is normally distributed about the plane (minus a dust lane along
	// its centre), and longitude is weighted towards the galactic centre and modulated by large, soft star clouds
	private Vector3 RandomBandDirection()
	{
		Quaternion planeRotation = Quaternion.Euler(galacticPlaneEuler);
		for (int attempt = 0; attempt < 64; attempt++)
		{
			float longitude = Random.Range(-180f, 180f);
			float fromCentre = Mathf.DeltaAngle(longitude, galacticCentreLongitude);
			float bulge = 1 + bulgeStrength * Mathf.Exp(-fromCentre * fromCentre / (2 * bulgeWidth * bulgeWidth));
			// Periodic in longitude so the clouds join up seamlessly around the sky
			float clouds = 1 + clumpiness * (Mathf.PerlinNoise(Mathf.Cos(longitude * Mathf.Deg2Rad) * 2.5f + seed, Mathf.Sin(longitude * Mathf.Deg2Rad) * 2.5f) * 2 - 1);
			if (Random.value * (1 + bulgeStrength) * (1 + clumpiness) > bulge * clouds)
			{
				continue;
			}

			float latitude = GaussianRandom() * bandWidth;
			float lane = 1 - dustLane * Mathf.Exp(-latitude * latitude / (2 * dustLaneWidth * dustLaneWidth));
			if (Random.value > lane)
			{
				continue;
			}

			Vector3 local = Quaternion.Euler(0, longitude, 0) * Quaternion.Euler(-latitude, 0, 0) * Vector3.forward;
			return planeRotation * local;
		}

		return Random.onUnitSphere;
	}

	private static float GaussianRandom()
	{
		// Box-Muller transform
		float u1 = 1 - Random.value;
		float u2 = Random.value;
		return Mathf.Sqrt(-2 * Mathf.Log(u1)) * Mathf.Cos(2 * Mathf.PI * u2);
	}
}
