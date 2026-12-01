using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

/// Renders one planet's clouds into a low-resolution target (they only need the depth buffer, not the scene colour),
/// and provides the composite material that blends them into the post-processing chain at the right point.
public class CloudEffect
{
	private static readonly int BakedOpticalDepthId = Shader.PropertyToID("_BakedOpticalDepth");
	private static readonly int CloudTexId = Shader.PropertyToID("_CloudTex");
	private static readonly int CloudTransmittanceId = Shader.PropertyToID("_CloudTransmittance");
	private static readonly int FlowAId = Shader.PropertyToID("_FlowA");
	private static readonly int FlowBId = Shader.PropertyToID("_FlowB");
	private static readonly int AtmosphereBase01Id = Shader.PropertyToID("atmosphereBase01");
	private static readonly int AtmosphereRadius01Id = Shader.PropertyToID("atmosphereRadius01");
	private static readonly int BlueNoiseId = Shader.PropertyToID("BlueNoise");
	private static readonly int DetailNoiseTexId = Shader.PropertyToID("DetailNoiseTex");
	private static readonly int DirToSunId = Shader.PropertyToID("dirToSun");
	private static readonly int FlowRotationSpeedId = Shader.PropertyToID("flowRotationSpeed");
	private static readonly int GasDensityId = Shader.PropertyToID("gasDensity");
	private static readonly int GasFalloffId = Shader.PropertyToID("gasFalloff");
	private static readonly int GasRadius01Id = Shader.PropertyToID("gasRadius01");
	private static readonly int LayerColourId = Shader.PropertyToID("layerColour");
	private static readonly int LayerHazeId = Shader.PropertyToID("layerHaze");
	private static readonly int LayerHazeAbsorptionId = Shader.PropertyToID("layerHazeAbsorption");
	private static readonly int LayerHazeFalloffId = Shader.PropertyToID("layerHazeFalloff");
	private static readonly int LayerMotionId = Shader.PropertyToID("layerMotion");
	private static readonly int LayerShapeId = Shader.PropertyToID("layerShape");
	private static readonly int LayerShellId = Shader.PropertyToID("layerShell");
	private static readonly int LayerVarietyId = Shader.PropertyToID("layerVariety");
	private static readonly int NoiseTexId = Shader.PropertyToID("NoiseTex");
	private static readonly int NumLayersId = Shader.PropertyToID("numLayers");
	private static readonly int OceanRadius01Id = Shader.PropertyToID("oceanRadius01");
	private static readonly int PlanetRadiusId = Shader.PropertyToID("planetRadius");
	private static readonly int ScatteringCoefficientsId = Shader.PropertyToID("scatteringCoefficients");
	private static readonly int ShadowRadius01Id = Shader.PropertyToID("shadowRadius01");
	private static readonly int ShellRadius01Id = Shader.PropertyToID("shellRadius01");
	private static readonly int SurfaceTintId = Shader.PropertyToID("surfaceTint");
	private static readonly int UseFlowId = Shader.PropertyToID("useFlow");
	private static readonly int WorldToPlanetId = Shader.PropertyToID("worldToPlanet");

	/// What the cloud march costs on the GPU: Sampler.GetRecorder()'s gpuElapsedNanoseconds, while enabled
	public static readonly CustomSampler Sampler = CustomSampler.Create("Planet Clouds", true);

	private Material cloudMaterial;
	private Material compositeMaterial;
	private RenderTexture cloudTarget;
	private RenderTexture depthTarget;
	private readonly RenderTargetIdentifier[] targets = new RenderTargetIdentifier[2];
	private Light sun;

