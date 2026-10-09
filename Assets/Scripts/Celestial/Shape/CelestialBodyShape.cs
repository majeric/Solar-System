using UnityEngine;

public abstract class CelestialBodyShape : ScriptableObject
{
	private static readonly int NumVerticesId = Shader.PropertyToID("numVertices");
	private static readonly int VerticesId = Shader.PropertyToID("vertices");

	public bool randomize;
	public int seed;
	public ComputeShader heightMapCompute;

	public bool perturbVertices;
	public ComputeShader perturbCompute;
	[Range(0, 1)] public float perturbStrength = 0.7f;

	[Tooltip("Flat terraces built into the terrain for big things (the space elevator): blended in after the shape's own heights")]
	public PlanetSites sites;

	public event System.Action OnSettingChanged;

	private ComputeBuffer heightBuffer;

	/// The heights (multiples of the radius) for each direction in the buffer, with the sites' terraces blended in
	public virtual float[] CalculateHeights(ComputeBuffer vertexBuffer)
	{
		return CalculateHeights(vertexBuffer, true);
	}

	/// The shape's own heights, without the sites' terraces (for the site search)
	public float[] CalculateRawHeights(ComputeBuffer vertexBuffer)
	{
		return CalculateHeights(vertexBuffer, false);
	}

	private float[] CalculateHeights(ComputeBuffer vertexBuffer, bool withSites)
	{
		//Debug.Log (System.Environment.StackTrace);
		// Set data
		SetShapeData();
		heightMapCompute.SetInt(NumVerticesId, vertexBuffer.count);
		heightMapCompute.SetBuffer(0, VerticesId, vertexBuffer);
		ComputeHelper.CreateAndSetBuffer<float>(ref heightBuffer, vertexBuffer.count, heightMapCompute, "heights");

		// Run
		ComputeHelper.Run(heightMapCompute, vertexBuffer.count);
		if (withSites && sites)
		{
			sites.Apply(vertexBuffer, heightBuffer);
		}

		// Get heights
		float[] heights = new float[vertexBuffer.count];
		heightBuffer.GetData(heights);
		return heights;
	}

	public virtual void ReleaseBuffers()
	{
		ComputeHelper.Release(heightBuffer);
		if (sites)
		{
			sites.ReleaseBuffers();
		}
	}

	protected virtual void SetShapeData()
	{
	}

	protected virtual void OnValidate()
	{
		if (OnSettingChanged != null)
		{
			OnSettingChanged();
		}
	}
}