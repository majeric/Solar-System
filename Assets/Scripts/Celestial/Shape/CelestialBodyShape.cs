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

	public event System.Action OnSettingChanged;

	private ComputeBuffer heightBuffer;

	public virtual float[] CalculateHeights(ComputeBuffer vertexBuffer)
	{
		//Debug.Log (System.Environment.StackTrace);
		// Set data
		SetShapeData();
		heightMapCompute.SetInt(NumVerticesId, vertexBuffer.count);
		heightMapCompute.SetBuffer(0, VerticesId, vertexBuffer);
		ComputeHelper.CreateAndSetBuffer<float>(ref heightBuffer, vertexBuffer.count, heightMapCompute, "heights");

		// Run
		ComputeHelper.Run(heightMapCompute, vertexBuffer.count);

		// Get heights
		float[] heights = new float[vertexBuffer.count];
		heightBuffer.GetData(heights);
		return heights;
	}

	public virtual void ReleaseBuffers()
	{
		ComputeHelper.Release(heightBuffer);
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