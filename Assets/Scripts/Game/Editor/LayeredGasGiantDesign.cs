using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// The layered gas giant design worked out on Jupiter in the Planet Workshop, applied to any gas giant: no visible
/// gas envelope; two stacked cloud layers (0.9-1.0 R over 0.8-0.9 R), each with a scattering haze a lighter shade of
/// its clouds, swirled by the flow bake; and a murky liquid core at 0.8 R with no shine. Each planet keeps its own
/// colours and a flow style that suits it.
public static class LayeredGasGiantDesign
{
	private const string CloudFolder = "Assets/Celestial Body/Clouds";
	private const string UpperTemplate = CloudFolder + "/Jupiter Clouds.asset";
	private const string LowerTemplate = CloudFolder + "/Jupiter Lime Layer.asset";
	private const string FlowCompute = "Assets/Scripts/Celestial/Shaders/Compute/Other/GasFlowBake.compute";

	public class Style
	{
		public Color upper;
		public Color lower;
		public Color coreSurface;
		public Color coreDeep;
		public float bandCount = 10;
		public float jetStrength = 1.4f;
		public float turbulence = 0.5f;
		public float turbulenceScale = 3;
		public int vortexCount = 12;
		public Vector2 vortexSize = new(0.03f, 0.1f);
		public float vortexSpin = 2;
		public bool greatSpot;
		public int seed = 1;
	}

	// Colours from each planet's own band palette; flow styles exaggerated for the caricature
	public static readonly Dictionary<string, Style> Styles = new()
	{
		// Pale gold over deeper ochre, many calm bands
		["Saturn"] = new Style
		{
			upper = new Color(0.95f, 0.85f, 0.6f), lower = new Color(0.8f, 0.6f, 0.33f),
			coreSurface = new Color(0.55f, 0.37f, 0.16f), coreDeep = new Color(0.14f, 0.08f, 0.03f),
			bandCount = 16, jetStrength = 1.2f, turbulence = 0.3f, vortexCount = 6, vortexSpin = 1.5f, seed = 7
		},
		// Pale cyan over teal, almost featureless
		["Uranus"] = new Style
		{
			upper = new Color(0.64f, 0.91f, 0.94f), lower = new Color(0.33f, 0.68f, 0.76f),
			coreSurface = new Color(0.14f, 0.4f, 0.5f), coreDeep = new Color(0.02f, 0.08f, 0.12f),
			bandCount = 6, jetStrength = 0.8f, turbulence = 0.2f, vortexCount = 3, vortexSpin = 1, seed = 11
		},
		// Bright blue over deep blue, with a large dark spot
		["Neptune"] = new Style
		{
			upper = new Color(0.42f, 0.57f, 0.97f), lower = new Color(0.14f, 0.24f, 0.75f),
			coreSurface = new Color(0.08f, 0.13f, 0.45f), coreDeep = new Color(0.01f, 0.02f, 0.1f),
			bandCount = 8, jetStrength = 1.4f, turbulence = 0.45f, vortexCount = 8, vortexSpin = 2.5f, greatSpot = true, seed = 5
		},
		// The Sleeping Giant's lavender over deep indigo, Jupiter-like turbulence
		["Sleeping Giant"] = new Style
		{
			upper = new Color(0.7f, 0.42f, 0.96f), lower = new Color(0.32f, 0.1f, 0.62f),
			coreSurface = new Color(0.26f, 0.06f, 0.4f), coreDeep = new Color(0.05f, 0.01f, 0.1f),
			bandCount = 7, jetStrength = 1.6f, turbulence = 0.55f, vortexCount = 18, vortexSpin = 2, greatSpot = true, seed = 3
		}
	};

	[MenuItem("Tools/Apply Layered Gas Giant Design")]
	public static void ApplyToAll()
	{
		string report = "";
		foreach (string guid in AssetDatabase.FindAssets("t:CelestialBodySettings"))
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			CelestialBodySettings body = AssetDatabase.LoadAssetAtPath<CelestialBodySettings>(path);
			if (body && body.shading is GasGiantShading)
			{
				string name = System.IO.Path.GetFileNameWithoutExtension(path);
				if (Apply(body, System.IO.Path.GetDirectoryName(path).Replace('\\', '/'), name))
				{
					report += name + " ";
				}
			}
		}

