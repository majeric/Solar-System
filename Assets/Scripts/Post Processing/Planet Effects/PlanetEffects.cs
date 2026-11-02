using System.Collections.Generic;
using UnityEngine;

/*
	Responsible for rendering oceans and atmospheres as post processing effect
*/

[CreateAssetMenu(menuName = "PostProcessing/PlanetEffects")]
public class PlanetEffects : PostProcessingEffect
{
	private static readonly int CloudDepthId = Shader.PropertyToID("_CloudDepth");
	private static readonly int CloudTexId = Shader.PropertyToID("_CloudTex");
	private static readonly int CloudDepthEnabledId = Shader.PropertyToID("cloudDepthEnabled");

	/// Set by the render pass, for it has no Camera.current
	public static Camera CameraOverride;

	public Shader oceanShader;
	public Shader atmosphereShader;
	public bool displayOceans = true;
	public bool displayAtmospheres = true;
	public bool displayGasGiants = true;

	[Header("Clouds")]
	public bool displayClouds = true;
	public Shader cloudShader;
	public Shader cloudCompositeShader;
	public ComputeShader cloudNoiseCompute;
	public Texture2D cloudBlueNoise;
	[Tooltip("Clouds render at 1/N of the screen resolution")]
	[Range(1, 8)] public int cloudResolutionDivisor = 2;
	[Tooltip("The atmosphere stops its view rays at the clouds, so clouds only get the haze of the air in front of them")]
	public bool useCloudDepthForAtmosphere = true;
	[Tooltip("Clouds are skipped on planets smaller than this many pixels across")]
	public float cloudMinPixelSize = 6;

	public bool cullEffects = true;
	[Tooltip("Planets whose effects are entirely off-screen are skipped. Rocky planets' atmospheres (a faint halo) are also " +
	         "skipped below this many pixels across; oceans and gas giant envelopes are always drawn while on screen, " +
	         "since they are what makes those bodies visible at all.")]
	public float minPixelSize = 1.5f;

	private readonly Plane[] frustumPlanes = new Plane[6];

	/// Number of full-screen planet passes in the last frame (for profiling)
	public int LastPassCount { get; private set; }

	/// The clouds this frame's materials need drawn first, from inside the frame (CloudEffect.Draw)
	public List<CloudEffect> PendingClouds { get; } = new();
	private readonly List<CloudSettings> visibleCloudLayers = new();

	private List<EffectHolder> effectHolders;
	private List<float> sortDistances;

	private List<Material> postProcessingMaterials;
	private bool active = true;

	public override void Render(RenderTexture source, RenderTexture destination)
	{
		var materials = GetMaterials();
		using (var cmd = new UnityEngine.Rendering.CommandBuffer { name = "Planet Clouds" })
		{
			foreach (var clouds in PendingClouds)
			{
				clouds.Draw(cmd);
			}

			Graphics.ExecuteCommandBuffer(cmd);
		}

		CustomPostProcessing.RenderMaterials(source, destination, materials);
	}

	private void Init()
	{
		if (effectHolders == null || effectHolders.Count == 0 || !Application.isPlaying)
		{
			// In edit mode this runs every frame so settings changes show up; reuse holders whose settings haven't
			// changed rather than recreating their materials and render targets each frame
			var previous = effectHolders;
			CelestialBodyGenerator[] generators = FindObjectsByType<CelestialBodyGenerator>(FindObjectsSortMode.None);
			effectHolders = new List<EffectHolder>(generators.Length);
			for (var i = 0; i < generators.Length; i++)
			{
				var reused = previous?.Find(h => h.generator == generators[i] && h.Matches(generators[i]));
				effectHolders.Add(reused ?? new EffectHolder(generators[i]));
			}

			if (previous != null)
			{
				foreach (var holder in previous)
				{
					if (!effectHolders.Contains(holder))
					{
						holder.Release();
					}
				}
			}
		}

		if (postProcessingMaterials == null)
		{
			postProcessingMaterials = new List<Material>();
		}

		if (sortDistances == null)
		{
			sortDistances = new List<float>();
		}

		sortDistances.Clear();
		postProcessingMaterials.Clear();
		PendingClouds.Clear();
	}

