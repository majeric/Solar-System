using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

/// Generates the two tileable 3D Worley noise textures the planet clouds are built from: a low-frequency "shape"
/// texture for the cloud masses and a high-frequency "detail" texture that erodes their edges. They are generated
/// once and shared by every planet.
///
/// Adapted from the NoiseGenerator in Sebastian Lague's Terraforming project (https://github.com/SebLague/Terraforming),
/// MIT License, Copyright (c) 2021 Sebastian Lague, with his tuned noise settings built in.
public static class CloudNoise
{
	private static readonly int ChannelMaskId = Shader.PropertyToID("channelMask");
	private static readonly int EnabledId = Shader.PropertyToID("enabled");
	private static readonly int InvertNoiseId = Shader.PropertyToID("invertNoise");
	private static readonly int MinMaxId = Shader.PropertyToID("minMax");
	private static readonly int NumCellsAId = Shader.PropertyToID("numCellsA");
	private static readonly int NumCellsBId = Shader.PropertyToID("numCellsB");
	private static readonly int NumCellsCId = Shader.PropertyToID("numCellsC");
	private static readonly int PersistenceId = Shader.PropertyToID("persistence");
	private static readonly int ResolutionId = Shader.PropertyToID("resolution");
	private static readonly int ResultId = Shader.PropertyToID("Result");
	private static readonly int TileId = Shader.PropertyToID("tile");

	public const int ShapeResolution = 128;
	public const int DetailResolution = 64;

	private struct Layer
	{
		public int seed, cellsA, cellsB, cellsC;
		public float persistence;

		public Layer(int seed, int cellsA, int cellsB, int cellsC, float persistence)
		{
			this.seed = seed;
			this.cellsA = cellsA;
			this.cellsB = cellsB;
			this.cellsC = cellsC;
			this.persistence = persistence;
		}
	}

	// Sebastian's Shape_1..3 and Detail_1..3 settings, one per colour channel
	private static readonly Layer[] ShapeLayers = { new(0, 7, 9, 10, 0.92f), new(1, 10, 9, 14, 0.46f), new(2, 13, 29, 42, -0.17f) };
	private static readonly Layer[] DetailLayers = { new(0, 6, 14, 22, 0.96f), new(1, 11, 28, 42, 0.11f), new(2, 20, 27, 29, 0.36f) };

	private static RenderTexture shapeTexture;
	private static RenderTexture detailTexture;

	public static RenderTexture Shape(ComputeShader compute)
	{
		Ensure(compute);
		return shapeTexture;
	}

	public static RenderTexture Detail(ComputeShader compute)
	{
		Ensure(compute);
		return detailTexture;
	}

#if UNITY_EDITOR
	// The textures are DontSave and live in statics: a script reload (every time play starts) forgot them without freeing
	// them, 18 MB a play session (2026-10-08)
	[UnityEditor.InitializeOnLoadMethod]
	private static void FreeBeforeReload()
	{
		UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Free;
	}
#endif

	private static void Free()
	{
		foreach (RenderTexture texture in new[] { shapeTexture, detailTexture })
		{
			if (texture != null)
			{
				texture.Release();
				Object.DestroyImmediate(texture);
			}
		}
		shapeTexture = null;
		detailTexture = null;
	}

	private static void Ensure(ComputeShader compute)
	{
		if (compute == null)
		{
			return;
		}

		if (shapeTexture == null || !shapeTexture.IsCreated())
		{
			shapeTexture = Generate(compute, ShapeResolution, ShapeLayers, "Cloud Shape Noise");
		}

		if (detailTexture == null || !detailTexture.IsCreated())
		{
			detailTexture = Generate(compute, DetailResolution, DetailLayers, "Cloud Detail Noise");
		}
	}

	private static RenderTexture Generate(ComputeShader compute, int resolution, Layer[] layers, string name)
	{
		RenderTexture texture = new RenderTexture(resolution, resolution, 0)
		{
			graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_UNorm,
			dimension = UnityEngine.Rendering.TextureDimension.Tex3D,
			volumeDepth = resolution,
			enableRandomWrite = true,
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Bilinear,
			name = name,
			hideFlags = HideFlags.DontSave
		};
		texture.Create();

		int groups = Mathf.CeilToInt(resolution / 8f);
		for (int channel = 0; channel < layers.Length; channel++)
		{
			Layer layer = layers[channel];
			Vector4 mask = new Vector4(channel == 0 ? 1 : 0, channel == 1 ? 1 : 0, channel == 2 ? 1 : 0, 0);
			List<ComputeBuffer> buffers = new List<ComputeBuffer>();
			Random prng = new Random(layer.seed);

			compute.SetFloat(PersistenceId, layer.persistence);
			compute.SetInt(ResolutionId, resolution);
			compute.SetVector(ChannelMaskId, mask);
			compute.SetBool(InvertNoiseId, true);
			compute.SetInt(TileId, 1);
			compute.SetBool(EnabledId, true);
			compute.SetTexture(0, ResultId, texture);
			buffers.Add(PointsBuffer(compute, prng, layer.cellsA, "pointsA"));
			buffers.Add(PointsBuffer(compute, prng, layer.cellsB, "pointsB"));
			buffers.Add(PointsBuffer(compute, prng, layer.cellsC, "pointsC"));
			compute.SetInt(NumCellsAId, layer.cellsA);
			compute.SetInt(NumCellsBId, layer.cellsB);
			compute.SetInt(NumCellsCId, layer.cellsC);

			ComputeBuffer minMax = new ComputeBuffer(2, sizeof(int));
			minMax.SetData(new[] { int.MaxValue, 0 });
			buffers.Add(minMax);
			compute.SetBuffer(0, MinMaxId, minMax);
			compute.Dispatch(0, groups, groups, groups);

			// Normalise this channel to the full 0-1 range
			compute.SetBuffer(1, MinMaxId, minMax);
			compute.SetTexture(1, ResultId, texture);
			compute.Dispatch(1, groups, groups, groups);

			foreach (ComputeBuffer buffer in buffers)
			{
				buffer.Release();
			}
		}

		return texture;
	}

	// One random point per cell of a numCells³ grid over the unit cube
	private static ComputeBuffer PointsBuffer(ComputeShader compute, Random prng, int numCells, string name)
	{
		Vector3[] points = new Vector3[numCells * numCells * numCells];
		float cellSize = 1f / numCells;
		for (int x = 0; x < numCells; x++)
		{
			for (int y = 0; y < numCells; y++)
		{
			for (int z = 0; z < numCells; z++)
		{
			Vector3 offset = new Vector3((float)prng.NextDouble(), (float)prng.NextDouble(), (float)prng.NextDouble()) * cellSize;
			points[x + numCells * (y + z * numCells)] = new Vector3(x, y, z) * cellSize + offset;
		}
		}
		}

		ComputeBuffer buffer = new ComputeBuffer(points.Length, sizeof(float) * 3);
		buffer.SetData(points);
		compute.SetBuffer(0, name, buffer);
		return buffer;
	}
}
