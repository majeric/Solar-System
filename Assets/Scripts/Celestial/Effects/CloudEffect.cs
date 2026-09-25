using UnityEngine;

/// Renders one planet's clouds into a low-resolution target (they only need the depth buffer, not the scene colour),
/// and provides the composite material that blends them into the post-processing chain at the right point.
public class CloudEffect
{
	private Material cloudMaterial;
	private Material compositeMaterial;
	private RenderTexture cloudTarget;
	private RenderTexture depthTarget;
	private readonly RenderBuffer[] targets = new RenderBuffer[2];
	private Light sun;

	private readonly Vector4[] shells = new Vector4[MaxLayers];
	private readonly Vector4[] shapes = new Vector4[MaxLayers];
	private readonly Vector4[] colours = new Vector4[MaxLayers];
	private readonly Vector4[] varieties = new Vector4[MaxLayers];
	private readonly Vector4[] motions = new Vector4[MaxLayers];
	private readonly Vector4[] hazes = new Vector4[MaxLayers];
	private readonly Vector4[] hazeProfiles = new Vector4[MaxLayers];
	private const int MaxLayers = 4;

	/// ignoreLiquid: the liquid is hidden (Planet Workshop), so the clouds neither stop at it nor are shadowed by it
	public Material Render(CelestialBodyGenerator generator, System.Collections.Generic.IReadOnlyList<CloudSettings> layers, PlanetEffects shared, Camera cam, GasGiantSettings gas = null, bool ignoreLiquid = false, bool ignoreGas = false)
	{
		if (cloudMaterial == null)
		{
			cloudMaterial = new Material(shared.cloudShader) { hideFlags = HideFlags.DontSave };
			compositeMaterial = new Material(shared.cloudCompositeShader) { hideFlags = HideFlags.DontSave };
		}

		// Small views (e.g. a docked Game view) render the clouds at full resolution: at half of an already small size,
		// cloud edges go soft and the atmosphere shows through them as a thick band around the limb
		var divisor = cam.pixelWidth < 1280 ? 1 : Mathf.Max(1, shared.cloudResolutionDivisor);
		var width = Mathf.Max(1, cam.pixelWidth / divisor);
		var height = Mathf.Max(1, cam.pixelHeight / divisor);
		if (cloudTarget == null || cloudTarget.width != width || cloudTarget.height != height)
		{
			// Destroy (not just release) the old targets when the view size changes, or every resize leaks them
			if (cloudTarget != null)
			{
				cloudTarget.Release();
				Object.DestroyImmediate(cloudTarget);
			}

			cloudTarget = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf)
			{
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				name = "Planet Clouds",
				hideFlags = HideFlags.DontSave
			};
			cloudTarget.Create();

			if (depthTarget != null)
			{
				depthTarget.Release();
				Object.DestroyImmediate(depthTarget);
			}

			// rgb = transmittance per colour channel (haze filters colour), a = distance to the cloud
			depthTarget = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf)
			{
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				name = "Planet Cloud Distance",
				hideFlags = HideFlags.DontSave
			};
			depthTarget.Create();
		}

		if (sun == null)
		{
			sun = Object.FindObjectOfType<SunShadowCaster>()?.GetComponent<Light>();
		}

		var transform = generator.transform;
		var dirToSun = sun ? (sun.transform.position - transform.position).normalized : Vector3.up;

		// The first layer sets the lighting shared by all layers; every layer brings its own height, shape and colour
		var settings = layers[0];
		settings.SetSharedProperties(cloudMaterial);
		var shell = new Vector2(float.MaxValue, 0);
		var count = Mathf.Min(layers.Count, MaxLayers);
		for (var i = 0; i < MaxLayers; i++)
		{
			if (i < count)
			{
				layers[i].GetLayer(out shells[i], out shapes[i], out colours[i], out varieties[i], out motions[i], out hazes[i], out hazeProfiles[i], settings.lightAbsorptionThroughCloud);
				shell = new Vector2(Mathf.Min(shell.x, layers[i].shellRadius.x), Mathf.Max(shell.y, layers[i].shellRadius.y));
			}
			else
			{
				shells[i] = shapes[i] = colours[i] = varieties[i] = motions[i] = hazes[i] = hazeProfiles[i] = Vector4.zero;
			}
		}

		cloudMaterial.SetInt("numLayers", count);
		cloudMaterial.SetVector("shellRadius01", shell);
		cloudMaterial.SetVectorArray("layerShell", shells);
		cloudMaterial.SetVectorArray("layerShape", shapes);
		cloudMaterial.SetVectorArray("layerColour", colours);
		cloudMaterial.SetVectorArray("layerVariety", varieties);
		cloudMaterial.SetVectorArray("layerMotion", motions);
		cloudMaterial.SetVectorArray("layerHaze", hazes);
		cloudMaterial.SetVectorArray("layerHazeFalloff", hazeProfiles);
		cloudMaterial.SetTexture("NoiseTex", CloudNoise.Shape(shared.cloudNoiseCompute));
		cloudMaterial.SetTexture("DetailNoiseTex", CloudNoise.Detail(shared.cloudNoiseCompute));
		cloudMaterial.SetTexture("BlueNoise", shared.cloudBlueNoise);
		cloudMaterial.SetMatrix("worldToPlanet", transform.worldToLocalMatrix);
		cloudMaterial.SetFloat("planetRadius", generator.BodyScale);
		cloudMaterial.SetFloat("oceanRadius01", ignoreLiquid ? 0 : generator.GetOceanRadius() / generator.BodyScale);
		cloudMaterial.SetVector("dirToSun", transform.InverseTransformDirection(dirToSun).normalized);

		// Sunlight and sky light reaching the clouds come from the planet's atmosphere, using its own numbers
		var shading = generator.body.shading;
		var atmosphere = shading.hasAtmosphere && shading.atmosphereSettings ? shading.atmosphereSettings : null;
		cloudMaterial.SetFloat("atmosphereRadius01", atmosphere ? atmosphere.AtmosphereRadius01 : 0);
		cloudMaterial.SetFloat("atmosphereBase01", atmosphere ? atmosphere.baseRadius : 1);
		if (atmosphere)
		{
			cloudMaterial.SetTexture("_BakedOpticalDepth", atmosphere.OpticalDepthTexture);
			cloudMaterial.SetVector("scatteringCoefficients", atmosphere.ScatteringCoefficients);
		}

		// On a gas giant the clouds sit inside the gas envelope: the gas above them veils them, so they fade into it
		// (the gas's flow bake still guides the clouds when the envelope itself is hidden)
		var hasGas = gas != null && gas.enabled && !ignoreGas;
		cloudMaterial.SetFloat("gasRadius01", hasGas ? 1 + gas.gasScale : 0);
		cloudMaterial.SetFloat("gasDensity", hasGas ? gas.density : 0);
		cloudMaterial.SetFloat("gasFalloff", hasGas ? gas.densityFalloff : 1);
		// Gas giants' cloud layers can reach far below the nominal radius, down to the liquid; only that shadows them
		var liquid01 = generator.GetOceanRadius() / generator.BodyScale;
		// With the liquid hidden, the innermost cloud layer's base stands in for the body that shadows the night side
		var innermost = float.MaxValue;
		foreach (var layer in layers)
		{
			innermost = Mathf.Min(innermost, layer.shellRadius.x);
		}

		var gasGiant = generator.body.shading is GasGiantShading;
		cloudMaterial.SetFloat("shadowRadius01", ignoreLiquid ? innermost * 0.98f : gasGiant && liquid01 > 0 ? liquid01 : 1);

		// Follow the gas giant's baked flow, if it has one
		var flow = gas != null && gas.enabled && gas.FlowReady;
		cloudMaterial.SetFloat("useFlow", flow ? 1 : 0);
		if (flow)
		{
			cloudMaterial.SetTexture("_FlowA", gas.FlowA);
			cloudMaterial.SetTexture("_FlowB", gas.FlowB);
			cloudMaterial.SetFloat("flowRotationSpeed", gas.rotationSpeed);
		}

		// Draw a full-screen quad into both targets: cloud light and transmittance, and cloud distance
		var previous = RenderTexture.active;
		targets[0] = cloudTarget.colorBuffer;
		targets[1] = depthTarget.colorBuffer;
		Graphics.SetRenderTarget(targets, cloudTarget.depthBuffer);
		cloudMaterial.SetPass(0);
		GL.PushMatrix();
		GL.LoadOrtho();
		GL.Begin(GL.QUADS);
		GL.TexCoord2(0, 0);
		GL.Vertex3(0, 0, 0);
		GL.TexCoord2(1, 0);
		GL.Vertex3(1, 0, 0);
		GL.TexCoord2(1, 1);
		GL.Vertex3(1, 1, 0);
		GL.TexCoord2(0, 1);
		GL.Vertex3(0, 1, 0);
		GL.End();
		GL.PopMatrix();
		RenderTexture.active = previous;

		compositeMaterial.SetTexture("_CloudTex", cloudTarget);
		compositeMaterial.SetTexture("_CloudTransmittance", depthTarget);
		compositeMaterial.SetFloat("surfaceTint", settings.surfaceTint);
		return compositeMaterial;
	}

	/// The last render's cloud light/transmittance and cloud distance (planet radii), for the atmosphere pass
	public RenderTexture CloudTexture => cloudTarget;

	public RenderTexture DistanceTexture => depthTarget;

	public void Release()
	{
		if (depthTarget != null)
		{
			depthTarget.Release();
			Object.DestroyImmediate(depthTarget);
		}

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