	/// Forget the planets found so far (call after adding, removing or re-configuring planets in play mode)
	public void Refresh()
	{
		if (effectHolders != null)
		{
			foreach (var holder in effectHolders)
			{
				holder.Release();
			}
		}

		effectHolders = null;
	}

	public List<Material> GetMaterials()
	{
		if (!active)
		{
			return null;
		}

		Init();

		if (effectHolders.Count > 0)
		{
			var cam = CameraOverride ? CameraOverride : Camera.current;
			// Every planet effect traces rays out from the camera's position, which an orthographic camera (e.g. the
			// Scene view in Iso mode) doesn't have, so skip them there and show the plain scene instead of garbage
			if (cam == null || cam.orthographic)
			{
				LastPassCount = 0;
				return postProcessingMaterials;
			}

			var camPos = cam.transform.position;

			SortFarToNear(camPos);
			CalculateViewPlanes(cam);

			for (var i = 0; i < effectHolders.Count; i++)
			{
				var effectHolder = effectHolders[i];
				// Each effect is a full-screen pass, so skip planets whose effects are off-screen this frame
				var pixelSize = float.MaxValue;
				if (cullEffects && !IsOnScreen(cam, effectHolder, out pixelSize))
				{
					continue;
				}

				// Per-planet switches (Planet Workshop); planets without them show everything
				var layers = effectHolder.generator.GetComponentInParent<PlanetRenderLayers>();
				var showLayers = layers && layers.enabled;
				// The gas envelope is hidden when the gas giant is made of cloud layers, or switched off in the Planet Workshop
				var gasHidden = (effectHolder.gasGiantSettings != null && !effectHolder.gasGiantSettings.renderEnvelope) || (showLayers && !layers.gas);

				Material underwaterMaterial = null;
				// Oceans
				if (displayOceans && (!showLayers || layers.liquid))
				{
					if (effectHolder.oceanEffect != null)
					{
						effectHolder.oceanEffect.UpdateSettings(effectHolder.generator, oceanShader, gasHidden);

						var camDstFromCentre = (camPos - effectHolder.generator.transform.position).magnitude;
						if (camDstFromCentre < effectHolder.generator.GetOceanRadius())
						{
							underwaterMaterial = effectHolder.oceanEffect.GetMaterial();
						}
						else
						{
							postProcessingMaterials.Add(effectHolder.oceanEffect.GetMaterial());
							// Under a lake or a river: the same pass, its sphere at that water's own surface
							Vector3 planetCentre = effectHolder.generator.transform.position;
							if (camDstFromCentre < effectHolder.EffectRadius() && LocalWater.Under(camPos, planetCentre, out float surfaceRadius, out Color shallow, out Color deep))
							{
								effectHolder.localWaterEffect ??= new OceanEffect();
								effectHolder.localWaterEffect.UpdateSettings(effectHolder.generator, oceanShader, gasHidden, surfaceRadius, LocalWater.DepthScale);
								effectHolder.localWaterEffect.SetColours(shallow, deep);
								underwaterMaterial = effectHolder.localWaterEffect.GetMaterial();
							}
						}
					}
				}

				// Gas giant envelopes (drawn over the liquid surface, like an atmosphere)
				if (displayGasGiants && !gasHidden)
				{
					if (effectHolder.gasGiantEffect != null)
					{
						effectHolder.gasGiantEffect.UpdateSettings(effectHolder.generator, effectHolder.gasGiantSettings);
						postProcessingMaterials.Add(effectHolder.gasGiantEffect.GetMaterial());
					}
				}

				// Clouds sit above the ocean and gas envelope, but below the atmosphere's haze
				var cloudsDrawn = false;
				if (displayClouds && effectHolder.cloudEffect != null && pixelSize >= cloudMinPixelSize && cloudShader && cloudCompositeShader)
				{
					visibleCloudLayers.Clear();
					for (var layer = 0; layer < effectHolder.cloudLayers.Length; layer++)
					{
						if (!showLayers || layers.CloudLayerVisible(layer))
						{
							visibleCloudLayers.Add(effectHolder.cloudLayers[layer]);
						}
					}

					if (visibleCloudLayers.Count > 0)
					{
						postProcessingMaterials.Add(effectHolder.cloudEffect.Render(effectHolder.generator, visibleCloudLayers, this, cam, effectHolder.gasGiantSettings, showLayers && !layers.liquid, gasHidden));
						PendingClouds.Add(effectHolder.cloudEffect);
						cloudsDrawn = true;
					}
				}

				// Atmospheres
				if (displayAtmospheres)
				{
					if (effectHolder.atmosphereEffect != null && pixelSize >= minPixelSize && (!showLayers || layers.atmosphere))
					{
						effectHolder.atmosphereEffect.UpdateSettings(effectHolder.generator);
						var atmosphereMaterial = effectHolder.atmosphereEffect.GetMaterial();
						// Let the atmosphere stop its view rays at the clouds, so they get the haze in front of them only
						atmosphereMaterial.SetFloat(CloudDepthEnabledId, cloudsDrawn && useCloudDepthForAtmosphere ? 1 : 0);
						if (cloudsDrawn)
						{
							atmosphereMaterial.SetTexture(CloudTexId, effectHolder.cloudEffect.CloudTexture);
							atmosphereMaterial.SetTexture(CloudDepthId, effectHolder.cloudEffect.DistanceTexture);
						}

						postProcessingMaterials.Add(atmosphereMaterial);
					}

					// The aurora glows in the atmosphere, so it is drawn with it (it needs the atmosphere's settings)
					if (effectHolder.auroraEffect != null && pixelSize >= minPixelSize && (!showLayers || layers.atmosphere))
					{
						var shading = effectHolder.generator.body.shading;
						effectHolder.auroraEffect.UpdateSettings(effectHolder.generator, shading.auroraSettings, shading.atmosphereSettings);
						postProcessingMaterials.Add(effectHolder.auroraEffect.GetMaterial());
					}
				}

				if (underwaterMaterial != null)
				{
					postProcessingMaterials.Add(underwaterMaterial);
				}
			}
		}

		// The air inside spinning habitats (after the planets: a habitat in view is nearer than any planet behind it)
		if (displayAtmospheres && Application.isPlaying)
		{
			var cam = CameraOverride ? CameraOverride : Camera.current;
			if (cam != null && !cam.orthographic)
			{
				CalculateViewPlanes(cam);
				// The water first, so the air in front of it hazes it
				foreach (var water in HabitatWater.All)
				{
					if (water.IsVisible(frustumPlanes))
					{
						var material = water.GetMaterial();
						if (material)
						{
							postProcessingMaterials.Add(material);
						}
					}
				}

				foreach (var habitat in HabitatAtmosphere.All)
				{
					if (habitat.IsVisible(frustumPlanes))
					{
						var material = habitat.GetMaterial();
						if (material)
						{
							postProcessingMaterials.Add(material);
						}
					}
				}
			}
		}

		LastPassCount = postProcessingMaterials.Count;
		return postProcessingMaterials;
	}

