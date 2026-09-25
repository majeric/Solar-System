using System.Collections.Generic;
using UnityEngine;

/// Generates the two tileable 3D Worley noise textures the planet clouds are built from: a low-frequency "shape"
/// texture for the cloud masses and a high-frequency "detail" texture that erodes their edges. They are generated
/// once and shared by every planet.
///
/// Adapted from the NoiseGenerator in Sebastian Lague's Terraforming project (https://github.com/SebLague/Terraforming),
/// MIT License, Copyright (c) 2021 Sebastian Lague, with his tuned noise settings built in.
public static class CloudNoise
{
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
		var texture = new RenderTexture(resolution, resolution, 0)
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

		var groups = Mathf.CeilToInt(resolution / 8f);
		for (var channel = 0; channel < layers.Length; channel++)
		{
			var layer = layers[channel];
			var mask = new Vector4(channel == 0 ? 1 : 0, channel == 1 ? 1 : 0, channel == 2 ? 1 : 0, 0);
			var buffers = new List<ComputeBuffer>();
			var prng = new System.Random(layer.seed);

			compute.SetFloat("persistence", layer.persistence);
			compute.SetInt("resolution", resolution);
			compute.SetVector("channelMask", mask);
			compute.SetBool("invertNoise", true);
			compute.SetInt("tile", 1);
			compute.SetBool("enabled", true);
			compute.SetTexture(0, "Result", texture);
			buffers.Add(PointsBuffer(compute, prng, layer.cellsA, "pointsA"));
			buffers.Add(PointsBuffer(compute, prng, layer.cellsB, "pointsB"));
			buffers.Add(PointsBuffer(compute, prng, layer.cellsC, "pointsC"));
			compute.SetInt("numCellsA", layer.cellsA);
			compute.SetInt("numCellsB", layer.cellsB);
			compute.SetInt("numCellsC", layer.cellsC);

			var minMax = new ComputeBuffer(2, sizeof(int));
			minMax.SetData(new[] { int.MaxValue, 0 });
			buffers.Add(minMax);
			compute.SetBuffer(0, "minMax", minMax);
			compute.Dispatch(0, groups, groups, groups);

			// Normalise this channel to the full 0-1 range
			compute.SetBuffer(1, "minMax", minMax);
			compute.SetTexture(1, "Result", texture);
			compute.Dispatch(1, groups, groups, groups);

			foreach (var buffer in buffers)
			{
				buffer.Release();
			}
		}

		return texture;
	}

	// One random point per cell of a numCells³ grid over the unit cube
	private static ComputeBuffer PointsBuffer(ComputeShader compute, System.Random prng, int numCells, string name)
	{
		var points = new Vector3[numCells * numCells * numCells];
		var cellSize = 1f / numCells;
		for (var x = 0; x < numCells; x++)
		for (var y = 0; y < numCells; y++)
		for (var z = 0; z < numCells; z++)
		{
			var offset = new Vector3((float)prng.NextDouble(), (float)prng.NextDouble(), (float)prng.NextDouble()) * cellSize;
			points[x + numCells * (y + z * numCells)] = new Vector3(x, y, z) * cellSize + offset;
		}

		var buffer = new ComputeBuffer(points.Length, sizeof(float) * 3);
		buffer.SetData(points);
		compute.SetBuffer(0, name, buffer);
		return buffer;
	}
}