		AssetDatabase.SaveAssets();
		Debug.Log("Layered gas giant design applied to: " + report);
	}

	/// Applies the design to one gas giant. Jupiter keeps its own hand-tuned layers and core colours; the others get
	/// layers made from Jupiter's in their own colours. Returns false if the body isn't a gas giant with a style.
	public static bool Apply(CelestialBodySettings body, string folder, string name)
	{
		if (!(body.shading is GasGiantShading shading) || !shading.gasSettings)
		{
			return false;
		}

		bool isJupiter = name == "Jupiter";
		if (!isJupiter && !Styles.ContainsKey(name))
		{
			return false;
		}

		GasGiantSettings gas = shading.gasSettings;
		gas.renderEnvelope = false;
		gas.useFlowBake = true;
		gas.flowCompute = AssetDatabase.LoadAssetAtPath<ComputeShader>(FlowCompute);
		gas.fineFlowStrength = 0;

		if (isJupiter)
		{
			shading.cloudSettings = AssetDatabase.LoadAssetAtPath<CloudSettings>(UpperTemplate);
			shading.extraCloudLayers = new[] { AssetDatabase.LoadAssetAtPath<CloudSettings>(LowerTemplate) };
		}
		else
		{
			Style style = Styles[name];
			CloudSettings upper = CopyLayer(UpperTemplate, $"{folder}/{name} Upper Clouds.asset");
			CloudSettings lower = CopyLayer(LowerTemplate, $"{folder}/{name} Lower Clouds.asset");
			Colour(upper, style.upper, 0);
			Colour(lower, style.lower, 137);
			shading.cloudSettings = upper;
			shading.extraCloudLayers = new[] { lower };

			// The core: Jupiter's murky, shine-free liquid in this planet's colours
			CelestialBodySettings template = AssetDatabase.LoadAssetAtPath<CelestialBodySettings>("Assets/Celestial Body/Real Solar System/Jupiter/Jupiter.asset");
			OceanSettings liquid = shading.oceanSettings;
			if (liquid && template && template.shading.oceanSettings)
			{
				OceanSettings source = template.shading.oceanSettings;
				liquid.swellSteepness = 0;
				liquid.detailStrength = 0;
				liquid.specularCol = Color.black;
				liquid.smoothness = 0;
				liquid.depthMultiplier = source.depthMultiplier;
				liquid.alphaMultiplier = source.alphaMultiplier;
				liquid.depthDarkening = source.depthDarkening;
				liquid.colA = style.coreSurface;
				liquid.colB = style.coreDeep;
				EditorUtility.SetDirty(liquid);
			}

			// Flow style
			gas.flowResolution = 1024;
			gas.flowSupersample = 1;
			gas.flowSteps = 300;
			gas.flowDuration = 1;
			gas.bandCount = style.bandCount;
			gas.flowJetStrength = style.jetStrength;
			gas.turbulenceStrength = style.turbulence;
			gas.turbulenceScale = style.turbulenceScale;
			gas.turbulenceEvolution = 1.2f;
			gas.vortexCount = style.vortexCount;
			gas.vortexSize = style.vortexSize;
			gas.vortexSpin = style.vortexSpin;
			gas.greatSpot = style.greatSpot;
			gas.flowSeed = style.seed;
			gas.colourNoise = 0.1f;
			gas.cloudHistory = 0.15f;
			gas.cloudSeedScale = 5;
		}

		// Liquid core at 0.8 R (the liquid lies between the core mesh and the body radius), and no atmosphere shell:
		// the layers' haze does the scattering
		float coreHeight = body.shape is GasGiantShape shape ? shape.coreHeight : 0.5f;
		shading.oceanLevel = Mathf.InverseLerp(coreHeight, 1, 0.8f);
		shading.hasAtmosphere = false;

		EditorUtility.SetDirty(gas);
		EditorUtility.SetDirty(shading);
		return true;
	}

	private static CloudSettings CopyLayer(string templatePath, string path)
	{
		CloudSettings template = AssetDatabase.LoadAssetAtPath<CloudSettings>(templatePath);
		CloudSettings layer = AssetDatabase.LoadAssetAtPath<CloudSettings>(path);
		if (!layer)
		{
			layer = Object.Instantiate(template);
			AssetDatabase.CreateAsset(layer, path);
		}
		else
		{
			EditorUtility.CopySerialized(template, layer);
		}

		layer.name = System.IO.Path.GetFileNameWithoutExtension(path);
		return layer;
	}

	// Clouds in the planet's colour, with haze a lighter shade of it
	private static void Colour(CloudSettings layer, Color colour, float flowOffset)
	{
		layer.colour = colour;
		layer.hazeColour = Color.Lerp(colour, Color.white, 0.4f);
		layer.flowOffset = flowOffset;
		layer.surfaceTint = 0;
		EditorUtility.SetDirty(layer);
	}
}