	// True if the planet's outermost effect sphere is in view (or the camera is inside it). Also outputs how many
	// pixels across that sphere is on screen (infinite when the camera is inside it)
	private bool IsOnScreen(Camera cam, EffectHolder holder, out float pixelSize)
	{
		pixelSize = float.MaxValue;
		var centre = holder.generator.transform.position;
		var radius = holder.EffectRadius();
		var dst = (cam.transform.position - centre).magnitude;
		if (dst < radius * 1.05f)
		{
			return true;
		}

		if (!GeometryUtility.TestPlanesAABB(frustumPlanes, new Bounds(centre, Vector3.one * radius * 2)))
		{
			return false;
		}

		var angularDiameter = 2 * Mathf.Asin(Mathf.Clamp01(radius / dst));
		pixelSize = angularDiameter * cam.pixelHeight / (cam.fieldOfView * Mathf.Deg2Rad);
		return true;
	}

	/// The camera's view planes, with the far one pushed out of the way: with the view split between two cameras
	/// (CameraSplit) the effects run on the near one, whose far plane is only the split, but planets beyond it still
	/// need their atmospheres and oceans
	private void CalculateViewPlanes(Camera cam)
	{
		GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
		var forward = cam.transform.forward;
		frustumPlanes[5] = new Plane(-forward, cam.transform.position + forward * 1e10f);
	}

	public class EffectHolder
	{
		public CelestialBodyGenerator generator;
		public OceanEffect oceanEffect;
		public OceanEffect localWaterEffect;
		public AtmosphereEffect atmosphereEffect;
		public AuroraEffect auroraEffect;
		public GasGiantEffect gasGiantEffect;
		public GasGiantSettings gasGiantSettings;
		public CloudEffect cloudEffect;
		public CloudSettings[] cloudLayers;