	private readonly Vector4[] shells = new Vector4[MaxLayers];
	private readonly Vector4[] shapes = new Vector4[MaxLayers];
	private readonly Vector4[] colours = new Vector4[MaxLayers];
	private readonly Vector4[] varieties = new Vector4[MaxLayers];
	private readonly Vector4[] motions = new Vector4[MaxLayers];
	private readonly Vector4[] hazes = new Vector4[MaxLayers];
	private readonly Vector4[] hazeProfiles = new Vector4[MaxLayers];
	private readonly Vector4[] hazeAbsorptions = new Vector4[MaxLayers];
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
		int divisor = cam.pixelWidth < 1280 ? 1 : Mathf.Max(1, shared.cloudResolutionDivisor);
		int width = Mathf.Max(1, cam.pixelWidth / divisor);
		int height = Mathf.Max(1, cam.pixelHeight / divisor);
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
			sun = Object.FindFirstObjectByType<SunShadowCaster>()?.GetComponent<Light>();
		}

		Transform transform = generator.transform;
		Vector3 dirToSun = sun ? (sun.transform.position - transform.position).normalized : Vector3.up;

		// The first layer sets the lighting shared by all layers; every layer brings its own height, shape and colour
		CloudSettings settings = layers[0];
		settings.SetSharedProperties(cloudMaterial);
		Vector2 shell = new Vector2(float.MaxValue, 0);
		int count = Mathf.Min(layers.Count, MaxLayers);
		for (int i = 0; i < MaxLayers; i++)
		{
			if (i < count)
			{
				layers[i].GetLayer(out shells[i], out shapes[i], out colours[i], out varieties[i], out motions[i], out hazes[i], out hazeProfiles[i], out hazeAbsorptions[i], settings.lightAbsorptionThroughCloud);
				shell = new Vector2(Mathf.Min(shell.x, layers[i].shellRadius.x), Mathf.Max(shell.y, layers[i].shellRadius.y));
			}
			else
			{
				shells[i] = shapes[i] = colours[i] = varieties[i] = motions[i] = hazes[i] = hazeProfiles[i] = hazeAbsorptions[i] = Vector4.zero;
			}
		}

		cloudMaterial.SetInt(NumLayersId, count);
		cloudMaterial.SetVector(ShellRadius01Id, shell);
		cloudMaterial.SetVectorArray(LayerShellId, shells);
		cloudMaterial.SetVectorArray(LayerShapeId, shapes);
		cloudMaterial.SetVectorArray(LayerColourId, colours);
		cloudMaterial.SetVectorArray(LayerVarietyId, varieties);
		cloudMaterial.SetVectorArray(LayerMotionId, motions);
		cloudMaterial.SetVectorArray(LayerHazeId, hazes);
		cloudMaterial.SetVectorArray(LayerHazeFalloffId, hazeProfiles);
		cloudMaterial.SetVectorArray(LayerHazeAbsorptionId, hazeAbsorptions);
		cloudMaterial.SetTexture(NoiseTexId, CloudNoise.Shape(shared.cloudNoiseCompute));
		cloudMaterial.SetTexture(DetailNoiseTexId, CloudNoise.Detail(shared.cloudNoiseCompute));
		cloudMaterial.SetTexture(BlueNoiseId, shared.cloudBlueNoise);
		cloudMaterial.SetMatrix(WorldToPlanetId, transform.worldToLocalMatrix);
		cloudMaterial.SetFloat(PlanetRadiusId, generator.BodyScale);
		cloudMaterial.SetFloat(OceanRadius01Id, ignoreLiquid ? 0 : generator.GetOceanRadius() / generator.BodyScale);
		cloudMaterial.SetVector(DirToSunId, transform.InverseTransformDirection(dirToSun).normalized);

		// Sunlight and sky light reaching the clouds come from the planet's atmosphere, using its own numbers
		CelestialBodyShading shading = generator.body.shading;
		AtmosphereSettings atmosphere = shading.hasAtmosphere && shading.atmosphereSettings ? shading.atmosphereSettings : null;
		cloudMaterial.SetFloat(AtmosphereRadius01Id, atmosphere ? atmosphere.AtmosphereRadius01 : 0);
		cloudMaterial.SetFloat(AtmosphereBase01Id, atmosphere ? atmosphere.baseRadius : 1);
		if (atmosphere)
		{
			cloudMaterial.SetTexture(BakedOpticalDepthId, atmosphere.OpticalDepthTexture);
			cloudMaterial.SetVector(ScatteringCoefficientsId, atmosphere.ScatteringCoefficients);
		}

		// On a gas giant the clouds sit inside the gas envelope: the gas above them veils them, so they fade into it
		// (the gas's flow bake still guides the clouds when the envelope itself is hidden)
		bool hasGas = gas != null && gas.enabled && !ignoreGas;
		cloudMaterial.SetFloat(GasRadius01Id, hasGas ? 1 + gas.gasScale : 0);
		cloudMaterial.SetFloat(GasDensityId, hasGas ? gas.density : 0);
		cloudMaterial.SetFloat(GasFalloffId, hasGas ? gas.densityFalloff : 1);
		// Gas giants' cloud layers can reach far below the nominal radius, down to the liquid; only that shadows them
		float liquid01 = generator.GetOceanRadius() / generator.BodyScale;
		// With the liquid hidden, the innermost cloud layer's base stands in for the body that shadows the night side
		float innermost = float.MaxValue;
		foreach (CloudSettings layer in layers)
		{
			innermost = Mathf.Min(innermost, layer.shellRadius.x);
		}

		bool gasGiant = generator.body.shading is GasGiantShading;
		cloudMaterial.SetFloat(ShadowRadius01Id, ignoreLiquid ? innermost * 0.98f : gasGiant && liquid01 > 0 ? liquid01 : 1);

		// Lamps shining into the clouds, and rooms the clouds stay out of (a station's), near this planet
		CloudLocals.Apply(cloudMaterial, transform, 200f / generator.BodyScale);

		// Follow the gas giant's baked flow, if it has one
		bool flow = gas != null && gas.enabled && gas.FlowReady;
		cloudMaterial.SetFloat(UseFlowId, flow ? 1 : 0);
		if (flow)
		{
			cloudMaterial.SetTexture(FlowAId, gas.FlowA);
			cloudMaterial.SetTexture(FlowBId, gas.FlowB);
			cloudMaterial.SetFloat(FlowRotationSpeedId, gas.rotationSpeed);
		}

		compositeMaterial.SetTexture(CloudTexId, cloudTarget);
		compositeMaterial.SetTexture(CloudTransmittanceId, depthTarget);
		compositeMaterial.SetFloat(SurfaceTintId, settings.surfaceTint);
		return compositeMaterial;
	}

	/// Draws the clouds into both targets: cloud light and transmittance, and cloud distance. Render only sets them up,
	/// because the render graph records a frame before running it: a draw made while recording reads the last camera's
	/// depth and matrices, and the ground stops no ray. This call belongs in the frame, once this camera's depth exists.
	public void Draw(CommandBuffer cmd)
	{
		targets[0] = cloudTarget;
		targets[1] = depthTarget;
		cmd.BeginSample(Sampler);
		cmd.SetRenderTarget(targets, cloudTarget.depthBuffer);
		cmd.DrawProcedural(Matrix4x4.identity, cloudMaterial, 0, MeshTopology.Triangles, 3);
		cmd.EndSample(Sampler);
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
