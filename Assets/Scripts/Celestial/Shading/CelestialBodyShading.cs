using System.Collections.Generic;
using UnityEngine;

/*
	Responsible for the shading of a celestial body.
	This is paired with a specific CelestialBodyShape.
*/

public abstract class CelestialBodyShading : ScriptableObject
{
	private static readonly int IceColourId = Shader.PropertyToID("_IceColour");
	private static readonly int IceLatitudeId = Shader.PropertyToID("_IceLatitude");
	private static readonly int PolarIceId = Shader.PropertyToID("_PolarIce");
	private static readonly int SnowLineId = Shader.PropertyToID("_SnowLine");
	private static readonly int NumVerticesId = Shader.PropertyToID("numVertices");
	private static readonly int VerticesId = Shader.PropertyToID("vertices");

	public event System.Action OnSettingChanged;

	public bool randomize;
	public int seed;

	public Material terrainMaterial;
	public bool hasAtmosphere;
	public AtmosphereSettings atmosphereSettings;
	[Tooltip("Optional aurora around the magnetic poles (needs the atmosphere)")]
	public AuroraSettings auroraSettings;
	[Tooltip("Optional volumetric cloud layer (works on any body type)")]
	public CloudSettings cloudSettings;
	[Tooltip("More cloud layers above or below the first, each with its own height, colour and character (up to 4 in all)")]
	public CloudSettings[] extraCloudLayers;

	[Header("Polar ice")]
	[Tooltip("Ice caps round the poles (about the spin axis), sea ice on the ocean there, and snow on high ground: for " +
	         "worlds cold enough to keep ice")]
	public bool polarIce;
	[Tooltip("Latitude where the ice caps begin, in degrees")]
	[Range(30, 90)] public float iceLatitude = 68;
	[Tooltip("Height above the shore (0 at the shore, 1 at the highest peaks) where snow lies at the equator; the snow " +
	         "line comes down towards the poles and meets the shore at the caps' edge. Above 1, no snow at the equator")]
	[Range(0, 1.5f)] public float snowLine = 0.85f;
	public Color iceColour = new(0.92f, 0.95f, 1f);

	/// Polar ice on a terrain or ocean material (see PolarIce.cginc)
	public void SetPolarIceProperties(Material material)
	{
		material.SetFloat(PolarIceId, polarIce ? 1 : 0);
		material.SetFloat(IceLatitudeId, Mathf.Sin(iceLatitude * Mathf.Deg2Rad));
		material.SetFloat(SnowLineId, snowLine);
		material.SetColor(IceColourId, iceColour);
	}

	/// The enabled cloud layers, first layer first (it also sets the lighting shared by all of them)
	public CloudSettings[] CloudLayers
	{
		get
		{
			List<CloudSettings> layers = new List<CloudSettings>();
			if (cloudSettings && cloudSettings.enabled)
			{
				layers.Add(cloudSettings);
			}

			if (extraCloudLayers != null)
			{
				foreach (CloudSettings layer in extraCloudLayers)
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
		int numVertices = vertexBuffer.count;
		Vector4[] shadingData = new Vector4[numVertices];

		if (shadingDataCompute)
		{
			// Set data
			SetShadingDataComputeProperties();

			shadingDataCompute.SetInt(NumVerticesId, numVertices);
			shadingDataCompute.SetBuffer(0, VerticesId, vertexBuffer);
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

		Color[] cols = new Color[width];
		for (int i = 0; i < cols.Length; i++)
		{
			float t = i / (cols.Length - 1f);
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