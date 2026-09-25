using UnityEngine;

/// Renders one planet's clouds into a low-resolution target (they only need the depth buffer, not the scene colour),
/// and provides the composite material that blends them into the post-processing chain at the right point.
public class CloudEffect
{
	private Material cloudMaterial;
	private Material compositeMaterial;
	private RenderTexture cloudTarget;
	private Light sun;

	public Material Render(CelestialBodyGenerator generator, CloudSettings settings, PlanetEffects shared, Camera cam, GasGiantSettings gas = null)
	{
		if (cloudMaterial == null)
		{
			cloudMaterial = new Material(shared.cloudShader) { hideFlags = HideFlags.DontSave };
			compositeMaterial = new Material(shared.cloudCompositeShader) { hideFlags = HideFlags.DontSave };
		}

		var divisor = Mathf.Max(1, shared.cloudResolutionDivisor);
		var width = Mathf.Max(1, cam.pixelWidth / divisor);
		var height = Mathf.Max(1, cam.pixelHeight / divisor);
		if (cloudTarget == null || cloudTarget.width != width || cloudTarget.height != height)
		{
			if (cloudTarget != null)
			{
				cloudTarget.Release();
			}

			cloudTarget = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf)
			{
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				name = "Planet Clouds",
				hideFlags = HideFlags.DontSave
			};
			cloudTarget.Create();
		}

		if (sun == null)
		{
			sun = Object.FindObjectOfType<SunShadowCaster>()?.GetComponent<Light>();
		}

		var transform = generator.transform;
		var dirToSun = sun ? (sun.transform.position - transform.position).normalized : Vector3.up;

		settings.SetProperties(cloudMaterial);
		cloudMaterial.SetTexture("NoiseTex", CloudNoise.Shape(shared.cloudNoiseCompute));
		cloudMaterial.SetTexture("DetailNoiseTex", CloudNoise.Detail(shared.cloudNoiseCompute));
		cloudMaterial.SetTexture("BlueNoise", shared.cloudBlueNoise);
		cloudMaterial.SetMatrix("worldToPlanet", transform.worldToLocalMatrix);
		cloudMaterial.SetFloat("planetRadius", generator.BodyScale);
		cloudMaterial.SetFloat("oceanRadius01", generator.GetOceanRadius() / generator.BodyScale);
		cloudMaterial.SetVector("dirToSun", transform.InverseTransformDirection(dirToSun).normalized);

		// On a gas giant the clouds sit inside the gas envelope: the gas above them veils them, so they fade into it
		var hasGas = gas != null && gas.enabled;
		cloudMaterial.SetFloat("gasRadius01", hasGas ? 1 + gas.gasScale : 0);
		cloudMaterial.SetFloat("gasDensity", hasGas ? gas.density : 0);
		cloudMaterial.SetFloat("gasFalloff", hasGas ? gas.densityFalloff : 1);

		// The source texture is unused (the clouds only read depth), so blit from nothing into the cloud target
		Graphics.Blit(null, cloudTarget, cloudMaterial);

		compositeMaterial.SetTexture("_CloudTex", cloudTarget);
		compositeMaterial.SetFloat("surfaceTint", settings.surfaceTint);
		return compositeMaterial;
	}

	public void Release()
	{
		if (cloudTarget != null)
		{
			cloudTarget.Release();
			Object.DestroyImmediate(cloudTarget);
		}

		if (cloudMaterial != null)
		{
			Object.DestroyImmediate(cloudMaterial);
			Object.DestroyImmediate(compositeMaterial);
		}
	}
}