		private readonly CelestialBodyShading shading;

		public EffectHolder(CelestialBodyGenerator generator)
		{
			this.generator = generator;
			shading = generator.body.shading;
			if (generator.body.shading.hasOcean && generator.body.shading.oceanSettings)
			{
				oceanEffect = new OceanEffect();
			}

			if (generator.body.shading.hasAtmosphere && generator.body.shading.atmosphereSettings)
			{
				atmosphereEffect = new AtmosphereEffect();
				if (HasAurora(generator.body.shading))
				{
					auroraEffect = new AuroraEffect();
				}
			}

			var layers = generator.body.shading.CloudLayers;
			if (layers.Length > 0)
			{
				cloudLayers = layers;
				cloudEffect = new CloudEffect();
			}

			if (generator.body.shading is GasGiantShading gasShading && gasShading.gasSettings && gasShading.gasSettings.enabled)
			{
				gasGiantSettings = gasShading.gasSettings;
				gasGiantEffect = new GasGiantEffect();
			}
		}

		private static bool HasAurora(CelestialBodyShading shading)
		{
			return shading.auroraSettings && shading.auroraSettings.enabled && shading.auroraSettings.shader;
		}

		// Whether this holder was built for the generator's current settings
		public bool Matches(CelestialBodyGenerator g)
		{
			if (!g || g.body == null || !g.body.shading)
			{
				return false;
			}

			var shading = g.body.shading;
			var gas = shading is GasGiantShading gasShading && gasShading.gasSettings && gasShading.gasSettings.enabled ? gasShading.gasSettings : null;
			var layers = shading.CloudLayers;
			var sameClouds = cloudLayers == null ? layers.Length == 0 : System.Linq.Enumerable.SequenceEqual(layers, cloudLayers);
			return shading == this.shading
				&& (oceanEffect != null) == (shading.hasOcean && shading.oceanSettings)
				&& (atmosphereEffect != null) == (shading.hasAtmosphere && shading.atmosphereSettings)
				&& (auroraEffect != null) == (shading.hasAtmosphere && shading.atmosphereSettings && HasAurora(shading))
				&& sameClouds
				&& gas == gasGiantSettings;
		}

		public void Release()
		{
			cloudEffect?.Release();
		}

		// Radius of the outermost effect around the planet: atmosphere, gas envelope or ocean
		public float EffectRadius()
		{
			var radius = generator.BodyScale;
			var shading = generator.body.shading;
			if (atmosphereEffect != null)
			{
				radius = Mathf.Max(radius, shading.atmosphereSettings.AtmosphereRadius01 * generator.BodyScale);
			}

			if (gasGiantEffect != null)
			{
				radius = Mathf.Max(radius, (1 + gasGiantSettings.gasScale) * generator.BodyScale);
			}

			if (oceanEffect != null)
			{
				radius = Mathf.Max(radius, generator.GetOceanRadius());
			}

			if (cloudEffect != null)
			{
				foreach (var layer in cloudLayers)
				{
					radius = Mathf.Max(radius, layer.shellRadius.y * generator.BodyScale);
				}
			}

			return radius;
		}

		public float DstFromSurface(Vector3 viewPos)
		{
			return Mathf.Max(0, (generator.transform.position - viewPos).magnitude - generator.BodyScale);
		}
	}

	private void SortFarToNear(Vector3 viewPos)
	{
		for (var i = 0; i < effectHolders.Count; i++)
		{
			var dstToSurface = effectHolders[i].DstFromSurface(viewPos);
			sortDistances.Add(dstToSurface);
		}

		for (var i = 0; i < effectHolders.Count - 1; i++)
		{
			for (var j = i + 1; j > 0; j--)
			{
				if (sortDistances[j - 1] < sortDistances[j])
				{
					var tempDst = sortDistances[j - 1];
					var temp = effectHolders[j - 1];
					sortDistances[j - 1] = sortDistances[j];
					sortDistances[j] = tempDst;
					effectHolders[j - 1] = effectHolders[j];
					effectHolders[j] = temp;
				}
			}
		}
	}
}