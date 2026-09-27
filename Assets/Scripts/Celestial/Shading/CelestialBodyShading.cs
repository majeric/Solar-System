using UnityEngine;

/*
	Responsible for the shading of a celestial body.
	This is paired with a specific CelestialBodyShape.
*/

public abstract class CelestialBodyShading : ScriptableObject
{
	public event System.Action OnSettingChanged;

	public bool randomize;
	public int seed;

	public Material terrainMaterial = null;
	public bool hasAtmosphere;
	public AtmosphereSettings atmosphereSettings;
	[Tooltip("Optional aurora around the magnetic poles (needs the atmosphere)")]
	public AuroraSettings auroraSettings;
	[Tooltip("Optional volumetric cloud layer (works on any body type)")]
	public CloudSettings cloudSettings;
	[Tooltip("More cloud layers above or below the first, each with its own height, colour and character (up to 4 in all)")]
	public CloudSettings[] extraCloudLayers;

	/// The enabled cloud layers, first layer first (it also sets the lighting shared by all of them)
	public CloudSettings[] CloudLayers
	{
		get
		{
			var layers = new System.Collections.Generic.List<CloudSettings>();
			if (cloudSettings && cloudSettings.enabled)
			{
				layers.Add(cloudSettings);
			}

			if (extraCloudLayers != null)
			{
				foreach (var layer in extraCloudLayers)
				{
					if (layer && layer.enabled && layers.Count < 4)
					{
						layers.Add(layer);
					}
				}
			}

			return layers.ToArray();
		}
	}
	public bool hasOcean;
	[Range(0, 1)] public float oceanLevel;
	public OceanSettings oceanSettings;

	public ComputeShader shadingDataCompute;

	protected Vector4[] cachedShadingData;
	private ComputeBuffer shadingBuffer;

	// 
	public virtual void Initialize(CelestialBodyShape shape)
	{
	}

	// Generate Vector4[] of shading data. This is stored in mesh uvs and used to help shade the body
	public Vector4[] GenerateShadingData(ComputeBuffer vertexBuffer)
	{
		var numVertices = vertexBuffer.count;
		var shadingData = new Vector4[numVertices];

		if (shadingDataCompute)
		{
			// Set data
			SetShadingDataComputeProperties();

			shadingDataCompute.SetInt("numVertices", numVertices);
			shadingDataCompute.SetBuffer(0, "vertices", vertexBuffer);
			ComputeHelper.CreateAndSetBuffer<Vector4>(ref shadingBuffer, numVertices, shadingDataCompute, "shadingData");

			// Run
			ComputeHelper.Run(shadingDataCompute, numVertices);

			// Get data
			shadingBuffer.GetData(shadingData);
		}

		cachedShadingData = shadingData;
		return shadingData;
	}

	// Set shading properties on terrain
	public virtual void SetTerrainProperties(Material material, Vector2 heightMinMax, float bodyScale)
	{
	}

	public virtual void SetOceanProperties(Material oceanMaterial)
	{
		if (oceanSettings)
		{
			oceanSettings.SetProperties(oceanMaterial, seed, randomize);
		}
	}

	// Override this to set properties on the shadingDataCompute before it is run
	protected virtual void SetShadingDataComputeProperties()
	{
	}

	public virtual void ReleaseBuffers()
	{
		ComputeHelper.Release(shadingBuffer);
	}

	public static void TextureFromGradient(ref Texture2D texture, int width, Gradient gradient, FilterMode filterMode = FilterMode.Bilinear)
	{
		if (texture == null)
		{
			texture = new Texture2D(width, 1);
		}
		else if (texture.width != width)
		{
			texture.Reinitialize(width, 1);
		}

		if (gradient == null)
		{
			gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[] { new(Color.black, 0), new(Color.black, 1) }, new GradientAlphaKey[] { new(1, 0), new(1, 1) });
		}

		texture.wrapMode = TextureWrapMode.Clamp;
		texture.filterMode = filterMode;

		var cols = new Color[width];
		for (var i = 0; i < cols.Length; i++)
		{
			var t = i / (cols.Length - 1f);
			cols[i] = gradient.Evaluate(t);
		}

		texture.SetPixels(cols);
		texture.Apply();
	}

	protected virtual void OnValidate()
	{
		/*
		Shader activeShader = (shader) ? shader : Shader.Find ("Unlit/Color");
		if (material == null || material.shader != activeShader) {
		    if (material == null) {
		        material = new Material (activeShader);
		    } else {
		        material.shader = activeShader;
		    }
		}
		*/
		if (OnSettingChanged != null)
		{
			OnSettingChanged();
		}
	}
}