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

	/// Edits to the ground by the world's builders (World.GroundEdits: levelled plots, river channels, terraces, graded
	/// beds), run on the heights after the sites' terraces: (shape, directions, heights as multiples of the radius)
	public static System.Action<CelestialBodyShape, ComputeBuffer, ComputeBuffer> HeightEdits;

	/// While the generator works out the heights of one of its own meshes: how far apart its vertices can be, on the
	/// unit sphere (0 otherwise). Edits use it to keep a graded bed under every triangle over it (GroundEdits).
	[System.NonSerialized] public float MeshSpacing;

	private ComputeBuffer heightBuffer;

	/// The heights (multiples of the radius) for each direction in the buffer, with the sites' terraces blended in
	public virtual float[] CalculateHeights(ComputeBuffer vertexBuffer)
	{
		return CalculateHeights(vertexBuffer, true, true);
	}

	/// The shape's own heights, without the sites' terraces (for the site search)
	public float[] CalculateRawHeights(ComputeBuffer vertexBuffer)
	{
		return CalculateHeights(vertexBuffer, false, false);
	}

	/// The shape's heights with the sites' terraces but none of the world's edits (HeightEdits): the ground the world
	/// layout plans from (Layout.WorldHeights), its edits planned later as a layer of their own
	public float[] CalculatePlannedHeights(ComputeBuffer vertexBuffer)
	{
		return CalculateHeights(vertexBuffer, true, false);
	}

	/// The shape's heights with the sites' terraces (multiples of the radius), asked for without waiting: worked out
	/// on the GPU into the caller's own buffer and handed to done when they come back (AsyncGPUReadback), a frame or
	/// two later, null if the read failed. The world's edits (HeightEdits) are not made: the caller makes its own
	public void RequestPlannedHeights(ComputeBuffer vertexBuffer, ComputeBuffer heights, System.Action<float[]> done)
	{
		SetShapeData();
		heightMapCompute.SetInt(NumVerticesId, vertexBuffer.count);
		heightMapCompute.SetBuffer(0, VerticesId, vertexBuffer);
		heightMapCompute.SetBuffer(0, "heights", heights);
		ComputeHelper.Run(heightMapCompute, vertexBuffer.count);
		if (sites)
		{
			sites.Apply(vertexBuffer, heights);
		}
		UnityEngine.Rendering.AsyncGPUReadback.Request(heights, request => done(request.hasError ? null : request.GetData<float>().ToArray()));
	}

	private float[] CalculateHeights(ComputeBuffer vertexBuffer, bool withSites, bool withEdits)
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
		if (withEdits)
		{
			HeightEdits?.Invoke(this, vertexBuffer, heightBuffer);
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