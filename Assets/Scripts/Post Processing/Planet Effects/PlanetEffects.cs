using System.Collections.Generic;
using UnityEngine;

/*
	Responsible for rendering oceans and atmospheres as post processing effect
*/

[CreateAssetMenu(menuName = "PostProcessing/PlanetEffects")]
public class PlanetEffects : PostProcessingEffect
{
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

	private List<EffectHolder> effectHolders;
	private List<float> sortDistances;

	private List<Material> postProcessingMaterials;
	private bool active = true;

	public override void Render(RenderTexture source, RenderTexture destination)
	{
		var materials = GetMaterials();
		CustomPostProcessing.RenderMaterials(source, destination, materials);
	}

	private void Init()
	{
		if (effectHolders == null || effectHolders.Count == 0 || !Application.isPlaying)
		{
			// In edit mode this runs every frame so settings changes show up; reuse holders whose settings haven't
			// changed rather than recreating their materials and render targets each frame
			var previous = effectHolders;
			var generators = FindObjectsOfType<CelestialBodyGenerator>();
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
			var cam = Camera.current;
			var camPos = cam.transform.position;

			SortFarToNear(camPos);
			GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);

			for (var i = 0; i < effectHolders.Count; i++)
			{
				var effectHolder = effectHolders[i];
				// Each effect is a full-screen pass, so skip planets whose effects are off-screen this frame
				var pixelSize = float.MaxValue;
				if (cullEffects && !IsOnScreen(cam, effectHolder, out pixelSize))
				{
					continue;
				}

				Material underwaterMaterial = null;
				// Oceans
				if (displayOceans)
				{
					if (effectHolder.oceanEffect != null)
					{
						effectHolder.oceanEffect.UpdateSettings(effectHolder.generator, oceanShader);

						var camDstFromCentre = (camPos - effectHolder.generator.transform.position).magnitude;
						if (camDstFromCentre < effectHolder.generator.GetOceanRadius())
						{
							underwaterMaterial = effectHolder.oceanEffect.GetMaterial();
						}
						else
						{
							postProcessingMaterials.Add(effectHolder.oceanEffect.GetMaterial());
						}
					}
				}

				// Gas giant envelopes (drawn over the liquid surface, like an atmosphere)
				if (displayGasGiants)
				{
					if (effectHolder.gasGiantEffect != null)
					{
						effectHolder.gasGiantEffect.UpdateSettings(effectHolder.generator, effectHolder.gasGiantSettings);
						postProcessingMaterials.Add(effectHolder.gasGiantEffect.GetMaterial());
					}
				}

				// Clouds sit above the ocean and gas envelope, but below the atmosphere's haze
				if (displayClouds && effectHolder.cloudEffect != null && pixelSize >= cloudMinPixelSize && cloudShader && cloudCompositeShader)
				{
					postProcessingMaterials.Add(effectHolder.cloudEffect.Render(effectHolder.generator, effectHolder.cloudSettings, this, cam, effectHolder.gasGiantSettings));
				}

				// Atmospheres
				if (displayAtmospheres)
				{
					if (effectHolder.atmosphereEffect != null && pixelSize >= minPixelSize)
					{
						effectHolder.atmosphereEffect.UpdateSettings(effectHolder.generator);
						postProcessingMaterials.Add(effectHolder.atmosphereEffect.GetMaterial());
					}
				}

				if (underwaterMaterial != null)
				{
					postProcessingMaterials.Add(underwaterMaterial);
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

	private float CalculateMaxClippingDst(Camera cam)
	{
		var halfHeight = cam.nearClipPlane * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
		var halfWidth = halfHeight * cam.aspect;
		var dstToNearClipPlaneCorner = new Vector3(halfWidth, halfHeight, cam.nearClipPlane).magnitude;
		return dstToNearClipPlaneCorner;
	}

	public class EffectHolder
	{
		public CelestialBodyGenerator generator;
		public OceanEffect oceanEffect;
		public AtmosphereEffect atmosphereEffect;
		public GasGiantEffect gasGiantEffect;
		public GasGiantSettings gasGiantSettings;
		public CloudEffect cloudEffect;
		public CloudSettings cloudSettings;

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
			}

			if (generator.body.shading.cloudSettings && generator.body.shading.cloudSettings.enabled)
			{
				cloudSettings = generator.body.shading.cloudSettings;
				cloudEffect = new CloudEffect();
			}

			if (generator.body.shading is GasGiantShading gasShading && gasShading.gasSettings && gasShading.gasSettings.enabled)
			{
				gasGiantSettings = gasShading.gasSettings;
				gasGiantEffect = new GasGiantEffect();
			}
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
			var clouds = shading.cloudSettings && shading.cloudSettings.enabled ? shading.cloudSettings : null;
			return shading == this.shading
				&& (oceanEffect != null) == (shading.hasOcean && shading.oceanSettings)
				&& (atmosphereEffect != null) == (shading.hasAtmosphere && shading.atmosphereSettings)
				&& clouds == cloudSettings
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
				radius = Mathf.Max(radius, (1 + shading.atmosphereSettings.atmosphereScale) * generator.BodyScale);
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
				radius = Mathf.Max(radius, cloudSettings.shellRadius.y * generator.BodyScale);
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